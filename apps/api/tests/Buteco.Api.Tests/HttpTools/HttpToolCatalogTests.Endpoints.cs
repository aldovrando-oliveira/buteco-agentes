using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.HttpTools;

// Cadastro, listagem, consulta, atualização, limites, ativação e persistência (spec http-tool-catalog).
public partial class HttpToolCatalogTests
{
    [Fact]
    public async Task Admin_CreatesANoneTool_WithTheDefaults_AndTheTrimmedBaseUrl()
    {
        var admin = await AdminAsync();

        var response = await admin.PostAsJsonAsync("/http-tools", NoneBody(baseUrl: " https://pedidos.exemplo.test/api "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var tool = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal($"/http-tools/{IdOf(tool)}", response.Headers.Location!.OriginalString);
        Assert.True(tool.GetProperty("isActive").GetBoolean());
        Assert.Equal(BaseUrl, tool.GetProperty("baseUrl").GetString());
        Assert.Equal(string.Empty, tool.GetProperty("description").GetString());
        Assert.Equal(15, tool.GetProperty("defaultTimeoutSeconds").GetInt32());
        Assert.Equal(8000, tool.GetProperty("responseMaxCharacters").GetInt32());
        Assert.Equal("None", tool.GetProperty("authType").GetString());
    }

    [Theory]
    [InlineData("BearerToken", null)]
    [InlineData("CustomHeader", "X-Api-Key")]
    public async Task Admin_CreatesAHeaderTool_AndTheCredentialIsEncrypted_AndNeverReturned(string authType, string? headerName)
    {
        var admin = await AdminAsync();

        var response = await admin.PostAsJsonAsync("/http-tools", new Dictionary<string, object?>
        {
            ["name"] = "Com header",
            ["baseUrl"] = BaseUrl,
            ["authType"] = authType,
            ["authHeaderName"] = headerName,
            ["credential"] = "segredo-de-teste",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("segredo-de-teste", raw);
        Assert.DoesNotContain("credential", raw, StringComparison.OrdinalIgnoreCase);
        var persisted = await ReadPersistedAsync(IdOf(JsonDocument.Parse(raw).RootElement));
        Assert.DoesNotContain("segredo-de-teste", persisted!.EncryptedCredential);
        Assert.Equal("segredo-de-teste", Decrypt(persisted.EncryptedCredential!));
        Assert.Equal(headerName, persisted.AuthHeaderName);
    }

    [Fact]
    public async Task Admin_CreatesAnOAuthTool_WithResourceOffByDefault_AndTheMethodsAreStoredByName()
    {
        var admin = await AdminAsync();
        var body = OAuthBody("secret-1");
        body["oauthClientAuthMethod"] = "ClientSecretPost";

        var tool = await CreateAsync(admin, body);

        Assert.False(tool.GetProperty("oauthSendResource").GetBoolean());
        Assert.Equal("ClientSecretPost", tool.GetProperty("oauthClientAuthMethod").GetString());
        using var scope = factory.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .SqlQueryRaw<string>("SELECT \"AuthType\" || '|' || \"OAuthClientAuthMethod\" AS \"Value\" FROM http_tools WHERE \"Id\" = {0}", IdOf(tool))
            .SingleAsync();
        Assert.Equal("OAuthClientCredentials|ClientSecretPost", row);
    }

    [Fact]
    public async Task MissingName_IsRefused()
    {
        var admin = await AdminAsync();
        var body = NoneBody();
        body.Remove("name");

        await AssertFieldErrorAsync(await admin.PostAsJsonAsync("/http-tools", body), "name", "O nome da Ferramenta é obrigatório.");
    }

    [Fact]
    public async Task BaseUrlOutOfTheFormat_IsRefused_AndNothingIsSaved()
    {
        var admin = await AdminAsync();
        var before = await CountAsync();

        await AssertFieldErrorAsync(await admin.PostAsJsonAsync("/http-tools", NoneBody(baseUrl: "ftp://pedidos.exemplo.test")), "baseUrl", "Informe uma URL absoluta http ou https, sem usuário e senha.");
        Assert.Equal(before, await CountAsync());
    }

    [Fact]
    public async Task MissingCredential_ForATypeThatNeedsIt_IsRefused()
    {
        var admin = await AdminAsync();
        var body = BearerBody("x");
        body.Remove("credential");

        await AssertFieldErrorAsync(await admin.PostAsJsonAsync("/http-tools", body), "credential", "A credencial é obrigatória para o tipo de autenticação informado.");
    }

    [Theory]
    [InlineData("defaultTimeoutSeconds", 31)]
    [InlineData("defaultTimeoutSeconds", 0)]
    [InlineData("defaultTimeoutSeconds", "15")]
    [InlineData("defaultTimeoutSeconds", 1.5)]
    [InlineData("responseMaxCharacters", 999)]
    [InlineData("responseMaxCharacters", 20001)]
    public async Task LimitOutOfRange_IsRefused_AndNothingIsSaved(string field, object value)
    {
        var admin = await AdminAsync();
        var before = await CountAsync();
        var body = NoneBody();
        body[field] = value;

        await AssertFieldErrorAsync(await admin.PostAsJsonAsync("/http-tools", body), field);
        Assert.Equal(before, await CountAsync());
    }

    [Fact]
    public async Task TheEdgesOfTheRanges_AreAccepted()
    {
        var admin = await AdminAsync();
        var low = NoneBody();
        low["defaultTimeoutSeconds"] = 1;
        low["responseMaxCharacters"] = 20000;
        var high = NoneBody();
        high["defaultTimeoutSeconds"] = 30;
        high["responseMaxCharacters"] = 1000;

        var first = await CreateAsync(admin, low);
        var second = await CreateAsync(admin, high);

        Assert.Equal((1, 20000), (first.GetProperty("defaultTimeoutSeconds").GetInt32(), first.GetProperty("responseMaxCharacters").GetInt32()));
        Assert.Equal((30, 1000), (second.GetProperty("defaultTimeoutSeconds").GetInt32(), second.GetProperty("responseMaxCharacters").GetInt32()));
    }

    [Fact]
    public async Task Reader_ReadsTheList_WithActiveAndInactive()
    {
        var admin = await AdminAsync();
        var active = await CreateAsync(admin, NoneBody("Ativa"));
        var inactive = await CreateAsync(admin, NoneBody("Inativa"));
        (await admin.PostAsync($"/http-tools/{IdOf(inactive)}/deactivate", null)).EnsureSuccessStatusCode();
        var reader = await ReaderAsync();

        var response = await reader.GetAsync("/http-tools");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var ids = (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Select(IdOf).ToList();
        Assert.Contains(IdOf(active), ids);
        Assert.Contains(IdOf(inactive), ids);
    }

    // api-response-ordering: inseridas em ordem oposta à crescente dos ids, e com o empate forçado.
    [Fact]
    public async Task TiedCreation_IsOrderedById()
    {
        var admin = await AdminAsync();
        var created = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            created.Add(IdOf(await CreateAsync(admin, NoneBody($"Empate {i}"))));
        }

        var insertedDescending = created.OrderByDescending(id => id).ToList();
        await CreatedAtTie.ForceAsync(factory.Services, "http_tools", insertedDescending);

        var listed = (await (await admin.GetAsync("/http-tools")).Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray().Select(IdOf).Where(created.Contains).ToList();

        Assert.Equal(created.OrderBy(id => id).ToList(), listed);
    }

    [Fact]
    public async Task UnknownId_Is404_OnReadUpdateActivateAndTokenTest()
    {
        var admin = await AdminAsync();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/http-tools/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/http-tools/{id}", NoneBody())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/http-tools/{id}/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/http-tools/{id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/http-tools/{id}/token-test", null)).StatusCode);
    }

    [Fact]
    public async Task Operator_EditsWhatIsNotADestination_AndTheSecretIsKept()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, OAuthBody("secret-mantido"));
        var @operator = await OperatorAsync();

        var response = await @operator.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool,
            ("name", "Novo nome"), ("description", "Nova descrição"), ("defaultTimeoutSeconds", 20), ("oauthScope", "pedidos:ler")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Novo nome", updated.GetProperty("name").GetString());
        Assert.Equal("Nova descrição", updated.GetProperty("description").GetString());
        Assert.Equal(20, updated.GetProperty("defaultTimeoutSeconds").GetInt32());
        Assert.Equal("pedidos:ler", updated.GetProperty("oauthScope").GetString());
        Assert.Equal("secret-mantido", Decrypt((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential!));
    }

    [Fact]
    public async Task AbsentLimits_OnUpdate_KeepTheSavedOnes()
    {
        var admin = await AdminAsync();
        var body = NoneBody();
        body["defaultTimeoutSeconds"] = 30;
        body["responseMaxCharacters"] = 2000;
        var tool = await CreateAsync(admin, body);

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("name", "Renomeada")));

        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(30, updated.GetProperty("defaultTimeoutSeconds").GetInt32());
        Assert.Equal(2000, updated.GetProperty("responseMaxCharacters").GetInt32());
    }

    [Fact]
    public async Task ResponseLimitBelowTheFloor_OnUpdate_IsRefused_AndTheSavedValueStays()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody());
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("responseMaxCharacters", 999)));

        await AssertFieldErrorAsync(response, "responseMaxCharacters");
        await AssertUntouchedAsync(before!);
    }

    [Fact]
    public async Task DeactivateAndReactivate_KeepEverythingElse()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, BearerBody("segredo-ativacao"));
        var @operator = await OperatorAsync();

        var off = await (await @operator.PostAsync($"/http-tools/{IdOf(tool)}/deactivate", null)).Content.ReadFromJsonAsync<JsonElement>();
        var on = await (await @operator.PostAsync($"/http-tools/{IdOf(tool)}/activate", null)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(off.GetProperty("isActive").GetBoolean());
        Assert.True(on.GetProperty("isActive").GetBoolean());
        Assert.Equal(tool.GetProperty("baseUrl").GetString(), on.GetProperty("baseUrl").GetString());
        Assert.Equal("segredo-ativacao", Decrypt((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential!));
    }

    [Fact]
    public async Task AnInactiveTool_StaysEditable()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody());
        (await admin.PostAsync($"/http-tools/{IdOf(tool)}/deactivate", null)).EnsureSuccessStatusCode();

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("name", "Inativa renomeada")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Inativa renomeada", updated.GetProperty("name").GetString());
        Assert.False(updated.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Delete_Is405_AndTheToolStays()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody());

        var response = await admin.DeleteAsync($"/http-tools/{IdOf(tool)}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.NotNull(await ReadPersistedAsync(IdOf(tool)));
    }
}

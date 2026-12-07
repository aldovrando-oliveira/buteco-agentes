using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;

namespace Buteco.Api.Tests.HttpTools;

// V2 da #340 (advisory GHSA-3j3v-pm5v-5jqv): o Operador não cria nem altera destino (D3), e os dois
// cenários novos de route-roles.
public partial class HttpToolCatalogTests
{
    [Fact]
    public async Task Operator_ChangesTheBaseUrl_Gets403_AndNothingIsSaved()
    {
        var tool = await CreateAsync(await AdminAsync(), BearerBody("segredo-v2"));
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", OtherBaseUrl), ("name", "Nome novo")));

        await AssertDestinationForbiddenAsync(response);
        await AssertUntouchedAsync(before!);
    }

    [Fact]
    public async Task Operator_ChangesTheTokenUrl_Gets403_AndNothingIsSaved()
    {
        var tool = await CreateAsync(await AdminAsync(), OAuthBody("secret-v2"));
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("oauthTokenUrl", OtherTokenUrl)));

        await AssertDestinationForbiddenAsync(response);
        await AssertUntouchedAsync(before!);
    }

    [Fact]
    public async Task Operator_PutsTheToolIntoOAuth_Gets403_AndNothingIsSaved()
    {
        var tool = await CreateAsync(await AdminAsync(), BearerBody("segredo-bearer"));
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool,
            ("authType", "OAuthClientCredentials"), ("oauthTokenUrl", TokenUrl), ("oauthClientId", "cliente-1"), ("credential", "secret-novo")));

        await AssertDestinationForbiddenAsync(response);
        await AssertUntouchedAsync(before!);
    }

    // Já foi OAuth com essa URL de token: a linha Bearer não tem URL de token gravada, então entrar no
    // OAuth com a mesma URL de antes continua sendo trocar o destino.
    [Fact]
    public async Task Operator_PutsTheToolBackIntoOAuth_WithTheFormerTokenUrl_Gets403()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, OAuthBody("secret-antes"));
        var bearer = await (await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("authType", "BearerToken"), ("credential", "segredo-depois"))))
            .Content.ReadFromJsonAsync<JsonElement>();
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(bearer,
            ("authType", "OAuthClientCredentials"), ("oauthTokenUrl", TokenUrl), ("oauthClientId", "cliente-1"), ("credential", "secret-novo")));

        await AssertDestinationForbiddenAsync(response);
        await AssertUntouchedAsync(before!);
    }

    // Sair do OAuth não é troca de destino (dono, 06/12/2026): a URL base continua a aprovada.
    [Fact]
    public async Task Operator_TakesTheToolOutOfOAuth_WithANewCredential_Passes()
    {
        var tool = await CreateAsync(await AdminAsync(), OAuthBody("secret-sai"));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("authType", "BearerToken"), ("credential", "bearer-novo")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("BearerToken", updated.GetProperty("authType").GetString());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("oauthTokenUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("oauthClientId").ValueKind);
        Assert.Equal("bearer-novo", Decrypt((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential!));
    }

    [Fact]
    public async Task Operator_TakesTheToolOutOfOAuth_WithoutACredential_Gets400_AndNothingIsSaved()
    {
        var tool = await CreateAsync(await AdminAsync(), OAuthBody("secret-fica"));
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("authType", "BearerToken")));

        await AssertFieldErrorAsync(response, "credential");
        await AssertUntouchedAsync(before!);
    }

    [Fact]
    public async Task OnlyEdgeSpaceAroundTheBaseUrl_IsNotAChange()
    {
        var tool = await CreateAsync(await AdminAsync(), NoneBody());

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", $"  {BaseUrl}\t")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(BaseUrl, (await ReadPersistedAsync(IdOf(tool)))!.BaseUrl);
    }

    [Fact]
    public async Task Admin_ChangesTheBaseUrl()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody());

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", OtherBaseUrl)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(OtherBaseUrl, (await ReadPersistedAsync(IdOf(tool)))!.BaseUrl);
    }

    // O papel gravado, relido do banco: o token ainda diz admin.
    [Fact]
    public async Task DemotedAdmin_WithTheTokenStillAdmin_CannotChangeTheBaseUrl_CreateOrTestUnsaved()
    {
        var tool = await CreateAsync(await AdminAsync(), NoneBody());
        var before = await ReadPersistedAsync(IdOf(tool));
        var demoted = (await RecordedRoleClients.CreateAsync(factory, UserRole.Operator, UserRoleText.Admin)).Client;
        var count = await CountAsync();
        factory.TokenEndpoint.Reset();

        var update = await demoted.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", OtherBaseUrl)));
        var create = await demoted.PostAsJsonAsync("/http-tools", NoneBody());
        var test = await demoted.PostAsJsonAsync("/http-tools/token-test", OAuthBody("secret-rebaixado"));

        await AssertDestinationForbiddenAsync(update);
        await AssertUntouchedAsync(before!);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, test.StatusCode);
        Assert.Equal(count, await CountAsync());
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task InactiveAdmin_AndATokenWithoutAUser_CannotCreate()
    {
        var inactive = (await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin, active: false)).Client;
        var withoutUser = factory.CreateClient();
        var count = await CountAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await inactive.PostAsJsonAsync("/http-tools", NoneBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await withoutUser.PostAsJsonAsync("/http-tools", NoneBody())).StatusCode);
        Assert.Equal(count, await CountAsync());
    }

    [Fact]
    public async Task ATokenWithoutAUser_FollowsTheNonAdminRule_OnTheBaseUrl()
    {
        var tool = await CreateAsync(await AdminAsync(), NoneBody());
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await factory.CreateClient().PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", OtherBaseUrl)));

        await AssertDestinationForbiddenAsync(response);
        await AssertUntouchedAsync(before!);
    }

    // route-roles, "Ferramentas por papel".
    [Fact]
    public async Task ToolsByRole_ListForAll_CreateOnlyForTheAdmin()
    {
        var admin = await AdminAsync();
        var @operator = await OperatorAsync();
        var reader = await ReaderAsync();
        var count = await CountAsync();

        foreach (var client in new[] { admin, @operator, reader })
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/http-tools")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await @operator.PostAsJsonAsync("/http-tools", NoneBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync("/http-tools", NoneBody())).StatusCode);
        Assert.Equal(count, await CountAsync());
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/http-tools", NoneBody())).StatusCode);
    }

    // route-roles, "Operador testa o token da Ferramenta salva, e não o da configuração não salva".
    [Fact]
    public async Task Operator_TestsTheSavedToken_ButNotAnUnsavedConfiguration()
    {
        var tool = await CreateAsync(await AdminAsync(), OAuthBody("secret-teste"));
        var @operator = await OperatorAsync();
        factory.TokenEndpoint.Reset();

        var saved = await @operator.PostAsync($"/http-tools/{IdOf(tool)}/token-test", null);
        var requestsAfterSaved = factory.TokenEndpoint.RequestCount;
        var unsaved = await @operator.PostAsJsonAsync("/http-tools/token-test", OAuthBody("secret-teste"));

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unsaved.StatusCode);
        Assert.Equal(requestsAfterSaved, factory.TokenEndpoint.RequestCount);
    }
}

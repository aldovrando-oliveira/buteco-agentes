using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Buteco.Api.Identity.Clients;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.McpServers.Security;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Buteco.Api.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Buteco.Api.Tests;

/// <summary>
/// O tipo OAuthClientCredentials nas rotas de catálogo (change
/// mcp-autenticacao-oauth-client-credentials, D1, D4, D6 e D-1; tarefa 3.6): cadastro, consulta,
/// listagem, o nome de fio pelo texto bruto do JSON e da coluna, e as transições do D6 por papel,
/// com usuários gravados no banco e o token do emissor para o <c>sub</c> de cada um (como na #324).
/// Toda recusa afirma também o registro persistido intacto.
/// </summary>
public class McpServerOAuthEndpointsTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private const string SavedUrl = "https://mcp.example.com/mcp";
    private const string SavedTokenUrl = "https://auth.example.com/oauth/token";
    private const string Secret = "segredo-salvo";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Create_WithScope_ReturnsTheConfigurationInClear_AndNeverTheSecret()
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", McpOAuthValidationTests.Body(b => b["oauthScope"] = "mcp:read mcp:write"));
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains("\"authType\":\"OAuthClientCredentials\"", raw);
        Assert.Contains("\"oauthTokenUrl\":\"https://auth.example.com/oauth/token\"", raw);
        Assert.Contains("\"oauthClientId\":\"cliente-1\"", raw);
        Assert.Contains("\"oauthScope\":\"mcp:read mcp:write\"", raw);
        Assert.Contains("\"oauthClientAuthMethod\":\"ClientSecretBasic\"", raw);
        Assert.Contains("\"oauthAudience\":null", raw);
        Assert.Contains("\"oauthSendResource\":true", raw);
        Assert.DoesNotContain("\"oAuthTokenUrl\"", raw);
        Assert.DoesNotContain("segredo-do-cliente", raw);
    }

    [Fact]
    public async Task Create_WithoutScope_LeavesItNull()
    {
        var created = await CreateAsync(_client);

        Assert.Null(created.OAuthScope);
        Assert.Equal(OAuthClientAuthMethod.ClientSecretBasic, created.OAuthClientAuthMethod);
        Assert.True(created.OAuthSendResource);
    }

    [Fact]
    public async Task OAuthFieldsWithAnotherType_AreIgnored_AndSavedNull()
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", McpOAuthValidationTests.Body(b => b["authType"] = "BearerToken"));
        var created = (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Null(persisted.OAuthTokenUrl);
        Assert.Null(persisted.OAuthClientId);
        Assert.Null(persisted.OAuthClientAuthMethod);
        Assert.Null(persisted.OAuthSendResource);
    }

    [Fact]
    public async Task GetAndList_ReturnTheOAuthFields()
    {
        var created = await CreateAsync(_client);

        var one = await _client.GetStringAsync($"/mcp-servers/{created.Id}");
        var list = await _client.GetStringAsync("/mcp-servers");

        Assert.Contains("\"oauthClientId\":\"cliente-1\"", one);
        Assert.Contains("\"oauthTokenUrl\":\"https://auth.example.com/oauth/token\"", list);
        Assert.DoesNotContain(Secret, one);
    }

    // O nome de fio pela coluna (D1): o NOME do membro, lido como texto bruto do banco.
    [Fact]
    public async Task TheColumns_HoldTheMemberNames()
    {
        var created = await CreateAsync(_client);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await dbContext.Database
            .SqlQuery<RawRow>($"""SELECT "AuthType", "OAuthClientAuthMethod" FROM mcp_servers WHERE "Id" = {created.Id}""")
            .SingleAsync();

        Assert.Equal("OAuthClientCredentials", row.AuthType);
        Assert.Equal("ClientSecretBasic", row.OAuthClientAuthMethod);
    }

    [Fact]
    public async Task ChangingOnlyTheScope_KeepsTheSecret_ForAnyRole()
    {
        var created = await CreateAsync(_client);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["oauthScope"] = "mcp:write"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Secret, Decrypt((await ReadPersistedAsync(created.Id)).EncryptedCredential!));
    }

    [Fact]
    public async Task AudienceAndResource_ChangeWithoutTheSecret()
    {
        var created = await CreateAsync(_client);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b =>
        {
            b["oauthAudience"] = "https://api.exemplo.com";
            b["oauthSendResource"] = false;
        }));
        var updated = (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("https://api.exemplo.com", updated.OAuthAudience);
        Assert.False(updated.OAuthSendResource);
        Assert.Equal(Secret, Decrypt((await ReadPersistedAsync(created.Id)).EncryptedCredential!));
    }

    // Quem não é Admin (D-1), nos três campos e nos pares de Url da #316.
    public static TheoryData<string, string, string> NonAdminChanges => new()
    {
        { "oauthTokenUrl", "https://auth2.example.com/oauth/token", "URL de token" },
        { "oauthClientId", "cliente-2", "client id" },
        { "url", "https://outro.example.com/mcp", "host" },
        { "url", "https://mcp.example.com:8443/mcp", "porta" },
        { "url", "https://mcp.example.com/v2/mcp", "caminho" },
        { "url", "https://MCP.Example.com/mcp", "caixa do host" },
        { "url", "https://mcp.example.com:443/mcp", "porta padrão explícita" },
    };

    [Theory]
    [MemberData(nameof(NonAdminChanges))]
    public async Task Operator_ChangingATarget_WithBlankSecret_Gets400_AndTheRecordIsUntouched(string field, string value, string _)
    {
        var @operator = await ClientForAsync(UserRole.Operator, UserRoleText.Operator);
        var created = await CreateAsync(@operator);

        var response = await @operator.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b[field] = value));

        await AssertRefusedAsync(response);
        await AssertUntouchedAsync(created.Id);
    }

    [Fact]
    public async Task SameUrlWithEdgeSpaces_KeepsTheSecret()
    {
        var @operator = await ClientForAsync(UserRole.Operator, UserRoleText.Operator);
        var created = await CreateAsync(@operator);

        var response = await @operator.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["url"] = " " + SavedUrl + " "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Secret, Decrypt((await ReadPersistedAsync(created.Id)).EncryptedCredential!));
    }

    [Fact]
    public async Task TokenUrlWithAUnicodeEdgeSpace_IsSavedTrimmed_AndKeepsTheSecret()
    {
        var @operator = await ClientForAsync(UserRole.Operator, UserRoleText.Operator);
        var created = await CreateAsync(@operator);

        var response = await @operator.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["oauthTokenUrl"] = SavedTokenUrl + " "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal(SavedTokenUrl, persisted.OAuthTokenUrl);
        Assert.Equal(Secret, Decrypt(persisted.EncryptedCredential!));
    }

    // Parte 2 do fechamento, item 2: a comparação dos três campos apara as pontas, mas o que é
    // gravado no client id, no escopo e na audiência nunca tem espaço nas pontas, porque a
    // validação (D7) recusa antes. O Admin, que manteria o secret com um client id diferente, recebe
    // 400 no campo, e a coluna continua com o valor de antes, conferida como texto bruto.
    [Theory]
    [InlineData("oauthClientId", "cliente-1 ")]
    [InlineData("oauthClientId", " cliente-1")]
    [InlineData("oauthClientId", "cliente-1\t")]
    [InlineData("oauthClientId", "cliente-1\u00A0")]
    [InlineData("oauthScope", "mcp:read ")]
    [InlineData("oauthScope", " mcp:read")]
    [InlineData("oauthAudience", "https://api.exemplo.com ")]
    [InlineData("oauthAudience", "\u00A0https://api.exemplo.com")]
    public async Task AValueWithEdgeSpaces_IsRefused_AndTheColumnKeepsTheTrimmedValue(string field, string escaped)
    {
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var created = await CreateAsync(admin);
        var value = System.Text.RegularExpressions.Regex.Unescape(escaped);

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b[field] = value));
        var created2 = await admin.PostAsJsonAsync("/mcp-servers", McpOAuthValidationTests.Body(b =>
        {
            b["credential"] = Secret;
            b[field] = value;
        }, SavedUrl));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, created2.StatusCode);
        var row = await ReadRawOAuthAsync(created.Id);
        Assert.Equal("cliente-1", row.OAuthClientId);
        Assert.Equal(created.OAuthScope, row.OAuthScope);
        Assert.Null(row.OAuthAudience);
        Assert.Equal(SavedTokenUrl, row.OAuthTokenUrl);
    }

    // A URL de token é aparada pela lista da lib e gravada aparada, no cadastro e na edição
    // (texto bruto da coluna).
    [Fact]
    public async Task TheTokenUrl_IsWrittenTrimmed_OnCreateAndUpdate()
    {
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var response = await admin.PostAsJsonAsync("/mcp-servers", McpOAuthValidationTests.Body(b =>
        {
            b["credential"] = Secret;
            b["oauthTokenUrl"] = "\u00A0" + SavedTokenUrl + " ";
        }, SavedUrl));
        var created = (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
        Assert.Equal(SavedTokenUrl, (await ReadRawOAuthAsync(created.Id)).OAuthTokenUrl);

        var updated = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["oauthTokenUrl"] = " https://auth2.example.com/oauth/token\u2003"));

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("https://auth2.example.com/oauth/token", (await ReadRawOAuthAsync(created.Id)).OAuthTokenUrl);
    }

    [Theory]
    [InlineData(UserRole.Operator, UserRoleText.Admin, true)]
    [InlineData(UserRole.Admin, UserRoleText.Admin, false)]
    public async Task DemotedAdminAndInactiveAdmin_AreRefused(UserRole recorded, string tokenRole, bool active)
    {
        var caller = await ClientForAsync(recorded, tokenRole, active);
        var created = await CreateAsync(_client);

        var response = await caller.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["oauthTokenUrl"] = "https://auth2.example.com/oauth/token"));

        await AssertRefusedAsync(response);
        await AssertUntouchedAsync(created.Id);
    }

    [Fact]
    public async Task TokenWithoutAUser_IsRefused()
    {
        var created = await CreateAsync(_client);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["oauthClientId"] = "cliente-2"));

        await AssertRefusedAsync(response);
        await AssertUntouchedAsync(created.Id);
    }

    [Fact]
    public async Task Admin_ChangesTheTokenUrl_KeepingTheSecret_AndTheRetestSendsItThere()
    {
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var created = await CreateAsync(admin);
        factory.TokenEndpoint.Reset();
        factory.McpServerHandler.RequiredBearerToken = null;

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["oauthTokenUrl"] = "https://auth2.example.com/oauth/token"));
        await admin.PostAsync($"/mcp-servers/{created.Id}/test", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var request = Assert.Single(factory.TokenEndpoint.Requests);
        Assert.Equal("auth2.example.com", request.Uri.Host);
        Assert.Equal(Secret, request.BasicClientSecret);
    }

    [Fact]
    public async Task Admin_ChangesTheClientIdAndTheUrl_KeepingTheSecret()
    {
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var created = await CreateAsync(admin);
        factory.TokenEndpoint.Reset();
        factory.McpServerHandler.RequestedUris.Clear();

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b =>
        {
            b["oauthClientId"] = "cliente-2";
            b["url"] = "https://outro.example.com/mcp";
        }));
        await admin.PostAsync($"/mcp-servers/{created.Id}/test", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var request = Assert.Single(factory.TokenEndpoint.Requests);
        Assert.Equal("cliente-2", request.BasicClientId);
        Assert.Equal(Secret, request.BasicClientSecret);
        Assert.Contains(factory.McpServerHandler.RequestedUris, uri => uri.Host == "outro.example.com");
    }

    [Fact]
    public async Task Admin_ChangingTheTypeToOAuth_WithoutSecret_IsStillRefused()
    {
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var bearer = await admin.PostAsJsonAsync("/mcp-servers", McpOAuthValidationTests.Body(b => b["authType"] = "BearerToken"));
        var created = (await bearer.Content.ReadFromJsonAsync<McpServerResponse>())!;

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", McpOAuthValidationTests.Body(b => b.Remove("credential")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(OAuthClientCredentialsRules.SecretMissingMessage, await response.Content.ReadAsStringAsync());
        Assert.Equal(OutboundAuthType.BearerToken, (await ReadPersistedAsync(created.Id)).AuthType);
    }

    [Fact]
    public async Task ChangingTheTokenUrl_WithANewSecret_SavesIt()
    {
        var created = await CreateAsync(_client);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b =>
        {
            b["oauthTokenUrl"] = "https://auth2.example.com/oauth/token";
            b["credential"] = "segredo-novo";
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal("https://auth2.example.com/oauth/token", persisted.OAuthTokenUrl);
        Assert.Equal("segredo-novo", Decrypt(persisted.EncryptedCredential!));
    }

    [Fact]
    public async Task FromOAuthToCustomHeader_ClearsTheOAuthFields()
    {
        var created = await CreateAsync(_client);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", McpOAuthValidationTests.Body(b =>
        {
            b["authType"] = "CustomHeader";
            b["authHeaderName"] = "X-API-TOKEN";
            b["credential"] = "token-novo";
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal(OutboundAuthType.CustomHeader, persisted.AuthType);
        Assert.Null(persisted.OAuthTokenUrl);
        Assert.Null(persisted.OAuthClientId);
        Assert.Null(persisted.OAuthScope);
        Assert.Null(persisted.OAuthClientAuthMethod);
        Assert.Null(persisted.OAuthAudience);
        Assert.Null(persisted.OAuthSendResource);
    }

    [Fact]
    public async Task FromOAuthToNone_ClearsTheSecretAndTheConfiguration()
    {
        var created = await CreateAsync(_client);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", McpOAuthValidationTests.Body(b =>
        {
            b["authType"] = "None";
            b.Remove("credential");
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Null(persisted.EncryptedCredential);
        Assert.Null(persisted.OAuthTokenUrl);
    }

    // A linha do D-1: quais campos mudaram, as origens e o client id; nem caminho, nem query, nem secret.
    [Fact]
    public async Task TheKeptChange_IsLoggedFieldByField()
    {
        var (admin, adminId) = await ClientAndIdForAsync(UserRole.Admin, UserRoleText.Admin, active: true);
        var created = await CreateAsync(admin, clientId: "cliente-a");
        var before = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b =>
        {
            b["oauthTokenUrl"] = "https://auth2.example.com/caminho-sentinela/token?tenant=sentinela";
            b["oauthClientId"] = "cliente-b";
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var lines = factory.Logs.Lines.Skip(before).ToList();
        var kept = Assert.Single(lines, line => line.EventId.Name == "McpServerOAuthTargetChangedSecretKept");
        Assert.Equal(LogLevel.Information, kept.Level);
        Assert.Contains(created.Id.ToString(), kept.Message);
        Assert.Contains(adminId.ToString(), kept.Message);
        Assert.Contains("URL de token de https://auth.example.com para https://auth2.example.com", kept.Message);
        Assert.Contains("client id de cliente-a para cliente-b", kept.Message);
        Assert.DoesNotContain("Url de ", kept.Message);
        Assert.All(lines, line =>
        {
            Assert.DoesNotContain("caminho-sentinela", line.Message);
            Assert.DoesNotContain("tenant=sentinela", line.Message);
            Assert.DoesNotContain(Secret, line.Message);
        });
    }

    // Uma linha só por troca mantida, inclusive quando só a Url do servidor muda (D-1).
    [Fact]
    public async Task AKeptChangeOfOnlyTheUrl_WritesOneLine_TheOAuthEvent()
    {
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var created = await CreateAsync(admin);
        var before = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, b => b["url"] = "https://outro.example.com/mcp"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var lines = factory.Logs.Lines.Skip(before).ToList();
        var kept = Assert.Single(lines, line => line.EventId.Name is "McpServerOAuthTargetChangedSecretKept" or "McpServerUrlChangedCredentialKept");
        Assert.Equal("McpServerOAuthTargetChangedSecretKept", kept.EventId.Name);
        Assert.Contains("Url de https://mcp.example.com para https://outro.example.com", kept.Message);
    }

    private static Dictionary<string, object?> Update(McpServerResponse current, Action<Dictionary<string, object?>> change)
    {
        var body = new Dictionary<string, object?>
        {
            ["name"] = current.Name,
            ["description"] = current.Description,
            ["url"] = current.Url,
            ["authType"] = "OAuthClientCredentials",
            ["oauthTokenUrl"] = current.OAuthTokenUrl,
            ["oauthClientId"] = current.OAuthClientId,
            ["oauthScope"] = current.OAuthScope,
            ["oauthClientAuthMethod"] = current.OAuthClientAuthMethod?.ToString(),
            ["oauthAudience"] = current.OAuthAudience,
            ["oauthSendResource"] = current.OAuthSendResource,
        };
        change(body);
        return body;
    }

    private static async Task<McpServerResponse> CreateAsync(HttpClient client, string clientId = "cliente-1")
    {
        var response = await client.PostAsJsonAsync("/mcp-servers", McpOAuthValidationTests.Body(b =>
        {
            b["credential"] = Secret;
            b["oauthClientId"] = clientId;
        }, SavedUrl));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"credential\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.SecretKeptElsewhereMessage, raw);
    }

    private async Task AssertUntouchedAsync(Guid id)
    {
        var persisted = await ReadPersistedAsync(id);
        Assert.Equal(SavedUrl, persisted.Url);
        Assert.Equal(SavedTokenUrl, persisted.OAuthTokenUrl);
        Assert.Equal(Secret, Decrypt(persisted.EncryptedCredential!));
    }

    private async Task<HttpClient> ClientForAsync(UserRole recordedRole, string tokenRole, bool active = true) =>
        (await ClientAndIdForAsync(recordedRole, tokenRole, active)).Client;

    private async Task<(HttpClient Client, Guid UserId)> ClientAndIdForAsync(UserRole recordedRole, string tokenRole, bool active)
    {
        Guid userId;
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTimeOffset.UtcNow;
            var user = User.Create($"oauth-{Guid.NewGuid():N}@example.com", "Pessoa de Teste", passwordHash: null, now, recordedRole);
            if (!active)
            {
                user.Deactivate(now);
            }

            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();
            userId = user.Id;
        }

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            TestIssuerTokens.ForClient(factory.Services, IdentityClients.PanelClientId, userId.ToString(), tokenRole));
        return (client, userId);
    }

    private async Task<McpServer> ReadPersistedAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().McpServers.AsNoTracking().SingleAsync(server => server.Id == id);
    }

    private string Decrypt(string encrypted)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IMcpCredentialCipher>().Decrypt(encrypted);
    }

    private sealed record RawRow(string AuthType, string? OAuthClientAuthMethod);

    private sealed record RawOAuthRow(string? OAuthTokenUrl, string? OAuthClientId, string? OAuthScope, string? OAuthAudience);

    private async Task<RawOAuthRow> ReadRawOAuthAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .SqlQuery<RawOAuthRow>($"""SELECT "OAuthTokenUrl", "OAuthClientId", "OAuthScope", "OAuthAudience" FROM mcp_servers WHERE "Id" = {id}""")
            .SingleAsync();
    }
}

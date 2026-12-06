using System.Net;
using System.Net.Http.Json;
using Buteco.Api.AgentMcpBindings.Requests;
using Buteco.Api.Agents.Requests;
using Buteco.Api.Agents.Responses;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.Tests.Support;
using Buteco.Api.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests;

/// <summary>
/// O teste de conexão, a descoberta e o vínculo com o tipo OAuthClientCredentials (change
/// mcp-autenticacao-oauth-client-credentials, D5, D7, D9, D10 e D12; tarefa 5.5), com o endpoint de
/// token falso e o servidor MCP falso. O apps/api pede um token novo a cada conexão.
/// </summary>
public class McpServerOAuthConnectionTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private const string Secret = "segredo-do-cliente";
    private const string Token = "token-emitido-123";

    private readonly HttpClient _client = factory.CreateClient();

    private void Reset(string? requiredBearer = Token)
    {
        factory.TokenEndpoint.Reset();
        factory.TokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, $$"""{"access_token":"{{Token}}","token_type":"Bearer","expires_in":3600}""");
        factory.McpServerHandler.SimulateUnreachable = false;
        factory.McpServerHandler.UnreachableUrls.Clear();
        factory.McpServerHandler.RequiredHeader = null;
        factory.McpServerHandler.RespondWith = null;
        factory.McpServerHandler.ThrowOnSend = null;
        factory.McpServerHandler.AvailableTools = [new FakeMcpTool("buscar")];
        factory.McpServerHandler.RequiredBearerToken = requiredBearer;
        factory.McpServerHandler.ReceivedHeaders.Clear();
        factory.McpServerHandler.RequestedUris.Clear();
    }

    private void TokenResponds(HttpStatusCode status, string body) =>
        factory.TokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(status, body);

    private async Task<McpConnectionTestResult> TestUnsavedAsync(Action<Dictionary<string, object?>>? change = null)
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers/test", McpOAuthValidationTests.Body(change));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
    }

    private async Task<McpServerResponse> CreateAsync()
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", McpOAuthValidationTests.Body());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
    }

    private async Task<McpConnectionTestResult> RetestAsync(Guid id) =>
        (await (await _client.PostAsync($"/mcp-servers/{id}/test", content: null)).Content.ReadFromJsonAsync<McpConnectionTestResult>())!;

    [Fact]
    public async Task UnsavedTest_ObtainsTheToken_AndConnectsWithIt()
    {
        Reset();

        var result = await TestUnsavedAsync(b => b["oauthScope"] = "mcp:read");

        Assert.True(result.Success);
        var request = Assert.Single(factory.TokenEndpoint.Requests);
        Assert.Equal("cliente-1", request.BasicClientId);
        Assert.Equal(Secret, request.BasicClientSecret);
        Assert.Equal("mcp:read", request.Form["scope"]);
        Assert.Equal("https://mcp.example.com/mcp", request.Form["resource"]);
        Assert.All(factory.McpServerHandler.ReceivedHeaders, headers => Assert.Equal($"Bearer {Token}", headers["Authorization"]));
    }

    [Fact]
    public async Task SavedRetest_ObtainsANewTokenEachTime()
    {
        Reset();
        var created = await CreateAsync();

        var first = await RetestAsync(created.Id);
        var second = await RetestAsync(created.Id);

        Assert.True(first.Success);
        Assert.True(second.Success);
        Assert.Equal(2, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task AFailureFollowedByACorrection_DoesNotWait()
    {
        Reset();
        var created = await CreateAsync();
        TokenResponds(HttpStatusCode.BadRequest, """{"error":"invalid_scope"}""");

        var failed = await RetestAsync(created.Id);
        Reset();
        var corrected = await RetestAsync(created.Id);

        Assert.Equal(McpConnectionTestFailureReason.TokenRequestRejected, failed.FailureReason);
        Assert.True(corrected.Success);
        Assert.Equal(1, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task Discovery_UsesTheToken()
    {
        Reset();
        var created = await CreateAsync();

        var response = await _client.GetFromJsonAsync<McpServerToolsResponse>($"/mcp-servers/{created.Id}/tools");

        Assert.True(response!.Success);
        Assert.Contains(response.Tools!, tool => tool.Name == "buscar");
        Assert.Equal(1, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task AgentBinding_WithATokenFailure_Is502_WithoutTheSecret()
    {
        Reset();
        var created = await CreateAsync();
        var agent = await CreateAgentAsync();
        TokenResponds(HttpStatusCode.Unauthorized, $$"""{"error":"invalid_client","error_description":"{{Secret}}"}""");

        var response = await _client.PutAsJsonAsync(
            $"/agents/{agent.Id}/mcp-servers",
            new ReplaceAgentMcpServersRequest([new AgentMcpServerBindingRequest(created.Id, ["buscar"])]));
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("recusou o cliente (401, invalid_client)", raw);
        Assert.DoesNotContain(Secret, raw);
    }

    public static TheoryData<HttpStatusCode, string, McpConnectionTestFailureReason, string> TokenFailures => new()
    {
        { HttpStatusCode.ServiceUnavailable, "", McpConnectionTestFailureReason.TokenEndpointUnavailable, "Não foi possível obter o token em auth.example.com: HTTP 503. Nenhuma requisição foi feita ao servidor MCP." },
        { HttpStatusCode.TooManyRequests, "", McpConnectionTestFailureReason.TokenEndpointUnavailable, "Não foi possível obter o token em auth.example.com: HTTP 429. Nenhuma requisição foi feita ao servidor MCP." },
        { HttpStatusCode.Unauthorized, """{"error":"invalid_client"}""", McpConnectionTestFailureReason.OAuthClientRejected, "O servidor de autorização auth.example.com recusou o cliente (401, invalid_client). Nenhuma requisição foi feita ao servidor MCP." },
        { HttpStatusCode.BadRequest, """{"error":"invalid_scope"}""", McpConnectionTestFailureReason.TokenRequestRejected, "O servidor de autorização auth.example.com recusou o pedido de token (400, invalid_scope). Nenhuma requisição foi feita ao servidor MCP." },
        { HttpStatusCode.OK, """{"token_type":"Bearer"}""", McpConnectionTestFailureReason.TokenResponseInvalid, "A resposta do endpoint de token auth.example.com não pode ser usada: resposta sem access_token. Nenhuma requisição foi feita ao servidor MCP." },
    };

    [Theory]
    [MemberData(nameof(TokenFailures))]
    public async Task TokenFailures_HaveTheirReason_AndNoRequestReachesTheMcpServer(HttpStatusCode status, string body, McpConnectionTestFailureReason reason, string message)
    {
        Reset();
        TokenResponds(status, body);

        var result = await TestUnsavedAsync();

        Assert.False(result.Success);
        Assert.Equal(reason, result.FailureReason);
        Assert.Equal(message, result.Message);
        Assert.Empty(factory.McpServerHandler.RequestedUris);
        Assert.Equal(1, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task TheMcpServerRefusingTheToken_IsAccessTokenRejected()
    {
        Reset(requiredBearer: "outro-token");

        var result = await TestUnsavedAsync();

        Assert.Equal(McpConnectionTestFailureReason.AccessTokenRejected, result.FailureReason);
        Assert.Equal("O servidor MCP recusou o token obtido (HTTP 401).", result.Message);
    }

    [Fact]
    public async Task TheMcpServerUnreachable_WithTheTokenObtained_IsHostUnreachable()
    {
        Reset();
        factory.McpServerHandler.SimulateUnreachable = true;

        var result = await TestUnsavedAsync();

        Assert.Equal(McpConnectionTestFailureReason.HostUnreachable, result.FailureReason);
        Assert.Equal(1, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task ATokenEchoedByTheMcpServer_IsAbsentFromTheRawResponse()
    {
        Reset();
        factory.McpServerHandler.RespondWith = () => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent($"erro com {Token}") };

        var response = await _client.PostAsJsonAsync("/mcp-servers/test", McpOAuthValidationTests.Body());
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Contains("UnexpectedResponse", raw);
        Assert.DoesNotContain(Token, raw);
    }

    [Fact]
    public async Task TheSecret_NeverReachesTheMcpServer()
    {
        Reset();

        await TestUnsavedAsync();

        Assert.NotEmpty(factory.McpServerHandler.ReceivedHeaders);
        Assert.All(factory.McpServerHandler.ReceivedHeaders, headers => Assert.DoesNotContain(headers.Values, value => value.Contains(Secret, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ACredentialThatCannotBeDecrypted_AsksForNoToken()
    {
        Reset();
        var created = await CreateAsync();
        await ExecuteSqlAsync(created.Id, """UPDATE mcp_servers SET "EncryptedCredential" = 'nao-e-cifra' WHERE "Id" = {0}""");

        var result = await RetestAsync(created.Id);

        Assert.Equal(McpConnectionTestFailureReason.CredentialDecryptionFailed, result.FailureReason);
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task ASavedRowWithAnHttpTokenUrl_IsUnknown_AndAsksForNothing()
    {
        Reset();
        var created = await CreateAsync();
        await ExecuteSqlAsync(created.Id, """UPDATE mcp_servers SET "OAuthTokenUrl" = 'http://auth.example.com/token' WHERE "Id" = {0}""");

        var result = await RetestAsync(created.Id);

        Assert.Equal(McpConnectionTestFailureReason.Unknown, result.FailureReason);
        Assert.Equal(OAuthClientCredentialsRules.SavedConfigurationMessage("oauthTokenUrl"), result.Message);
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
        Assert.Empty(factory.McpServerHandler.RequestedUris);
    }

    private async Task ExecuteSqlAsync(Guid id, string sql)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(sql, id);
    }

    private async Task<AgentResponse> CreateAgentAsync()
    {
        var response = await _client.PostAsJsonAsync("/agents", new CreateAgentRequest($"Agente OAuth {Guid.NewGuid():N}", "Instruções.", "openai", "gpt-5.6-sol"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AgentResponse>())!;
    }
}

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Buteco.HttpToolContract;
using Buteco.Workers.HttpTools;
using Buteco.Tests.Shared;
using Buteco.Workers.Tests.HttpTools.Support;
using Buteco.Workers.Tests.Mcp.Support;
using Buteco.Workers.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using P = Buteco.Workers.Tests.HttpTools.Support.HttpToolHarness;

namespace Buteco.Workers.Tests.HttpTools;

/// <summary>
/// A chamada de uma função de Ferramenta pelo caminho de produção (AgentExecutionService, resolvedor e invocador
/// reais; change execucao-de-ferramentas, D7, D16): contra um servidor falso que lê a linha de requisição BRUTA.
/// R1–R3 da #340, a autenticação, a rede e o argumento inválido. Hosts .test ou loopback.
/// </summary>
[Collection(WorkerHostCollection.Name)]
public class HttpToolInvocationTests(WorkerPostgresFixture fixture) : IClassFixture<WorkerPostgresFixture>
{
    private readonly HttpToolHarness _harness = new(fixture.Postgres.GetConnectionString());

    private async Task<(Guid AgentId, Guid ToolId)> SeedAsync(
        string baseUrl,
        string functionName,
        string path = "/pedidos",
        string parameters = "[]",
        string method = "GET",
        string? bodySchema = null,
        string authType = "None",
        string? credential = null,
        string? authHeaderName = null,
        int? timeout = null)
    {
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(baseUrl, authType, credential, authHeaderName: authHeaderName);
        var operationId = await _harness.SeedOperationAsync(toolId, functionName, path, method, parameters, bodySchema, timeout);
        await _harness.BindAsync(agentId, operationId, functionName);
        return (agentId, toolId);
    }

    private async Task<(ScriptedChatClient Chat, Buteco.Workers.A2A.A2ATaskRecord Task, CapturingLoggerProvider Logs)> CallAsync(
        Guid agentId, string functionName, string arguments = "{}", Action<IServiceCollection>? configure = null)
    {
        var chat = new ScriptedChatClient(functionName, arguments);
        var logs = new CapturingLoggerProvider();
        using var host = _harness.BuildHost(chat, logs, configure);
        var task = await _harness.RunAsync(host, agentId).WaitAsync(TimeSpan.FromSeconds(45));
        return (chat, task, logs);
    }

    // R1: o valor do modelo vira UM segmento, e o Host é o da URL base, na linha de requisição bruta.
    [Theory]
    [InlineData("%2F", "/v1/pedidos/%252F")]
    [InlineData("..%2f", "/v1/pedidos/..%252f")]
    [InlineData("//evil.test", "/v1/pedidos/%2F%2Fevil.test")]
    [InlineData("@evil.test", "/v1/pedidos/%40evil.test")]
    [InlineData("\\", "/v1/pedidos/%5C")]
    [InlineData("a/b", "/v1/pedidos/a%2Fb")]
    [InlineData("?x=1", "/v1/pedidos/%3Fx%3D1")]
    [InlineData("#x", "/v1/pedidos/%23x")]
    [InlineData("ｅvil", "/v1/pedidos/%EF%BD%85vil")]
    [InlineData("😀", "/v1/pedidos/%F0%9F%98%80")]
    public async Task PathValueFromTheModel_IsASingleSegment_OnTheRawRequestLine(string value, string expectedTarget)
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl + "/v1", "buscar_pedido", "/pedidos/{id}",
            P.Parameters(P.Parameter("id", "Path", required: true)));

        var (chat, task, _) = await CallAsync(agentId, "buscar_pedido", JsonSerializer.Serialize(new { id = value }));

        var request = Assert.Single(server.Requests);
        Assert.Equal($"GET {expectedTarget} HTTP/1.1", request.RequestLine);
        Assert.Equal($"127.0.0.1:{server.Port}", request.Header("Host"));
        Assert.Equal("HTTP 200\n{\"ok\": true}", Assert.Single(chat.FunctionResults));
        Assert.Equal("Completed", task.State);
    }

    [Theory]
    [InlineData("..")]
    [InlineData(".")]
    public async Task DotSegmentFromTheModel_OpensNoConnection_AndIsAnInvalidArgument(string value)
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl + "/v1", "buscar_pedido", "/pedidos/{id}",
            P.Parameters(P.Parameter("id", "Path", required: true)));

        var (chat, task, logs) = await CallAsync(agentId, "buscar_pedido", JsonSerializer.Serialize(new { id = value }));

        Assert.Equal(0, server.Connections);
        Assert.Equal(
            "Argumentos inválidos para buscar_pedido; nenhuma requisição foi feita. Corrija e chame de novo:\n- id: não pode ser vazio, '.' nem '..'",
            Assert.Single(chat.FunctionResults));
        Assert.Equal("Completed", task.State);
        Assert.Equal("InvalidArguments", Assert.Single(logs.Event("HttpToolInvoked")).Values["Outcome"]);
    }

    [Fact]
    public async Task QueryFromTheModel_ComesAfterTheBaseQuery_Escaped()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl + "/v1?tenant=a", "buscar", "/pedidos",
            P.Parameters(P.Parameter("q", "Query")));

        await CallAsync(agentId, "buscar", """{"q":"São Paulo & cia"}""");

        Assert.Equal("GET /v1/pedidos?tenant=a&q=S%C3%A3o%20Paulo%20%26%20cia HTTP/1.1", Assert.Single(server.Requests).RequestLine);
    }

    // R2: CR/LF num header do modelo não abre conexão, e a sentinela não chega ao log.
    [Fact]
    public async Task HeaderWithCrLfFromTheModel_OpensNoConnection_AndNeverReachesTheLog()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar", "/pedidos",
            P.Parameters(P.Parameter("X-Cliente", "Header")));

        var (chat, _, logs) = await CallAsync(agentId, "buscar", """{"X-Cliente":"sentinela-345\r\nX-Injetado: 1"}""");

        Assert.Equal(0, server.Connections);
        Assert.EndsWith("- X-Cliente: tem caractere não permitido em header", Assert.Single(chat.FunctionResults), StringComparison.Ordinal);
        Assert.DoesNotContain("sentinela-345", logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ArgumentOverMaxLength_OpensNoConnection_AndTheTextHasNoValue()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "criar", "/pedidos", method: "POST",
            bodySchema: """{"type":"object","properties":{"nome":{"type":"string","maxLength":10}},"required":["nome"]}""");

        var (chat, _, _) = await CallAsync(agentId, "criar", """{"body":{"nome":"1sentinela-arg"}}""");

        Assert.Equal(0, server.Connections);
        Assert.Equal(
            "Argumentos inválidos para criar; nenhuma requisição foi feita. Corrija e chame de novo:\n- body.nome: no máximo 10 caracteres",
            Assert.Single(chat.FunctionResults));
    }

    [Fact]
    public async Task UndeclaredArgument_IsNotNamedInTheText()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar", "/pedidos", P.Parameters(P.Parameter("q", "Query")));

        var (chat, _, _) = await CallAsync(agentId, "buscar", """{"sentinela_extra":"x"}""");

        Assert.Equal(0, server.Connections);
        var text = Assert.Single(chat.FunctionResults);
        Assert.EndsWith("- argumentos: há argumento não declarado; use só: q", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sentinela_extra", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TextInAnIntegerParameter_SaysItMustBeAnInteger()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar", "/pedidos", P.Parameters(P.Parameter("pagina", "Query", "Integer")));

        var (chat, _, _) = await CallAsync(agentId, "buscar", """{"pagina":"5"}""");

        Assert.Equal(0, server.Connections);
        Assert.EndsWith("- pagina: deve ser integer", Assert.Single(chat.FunctionResults), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Body_IsSentAsJsonInUtf8_WithFixedValues()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "criar", "/pedidos", method: "POST",
            parameters: P.Parameters(P.Parameter("X-Versao", "Header", source: "Fixed", required: true, fixedValue: "2")),
            bodySchema: """{"type":"object","properties":{"z":{"type":"integer"},"cidade":{"type":"string"}}}""");

        await CallAsync(agentId, "criar", """{"body":{"z":1,"cidade":"São Paulo"}}""");

        var request = Assert.Single(server.Requests);
        Assert.Equal("POST /pedidos HTTP/1.1", request.RequestLine);
        Assert.Equal("""{"z":1,"cidade":"São Paulo"}""", request.BodyText);
        Assert.Equal("application/json; charset=utf-8", request.Header("Content-Type"));
        Assert.Equal("2", request.Header("X-Versao"));
        Assert.Equal("application/json", request.Header("Accept"));
    }

    [Fact]
    public async Task Bearer_SendsTheCredentialInAuthorization()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar", authType: "BearerToken", credential: "tok-bearer");

        await CallAsync(agentId, "buscar");

        Assert.Equal("Bearer tok-bearer", Assert.Single(server.Requests).Header("Authorization"));
    }

    [Fact]
    public async Task CustomHeader_SendsTheCredentialInTheHeader_AndNoAuthorization()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar", authType: "CustomHeader", credential: "tok-custom", authHeaderName: "X-Api-Key");

        await CallAsync(agentId, "buscar");

        var request = Assert.Single(server.Requests);
        Assert.Equal("tok-custom", request.Header("X-Api-Key"));
        Assert.Null(request.Header("Authorization"));
    }

    [Fact]
    public async Task None_SendsNoAuthentication()
    {
        await using var server = new RawHttpServer();
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar");

        await CallAsync(agentId, "buscar");

        Assert.Null(Assert.Single(server.Requests).Header("Authorization"));
    }

    // OAuth: o token vem do endpoint de token pelo client "HttpToolOAuthToken", e o client_secret nunca vai à API.
    [Fact]
    public async Task OAuth_CallsTheApiWithTheIssuedToken_AndNeverSendsTheClientSecret()
    {
        await using var server = new RawHttpServer();
        var tokenEndpoint = new FakeOAuthTokenEndpointHandler();
        tokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, """{"access_token":"abc","token_type":"Bearer","expires_in":3600}""");
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(server.BaseUrl, "OAuthClientCredentials", credential: "sentinela-client-secret",
            oauthTokenUrl: "https://auth.test/token", oauthClientId: "cliente", oauthMethod: "ClientSecretBasic", oauthSendResource: true);
        var operationId = await _harness.SeedOperationAsync(toolId, "buscar");
        await _harness.BindAsync(agentId, operationId, "buscar");

        var (chat, _, logs) = await CallAsync(agentId, "buscar", configure: services =>
            services.AddHttpClient(HttpToolHttpClients.OAuthTokenClientName).ConfigurePrimaryHttpMessageHandler(() => tokenEndpoint));

        var request = Assert.Single(server.Requests);
        Assert.Equal("Bearer abc", request.Header("Authorization"));
        Assert.DoesNotContain("sentinela-client-secret", request.AllText, StringComparison.Ordinal);
        Assert.Equal("HTTP 200\n{\"ok\": true}", Assert.Single(chat.FunctionResults));
        Assert.True(tokenEndpoint.Requests.Single().Form.ContainsKey("resource"));
        Assert.DoesNotContain("sentinela-client-secret", logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OAuth_TokenFailure_IsTheFixedAuthenticationText_AndNoRequestReachesTheApi()
    {
        await using var server = new RawHttpServer();
        var tokenEndpoint = new FakeOAuthTokenEndpointHandler();
        tokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.BadRequest, """{"error":"invalid_client"}""");
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(server.BaseUrl, "OAuthClientCredentials", credential: "segredo",
            oauthTokenUrl: "https://auth.test/token", oauthClientId: "cliente", oauthMethod: "ClientSecretPost", oauthSendResource: false);
        var operationId = await _harness.SeedOperationAsync(toolId, "buscar");
        await _harness.BindAsync(agentId, operationId, "buscar");

        var (chat, task, logs) = await CallAsync(agentId, "buscar", configure: services =>
            services.AddHttpClient(HttpToolHttpClients.OAuthTokenClientName).ConfigurePrimaryHttpMessageHandler(() => tokenEndpoint));

        Assert.Equal(0, server.Connections);
        Assert.Equal(HttpToolModelText.AuthenticationFailed, Assert.Single(chat.FunctionResults));
        Assert.Equal("Completed", task.State);
        Assert.Equal("AuthenticationFailed", Assert.Single(logs.Event("HttpToolInvoked")).Values["Outcome"]);
        Assert.False(tokenEndpoint.Requests.Single().Form.ContainsKey("resource"));
    }

    // Duas Ferramentas OAuth em paralelo: cada API recebe só o próprio token (cache por (HttpTool, Id)).
    [Fact]
    public async Task TwoOAuthTools_InParallel_EachApiReceivesOnlyItsOwnToken()
    {
        await using var serverA = new RawHttpServer();
        await using var serverB = new RawHttpServer();
        var tokenA = new FakeOAuthTokenEndpointHandler();
        tokenA.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, """{"access_token":"token-a","token_type":"Bearer","expires_in":3600}""");
        var tokenB = new FakeOAuthTokenEndpointHandler();
        tokenB.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, """{"access_token":"token-b","token_type":"Bearer","expires_in":3600}""");
        var router = new Buteco.Workers.Tests.Mcp.McpOAuthTokenCacheTests.ByHostFactory(new Dictionary<string, FakeOAuthTokenEndpointHandler>
        {
            ["auth-a.test"] = tokenA,
            ["auth-b.test"] = tokenB,
        });

        var agentA = await _harness.SeedAgentAsync();
        var agentB = await _harness.SeedAgentAsync();
        foreach (var (agent, server, host) in new[] { (agentA, serverA, "auth-a.test"), (agentB, serverB, "auth-b.test") })
        {
            var toolId = await _harness.SeedToolAsync(server.BaseUrl, "OAuthClientCredentials", credential: "segredo",
                oauthTokenUrl: $"https://{host}/token", oauthClientId: "cliente", oauthMethod: "ClientSecretBasic", oauthSendResource: false);
            var operationId = await _harness.SeedOperationAsync(toolId, "buscar");
            await _harness.BindAsync(agent, operationId, "buscar");
        }

        var chatA = new ScriptedChatClient("buscar");
        var chatB = new ScriptedChatClient("buscar");
        using var hostA = _harness.BuildHost(chatA, configure: services => services.AddSingleton<IHttpClientFactory>(router));
        using var hostB = _harness.BuildHost(chatB, configure: services => services.AddSingleton<IHttpClientFactory>(router));
        await Task.WhenAll(_harness.RunAsync(hostA, agentA), _harness.RunAsync(hostB, agentB));

        Assert.Equal("Bearer token-a", Assert.Single(serverA.Requests).Header("Authorization"));
        Assert.Equal("Bearer token-b", Assert.Single(serverB.Requests).Header("Authorization"));
    }

    [Fact]
    public async Task BlockedDestination_OpensNoConnection_AndIsTheFixedText()
    {
        var (agentId, _) = await SeedAsync("http://169.254.169.254", "buscar");

        var (chat, task, logs) = await CallAsync(agentId, "buscar");

        Assert.Equal(HttpToolModelText.DestinationBlocked, Assert.Single(chat.FunctionResults));
        Assert.Equal("Completed", task.State);
        Assert.Equal("DestinationBlocked", Assert.Single(logs.Event("HttpToolInvoked")).Values["Outcome"]);
    }

    [Fact]
    public async Task Redirect_IsNotFollowed_AndIsTheFixedText()
    {
        await using var other = new RawHttpServer();
        await using var server = new RawHttpServer(RawHttpServer.Bytes(307, "application/json", "{}"u8.ToArray(), ("Location", other.BaseUrl + "/x")));
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar");

        var (chat, _, _) = await CallAsync(agentId, "buscar");

        Assert.Equal(0, other.Connections);
        Assert.Equal(HttpToolModelText.Redirect(307), Assert.Single(chat.FunctionResults));
    }

    [Fact]
    public async Task ConnectionClosedWithoutResponse_IsTheNetworkFailureText()
    {
        await using var server = new RawHttpServer(RawHttpServer.CloseWithoutResponse());
        var (agentId, _) = await SeedAsync(server.BaseUrl, "buscar");

        var (chat, task, _) = await CallAsync(agentId, "buscar");

        Assert.Equal(HttpToolModelText.NetworkFailure, Assert.Single(chat.FunctionResults));
        Assert.Equal("Completed", task.State);
    }

    [Fact]
    public async Task TlsThatNeverCompletes_EndsWithinTheConnectTimeout_AsANetworkFailure()
    {
        using var silent = new SilentTlsListener();
        var (agentId, _) = await SeedAsync(silent.Url, "buscar", timeout: 30);

        var watch = Stopwatch.StartNew();
        var (chat, _, _) = await CallAsync(agentId, "buscar");
        watch.Stop();

        Assert.Equal(HttpToolModelText.NetworkFailure, Assert.Single(chat.FunctionResults));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"levou {watch.Elapsed}");
    }

    // D14: uma linha por chamada, pelo nome da função e pela Ferramenta, nunca pelo id da operação.
    [Fact]
    public async Task Invocation_IsLoggedByFunctionNameAndTool_NeverByOperationId()
    {
        await using var server = new RawHttpServer();
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(server.BaseUrl);
        var operationId = await _harness.SeedOperationAsync(toolId, "buscar_pedidos");
        await _harness.BindAsync(agentId, operationId, "buscar_pedidos");

        var (_, _, logs) = await CallAsync(agentId, "buscar_pedidos");

        var line = Assert.Single(logs.Event("HttpToolInvoked"));
        Assert.Equal("buscar_pedidos", line.Values["FunctionName"]);
        Assert.Equal(toolId, line.Values["HttpToolId"]);
        Assert.Equal(200, line.Values["Status"]);
        Assert.Equal("Delivered", line.Values["Outcome"]);
        Assert.True(line.Values.ContainsKey("DurationMs"));
        Assert.DoesNotContain(operationId.ToString(), logs.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(operationId.ToString("N"), logs.AllText, StringComparison.OrdinalIgnoreCase);
    }
}

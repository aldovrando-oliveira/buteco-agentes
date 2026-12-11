using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.Api.HttpTools.Testing;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Buteco.HttpToolContract;
using Buteco.Tests.Shared;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// O "Testar" da operação (change testar-operacao) contra o servidor falso que lê a linha HTTP bruta: o destino é sempre o
/// da Ferramenta salva (V2), a confirmação de efeito colateral, o argumento inválido, o que o operador recebe (a
/// requisição mascarada, a resposta com o limite e a omissão, o texto ao modelo), o OAuth sem cache, o log e os papéis.
/// Hosts loopback (o servidor falso) ou .test.
/// </summary>
public partial class HttpToolOperationTestTests(HttpToolOperationTestFixture factory) : IClassFixture<HttpToolOperationTestFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web);

    private async Task<HttpClient> AdminAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin)).Client;

    private async Task<(HttpClient Client, Guid UserId)> OperatorAsync() => await RecordedRoleClients.CreateAsync(factory, UserRole.Operator, UserRoleText.Operator);

    private async Task<HttpClient> ReaderAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Reader, UserRoleText.Reader)).Client;

    private async Task<Guid> CreateToolAsync(string baseUrl, string authType = "None", string? credential = null, string? authHeaderName = null,
        string? tokenUrl = null, int? timeout = null, int? responseMax = null)
    {
        var body = new Dictionary<string, object?> { ["name"] = $"Pedidos {Guid.NewGuid():N}", ["baseUrl"] = baseUrl, ["authType"] = authType };
        if (credential is not null) body["credential"] = credential;
        if (authHeaderName is not null) body["authHeaderName"] = authHeaderName;
        if (tokenUrl is not null)
        {
            body["oauthTokenUrl"] = tokenUrl;
            body["oauthClientId"] = "cliente-teste";
        }

        if (timeout is not null) body["defaultTimeoutSeconds"] = timeout;
        if (responseMax is not null) body["responseMaxCharacters"] = responseMax;
        var response = await (await AdminAsync()).PostAsJsonAsync("/http-tools", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static JsonObject Operation(string method = "GET", string path = "/pedidos/{id}", JsonArray? parameters = null, JsonNode? body = null,
        int? timeout = null, int? responseMax = null)
    {
        var operation = new JsonObject
        {
            ["method"] = method,
            ["path"] = path,
            ["functionName"] = "buscar_pedido",
            ["functionDescription"] = "Busca um pedido.",
            ["parameters"] = parameters ?? new JsonArray(Parameter("id", "Path")),
        };
        if (body is not null) operation["body"] = body;
        if (timeout is not null) operation["timeoutSeconds"] = timeout;
        if (responseMax is not null) operation["responseMaxCharacters"] = responseMax;
        return operation;
    }

    private static JsonObject Parameter(string name, string location, string source = "Model", string? fixedValue = null, bool secret = false, string type = "String") =>
        new()
        {
            ["name"] = name,
            ["location"] = location,
            ["type"] = type,
            ["source"] = source,
            ["fixedValue"] = fixedValue,
            ["secret"] = secret,
        };

    private static async Task<(HttpStatusCode Status, HttpToolOperationTestResponse? Result, JsonElement Raw)> TestAsync(
        HttpClient client, Guid toolId, JsonObject request, Guid? operationId = null)
    {
        var url = operationId is null ? $"/http-tools/{toolId}/operations/test" : $"/http-tools/{toolId}/operations/{operationId}/test";
        var response = await client.PostAsync(url, new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json"));
        var text = await response.Content.ReadAsStringAsync();
        var raw = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        var result = response.StatusCode == HttpStatusCode.OK ? raw.Deserialize<HttpToolOperationTestResponse>(Json) : null;
        return (response.StatusCode, result, raw);
    }

    private static JsonObject Request(JsonObject operation, JsonObject? arguments = null, bool? confirm = null)
    {
        var request = new JsonObject { ["operation"] = operation, ["arguments"] = arguments ?? new JsonObject { ["id"] = "42" } };
        if (confirm is not null) request["confirmSideEffects"] = confirm;
        return request;
    }

    [Fact]
    public async Task Get_ReachesTheSavedBaseUrl_AndReturnsTheThreeParts()
    {
        await using var server = new RawHttpServer(RawHttpServer.Json(200, """{"pedido": 42}"""));
        var toolId = await CreateToolAsync(server.BaseUrl + "/v1");
        var (client, _) = await OperatorAsync();

        var (status, result, _) = await TestAsync(client, toolId, Request(Operation()));

        Assert.Equal(HttpStatusCode.OK, status);
        var request = Assert.Single(server.Requests);
        Assert.Equal("GET /v1/pedidos/42 HTTP/1.1", request.RequestLine);
        Assert.Equal($"127.0.0.1:{server.Port}", request.Header("Host"));
        Assert.Equal(HttpToolOperationTestOutcome.Delivered, result!.Outcome);
        Assert.Equal("GET", result.Request!.Method);
        Assert.Equal(server.BaseUrl + "/v1/pedidos/42", result.Request.Url);
        Assert.Equal(200, result.Response!.Status);
        Assert.Equal("""{"pedido": 42}""", result.Response.Body);
        Assert.Equal("HTTP 200\n{\"pedido\": 42}", result.ModelText);
    }

    [Theory]
    [InlineData("baseUrl")]
    [InlineData("oauthTokenUrl")]
    [InlineData("authType")]
    public async Task ATestTryingToChangeTheDestination_Is400_AndNothingIsSent(string field)
    {
        await using var saved = new RawHttpServer();
        await using var other = new RawHttpServer();
        var toolId = await CreateToolAsync(saved.BaseUrl);
        var (client, _) = await OperatorAsync();

        var outside = Request(Operation());
        outside[field] = other.BaseUrl;
        var inside = Request(Operation());
        inside["operation"]![field] = other.BaseUrl;

        var (statusOutside, _, rawOutside) = await TestAsync(client, toolId, outside);
        var (statusInside, _, _) = await TestAsync(client, toolId, inside);

        Assert.Equal(HttpStatusCode.BadRequest, statusOutside);
        Assert.True(rawOutside.GetProperty("errors").TryGetProperty(field, out _));
        Assert.Equal(HttpStatusCode.BadRequest, statusInside);
        Assert.Equal(0, saved.Connections);
        Assert.Equal(0, other.Connections);
    }

    [Fact]
    public async Task AnInvalidDraft_Is400InTheOperationField_AndNothingIsSent()
    {
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();

        var (status, _, raw) = await TestAsync(client, toolId, Request(Operation(path: "/a/../b", parameters: new JsonArray())));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.True(raw.GetProperty("errors").TryGetProperty("operation.path", out _));
        Assert.Equal(0, server.Connections);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public async Task Post_WithoutTheConfirmation_Is400_AndNothingIsSent(bool? confirm)
    {
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();
        var operation = Operation("POST", "/pedidos", new JsonArray(), JsonNode.Parse("""{"type":"object","properties":{"nome":{"type":"string"}}}"""));

        var (status, _, raw) = await TestAsync(client, toolId, Request(operation, new JsonObject { ["body"] = new JsonObject { ["nome"] = "Ana" } }, confirm));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.True(raw.GetProperty("errors").TryGetProperty("confirmSideEffects", out _));
        Assert.Equal(0, server.Connections);
    }

    [Fact]
    public async Task Post_WithTheConfirmation_SendsTheBody_AndReturnsTheThreeParts()
    {
        await using var server = new RawHttpServer(RawHttpServer.Json(201, """{"id": 7}"""));
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();
        var operation = Operation("POST", "/pedidos", new JsonArray(), JsonNode.Parse("""{"type":"object","properties":{"nome":{"type":"string"}}}"""));

        var (status, result, _) = await TestAsync(client, toolId, Request(operation, new JsonObject { ["body"] = new JsonObject { ["nome"] = "Ana" } }, confirm: true));

        Assert.Equal(HttpStatusCode.OK, status);
        var request = Assert.Single(server.Requests);
        Assert.Equal("POST /pedidos HTTP/1.1", request.RequestLine);
        Assert.Equal("""{"nome":"Ana"}""", request.BodyText);
        Assert.Equal("""{"nome":"Ana"}""", result!.Request!.Body);
        Assert.Equal("HTTP 201\n{\"id\": 7}", result.ModelText);
    }

    [Fact]
    public async Task AnInvalidArgument_IsTheExecutionText_WithTheFields_AndNoConnection()
    {
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();
        var operation = Operation("POST", "/pedidos", new JsonArray(), JsonNode.Parse("""{"type":"object","properties":{"nome":{"type":"string","maxLength":10}},"required":["nome"]}"""));

        var (status, result, _) = await TestAsync(client, toolId, Request(operation, new JsonObject { ["body"] = new JsonObject { ["nome"] = "1sentinela-arg" } }, confirm: true));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(0, server.Connections);
        Assert.Equal(HttpToolOperationTestOutcome.InvalidArguments, result!.Outcome);
        Assert.Null(result.Request);
        Assert.Equal(
            "Argumentos inválidos para buscar_pedido; nenhuma requisição foi feita. Corrija e chame de novo:\n- body.nome: no máximo 10 caracteres",
            result.ModelText);
        Assert.Equal([new HttpToolOperationTestProblem("body.nome", "no máximo 10 caracteres")], result.Problems);
        Assert.DoesNotContain("sentinela-arg", JsonSerializer.Serialize(result, Json), StringComparison.Ordinal);
    }

    // V7: a credencial e o valor fixo secreto mascarados na requisição mostrada, omitidos do corpo e do texto ao modelo,
    // e fora do log; o servidor ecoa a requisição.
    [Fact]
    public async Task Sentinels_AreMaskedInTheShownRequest_OmittedFromTheBody_AndAbsentFromTheLog()
    {
        await using var server = new RawHttpServer(RawHttpServer.EchoJson());
        var toolId = await CreateToolAsync(server.BaseUrl, "BearerToken", "sentinela-cred");
        var (client, _) = await OperatorAsync();
        var operation = Operation(parameters: new JsonArray(Parameter("id", "Path"), Parameter("api_key", "Query", "Fixed", "sentinela-segredo", secret: true)));

        var (_, result, raw) = await TestAsync(client, toolId, Request(operation));

        Assert.Contains("sentinela-segredo", Assert.Single(server.Requests).RequestLine, StringComparison.Ordinal);
        Assert.Equal(server.BaseUrl + "/pedidos/42?api_key=********", result!.Request!.Url);
        Assert.Contains(result.Request.Headers, header => header is { Name: "Authorization", Value: "Bearer ********" });
        Assert.Contains("[segredo omitido]", result.Response!.Body!, StringComparison.Ordinal);
        Assert.Contains("[segredo omitido]", result.ModelText!, StringComparison.Ordinal);
        var everything = raw.GetRawText() + string.Join("\n", factory.Logs.Lines.Select(line => line.Message));
        Assert.DoesNotContain("sentinela-cred", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("sentinela-segredo", everything, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADraftOverASavedOperation_KeepsTheSavedSecret_WhenNotResent()
    {
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl);
        var admin = await AdminAsync();
        var saved = Operation(parameters: new JsonArray(Parameter("id", "Path"), Parameter("api_key", "Query", "Fixed", "segredo-gravado", secret: true)));
        var created = await admin.PostAsync($"/http-tools/{toolId}/operations", new StringContent(saved.ToJsonString(), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var operationId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var (client, _) = await OperatorAsync();
        var draft = Operation(parameters: new JsonArray(Parameter("id", "Path"), Parameter("api_key", "Query", "Fixed", null, secret: true)));

        var (status, result, _) = await TestAsync(client, toolId, Request(draft), operationId);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("GET /pedidos/42?api_key=segredo-gravado HTTP/1.1", Assert.Single(server.Requests).RequestLine);
        Assert.EndsWith("api_key=********", result!.Request!.Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServerError_ShowsTheBodyToTheOperator_AndTheModelTextIsTheFixedOne()
    {
        await using var server = new RawHttpServer(RawHttpServer.Json(500, """{"erro": "interno"}"""));
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();

        var (_, result, _) = await TestAsync(client, toolId, Request(Operation()));

        Assert.Equal(HttpToolOperationTestOutcome.ServerError, result!.Outcome);
        Assert.Equal(500, result.Response!.Status);
        Assert.Equal("""{"erro": "interno"}""", result.Response.Body);
        Assert.Equal("HTTP 500. A API respondeu com erro; a resposta não foi entregue.", result.ModelText);
    }

    [Fact]
    public async Task BinaryBody_IsNotShown()
    {
        await using var server = new RawHttpServer(RawHttpServer.Bytes(200, "application/json", [(byte)'{', 0xC3, 0x28, (byte)'}']));
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();

        var (_, result, _) = await TestAsync(client, toolId, Request(Operation()));

        Assert.Null(result!.Response!.Body);
        Assert.True(result.Response.BodyIsBinary);
        Assert.Equal(HttpToolModelText.NotJson(200), result.ModelText);
    }

    // R4 também no teste, que lê o que a execução não lê: o corpo infinito é cortado no limite, bem antes do prazo.
    [Theory]
    [InlineData(200)]
    [InlineData(500)]
    public async Task InfiniteBody_IsCutAtTheLimit_WellBeforeTheDeadline(int status)
    {
        await using var server = new RawHttpServer(InfiniteJson(status));
        var toolId = await CreateToolAsync(server.BaseUrl, timeout: 30);
        var (client, _) = await OperatorAsync();

        var watch = Stopwatch.StartNew();
        var (_, result, _) = await TestAsync(client, toolId, Request(Operation(responseMax: 1000)));
        watch.Stop();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), $"levou {watch.Elapsed}");
        Assert.Equal(new string('a', 1000), result!.Response!.Body);
        Assert.True(result.Response.BodyTruncated);
        Assert.Equal(
            status == 200 ? "HTTP 200\n" + new string('a', 1000) + "\n[resposta cortada em 1000 caracteres]" : HttpToolModelText.ServerError(500),
            result.ModelText);
    }

    [Fact]
    public async Task EndlessBinaryBody_IsDiscarded_WithoutBeingRead()
    {
        await using var server = new RawHttpServer(EndlessBytes(0xFF));
        var toolId = await CreateToolAsync(server.BaseUrl, timeout: 30);
        var (client, _) = await OperatorAsync();

        var watch = Stopwatch.StartNew();
        var (_, result, _) = await TestAsync(client, toolId, Request(Operation()));
        watch.Stop();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), $"levou {watch.Elapsed}");
        Assert.True(result!.Response!.BodyIsBinary);
        Assert.Null(result.Response.Body);
    }

    [Fact]
    public async Task BodyThatTrickles_EndsAtTheDeadline()
    {
        await using var server = new RawHttpServer(RawHttpServer.TrickleJson(TimeSpan.FromMilliseconds(500)));
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();

        var watch = Stopwatch.StartNew();
        var (_, result, _) = await TestAsync(client, toolId, Request(Operation(timeout: 2)));
        watch.Stop();

        Assert.Equal(HttpToolOperationTestOutcome.Timeout, result!.Outcome);
        Assert.Equal("A chamada não foi concluída: a API não respondeu em 2 segundos.", result.ModelText);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(12), $"levou {watch.Elapsed}");
    }

    [Fact]
    public async Task Redirect_IsNotFollowed()
    {
        await using var other = new RawHttpServer();
        await using var server = new RawHttpServer(RawHttpServer.Bytes(307, "application/json", "{}"u8.ToArray(), ("Location", other.BaseUrl + "/x")));
        var toolId = await CreateToolAsync(server.BaseUrl);
        var (client, _) = await OperatorAsync();

        var (_, result, _) = await TestAsync(client, toolId, Request(Operation()));

        Assert.Equal(0, other.Connections);
        Assert.Equal(HttpToolModelText.Redirect(307), result!.ModelText);
    }

    [Fact]
    public async Task BlockedDestination_OpensNoConnection()
    {
        var toolId = await CreateToolAsync("http://169.254.169.254");
        var (client, _) = await OperatorAsync();

        var (_, result, _) = await TestAsync(client, toolId, Request(Operation()));

        Assert.Equal(HttpToolOperationTestOutcome.DestinationBlocked, result!.Outcome);
        Assert.Null(result.Request);
        Assert.Equal(HttpToolModelText.DestinationBlocked, result.ModelText);
    }

    [Fact]
    public async Task CustomHeader_SendsTheCredentialInTheHeader_AndShowsItMasked()
    {
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl, "CustomHeader", "tok-custom", "X-Api-Key");
        var (client, _) = await OperatorAsync();

        var (_, result, _) = await TestAsync(client, toolId, Request(Operation()));

        var request = Assert.Single(server.Requests);
        Assert.Equal("tok-custom", request.Header("X-Api-Key"));
        Assert.Null(request.Header("Authorization"));
        Assert.Contains(result!.Request!.Headers, header => header is { Name: "X-Api-Key", Value: "********" });
    }

    // D8: token novo a cada teste, sem cache; o client_secret não vai à API.
    [Fact]
    public async Task OAuth_TwoTestsInARow_AskForTwoTokens()
    {
        await using var server = new RawHttpServer();
        factory.TokenEndpoint.Reset();
        var issued = 0;
        factory.TokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK,
            $$"""{"access_token":"token-{{Interlocked.Increment(ref issued)}}","token_type":"Bearer","expires_in":3600}""");
        var toolId = await CreateToolAsync(server.BaseUrl, "OAuthClientCredentials", "sentinela-client-secret", tokenUrl: "https://auth.exemplo.test/token");
        var (client, _) = await OperatorAsync();

        var (_, first, _) = await TestAsync(client, toolId, Request(Operation()));
        await TestAsync(client, toolId, Request(Operation()));

        Assert.Equal(2, factory.TokenEndpoint.RequestCount);
        Assert.Equal(["Bearer token-1", "Bearer token-2"], server.Requests.Select(request => request.Header("Authorization")));
        Assert.All(server.Requests, request => Assert.DoesNotContain("sentinela-client-secret", request.AllText, StringComparison.Ordinal));
        Assert.Contains(first!.Request!.Headers, header => header is { Name: "Authorization", Value: "Bearer ********" });
    }

    [Fact]
    public async Task OAuth_TokenFailure_IsTheAuthenticationText_AndNothingReachesTheApi()
    {
        await using var server = new RawHttpServer();
        factory.TokenEndpoint.Reset();
        factory.TokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.BadRequest, """{"error":"invalid_client"}""");
        var toolId = await CreateToolAsync(server.BaseUrl, "OAuthClientCredentials", "segredo", tokenUrl: "https://auth.exemplo.test/token");
        var (client, _) = await OperatorAsync();

        var (_, result, _) = await TestAsync(client, toolId, Request(Operation()));

        Assert.Equal(0, server.Connections);
        Assert.Equal(HttpToolOperationTestOutcome.AuthenticationFailed, result!.Outcome);
        Assert.Equal(HttpToolModelText.AuthenticationFailed, result.ModelText);
    }

    // D10: uma linha por teste, com quem testou, sem o id da operação; nada vai a task.
    [Fact]
    public async Task TheTest_IsLoggedWithTheUser_WithoutTheOperationId_AndCreatesNoTask()
    {
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl);
        var admin = await AdminAsync();
        var created = await admin.PostAsync($"/http-tools/{toolId}/operations", new StringContent(Operation().ToJsonString(), Encoding.UTF8, "application/json"));
        var operationId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var (client, userId) = await OperatorAsync();
        var tasksBefore = await CountTasksAsync();

        await TestAsync(client, toolId, Request(Operation()), operationId);

        var line = Assert.Single(factory.Logs.Lines, entry => entry.EventId.Name == "HttpToolOperationTested" && entry.Message.Contains(toolId.ToString(), StringComparison.Ordinal));
        Assert.Contains(userId.ToString(), line.Message, StringComparison.Ordinal);
        Assert.Contains("buscar_pedido", line.Message, StringComparison.Ordinal);
        Assert.Contains("Delivered", line.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(factory.Logs.Lines, entry => entry.Message.Contains(operationId.ToString(), StringComparison.OrdinalIgnoreCase));
        Assert.Equal(tasksBefore, await CountTasksAsync());
    }

    [Fact]
    public async Task Roles_AdminAndOperatorTest_TheReaderIs403_AndNothingIsSent()
    {
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl);
        var admin = await AdminAsync();
        var created = await admin.PostAsync($"/http-tools/{toolId}/operations", new StringContent(Operation().ToJsonString(), Encoding.UTF8, "application/json"));
        var operationId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        foreach (var operationRoute in new Guid?[] { null, operationId })
        {
            Assert.Equal(HttpStatusCode.OK, (await TestAsync(admin, toolId, Request(Operation()), operationRoute)).Status);
            Assert.Equal(HttpStatusCode.OK, (await TestAsync((await OperatorAsync()).Client, toolId, Request(Operation()), operationRoute)).Status);
            var reader = await ReaderAsync();
            var url = operationRoute is null ? $"/http-tools/{toolId}/operations/test" : $"/http-tools/{toolId}/operations/{operationRoute}/test";
            var refused = await reader.PostAsync(url, new StringContent(Request(Operation()).ToJsonString(), Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        Assert.Equal(4, server.Requests.Count);
    }

    [Fact]
    public async Task UnknownToolOrOperation_Is404()
    {
        var (client, _) = await OperatorAsync();
        await using var server = new RawHttpServer();
        var toolId = await CreateToolAsync(server.BaseUrl);

        Assert.Equal(HttpStatusCode.NotFound, (await TestAsync(client, Guid.NewGuid(), Request(Operation()))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await TestAsync(client, toolId, Request(Operation()), Guid.NewGuid())).Status);
    }

    private async Task<long> CountTasksAsync()
    {
        using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(factory.Services);
        var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Buteco.Api.Infrastructure.AppDbContext>(scope.ServiceProvider);
        return await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.LongCountAsync(db.A2ATasks);
    }

    private static Func<RawHttpRequest, Stream, CancellationToken, Task> InfiniteJson(int status) =>
        async (_, stream, token) =>
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status} X\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"), token);
            var block = Encoding.ASCII.GetBytes(new string('a', 8192));
            while (!token.IsCancellationRequested)
            {
                await stream.WriteAsync(block, token);
            }
        };

    private static Func<RawHttpRequest, Stream, CancellationToken, Task> EndlessBytes(byte value) =>
        async (_, stream, token) =>
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 X\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"), token);
            var block = new byte[8192];
            Array.Fill(block, value);
            while (!token.IsCancellationRequested)
            {
                await stream.WriteAsync(block, token);
            }
        };
}

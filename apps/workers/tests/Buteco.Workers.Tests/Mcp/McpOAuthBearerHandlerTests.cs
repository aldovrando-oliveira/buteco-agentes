using System.Net;
using Buteco.Workers.Mcp;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.Mcp.OAuth;
using Buteco.Workers.Tests.Mcp.Support;
using Buteco.Workers.OutboundAuth;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Client;

namespace Buteco.Workers.Tests.Mcp;

/// <summary>
/// O <c>OAuthBearerHandler</c> com o cliente MCP real do SDK (change
/// mcp-autenticacao-oauth-client-credentials, D5, D8 e D11; tarefa 8.6): um token por servidor, a
/// renovação no meio da sessão, o token sem <c>expires_in</c> e os quatro casos de 401 e 403.
/// </summary>
public class McpOAuthBearerHandlerTests
{
    private const string Secret = "segredo-do-cliente";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-30T12:00:00Z"));
    private readonly Dictionary<string, FakeOAuthTokenEndpointHandler> _endpoints = new(StringComparer.OrdinalIgnoreCase);
    private readonly FakeMcpServerHttpMessageHandler _mcp = new();
    private int _issued;

    private OAuthTokenCache Cache() =>
        new(new OAuthTokenClient(new McpOAuthTokenCacheTests.ByHostFactory(_endpoints), _time, new OAuthTokenSchedule()), new OAuthTokenSchedule(), _time);

    private FakeOAuthTokenEndpointHandler Endpoint(string host = "auth.example.com", int? expiresIn = 900)
    {
        var endpoint = new FakeOAuthTokenEndpointHandler();
        var expires = expiresIn is null ? string.Empty : $",\"expires_in\":{expiresIn}";
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, $$"""{"access_token":"{{host}}-token-{{Interlocked.Increment(ref _issued)}}","token_type":"Bearer"{{expires}}}""");
        _endpoints[host] = endpoint;
        return endpoint;
    }

    private string Server(Func<string, string?, HttpStatusCode?>? authorize = null)
    {
        var url = $"https://fake-mcp-{Guid.NewGuid():N}.test/mcp";
        _mcp.ConfigureServer(url, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("buscar")], Authorize = authorize });
        return url;
    }

    private async Task<McpClient> ConnectAsync(OAuthTokenCache cache, McpServer server, string url)
    {
        var factory = new McpTransportFactory(new NoClientFactory(), new FixedHandlerFactory(_mcp), cache);
        var configuration = new OAuthClientCredentialsConfiguration(url, server.OAuthTokenUrl!, server.OAuthClientId!, null, OAuthClientAuthMethod.ClientSecretBasic, null, true);
        var transport = factory.BuildOAuthTransport(McpOAuthTargets.From(server, configuration), url, Secret, "teste-oauth");
        return await McpClient.CreateAsync(transport, McpTransportFactory.BuildClientOptions());
    }

    private static Task CallAsync(McpClient client) => client.CallToolAsync("buscar", new Dictionary<string, object?>()).AsTask();

    private List<string?> CallBearers(string url) =>
        _mcp.BearersReceivedBy(url).Where(entry => entry.Method == "tools/call").Select(entry => entry.Bearer).ToList();

    [Fact]
    public async Task EachServer_ReceivesItsOwnToken()
    {
        Endpoint("auth-a.example.com");
        Endpoint("auth-b.example.com");
        var cache = Cache();
        var urlA = Server();
        var urlB = Server();
        var serverA = McpServerStub.OAuth(url: urlA, tokenUrl: "https://auth-a.example.com/token");
        var serverB = McpServerStub.OAuth(url: urlB, tokenUrl: "https://auth-b.example.com/token");

        await Task.WhenAll(
            Task.Run(async () => { await using var client = await ConnectAsync(cache, serverA, urlA); await client.ListToolsAsync(); }),
            Task.Run(async () => { await using var client = await ConnectAsync(cache, serverB, urlB); await client.ListToolsAsync(); }));

        Assert.All(_mcp.BearersReceivedBy(urlA), entry => Assert.StartsWith("auth-a.example.com-token-", entry.Bearer));
        Assert.All(_mcp.BearersReceivedBy(urlB), entry => Assert.StartsWith("auth-b.example.com-token-", entry.Bearer));
    }

    [Fact]
    public async Task ATokenThatExpiresMidSession_IsRenewedForTheNextRequest_InTheSameSession()
    {
        var endpoint = Endpoint(expiresIn: 120);
        var cache = Cache();
        var url = Server();
        var server = McpServerStub.OAuth(url: url);

        await using var client = await ConnectAsync(cache, server, url);
        await client.ListToolsAsync();
        var beforeExpiry = _mcp.BearersReceivedBy(url).Last().Bearer;
        _time.Advance(TimeSpan.FromSeconds(61));
        await CallAsync(client);

        Assert.Equal(2, endpoint.RequestCount);
        Assert.NotEqual(beforeExpiry, CallBearers(url).Single());
    }

    [Fact]
    public async Task WithoutExpiresIn_TheSessionKeepsItsToken_UntilTheFirst401()
    {
        var endpoint = Endpoint(expiresIn: null);
        var cache = Cache();
        var calls = 0;
        var url = Server((method, _) => method == "tools/call" && Interlocked.Increment(ref calls) == 3 ? HttpStatusCode.Unauthorized : null);
        var server = McpServerStub.OAuth(url: url);

        await using var client = await ConnectAsync(cache, server, url);
        await client.ListToolsAsync();
        await CallAsync(client);
        await CallAsync(client);
        await CallAsync(client);

        var bearers = CallBearers(url);
        Assert.Equal(4, bearers.Count);
        Assert.Equal(bearers[0], bearers[1]);
        Assert.Equal(bearers[0], bearers[2]);
        Assert.NotEqual(bearers[2], bearers[3]);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task A401WithACachedToken_IsRepeatedOnce_WithANewToken()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        string? revoked = null;
        var url = Server((method, bearer) => method == "tools/call" && bearer == revoked ? HttpStatusCode.Unauthorized : null);
        var server = McpServerStub.OAuth(url: url);
        await using (var warm = await ConnectAsync(cache, server, url))
        {
            await warm.ListToolsAsync();
            revoked = _mcp.BearersReceivedBy(url).Last().Bearer;
        }

        await using var client = await ConnectAsync(cache, server, url);
        await CallAsync(client);

        var bearers = CallBearers(url);
        Assert.Equal(2, bearers.Count);
        Assert.Equal(revoked, bearers[0]);
        Assert.NotEqual(revoked, bearers[1]);
        Assert.Equal(2, endpoint.RequestCount);
    }

    // O servidor recusa todo token: cada requisição que o SDK faz sai uma única vez, com um token
    // pedido para ela (o handler não repete; o que o SDK tenta de novo é dele), e a resolução
    // seguinte pede outro (D11).
    [Fact]
    public async Task A401WithAFreshToken_IsNotRepeated_AndTheNextResolutionAsksAgain()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var url = Server((_, _) => HttpStatusCode.Unauthorized);
        var server = McpServerStub.OAuth(url: url);

        await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(cache, server, url));
        var firstAttempt = _mcp.HeadersReceivedBy(url).Select(headers => headers["Authorization"]).ToList();
        var firstTokens = endpoint.RequestCount;
        await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(cache, server, url));

        Assert.NotEmpty(firstAttempt);
        Assert.Equal(firstAttempt.Count, firstAttempt.Distinct().Count());
        Assert.Equal(firstAttempt.Count, firstTokens);
        Assert.True(endpoint.RequestCount > firstTokens);
    }

    [Fact]
    public async Task A403_IsNotRepeated_AndTheNextRequestGetsANewToken()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var forbidden = 0;
        var url = Server((method, _) => method == "tools/call" && Interlocked.Increment(ref forbidden) == 1 ? HttpStatusCode.Forbidden : null);
        var server = McpServerStub.OAuth(url: url);

        await using var client = await ConnectAsync(cache, server, url);
        await Assert.ThrowsAnyAsync<Exception>(() => CallAsync(client));
        await CallAsync(client);

        var bearers = CallBearers(url);
        Assert.Equal(2, bearers.Count);
        Assert.NotEqual(bearers[0], bearers[1]);
        Assert.Equal(2, endpoint.RequestCount);
    }

    // Em unidade, sem o SDK (13.10b e 13.16b): o SDK tenta de novo por conta própria, e só aqui se
    // vê o que é do handler.
    [Fact]
    public async Task TheHandler_DoesNotRepeatARequestMadeWithAFreshToken()
    {
        Endpoint();
        var cache = Cache();
        var server = McpServerStub.OAuth();
        var inner = new ScriptedInner(_ => HttpStatusCode.Unauthorized);
        using var invoker = Invoker(cache, server, inner);

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, server.Url) { Content = new StringContent("{}") }, CancellationToken.None);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Single(inner.Bearers);
    }

    [Fact]
    public async Task ARefusedFreshToken_LeavesTheCache()
    {
        Endpoint();
        var cache = Cache();
        var server = McpServerStub.OAuth();
        var first = new ScriptedInner(_ => HttpStatusCode.Unauthorized);
        using (var invoker = Invoker(cache, server, first))
        {
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, server.Url) { Content = new StringContent("{}") }, CancellationToken.None);
        }

        var second = new ScriptedInner(_ => HttpStatusCode.OK);
        using (var invoker = Invoker(cache, server, second))
        {
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, server.Url) { Content = new StringContent("{}") }, CancellationToken.None);
        }

        Assert.NotEqual(first.Bearers.Single(), second.Bearers.First());
    }

    // Parte 2 do fechamento, item 1 (D11): o token da repetição é recém-obtido; recusado com 401 ou
    // 403, sai do cache, e não há segunda repetição.
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ARefusedRetry_DiscardsTheNewToken_AndDoesNotRepeatAgain(HttpStatusCode refusal)
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var server = McpServerStub.OAuth();
        // Depois do token guardado: o primeiro envio dele recebe 401 (o que provoca a repetição), e
        // a repetição recebe a recusa do caso.
        var refuseAfterPriming = false;
        string? primed = null;
        var inner = new ScriptedInner(bearer =>
            !refuseAfterPriming ? HttpStatusCode.OK
            : bearer == primed ? HttpStatusCode.Unauthorized
            : refusal);
        using (var invoker = Invoker(cache, server, inner))
        {
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, server.Url) { Content = new StringContent("{}") }, CancellationToken.None);
        }

        primed = inner.Bearers.Single();
        refuseAfterPriming = true;
        HttpResponseMessage response;
        using (var invoker = Invoker(cache, server, inner))
        {
            response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, server.Url) { Content = new StringContent("{}") }, CancellationToken.None);
        }

        Assert.Equal(refusal, response.StatusCode);
        Assert.Equal(3, inner.Bearers.Count);
        Assert.Equal(primed, inner.Bearers[1]);
        var retried = inner.Bearers[2];
        Assert.NotEqual(primed, retried);
        Assert.Equal(2, endpoint.RequestCount);

        refuseAfterPriming = false;
        using (var invoker = Invoker(cache, server, inner))
        {
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, server.Url) { Content = new StringContent("{}") }, CancellationToken.None);
        }

        Assert.Equal(3, endpoint.RequestCount);
        Assert.NotEqual(retried, inner.Bearers[3]);
    }

    private static HttpMessageInvoker Invoker(OAuthTokenCache cache, McpServer server, HttpMessageHandler inner) =>
        new(new OAuthBearerHandler(
            McpOAuthTargets.From(server, new OAuthClientCredentialsConfiguration(server.Url, server.OAuthTokenUrl!, server.OAuthClientId!, null, OAuthClientAuthMethod.ClientSecretBasic, null, true)),
            Secret,
            cache) { InnerHandler = inner });

    private sealed class ScriptedInner(Func<string?, HttpStatusCode> respond) : HttpMessageHandler
    {
        public List<string?> Bearers { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var bearer = request.Headers.Authorization?.Parameter;
            Bearers.Add(bearer);
            return Task.FromResult(new HttpResponseMessage(respond(bearer)));
        }
    }

    private sealed class NoClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("O tipo OAuth não usa o client nomeado direto.");
    }

    // O handler do factory é compartilhado e não pode ser descartado com o embrulho (tarefa 1.1).
    private sealed class FixedHandlerFactory(HttpMessageHandler inner) : IHttpMessageHandlerFactory
    {
        public HttpMessageHandler CreateHandler(string name) => new NonDisposing(inner);

        private sealed class NonDisposing(HttpMessageHandler inner) : DelegatingHandler(inner)
        {
            protected override void Dispose(bool disposing)
            {
            }
        }
    }
}

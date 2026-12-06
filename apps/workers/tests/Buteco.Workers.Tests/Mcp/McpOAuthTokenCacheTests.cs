using System.Net;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.Mcp.OAuth;
using Buteco.Workers.Tests.Mcp.Support;
using Buteco.Workers.OutboundAuth;
using Microsoft.Extensions.Time.Testing;

namespace Buteco.Workers.Tests.Mcp;

/// <summary>
/// O cache de token por servidor do apps/workers (change mcp-autenticacao-oauth-client-credentials,
/// D9; tarefa 7.6): margem de renovação, impressão da configuração, token sem <c>expires_in</c> fora do
/// cache, pedido único sob concorrência e espera depois de falha, com <see cref="FakeTimeProvider"/>.
/// </summary>
public class McpOAuthTokenCacheTests
{
    private const string Secret = "segredo-do-cliente";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-30T12:00:00Z"));
    private readonly Dictionary<string, FakeOAuthTokenEndpointHandler> _endpoints = new(StringComparer.OrdinalIgnoreCase);
    private int _issued;

    private OAuthTokenCache Cache() =>
        new(new OAuthTokenClient(new ByHostFactory(_endpoints), _time, new OAuthTokenSchedule()), new OAuthTokenSchedule(), _time);

    private FakeOAuthTokenEndpointHandler Endpoint(string host = "auth.example.com", int? expiresIn = 900)
    {
        var endpoint = new FakeOAuthTokenEndpointHandler();
        var expires = expiresIn is null ? string.Empty : $",\"expires_in\":{expiresIn}";
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, $$"""{"access_token":"token-{{Interlocked.Increment(ref _issued)}}","token_type":"Bearer"{{expires}}}""");
        _endpoints[host] = endpoint;
        return endpoint;
    }

    private static OAuthClientCredentialsConfiguration Config(McpServer server) =>
        new(server.Url, server.OAuthTokenUrl!, server.OAuthClientId!, server.OAuthScope, server.OAuthClientAuthMethod!.Value, server.OAuthAudience, server.OAuthSendResource ?? true);

    private static Task<OAuthTokenLease> GetAsync(OAuthTokenCache cache, McpServer server) =>
        cache.GetAsync(McpOAuthTargets.From(server, Config(server)), Secret, CancellationToken.None);

    [Fact]
    public async Task TwoExecutions_OneRequest()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var server = McpServerStub.OAuth();

        var first = await GetAsync(cache, server);
        var second = await GetAsync(cache, server);

        Assert.Equal(1, endpoint.RequestCount);
        Assert.Equal(first.AccessToken, second.AccessToken);
        Assert.False(first.FromCache);
        Assert.True(second.FromCache);
    }

    [Theory]
    [InlineData(900, 839, 841)]
    [InlineData(60, 29, 31)]
    public async Task TheRenewalMargin_IsMin60sOrHalfTheValidity(int expiresIn, int reused, int renewed)
    {
        var endpoint = Endpoint(expiresIn: expiresIn);
        var cache = Cache();
        var server = McpServerStub.OAuth();
        await GetAsync(cache, server);

        _time.Advance(TimeSpan.FromSeconds(reused));
        var atReused = await GetAsync(cache, server);
        _time.Advance(TimeSpan.FromSeconds(renewed - reused));
        var atRenewed = await GetAsync(cache, server);

        Assert.True(atReused.FromCache);
        Assert.False(atRenewed.FromCache);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task ALongExpiresIn_IsUsedAsInformed()
    {
        var endpoint = Endpoint(expiresIn: 86400);
        var cache = Cache();
        var server = McpServerStub.OAuth();
        await GetAsync(cache, server);

        _time.Advance(TimeSpan.FromSeconds(3601));
        var later = await GetAsync(cache, server);
        _time.Advance(TimeSpan.FromSeconds(86339 - 3601));
        var muchLater = await GetAsync(cache, server);

        Assert.True(later.FromCache);
        Assert.True(muchLater.FromCache);
        Assert.Equal(1, endpoint.RequestCount);
    }

    [Theory]
    [InlineData("scope")]
    [InlineData("audience")]
    [InlineData("resource")]
    [InlineData("secret")]
    public async Task AnEditedConfiguration_DoesNotReuseTheToken(string change)
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var id = Guid.NewGuid();
        await GetAsync(cache, McpServerStub.OAuth(id));

        var edited = change switch
        {
            "scope" => McpServerStub.OAuth(id, scope: "mcp:write"),
            "audience" => McpServerStub.OAuth(id, audience: "https://api.exemplo.com"),
            "resource" => McpServerStub.OAuth(id, sendResource: false),
            _ => McpServerStub.OAuth(id, encryptedCredential: "cifra-2"),
        };
        var after = await GetAsync(cache, edited);

        Assert.False(after.FromCache);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task WithoutExpiresIn_EachExecutionAsksForItsOwn()
    {
        var endpoint = Endpoint(expiresIn: null);
        var cache = Cache();
        var server = McpServerStub.OAuth();

        var first = await GetAsync(cache, server);
        var second = await GetAsync(cache, server);

        Assert.False(first.Cacheable);
        Assert.False(second.FromCache);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task TenSimultaneousExecutions_OneRequest()
    {
        var endpoint = Endpoint();
        var release = new TaskCompletionSource();
        endpoint.Hold = release.Task;
        var cache = Cache();
        var server = McpServerStub.OAuth();

        var leases = Enumerable.Range(0, 10).Select(_ => Task.Run(() => GetAsync(cache, server))).ToList();
        while (endpoint.RequestCount == 0)
        {
            await Task.Delay(10);
        }

        // As dez estão esperando: uma no endpoint, nove no semáforo.
        await Task.Delay(100);
        Assert.All(leases, lease => Assert.False(lease.IsCompleted));
        release.SetResult();
        var tokens = await Task.WhenAll(leases);

        Assert.Equal(1, endpoint.RequestCount);
        Assert.Single(tokens.Select(token => token.AccessToken).Distinct());
    }

    [Fact]
    public async Task TwoServers_DoNotWaitForEachOther()
    {
        var slow = Endpoint("auth-lento.example.com");
        slow.Hold = new TaskCompletionSource().Task;
        var fast = Endpoint("auth-rapido.example.com");
        var cache = Cache();

        var blocked = GetAsync(cache, McpServerStub.OAuth(tokenUrl: "https://auth-lento.example.com/token"));
        while (slow.RequestCount == 0)
        {
            await Task.Delay(10);
        }

        var other = await GetAsync(cache, McpServerStub.OAuth(tokenUrl: "https://auth-rapido.example.com/token")).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(blocked.IsCompleted);
        Assert.Equal(1, fast.RequestCount);
        Assert.NotNull(other.AccessToken);
    }

    [Fact]
    public async Task AfterAFailure_TheSameFingerprintWaits10Seconds()
    {
        var endpoint = Endpoint();
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.Unauthorized, """{"error":"invalid_client"}""");
        var cache = Cache();
        var server = McpServerStub.OAuth();

        var first = await Assert.ThrowsAsync<OAuthTokenException>(() => GetAsync(cache, server));
        _time.Advance(TimeSpan.FromSeconds(5));
        var second = await Assert.ThrowsAsync<OAuthTokenException>(() => GetAsync(cache, server));
        _time.Advance(TimeSpan.FromSeconds(6));
        await Assert.ThrowsAsync<OAuthTokenException>(() => GetAsync(cache, server));

        Assert.Equal("OAuthClientRejected", first.Reason);
        Assert.Equal("OAuthClientRejected", second.Reason);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task ACorrectedConfiguration_DoesNotWait()
    {
        var endpoint = Endpoint();
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.Unauthorized, """{"error":"invalid_client"}""");
        var cache = Cache();
        var id = Guid.NewGuid();
        await Assert.ThrowsAsync<OAuthTokenException>(() => GetAsync(cache, McpServerStub.OAuth(id)));

        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, """{"access_token":"novo","token_type":"Bearer","expires_in":900}""");
        var corrected = await GetAsync(cache, McpServerStub.OAuth(id, encryptedCredential: "cifra-corrigida"));

        Assert.Equal("novo", corrected.AccessToken);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task ALate401_DoesNotDropANewerToken()
    {
        Endpoint();
        var cache = Cache();
        var server = McpServerStub.OAuth();
        var old = await GetAsync(cache, server);
        cache.Invalidate(new OAuthTargetKey(McpOAuthTargets.Catalog, server.Id), old.AccessToken);
        var renewed = await GetAsync(cache, server);

        cache.Invalidate(new OAuthTargetKey(McpOAuthTargets.Catalog, server.Id), old.AccessToken);
        var after = await GetAsync(cache, server);

        Assert.True(after.FromCache);
        Assert.Equal(renewed.AccessToken, after.AccessToken);
    }

    internal sealed class ByHostFactory(IReadOnlyDictionary<string, FakeOAuthTokenEndpointHandler> endpoints) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Router(endpoints), disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };

        private sealed class Router(IReadOnlyDictionary<string, FakeOAuthTokenEndpointHandler> endpoints) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                new HttpMessageInvoker(endpoints[request.RequestUri!.Host], disposeHandler: false).SendAsync(request, cancellationToken);
        }
    }
}

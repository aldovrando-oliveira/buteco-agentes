using System.Net;
using Buteco.Workers.OutboundAuth;
using Buteco.Workers.Tests.Mcp;
using Buteco.Workers.Tests.Mcp.Support;
using Microsoft.Extensions.Time.Testing;

namespace Buteco.Workers.Tests.OutboundAuth;

/// <summary>
/// A chave do cache de token tem o catálogo (change autenticacao-de-saida-compartilhada, D8 e D10):
/// dois alvos com o mesmo id e catálogos diferentes não dividem token, e descartar o token de um não
/// derruba o do outro.
/// </summary>
public class OAuthTokenCacheTargetTests
{
    private const string Secret = "segredo-do-cliente";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-30T12:00:00Z"));
    private readonly Dictionary<string, FakeOAuthTokenEndpointHandler> _endpoints = new(StringComparer.OrdinalIgnoreCase);
    private int _issued;

    private OAuthTokenCache Cache() =>
        new(new OAuthTokenClient(new McpOAuthTokenCacheTests.ByHostFactory(_endpoints), _time, new OAuthTokenSchedule()), new OAuthTokenSchedule(), _time);

    private FakeOAuthTokenEndpointHandler Endpoint()
    {
        var endpoint = new FakeOAuthTokenEndpointHandler();
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, $$"""{"access_token":"token-{{Interlocked.Increment(ref _issued)}}","token_type":"Bearer","expires_in":900}""");
        _endpoints["auth.example.com"] = endpoint;
        return endpoint;
    }

    // A mesma configuração e a mesma impressão: só o catálogo da chave muda.
    private static OAuthTarget Target(string catalog, Guid id) =>
        new(
            new OAuthTargetKey(catalog, id),
            new OAuthClientCredentialsConfiguration("https://alvo.example.com/api", "https://auth.example.com/oauth/token", "cliente-1", null, OAuthClientAuthMethod.ClientSecretBasic, null, false),
            "impressao-1");

    [Fact]
    public async Task SameIdInTwoCatalogs_GetDistinctTokens()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var id = Guid.NewGuid();

        var first = await cache.GetAsync(Target("CatalogoA", id), Secret, CancellationToken.None);
        var second = await cache.GetAsync(Target("CatalogoB", id), Secret, CancellationToken.None);

        Assert.False(second.FromCache);
        Assert.NotEqual(first.AccessToken, second.AccessToken);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task InvalidatingOneCatalog_KeepsTheOther()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var id = Guid.NewGuid();
        var a = await cache.GetAsync(Target("CatalogoA", id), Secret, CancellationToken.None);
        var b = await cache.GetAsync(Target("CatalogoB", id), Secret, CancellationToken.None);

        cache.Invalidate(new OAuthTargetKey("CatalogoA", id), a.AccessToken);
        var afterA = await cache.GetAsync(Target("CatalogoA", id), Secret, CancellationToken.None);
        var afterB = await cache.GetAsync(Target("CatalogoB", id), Secret, CancellationToken.None);

        Assert.False(afterA.FromCache);
        Assert.True(afterB.FromCache);
        Assert.Equal(b.AccessToken, afterB.AccessToken);
        Assert.Equal(3, endpoint.RequestCount);
    }

    // A espera de 10 s depois de falha também é por chave: a falha de um catálogo não faz o outro
    // falhar na hora.
    [Fact]
    public async Task AFailureInOneCatalog_DoesNotMakeTheOtherWait()
    {
        var endpoint = Endpoint();
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.Unauthorized, """{"error":"invalid_client"}""");
        var cache = Cache();
        var id = Guid.NewGuid();
        await Assert.ThrowsAsync<OAuthTokenException>(() => cache.GetAsync(Target("CatalogoA", id), Secret, CancellationToken.None));

        await Assert.ThrowsAsync<OAuthTokenException>(() => cache.GetAsync(Target("CatalogoB", id), Secret, CancellationToken.None));

        Assert.Equal(2, endpoint.RequestCount);
    }
}

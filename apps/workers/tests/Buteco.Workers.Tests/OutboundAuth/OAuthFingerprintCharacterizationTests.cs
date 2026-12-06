using System.Net;
using System.Reflection;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.Mcp.OAuth;
using Buteco.Workers.OutboundAuth;
using Buteco.Workers.Tests.Mcp;
using Buteco.Workers.Tests.Mcp.Support;
using Microsoft.Extensions.Time.Testing;

namespace Buteco.Workers.Tests.OutboundAuth;

/// <summary>
/// Caracterização da impressão da configuração no cache de token (change
/// autenticacao-de-saida-compartilhada, D8 e D10). A impressão é calculada sobre os campos crus da
/// linha, não sobre a configuração já aparada: dois casos em que a configuração do pedido sai igual
/// e a linha não. Escritos e rodados verdes na árvore de antes da extração; descrevem o
/// comportamento de hoje, que a extração mantém.
/// </summary>
public class OAuthFingerprintCharacterizationTests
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

    // Como o McpToolSetResolver monta a configuração do pedido: aparada, com o resource ausente
    // como true.
    private Task<OAuthTokenLease> GetAsync(OAuthTokenCache cache, McpServer server) =>
        cache.GetAsync(
            McpOAuthTargets.From(server, new OAuthClientCredentialsConfiguration(server.Url.Trim(), server.OAuthTokenUrl!.Trim(), server.OAuthClientId!.Trim(), server.OAuthScope, server.OAuthClientAuthMethod!.Value, server.OAuthAudience, server.OAuthSendResource ?? true)),
            Secret,
            CancellationToken.None);

    [Fact]
    public async Task OnlyEdgeSpacesInTheTokenUrl_DoNotReuseTheToken()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var id = Guid.NewGuid();
        await GetAsync(cache, McpServerStub.OAuth(id, tokenUrl: "https://auth.example.com/oauth/token"));

        var after = await GetAsync(cache, McpServerStub.OAuth(id, tokenUrl: " https://auth.example.com/oauth/token "));

        Assert.False(after.FromCache);
        Assert.Equal(2, endpoint.RequestCount);
    }

    [Fact]
    public async Task ResourceFromNullToTrue_DoesNotReuseTheToken()
    {
        var endpoint = Endpoint();
        var cache = Cache();
        var id = Guid.NewGuid();
        var before = McpServerStub.OAuth(id);
        typeof(McpServer).GetProperty(nameof(McpServer.OAuthSendResource), BindingFlags.Public | BindingFlags.Instance)!.SetValue(before, null);
        await GetAsync(cache, before);

        var after = await GetAsync(cache, McpServerStub.OAuth(id, sendResource: true));

        Assert.False(after.FromCache);
        Assert.Equal(2, endpoint.RequestCount);
    }
}

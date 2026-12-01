using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Buteco.Workers.Mcp.Entities;

namespace Buteco.Workers.Mcp.OAuth;

/// <summary>Um token entregue pelo cache, e de onde veio (D11 decide a repetição pelo 401 com isso).</summary>
public readonly record struct McpOAuthTokenLease(string AccessToken, bool FromCache, bool Cacheable);

/// <summary>
/// O token por servidor no processo do apps/workers (change mcp-autenticacao-oauth-client-credentials,
/// D9): uma entrada por <c>McpServer.Id</c>, com a impressão da configuração usada no pedido;
/// reaproveitada enquanto faltar mais que <c>min(60 s, validade / 2)</c>. Um pedido único por servidor
/// sob concorrência (um semáforo por servidor, com reconferência), e uma espera de 10 s depois de
/// falha, por servidor e impressão. Token sem <c>expires_in</c> não entra: ele vale só para a sessão
/// que o pediu (D8). Nada é persistido.
/// </summary>
public sealed class McpOAuthTokenCache(McpOAuthTokenClient tokenClient, McpOAuthTokenSchedule schedule, TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();
    private readonly ConcurrentDictionary<Guid, Failure> _failures = new();

    /// <summary>A impressão da linha usada no pedido (D9): toda mudança da configuração ou do secret a troca.</summary>
    public static string Fingerprint(McpServer server)
    {
        var text = string.Join('\n',
            server.Url, server.OAuthTokenUrl, server.OAuthClientId, server.OAuthScope,
            server.OAuthClientAuthMethod?.ToString(), server.OAuthAudience, server.OAuthSendResource?.ToString(), server.EncryptedCredential);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>
    /// O token do servidor: do cache, quando servir; senão, um pedido novo, único entre as chamadas
    /// simultâneas do mesmo servidor. Uma falha recente com a mesma impressão falha na hora.
    /// </summary>
    public async Task<McpOAuthTokenLease> GetAsync(McpServer server, McpOAuthConfiguration configuration, string clientSecret, CancellationToken cancellationToken)
    {
        var fingerprint = Fingerprint(server);
        if (TryServe(server.Id, fingerprint) is { } cached)
        {
            return cached;
        }

        var gate = _locks.GetOrAdd(server.Id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            // Reconferência: quem esperou recebe o token que o primeiro pediu.
            if (TryServe(server.Id, fingerprint) is { } servedAfterWait)
            {
                return servedAfterWait;
            }

            if (_failures.TryGetValue(server.Id, out var failure) && failure.Fingerprint == fingerprint && timeProvider.GetUtcNow() < failure.Until)
            {
                throw new McpOAuthTokenException(failure.Exception.Reason, failure.Exception.TokenHost, failure.Exception.TokenStatus, failure.Exception.NetworkCategory);
            }

            McpOAuthToken token;
            try
            {
                token = await tokenClient.RequestAsync(configuration, clientSecret, cancellationToken);
            }
            catch (McpOAuthTokenException exception)
            {
                _failures[server.Id] = new Failure(fingerprint, timeProvider.GetUtcNow() + schedule.FailureBackoff, exception);
                throw;
            }

            _failures.TryRemove(server.Id, out _);
            if (token.ExpiresInSeconds is not { } seconds)
            {
                _entries.TryRemove(server.Id, out _);
                return new McpOAuthTokenLease(token.AccessToken, FromCache: false, Cacheable: false);
            }

            var validity = TimeSpan.FromSeconds(seconds);
            _entries[server.Id] = new Entry(fingerprint, token.AccessToken, timeProvider.GetUtcNow() + validity, McpOAuthTokenSchedule.RenewalMargin(validity));
            return new McpOAuthTokenLease(token.AccessToken, FromCache: false, Cacheable: true);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Descarta a entrada do servidor só se o token dela ainda for este: um 401 atrasado não derruba um token novo (V12).</summary>
    public void Invalidate(Guid serverId, string accessToken)
    {
        if (_entries.TryGetValue(serverId, out var entry) && entry.AccessToken == accessToken)
        {
            _entries.TryRemove(new KeyValuePair<Guid, Entry>(serverId, entry));
        }
    }

    private McpOAuthTokenLease? TryServe(Guid serverId, string fingerprint)
    {
        if (!_entries.TryGetValue(serverId, out var entry))
        {
            return null;
        }

        // Configuração editada: a entrada sai antes de qualquer uso.
        if (entry.Fingerprint != fingerprint)
        {
            _entries.TryRemove(new KeyValuePair<Guid, Entry>(serverId, entry));
            return null;
        }

        return timeProvider.GetUtcNow() < entry.ExpiresAt - entry.Margin
            ? new McpOAuthTokenLease(entry.AccessToken, FromCache: true, Cacheable: true)
            : null;
    }

    private sealed record Entry(string Fingerprint, string AccessToken, DateTimeOffset ExpiresAt, TimeSpan Margin);

    private sealed record Failure(string Fingerprint, DateTimeOffset Until, McpOAuthTokenException Exception);
}

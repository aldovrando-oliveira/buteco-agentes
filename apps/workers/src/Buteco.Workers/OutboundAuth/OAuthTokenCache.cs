using System.Collections.Concurrent;

namespace Buteco.Workers.OutboundAuth;

/// <summary>Um token entregue pelo cache, e de onde veio (D11 decide a repetição pelo 401 com isso).</summary>
public readonly record struct OAuthTokenLease(string AccessToken, bool FromCache, bool Cacheable);

/// <summary>
/// O token por alvo no processo do apps/workers (change mcp-autenticacao-oauth-client-credentials,
/// D9; generalizado pela change autenticacao-de-saida-compartilhada, D8): uma entrada por
/// <see cref="OAuthTargetKey"/>, com a impressão da configuração usada no pedido; reaproveitada
/// enquanto faltar mais que <c>min(60 s, validade / 2)</c>. Um pedido único por alvo sob concorrência
/// (um semáforo por alvo, com reconferência), e uma espera de 10 s depois de falha, por alvo e
/// impressão. Um singleton só, para todo catálogo. Token sem <c>expires_in</c> não entra: ele vale só para a sessão
/// que o pediu (D8). Nada é persistido.
/// </summary>
public sealed class OAuthTokenCache(OAuthTokenClient tokenClient, OAuthTokenSchedule schedule, TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<OAuthTargetKey, Entry> _entries = new();
    private readonly ConcurrentDictionary<OAuthTargetKey, SemaphoreSlim> _locks = new();
    private readonly ConcurrentDictionary<OAuthTargetKey, Failure> _failures = new();

    /// <summary>
    /// O token do alvo: do cache, quando servir; senão, um pedido novo, único entre as chamadas
    /// simultâneas do mesmo alvo. Uma falha recente com a mesma impressão falha na hora.
    /// </summary>
    public async Task<OAuthTokenLease> GetAsync(OAuthTarget target, string clientSecret, CancellationToken cancellationToken)
    {
        var key = target.Key;
        var fingerprint = target.Fingerprint;
        if (TryServe(key, fingerprint) is { } cached)
        {
            return cached;
        }

        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            // Reconferência: quem esperou recebe o token que o primeiro pediu.
            if (TryServe(key, fingerprint) is { } servedAfterWait)
            {
                return servedAfterWait;
            }

            if (_failures.TryGetValue(key, out var failure) && failure.Fingerprint == fingerprint && timeProvider.GetUtcNow() < failure.Until)
            {
                throw new OAuthTokenException(failure.Exception.Reason, failure.Exception.TokenHost, failure.Exception.TokenStatus, failure.Exception.NetworkCategory);
            }

            OAuthToken token;
            try
            {
                token = await tokenClient.RequestAsync(target.Configuration, clientSecret, cancellationToken, target.TokenHttpClientName);
            }
            catch (OAuthTokenException exception)
            {
                _failures[key] = new Failure(fingerprint, timeProvider.GetUtcNow() + schedule.FailureBackoff, exception);
                throw;
            }

            _failures.TryRemove(key, out _);
            if (token.ExpiresInSeconds is not { } seconds)
            {
                _entries.TryRemove(key, out _);
                return new OAuthTokenLease(token.AccessToken, FromCache: false, Cacheable: false);
            }

            var validity = TimeSpan.FromSeconds(seconds);
            _entries[key] = new Entry(fingerprint, token.AccessToken, timeProvider.GetUtcNow() + validity, OAuthTokenSchedule.RenewalMargin(validity));
            return new OAuthTokenLease(token.AccessToken, FromCache: false, Cacheable: true);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Descarta a entrada do alvo só se o token dela ainda for este: um 401 atrasado não derruba um token novo (V12).</summary>
    public void Invalidate(OAuthTargetKey key, string accessToken)
    {
        if (_entries.TryGetValue(key, out var entry) && entry.AccessToken == accessToken)
        {
            _entries.TryRemove(new KeyValuePair<OAuthTargetKey, Entry>(key, entry));
        }
    }

    private OAuthTokenLease? TryServe(OAuthTargetKey key, string fingerprint)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            return null;
        }

        // Configuração editada: a entrada sai antes de qualquer uso.
        if (entry.Fingerprint != fingerprint)
        {
            _entries.TryRemove(new KeyValuePair<OAuthTargetKey, Entry>(key, entry));
            return null;
        }

        return timeProvider.GetUtcNow() < entry.ExpiresAt - entry.Margin
            ? new OAuthTokenLease(entry.AccessToken, FromCache: true, Cacheable: true)
            : null;
    }

    private sealed record Entry(string Fingerprint, string AccessToken, DateTimeOffset ExpiresAt, TimeSpan Margin);

    private sealed record Failure(string Fingerprint, DateTimeOffset Until, OAuthTokenException Exception);
}

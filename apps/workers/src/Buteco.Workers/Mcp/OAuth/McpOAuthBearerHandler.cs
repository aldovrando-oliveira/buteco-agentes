using System.Net;
using System.Net.Http.Headers;
using Buteco.Workers.Mcp.Entities;

namespace Buteco.Workers.Mcp.OAuth;

/// <summary>
/// Anexa o access token de UM servidor a cada requisição da sessão MCP dele (change
/// mcp-autenticacao-oauth-client-credentials, D5), e trata o 401 e o 403 do servidor MCP (D11):
///
/// <list type="bullet">
/// <item>401 com token do cache, ou guardado nesta sessão: descarta o token, pede um novo e repete a
/// requisição uma vez, com uma mensagem nova que copia método, URI, headers (menos Authorization) e
/// o mesmo <c>Content</c> (reenviável, tarefa 1.3);</item>
/// <item>401 com token obtido para esta mesma requisição: descarta, sem repetir;</item>
/// <item>403: descarta, sem repetir;</item>
/// <item>401 ou 403 na repetição: descarta o token usado nela, sem segunda repetição.</item>
/// </list>
///
/// O token sem <c>expires_in</c> não entra no cache: fica só aqui, até o primeiro 401 ou o fim da
/// sessão (D8). Um embrulho por transporte: o token de um servidor nunca alcança outro.
/// </summary>
public sealed class McpOAuthBearerHandler(McpServer server, McpOAuthConfiguration configuration, string clientSecret, McpOAuthTokenCache cache) : DelegatingHandler
{
    private string? _sessionToken;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var (token, source) = await ObtainAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            Discard(token);
            return response;
        }

        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        Discard(token);
        if (source == Source.Fresh)
        {
            return response;
        }

        // Uma repetição só, para a URI da própria requisição: os clientes MCP não seguem redirect
        // (D16), então o 401 é dela.
        var (newToken, _) = await ObtainAsync(cancellationToken);
        var retry = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Content = request.Content,
            Version = request.Version,
            VersionPolicy = request.VersionPolicy,
        };
        foreach (var header in request.Headers)
        {
            if (!string.Equals(header.Key, "Authorization", StringComparison.OrdinalIgnoreCase))
            {
                retry.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", newToken);
        response.Dispose();
        var retried = await base.SendAsync(retry, cancellationToken);

        // O token da repetição é recém-obtido: recusado, sai do cache como qualquer token novo
        // recusado (D11), e a resposta segue sem nova tentativa.
        if (retried.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            Discard(newToken);
        }

        return retried;
    }

    private async Task<(string Token, Source Source)> ObtainAsync(CancellationToken cancellationToken)
    {
        if (_sessionToken is { } kept)
        {
            return (kept, Source.Session);
        }

        var lease = await cache.GetAsync(server, configuration, clientSecret, cancellationToken);
        if (!lease.Cacheable)
        {
            _sessionToken = lease.AccessToken;
        }

        return (lease.AccessToken, lease.FromCache ? Source.Cache : Source.Fresh);
    }

    private void Discard(string token)
    {
        cache.Invalidate(server.Id, token);
        if (_sessionToken == token)
        {
            _sessionToken = null;
        }
    }

    private enum Source
    {
        Cache,
        Session,
        Fresh,
    }
}

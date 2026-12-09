using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Buteco.OutboundDestinations;

namespace Buteco.Workers.OutboundAuth;

/// <summary>
/// A configuração do pedido de token de um alvo (change mcp-autenticacao-oauth-client-credentials, D3).
/// <see cref="TargetUrl"/> é a URL de onde sai o <c>resource</c>; <see cref="SendResource"/> já vem
/// resolvido por quem monta (change autenticacao-de-saida-compartilhada, D8).
/// </summary>
public sealed record OAuthClientCredentialsConfiguration(
    string TargetUrl,
    string TokenUrl,
    string ClientId,
    string? Scope,
    OAuthClientAuthMethod ClientAuthMethod,
    string? Audience,
    bool SendResource);

/// <summary>O token obtido, com a validade informada (nula quando o servidor não informa).</summary>
public sealed record OAuthToken(string AccessToken, int? ExpiresInSeconds);

/// <summary>
/// O pedido de token e a leitura da resposta (change mcp-autenticacao-oauth-client-credentials, D8 e
/// D12). A falha sai como <see cref="OAuthTokenException"/>, com o motivo do D12.
///
/// <para>
/// DUPLICAÇÃO REGISTRADA (D14): cópia de apps/api (McpServers/OAuth/McpOAuthTokenClient.cs), com o
/// mesmo pedido e a mesma classificação. Aqui a falha vira exceção, para o servidor sair do conjunto
/// pela degradação que já existe; lá, um resultado com a mensagem da tela. O acordo entre os dois é o
/// teste de compatibilidade em tests/CrossAppTaskStoreCompatibility.Tests.
/// </para>
/// </summary>
public sealed class OAuthTokenClient(IHttpClientFactory httpClientFactory, TimeProvider timeProvider, OAuthTokenSchedule schedule)
{
    public const string HttpClientName = "McpOAuthToken";

    private static readonly string[] RegisteredErrors =
    [
        "invalid_request", "invalid_client", "invalid_grant", "unauthorized_client", "unsupported_grant_type", "invalid_scope", "invalid_target",
    ];

    // httpClientName: o client nomeado do pedido de token, que vem do alvo (OAuthTarget.TokenHttpClientName;
    // change execucao-de-ferramentas, D7). O padrão é o do MCP, o único consumidor antes das Ferramentas.
    public async Task<OAuthToken> RequestAsync(OAuthClientCredentialsConfiguration configuration, string clientSecret, CancellationToken cancellationToken, string httpClientName = HttpClientName)
    {
        var host = new Uri(configuration.TokenUrl, UriKind.Absolute).Authority;

        using var request = BuildRequest(configuration, clientSecret);
        using var deadline = new CancellationTokenSource(schedule.RequestDeadline, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);

        int status;
        string body;
        try
        {
            var client = httpClientFactory.CreateClient(httpClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, linked.Token);
            status = (int)response.StatusCode;
            body = await response.Content.ReadAsStringAsync(linked.Token);
        }
        catch (Exception exception) when (DestinationBlockedException.FindIn(exception) is not null)
        {
            // Antes de qualquer classificação de rede (D12).
            throw new OAuthTokenException("TokenEndpointBlocked", host);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OAuthTokenException("TokenEndpointUnavailable", host, networkCategory: "Timeout");
        }
        catch (HttpRequestException exception) when (exception is not OAuthTokenException)
        {
            throw new OAuthTokenException("TokenEndpointUnavailable", host, networkCategory: exception.HttpRequestError.ToString());
        }

        return Classify(status, body, host);
    }

    private static HttpRequestMessage BuildRequest(OAuthClientCredentialsConfiguration configuration, string clientSecret)
    {
        var fields = new List<KeyValuePair<string, string>> { new("grant_type", "client_credentials") };
        if (configuration.Scope is { Length: > 0 } scope)
        {
            fields.Add(new("scope", scope));
        }

        if (configuration.Audience is { Length: > 0 } audience)
        {
            fields.Add(new("audience", audience));
        }

        if (configuration.SendResource)
        {
            fields.Add(new("resource", OAuthResource.From(configuration.TargetUrl)));
        }

        var request = new HttpRequestMessage(HttpMethod.Post, configuration.TokenUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (configuration.ClientAuthMethod == OAuthClientAuthMethod.ClientSecretPost)
        {
            fields.Add(new("client_id", configuration.ClientId));
            fields.Add(new("client_secret", clientSecret));
        }
        else
        {
            var pair = FormEncode(configuration.ClientId) + ":" + FormEncode(clientSecret);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(pair)));
        }

        request.Content = new FormUrlEncodedContent(fields);
        return request;
    }

    private static string FormEncode(string value) => Uri.EscapeDataString(value).Replace("%20", "+", StringComparison.Ordinal);

    private static OAuthToken Classify(int status, string body, string host)
    {
        if (status is >= 200 and <= 299)
        {
            return ReadToken(body, host, status);
        }

        if (status is >= 300 and <= 399)
        {
            throw new OAuthTokenException("TokenResponseInvalid", host, status);
        }

        if (status is >= 400 and <= 499 && status is not 408 and not 429)
        {
            var error = ReadError(body);
            var registered = error is null ? null : RegisteredErrors.FirstOrDefault(code => string.Equals(code, error, StringComparison.Ordinal));
            var reason = registered == "invalid_client" || (status == 401 && error is null) ? "OAuthClientRejected" : "TokenRequestRejected";
            throw new OAuthTokenException(reason, host, status);
        }

        throw new OAuthTokenException("TokenEndpointUnavailable", host, status);
    }

    private static OAuthToken ReadToken(string body, string host, int status)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(body);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new OAuthTokenException("TokenResponseInvalid", host, status);
        }

        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("access_token", out var tokenElement) || tokenElement.ValueKind != JsonValueKind.String
            || tokenElement.GetString() is not { Length: > 0 } token
            || token.Any(character => character is < (char)0x21 or > (char)0x7E)
            || !root.TryGetProperty("token_type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String
            || !string.Equals(typeElement.GetString(), "Bearer", StringComparison.OrdinalIgnoreCase))
        {
            throw new OAuthTokenException("TokenResponseInvalid", host, status);
        }

        if (!root.TryGetProperty("expires_in", out var expiresElement) || expiresElement.ValueKind == JsonValueKind.Null)
        {
            return new OAuthToken(token, null);
        }

        return ReadExpiresIn(expiresElement) is { } seconds
            ? new OAuthToken(token, seconds)
            : throw new OAuthTokenException("TokenResponseInvalid", host, status);
    }

    private static int? ReadExpiresIn(JsonElement element)
    {
        long value;
        if (element.ValueKind == JsonValueKind.Number)
        {
            if (!element.TryGetInt64(out value))
            {
                return null;
            }
        }
        else if (element.ValueKind == JsonValueKind.String && element.GetString() is { Length: > 0 and <= 10 } digits && digits.All(char.IsAsciiDigit))
        {
            value = long.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);
        }
        else
        {
            return null;
        }

        return value is >= 1 and <= int.MaxValue ? (int)value : null;
    }

    private static string? ReadError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 } error
                ? error
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

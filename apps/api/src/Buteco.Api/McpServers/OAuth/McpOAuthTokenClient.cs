using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.OutboundDestinations;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.McpServers.OAuth;

/// <summary>
/// O pedido de token ao endpoint configurado e a leitura da resposta (change
/// mcp-autenticacao-oauth-client-credentials, D8 e D12). Sem cache: o apps/api pede um token novo a
/// cada conexão (D9).
///
/// <para>
/// DUPLICAÇÃO REGISTRADA (D14): a cópia em apps/workers (OutboundAuth/OAuthTokenClient.cs) faz o
/// mesmo pedido e a mesma classificação; o acordo entre as duas é o teste de compatibilidade em
/// tests/CrossAppTaskStoreCompatibility.Tests.
/// </para>
///
/// <para>
/// Da resposta, só três dados chegam à mensagem: o host da URL de token, o status HTTP e o
/// <c>error</c> quando ele é um dos códigos registrados (D8). A <c>error_description</c> é lida só para
/// decidir a frase do <c>resource</c> (D3), e nunca exibida.
/// </para>
/// </summary>
public sealed class McpOAuthTokenClient(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
{
    public const string HttpClientName = "McpOAuthToken";

    /// <summary>O prazo total do pedido: conexão, envio e resposta (D8, V7).</summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    public const string BlockedMessage = "O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita.";
    public const string ResourceHint = " Se o servidor de autorização não aceita o parâmetro resource, desligue o envio dele.";
    private const string NoMcpRequest = " Nenhuma requisição foi feita ao servidor MCP.";

    // Os seis códigos da RFC 6749 §5.2 e o invalid_target da RFC 8707 §2: só estes são exibidos, e
    // como a constante, nunca como o valor recebido (D8).
    private static readonly string[] RegisteredErrors =
    [
        "invalid_request", "invalid_client", "invalid_grant", "unauthorized_client", "unsupported_grant_type", "invalid_scope", "invalid_target",
    ];

    public async Task<McpOAuthTokenResult> RequestAsync(McpOAuthConfiguration configuration, string clientSecret, CancellationToken cancellationToken)
    {
        var host = new Uri(configuration.TokenUrl, UriKind.Absolute).Authority;

        using var request = BuildRequest(configuration, clientSecret);
        using var deadline = new CancellationTokenSource(Deadline, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, linked.Token);
            var body = await response.Content.ReadAsStringAsync(linked.Token);
            return Classify((int)response.StatusCode, body, host, configuration.SendResource);
        }
        catch (Exception exception) when (DestinationBlockedException.FindIn(exception) is not null)
        {
            // Antes de qualquer classificação de rede (D12): a recusa da guarda chega embrulhada
            // numa HttpRequestException com ConnectionError.
            return McpOAuthTokenResult.Failed(McpConnectionTestFailureReason.TokenEndpointBlocked, BlockedMessage);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Unavailable(host, "tempo esgotado (5 s)");
        }
        catch (HttpRequestException exception)
        {
            return Unavailable(host, NetworkCause(exception.HttpRequestError));
        }
    }

    private static HttpRequestMessage BuildRequest(McpOAuthConfiguration configuration, string clientSecret)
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
            fields.Add(new("resource", McpOAuthResource.From(configuration.McpServerUrl)));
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
            // RFC 6749 §2.3.1: id e secret codificados como formulário antes do Base64 (V4, medido).
            var pair = FormEncode(configuration.ClientId) + ":" + FormEncode(clientSecret);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(pair)));
        }

        request.Content = new FormUrlEncodedContent(fields);
        return request;
    }

    // A mesma codificação do FormUrlEncodedContent: percent-encoding com o espaço como "+".
    private static string FormEncode(string value) => Uri.EscapeDataString(value).Replace("%20", "+", StringComparison.Ordinal);

    internal static McpOAuthTokenResult Classify(int status, string body, string host, bool sentResource)
    {
        if (status is >= 200 and <= 299)
        {
            return ReadToken(body, host);
        }

        if (status is >= 300 and <= 399)
        {
            return Invalid(host, "redirect para outro endereço, que não é seguido");
        }

        if (status is >= 400 and <= 499 && status is not 408 and not 429)
        {
            var (error, description) = ReadError(body);
            var registered = error is null ? null : RegisteredErrors.FirstOrDefault(code => string.Equals(code, error, StringComparison.Ordinal));

            if (registered == "invalid_client" || (status == 401 && error is null))
            {
                var code = registered is null ? string.Empty : ", " + registered;
                return McpOAuthTokenResult.Failed(
                    McpConnectionTestFailureReason.OAuthClientRejected,
                    $"O servidor de autorização {host} recusou o cliente ({status}{code})." + NoMcpRequest);
            }

            var shown = registered is null ? string.Empty : ", " + registered;
            var pointsAtResource = sentResource
                && (registered == "invalid_target" || (description?.Contains("resource", StringComparison.OrdinalIgnoreCase) ?? false));
            return McpOAuthTokenResult.Failed(
                McpConnectionTestFailureReason.TokenRequestRejected,
                $"O servidor de autorização {host} recusou o pedido de token ({status}{shown})." + (pointsAtResource ? ResourceHint : string.Empty) + NoMcpRequest);
        }

        return Unavailable(host, $"HTTP {status}");
    }

    private static McpOAuthTokenResult ReadToken(string body, string host)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(body);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Invalid(host, "resposta que não é JSON");
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return Invalid(host, "resposta que não é JSON");
        }

        if (!root.TryGetProperty("access_token", out var tokenElement) || tokenElement.ValueKind != JsonValueKind.String || tokenElement.GetString() is not { Length: > 0 } token)
        {
            return Invalid(host, "resposta sem access_token");
        }

        // VCHAR (0x21–0x7E): fecha a injeção de header por CR/LF, NUL ou espaço (D8, V4).
        if (token.Any(character => character is < (char)0x21 or > (char)0x7E))
        {
            return Invalid(host, "access_token com caractere não permitido");
        }

        if (!root.TryGetProperty("token_type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String
            || !string.Equals(typeElement.GetString(), "Bearer", StringComparison.OrdinalIgnoreCase))
        {
            return Invalid(host, "token_type diferente de Bearer");
        }

        if (!root.TryGetProperty("expires_in", out var expiresElement) || expiresElement.ValueKind == JsonValueKind.Null)
        {
            return McpOAuthTokenResult.Token(token, null);
        }

        return ReadExpiresIn(expiresElement) is { } seconds
            ? McpOAuthTokenResult.Token(token, seconds)
            : Invalid(host, "expires_in inválido");
    }

    // Inteiro de 1 a 2^31 - 1, como número JSON ou string só de dígitos (RFC 6749 A.14; D8).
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

    private static (string? Error, string? Description) ReadError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return (null, null);
            }

            var error = root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            var description = root.TryGetProperty("error_description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
            return (string.IsNullOrEmpty(error) ? null : error, description);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static McpOAuthTokenResult Invalid(string host, string what) =>
        McpOAuthTokenResult.Failed(
            McpConnectionTestFailureReason.TokenResponseInvalid,
            $"A resposta do endpoint de token {host} não pode ser usada: {what}." + NoMcpRequest);

    private static McpOAuthTokenResult Unavailable(string host, string cause) =>
        McpOAuthTokenResult.Failed(
            McpConnectionTestFailureReason.TokenEndpointUnavailable,
            $"Não foi possível obter o token em {host}: {cause}." + NoMcpRequest);

    // Os textos de categoria do S2 (McpFailureClassification), com a inicial minúscula e sem o
    // ponto, porque vêm depois de dois-pontos; o de "outro erro" sem "MCP", porque aqui o servidor
    // é o de autorização (D12).
    internal static string NetworkCause(HttpRequestError error) => error switch
    {
        HttpRequestError.NameResolutionError => AsCause(McpFailureClassification.NameResolutionMessage),
        HttpRequestError.ConnectionError => AsCause(McpFailureClassification.ConnectionMessage),
        HttpRequestError.SecureConnectionError => AsCause(McpFailureClassification.SecureConnectionMessage),
        _ => AsCause(McpFailureClassification.OtherNetworkMessage.Replace(" MCP", string.Empty, StringComparison.Ordinal)),
    };

    private static string AsCause(string sentence) => char.ToLowerInvariant(sentence[0]) + sentence[1..].TrimEnd('.');
}

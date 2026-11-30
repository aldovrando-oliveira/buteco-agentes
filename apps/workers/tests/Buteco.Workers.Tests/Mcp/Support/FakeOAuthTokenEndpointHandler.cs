using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Buteco.Workers.Tests.Mcp.Support;

/// <summary>Um pedido recebido pelo endpoint de token falso, lido como um servidor de autorização o leria.</summary>
public sealed record ReceivedTokenRequest(
    HttpMethod Method,
    Uri Uri,
    IReadOnlyDictionary<string, string> Headers,
    IReadOnlyDictionary<string, string> Form,
    string? BasicClientId,
    string? BasicClientSecret);

/// <summary>
/// O endpoint de token falso (change mcp-autenticacao-oauth-client-credentials, tarefas 4.5 e 7.5; cópia do de apps/api): registra
/// cada pedido com o corpo de formulário decodificado e o Basic decodificado **como um servidor faria**
/// (Base64, depois a codificação de formulário de cada parte, RFC 6749 §2.3.1), responde por cenário,
/// conta pedidos e pode segurar a resposta. Comparar o Base64 com o que o teste montou seria circular
/// (convenção 15, sexta forma).
/// </summary>
public sealed class FakeOAuthTokenEndpointHandler : HttpMessageHandler
{
    private readonly ConcurrentQueue<ReceivedTokenRequest> _requests = new();

    public IReadOnlyList<ReceivedTokenRequest> Requests => [.. _requests];

    public int RequestCount => _requests.Count;

    /// <summary>A resposta de cada pedido. O padrão emite um token Bearer de 3600 s.</summary>
    public Func<ReceivedTokenRequest, HttpResponseMessage> Respond { get; set; } = _ => Json(HttpStatusCode.OK, """{"access_token":"token-falso","token_type":"Bearer","expires_in":3600}""");

    /// <summary>Quando posto, a resposta só sai quando a tarefa completar.</summary>
    public Task? Hold { get; set; }

    /// <summary>Quando posto, o pedido lança esta exceção em vez de responder.</summary>
    public Exception? ThrowOnSend { get; set; }

    public void Reset()
    {
        _requests.Clear();
        Respond = _ => Json(HttpStatusCode.OK, """{"access_token":"token-falso","token_type":"Bearer","expires_in":3600}""");
        Hold = null;
        ThrowOnSend = null;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var form = ParseForm(body);
        string? basicId = null;
        string? basicSecret = null;
        if (request.Headers.Authorization is { Scheme: "Basic", Parameter: { } parameter })
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(parameter));
            var colon = decoded.IndexOf(':', StringComparison.Ordinal);
            basicId = FormDecode(decoded[..colon]);
            basicSecret = FormDecode(decoded[(colon + 1)..]);
        }

        var headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase);
        if (request.Content?.Headers.ContentType is { } contentType)
        {
            headers["Content-Type"] = contentType.ToString();
        }

        var received = new ReceivedTokenRequest(request.Method, request.RequestUri!, headers, form, basicId, basicSecret);
        _requests.Enqueue(received);

        if (Hold is { } hold)
        {
            await hold.WaitAsync(cancellationToken);
        }

        if (ThrowOnSend is { } exception)
        {
            throw exception;
        }

        return Respond(received);
    }

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Length == 0
            ? []
            : body.Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(parts => FormDecode(parts[0]), parts => parts.Length > 1 ? FormDecode(parts[1]) : string.Empty);

    private static string FormDecode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));
}

using System.Net;
using System.Text;

namespace CrossAppTaskStoreCompatibility.Tests.Support;

/// <summary>
/// Endpoint de token falso do acordo api ↔ workers (change mcp-autenticacao-oauth-client-credentials,
/// tarefa 9.1): decodifica o Basic e o formulário como um servidor de autorização faria, confere o
/// <c>client_id</c>, o secret, o <c>scope</c> e o <c>resource</c> esperados, e emite um token novo por
/// pedido. Um pedido fora do esperado recebe 401 <c>invalid_client</c>, e o motivo fica registrado.
/// </summary>
public sealed class CrossAppFakeOAuthTokenEndpoint(string clientId, string clientSecret, string? scope, string resource) : HttpMessageHandler
{
    private readonly List<string> _issued = [];
    private readonly List<string> _refusals = [];

    public IReadOnlyList<string> Issued
    {
        get
        {
            lock (_issued)
            {
                return _issued.ToList();
            }
        }
    }

    public IReadOnlyList<string> Refusals
    {
        get
        {
            lock (_refusals)
            {
                return _refusals.ToList();
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var form = body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(parts => Decode(parts[0]), parts => parts.Length > 1 ? Decode(parts[1]) : string.Empty);

        string? id = null;
        string? secret = null;
        if (request.Headers.Authorization is { Scheme: "Basic", Parameter: { } parameter })
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(parameter));
            var colon = decoded.IndexOf(':', StringComparison.Ordinal);
            id = Decode(decoded[..colon]);
            secret = Decode(decoded[(colon + 1)..]);
        }

        var problem =
            form.GetValueOrDefault("grant_type") != "client_credentials" ? "grant_type"
            : id != clientId ? "client_id"
            : secret != clientSecret ? "client_secret"
            : form.GetValueOrDefault("scope") != scope ? "scope"
            : form.GetValueOrDefault("resource") != resource ? "resource"
            : null;
        if (problem is not null)
        {
            lock (_refusals)
            {
                _refusals.Add(problem);
            }

            return Json(HttpStatusCode.Unauthorized, """{"error":"invalid_client"}""");
        }

        var token = $"token-cruzado-{Guid.NewGuid():N}";
        lock (_issued)
        {
            _issued.Add(token);
        }

        return Json(HttpStatusCode.OK, $$"""{"access_token":"{{token}}","token_type":"Bearer","expires_in":3600}""");
    }

    private static string Decode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}

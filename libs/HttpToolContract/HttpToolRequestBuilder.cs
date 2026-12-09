using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Buteco.HttpToolContract;

/// <summary>
/// A requisição montada, antes da autenticação (que é de quem envia, não da lib): o verbo, a URL, os headers dos parâmetros mais <c>Accept</c>, e o
/// body em JSON UTF-8, ou nulo.
/// </summary>
public sealed record HttpToolBuiltRequest(string Method, Uri Uri, IReadOnlyList<KeyValuePair<string, string>> Headers, byte[]? Body)
{
    public const string AcceptValue = "application/json";
    public const string BodyContentType = "application/json; charset=utf-8";
}

/// <summary>Por que a montagem não produziu requisição. Com argumentos conferidos e linha reconferida, é rede de segurança.</summary>
public enum HttpToolBuildProblem
{
    None,
    PathInvalid,
    PathValueInvalid,
    ReservedHeader,
    HeaderValueInvalid,
}

/// <summary>
/// A montagem da requisição a partir da operação, dos valores fixos e dos argumentos já conferidos (change
/// execucao-de-ferramentas, D6a; R1–R3 da #340). Pura: sem rede, sem cifra, sem log.
/// </summary>
public static class HttpToolRequestBuilder
{
    // O body vai como o modelo mandou: sem escapar o que não é ASCII (a API recebe "São Paulo", e não
    // "São Paulo"). O escape relaxado só deixa de escapar o que importa em HTML, e o body não é HTML.
    private static readonly JsonSerializerOptions BodyJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static HttpToolBuiltRequest? Build(HttpToolInvocationShape operation, JsonObject arguments, out HttpToolBuildProblem problem)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(arguments);
        problem = HttpToolBuildProblem.None;

        if (!HttpToolPathGuard.IsAcceptedTemplate(operation.PathTemplate, out _))
        {
            problem = HttpToolBuildProblem.PathInvalid;
            return null;
        }

        var values = new List<(HttpToolParameterShape Shape, string Text)>();
        foreach (var parameter in operation.Parameters)
        {
            var text = parameter.Shape.Source == HttpToolParameterSource.Fixed
                ? parameter.FixedValue
                : HttpToolArguments.ScalarText(arguments[parameter.Shape.Name]);
            if (text is not null)
            {
                values.Add((parameter.Shape, text));
            }
        }

        // Path: cada {x} vira UM segmento, com tudo que não é não-reservado escapado (/, \, ?, #, %, @, espaço,
        // não-ASCII). Vazio, . e .. são recusados: codificar como %2E não basta, porque servidores decodificam
        // e normalizam.
        var path = new StringBuilder(operation.PathTemplate);
        foreach (var (shape, text) in values.Where(value => value.Shape.Location == HttpToolParameterLocation.Path))
        {
            if (text.Length == 0 || HttpToolPathGuard.IsDotSegment(text))
            {
                problem = HttpToolBuildProblem.PathValueInvalid;
                return null;
            }

            path.Replace("{" + shape.Name + "}", Uri.EscapeDataString(text));
        }

        if (path.ToString().Contains('{', StringComparison.Ordinal))
        {
            problem = HttpToolBuildProblem.PathInvalid;
            return null;
        }

        var url = new StringBuilder(HttpToolOperationUrl.Join(operation.BaseUrl, path.ToString()));
        foreach (var (shape, text) in values.Where(value => value.Shape.Location == HttpToolParameterLocation.Query))
        {
            var current = url.ToString();
            url.Append(!current.Contains('?', StringComparison.Ordinal) ? "?" : current.EndsWith('?') ? string.Empty : "&");
            url.Append(Uri.EscapeDataString(shape.Name)).Append('=').Append(Uri.EscapeDataString(text));
        }

        // Uri comum, SEM DangerousDisablePathAndQueryCanonicalization: o guarda G51 tirou a opção e nenhum caso do
        // R1 mudou na linha de requisição bruta (o .NET mantém %2F, ..%2f e os outros escapes como montados), então
        // ela não era necessária (design.md, D6a e divergências).
        if (!Uri.TryCreate(url.ToString(), UriKind.Absolute, out var uri) || !HttpToolPathGuard.StaysUnderBase(operation.BaseUrl, uri))
        {
            problem = HttpToolBuildProblem.PathInvalid;
            return null;
        }

        var headers = new List<KeyValuePair<string, string>>();
        foreach (var (shape, text) in values.Where(value => value.Shape.Location == HttpToolParameterLocation.Header))
        {
            if (HttpToolHeaderRules.IsReservedParameterHeader(shape.Name, operation.AuthHeaderName) ||
                !HttpToolHeaderRules.IsAcceptedRequestHeaderName(shape.Name))
            {
                problem = HttpToolBuildProblem.ReservedHeader;
                return null;
            }

            if (!HttpToolHeaderRules.IsHeaderSafeValue(text))
            {
                problem = HttpToolBuildProblem.HeaderValueInvalid;
                return null;
            }

            headers.Add(new(shape.Name, text));
        }

        headers.Add(new("Accept", HttpToolBuiltRequest.AcceptValue));

        byte[]? body = null;
        if (operation.HasBody && arguments[HttpToolFunctionProjection.BodyPropertyName] is { } bodyNode)
        {
            body = JsonSerializer.SerializeToUtf8Bytes(bodyNode, BodyJson);
        }

        return new HttpToolBuiltRequest(operation.Method, uri, headers, body);
    }
}

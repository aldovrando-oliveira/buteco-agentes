using System.Globalization;
using System.Text;

namespace Buteco.HttpToolContract;

/// <summary>
/// Os textos que voltam ao modelo como <b>resultado</b> da função (change execucao-de-ferramentas, D8 e D11;
/// V1 da #340). São da lib para o "Testar" (#346) mostrar exatamente o que o modelo recebe. O status HTTP
/// (um inteiro de três dígitos) entra nos textos fixos; nenhum header da resposta entra.
/// </summary>
public static class HttpToolModelText
{
    /// <summary>O que fica no lugar de um segredo da chamada ecoado pela API (D12).</summary>
    public const string SecretOmitted = "[segredo omitido]";

    public const string DestinationBlocked = "A chamada não foi feita: o destino da API não é permitido.";

    public const string AuthenticationFailed = "A chamada não foi concluída: não foi possível autenticar na API.";

    public const string NetworkFailure = "A chamada não foi concluída: falha de rede ao falar com a API.";

    /// <summary>No máximo esta quantidade de linhas de problema no texto de argumento inválido (D8).</summary>
    public const int MaxArgumentProblemLines = 10;

    public static string Delivered(int status, string body) =>
        body.Length == 0 ? Status(status) : $"{Status(status)}\n{body}";

    public static string DeliveredTruncated(int status, string body, int limit) =>
        $"{Status(status)}\n{body}\n[resposta cortada em {limit.ToString(CultureInfo.InvariantCulture)} caracteres]";

    public static string NotJson(int status) => $"{Status(status)}. A resposta não é JSON em UTF-8 e não foi entregue.";

    public static string Redirect(int status) =>
        $"{Status(status)}. A API respondeu com redirecionamento, que não é seguido; a resposta não foi entregue.";

    public static string ServerError(int status) => $"{Status(status)}. A API respondeu com erro; a resposta não foi entregue.";

    public static string Timeout(int seconds) =>
        $"A chamada não foi concluída: a API não respondeu em {seconds.ToString(CultureInfo.InvariantCulture)} {(seconds == 1 ? "segundo" : "segundos")}.";

    /// <summary>
    /// O texto de argumento inválido (D8): o nome da função, que nenhuma requisição foi feita, e uma linha por
    /// problema, só com caminhos e regras do schema; até <see cref="MaxArgumentProblemLines"/> linhas.
    /// </summary>
    public static string InvalidArguments(string functionName, IReadOnlyList<HttpToolArgumentProblem> problems)
    {
        var text = new StringBuilder()
            .Append("Argumentos inválidos para ").Append(functionName)
            .Append("; nenhuma requisição foi feita. Corrija e chame de novo:");
        foreach (var problem in problems.Take(MaxArgumentProblemLines))
        {
            text.Append("\n- ").Append(problem.Path).Append(": ").Append(problem.Rule);
        }

        if (problems.Count > MaxArgumentProblemLines)
        {
            var rest = problems.Count - MaxArgumentProblemLines;
            text.Append("\n- e mais ").Append(rest.ToString(CultureInfo.InvariantCulture)).Append(rest == 1 ? " problema" : " problemas");
        }

        return text.ToString();
    }

    private static string Status(int status) => "HTTP " + status.ToString(CultureInfo.InvariantCulture);
}

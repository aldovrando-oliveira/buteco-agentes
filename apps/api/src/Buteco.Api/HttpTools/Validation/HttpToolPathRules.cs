using Buteco.OutboundDestinations;

namespace Buteco.Api.HttpTools.Validation;

/// <summary>
/// O path da operação (change operacoes-de-ferramenta, D3; R1 da #340): relativo à URL base, sem trocar o
/// host nem sair do path da base. É lista de caracteres PERMITIDOS, e não de proibidos: o conjunto fecha
/// também os ataques que uma lista de proibidos não previu (forma codificada, equivalente Unicode). Os
/// proibidos mais prováveis têm mensagem própria, para o operador entender o motivo.
/// </summary>
public static class HttpToolPathRules
{
    public const string MissingMessage = "O path da operação é obrigatório.";
    public const string NotRelativeMessage = "O path precisa começar com / e é relativo à URL base da Ferramenta.";
    public const string DoubleSlashMessage = "O path não pode ter // (um segmento vazio trocaria o host ou o caminho da URL base).";
    public const string PercentMessage = "O path não pode ter % (caractere codificado). Escreva o caractere sem codificar.";
    public const string BackslashMessage = "O path não pode ter barra invertida (\\).";
    public const string AtMessage = "O path não pode ter @.";
    public const string QueryMessage = "O path não pode ter ?. A query vai nos parâmetros de query da operação.";
    public const string FragmentMessage = "O path não pode ter #.";
    public const string SpaceOrControlMessage = "O path não pode ter espaço, quebra de linha nem caractere de controle.";
    public const string NonAsciiMessage = "O path só aceita caracteres ASCII.";
    public const string DotSegmentMessage = "O path não pode ter os segmentos . ou .. (sairiam do caminho da URL base).";
    public const string BraceMessage = "Variável do path mal formada: use {nome}, sem chave solta nem chave dentro de chave.";

    // Os caracteres de segmento da RFC 3986 que o path aceita, fora letras e dígitos (o % e o @ ficam de
    // fora de propósito), mais a barra. As chaves são tratadas à parte, como delimitador de variável.
    private const string AllowedSymbols = "-._~!$&'()*+,;=:/";

    public static string InvalidCharacterMessage(char character) => $"O path tem um caractere não aceito: {character}.";

    public static string RepeatedVariableMessage(string name) => $"A variável {{{name}}} aparece mais de uma vez no path.";

    public static string InvalidVariableNameMessage(string name) =>
        $"O nome da variável {{{name}}} só pode ter letras, números, _, . e -, até 64 caracteres.";

    /// <summary>O path já aparado nas pontas pela lista de <see cref="McpUrlRules.TrimEdges"/>.</summary>
    public static string Trim(string? path) => McpUrlRules.TrimEdges(path);

    /// <summary>
    /// Devolve a mensagem do primeiro problema, ou nulo quando o path é aceito; em <paramref name="variables"/>,
    /// os nomes das variáveis na ordem em que aparecem.
    /// </summary>
    public static string? Validate(string path, out IReadOnlyList<string> variables)
    {
        var found = new List<string>();
        variables = found;

        if (path.Length == 0)
        {
            return MissingMessage;
        }

        if (path[0] != '/')
        {
            return NotRelativeMessage;
        }

        foreach (var character in path)
        {
            if (CharacterProblem(character) is { } problem)
            {
                return problem;
            }
        }

        // Segmentos: o texto entre duas barras. Só o ÚLTIMO pode ser vazio (a barra final, ou o path "/").
        // Só o segmento inteiro é comparado com "." e "..": o ponto dentro dele é aceito (/pedidos.json).
        var segments = path[1..].Split('/');
        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];
            if (segment.Length == 0 && index < segments.Length - 1)
            {
                return DoubleSlashMessage;
            }

            if (segment is "." or "..")
            {
                return DotSegmentMessage;
            }
        }

        return ReadVariables(path, found);
    }

    private static string? CharacterProblem(char character) => character switch
    {
        '%' => PercentMessage,
        '\\' => BackslashMessage,
        '@' => AtMessage,
        '?' => QueryMessage,
        '#' => FragmentMessage,
        '{' or '}' => null,
        _ when character <= ' ' || character == '\u007F' => SpaceOrControlMessage,
        _ when character > '\u007F' => NonAsciiMessage,
        _ when char.IsAsciiLetterOrDigit(character) || AllowedSymbols.Contains(character) => null,
        _ => InvalidCharacterMessage(character),
    };

    private static string? ReadVariables(string path, List<string> found)
    {
        var open = -1;
        for (var index = 0; index < path.Length; index++)
        {
            switch (path[index])
            {
                case '{' when open >= 0:
                case '}' when open < 0:
                    return BraceMessage;
                case '{':
                    open = index;
                    break;
                case '}':
                    var name = path[(open + 1)..index];
                    if (!HttpToolOperationRules.IsValidParameterName(name))
                    {
                        return InvalidVariableNameMessage(name);
                    }

                    if (found.Contains(name, StringComparer.Ordinal))
                    {
                        return RepeatedVariableMessage(name);
                    }

                    found.Add(name);
                    open = -1;
                    break;
            }
        }

        return open >= 0 ? BraceMessage : null;
    }
}

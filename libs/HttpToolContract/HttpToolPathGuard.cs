namespace Buteco.HttpToolContract;

/// <summary>
/// O que a execução precisa das regras do path (change execucao-de-ferramentas, D6; R1 da #340): a lista de
/// caracteres permitidos no path cadastrado, o segmento-ponto, a reconferência do path salvo e o critério do
/// R1 sobre a URL já montada. O cadastro (apps/api, <c>HttpToolPathRules</c>) usa a mesma lista e o mesmo
/// segmento-ponto, com as mensagens dele; esta classe não tem mensagem.
/// <para>
/// Nome diferente do <c>HttpToolPathRules</c> do apps/api de propósito: um arquivo de teste que importe os
/// dois namespaces não compilaria com dois tipos de mesmo nome.
/// </para>
/// </summary>
public static class HttpToolPathGuard
{
    /// <summary>
    /// Os caracteres de segmento da RFC 3986 que o path aceita, fora letras e dígitos (o <c>%</c> e o
    /// <c>@</c> ficam de fora de propósito), mais a barra. As chaves são delimitador de variável, à parte.
    /// </summary>
    public const string AllowedSymbols = "-._~!$&'()*+,;=:/";

    /// <summary>O segmento inteiro <c>.</c> ou <c>..</c>; o ponto dentro do segmento é aceito.</summary>
    public static bool IsDotSegment(string segment) => segment is "." or "..";

    /// <summary>Letra ou dígito ASCII, ou um de <see cref="AllowedSymbols"/>. Não inclui as chaves.</summary>
    public static bool IsAllowedCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || AllowedSymbols.Contains(character);

    /// <summary>
    /// Reconferência do path salvo, sem mensagem: começa com <c>/</c>; só caracteres permitidos e chaves; só o
    /// último segmento pode ser vazio; nenhum segmento-ponto; chaves bem formadas, com nome de variável válido
    /// e sem repetição. Em <paramref name="variables"/>, os nomes na ordem do path.
    /// </summary>
    public static bool IsAcceptedTemplate(string? path, out IReadOnlyList<string> variables)
    {
        var found = new List<string>();
        variables = found;
        if (string.IsNullOrEmpty(path) || path[0] != '/')
        {
            return false;
        }

        if (path.Any(character => character is not ('{' or '}') && !IsAllowedCharacter(character)))
        {
            return false;
        }

        var segments = path[1..].Split('/');
        for (var index = 0; index < segments.Length; index++)
        {
            if ((segments[index].Length == 0 && index < segments.Length - 1) || IsDotSegment(segments[index]))
            {
                return false;
            }
        }

        var open = -1;
        for (var index = 0; index < path.Length; index++)
        {
            switch (path[index])
            {
                case '{' when open >= 0:
                case '}' when open < 0:
                    return false;
                case '{':
                    open = index;
                    break;
                case '}':
                    var name = path[(open + 1)..index];
                    if (!IsValidVariableName(name) || found.Contains(name, StringComparer.Ordinal))
                    {
                        return false;
                    }

                    found.Add(name);
                    open = -1;
                    break;
            }
        }

        return open < 0;
    }

    /// <summary>O nome de parâmetro do cadastro: letras, dígitos, <c>_</c>, <c>.</c> e <c>-</c>, de 1 a 64.</summary>
    public static bool IsValidVariableName(string name) =>
        name.Length is >= 1 and <= 64 && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '.' or '-');

    /// <summary>
    /// O critério do R1 sobre a URL montada: mesmo esquema, host e porta da URL base, sem userinfo, e o path
    /// começando com o path da base seguido de <c>/</c>. É a rede de segurança da montagem: com path aceito e
    /// valores codificados, não deve falhar.
    /// </summary>
    public static bool StaysUnderBase(string baseUrl, Uri built)
    {
        var baseUri = new Uri(baseUrl, UriKind.Absolute);
        var basePath = baseUri.AbsolutePath.TrimEnd('/');
        return string.Equals(built.Scheme, baseUri.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(built.IdnHost, baseUri.IdnHost, StringComparison.OrdinalIgnoreCase)
            && built.Port == baseUri.Port
            && built.UserInfo.Length == 0
            && built.AbsolutePath.StartsWith(basePath + "/", StringComparison.Ordinal);
    }
}

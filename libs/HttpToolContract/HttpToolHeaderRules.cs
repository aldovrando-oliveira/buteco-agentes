namespace Buteco.HttpToolContract;

/// <summary>
/// Os headers que um <b>parâmetro</b> da operação não pode ter (R3 da #340) e o valor que um header aceita
/// (R2), numa lista só para o cadastro (apps/api) e a execução (apps/workers): se cada lado tivesse a sua,
/// uma operação aceita no cadastro sairia do conjunto na execução sem ninguém ter mexido nela (change
/// execucao-de-ferramentas, D6). As regras do nome do header <b>da credencial</b> continuam no apps/api
/// (<c>OutboundAuthHeaderRules</c>).
/// </summary>
public static class HttpToolHeaderRules
{
    // A lista reservada de OutboundAuthHeaderRules do apps/api (controlados pelo protocolo e pelo HTTP), mais
    // os três do R3 que lá não estão: lá, Authorization é aceito de propósito para LEVAR a credencial; aqui,
    // um parâmetro nele a sobrescreveria. Um teste do apps/api confere que a lista de lá está contida nesta.
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "Accept",
        "Last-Event-ID",
        "Host",
        "Connection",
        "Keep-Alive",
        "Proxy-Connection",
        "Transfer-Encoding",
        "TE",
        "Trailer",
        "Upgrade",
        "Expect",
        "Authorization",
        "Proxy-Authorization",
        "Cookie",
    };

    /// <summary>Os nomes reservados, sem o header da autenticação da Ferramenta (que é por Ferramenta).</summary>
    public static IReadOnlyCollection<string> ReservedParameterHeaderNames => Reserved;

    /// <summary>
    /// Reservado para parâmetro: um da lista, ou o header da autenticação <c>CustomHeader</c> da Ferramenta
    /// (<paramref name="authHeaderName"/>, nulo nos outros tipos), sem diferenciar caixa.
    /// </summary>
    public static bool IsReservedParameterHeader(string name, string? authHeaderName) =>
        Reserved.Contains(name) ||
        (authHeaderName is not null && string.Equals(name, authHeaderName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Só <c>0x20</c>–<c>0x7E</c>: sem CR, LF, controle nem fora do ASCII (a regra da #167).</summary>
    public static bool IsHeaderSafeValue(string value) => !value.Any(character => character is < ' ' or > '~');

    /// <summary>
    /// Token HTTP (RFC 9110 §5.6.2) que o .NET aceita como header de <b>requisição</b>: recusa os de conteúdo
    /// (<c>Content-Type</c>, <c>Content-Length</c>), que não podem ir em <c>HttpRequestMessage.Headers</c>.
    /// </summary>
    public static bool IsAcceptedRequestHeaderName(string? name)
    {
        if (string.IsNullOrEmpty(name) || !name.All(IsTokenChar))
        {
            return false;
        }

        using var probe = new HttpRequestMessage();
        return probe.Headers.TryAddWithoutValidation(name, "x");
    }

    private static bool IsTokenChar(char character) =>
        character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9')
            or '!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '-' or '.' or '^' or '_' or '`' or '|' or '~';
}

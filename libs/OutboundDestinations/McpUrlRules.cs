namespace Buteco.OutboundDestinations;

/// <summary>
/// O formato aceito para a URL de um servidor MCP (#317; design.md da change
/// mcp-destino-das-requisicoes, D1 e D9): URI absoluta, esquema <c>http</c> ou
/// <c>https</c>, sem usuário e senha. O <c>apps/api</c> valida no cadastro, e os dois apps
/// reconferem antes de conectar, para a linha salva antes da regra.
/// </summary>
public static class McpUrlRules
{
    public const string InvalidUrlMessage = "Informe uma URL absoluta http ou https, sem usuário e senha.";

    /// <summary>
    /// Os caracteres de espaço que saem das pontas da Url: os que o <c>Trim()</c> do .NET e o
    /// <c>trim()</c> do navegador removem EM COMUM (V10 da change mcp-edicao-servidor-url;
    /// U+0085 e U+FEFF ficam de fora porque os dois discordam neles). É a lista da regra
    /// "a Url mudou" do S1 e da validação do formato (change mcp-destino-das-requisicoes,
    /// D15): uma só, aqui. O <c>apps/frontend</c> tem a cópia dele
    /// (<c>features/mcp-servers/utils/urlChanged.ts</c>), amarrada por um teste de acordo.
    /// </summary>
    public static IReadOnlyList<char> EdgeSpaceCharacters { get; } = [(char)0x0009, (char)0x000A, (char)0x000B, (char)0x000C, (char)0x000D, (char)0x0020, (char)0x00A0, (char)0x1680, (char)0x2000, (char)0x2001, (char)0x2002, (char)0x2003, (char)0x2004, (char)0x2005, (char)0x2006, (char)0x2007, (char)0x2008, (char)0x2009, (char)0x200A, (char)0x2028, (char)0x2029, (char)0x202F, (char)0x205F, (char)0x3000];

    private static readonly char[] EdgeSpaces = [.. EdgeSpaceCharacters];

    /// <summary>
    /// A Url sem os espaços das pontas. O cadastro e a atualização gravam este valor, o
    /// teste não salvo o usa, e a conexão apara a linha salva antes desta regra (D15).
    /// </summary>
    public static string TrimEdges(string? url) => url is null ? string.Empty : url.Trim(EdgeSpaces);

    public static bool IsAccepted(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && string.IsNullOrEmpty(uri.UserInfo);
}

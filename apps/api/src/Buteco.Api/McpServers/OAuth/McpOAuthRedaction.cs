namespace Buteco.Api.McpServers.OAuth;

/// <summary>
/// Substitui o access token da sessão por <c>[redigido]</c> num texto que vai para a resposta
/// (change mcp-autenticacao-oauth-client-credentials, D10). Reconhece só o token inteiro: um
/// servidor que o ecoe em parte ou codificado escapa (limite declarado no D10). Cópia em
/// apps/workers (D14).
/// </summary>
public static class McpOAuthRedaction
{
    public const string Placeholder = "[redigido]";

    public static string? Redact(string? text, string? accessToken) =>
        text is null || string.IsNullOrEmpty(accessToken) ? text : text.Replace(accessToken, Placeholder, StringComparison.Ordinal);
}

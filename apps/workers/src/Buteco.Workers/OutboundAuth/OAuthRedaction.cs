namespace Buteco.Workers.OutboundAuth;

/// <summary>
/// Substitui o access token da sessão por <c>[redigido]</c> (change
/// mcp-autenticacao-oauth-client-credentials, D10). Cópia de apps/api, duplicação registrada (D14).
/// </summary>
public static class OAuthRedaction
{
    public const string Placeholder = "[redigido]";

    public static string? Redact(string? text, string? accessToken) =>
        text is null || string.IsNullOrEmpty(accessToken) ? text : text.Replace(accessToken, Placeholder, StringComparison.Ordinal);
}

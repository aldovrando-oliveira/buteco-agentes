namespace Buteco.Workers.OutboundAuth;

/// <summary>
/// O parâmetro <c>resource</c> do pedido de token: a URL do alvo (no MCP, a do servidor) sem query e sem fragmento,
/// com esquema e host em minúsculas (change mcp-autenticacao-oauth-client-credentials, D3). Cópia de
/// apps/api (McpServers/OAuth/McpOAuthResource.cs), duplicação registrada (D14).
/// </summary>
public static class OAuthResource
{
    public static string From(string targetUrl)
    {
        var uri = new Uri(targetUrl, UriKind.Absolute);
        return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
    }
}

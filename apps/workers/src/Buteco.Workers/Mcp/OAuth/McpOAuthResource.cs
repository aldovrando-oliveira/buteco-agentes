namespace Buteco.Workers.Mcp.OAuth;

/// <summary>
/// O parâmetro <c>resource</c> do pedido de token: a URL do servidor MCP sem query e sem fragmento,
/// com esquema e host em minúsculas (change mcp-autenticacao-oauth-client-credentials, D3). Cópia de
/// apps/api (McpServers/OAuth/McpOAuthResource.cs), duplicação registrada (D14).
/// </summary>
public static class McpOAuthResource
{
    public static string From(string mcpServerUrl)
    {
        var uri = new Uri(mcpServerUrl, UriKind.Absolute);
        return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
    }
}

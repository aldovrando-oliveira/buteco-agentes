namespace Buteco.Api.McpServers.OAuth;

/// <summary>
/// O parâmetro <c>resource</c> do pedido de token (change mcp-autenticacao-oauth-client-credentials,
/// D3): a URL do servidor MCP como <c>scheme://host[:porta]/path</c>, com esquema e host em
/// minúsculas, sem query (que pode trazer chave) e sem fragmento (RFC 8707 §2). Cópia em
/// apps/workers (Mcp/OAuth/McpOAuthResource.cs), duplicação registrada (D14).
/// </summary>
public static class McpOAuthResource
{
    public static string From(string mcpServerUrl)
    {
        var uri = new Uri(mcpServerUrl, UriKind.Absolute);
        return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
    }
}

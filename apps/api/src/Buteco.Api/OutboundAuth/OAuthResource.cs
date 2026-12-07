namespace Buteco.Api.OutboundAuth;

/// <summary>
/// O parâmetro <c>resource</c> do pedido de token (change mcp-autenticacao-oauth-client-credentials,
/// D3): a URL do alvo (a do servidor MCP, ou a URL base da Ferramenta) como
/// <c>scheme://host[:porta]/path</c>, com esquema e host em minúsculas, sem query (que pode trazer
/// chave) e sem fragmento (RFC 8707 §2). Cópia em apps/workers (OutboundAuth/OAuthResource.cs),
/// duplicação registrada (D14).
/// </summary>
public static class OAuthResource
{
    public static string From(string targetUrl)
    {
        var uri = new Uri(targetUrl, UriKind.Absolute);
        return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
    }
}

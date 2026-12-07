namespace Buteco.Api.OutboundAuth;

/// <summary>
/// A configuração do pedido de token de um alvo com <see cref="OutboundAuthType.OAuthClientCredentials"/>
/// (change mcp-autenticacao-oauth-client-credentials, D3; saiu do MCP pela change
/// catalogo-de-ferramentas, D5). <see cref="TargetUrl"/> é a URL de onde sai o <c>resource</c>: a do
/// servidor no MCP, a URL base na Ferramenta. Mesmo nome e mesmo campo da cópia do apps/workers.
/// </summary>
public sealed record OAuthClientCredentialsConfiguration(
    string TargetUrl,
    string TokenUrl,
    string ClientId,
    string? Scope,
    OAuthClientAuthMethod ClientAuthMethod,
    string? Audience,
    bool SendResource);

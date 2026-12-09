namespace Buteco.Workers.OutboundAuth;

/// <summary>
/// A chave de um alvo no cache de token (change autenticacao-de-saida-compartilhada, D8): o catálogo de
/// origem e o id. Dois cadastros de catálogos diferentes com o mesmo id não dividem token, semáforo
/// nem espera depois de falha. O catálogo é texto, definido por quem monta o alvo.
/// </summary>
public readonly record struct OAuthTargetKey(string Catalog, Guid Id);

/// <summary>
/// Um alvo do OAuth client credentials (change autenticacao-de-saida-compartilhada, D8): a chave, a
/// configuração do pedido de token, já aparada e com o <c>resource</c> resolvido, e a impressão da
/// configuração gravada, calculada pelo dono do cadastro. Toda mudança da configuração ou do secret
/// troca a impressão, e o token da impressão anterior não é reaproveitado. O secret em claro NÃO entra
/// aqui: o <c>ToString</c> gerado de um record lista todas as propriedades.
/// </summary>
// TokenHttpClientName (change execucao-de-ferramentas, D7): o HttpClient nomeado do pedido de token, por
// catálogo. Os alvos do MCP usam o padrão, "McpOAuthToken"; os das Ferramentas, "HttpToolOAuthToken".
public sealed record OAuthTarget(
    OAuthTargetKey Key,
    OAuthClientCredentialsConfiguration Configuration,
    string Fingerprint,
    string TokenHttpClientName = OAuthTokenClient.HttpClientName);

namespace Buteco.Api.OutboundAuth;

/// <summary>
/// Os motivos de falha do pedido de token (change catalogo-de-ferramentas, D5), com os MESMOS nomes
/// dos membros de <c>McpConnectionTestFailureReason</c> (change mcp-autenticacao-oauth-client-credentials,
/// D12). Não vai para o fio: cada cadastro traduz para o seu enum de resposta, por nome
/// (<c>OAuthTokenFailureReasonMappingTests</c>).
/// </summary>
public enum OAuthTokenFailureReason
{
    /// <summary>A guarda de destino recusou o endereço da URL de token antes de qualquer socket.</summary>
    TokenEndpointBlocked,

    /// <summary>O endpoint de token não respondeu, não respondeu em 5 s, ou respondeu 408, 429 ou 5xx.</summary>
    TokenEndpointUnavailable,

    /// <summary>O servidor de autorização recusou o cliente: <c>invalid_client</c>, ou 401 sem código.</summary>
    OAuthClientRejected,

    /// <summary>O servidor de autorização recusou o pedido (os demais 4xx, exceto 408 e 429).</summary>
    TokenRequestRejected,

    /// <summary>O endpoint respondeu sem um token utilizável (2xx inválido, ou 3xx não seguido).</summary>
    TokenResponseInvalid,
}

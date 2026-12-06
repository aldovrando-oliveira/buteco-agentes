namespace Buteco.Workers.OutboundAuth;

/// <summary>
/// A falha do pedido de token, com o motivo no vocabulário do resultado de teste do apps/api (change
/// mcp-autenticacao-oauth-client-credentials, D11 e D12), o status HTTP quando houve resposta e a
/// categoria de rede quando não houve. Deriva de <see cref="HttpRequestException"/> para atravessar o
/// transporte do SDK como uma falha de requisição. A mensagem não traz o secret, a
/// <c>error_description</c> nem o endereço resolvido, e nenhuma exceção interna é anexada.
/// </summary>
public sealed class OAuthTokenException(string reason, string tokenHost, int? tokenStatus = null, string? networkCategory = null)
    : HttpRequestException($"O pedido de token falhou ({reason}) em {tokenHost}.")
{
    public string Reason { get; } = reason;

    public string TokenHost { get; } = tokenHost;

    public int? TokenStatus { get; } = tokenStatus;

    public string? NetworkCategory { get; } = networkCategory;
}

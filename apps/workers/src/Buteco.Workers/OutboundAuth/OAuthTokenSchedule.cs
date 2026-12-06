namespace Buteco.Workers.OutboundAuth;

/// <summary>
/// Os prazos do token no apps/workers (change mcp-autenticacao-oauth-client-credentials, D8 e D9):
/// a margem de renovação, a espera depois de falha e o prazo total do pedido. Constantes, sem
/// configuração (docs/configuration.md).
/// </summary>
public sealed class OAuthTokenSchedule
{
    /// <summary>O prazo total do pedido de token: conexão, envio e resposta.</summary>
    public TimeSpan RequestDeadline { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Depois de uma falha, pedidos com a mesma impressão falham na hora por este tempo.</summary>
    public TimeSpan FailureBackoff { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>O token é reaproveitado enquanto faltar mais que min(60 s, validade / 2) para vencer.</summary>
    public static TimeSpan RenewalMargin(TimeSpan validity) =>
        TimeSpan.FromTicks(Math.Min(TimeSpan.FromSeconds(60).Ticks, validity.Ticks / 2));
}

namespace Buteco.OutboundDestinations;

/// <summary>
/// A guarda recusou o destino antes de abrir qualquer socket (D2). A mensagem traz só a
/// categoria, nunca os endereços resolvidos (D5): quem a exibir não vira consulta ao DNS
/// interno da instalação. O <c>HttpClient</c> a entrega como <c>InnerException</c> de uma
/// <c>HttpRequestException</c> (V3); <see cref="FindIn"/> a encontra na cadeia.
/// </summary>
public sealed class DestinationBlockedException(DestinationCategory category)
    : Exception($"Destino recusado pela política de destino (categoria {category}).")
{
    public DestinationCategory Category { get; } = category;

    public static DestinationBlockedException? FindIn(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is DestinationBlockedException blocked)
            {
                return blocked;
            }
        }

        return null;
    }
}

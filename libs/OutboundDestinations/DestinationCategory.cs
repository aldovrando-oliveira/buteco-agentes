namespace Buteco.OutboundDestinations;

/// <summary>Como a política classifica um endereço (D4).</summary>
public enum DestinationCategory
{
    Allowed,
    AlwaysBlocked,
    Loopback,
    PrivateNetwork,
}

namespace Buteco.OutboundDestinations;

/// <summary>
/// As duas opções da política de destino (design.md da change mcp-destino-das-requisicoes,
/// D10). Cada app liga esta classe à própria configuração (<c>Mcp:Destinations</c>).
/// </summary>
public sealed class DestinationPolicyOptions
{
    /// <summary>
    /// Loopback (<c>127.0.0.0/8</c>, <c>::1</c>). Padrão <c>false</c>: num contêiner,
    /// <c>localhost</c> é o próprio app. Só o <c>appsettings.Development.json</c> liga.
    /// </summary>
    public bool AllowLoopback { get; set; }

    /// <summary>Rede privada (RFC 1918 e as demais do D4). Padrão <c>true</c>.</summary>
    public bool AllowPrivateNetwork { get; set; } = true;
}

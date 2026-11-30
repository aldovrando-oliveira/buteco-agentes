using System.Net;
using System.Net.Sockets;

namespace Buteco.OutboundDestinations;

/// <summary>
/// A classificação de um endereço IP (design.md da change mcp-destino-das-requisicoes, D4).
/// É a lista de segurança que os dois apps e a #161 aplicam a cada conexão de saída, e por
/// isso vive num lugar só (D3). Cada faixa tem a fonte ao lado.
/// </summary>
public static class DestinationPolicy
{
    // Sempre recusadas, qualquer que seja a configuração.
    private static readonly IpRange[] AlwaysBlockedV4 =
    [
        IpRange.Parse("0.0.0.0/8"),          // "this network" (RFC 6890, Destination: False)
        IpRange.Parse("169.254.0.0/16"),     // link-local (RFC 3927); metadados de AWS, Azure, GCP e OCI
        IpRange.Parse("192.0.0.0/24"),       // IETF Protocol Assignments (RFC 6890); 192.0.0.192 = Oracle Compute Classic
        IpRange.Parse("100.100.100.200/32"), // metadados do Alibaba Cloud
        IpRange.Parse("168.63.129.16/32"),   // endereço virtual da plataforma Azure (WireServer)
        IpRange.Parse("224.0.0.0/4"),        // multicast (RFC 5771)
        IpRange.Parse("240.0.0.0/4"),        // reservado, com 255.255.255.255 (RFC 1112, RFC 919)
    ];

    private static readonly IpRange[] AlwaysBlockedV6 =
    [
        IpRange.Parse("::/128"),             // não especificado (RFC 4291)
        IpRange.Parse("2001::/32"),          // Teredo (RFC 4380)
        IpRange.Parse("fe80::/10"),          // link-local (RFC 4291)
        IpRange.Parse("ff00::/8"),           // multicast (RFC 4291)
        IpRange.Parse("fd00:ec2::254/128"),  // metadados da AWS em IPv6
    ];

    private static readonly IpRange[] LoopbackV4 = [IpRange.Parse("127.0.0.0/8")]; // RFC 1122
    private static readonly IpRange LoopbackV6 = IpRange.Parse("::1/128");          // RFC 4291

    private static readonly IpRange[] PrivateV4 =
    [
        IpRange.Parse("10.0.0.0/8"),         // RFC 1918
        IpRange.Parse("172.16.0.0/12"),      // RFC 1918
        IpRange.Parse("192.168.0.0/16"),     // RFC 1918
        IpRange.Parse("100.64.0.0/10"),      // espaço compartilhado, CGNAT (RFC 6598)
        IpRange.Parse("198.18.0.0/15"),      // testes de desempenho (RFC 2544)
    ];

    private static readonly IpRange[] PrivateV6 =
    [
        IpRange.Parse("fc00::/7"),           // unique local (RFC 4193)
        IpRange.Parse("fec0::/10"),          // site-local, obsoleto (RFC 3879)
        IpRange.Parse("64:ff9b:1::/48"),     // NAT64 de uso local (RFC 8215): tradução dentro de uma rede
    ];

    private static readonly IpRange Mapped = IpRange.Parse("::ffff:0:0/96");     // RFC 4291 §2.5.5.2
    private static readonly IpRange Nat64 = IpRange.Parse("64:ff9b::/96");       // RFC 6052
    private static readonly IpRange SixToFour = IpRange.Parse("2002::/16");      // RFC 3056
    private static readonly IpRange Ipv4Compatible = IpRange.Parse("::/96");     // RFC 4291 §2.5.5.1, obsoleto

    /// <summary>
    /// O endereço em que o socket conecta: o IPv4 de um IPv4 mapeado em IPv6, e o próprio
    /// endereço nos outros casos. Um socket IPv6 não conecta num mapeado (V4); NAT64 e 6to4
    /// são destinos IPv6 de verdade e conectam como estão.
    /// </summary>
    public static IPAddress ConnectAddress(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetworkV6 && Mapped.Contains(address) ? address.MapToIPv4() : address;

    /// <summary>A categoria do endereço, pelo IPv4 que ele carrega quando carrega um.</summary>
    public static DestinationCategory Classify(IPAddress address)
    {
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return ClassifyV4(address);
        }

        if (Mapped.Contains(address) || Nat64.Contains(address))
        {
            return ClassifyV4(new IPAddress(address.GetAddressBytes()[12..16]));
        }

        if (SixToFour.Contains(address))
        {
            return ClassifyV4(new IPAddress(address.GetAddressBytes()[2..6]));
        }

        if (LoopbackV6.Contains(address))
        {
            return DestinationCategory.Loopback;
        }

        if (AlwaysBlockedV6.Any(range => range.Contains(address)) || Ipv4Compatible.Contains(address))
        {
            return DestinationCategory.AlwaysBlocked;
        }

        return PrivateV6.Any(range => range.Contains(address)) ? DestinationCategory.PrivateNetwork : DestinationCategory.Allowed;
    }

    /// <summary>Se a política, com as opções dadas, recusa a categoria.</summary>
    public static bool IsRefused(DestinationCategory category, DestinationPolicyOptions options) => category switch
    {
        DestinationCategory.AlwaysBlocked => true,
        DestinationCategory.Loopback => !options.AllowLoopback,
        DestinationCategory.PrivateNetwork => !options.AllowPrivateNetwork,
        _ => false,
    };

    private static DestinationCategory ClassifyV4(IPAddress address)
    {
        if (AlwaysBlockedV4.Any(range => range.Contains(address)))
        {
            return DestinationCategory.AlwaysBlocked;
        }

        if (LoopbackV4.Any(range => range.Contains(address)))
        {
            return DestinationCategory.Loopback;
        }

        return PrivateV4.Any(range => range.Contains(address)) ? DestinationCategory.PrivateNetwork : DestinationCategory.Allowed;
    }

    private readonly record struct IpRange(byte[] Network, int PrefixLength)
    {
        public static IpRange Parse(string cidr)
        {
            var parts = cidr.Split('/');
            return new IpRange(IPAddress.Parse(parts[0]).GetAddressBytes(), int.Parse(parts[1]));
        }

        public bool Contains(IPAddress address)
        {
            var bytes = address.GetAddressBytes();
            if (bytes.Length != Network.Length)
            {
                return false;
            }

            for (var bit = 0; bit < PrefixLength; bit++)
            {
                var index = bit / 8;
                var mask = 0x80 >> (bit % 8);
                if ((bytes[index] & mask) != (Network[index] & mask))
                {
                    return false;
                }
            }

            return true;
        }
    }
}

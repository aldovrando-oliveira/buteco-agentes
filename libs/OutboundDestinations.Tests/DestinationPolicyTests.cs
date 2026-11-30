using System.Net;

namespace Buteco.OutboundDestinations.Tests;

// Um caso por faixa do D4 (design.md da change mcp-destino-das-requisicoes), com os limites:
// o primeiro e o último endereço de cada faixa e o vizinho de fora.
public class DestinationPolicyTests
{
    [Theory]
    // sempre bloqueadas, IPv4
    [InlineData("0.0.0.0", DestinationCategory.AlwaysBlocked)]
    [InlineData("0.255.255.255", DestinationCategory.AlwaysBlocked)]
    [InlineData("1.0.0.0", DestinationCategory.Allowed)]
    [InlineData("169.254.0.0", DestinationCategory.AlwaysBlocked)]
    [InlineData("169.254.169.254", DestinationCategory.AlwaysBlocked)]
    [InlineData("169.254.255.255", DestinationCategory.AlwaysBlocked)]
    [InlineData("169.255.0.0", DestinationCategory.Allowed)]
    [InlineData("169.253.255.255", DestinationCategory.Allowed)]
    [InlineData("192.0.0.0", DestinationCategory.AlwaysBlocked)]
    [InlineData("192.0.0.192", DestinationCategory.AlwaysBlocked)]
    [InlineData("192.0.0.255", DestinationCategory.AlwaysBlocked)]
    [InlineData("192.0.1.0", DestinationCategory.Allowed)]
    [InlineData("100.100.100.200", DestinationCategory.AlwaysBlocked)]
    [InlineData("100.100.100.201", DestinationCategory.PrivateNetwork)]
    [InlineData("168.63.129.16", DestinationCategory.AlwaysBlocked)]
    [InlineData("168.63.129.17", DestinationCategory.Allowed)]
    [InlineData("224.0.0.0", DestinationCategory.AlwaysBlocked)]
    [InlineData("239.255.255.255", DestinationCategory.AlwaysBlocked)]
    [InlineData("223.255.255.255", DestinationCategory.Allowed)]
    [InlineData("240.0.0.0", DestinationCategory.AlwaysBlocked)]
    [InlineData("255.255.255.255", DestinationCategory.AlwaysBlocked)]
    // loopback
    [InlineData("127.0.0.0", DestinationCategory.Loopback)]
    [InlineData("127.0.0.1", DestinationCategory.Loopback)]
    [InlineData("127.255.255.255", DestinationCategory.Loopback)]
    [InlineData("128.0.0.0", DestinationCategory.Allowed)]
    [InlineData("126.255.255.255", DestinationCategory.Allowed)]
    // rede privada
    [InlineData("10.0.0.0", DestinationCategory.PrivateNetwork)]
    [InlineData("10.255.255.255", DestinationCategory.PrivateNetwork)]
    [InlineData("11.0.0.0", DestinationCategory.Allowed)]
    [InlineData("172.16.0.0", DestinationCategory.PrivateNetwork)]
    [InlineData("172.31.255.255", DestinationCategory.PrivateNetwork)]
    [InlineData("172.32.0.0", DestinationCategory.Allowed)]
    [InlineData("172.15.255.255", DestinationCategory.Allowed)]
    [InlineData("192.168.0.0", DestinationCategory.PrivateNetwork)]
    [InlineData("192.168.255.255", DestinationCategory.PrivateNetwork)]
    [InlineData("192.169.0.0", DestinationCategory.Allowed)]
    [InlineData("100.64.0.0", DestinationCategory.PrivateNetwork)]
    [InlineData("100.127.255.255", DestinationCategory.PrivateNetwork)]
    [InlineData("100.128.0.0", DestinationCategory.Allowed)]
    [InlineData("100.63.255.255", DestinationCategory.Allowed)]
    [InlineData("198.18.0.0", DestinationCategory.PrivateNetwork)]
    [InlineData("198.19.255.255", DestinationCategory.PrivateNetwork)]
    [InlineData("198.20.0.0", DestinationCategory.Allowed)]
    // documentação e público: permitidos
    [InlineData("192.0.2.1", DestinationCategory.Allowed)]
    [InlineData("203.0.113.5", DestinationCategory.Allowed)]
    [InlineData("8.8.8.8", DestinationCategory.Allowed)]
    // IPv6
    [InlineData("::", DestinationCategory.AlwaysBlocked)]
    [InlineData("::1", DestinationCategory.Loopback)]
    [InlineData("::2", DestinationCategory.AlwaysBlocked)]
    [InlineData("::a9fe:a9fe", DestinationCategory.AlwaysBlocked)]
    [InlineData("::ffff:169.254.169.254", DestinationCategory.AlwaysBlocked)]
    [InlineData("::ffff:127.0.0.1", DestinationCategory.Loopback)]
    [InlineData("::ffff:10.0.0.5", DestinationCategory.PrivateNetwork)]
    [InlineData("::ffff:8.8.8.8", DestinationCategory.Allowed)]
    [InlineData("64:ff9b::a9fe:a9fe", DestinationCategory.AlwaysBlocked)]
    [InlineData("64:ff9b::808:808", DestinationCategory.Allowed)]
    [InlineData("2002:a9fe:a9fe::1", DestinationCategory.AlwaysBlocked)]
    [InlineData("2002:0a00:0005::1", DestinationCategory.PrivateNetwork)]
    [InlineData("2002:0808:0808::1", DestinationCategory.Allowed)]
    [InlineData("2001::1", DestinationCategory.AlwaysBlocked)]
    [InlineData("2001:0:ffff:ffff:ffff:ffff:ffff:ffff", DestinationCategory.AlwaysBlocked)]
    [InlineData("2001:1::1", DestinationCategory.Allowed)]
    [InlineData("fe80::", DestinationCategory.AlwaysBlocked)]
    [InlineData("febf:ffff:ffff:ffff:ffff:ffff:ffff:ffff", DestinationCategory.AlwaysBlocked)]
    [InlineData("fec0::", DestinationCategory.PrivateNetwork)]
    [InlineData("feff:ffff:ffff:ffff:ffff:ffff:ffff:ffff", DestinationCategory.PrivateNetwork)]
    [InlineData("ff00::", DestinationCategory.AlwaysBlocked)]
    [InlineData("ff02::1", DestinationCategory.AlwaysBlocked)]
    [InlineData("fd00:ec2::254", DestinationCategory.AlwaysBlocked)]
    [InlineData("fd00:ec2::253", DestinationCategory.PrivateNetwork)]
    [InlineData("fc00::", DestinationCategory.PrivateNetwork)]
    [InlineData("fdff:ffff:ffff:ffff:ffff:ffff:ffff:ffff", DestinationCategory.PrivateNetwork)]
    [InlineData("fbff:ffff:ffff:ffff:ffff:ffff:ffff:ffff", DestinationCategory.Allowed)]
    [InlineData("2606:4700::1111", DestinationCategory.Allowed)]
    // NAT64 de uso local (RFC 8215; decisão do dono, 30/11/2026): rede privada
    [InlineData("64:ff9b:1::", DestinationCategory.PrivateNetwork)]
    [InlineData("64:ff9b:1::a9fe:a9fe", DestinationCategory.PrivateNetwork)]
    [InlineData("64:ff9b:1:ffff:ffff:ffff:ffff:ffff", DestinationCategory.PrivateNetwork)]
    [InlineData("64:ff9b:2::", DestinationCategory.Allowed)]
    [InlineData("64:ff9b:0:ffff:ffff:ffff:ffff:ffff", DestinationCategory.Allowed)]
    public void Classify_ReturnsTheCategoryOfTheRange(string address, DestinationCategory expected) =>
        Assert.Equal(expected, DestinationPolicy.Classify(IPAddress.Parse(address)));

    [Theory]
    [InlineData("http://2130706433/", "127.0.0.1")]
    [InlineData("http://0x7f.1/", "127.0.0.1")]
    [InlineData("http://0177.0.0.1/", "127.0.0.1")]
    [InlineData("http://2852039166/", "169.254.169.254")]
    public void Uri_NormalizesTheIpv4Forms_SoTheGuardSeesTheRealAddress(string url, string expected) =>
        Assert.Equal(expected, new Uri(url).Host);

    [Fact]
    public void Defaults_AreLoopbackOffAndPrivateNetworkOn()
    {
        var options = new DestinationPolicyOptions();

        Assert.False(options.AllowLoopback);
        Assert.True(options.AllowPrivateNetwork);
        Assert.True(DestinationPolicy.IsRefused(DestinationCategory.Loopback, options));
        Assert.False(DestinationPolicy.IsRefused(DestinationCategory.PrivateNetwork, options));
    }

    [Theory]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, true, true)]
    [InlineData(true, false, false, true)]
    public void IsRefused_FollowsTheOptions(bool allowLoopback, bool allowPrivate, bool loopbackRefused, bool privateRefused)
    {
        var options = new DestinationPolicyOptions { AllowLoopback = allowLoopback, AllowPrivateNetwork = allowPrivate };

        Assert.Equal(loopbackRefused, DestinationPolicy.IsRefused(DestinationCategory.Loopback, options));
        Assert.Equal(privateRefused, DestinationPolicy.IsRefused(DestinationCategory.PrivateNetwork, options));
        Assert.True(DestinationPolicy.IsRefused(DestinationCategory.AlwaysBlocked, options));
        Assert.False(DestinationPolicy.IsRefused(DestinationCategory.Allowed, options));
    }

    [Theory]
    [InlineData("::ffff:127.0.0.1", "127.0.0.1")]
    [InlineData("64:ff9b::808:808", "64:ff9b::808:808")]
    [InlineData("2002:808:808::1", "2002:808:808::1")]
    [InlineData("8.8.8.8", "8.8.8.8")]
    public void ConnectAddress_MapsOnlyTheMappedIpv4(string address, string expected) =>
        Assert.Equal(IPAddress.Parse(expected), DestinationPolicy.ConnectAddress(IPAddress.Parse(address)));
}

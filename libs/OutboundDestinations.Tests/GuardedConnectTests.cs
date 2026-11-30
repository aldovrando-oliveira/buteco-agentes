using System.Net;

namespace Buteco.OutboundDestinations.Tests;

// O ConnectCallback de ponta a ponta, por um HttpClient de verdade, com o resolvedor e o
// conector falsos: os testes veem quais endereços a guarda deixou conectar (D2, D5).
public class GuardedConnectTests
{
    private sealed class Recorder
    {
        public List<IPEndPoint> Attempts { get; } = [];

        public ValueTask<Stream> Connect(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            Attempts.Add(endPoint);
            throw new IOException("conector de teste: nenhuma conexão real");
        }
    }

    private static async Task<Exception> SendAsync(string url, DestinationPolicyOptions options, Dictionary<string, string[]> dns, Recorder recorder)
    {
        DestinationResolver resolver = (host, _) => ValueTask.FromResult(dns[host].Select(IPAddress.Parse).ToArray());
        using var handler = new SocketsHttpHandler
        {
            ConnectCallback = GuardedConnect.Create(options, resolver, recorder.Connect),
            UseProxy = false,
            AllowAutoRedirect = false,
        };
        using var client = new HttpClient(handler);
        return await Assert.ThrowsAnyAsync<Exception>(() => client.GetAsync(url));
    }

    [Fact]
    public async Task MixedResolution_WithOneBlockedAddress_RefusesTheWholeName_WithoutConnecting()
    {
        var recorder = new Recorder();

        var exception = await SendAsync("http://misto.teste/mcp", new DestinationPolicyOptions(),
            new() { ["misto.teste"] = ["203.0.113.5", "169.254.169.254"] }, recorder);

        Assert.Equal(DestinationCategory.AlwaysBlocked, DestinationBlockedException.FindIn(exception)?.Category);
        Assert.Empty(recorder.Attempts);
    }

    [Fact]
    public async Task AllowedResolution_ConnectsInOrder_ToTheCheckedAddresses()
    {
        var recorder = new Recorder();

        var exception = await SendAsync("http://publico.teste:8080/mcp", new DestinationPolicyOptions(),
            new() { ["publico.teste"] = ["203.0.113.5", "203.0.113.6"] }, recorder);

        Assert.Null(DestinationBlockedException.FindIn(exception));
        Assert.Equal([new IPEndPoint(IPAddress.Parse("203.0.113.5"), 8080), new IPEndPoint(IPAddress.Parse("203.0.113.6"), 8080)], recorder.Attempts);
    }

    [Fact]
    public async Task MappedLiteral_IsClassifiedAndConnectedAsIpv4()
    {
        var recorder = new Recorder();

        var exception = await SendAsync("http://[::ffff:8.8.8.8]/mcp", new DestinationPolicyOptions(), [], recorder);

        Assert.Null(DestinationBlockedException.FindIn(exception));
        Assert.Equal([new IPEndPoint(IPAddress.Parse("8.8.8.8"), 80)], recorder.Attempts);
    }

    [Theory]
    [InlineData("http://[::ffff:169.254.169.254]/mcp")]
    [InlineData("http://169.254.169.254/latest")]
    [InlineData("http://[2002:a9fe:a9fe::1]/mcp")]
    [InlineData("http://[2001:0:4136:e378:8000:63bf:3fff:fdd2]/mcp")]
    [InlineData("http://239.1.2.3/mcp")]
    public async Task AlwaysBlockedLiteral_IsRefused_WithoutConnecting(string url)
    {
        var recorder = new Recorder();

        var exception = await SendAsync(url, new DestinationPolicyOptions { AllowLoopback = true, AllowPrivateNetwork = true }, [], recorder);

        Assert.Equal(DestinationCategory.AlwaysBlocked, DestinationBlockedException.FindIn(exception)?.Category);
        Assert.Empty(recorder.Attempts);
    }

    [Fact]
    public async Task Loopback_IsRefusedByDefault_AndAllowedByTheOption()
    {
        var refused = new Recorder();
        var refusedException = await SendAsync("http://localhost:3000/mcp", new DestinationPolicyOptions(),
            new() { ["localhost"] = ["::1", "127.0.0.1"] }, refused);

        var allowed = new Recorder();
        var allowedException = await SendAsync("http://localhost:3000/mcp", new DestinationPolicyOptions { AllowLoopback = true },
            new() { ["localhost"] = ["::1", "127.0.0.1"] }, allowed);

        Assert.Equal(DestinationCategory.Loopback, DestinationBlockedException.FindIn(refusedException)?.Category);
        Assert.Empty(refused.Attempts);
        Assert.Null(DestinationBlockedException.FindIn(allowedException));
        Assert.Equal(2, allowed.Attempts.Count);
    }

    [Fact]
    public async Task PrivateNetwork_IsAllowedByDefault_AndRefusedByTheOption()
    {
        var allowed = new Recorder();
        var allowedException = await SendAsync("http://interno.teste/mcp", new DestinationPolicyOptions(),
            new() { ["interno.teste"] = ["10.0.0.5"] }, allowed);

        var refused = new Recorder();
        var refusedException = await SendAsync("http://interno.teste/mcp", new DestinationPolicyOptions { AllowPrivateNetwork = false },
            new() { ["interno.teste"] = ["10.0.0.5"] }, refused);

        Assert.Null(DestinationBlockedException.FindIn(allowedException));
        Assert.Equal([new IPEndPoint(IPAddress.Parse("10.0.0.5"), 80)], allowed.Attempts);
        Assert.Equal(DestinationCategory.PrivateNetwork, DestinationBlockedException.FindIn(refusedException)?.Category);
        Assert.Empty(refused.Attempts);
    }

    [Fact]
    public void BlockedMessage_CarriesTheCategory_AndNoAddress()
    {
        var exception = new DestinationBlockedException(DestinationCategory.PrivateNetwork);

        Assert.Contains("PrivateNetwork", exception.Message);
        Assert.DoesNotMatch(@"\d+\.\d+\.\d+\.\d+", exception.Message);
    }

    [Fact]
    public void CreateHandler_HasNoProxyAndNoRedirect()
    {
        using var handler = GuardedConnect.CreateHandler(new DestinationPolicyOptions());

        Assert.False(handler.UseProxy);
        Assert.False(handler.AllowAutoRedirect);
        Assert.NotNull(handler.ConnectCallback);
    }
}

using System.Net;
using System.Net.Http.Json;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Requests;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.Tests.Support;
using Buteco.OutboundDestinations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Buteco.Api.Tests;

/// <summary>
/// A política de destino nas conexões do <c>apps/api</c>, pelo registro real do
/// <c>Program.cs</c> (change mcp-destino-das-requisicoes, D2, D4, D5, D6, D7 e D10). O
/// <see cref="McpDestinationFixture"/> roda com o <c>appsettings.Development.json</c>
/// (loopback permitido) e um DNS falso para os nomes de teste.
/// </summary>
public class McpServerDestinationTests(McpDestinationFixture factory) : IClassFixture<McpDestinationFixture>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Theory]
    [InlineData("metadados.teste", "169.254.169.254")]
    [InlineData("seis-para-quatro.teste", "2002:a9fe:a9fe::1")]
    [InlineData("multicast.teste", "239.1.2.3")]
    public async Task NameResolvingToAlwaysBlockedAddress_IsDestinationBlocked(string host, string address)
    {
        factory.Dns[host] = [address];

        var result = await TestUnsavedAsync($"http://{host}/mcp");

        AssertBlocked(result);
    }

    [Fact]
    public async Task MappedIpv6Literal_IsClassifiedByTheIpv4()
    {
        var result = await TestUnsavedAsync("http://[::ffff:169.254.169.254]/mcp");

        AssertBlocked(result);
    }

    [Fact]
    public async Task MixedResolution_IsRefusedWhole_WithoutTheAddressesInTheMessage()
    {
        await using var server = await LocalMcpServer.StartAsync();
        var port = new Uri(server.BaseUrl).Port;
        factory.Dns["misto.teste"] = ["127.0.0.1", "169.254.169.254"];

        var result = await TestUnsavedAsync($"http://misto.teste:{port}/mcp");

        AssertBlocked(result);
        Assert.DoesNotContain("127.0.0.1", result.Message);
        Assert.DoesNotContain("169.254", result.Message);
        Assert.Equal(0, server.RequestCount);
    }

    [Fact]
    public async Task SavedServer_Discovery_WithLinkLocalIpv6_IsDestinationBlocked()
    {
        var created = await _client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest("Link-local v6", "", "http://[fe80::1]:8080/mcp", "None", null));
        created.EnsureSuccessStatusCode();
        var server = (await created.Content.ReadFromJsonAsync<McpServerResponse>())!;

        var response = await _client.GetAsync($"/mcp-servers/{server.Id}/tools");

        var result = (await response.Content.ReadFromJsonAsync<McpServerToolsResponse>())!;
        Assert.Equal(McpConnectionTestFailureReason.DestinationBlocked, result.FailureReason);
        Assert.Equal(McpFailureClassification.DestinationBlockedMessage, result.Message);
    }

    [Fact]
    public async Task LoopbackAllowedByTheOption_ConnectsToARealServer()
    {
        await using var server = await LocalMcpServer.StartAsync();

        var response = await _client.PostAsJsonAsync("/mcp-servers/test", new TestMcpServerConfigRequest($"{server.BaseUrl}/mcp", "None", null));

        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
        Assert.True(result.Success, result.Message);
        Assert.True(server.RequestCount > 0);
    }

    [Fact]
    public async Task Redirect_IsNotFollowed_AndTheTargetReceivesNothing()
    {
        await using var target = await LocalMcpServer.StartAsync();
        await using var server = await LocalMcpServer.StartAsync();
        server.RespondWithStatus = (307, $"{target.BaseUrl}/mcp");

        var result = await TestUnsavedAsync($"{server.BaseUrl}/mcp");

        Assert.Equal(McpConnectionTestFailureReason.RedirectRefused, result.FailureReason);
        Assert.Contains("HTTP 307", result.Message);
        Assert.Equal(0, target.RequestCount);
    }

    // Acordo com o registro real (convenção 11; D2, D6, D7): o handler primário do cliente
    // nomeado é o da lib, sem proxy do ambiente e sem redirect.
    [Fact]
    public void RegisteredPrimaryHandler_HasTheGuard_NoProxy_AndNoRedirect()
    {
        var handler = PrimaryHandler(factory.Services);

        Assert.NotNull(handler.ConnectCallback);
        Assert.False(handler.UseProxy);
        Assert.False(handler.AllowAutoRedirect);
    }

    // Acordo da versão HTTP (V16, G15): o transporte do SDK entrega ao handler primário real
    // requisições em 1.1 sem subida. HTTP/3 não passa pelo ConnectCallback.
    [Fact]
    public async Task SdkRequests_ReachThePrimaryHandler_AsHttp11_WithoutUpgrade()
    {
        await using var server = await LocalMcpServer.StartAsync();
        factory.VersionSpy.Clear();

        var response = await _client.PostAsJsonAsync("/mcp-servers/test", new TestMcpServerConfigRequest($"{server.BaseUrl}/mcp", "None", null));
        response.EnsureSuccessStatusCode();

        Assert.NotEmpty(factory.VersionSpy.Requests);
        Assert.All(factory.VersionSpy.Requests, request =>
        {
            Assert.Equal(HttpVersion.Version11, request.Version);
            Assert.Equal(HttpVersionPolicy.RequestVersionOrLower, request.Policy);
        });
    }

    // Fora do Development, sem configurar, o loopback é recusado (D10): o appsettings.json
    // não liga a opção, e o padrão da lib é false. Só o appsettings.Development.json liga.
    [Fact]
    public void Configuration_OutsideDevelopment_LeavesLoopbackOff()
    {
        var root = RepositoryRoot();
        var production = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(root, "apps/api/src/Buteco.Api/appsettings.json"))
            .AddJsonFile(Path.Combine(root, "apps/api/src/Buteco.Api/appsettings.Production.json"), optional: true)
            .Build();
        var development = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(root, "apps/api/src/Buteco.Api/appsettings.json"))
            .AddJsonFile(Path.Combine(root, "apps/api/src/Buteco.Api/appsettings.Development.json"))
            .Build();

        var productionOptions = production.GetSection("Mcp:Destinations").Get<DestinationPolicyOptions>() ?? new DestinationPolicyOptions();
        var developmentOptions = development.GetSection("Mcp:Destinations").Get<DestinationPolicyOptions>() ?? new DestinationPolicyOptions();

        Assert.False(productionOptions.AllowLoopback);
        Assert.True(productionOptions.AllowPrivateNetwork);
        Assert.True(developmentOptions.AllowLoopback);
    }

    internal static SocketsHttpHandler PrimaryHandler(IServiceProvider services)
    {
        var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<HttpClientFactoryOptions>>().Get(McpConnectionTester.HttpClientName);
        var builder = new TestHandlerBuilder(services);
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        return Assert.IsType<SocketsHttpHandler>(builder.PrimaryHandler);
    }

    internal static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }

    private async Task<McpConnectionTestResult> TestUnsavedAsync(string url)
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers/test", new TestMcpServerConfigRequest(url, "None", null));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
        Assert.False(result.Success);
        return result;
    }

    private static void AssertBlocked(McpConnectionTestResult result)
    {
        Assert.Equal(McpConnectionTestFailureReason.DestinationBlocked, result.FailureReason);
        Assert.Equal(McpFailureClassification.DestinationBlockedMessage, result.Message);
    }

    private sealed class TestHandlerBuilder(IServiceProvider services) : HttpMessageHandlerBuilder
    {
        public override string? Name { get; set; } = McpConnectionTester.HttpClientName;

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services { get; } = services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }
}

/// <summary>As duas opções desligadas pela configuração do app (D10, G8).</summary>
public class McpServerRestrictedDestinationTests(McpRestrictedDestinationFixture factory) : IClassFixture<McpRestrictedDestinationFixture>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Loopback_WithTheOptionOff_IsDestinationBlocked_WithoutRequest()
    {
        await using var server = await LocalMcpServer.StartAsync();

        var result = await TestUnsavedAsync($"{server.BaseUrl}/mcp");

        Assert.Equal(McpConnectionTestFailureReason.DestinationBlocked, result.FailureReason);
        Assert.Equal(0, server.RequestCount);
    }

    [Fact]
    public async Task PrivateNetwork_WithTheOptionOff_IsDestinationBlocked()
    {
        factory.Dns["interno.teste"] = ["10.0.0.5"];

        var result = await TestUnsavedAsync("http://interno.teste/mcp");

        Assert.Equal(McpConnectionTestFailureReason.DestinationBlocked, result.FailureReason);
    }

    private async Task<McpConnectionTestResult> TestUnsavedAsync(string url)
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers/test", new TestMcpServerConfigRequest(url, "None", null));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
    }
}

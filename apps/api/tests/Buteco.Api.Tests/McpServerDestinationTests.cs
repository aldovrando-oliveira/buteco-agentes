using System.Net;
using System.Net.Http.Json;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Requests;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.Tests.Support;
using Buteco.Api.OutboundAuth;
using Buteco.OutboundDestinations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Buteco.Api.Tests;

/// <summary>
/// A política de destino nas conexões do <c>apps/api</c>, pelo registro real do
/// <c>Program.cs</c> (change mcp-destino-das-requisicoes, D2, D4, D5, D6, D7 e D10), com o
/// <c>appsettings.Development.json</c> (loopback permitido) e um DNS falso para os nomes de teste.
///
/// <para>
/// Sem host e sem banco desde a change api-mcp-postgres-compartilhado (#378, D3): o
/// <see cref="IMcpConnectionTester"/> sai da <see cref="McpDestinationComposition"/>, que compõe a mesma
/// <see cref="McpConnectionTesterHttpClient.Add"/> que o <c>Program.cs</c> chama. A rota, a validação de forma e
/// a autorização do <c>POST /mcp-servers/test</c> ficam com a <c>McpConnectionTestEndpointsTests</c>. O caso que
/// salva o servidor sobe e descarta o próprio host, com o banco do template.
/// </para>
/// </summary>
public class McpServerDestinationTests : IDisposable
{
    private readonly McpDestinationComposition _composition = new();

    public void Dispose() => _composition.Dispose();

    [Theory]
    [InlineData("metadados.teste", "169.254.169.254")]
    [InlineData("seis-para-quatro.teste", "2002:a9fe:a9fe::1")]
    [InlineData("multicast.teste", "239.1.2.3")]
    public async Task NameResolvingToAlwaysBlockedAddress_IsDestinationBlocked(string host, string address)
    {
        _composition.Dns[host] = [address];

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
        _composition.Dns["misto.teste"] = ["127.0.0.1", "169.254.169.254"];

        var result = await TestUnsavedAsync($"http://misto.teste:{port}/mcp");

        AssertBlocked(result);
        Assert.DoesNotContain("127.0.0.1", result.Message);
        Assert.DoesNotContain("169.254", result.Message);
        Assert.Equal(0, server.RequestCount);
    }

    [Fact]
    public async Task SavedServer_Discovery_WithLinkLocalIpv6_IsDestinationBlocked()
    {
        // O único caso que grava: o próprio host, com o banco do template, criado e descartado aqui (spec, "Caso de
        // lógica pura não muda de classe").
        var factory = new McpDestinationFixture();
        try
        {
            await ((IAsyncLifetime)factory).InitializeAsync();
            using var client = factory.CreateClient();
            await SavedServerDiscoveryAsync(client);
        }
        finally
        {
            await ((IAsyncLifetime)factory).DisposeAsync();
            factory.Dispose();
        }
    }

    private static async Task SavedServerDiscoveryAsync(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest("Link-local v6", "", "http://[fe80::1]:8080/mcp", "None", null));
        created.EnsureSuccessStatusCode();
        var server = (await created.Content.ReadFromJsonAsync<McpServerResponse>())!;

        var response = await client.GetAsync($"/mcp-servers/{server.Id}/tools");

        var result = (await response.Content.ReadFromJsonAsync<McpServerToolsResponse>())!;
        Assert.Equal(McpConnectionTestFailureReason.DestinationBlocked, result.FailureReason);
        Assert.Equal(McpFailureClassification.DestinationBlockedMessage, result.Message);
    }

    [Fact]
    public async Task LoopbackAllowedByTheOption_ConnectsToARealServer()
    {
        await using var server = await LocalMcpServer.StartAsync();

        var result = await _composition.TestAsync($"{server.BaseUrl}/mcp");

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
        var handler = PrimaryHandler(_composition.Services);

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
        _composition.VersionSpy.Clear();

        var result = await _composition.TestAsync($"{server.BaseUrl}/mcp");

        Assert.True(result.Success, result.Message);
        Assert.NotEmpty(_composition.VersionSpy.Requests);
        Assert.All(_composition.VersionSpy.Requests, request =>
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
        var result = await _composition.TestAsync(url);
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

/// <summary>
/// As duas opções desligadas pela configuração do app (D10, G8). Sem host e sem banco desde a change
/// api-mcp-postgres-compartilhado (#378, D3): as sobrescritas que a <c>McpRestrictedDestinationFixture</c> punha no
/// host vão para a composição, e a fixture saiu.
/// </summary>
public class McpServerRestrictedDestinationTests : IDisposable
{
    private readonly McpDestinationComposition _composition = new(new Dictionary<string, string?>
    {
        ["Mcp:Destinations:AllowLoopback"] = "false",
        ["Mcp:Destinations:AllowPrivateNetwork"] = "false",
    });

    public void Dispose() => _composition.Dispose();

    [Fact]
    public async Task Loopback_WithTheOptionOff_IsDestinationBlocked_WithoutRequest()
    {
        await using var server = await LocalMcpServer.StartAsync();

        var result = await _composition.TestAsync($"{server.BaseUrl}/mcp");

        Assert.Equal(McpConnectionTestFailureReason.DestinationBlocked, result.FailureReason);
        Assert.Equal(0, server.RequestCount);
    }

    [Fact]
    public async Task PrivateNetwork_WithTheOptionOff_IsDestinationBlocked()
    {
        _composition.Dns["interno.teste"] = ["10.0.0.5"];

        var result = await _composition.TestAsync("http://interno.teste/mcp");

        Assert.Equal(McpConnectionTestFailureReason.DestinationBlocked, result.FailureReason);
    }
}

/// <summary>
/// O <see cref="IMcpConnectionTester"/> sem host (change api-mcp-postgres-compartilhado, #378, D3): o registro do
/// cliente pela <see cref="McpConnectionTesterHttpClient.Add"/>, a mesma função que o <c>Program.cs</c> chama, com a
/// configuração do <c>appsettings.json</c> e do <c>appsettings.Development.json</c> do <c>src</c> (o ambiente do host
/// de teste) e as sobrescritas da classe. Em volta dele, o que a <see cref="McpDestinationFixture"/> punha no host: o DNS
/// falso no lugar do <see cref="DestinationResolver"/> e o espião de versão antes do handler primário.
/// </summary>
public sealed class McpDestinationComposition : IDisposable
{
    private readonly ServiceProvider _services;

    public McpDestinationComposition(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var root = McpServerDestinationTests.RepositoryRoot();
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(root, "apps/api/src/Buteco.Api/appsettings.json"))
            .AddJsonFile(Path.Combine(root, "apps/api/src/Buteco.Api/appsettings.Development.json"))
            .AddInMemoryCollection(overrides ?? new Dictionary<string, string?>())
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        McpConnectionTesterHttpClient.Add(services, configuration);
        services.AddSingleton<DestinationResolver>((host, cancellationToken) =>
            Dns.TryGetValue(host, out var addresses)
                ? ValueTask.FromResult(addresses.Select(IPAddress.Parse).ToArray())
                : new ValueTask<IPAddress[]>(System.Net.Dns.GetHostAddressesAsync(host, cancellationToken)));
        services.AddHttpClient(McpConnectionTester.HttpClientName).AddHttpMessageHandler(() => new VersionSpyHandler.Forwarder(VersionSpy));
        services.AddSingleton<OAuthTokenClient>();
        services.AddSingleton<IMcpConnectionTester, McpConnectionTester>();
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public System.Collections.Concurrent.ConcurrentDictionary<string, string[]> Dns { get; } = new(StringComparer.OrdinalIgnoreCase);

    public VersionSpyHandler VersionSpy { get; } = new();

    public IServiceProvider Services => _services;

    /// <summary>O teste de uma configuração não salva, sem autenticação, como o corpo que a rota recebia.</summary>
    public Task<McpConnectionTestResult> TestAsync(string url) =>
        _services.GetRequiredService<IMcpConnectionTester>().TestAsync(
            url, OutboundAuthConfiguration.From(OutboundAuthType.None, null, null, null), CancellationToken.None);

    public void Dispose() => _services.Dispose();
}

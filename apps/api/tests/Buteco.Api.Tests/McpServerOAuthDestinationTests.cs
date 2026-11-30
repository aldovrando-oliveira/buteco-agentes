using System.Net;
using System.Net.Http.Json;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.OAuth;
using Buteco.Api.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Buteco.Api.Tests;

/// <summary>
/// O tipo OAuthClientCredentials pelo registro real do <c>Program.cs</c> (change
/// mcp-autenticacao-oauth-client-credentials, D8, D12 e D16; tarefas 5.7, 5.8 e 10.3): o handler
/// primário do client <c>McpOAuthToken</c> é o da guarda de destino, sem proxy e sem redirect, e o
/// servidor MCP de um servidor OAuth segue a política de redirect do S2.
/// </summary>
public class McpServerOAuthDestinationTests(McpDestinationFixture factory) : IClassFixture<McpDestinationFixture>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static Dictionary<string, object?> Body(string mcpUrl, string tokenUrl) => new()
    {
        ["url"] = mcpUrl,
        ["authType"] = "OAuthClientCredentials",
        ["credential"] = "segredo-do-cliente",
        ["oauthTokenUrl"] = tokenUrl,
        ["oauthClientId"] = "cliente-1",
    };

    // 5.8: a URL de token que resolve para um endereço recusado não recebe nada, e o motivo é o
    // próprio, e não o DestinationBlocked do servidor MCP.
    [Fact]
    public async Task ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent()
    {
        await using var mcp = await LocalMcpServer.StartAsync();
        factory.Dns["metadados-token.teste"] = ["169.254.169.254"];

        var response = await _client.PostAsJsonAsync("/mcp-servers/test", Body($"{mcp.BaseUrl}/mcp", "https://metadados-token.teste/oauth/token"));
        var raw = await response.Content.ReadAsStringAsync();
        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(McpConnectionTestFailureReason.TokenEndpointBlocked, result.FailureReason);
        Assert.Equal(McpOAuthTokenClient.BlockedMessage, result.Message);
        Assert.Equal(0, mcp.RequestCount);
        Assert.DoesNotContain("169.254.169.254", raw);
        Assert.DoesNotContain("DestinationBlocked", raw);
    }

    // 5.7: o servidor MCP de um servidor OAuth que responde 307 não leva o token a outro host.
    [Fact]
    public async Task TheMcpServerRedirecting_IsRedirectRefused_AndTheOtherHostReceivesNothing()
    {
        await using var target = await LocalMcpServer.StartAsync();
        await using var mcp = await LocalMcpServer.StartAsync();
        mcp.RespondWithStatus = (307, $"{target.BaseUrl}/mcp");

        var response = await _client.PostAsJsonAsync("/mcp-servers/test", Body($"{mcp.BaseUrl}/mcp", $"https://{TokenShortCircuit.Host}/oauth/token"));
        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;

        Assert.Equal(McpConnectionTestFailureReason.RedirectRefused, result.FailureReason);
        Assert.Equal(0, target.RequestCount);
    }

    // 10.3: o handler primário do registro de produção.
    [Fact]
    public void TheTokenClientsPrimaryHandler_HasTheGuard_NoProxy_NoRedirect_AndTheConnectTimeout()
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(McpOAuthTokenClient.HttpClientName);
        var builder = new TestHandlerBuilder(factory.Services);
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        var handler = Assert.IsType<SocketsHttpHandler>(builder.PrimaryHandler);
        Assert.NotNull(handler.ConnectCallback);
        Assert.False(handler.UseProxy);
        Assert.False(handler.AllowAutoRedirect);
        Assert.Equal(TimeSpan.FromSeconds(5), handler.ConnectTimeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient(McpOAuthTokenClient.HttpClientName).Timeout);
    }

    private sealed class TestHandlerBuilder(IServiceProvider services) : HttpMessageHandlerBuilder
    {
        public override string? Name { get; set; } = McpOAuthTokenClient.HttpClientName;

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services { get; } = services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }
}

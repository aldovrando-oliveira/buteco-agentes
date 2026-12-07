using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.HttpTools.Connectivity;
using Buteco.Api.OutboundAuth;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// O pedido de token da Ferramenta pelo registro real do Program.cs (change catalogo-de-ferramentas,
/// D7 e D9): o client <c>HttpToolOAuthToken</c> tem a guarda de destino, sem proxy, sem redirect e com
/// o ConnectTimeout de 5 s, como o do MCP. O DNS do nome do caso é trocado pelo da fixture.
/// </summary>
public class HttpToolTokenDestinationTests(McpDestinationFixture factory) : IClassFixture<McpDestinationFixture>
{
    [Fact]
    public async Task ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent()
    {
        factory.Dns["metadados-ferramenta.teste"] = ["169.254.169.254"];
        var admin = (await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin)).Client;

        var response = await admin.PostAsJsonAsync("/http-tools/token-test", new Dictionary<string, object?>
        {
            ["baseUrl"] = "https://pedidos.exemplo.test/api",
            ["authType"] = "OAuthClientCredentials",
            ["credential"] = "segredo-do-cliente",
            ["oauthTokenUrl"] = "https://metadados-ferramenta.teste/oauth/token",
            ["oauthClientId"] = "cliente-1",
        });
        var raw = await response.Content.ReadAsStringAsync();
        var result = JsonDocument.Parse(raw).RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("TokenEndpointBlocked", result.GetProperty("failureReason").GetString());
        Assert.Equal(OAuthTokenClient.BlockedMessage, result.GetProperty("message").GetString());
        Assert.DoesNotContain("169.254.169.254", raw);
    }

    [Fact]
    public void TheToolsTokenClient_HasTheGuard_NoProxy_NoRedirect_AndTheConnectTimeout()
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(HttpToolTokenTester.HttpClientName);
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
        Assert.Equal(Timeout.InfiniteTimeSpan, factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient(HttpToolTokenTester.HttpClientName).Timeout);
        Assert.True(options.ShouldRedactHeaderValue("Authorization"));
    }

    private sealed class TestHandlerBuilder(IServiceProvider services) : HttpMessageHandlerBuilder
    {
        public override string? Name { get; set; } = HttpToolTokenTester.HttpClientName;

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services { get; } = services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }
}

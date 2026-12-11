using System.Text.Json;
using Buteco.Api.HttpTools.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// O desfecho do teste no fio, pelo nome do membro (change testar-operacao, D12): só a serialização nesta change; o acordo
/// com a lista da tela nasce na #348, como a #342 fez com o motivo do teste de token.
/// </summary>
public class HttpToolOperationTestOutcomeWireTests
{
    private static readonly string[] Expected =
    [
        "Delivered", "DeliveredTruncated", "NotJson", "Redirect", "ServerError", "InvalidArguments", "DestinationBlocked",
        "AuthenticationFailed", "NetworkFailure", "Timeout", "SavedConfigurationInvalid",
    ];

    [Fact]
    public void EachOutcome_IsSerializedByItsName()
    {
        Assert.Equal(Expected, Enum.GetNames<HttpToolOperationTestOutcome>());
        foreach (var outcome in Enum.GetValues<HttpToolOperationTestOutcome>())
        {
            Assert.Equal($"\"{outcome}\"", JsonSerializer.Serialize(outcome));
        }
    }
}

/// <summary>O registro de produção do client do teste (change testar-operacao, D9).</summary>
public class HttpToolOperationTestHttpClientTests
{
    [Fact]
    public void TheClient_HasTheGuard_NoProxy_NoRedirect_AndTheConnectTimeout()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        HttpToolOperationTestHttpClient.Add(services);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(HttpToolOperationTestHttpClient.Name);
        var builder = new TestHandlerBuilder(provider);
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        var handler = Assert.IsType<SocketsHttpHandler>(builder.PrimaryHandler);
        Assert.NotNull(handler.ConnectCallback);
        Assert.False(handler.UseProxy);
        Assert.False(handler.AllowAutoRedirect);
        Assert.Equal(TimeSpan.FromSeconds(5), handler.ConnectTimeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, provider.GetRequiredService<IHttpClientFactory>().CreateClient(HttpToolOperationTestHttpClient.Name).Timeout);
    }

    private sealed class TestHandlerBuilder(IServiceProvider services) : HttpMessageHandlerBuilder
    {
        public override string? Name { get; set; } = HttpToolOperationTestHttpClient.Name;

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services { get; } = services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }
}

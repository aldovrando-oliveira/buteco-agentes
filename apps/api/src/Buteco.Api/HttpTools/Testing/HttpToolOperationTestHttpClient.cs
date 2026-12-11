using Buteco.OutboundDestinations;
using Microsoft.Extensions.Options;

namespace Buteco.Api.HttpTools.Testing;

/// <summary>
/// O client da chamada do teste (change testar-operacao, D9): a guarda de destino (sem proxy, sem redirect, destino
/// conferido no connect, opções <c>Mcp:Destinations</c>), prazo de conexão de 5 s e <c>Timeout</c> infinito (quem manda
/// é o prazo único do teste). Numa função própria, para o teste do registro exercitar ESTE registro.
/// </summary>
public static class HttpToolOperationTestHttpClient
{
    public const string Name = "HttpToolOperationTest";

    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    public static void Add(IServiceCollection services)
    {
        services.AddOptions<DestinationPolicyOptions>();
        services.AddHttpClient(Name, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider =>
            {
                var handler = GuardedConnect.CreateHandler(
                    provider.GetRequiredService<IOptions<DestinationPolicyOptions>>().Value,
                    provider.GetService<DestinationResolver>());
                handler.ConnectTimeout = ConnectTimeout;
                return handler;
            });
    }
}

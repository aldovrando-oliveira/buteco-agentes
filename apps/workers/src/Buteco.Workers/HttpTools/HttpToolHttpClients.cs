using Buteco.OutboundDestinations;
using Buteco.Workers.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// Os dois <c>HttpClient</c> nomeados das Ferramentas (change execucao-de-ferramentas, D7): o da chamada à API
/// e o do pedido de token OAuth, próprio, para o token da Ferramenta não sair pelo client do MCP. Os dois com
/// a guarda de destino (sem proxy, sem redirect, destino conferido no connect) e o prazo de conexão de 5 s
/// (<c>workers-outbound-connect-timeout</c>), e <c>Timeout</c> infinito: quem manda é o prazo da chamada (D10).
/// Registro numa função própria, como o do MCP, para o teste exercitar ESTE registro e não uma cópia.
/// </summary>
public static class HttpToolHttpClients
{
    public const string ExecutionClientName = "HttpToolExecution";

    public const string OAuthTokenClientName = "HttpToolOAuthToken";

    public static void Add(IServiceCollection services)
    {
        services.AddOptions<DestinationPolicyOptions>();

        services.AddHttpClient(OAuthTokenClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider => CreateHandler(provider, pooledLifetime: null));

        services.AddHttpClient(ExecutionClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider => CreateHandler(provider, pooledLifetime: TimeSpan.FromSeconds(30)));
    }

    private static SocketsHttpHandler CreateHandler(IServiceProvider provider, TimeSpan? pooledLifetime)
    {
        var handler = GuardedConnect.CreateHandler(
            provider.GetRequiredService<IOptions<DestinationPolicyOptions>>().Value,
            provider.GetService<DestinationResolver>());
        handler.ConnectTimeout = OutboundConnectTimeout.Value;
        if (pooledLifetime is { } lifetime)
        {
            handler.PooledConnectionLifetime = lifetime;
        }

        return handler;
    }
}

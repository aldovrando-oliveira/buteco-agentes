using Buteco.OutboundDestinations;
using Microsoft.Extensions.Options;

namespace Buteco.Api.McpServers.Connectivity;

/// <summary>
/// O registro do cliente nomeado do <see cref="McpConnectionTester"/>, que estava inline no <c>Program.cs</c> (change
/// api-mcp-postgres-compartilhado, #378, D3). Só mudou de lugar: o <c>Program.cs</c> o chama no mesmo ponto, com as
/// mesmas opções, o mesmo handler e o mesmo nome. Numa função própria, como o <c>HttpToolOperationTestHttpClient.Add</c>,
/// para o teste do registro exercitar ESTE registro sem subir o host.
/// </summary>
public static class McpConnectionTesterHttpClient
{
    public static void Add(IServiceCollection services, IConfiguration configuration)
    {
        // Política de destino das conexões a servidores MCP (design.md da change
        // mcp-destino-das-requisicoes, D2, D6, D7 e D10): a guarda no ConnectCallback, sem proxy
        // do ambiente e sem seguir redirect. As opções vêm de Mcp:Destinations (AllowLoopback só
        // no appsettings.Development.json). Um DestinationResolver registrado (só em teste)
        // substitui o DNS.
        services.Configure<DestinationPolicyOptions>(configuration.GetSection("Mcp:Destinations"));
        services.AddHttpClient(McpConnectionTester.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(services => GuardedConnect.CreateHandler(
                services.GetRequiredService<IOptions<DestinationPolicyOptions>>().Value,
                services.GetService<DestinationResolver>()));
    }
}

using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.OAuth;
using Buteco.Api.OutboundAuth;
using Buteco.OutboundDestinations;

namespace Buteco.Api.Tests;

/// <summary>
/// Falha de DNS pelo caminho de produção inteiro (convenção 11; change
/// mcp-destino-das-requisicoes, D8): o handler da lib com o resolvedor PADRÃO (sem o
/// resolvedor de teste da <c>McpDestinationFixture</c>) e a classificação real. A resolução
/// acontece dentro da guarda, e o que chega à classificação tem de continuar sendo
/// <c>NameResolutionError</c> (medido em 30/11/2026, macOS e Linux). O nome <c>.invalid</c>
/// nunca resolve (RFC 6761).
/// </summary>
public class McpConnectionTesterDnsTests
{
    [Fact]
    public async Task NameThatDoesNotExist_ThroughTheProductionGuard_IsTheDnsText()
    {
        var tester = new McpConnectionTester(new GuardedClientFactory(), new McpOAuthTokenClient(new GuardedClientFactory(), TimeProvider.System), Microsoft.Extensions.Logging.Abstractions.NullLogger<McpConnectionTester>.Instance);

        var result = await tester.TestAsync("http://nome-que-nao-existe-320.invalid/mcp", new OutboundAuthConfiguration(OutboundAuthType.None, null, null), CancellationToken.None);

        Assert.Equal(McpConnectionTestFailureReason.HostUnreachable, result.FailureReason);
        Assert.Equal(McpFailureClassification.NameResolutionMessage, result.Message);
    }

    private sealed class GuardedClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(GuardedConnect.CreateHandler(new DestinationPolicyOptions()));
    }
}

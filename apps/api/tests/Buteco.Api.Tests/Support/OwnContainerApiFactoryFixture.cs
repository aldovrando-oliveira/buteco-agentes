namespace Buteco.Api.Tests.Support;

/// <summary>
/// A <see cref="ApiFactoryFixture"/> com o contêiner Postgres próprio da classe, como antes da F2 (change
/// api-postgres-compartilhado, #354, D6). Só para as classes <c>[MCP]</c> que já existiam antes do aviso da F2 na #340:
/// <c>AgentMcpBindingEndpointsTests</c>, <c>McpServerEndpointsTests</c> e <c>HttpClientHeaderRedactionTests</c>. Classe
/// nova usa a <see cref="ApiFactoryFixture"/>, no servidor compartilhado.
/// </summary>
public class OwnContainerApiFactoryFixture : ApiFactoryFixture
{
    protected override bool UsesOwnContainer => true;
}

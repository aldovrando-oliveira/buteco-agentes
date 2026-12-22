namespace Buteco.Api.Tests.Support;

/// <summary>
/// As classes que só leem a composição do host construído e dividem uma <see cref="ApiFactoryFixture"/>, e com ela
/// um banco só (change nginx-prefixo-applications, D2). Nenhuma delas afirma, lê para decidir ou grava estado de
/// banco: o banco existe porque o host não sobe sem ele. Classes da mesma collection não rodam em paralelo entre si,
/// e os casos delas são sub-segundo.
///
/// <para>
/// Desde a nginx-prefixo-applications: <c>NginxRouteCoverageTests</c> e <c>RouteDeclarationValidationTests</c> (a
/// <c>EndpointDataSource</c>). Desde a api-logica-pura-fora-do-conteiner (#385, D2), com o mesmo critério:
/// <c>CorsTests</c> (o header), <c>HealthCheckTests</c> (o <c>/health</c>, sem check de banco),
/// <c>NginxNavigationEndpointsWithoutProviderTests</c> (as opções do cliente OIDC e o <c>nginx.conf</c>) e
/// <c>ServiceTokenDelegatingHandlerTests</c> (do host, só o anel de chaves). Desde a api-mcp-postgres-compartilhado
/// (#378, D2): <c>HttpClientHeaderRedactionTests</c> (as opções de log dos clientes nomeados).
/// </para>
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiHostCompositionCollection : ICollectionFixture<ApiFactoryFixture>
{
    public const string Name = "Api host composition";
}

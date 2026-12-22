namespace Buteco.Api.Tests.Support;

/// <summary>
/// As classes de teste de migração no servidor compartilhado (change api-postgres-compartilhado, #354, D4), com banco
/// vazio por pedido. Substituiu a coleção de migração com contêiner próprio, e desde a change
/// api-mcp-postgres-compartilhado (#378) é a única: as 2 classes <c>[MCP]</c> que ficavam lá vieram para cá. É serial
/// entre as classes dela. O ganho é o contêiner, não o paralelismo.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SharedMigrationCollection : ICollectionFixture<SharedMigrationDatabases>
{
    public const string Name = "Shared Migration Postgres";
}

namespace Buteco.Api.Tests.Support;

/// <summary>
/// As classes de teste de migração no servidor compartilhado (change api-postgres-compartilhado, #354, D4), com banco
/// vazio por pedido. Substitui a <see cref="MigrationPostgresCollection"/> para todas as classes que não são
/// <c>[MCP]</c>; como ela, é serial entre as classes dela. O ganho é o contêiner, não o paralelismo.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SharedMigrationCollection : ICollectionFixture<SharedMigrationDatabases>
{
    public const string Name = "Shared Migration Postgres";
}

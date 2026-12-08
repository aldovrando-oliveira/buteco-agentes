namespace Buteco.Api.Tests.Support;

/// <summary>
/// As classes de teste de migração que dividem o contêiner de
/// <see cref="MigrationPostgresFixture"/> (design.md da change
/// historico-documentos-base, D12). Classes da mesma collection não rodam em
/// paralelo entre si; o custo é pequeno, porque cada caso só migra e lê o
/// schema.
///
/// <para>
/// Desde a change api-postgres-compartilhado (#354, D4), ficam aqui só as 2 classes <c>[MCP]</c>
/// (<c>McpServerAuthHeaderNameMigrationTests</c> e <c>McpServerOAuthMigrationTests</c>), com o contêiner próprio, até
/// a frente das Ferramentas fechar. As outras foram para a <see cref="SharedMigrationCollection"/>, no servidor
/// compartilhado; classe nova de migração vai para lá.
/// </para>
/// </summary>
[CollectionDefinition(Name)]
public sealed class MigrationPostgresCollection : ICollectionFixture<MigrationPostgresFixture>
{
    public const string Name = "Migration Postgres";
}

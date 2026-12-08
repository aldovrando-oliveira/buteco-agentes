using Npgsql;
using Testcontainers.PostgreSql;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// O contêiner Postgres só da <c>IdentityTokenPruneQueryPlanTests</c> (change api-postgres-compartilhado, #354, D4): a
/// classe afirma o tempo de <c>EXPLAIN ANALYZE</c> com 150.000 tokens, e o servidor compartilhado, ocupado pelas outras
/// classes, mudaria o que ela mede. Banco vazio, como na <see cref="MigrationPostgresFixture"/> de antes.
/// </summary>
/// <remarks>
/// Sem <c>BUTECO_MEDICAO=1</c> o caso é pulado, e a fixture não sobe contêiner: a suíte padrão não paga por ele.
/// </remarks>
public sealed class QueryPlanPostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;

    private static bool Measuring => Environment.GetEnvironmentVariable("BUTECO_MEDICAO") == "1";

    public async Task InitializeAsync()
    {
        if (!Measuring)
        {
            return;
        }

        _postgres = new PostgreSqlBuilder(ApiSharedPostgres.Image)
            .WithDatabase("buteco_agents_query_plan_test")
            .WithUsername("buteco")
            .WithPassword("buteco_test_password")
            .Build();
        await _postgres.StartAsync();
    }

    public Task DisposeAsync() => _postgres?.DisposeAsync().AsTask() ?? Task.CompletedTask;

    /// <summary>Cria um banco vazio de nome único e devolve a connection string dele. Nada é migrado aqui.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var postgres = _postgres ?? throw new InvalidOperationException("sem BUTECO_MEDICAO=1 não há contêiner de medição");
        var databaseName = $"query_plan_{Guid.NewGuid():N}";

        await using (var connection = new NpgsqlConnection(postgres.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\";", connection);
            await command.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(postgres.GetConnectionString()) { Database = databaseName }.ConnectionString;
    }
}

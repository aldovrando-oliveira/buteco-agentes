using ApiConnectorsRoundTrip.Tests.Support;
using Npgsql;

namespace ApiConnectorsRoundTrip.Tests;

/// <summary>
/// O servidor Postgres compartilhado do ApiConnectors (change inbox-tests-postgres-compartilhado, #356, D2): o banco que
/// a fixture recebe é vazio, sem histórico de migrations nem tabela nenhuma, o descarte o apaga sem sessão apontando
/// para ele, e o template é inalcançável.
/// </summary>
public class ApiConnectorsSharedPostgresTests
{
    [Fact]
    public async Task TheDatabaseOfAClass_IsEmpty()
    {
        var database = new EmptyDatabase();
        await database.StartAsync();
        try
        {
            await using var connection = new NpgsqlConnection(database.GetConnectionString());
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema')", connection);

            Assert.Equal(0L, (long)(await command.ExecuteScalarAsync())!);
            await using var history = new NpgsqlCommand("SELECT to_regclass('\"__EFMigrationsHistory\"') IS NULL", connection);
            Assert.True((bool)(await history.ExecuteScalarAsync())!);
        }
        finally
        {
            await database.DisposeAsync();
        }
    }

    [Fact]
    public async Task ADisposedDatabase_NoLongerExists_AndNoSessionPointsToIt()
    {
        var database = new EmptyDatabase();
        await database.StartAsync();

        // Uma conexão devolvida ao pool fica aberta no servidor: é o que o descarte tem de fechar.
        await using (var connection = new NpgsqlConnection(database.GetConnectionString()))
        {
            await connection.OpenAsync();
        }

        await database.DisposeAsync();

        Assert.Equal(0, await AdminCountAsync("SELECT count(*) FROM pg_database WHERE datname = @name", database.Name));
        Assert.Equal(0, await AdminCountAsync("SELECT count(*) FROM pg_stat_activity WHERE datname = @name", database.Name));
    }

    [Fact]
    public async Task TheTemplate_IsUnreachable()
    {
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(ApiConnectorsSharedPostgres.Server.CreateFromTemplateAsync);

        Assert.Contains("[vazio]", failure.Message);
    }

    private static async Task<long> AdminCountAsync(string sql, string name)
    {
        await using var connection = new NpgsqlConnection(ApiConnectorsSharedPostgres.Server.AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("name", name);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}

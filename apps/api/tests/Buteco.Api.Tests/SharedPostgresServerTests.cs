using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Buteco.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Buteco.Api.Tests;

/// <summary>
/// O servidor Postgres compartilhado do api (change api-postgres-compartilhado, #354): o banco de uma classe some no
/// descarte (critério "pool e banco desfeitos por classe" da F2), o vazio não tem schema e o do template tem a última
/// migration (D4, risco 16), e as esperas que os guardas consultam não atravessam bancos (D7).
/// </summary>
public class SharedPostgresServerTests
{
    private static SharedPostgresServer Server => ApiSharedPostgres.Server;

    [Fact]
    public async Task ADisposedDatabase_NoLongerExists_AndNoSessionPointsToIt()
    {
        var database = await Server.CreateFromTemplateAsync();

        // Uma conexão devolvida ao pool fica aberta no servidor: é o que o descarte tem de fechar.
        await using (var connection = new NpgsqlConnection(database.ConnectionString))
        {
            await connection.OpenAsync();
        }

        await database.DisposeAsync();

        Assert.Equal(0, await AdminCountAsync("SELECT count(*) FROM pg_database WHERE datname = @name", database.Name));
        Assert.Equal(0, await AdminCountAsync("SELECT count(*) FROM pg_stat_activity WHERE datname = @name", database.Name));
    }

    [Fact]
    public async Task TwoRequests_GiveTwoDatabases()
    {
        await using var first = await Server.CreateEmptyAsync();
        await using var second = await Server.CreateEmptyAsync();

        Assert.NotEqual(first.Name, second.Name);
        Assert.NotEqual(first.ConnectionString, second.ConnectionString);
    }

    [Fact]
    public async Task TheEmptyDatabase_HasNoMigrationHistory_NorAnyTable()
    {
        await using var database = await Server.CreateEmptyAsync();

        Assert.Equal(0, await CountAsync(database, "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'"));
        Assert.Equal(0, await CountAsync(database, "SELECT count(*) FROM pg_class WHERE relname = '__EFMigrationsHistory'"));
    }

    [Fact]
    public async Task TheTemplateDatabase_HasTheLastMigrationOfTheAssembly()
    {
        await using var database = await Server.CreateFromTemplateAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(database.ConnectionString).Options;
        await using var dbContext = new AppDbContext(options);

        var last = dbContext.Database.GetMigrations().Last();
        var applied = await dbContext.Database.GetAppliedMigrationsAsync();

        Assert.Equal(last, applied.Last());
        Assert.Empty(await dbContext.Database.GetPendingMigrationsAsync());
    }

    // D7: a espera vista no banco A não aparece na consulta do guarda rodada no banco B. Sem o filtro pelo banco, a
    // UserRoleChangeTests de uma classe soltaria o lock ao ver a espera de outra.
    [Fact]
    public async Task AnAdvisoryWaitInAnotherDatabase_DoesNotSatisfyTheGuard()
    {
        const long key = 35_400_001;
        await using var a = await Server.CreateEmptyAsync();
        await using var b = await Server.CreateEmptyAsync();

        await using var holder = await OpenAsync(a);
        await using var holding = await holder.BeginTransactionAsync();
        await ExecuteAsync(holder, $"SELECT pg_advisory_xact_lock({key})", holding);

        await using var waiter = await OpenAsync(a);
        var waiting = ExecuteAsync(waiter, $"SELECT pg_advisory_xact_lock({key})");

        await using var observerA = await OpenAsync(a);
        await using var observerB = await OpenAsync(b);
        await UntilAsync(async () => await LockWaits.AdvisoryWaitersAsync(observerA) > 0, waiting);

        Assert.Equal(1, await LockWaits.AdvisoryWaitersAsync(observerA));
        Assert.Equal(0, await LockWaits.AdvisoryWaitersAsync(observerB));

        await holding.CommitAsync();
        await waiting;
    }

    // D7: o mesmo para a espera da AgentHttpToolBindingTests em pg_stat_activity (#344).
    [Fact]
    public async Task ARowLockWaitInAnotherDatabase_DoesNotSatisfyTheWait()
    {
        await using var a = await Server.CreateEmptyAsync();
        await using var b = await Server.CreateEmptyAsync();

        await using var holder = await OpenAsync(a);
        await ExecuteAsync(holder, "CREATE TABLE linhas (id int PRIMARY KEY); INSERT INTO linhas VALUES (1);");
        await using var holding = await holder.BeginTransactionAsync();
        await ExecuteAsync(holder, "SELECT id FROM linhas WHERE id = 1 FOR UPDATE", holding);

        await using var waiter = await OpenAsync(a);
        var waiting = ExecuteAsync(waiter, "SELECT id FROM linhas WHERE id = 1 FOR UPDATE");

        await using var observerA = await OpenAsync(a);
        await using var observerB = await OpenAsync(b);
        await UntilAsync(async () => await LockWaits.BlockedBackendsAsync(observerA) > 0, waiting);

        Assert.Equal(1, await LockWaits.BlockedBackendsAsync(observerA));
        Assert.Equal(0, await LockWaits.BlockedBackendsAsync(observerB));

        await holding.CommitAsync();
        await waiting;
    }

    // D7: lock consultivo é por banco. Com a chave do anel presa no banco A, um host com o banco B carrega o anel, que
    // toma a mesma chave, dentro de um prazo curto.
    [Fact]
    public async Task TheRingKeyHeldInOneDatabase_DoesNotBlockAHostOnAnother()
    {
        await using var a = await Server.CreateFromTemplateAsync();
        await using var holder = await OpenAsync(a);
        await using var holding = await holder.BeginTransactionAsync();
        await ExecuteAsync(holder, $"SELECT pg_advisory_xact_lock({IdentityKeyRotationPolicy.AdvisoryLockKey})", holding);

        var host = new ApiFactoryFixture();
        try
        {
            // O InitializeAsync pede o banco B ao servidor, migra e carrega o anel sob o lock da chave.
            var initialize = System.Diagnostics.Stopwatch.StartNew();
            await ((IAsyncLifetime)host).InitializeAsync().WaitAsync(TimeSpan.FromSeconds(60));
            PrazoLine.Write("TheRingKeyHeldInOneDatabase InitializeAsync", initialize.Elapsed);
        }
        finally
        {
            await ((IAsyncLifetime)host).DisposeAsync();
            host.Dispose();
        }

        await holding.RollbackAsync();
    }

    private static async Task<NpgsqlConnection> OpenAsync(SharedDatabase database)
    {
        // Sem pool: cada conexão do cenário é uma sessão própria do servidor.
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(database.ConnectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, NpgsqlTransaction? transaction = null)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<long> CountAsync(SharedDatabase database, string sql)
    {
        await using var connection = await OpenAsync(database);
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<long> AdminCountAsync(string sql, string name)
    {
        await using var connection = new NpgsqlConnection(Server.AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("name", name);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task UntilAsync(Func<Task<bool>> condition, Task pending)
    {
        for (var attempt = 0; attempt < 300; attempt++)
        {
            if (await condition())
            {
                return;
            }

            Assert.False(pending.IsCompleted, "a sessão terminou sem esperar o bloqueio");
            await Task.Delay(100);
        }

        Assert.Fail("nenhuma sessão ficou esperando o bloqueio em 30 s");
    }
}

/// <summary>
/// A classe deixada fora do reuso não alcança o servidor compartilhado (spec, cenário "Classe deixada fora do reuso não
/// alcança o servidor compartilhado"; D6). Numa coleção sem paralelismo, para a lista de bancos do servidor antes e
/// depois não ver os bancos que outras classes criam ao mesmo tempo.
/// </summary>
[Collection(Name)]
public class OwnContainerApiFactoryFixtureTests
{
    public const string Name = "Own container outside the shared server";

    [Fact]
    public async Task AnOwnContainerFixture_CreatesNoDatabaseOnTheSharedServer_AndPointsElsewhere()
    {
        // Garante o servidor de pé, para haver lista de bancos a comparar.
        await using (await ApiSharedPostgres.Server.CreateEmptyAsync())
        {
        }

        var before = await DatabasesAsync();
        var host = new OwnContainerApiFactoryFixture();
        try
        {
            await ((IAsyncLifetime)host).InitializeAsync();
            var after = await DatabasesAsync();

            Assert.Equal(before, after);
            var shared = new NpgsqlConnectionStringBuilder(ApiSharedPostgres.Server.AdminConnectionString);
            var own = new NpgsqlConnectionStringBuilder(host.PostgresConnectionString);
            Assert.NotEqual((shared.Host, shared.Port), (own.Host, own.Port));
        }
        finally
        {
            await ((IAsyncLifetime)host).DisposeAsync();
            host.Dispose();
        }
    }

    private static async Task<List<string>> DatabasesAsync()
    {
        await using var connection = new NpgsqlConnection(ApiSharedPostgres.Server.AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT datname FROM pg_database ORDER BY datname", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }
}

[CollectionDefinition(OwnContainerApiFactoryFixtureTests.Name, DisableParallelization = true)]
public sealed class OwnContainerApiFactoryFixtureCollection;

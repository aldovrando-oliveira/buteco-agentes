using Buteco.Tests.Shared;
using Buteco.Workers.Agents;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Buteco.Workers.Tests;

/// <summary>
/// O servidor Postgres compartilhado do workers (change workers-postgres-compartilhado, #355): o banco de uma classe
/// some no descarte, o do template tem a última migration espelho (D2, D3), os sufixos que as classes acrescentam à
/// connection string continuam valendo (D3), e o lock de contexto, a contagem e o término dos guardas não atravessam
/// bancos (D5).
/// </summary>
public class WorkerSharedPostgresTests
{
    private static SharedPostgresServer Server => WorkerSharedPostgres.Server;

    [Fact]
    public async Task TwoRequests_GiveTwoDatabases()
    {
        await using var first = await Server.CreateFromTemplateAsync();
        await using var second = await Server.CreateFromTemplateAsync();

        Assert.NotEqual(first.Name, second.Name);
        Assert.NotEqual(first.ConnectionString, second.ConnectionString);
    }

    [Fact]
    public async Task TheTemplateDatabase_HasTheLastMirrorMigrationOfTheAssembly()
    {
        await using var database = await Server.CreateFromTemplateAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(database.ConnectionString).Options;
        await using var dbContext = new AppDbContext(options);

        var last = dbContext.Database.GetMigrations().Last();
        var applied = await dbContext.Database.GetAppliedMigrationsAsync();

        Assert.Equal(last, applied.Last());
        Assert.Empty(await dbContext.Database.GetPendingMigrationsAsync());
    }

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

    // As duas formas que a ConversationContextLockFailureTests acrescenta à connection string da fixture: a última
    // ocorrência da chave vence, mesmo com o Pooling=true que a connection string do banco da classe já traz.
    [Fact]
    public async Task SuffixesAppendedToTheClassConnectionString_StillWin()
    {
        await using var database = await Server.CreateFromTemplateAsync();
        var classDatabase = new ClassDatabase(database);

        var timeout = new NpgsqlConnectionStringBuilder($"{classDatabase.GetConnectionString()};Command Timeout=3");
        var unpooled = new NpgsqlConnectionStringBuilder($"{classDatabase.GetConnectionString()};Pooling=false");

        Assert.Equal(3, timeout.CommandTimeout);
        Assert.True(new NpgsqlConnectionStringBuilder(classDatabase.GetConnectionString()).Pooling);
        Assert.False(unpooled.Pooling);
        Assert.Equal(database.Name, timeout.Database);
    }

    // D5, cenário 1: o lock de contexto seguro no banco A não conta para o guarda rodado no banco B.
    [Fact]
    public async Task AContextLockInAnotherDatabase_DoesNotSatisfyTheCount()
    {
        var (agentId, contextId) = (Guid.NewGuid(), $"ctx-{Guid.NewGuid():N}");
        await using var a = await Server.CreateFromTemplateAsync();
        await using var b = await Server.CreateFromTemplateAsync();

        await using var holder = await HoldContextLockAsync(a, agentId, contextId);

        Assert.Equal(1, await ContextAdvisoryLocks.CountAsync(Unpooled(a), agentId, contextId));
        Assert.Equal(0, await ContextAdvisoryLocks.CountAsync(Unpooled(b), agentId, contextId));
    }

    // D5, cenário 2: com o mesmo par seguro em A e em B, o término rodado em B derruba só a sessão de B.
    [Fact]
    public async Task TerminatingTheHolder_DoesNotReachAnotherDatabase()
    {
        var (agentId, contextId) = (Guid.NewGuid(), $"ctx-{Guid.NewGuid():N}");
        await using var a = await Server.CreateFromTemplateAsync();
        await using var b = await Server.CreateFromTemplateAsync();

        await using var holderA = await HoldContextLockAsync(a, agentId, contextId);
        await using var holderB = await HoldContextLockAsync(b, agentId, contextId);

        Assert.Equal(1, await ContextAdvisoryLocks.TerminateHolderAsync(Unpooled(b), agentId, contextId));

        await using var stillAlive = new NpgsqlCommand("SELECT 1", holderA);
        Assert.Equal(1, (int)(await stillAlive.ExecuteScalarAsync())!);
        Assert.Equal(1, await ContextAdvisoryLocks.CountAsync(Unpooled(a), agentId, contextId));
        Assert.Equal(0, await ContextAdvisoryLocks.CountAsync(Unpooled(b), agentId, contextId));
    }

    // D5, cenário 3: lock consultivo é por banco. Com o par seguro em A, o ConversationContextLock real, com o
    // AppDbContext apontado para B e o mesmo par, adquire dentro do Command Timeout curto que a
    // ConversationContextLockFailureTests usa.
    [Fact]
    public async Task TheSameContextKeyHeldInOneDatabase_DoesNotBlockAcquisitionOnAnother()
    {
        var (agentId, contextId) = (Guid.NewGuid(), $"ctx-{Guid.NewGuid():N}");
        await using var a = await Server.CreateFromTemplateAsync();
        await using var b = await Server.CreateFromTemplateAsync();
        await using var holder = await HoldContextLockAsync(a, agentId, contextId);

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options =>
            options.UseButecoAgentsNpgsql($"{b.ConnectionString};Command Timeout=3"));
        await using var provider = services.BuildServiceProvider();

        await using var acquired = await ConversationContextLock.AcquireAsync(
            provider.GetRequiredService<IServiceScopeFactory>(), agentId, contextId, CancellationToken.None);

        Assert.Equal(1, await ContextAdvisoryLocks.CountAsync(Unpooled(b), agentId, contextId));
        Assert.Equal(1, await ContextAdvisoryLocks.CountAsync(Unpooled(a), agentId, contextId));
    }

    private static string Unpooled(SharedDatabase database) =>
        new NpgsqlConnectionStringBuilder(database.ConnectionString) { Pooling = false }.ConnectionString;

    // A mesma forma do HoldLockAsync da ConversationContextLockFailureTests: uma sessão própria, sem pool.
    private static async Task<NpgsqlConnection> HoldContextLockAsync(SharedDatabase database, Guid agentId, string contextId)
    {
        var connection = new NpgsqlConnection(Unpooled(database));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT pg_advisory_lock(hashtext(@a), hashtext(@c))", connection);
        command.Parameters.AddWithValue("a", agentId.ToString());
        command.Parameters.AddWithValue("c", contextId);
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    private static async Task<long> AdminCountAsync(string sql, string name)
    {
        await using var connection = new NpgsqlConnection(Server.AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("name", name);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}

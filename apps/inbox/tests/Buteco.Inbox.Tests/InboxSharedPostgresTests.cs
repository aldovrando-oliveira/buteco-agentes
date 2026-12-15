using System.Diagnostics;
using System.Globalization;
using Buteco.Inbox.Infrastructure;
using Buteco.Inbox.Tests.Support;
using Buteco.Tests.Shared;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit.Abstractions;

namespace Buteco.Inbox.Tests;

/// <summary>
/// O servidor Postgres compartilhado do inbox (change inbox-tests-postgres-compartilhado, #356): bancos distintos, o
/// template com a última migration do inbox e o banco descartado sem sessão (D2), e a limpeza dos servidores órfãos
/// pelo rótulo do dono (D3, #370).
/// </summary>
public class InboxSharedPostgresTests(ITestOutputHelper output)
{
    private static SharedPostgresServer Server => InboxSharedPostgres.Server;

    [Fact]
    public async Task TwoRequests_GiveTwoDatabases()
    {
        await using var first = await Server.CreateFromTemplateAsync();
        await using var second = await Server.CreateFromTemplateAsync();

        Assert.NotEqual(first.Name, second.Name);
        Assert.NotEqual(first.ConnectionString, second.ConnectionString);
    }

    [Fact]
    public async Task TheTemplateDatabase_HasTheLastMigrationOfTheInbox()
    {
        await using var database = await Server.CreateFromTemplateAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).Options;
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

    // D3, cenário 1: o servidor de um processo que terminou é removido.
    [Fact]
    public async Task AServerWhoseOwnerProcessEnded_IsRemoved()
    {
        var deadPid = await StartAndWaitForAProcessToEndAsync();

        await WithLabeledContainerAsync(Owner(deadPid, DateTime.UtcNow), async (client, id) =>
        {
            var cleanup = await SharedPostgresServer.RemoveOrphansAsync();
            output.WriteLine($"limpeza: {cleanup.Found} com o rótulo, {cleanup.Removed.Count} removidos, {cleanup.WithoutOwner} sem dono");

            Assert.False(await ExistsAsync(client, id));
        });
    }

    // D3, cenário 2: o servidor de um processo vivo fica.
    [Fact]
    public async Task AServerWhoseOwnerIsAlive_Stays()
    {
        var (pid, started, _) = SharedPostgresServer.CurrentOwner();

        await WithLabeledContainerAsync(Owner(pid, new DateTime(started, DateTimeKind.Utc)), async (client, id) =>
        {
            await SharedPostgresServer.RemoveOrphansAsync();

            Assert.True(await ExistsAsync(client, id));
        });
    }

    // D3, cenário 3: o instante lido de novo, por outra leitura do mesmo processo, difere do rótulo dentro da tolerância;
    // o dono continua vivo e o servidor fica. Os 500 ms fazem a comparação exata reprovar.
    [Fact]
    public async Task AServerWhoseOwnerIsAlive_WithTheStartInstantReadAgain_Stays()
    {
        DateTime readAgain;
        using (var process = Process.GetProcessById(Environment.ProcessId))
        {
            readAgain = process.StartTime.ToUniversalTime();
        }

        await WithLabeledContainerAsync(Owner(Environment.ProcessId, readAgain.AddMilliseconds(500)), async (client, id) =>
        {
            await SharedPostgresServer.RemoveOrphansAsync();

            Assert.True(await ExistsAsync(client, id));
        });
    }

    // D3, cenário 4: o PID dono existe, mas com instante de início fora da tolerância: é outro processo, e o servidor é
    // órfão.
    [Fact]
    public async Task AServerWhoseOwnerPidWasReused_IsRemoved()
    {
        var (pid, started, _) = SharedPostgresServer.CurrentOwner();
        var otherStart = new DateTime(started, DateTimeKind.Utc) - TimeSpan.FromSeconds(2);

        await WithLabeledContainerAsync(Owner(pid, otherStart), async (client, id) =>
        {
            await SharedPostgresServer.RemoveOrphansAsync();

            Assert.False(await ExistsAsync(client, id));
        });
    }

    // D3, cenário 5: o contêiner sem os rótulos do dono (os servidores de antes desta change) fica e é contado.
    [Fact]
    public async Task AServerWithoutOwnerLabels_Stays_AndIsCounted()
    {
        await WithLabeledContainerAsync(new Dictionary<string, string>(), async (client, id) =>
        {
            var cleanup = await SharedPostgresServer.RemoveOrphansAsync();

            Assert.True(await ExistsAsync(client, id));
            Assert.True(cleanup.WithoutOwner >= 1);
        });
    }

    // D3, cenário 6: o servidor do processo sobe com os três rótulos do dono, e a limpeza de órfãos rodou antes dele.
    // O StartupCleanup só existe se o StartAsync chamou a limpeza: é o guarda da chamada.
    [Fact]
    public async Task TheServerOfThisProcess_CarriesTheOwnerLabels()
    {
        await using var database = await Server.CreateFromTemplateAsync();
        using var client = SharedPostgresServer.CreateDockerClient();

        var labels = (await client.Containers.InspectContainerAsync(Server.ContainerId)).Config!.Labels!;
        var (pid, started, host) = SharedPostgresServer.CurrentOwner();

        Assert.Equal(pid.ToString(CultureInfo.InvariantCulture), labels[SharedPostgresServer.OwnerPidLabel]);
        Assert.Equal(host, labels[SharedPostgresServer.OwnerHostLabel]);
        var labeled = new DateTime(long.Parse(labels[SharedPostgresServer.OwnerStartedLabel], CultureInfo.InvariantCulture), DateTimeKind.Utc);
        Assert.True((labeled - new DateTime(started, DateTimeKind.Utc)).Duration() <= SharedPostgresServer.OwnerStartTolerance);
        Assert.NotNull(Server.StartupCleanup);
    }

    private static Dictionary<string, string> Owner(int pid, DateTime startedUtc) => new()
    {
        [SharedPostgresServer.OwnerPidLabel] = pid.ToString(CultureInfo.InvariantCulture),
        [SharedPostgresServer.OwnerStartedLabel] = startedUtc.Ticks.ToString(CultureInfo.InvariantCulture),
        [SharedPostgresServer.OwnerHostLabel] = Environment.MachineName,
    };

    /// <summary>
    /// Um contêiner criado, sem iniciar, com o rótulo do servidor compartilhado e os rótulos de dono dados, da imagem que
    /// o servidor do processo já baixou. O teste o remove no fim, se ainda existir.
    /// </summary>
    private static async Task WithLabeledContainerAsync(
        IDictionary<string, string> ownerLabels, Func<DockerClient, string, Task> body)
    {
        // O servidor do processo sobe antes: a imagem está aqui, e a limpeza da subida já passou.
        await using (await Server.CreateEmptyAsync())
        {
        }

        using var client = SharedPostgresServer.CreateDockerClient();
        var labels = new Dictionary<string, string>(ownerLabels) { [SharedPostgresServer.Label] = "1" };
        var created = await client.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = InboxSharedPostgres.Image,
            Labels = labels,
        });

        try
        {
            await body(client, created.ID);
        }
        finally
        {
            try
            {
                await client.Containers.RemoveContainerAsync(created.ID, new ContainerRemoveParameters { Force = true, RemoveVolumes = true });
            }
            catch (DockerContainerNotFoundException)
            {
            }
        }
    }

    private static async Task<bool> ExistsAsync(DockerClient client, string id)
    {
        try
        {
            await client.Containers.InspectContainerAsync(id);
            return true;
        }
        catch (DockerContainerNotFoundException)
        {
            return false;
        }
    }

    private static async Task<int> StartAndWaitForAProcessToEndAsync()
    {
        using var process = Process.Start(new ProcessStartInfo("/bin/sh", ["-c", "exit 0"]) { UseShellExecute = false })!;
        await process.WaitForExitAsync();
        return process.Id;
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

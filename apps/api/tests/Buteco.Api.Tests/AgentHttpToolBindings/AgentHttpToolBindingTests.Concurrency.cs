using System.Net;
using System.Net.Http.Json;
using Npgsql;

namespace Buteco.Api.Tests.AgentHttpToolBindings;

/// <summary>
/// As quatro corridas do D8 (requisito "A colisão é garantida pelo banco, sem bloqueio global"). A intercalação é
/// forçada por um bloqueio que o próprio teste segura numa conexão sua, sem gancho no código: o pedido só é solto
/// depois de visto esperando um bloqueio em <c>pg_stat_activity</c>, neste banco. Por isso cada guarda destes casos
/// reprova sempre, e não "com alta probabilidade".
/// </summary>
public partial class AgentHttpToolBindingTests
{
    private async Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction)> OpenHolderAsync()
    {
        var connection = new NpgsqlConnection(factory.PostgresConnectionString);
        await connection.OpenAsync();
        return (connection, await connection.BeginTransactionAsync());
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        for (var i = 0; i < values.Length; i++)
        {
            command.Parameters.AddWithValue($"p{i}", values[i]);
        }

        await command.ExecuteNonQueryAsync();
    }

    // Espera, por até 30 s, um backend deste banco parado num bloqueio. Sem isso o teste soltaria o bloqueio antes de
    // o pedido chegar a ele, e o guarda passaria por acaso.
    private static async Task WaitUntilSomeoneIsBlockedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Task pending)
    {
        for (var attempt = 0; attempt < 300; attempt++)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND pid <> pg_backend_pid()",
                connection,
                transaction);
            if ((long)(await command.ExecuteScalarAsync())! > 0)
            {
                return;
            }

            Assert.False(pending.IsCompleted, "O pedido terminou sem esperar o bloqueio que o teste segura.");
            await Task.Delay(100);
        }

        Assert.Fail("Nenhum pedido ficou esperando o bloqueio em 30 s.");
    }

    // Corrida 1: dois renomeios simultâneos para o mesmo nome. Quem decide é o índice, qualquer que seja a ordem.
    [Fact]
    public async Task Race1_TwoSimultaneousRenamesToTheSameName_OneIsRejected()
    {
        var toolA = await CreateToolAsync("Corrida 1 A");
        var toolB = await CreateToolAsync("Corrida 1 B");
        var x = await CreateOperationAsync(toolA, "corrida1_x");
        var y = await CreateOperationAsync(toolB, "corrida1_y");
        var agent = await CreateAgentAsync("Corrida 1");
        await PutHttpToolsAsync(agent, [x, y]);

        var responses = await Task.WhenAll(RenameAsync(toolA, x, "corrida1_z"), RenameAsync(toolB, y, "corrida1_z"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], responses.Select(response => response.StatusCode).Order());
        var names = new[] { await OperationNameAsync(x), await OperationNameAsync(y) };
        Assert.Single(names, name => name == "corrida1_z");
        await AssertCopiesInSyncAsync();
    }

    // Corrida 2: o PUT vincula x enquanto x é renomeada numa transação aberta. A cópia sai com o nome novo.
    [Fact]
    public async Task Race2_PutDuringARename_CopiesTheNewName()
    {
        var tool = await CreateToolAsync("Corrida 2");
        var x = await CreateOperationAsync(tool, "corrida2_x");
        var agent = await CreateAgentAsync("Corrida 2");
        var (connection, transaction) = await OpenHolderAsync();
        await using (connection)
        {
            await ExecuteAsync(connection, transaction, """SELECT 1 FROM http_tool_operations WHERE "Id" = @p0 FOR UPDATE""", x);
            var put = PutHttpToolsAsync(agent, [x]);
            await WaitUntilSomeoneIsBlockedAsync(connection, transaction, put);

            await ExecuteAsync(connection, transaction, """UPDATE http_tool_operations SET "FunctionName" = 'corrida2_w' WHERE "Id" = @p0""", x);
            await ExecuteAsync(connection, transaction, """UPDATE agent_http_tool_operations SET "FunctionName" = 'corrida2_w' WHERE "OperationId" = @p0""", x);
            await transaction.CommitAsync();

            var response = await put;
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }

        Assert.Equal("corrida2_w", await OperationNameAsync(x));
        await AssertCopiesInSyncAsync();
    }

    // Corrida 3: outro PUT do mesmo agente, com a função z de A, ainda sem commit; este PUT grava só z de B.
    [Fact]
    public async Task Race3_TwoPutsOnTheSameAgent_TheLastWins_WithoutCollision()
    {
        var z1 = await CreateOperationAsync(await CreateToolAsync("Corrida 3 A"), "corrida3_z");
        var z2 = await CreateOperationAsync(await CreateToolAsync("Corrida 3 B"), "corrida3_z");
        var agent = await CreateAgentAsync("Corrida 3");
        var (connection, transaction) = await OpenHolderAsync();
        await using (connection)
        {
            await ExecuteAsync(connection, transaction, """SELECT 1 FROM agents WHERE "Id" = @p0 FOR UPDATE""", agent);
            await ExecuteAsync(connection, transaction, """INSERT INTO agent_http_tool_operations ("AgentId", "OperationId", "FunctionName") VALUES (@p0, @p1, 'corrida3_z')""", agent, z1);
            var put = PutHttpToolsAsync(agent, [z2]);
            await WaitUntilSomeoneIsBlockedAsync(connection, transaction, put);
            await transaction.CommitAsync();

            var httpTools = await HttpToolsOfAsync(await put);
            Assert.Equal([z2], Assert.Single(httpTools).Operations);
        }
    }

    // Corrida 4: a operação é excluída numa transação aberta, o PUT a inclui, e a exclusão faz commit.
    [Fact]
    public async Task Race4_OperationDeletedDuringThePut_Is400_NotA500()
    {
        var tool = await CreateToolAsync("Corrida 4");
        var kept = await CreateOperationAsync(tool, "corrida4_mantida");
        var deleted = await CreateOperationAsync(tool, "corrida4_excluida");
        var agent = await CreateAgentAsync("Corrida 4");
        var (connection, transaction) = await OpenHolderAsync();
        await using (connection)
        {
            await ExecuteAsync(connection, transaction, """DELETE FROM http_tool_operations WHERE "Id" = @p0""", deleted);
            var put = PutHttpToolsAsync(agent, [kept, deleted]);
            await WaitUntilSomeoneIsBlockedAsync(connection, transaction, put);
            await transaction.CommitAsync();

            var errors = await ErrorsAsync(await put, "operationIds");
            Assert.Contains(deleted.ToString(), errors[0]);
        }

        Assert.Empty(HttpToolsOf(await GetAgentAsync(agent)));
    }
}

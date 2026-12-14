using Npgsql;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// As consultas dos guardas sobre o lock de contexto (<c>pg_advisory_lock(hashtext(agente), hashtext(contexto))</c>),
/// filtradas pelo banco da conexão (change workers-postgres-compartilhado, #355, D5). No servidor compartilhado, o
/// <c>pg_locks</c> mostra os locks de todos os bancos: sem o filtro, o lock de outra classe contaria para o guarda, e o
/// término derrubaria a sessão de outra classe com o mesmo par de hashes.
/// </summary>
/// <remarks>
/// <c>pg_advisory_lock(int4, int4)</c> aparece em <c>pg_locks</c> com <c>objsubid = 2</c> e as duas chaves em
/// <c>classid</c>/<c>objid</c>, que são <c>oid</c> (sem sinal): daí a máscara sobre o <c>hashtext</c>, que é
/// <c>int4</c> com sinal. O <c>objsubid = 2</c> é obrigatório: um lock de chave única qualquer pode ter o mesmo par
/// por coincidência (ver <c>ConversationContextLockFailureTests</c>).
/// </remarks>
public static class ContextAdvisoryLocks
{
    private const string SameKeyInThisDatabase =
        """
        l.locktype = 'advisory' AND l.objsubid = 2
          AND l.database = (SELECT oid FROM pg_database WHERE datname = current_database())
          AND l.classid::bigint = (hashtext(@agent)::bigint & 4294967295)
          AND l.objid::bigint = (hashtext(@context)::bigint & 4294967295)
        """;

    /// <summary>Quantos locks de contexto do par estão concedidos no banco da connection string.</summary>
    public static async Task<long> CountAsync(string connectionString, Guid agentId, string contextId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"SELECT count(*) FROM pg_locks l WHERE {SameKeyInThisDatabase} AND l.granted", connection);
        command.Parameters.AddWithValue("agent", agentId.ToString());
        command.Parameters.AddWithValue("context", contextId);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>
    /// Derruba as sessões que seguram o lock de contexto do par no banco da connection string, e devolve quantas.
    /// </summary>
    public static async Task<int> TerminateHolderAsync(string connectionString, Guid agentId, string contextId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"SELECT pg_terminate_backend(l.pid) FROM pg_locks l WHERE {SameKeyInThisDatabase}", connection);
        command.Parameters.AddWithValue("agent", agentId.ToString());
        command.Parameters.AddWithValue("context", contextId);

        var terminated = 0;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            terminated++;
        }

        return terminated;
    }
}

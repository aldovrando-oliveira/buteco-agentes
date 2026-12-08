using Npgsql;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// As consultas de espera que os guardas de concorrência fazem ao servidor, filtradas pelo próprio banco (change
/// api-postgres-compartilhado, #354, D7). No servidor compartilhado, uma consulta sem esse filtro veria a espera de outra
/// classe, em outro banco, e soltaria o bloqueio antes de o pedido da classe chegar a ele: o guarda passaria por acaso.
/// Ficam aqui para os cenários da <c>SharedPostgresServerTests</c> exercitarem a mesma linha que os guardas usam.
/// </summary>
public static class LockWaits
{
    /// <summary>Locks consultivos não concedidos neste banco (antes, <c>UserRoleChangeTests</c> contava o servidor inteiro).</summary>
    public const string AdvisoryWaitersSql =
        "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted"
        + " AND database = (SELECT oid FROM pg_database WHERE datname = current_database())";

    /// <summary>Sessões deste banco paradas num bloqueio, fora a própria (o texto da <c>AgentHttpToolBindingTests</c>, #344).</summary>
    public const string BlockedBackendsSql =
        "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND pid <> pg_backend_pid()";

    public static Task<long> AdvisoryWaitersAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction = null) =>
        CountAsync(AdvisoryWaitersSql, connection, transaction);

    public static Task<long> BlockedBackendsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction = null) =>
        CountAsync(BlockedBackendsSql, connection, transaction);

    private static async Task<long> CountAsync(string sql, NpgsqlConnection connection, NpgsqlTransaction? transaction)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}

using Buteco.Tests.Shared;

namespace ApiConnectorsRoundTrip.Tests.Support;

/// <summary>
/// O servidor Postgres compartilhado do <c>ApiConnectorsRoundTrip</c> (change inbox-tests-postgres-compartilhado,
/// #356, D1, D2 e D9). As classes deste projeto são <c>[vazio]</c> (D6.3 da #352): o acordo entre o api e o connectors
/// corre sobre as migrations reais do api aplicadas do zero em cada classe. Por isso o template fica inalcançável: o delegado de
/// migração lança, e um pedido de banco do template por engano reprova a classe em vez de testar outro caminho.
/// </summary>
public static class ApiConnectorsSharedPostgres
{
    /// <summary>A imagem das fixtures de antes: as migrations do api criam a extensão <c>vector</c>.</summary>
    public const string Image = "pgvector/pgvector:pg18";

    /// <summary>
    /// O <c>max_connections</c> do servidor, pela medida da D7. Nulo é o padrão da imagem (100).
    /// </summary>
    public static readonly int? MaxConnections = null;

    /// <summary>
    /// Só para a rodada de diagnóstico da D7: sobe o servidor com outro <c>max_connections</c>. Ausente em toda outra
    /// rodada.
    /// </summary>
    public const string MaxConnectionsVariable = "BUTECO_TESTES_PG_MAX_CONNECTIONS";

    public static SharedPostgresServer Server { get; } = new(Image, RefuseTemplate, ResolveMaxConnections());

    private static int? ResolveMaxConnections() =>
        int.TryParse(Environment.GetEnvironmentVariable(MaxConnectionsVariable), out var value) ? value : MaxConnections;

    private static Task RefuseTemplate(string connectionString) =>
        throw new InvalidOperationException(
            "as classes deste projeto são [vazio]: o banco parte do vazio e as migrations reais do api correm do zero " +
            "(D6.3 da #352); peça CreateEmptyAsync, nunca o template");
}

/// <summary>
/// O banco vazio de uma classe no servidor compartilhado, com a mesma superfície do contêiner que a fixture tinha:
/// <c>StartAsync</c> no <c>InitializeAsync</c>, <c>GetConnectionString()</c> e <c>DisposeAsync</c>. O banco é criado
/// no <c>StartAsync</c> e apagado no <c>DisposeAsync</c>; descartar sem ter criado não faz nada.
/// </summary>
public sealed class EmptyDatabase
{
    private SharedDatabase? _database;

    /// <summary>O nome do banco no servidor compartilhado.</summary>
    public string Name => Database.Name;

    public async Task StartAsync() => _database = await ApiConnectorsSharedPostgres.Server.CreateEmptyAsync();

    /// <summary>A connection string do banco, com pool.</summary>
    public string GetConnectionString() => Database.ConnectionString;

    public ValueTask DisposeAsync() => _database?.DisposeAsync() ?? ValueTask.CompletedTask;

    private SharedDatabase Database =>
        _database ?? throw new InvalidOperationException("o banco ainda não foi criado (StartAsync)");
}

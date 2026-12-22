using System.Collections.Concurrent;
using Buteco.Tests.Shared;
using Npgsql;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// Os bancos vazios das classes de teste de migração, no servidor compartilhado do processo (change
/// api-postgres-compartilhado, #354, D4). O mesmo contrato da antiga fixture de migração com contêiner próprio:
/// <see cref="CreateDatabaseAsync"/> devolve a connection string de um banco vazio, de nome único, e cada teste decide
/// até onde migrar. A diferença é o contêiner: em vez de um só desta coleção, o do servidor compartilhado, e os bancos
/// que ela criou são apagados no fim da coleção.
/// </summary>
public sealed class SharedMigrationDatabases : IAsyncLifetime
{
    private readonly ConcurrentQueue<SharedDatabase> _databases = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        while (_databases.TryDequeue(out var database))
        {
            await database.DisposeAsync();
        }
    }

    /// <summary>
    /// Cria um banco vazio (do <c>template1</c>, sem o schema do app) e devolve a connection string dele. Nada é migrado
    /// aqui.
    /// </summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var database = await ApiSharedPostgres.Server.CreateEmptyAsync();
        _databases.Enqueue(database);

        // Sem pool. A coleção é serial, e cada teste das classes com IAsyncLifetime pede um banco, que só é apagado no
        // fim dela; com pool, cada banco guardava uma conexão ociosa até lá (a 1ª rodada da tarefa 2.7 reprovou por
        // 53300 a 100, e o diagnóstico a 1000 viu 59 bancos com conexão no fim da coleção). O ClearPool não alcança:
        // com o UseVector(), o EF monta um NpgsqlDataSource próprio, com pool separado do global.
        return new NpgsqlConnectionStringBuilder(database.ConnectionString) { Pooling = false }.ConnectionString;
    }
}

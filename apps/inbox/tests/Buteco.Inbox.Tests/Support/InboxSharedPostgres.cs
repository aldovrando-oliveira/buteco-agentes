using Buteco.Inbox.Infrastructure;
using Buteco.Tests.Shared;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Inbox.Tests.Support;

/// <summary>
/// O servidor Postgres compartilhado do <c>apps/inbox</c>: a instância do <see cref="SharedPostgresServer"/> do processo,
/// com a imagem das fixtures de antes (<c>postgres:18</c>) e o template migrado pelo <see cref="AppDbContext"/> do inbox
/// (change inbox-tests-postgres-compartilhado, #356, D2 e D9). É o único lugar do inbox que conhece o arquivo de
/// <c>tests/Shared/</c>.
/// </summary>
public static class InboxSharedPostgres
{
    public const string Image = "postgres:18";

    /// <summary>
    /// O <c>max_connections</c> do servidor, pela medida da D7. Nulo é o padrão da imagem (100).
    /// </summary>
    public static readonly int? MaxConnections = null;

    /// <summary>
    /// Só para a rodada de diagnóstico da D7: sobe o servidor com outro <c>max_connections</c>, para a medida do pico
    /// não ser cortada pelo próprio limite. Ausente em toda outra rodada.
    /// </summary>
    public const string MaxConnectionsVariable = "BUTECO_TESTES_PG_MAX_CONNECTIONS";

    public static SharedPostgresServer Server { get; } = new(Image, MigrateTemplateAsync, ResolveMaxConnections());

    private static int? ResolveMaxConnections() =>
        int.TryParse(Environment.GetEnvironmentVariable(MaxConnectionsVariable), out var value) ? value : MaxConnections;

    private static async Task MigrateTemplateAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.MigrateAsync();
    }
}

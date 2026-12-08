using Buteco.Api.Infrastructure;
using Buteco.Tests.Shared;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// O servidor Postgres compartilhado do <c>apps/api</c>: a instância do <see cref="SharedPostgresServer"/> do processo,
/// com a imagem e a migração do <see cref="AppDbContext"/> (change api-postgres-compartilhado, #354, D3). É o único
/// lugar do api que conhece o arquivo de <c>tests/Shared/</c>.
/// </summary>
public static class ApiSharedPostgres
{
    public const string Image = "pgvector/pgvector:pg18";

    /// <summary>
    /// O <c>max_connections</c> do servidor, pela medida da D9. Nulo é o padrão da imagem (100).
    /// </summary>
    public static readonly int? MaxConnections = null;

    /// <summary>
    /// Só para a rodada de diagnóstico da D9: sobe o servidor com outro <c>max_connections</c>, para a medida do pico
    /// não ser cortada pelo próprio limite. Ausente em toda outra rodada.
    /// </summary>
    public const string MaxConnectionsVariable = "BUTECO_TESTES_PG_MAX_CONNECTIONS";

    public static SharedPostgresServer Server { get; } = new(Image, MigrateTemplateAsync, ResolveMaxConnections());

    private static int? ResolveMaxConnections() =>
        int.TryParse(Environment.GetEnvironmentVariable(MaxConnectionsVariable), out var value) ? value : MaxConnections;

    private static async Task MigrateTemplateAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(connectionString).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.MigrateAsync();
    }
}

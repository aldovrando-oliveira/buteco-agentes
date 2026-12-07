using Buteco.Workers.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// Só o Postgres da <see cref="WorkerInfrastructureFixture"/>: mesma imagem, mesmo
/// banco, mesmas credenciais e a mesma migração, sem o RabbitMQ.
/// </summary>
/// <remarks>
/// Para as classes em que nenhum caso usa o broker como broker (convenção 5, forma
/// (a); change workers-sem-rabbitmq-nao-usado, D2): as que nunca o acessam e as que
/// o usavam só para entregar o job ao <c>AgentExecutionService</c>, que agora entram
/// pela chamada direta. Não há propriedade <c>RabbitMq</c> de propósito: uma classe
/// que passe a precisar do broker não compila com esta fixture e volta para a
/// <see cref="WorkerInfrastructureFixture"/>.
/// </remarks>
public sealed class WorkerPostgresFixture : IAsyncLifetime
{
    public PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("buteco_workers_test")
        .WithUsername("buteco")
        .WithPassword("buteco_test_password")
        .Build();

    public async Task InitializeAsync()
    {
        await Postgres.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseButecoAgentsNpgsql(Postgres.GetConnectionString())
            .Options;

        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await Postgres.DisposeAsync();
}

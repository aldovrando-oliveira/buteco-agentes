using Buteco.Workers.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Testcontainers.RabbitMq;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// O Postgres e o RabbitMQ de uma classe que usa o broker.
/// </summary>
/// <remarks>
/// Os dois motores são separados (change workers-postgres-compartilhado, #355, D3): o <b>Postgres</b> é um banco da
/// classe, copiado do template migrado, no servidor compartilhado do processo (<see cref="WorkerSharedPostgres"/>); o
/// <b>RabbitMQ</b> continua um contêiner próprio por classe, que sobe em paralelo com a criação do banco. No fim, o banco
/// é apagado com <c>DROP DATABASE … WITH (FORCE)</c> (os hosts dos casos já foram descartados por eles) e depois o
/// contêiner do broker.
/// </remarks>
public sealed class WorkerInfrastructureFixture : IAsyncLifetime
{
    public ClassDatabase Postgres { get; private set; } = null!;

    public RabbitMqContainer RabbitMq { get; } = new RabbitMqBuilder("rabbitmq:4.3-management")
        .WithUsername("buteco")
        .WithPassword("buteco_test_password")
        .Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(CreateDatabaseAsync(), RabbitMq.StartAsync());
    }

    private async Task CreateDatabaseAsync()
    {
        Postgres = new ClassDatabase(await WorkerSharedPostgres.Server.CreateFromTemplateAsync());

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseButecoAgentsNpgsql(Postgres.GetConnectionString())
            .Options;

        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        // Nulo só se o InitializeAsync falhou antes de pedir o banco.
        if (Postgres is not null)
        {
            await Postgres.DisposeAsync();
        }

        await RabbitMq.DisposeAsync();
    }
}

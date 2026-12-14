using Buteco.Workers.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// Só o Postgres da <see cref="WorkerInfrastructureFixture"/>: o mesmo banco do template e a mesma migração, sem o
/// RabbitMQ.
/// </summary>
/// <remarks>
/// <para>
/// Para as classes em que nenhum caso usa o broker como broker (convenção 5, forma
/// (a); change workers-sem-rabbitmq-nao-usado, D2): as que nunca o acessam e as que
/// o usavam só para entregar o job ao <c>AgentExecutionService</c>, que agora entram
/// pela chamada direta. Não há propriedade <c>RabbitMq</c> de propósito: uma classe
/// que passe a precisar do broker não compila com esta fixture e volta para a
/// <see cref="WorkerInfrastructureFixture"/>.
/// </para>
/// <para>
/// O banco é da classe, copiado do template migrado, no servidor compartilhado do processo
/// (<see cref="WorkerSharedPostgres"/>; change workers-postgres-compartilhado, #355, D3). Os hosts que os casos montam
/// são descartados por eles, antes do fim da classe; no fim, o banco é apagado com <c>DROP DATABASE … WITH (FORCE)</c>,
/// que encerra as sessões do pool que o <c>UseVector()</c> mantém no processo. A garantia contra conexão acumulada é o
/// pico medido da D8.
/// </para>
/// </remarks>
public sealed class WorkerPostgresFixture : IAsyncLifetime
{
    public ClassDatabase Postgres { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Postgres = new ClassDatabase(await WorkerSharedPostgres.Server.CreateFromTemplateAsync());

        // No banco do template não aplica nada: continua dizendo o que a fixture garante.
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
    }
}

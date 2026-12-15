namespace Buteco.Inbox.Tests.Support;

// Mesmo mecanismo de WorkerInfrastructureFixture (apps/workers) — só
// Postgres, sem WebApplicationFactory: os testes de restart/concorrência
// (tasks.md 6.6/6.7) constroem seus próprios IHost mínimos com
// Host.CreateApplicationBuilder(), mesmo padrão de
// AgentDelegationConcurrencyTests (apps/workers).
//
// O banco é o da classe no servidor compartilhado do processo, copiado do
// template migrado (change inbox-tests-postgres-compartilhado, #356, D2 e D9),
// e é apagado no fim da classe. Os hosts que as classes constroem são delas, e
// elas os param antes do fim.
public sealed class PostgresOnlyFixture : IAsyncLifetime
{
    private ClassDatabase? _postgres;

    public ClassDatabase Postgres =>
        _postgres ?? throw new InvalidOperationException("o banco da classe ainda não foi criado (InitializeAsync)");

    public async Task InitializeAsync() =>
        _postgres = new ClassDatabase(await InboxSharedPostgres.Server.CreateFromTemplateAsync());

    public async Task DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }
}

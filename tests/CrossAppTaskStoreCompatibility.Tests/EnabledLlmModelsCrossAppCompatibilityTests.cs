using CrossAppTaskStoreCompatibility.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ApiDbContext = Buteco.Api.Infrastructure.AppDbContext;
using ApiEnabledLlmModel = Buteco.Api.Providers.Entities.EnabledLlmModel;
using WorkerDbContext = Buteco.Workers.Infrastructure.AppDbContext;

namespace CrossAppTaskStoreCompatibility.Tests;

/// <summary>
/// O acordo da lista curada entre os dois contextos (design.md da change
/// modelos-curados-por-provedor, D9; convenção 11): o banco é migrado pelas migrations REAIS do
/// <c>apps/api</c>, com a carga inicial, e o contexto espelho do <c>apps/workers</c> lê um par
/// da carga e um par gravado pelo modelo EF do <c>apps/api</c>, o mesmo que a rota de habilitar
/// usa. Fixture montada com o mesmo modelo dos dois lados não provaria nada.
/// <para>
/// A classe não tem banco (change inbox-logica-pura-fora-do-conteiner, #386, D4): o caso que lê o banco cria e
/// descarta o próprio, e o caso do espelho, que compara duas constantes, roda sem banco. Nenhum caso muda de classe,
/// então os nomes ficam.
/// </para>
/// </summary>
public class EnabledLlmModelsCrossAppCompatibilityTests
{
    [Fact]
    public async Task WorkersReads_APairFromTheSeed_AndAPairWrittenByTheApi()
    {
        // O banco vazio do caso no servidor compartilhado do processo, com as migrations do api do zero (#356, D2).
        var postgres = new EmptyDatabase();
        await postgres.StartAsync();
        try
        {
            var apiServices = new ServiceCollection();
            apiServices.AddDbContext<ApiDbContext>(options => options.UseButecoAgentsNpgsql(postgres.GetConnectionString()));
            var apiScopeFactory = apiServices.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

            using (var scope = apiScopeFactory.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<ApiDbContext>().Database.MigrateAsync();
            }

            using (var scope = apiScopeFactory.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
                dbContext.EnabledLlmModels.Add(new ApiEnabledLlmModel("gemini", "gemini-habilitado-pelo-api"));
                await dbContext.SaveChangesAsync();
            }

            await using var workerContext = CreateWorkerContext(postgres.GetConnectionString());
            var pairs = await workerContext.EnabledLlmModels.AsNoTracking()
                .Select(enabled => new { enabled.Provider, enabled.Model })
                .ToListAsync();

            Assert.Contains(pairs, pair => pair.Provider == "openai" && pair.Model == "gpt-5.6-sol");
            Assert.Contains(pairs, pair => pair.Provider == "gemini" && pair.Model == "gemini-habilitado-pelo-api");
            Assert.Equal(10, pairs.Count);
        }
        finally
        {
            await postgres.DisposeAsync();
        }
    }

    /// <summary>
    /// O espelho repete a carga (D8) para as fixtures do apps/workers; se ela divergir da do
    /// apps/api, os testes de lá rodariam sobre uma lista que produção nunca teve.
    /// </summary>
    [Fact]
    public void TheMirrorMigration_HasTheSameSeedAsTheApiOne() =>
        Assert.Equal(
            Buteco.Api.Infrastructure.Migrations.AddLlmEnabledModels.SeedSql,
            Buteco.Workers.Infrastructure.Migrations.AddLlmEnabledModels.SeedSql);

    private static WorkerDbContext CreateWorkerContext(string connectionString) =>
        new(new DbContextOptionsBuilder<WorkerDbContext>().UseButecoAgentsNpgsql(connectionString).Options);
}

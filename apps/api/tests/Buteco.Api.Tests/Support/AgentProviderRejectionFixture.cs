using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Buteco.Api.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Buteco.Api.Tests.Support;
using Buteco.Tests.Shared;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// Igual a <see cref="AgentDeactivationFixture"/> (Postgres efêmero +
/// <see cref="FakeTaskJobPublisher"/> como spy), usada para os testes de
/// rejeição de <c>SendMessage</c> por falta de provider utilizável (agente
/// sem Provider/Model ou com Provider que deixou de estar configurado).
/// </summary>
public sealed class AgentProviderRejectionFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // O banco do template desta classe no servidor compartilhado do processo (change api-postgres-compartilhado, #354,
    // D3), no lugar do contêiner próprio de antes.
    private SharedDatabase? _database;

    private string DatabaseConnectionString =>
        _database?.ConnectionString ?? throw new InvalidOperationException("o banco da classe ainda não foi criado");

    public FakeTaskJobPublisher TaskJobPublisher { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(TestAuthentication.ConfigOverrides));

        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbContextDescriptor is not null)
            {
                services.Remove(dbContextDescriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(DatabaseConnectionString));

            var publisherDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(ITaskJobPublisher));
            if (publisherDescriptor is not null)
            {
                services.Remove(publisherDescriptor);
            }

            services.AddSingleton<ITaskJobPublisher>(TaskJobPublisher);
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        TestAuthentication.AttachPanelToken(client, Services);
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        _database = await ApiSharedPostgres.Server.CreateFromTemplateAsync();

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();

        // O token padrão é assinado pelo anel (fixtures-token-emissor, D1): carrega já, pelo
        // mesmo caminho do primeiro pedido no gate.
        await Services.GetRequiredService<IdentityKeyRing>().EnsureLoadedAsync(CancellationToken.None);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        // O host antes do banco: os serviços de fundo param de usar o pool, e só então o banco é apagado.
        await DisposeAsync();
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }
}

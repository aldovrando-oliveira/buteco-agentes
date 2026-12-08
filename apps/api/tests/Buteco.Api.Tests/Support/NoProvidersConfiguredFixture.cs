using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Buteco.Api.Tests.Support;
using Buteco.Tests.Shared;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// Igual a <see cref="ApiFactoryFixture"/>, mas limpando explicitamente a
/// <c>ApiKey</c> dos três provedores — independente do que
/// <c>appsettings.Development.json</c> tiver localmente (esse arquivo é
/// ajustado livremente por quem desenvolve, não deveria ser pré-requisito
/// de teste) — para exercitar o caso de <c>GET /providers</c> com nenhum
/// provedor disponível.
/// </summary>
public sealed class NoProvidersConfiguredFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // O banco do template desta classe no servidor compartilhado do processo (change api-postgres-compartilhado, #354,
    // D3), no lugar do contêiner próprio de antes.
    private SharedDatabase? _database;

    private string DatabaseConnectionString =>
        _database?.ConnectionString ?? throw new InvalidOperationException("o banco da classe ainda não foi criado");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OpenAI:ApiKey"] = string.Empty,
                ["Anthropic:ApiKey"] = string.Empty,
                ["Gemini:ApiKey"] = string.Empty,
            });
            config.AddInMemoryCollection(TestAuthentication.ConfigOverrides);
        });

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(DatabaseConnectionString));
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

using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Buteco.Api.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.RabbitMq;
using Buteco.Api.Tests.Support;
using Buteco.Tests.Shared;

namespace Buteco.Api.Tests.Support;

public sealed class A2ATaskLifecycleFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // O banco do template desta classe no servidor compartilhado do processo (change api-postgres-compartilhado, #354,
    // D3), no lugar do contêiner próprio de antes.
    private SharedDatabase? _database;

    private string DatabaseConnectionString =>
        _database?.ConnectionString ?? throw new InvalidOperationException("o banco da classe ainda não foi criado");

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4.3-management")
        .WithUsername("buteco")
        .WithPassword("buteco_test_password")
        .Build();

    public RabbitMqContainer RabbitMq => _rabbitMq;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(TestAuthentication.ConfigOverrides));

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(DatabaseConnectionString));

            services.Configure<RabbitMqOptions>(options =>
            {
                options.Host = _rabbitMq.Hostname;
                options.Port = _rabbitMq.GetMappedPublicPort(5672);
                options.Username = "buteco";
                options.Password = "buteco_test_password";
            });
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        TestAuthentication.AttachPanelToken(client, Services);
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        var database = ApiSharedPostgres.Server.CreateFromTemplateAsync();
        await Task.WhenAll(database, _rabbitMq.StartAsync());
        _database = await database;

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

        await _rabbitMq.DisposeAsync();
    }
}

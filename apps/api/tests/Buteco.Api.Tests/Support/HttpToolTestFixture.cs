using Buteco.Api.HttpTools.Connectivity;
using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Buteco.Tests.Shared;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// O host real com o banco próprio para o catálogo de Ferramentas (change catalogo-de-ferramentas). O
/// endpoint de token falso fica no lugar do handler primário do client <c>HttpToolOAuthToken</c>, e o
/// do MCP (<c>McpOAuthToken</c>) tem um falso separado, para provar por qual client o pedido sai
/// (D7). A guarda de destino do client da Ferramenta é provada pelo <see cref="McpDestinationFixture"/>.
/// As linhas de log do host ficam em <see cref="Logs"/>.
/// </summary>
public sealed class HttpToolTestFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // O banco da classe, copiado do template no servidor compartilhado (change api-mcp-postgres-compartilhado, #378, D2):
    // só o banco mudou; a configuração do host e os falsos são os de antes.
    private SharedDatabase? _database;

    public FakeOAuthTokenEndpointHandler TokenEndpoint { get; } = new();

    public FakeOAuthTokenEndpointHandler McpTokenEndpoint { get; } = new();

    public IdentityIssuerLogCapture Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(TestAuthentication.ConfigOverrides));
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));

        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbContextDescriptor is not null)
            {
                services.Remove(dbContextDescriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(_database!.ConnectionString));

            services.AddHttpClient(HttpToolTokenTester.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => TokenEndpoint);
            services.AddHttpClient(McpOAuthTokenCaller.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => McpTokenEndpoint);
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
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        await Services.GetRequiredService<IdentityKeyRing>().EnsureLoadedAsync(CancellationToken.None);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        // O host antes do banco, como na ApiFactoryFixture: os serviços de fundo param de usar o pool, e só então o banco
        // é apagado.
        await DisposeAsync();
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }
}

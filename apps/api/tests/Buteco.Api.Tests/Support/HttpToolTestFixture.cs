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
using Testcontainers.PostgreSql;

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
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("buteco_agents_http_tool_test")
        .WithUsername("buteco")
        .WithPassword("buteco_test_password")
        .Build();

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

            services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(_postgres.GetConnectionString()));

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
        await _postgres.StartAsync();

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        await Services.GetRequiredService<IdentityKeyRing>().EnsureLoadedAsync(CancellationToken.None);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }
}

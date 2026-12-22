using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.OutboundAuth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Buteco.Tests.Shared;
using Buteco.Api.Tests.Support;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// Igual a <see cref="ApiFactoryFixture"/>, mas substitui o
/// <see cref="HttpMessageHandler"/> primário do cliente HTTP nomeado usado
/// por <see cref="McpConnectionTester"/> por <see cref="FakeMcpServerHttpMessageHandler"/>
/// — permite exercitar o handler/command real de teste de conexão MCP sem
/// nenhuma rede real (ver Decision 2 do design.md da change
/// backend-mcp-catalogo-vinculo).
/// </summary>
public sealed class McpConnectionTestFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // O banco da classe, copiado do template no servidor compartilhado (change api-mcp-postgres-compartilhado, #378, D2):
    // só o banco mudou; a configuração do host e os falsos são os de antes.
    private SharedDatabase? _database;

    public FakeMcpServerHttpMessageHandler McpServerHandler { get; } = new();

    // As linhas de log do host, no nível da configuração real (change
    // mcp-url-credencial-por-papel, D6: a troca de Url com a credencial mantida).
    public IdentityIssuerLogCapture Logs { get; } = new();

    // O endpoint de token falso do tipo OAuthClientCredentials (change
    // mcp-autenticacao-oauth-client-credentials, tarefa 4.5), no lugar do handler primário do client
    // McpOAuthToken. A guarda de destino desse client é provada pelo McpDestinationFixture (5.8).
    public FakeOAuthTokenEndpointHandler TokenEndpoint { get; } = new();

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

            services.AddHttpClient(McpConnectionTester.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => McpServerHandler);
            services.AddHttpClient(McpOAuthTokenCaller.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => TokenEndpoint);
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
        // O host antes do banco, como na ApiFactoryFixture: os serviços de fundo param de usar o pool, e só então o banco
        // é apagado.
        await DisposeAsync();
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }
}

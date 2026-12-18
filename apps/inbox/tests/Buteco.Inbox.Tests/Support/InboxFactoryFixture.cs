using Buteco.Inbox.Agents;
using Buteco.Inbox.Auth;
using Buteco.Inbox.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Buteco.Tests.Shared;

namespace Buteco.Inbox.Tests.Support;

public sealed class InboxFactoryFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // O banco da classe no servidor compartilhado do processo (#356, D9).
    private SharedDatabase? _database;

    private string DatabaseConnectionString =>
        WithoutDatabase
            ? NoDatabase.ConnectionString
            : _database?.ConnectionString
              ?? throw new InvalidOperationException("o banco da classe ainda não foi criado (InitializeAsync)");

    public FakeAgentApiHttpMessageHandler AgentApiHandler { get; } = new();

    /// <summary>
    /// O <c>/connect/token</c> do emissor, que o handler de saída chama antes do
    /// <see cref="AgentApiHandler"/> (servicos-token-emissor, D6). Sempre responde um token.
    /// </summary>
    public FakeTokenEndpoint TokenEndpoint { get; } = new();

    /// <summary>O emissor de teste da fixture, com o token padrão dos clientes.</summary>
    public TestIssuer Issuer { get; } = new();

    /// <summary>Quanto a inicialização espera a primeira obtenção das chaves.</summary>
    public TimeSpan IssuerKeysWait { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Sobe o host sobre o <see cref="NoDatabase"/>, sem copiar o template nem migrar. Só a
    /// <c>FixtureIssuerKeysWaitTests</c> liga (change inbox-logica-pura-fora-do-conteiner, #386, D3).
    /// </summary>
    public bool WithoutDatabase { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseTestIssuer(Issuer).ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Inbox:CredentialEncryptionKey"] = "NtxqjqnKG3sqy52PFRh/SGk573bsE9TrDtKOsDiR8uc=",
                ["Api:BaseUrl"] = "http://apps-api.test",
            });
            config.AddInMemoryCollection(TestAuthentication.ConfigOverrides);
        });

        // Program.cs já registrou AppDbContext (AddInfrastructure) apontando para a
        // connection string do appsettings.Development.json. Substituímos aqui, depois
        // que os serviços da aplicação já foram registrados, para garantir que os testes
        // sempre usem o banco da classe no servidor compartilhado, nunca um Postgres real do
        // ambiente de desenvolvimento (mesmo mecanismo de ApiFactoryFixture, apps/api).
        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbContextDescriptor is not null)
            {
                services.Remove(dbContextDescriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseNpgsql(DatabaseConnectionString));

            // Substitui o HttpMessageHandler primário do cliente nomeado
            // "AgentReferenceValidator" pelo fake, sem rede real (mesmo
            // mecanismo de FakeMcpServerHttpMessageHandler, apps/api).
            services.AddHttpClient(AgentReferenceValidator.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => AgentApiHandler);
            services.AddHttpClient(ServiceAccessTokenSource.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => TokenEndpoint);
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        TestAuthentication.AttachPanelToken(client, Issuer);
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        // Sem banco só na FixtureIssuerKeysWaitTests (change inbox-logica-pura-fora-do-conteiner, #386, D3): a
        // espera das chaves é a mesma linha nos dois caminhos.
        if (!WithoutDatabase)
        {
            await PrepareDatabaseAsync();
        }

        // O token padrão é do emissor de teste (fixtures-token-emissor, D2): o primeiro pedido
        // só passa depois da primeira obtenção das chaves.
        await TestAuthentication.WaitForIssuerKeysAsync(Services, IssuerKeysWait);
    }

    private async Task PrepareDatabaseAsync()
    {
        // O banco chega migrado do template (#356, D2): o host não sobe antes do schema. A migração abaixo não aplica
        // nada, e fica dizendo o que a fixture garante.
        _database = await InboxSharedPostgres.Server.CreateFromTemplateAsync();

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        // O host antes do banco: os serviços de fundo param de usar o pool, e só então o banco é apagado. O Dispose que
        // o xUnit chama depois encontra o host já descartado.
        await DisposeAsync();
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }
}

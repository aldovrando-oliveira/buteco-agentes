using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using Buteco.Api.Tests.Support;
using Buteco.Tests.Shared;
using Buteco.Api.Knowledge.Indexing;

namespace Buteco.Api.Tests.Support;

public class ApiFactoryFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Url pública usada pelos testes. Fixada aqui pela mesma razão dos
    // provedores logo abaixo: appsettings.Development.json é ajustado
    // livremente por quem desenvolve e não deveria ser pré-requisito de
    // nenhum teste. Obrigatória desde a change usuarios-locais-login-emissor (D3.4).
    public const string PublicBaseUrl = "https://api.exemplo.test";

    protected virtual string? ConfiguredPublicBaseUrl => PublicBaseUrl;

    /// <summary>
    /// O banco de OUTRO host, em vez de um banco próprio: o host que volta "depois de um reinício", no mesmo banco e
    /// com o mesmo anel (change conectar-falha-minha-conta, #281, D4). Nulo: o banco próprio da classe, como sempre.
    /// Com valor, este host não pede nem apaga banco; só confere a migração e carrega o anel.
    /// </summary>
    protected virtual string? SharedDatabaseConnectionString => null;

    // Compatibilidade com testes que já referenciavam estas constantes
    // diretamente nesta fixture — mesmos valores de TestAuthentication.
    public const string KnownOperatorPassword = TestAuthentication.KnownOperatorPassword;

    /// <summary>
    /// <c>true</c> sobe um contêiner Postgres só desta classe, como antes da F2. É a exceção, por tipo, para as classes
    /// que a change api-postgres-compartilhado (#354, D6) deixa fora do servidor compartilhado: as <c>[MCP]</c>
    /// anteriores ao aviso da #340, pela <see cref="OwnContainerApiFactoryFixture"/>. O padrão é o banco próprio da
    /// classe no servidor compartilhado do processo (<see cref="ApiSharedPostgres"/>; convenção 5 do 01).
    /// </summary>
    protected virtual bool UsesOwnContainer => false;

    private PostgreSqlContainer? _postgres;
    private SharedDatabase? _database;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // A url pública vai TAMBÉM por UseSetting, que chega ao Program.cs antes do
        // Build(): o emissor OIDC decide se liga lendo a configuração no registro dos
        // serviços (design.md da change emissor-oidc-api, D8), e o
        // ConfigureAppConfiguration abaixo só entra no Build(). Sem esta linha, o registro
        // enxergaria a url do appsettings.Development.json. A cópia de baixo continua
        // valendo para quem lê PublicUrlOptions depois do Build(), como os endereços A2A.
        builder.UseSetting("PublicUrl:BaseUrl", ConfiguredPublicBaseUrl);

        // Garante "só openai configurado" como precondição dos testes,
        // independente do que appsettings.Development.json tiver localmente
        // (esse arquivo é ajustado livremente por quem desenvolve, para uso
        // manual da API — não deveria ser pré-requisito de nenhum teste).
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Anthropic:ApiKey"] = string.Empty,
                ["Gemini:ApiKey"] = string.Empty,
                ["PublicUrl:BaseUrl"] = ConfiguredPublicBaseUrl,

                // Vazio de propósito, por cima do http://localhost:5037 do
                // appsettings.Development.json: é o estado de produção até a #119,
                // e assim TODA classe com esta fixture prova que nenhuma rota além do
                // cadastro de base Synced depende do apps/connectors (design.md da
                // change criacao-base-sincronizada, D1). Os testes de cadastro Synced
                // derivam um host com o valor.
                ["Connectors:BaseUrl"] = string.Empty,
            });
            config.AddInMemoryCollection(TestAuthentication.ConfigOverrides);
        });

        // Program.cs já registrou AppDbContext (AddInfrastructure) apontando para a
        // connection string do appsettings.Development.json. Substituímos aqui, depois
        // que os serviços da aplicação já foram registrados, para garantir que os testes
        // sempre usem o Postgres efêmero do Testcontainers, nunca um Postgres real do
        // ambiente de desenvolvimento.
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(PostgresConnectionString));

            // O fixture NÃO sobe RabbitMQ, e a partir da change
            // knowledge-base-indexacao todo POST/PUT de documento publica na
            // fila de indexação. Sem esta substituição o publisher real tenta
            // abrir conexão e derruba todo teste que cria documento — inclusive
            // os 12 que existiam antes e não têm relação com indexação.
            var indexingPublisher = services.SingleOrDefault(
                d => d.ServiceType == typeof(IKnowledgeIndexingJobPublisher));
            if (indexingPublisher is not null)
            {
                services.Remove(indexingPublisher);
            }

            services.AddSingleton<IKnowledgeIndexingJobPublisher>(IndexingPublisher);

            // A varredura de pedidos de indexação (indexacao-sem-job-orfao, D3) a cada
            // hora, não a cada 30 s: um tique automático no meio de um teste publicaria
            // o pedido de outra requisição fora da ordem que o teste afirma. Os testes
            // da varredura a chamam direto, e o que prova o serviço rodando sozinho
            // deriva um host com intervalo curto.
            services.RemoveAll<KnowledgeIndexingRequestSchedule>();
            services.AddSingleton(new KnowledgeIndexingRequestSchedule { SweepInterval = TimeSpan.FromHours(1) });
        });

        // Sink do SQL emitido pelo EF Core. Inerte para quem não usa
        // SqlCapture: só enfileira strings, e a categoria de comando do EF já é
        // logada em Information por padrão.
        builder.ConfigureLogging(logging =>
        {
            logging.AddProvider(SqlCapture);
            logging.AddFilter(EmittedSqlCapture.EfCommandCategory, LogLevel.Information);
        });
    }

    /// <summary>
    /// Captura do SQL de produção, usada pela metade determinística dos guardas
    /// de ordenação (ver <see cref="EmittedSqlCapture"/>).
    /// </summary>
    public EmittedSqlCapture SqlCapture { get; } = new();

    /// <summary>
    /// Registra o que foi publicado na fila de indexação. É o que permite
    /// afirmar tanto "enfileirou" quanto "NÃO enfileirou" — o par da regra de
    /// <c>ContentHash</c>.
    /// </summary>
    public FakeKnowledgeIndexingJobPublisher IndexingPublisher { get; } = new();

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);

        // Antes de migrar o anel não carrega, e o gate responde 503 a toda rota com ou sem
        // token: o cliente sai sem header (IdentityKeyRingGateTests).
        if (_migrated)
        {
            TestAuthentication.AttachPanelToken(client, Services);
        }
    }

    private volatile bool _migrated;

    /// <summary>
    /// A conexão do banco desta classe, para um processo à parte, como o comando de emergência
    /// das 2 etapas rodado pelo binário (change verificacao-2-etapas-obrigatoria, D6).
    /// </summary>
    public string PostgresConnectionString =>
        SharedDatabaseConnectionString
        ?? _database?.ConnectionString
        ?? _postgres?.GetConnectionString()
        ?? throw new InvalidOperationException("o banco da classe ainda não foi criado (InitializeAsync)");

    /// <summary>
    /// <c>false</c> deixa o banco sem migrar depois de subir o host: é o estado em que o
    /// anel de chaves do emissor não carrega (design.md da change emissor-oidc-api, D6).
    /// Quem desliga migra depois, com <see cref="MigrateAsync"/>.
    /// </summary>
    protected virtual bool MigratesOnInitialize => true;

    async Task IAsyncLifetime.InitializeAsync()
    {
        if (SharedDatabaseConnectionString is null)
        {
            if (UsesOwnContainer)
            {
                _postgres = new PostgreSqlBuilder(ApiSharedPostgres.Image)
                    .WithDatabase("buteco_agents_test")
                    .WithUsername("buteco")
                    .WithPassword("buteco_test_password")
                    .Build();
                await _postgres.StartAsync();
            }
            else
            {
                // Banco do template, já migrado, quando a fixture migra; vazio do template1 quando não migra (o gate do
                // anel antes da migração). O MigrateAsync abaixo continua: com o template ele não aplica nada.
                _database = MigratesOnInitialize
                    ? await ApiSharedPostgres.Server.CreateFromTemplateAsync()
                    : await ApiSharedPostgres.Server.CreateEmptyAsync();
            }
        }

        if (MigratesOnInitialize)
        {
            await MigrateAsync();

            // O token padrão é assinado pelo anel (fixtures-token-emissor, D1). Carrega já, pelo
            // mesmo caminho do primeiro pedido no gate, em vez de esperar o aquecimento, que
            // repete a cada 5 s depois da falha de antes da migração.
            await Services.GetRequiredService<IdentityKeyRing>().EnsureLoadedAsync(CancellationToken.None);
        }
        else
        {
            _ = Services;
        }
    }

    public async Task MigrateAsync()
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
        _migrated = true;
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<IAsyncDisposable>> _sharedDerivedHosts = new();

    /// <summary>
    /// Um host derivado desta fixture <b>compartilhado</b> pelos casos da classe, por chave: compõe na primeira
    /// chamada e devolve o mesmo nas seguintes (change api-host-derivado-por-classe, #303, D1). A fixture vive
    /// exatamente o tempo da classe, e os casos de uma classe rodam em série.
    /// </summary>
    /// <remarks>
    /// Quem compartilha repõe, a cada caso, o estado de teste mutável que o host carrega, e acusa o que ficou em
    /// andamento (o requisito do <c>api-scaffold</c>). A composição guarda junto o que o caso precisa alcançar
    /// (duplos, contadores), por isso o tipo é o do chamador. Os hosts são descartados no
    /// <see cref="IAsyncLifetime.DisposeAsync"/>, antes do banco.
    /// </remarks>
    public T SharedDerivedHost<T>(string key, Func<T> compose) where T : class, IAsyncDisposable
    {
        var shared = _sharedDerivedHosts.GetOrAdd(key, _ => new Lazy<IAsyncDisposable>(compose)).Value;
        return shared as T
            ?? throw new InvalidOperationException(
                $"o host derivado compartilhado '{key}' já foi composto como {shared.GetType().Name}, e não como {typeof(T).Name}");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        foreach (var shared in _sharedDerivedHosts.Values.Where(shared => shared.IsValueCreated))
        {
            await shared.Value.DisposeAsync();
        }

        _sharedDerivedHosts.Clear();

        if (SharedDatabaseConnectionString is not null)
        {
            return;
        }

        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
            return;
        }

        if (_database is not null)
        {
            // O host antes do banco: os serviços de fundo (anel, varredura, limpeza de tokens) param de usar o pool, e só
            // então o banco é apagado. O Dispose que o xUnit chama depois encontra o host já descartado.
            await DisposeAsync();
            await _database.DisposeAsync();
        }
    }
}

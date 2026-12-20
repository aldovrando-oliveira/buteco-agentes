using Buteco.Inbox.Infrastructure;
using Buteco.Inbox.Orchestration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Buteco.Tests.Shared;

namespace Buteco.Inbox.Tests.Support;

/// <summary>
/// Mesmo mecanismo de <see cref="InboxFactoryFixture"/> (banco da classe no
/// servidor Postgres compartilhado, sem rede real para apps/api), mais especificamente
/// para os testes do orquestrador: <see cref="IA2AClientFactory"/>
/// substituído por <see cref="FakeA2AClientFactory"/>, e
/// <c>DebounceOptions</c> com janela/intervalo de varredura curtos para os
/// testes rodarem rápido sem abstração de relógio (nenhuma existe no
/// projeto — mesmo padrão de <c>ContactSessionResolverTests</c>).
/// </summary>
public class OrchestrationFactoryFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>
    /// A janela de debounce em tempo real. 300 ms para a classe inteira, que precisa rodar rápido; a
    /// <see cref="WideDebounceWindowFactoryFixture"/> a alarga só para o caso que afirma o agrupamento.
    /// </summary>
    protected virtual string DebounceWindow => "00:00:00.300";

    // O banco da classe no servidor compartilhado do processo (#356, D9).
    private SharedDatabase? _database;

    private string DatabaseConnectionString =>
        WithoutDatabase
            ? NoDatabase.ConnectionString
            : _database?.ConnectionString
              ?? throw new InvalidOperationException("o banco da classe ainda não foi criado (InitializeAsync)");

    public FakeA2AClientFactory A2AClientFactory { get; } = new();

    // Captura logs de DebounceSweepService para os testes de
    // inbox-sweep-service-resiliencia afirmarem nível e exceção, não só
    // que o processo sobreviveu.
    public List<CapturedLogEntry> CapturedLogEntries { get; } = [];

    // Arma-se sob demanda para forçar, uma única vez, uma falha de
    // infraestrutura na consulta real de candidatos elegíveis
    // (DebounceSweepService.ProcessDueDispatchesAsync) — ver
    // ThrowOnceOnCommandTextInterceptor.
    public ThrowOnceOnCommandTextInterceptor CandidateQueryInterceptor { get; } = new();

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
                ["PublicUrl:BaseUrl"] = "http://apps-inbox.test",
                ["Debounce:Window"] = DebounceWindow,
                ["Debounce:SweepInterval"] = "00:00:00.050",
                ["Debounce:MaxDispatchAttempts"] = "3",
            });
            config.AddInMemoryCollection(TestAuthentication.ConfigOverrides);
        });

        builder.ConfigureLogging(logging => logging.AddProvider(
            new CapturingLoggerProvider(CapturedLogEntries, typeof(DebounceSweepService).FullName!)));

        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbContextDescriptor is not null)
            {
                services.Remove(dbContextDescriptor);
            }

            services.AddDbContext<AppDbContext>(options => options
                .UseNpgsql(DatabaseConnectionString)
                .AddInterceptors(CandidateQueryInterceptor));

            var a2AClientFactoryDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IA2AClientFactory));
            if (a2AClientFactoryDescriptor is not null)
            {
                services.Remove(a2AClientFactoryDescriptor);
            }

            services.AddSingleton<IA2AClientFactory>(A2AClientFactory);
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
        // O banco chega migrado do template (#356, D2); a migração abaixo não aplica nada e fica dizendo o que a
        // fixture garante.
        _database = await InboxSharedPostgres.Server.CreateFromTemplateAsync();

        // Migra com um AppDbContext isolado, sem tocar Services — acessar
        // Services aqui já constrói e INICIA o host (WebApplicationFactory),
        // incluindo DebounceSweepService via AddHostedService. Com
        // Debounce:SweepInterval em 50ms (acima), o primeiro sweep pode
        // consultar pending_dispatches antes desta migration terminar,
        // lançando uma exceção não tratada dentro do BackgroundService —
        // que em .NET 8+ derruba o host inteiro (HostOptions.BackgroundServiceExceptionBehavior
        // = StopHost por padrão), descartando o IServiceProvider antes de
        // qualquer teste rodar. Mesmo padrão de PostgresOnlyFixture: migration
        // via um AppDbContext próprio, options apontando direto pra
        // connection string do banco da classe.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(DatabaseConnectionString)
            .Options;
        await using var dbContext = new AppDbContext(options);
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

/// <summary>
/// A <see cref="OrchestrationFactoryFixture"/> com a janela de debounce alargada, só para o caso que afirma que duas
/// mensagens próximas saem num envio só (change testes-com-relogio-real, #398, decisão do dono de 20/12/2026). O
/// <c>DebounceSweepService</c> lê o relógio real, sem <c>TimeProvider</c>, e com a janela de 300 ms o intervalo entre as
/// duas mensagens (medido de 94 a 211 ms, só com CPU 100) deixava folga de 1,4×. A janela de 1,2 s é 5,7× o maior
/// intervalo medido. O <c>TimeProvider</c> no caminho do agrupamento é a #400. Host e banco próprios: o host da classe,
/// com a janela de 300 ms, não varre o banco deste.
/// </summary>
public sealed class WideDebounceWindowFactoryFixture : OrchestrationFactoryFixture
{
    protected override string DebounceWindow => "00:00:01.200";
}

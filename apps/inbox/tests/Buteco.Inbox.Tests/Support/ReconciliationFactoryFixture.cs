using System.Collections.Concurrent;
using Buteco.Inbox.Channels.Adapters;
using Buteco.Inbox.Infrastructure;
using Buteco.Inbox.Orchestration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Buteco.Tests.Shared;

namespace Buteco.Inbox.Tests.Support;

/// <summary>
/// apps/inbox real com a reconciliação de Dispatching em valores curtos (#47):
/// intervalo de 100 ms, carência de 3 s, limite de 4 s para linha sem TaskId.
/// O debounce roda junto (janela de 300 ms), contra o
/// <see cref="FakeA2AClientFactory"/>, que também responde o GetTask.
/// </summary>
public sealed class ReconciliationFactoryFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string GatedChannelType = "test-channel-gated";

    public static readonly TimeSpan TerminalGrace = TimeSpan.FromSeconds(3);

    public static readonly TimeSpan UntrackedDispatchMaxAge = TimeSpan.FromSeconds(4);

    // O banco da classe no servidor compartilhado do processo (#356, D9).
    private SharedDatabase? _database;

    public FakeA2AClientFactory A2AClientFactory { get; } = new();

    public GatedOutboundMessageSender GatedSender { get; } = new();

    public ConcurrentQueue<(LogLevel Level, string Category, string Message)> Logs { get; } = new();

    public string ConnectionString =>
        WithoutDatabase
            ? NoDatabase.ConnectionString
            : _database?.ConnectionString
              ?? throw new InvalidOperationException("o banco da classe ainda não foi criado (InitializeAsync)");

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
                ["Debounce:Window"] = "00:00:00.300",
                ["Debounce:SweepInterval"] = "00:00:00.050",
                ["Debounce:MaxDispatchAttempts"] = "3",
                ["DispatchReconciliation:Interval"] = "00:00:00.100",
                ["DispatchReconciliation:TerminalGrace"] = TerminalGrace.ToString(),
                ["DispatchReconciliation:UntrackedDispatchMaxAge"] = UntrackedDispatchMaxAge.ToString(),
            });
            config.AddInMemoryCollection(TestAuthentication.ConfigOverrides);
        });

        builder.ConfigureLogging(logging => logging.AddProvider(new QueueLoggerProvider(Logs)));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseNpgsql(ConnectionString));

            services.RemoveAll<IA2AClientFactory>();
            services.AddSingleton<IA2AClientFactory>(A2AClientFactory);

            services.AddKeyedSingleton<IOutboundMessageSender>(GatedChannelType, GatedSender);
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

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options;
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

    private sealed class QueueLoggerProvider(ConcurrentQueue<(LogLevel, string, string)> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) =>
            categoryName.StartsWith("Buteco.Inbox", StringComparison.Ordinal)
                ? new QueueLogger(logs, categoryName)
                : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public void Dispose()
        {
        }
    }

    private sealed class QueueLogger(ConcurrentQueue<(LogLevel, string, string)> logs, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            logs.Enqueue((logLevel, category, formatter(state, exception)));
    }
}

/// <summary>
/// Sender de canal que registra cada entrega e pode segurá-la num portão até o
/// teste soltar — o intervalo entre a reivindicação e a remoção da linha.
/// </summary>
public sealed class GatedOutboundMessageSender : IOutboundMessageSender
{
    private TaskCompletionSource _gate = Open();

    public ConcurrentQueue<OutboundMessage> Delivered { get; } = new();

    public Exception? ExceptionToThrow { get; set; }

    public TaskCompletionSource Entered { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Close()
    {
        _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void Release() => _gate.TrySetResult();

    public async Task SendAsync(OutboundMessage message, CancellationToken cancellationToken)
    {
        Entered.TrySetResult();
        await _gate.Task.WaitAsync(cancellationToken);
        if (ExceptionToThrow is { } exception)
        {
            throw exception;
        }

        Delivered.Enqueue(message);
    }

    private static TaskCompletionSource Open()
    {
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        source.SetResult();
        return source;
    }
}

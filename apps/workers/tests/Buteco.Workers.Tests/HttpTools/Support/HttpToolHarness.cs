using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using global::A2A;
using Buteco.OutboundDestinations;
using Buteco.Workers.A2A;
using Buteco.Workers.AgentDelegations;
using Buteco.Workers.Agents;
using Buteco.Workers.HttpTools;
using Buteco.Workers.HttpTools.Security;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.Knowledge.Execution;
using Buteco.Workers.Mcp;
using Buteco.Workers.Messaging;
using Buteco.Workers.Notifications;
using Buteco.Workers.OutboundAuth;
using Buteco.Workers.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using TaskStatus = A2A.TaskStatus;

namespace Buteco.Workers.Tests.HttpTools.Support;

/// <summary>Uma linha de log capturada: nível, nome do evento, texto formatado e os valores estruturados.</summary>
public sealed record CapturedLog(LogLevel Level, string? EventName, string Message, IReadOnlyDictionary<string, object?> Values);

/// <summary>Captura todo log do host, com o nome do evento e os valores (D5, D14).</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<CapturedLog> Entries { get; } = new();

    public IEnumerable<CapturedLog> Event(string eventName) => Entries.Where(entry => entry.EventName == eventName);

    /// <summary>Todo texto de log, inclusive os valores estruturados, para procurar sentinelas.</summary>
    public string AllText => string.Join("\n", Entries.Select(entry =>
        entry.Message + " | " + string.Join(";", entry.Values.Select(value => $"{value.Key}={value.Value}"))));

    public ILogger CreateLogger(string categoryName) => new Logger(Entries);

    public void Dispose()
    {
    }

    private sealed class Logger(ConcurrentQueue<CapturedLog> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? pairs.ToDictionary(pair => pair.Key, pair => pair.Value)
                : new Dictionary<string, object?>();
            entries.Enqueue(new CapturedLog(logLevel, eventId.Name, formatter(state, exception) + (exception is null ? string.Empty : " " + exception), values));
        }
    }
}

/// <summary>
/// Cliente de chat roteirizado: no primeiro turno chama <see cref="FunctionName"/> com os argumentos dados (JSON);
/// depois responde com um texto que inclui os resultados de função que recebeu. Registra cada pedido (as mensagens
/// e as instruções) para o teste conferir o que o modelo recebeu.
/// </summary>
public sealed class ScriptedChatClient : IChatClient
{
    private int _turn;

    public ScriptedChatClient(string? functionName, string argumentsJson = "{}", int calls = 1)
    {
        FunctionName = functionName;
        ArgumentsJson = argumentsJson;
        Calls = calls;
    }

    public string? FunctionName { get; }

    public string ArgumentsJson { get; }

    public int Calls { get; }

    public ConcurrentQueue<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> Requests { get; } = new();

    /// <summary>O instante de cada pedido ao modelo, na ordem dos turnos.</summary>
    public ConcurrentQueue<DateTimeOffset> RequestTimes { get; } = new();

    /// <summary>Os resultados de função que voltaram ao modelo, como texto, na ordem.</summary>
    public IReadOnlyList<string> FunctionResults =>
        [.. Requests.LastOrDefault().Messages?.SelectMany(message => message.Contents).OfType<FunctionResultContent>()
            .Select(result => result.Result?.ToString() ?? string.Empty) ?? []];

    public IReadOnlyList<string> OfferedToolNames =>
        [.. Requests.FirstOrDefault().Options?.Tools?.Select(tool => tool.Name) ?? []];

    public IReadOnlyList<AITool> OfferedTools => [.. Requests.FirstOrDefault().Options?.Tools ?? []];

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        RequestTimes.Enqueue(DateTimeOffset.UtcNow);
        Requests.Enqueue((list, options));
        var turn = Interlocked.Increment(ref _turn);
        if (FunctionName is not null && turn <= Calls && options?.Tools?.Any(tool => tool.Name == FunctionName) == true)
        {
            var arguments = JsonSerializer.Deserialize<Dictionary<string, object?>>(ArgumentsJson)!;
            return Task.FromResult(new ChatResponse(new ChatMessage(
                ChatRole.Assistant,
                [new FunctionCallContent($"call-{turn}", FunctionName, arguments)])));
        }

        var results = list.SelectMany(message => message.Contents).OfType<FunctionResultContent>().Select(result => result.Result?.ToString());
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Resposta final com: " + string.Join(" | ", results))));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

/// <summary>
/// O banco, a cifra e o host dos testes das Ferramentas no worker (change execucao-de-ferramentas, D16): linhas
/// gravadas por SQL direto (no formato que o apps/api grava), a cifra do formato do <c>AesGcmEnvelope</c>, e o
/// host com os resolvedores das Ferramentas REAIS (MCP, delegação e conhecimento nulos), os clients nomeados de
/// produção e a guarda de destino aceitando loopback (o servidor falso).
/// </summary>
public sealed class HttpToolHarness(string connectionString)
{
    public const string Key = "Hq4Ck8n1q3yVt0mJ3m2O9x3m5b8r1t7u2w4y6z8A0cE=";

    public string ConnectionString { get; } = connectionString;

    public static string Encrypt(string plaintext, string key = Key)
    {
        var keyBytes = Convert.FromBase64String(key);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(keyBytes, 16))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }

        return Convert.ToBase64String([.. nonce, .. cipher, .. tag]);
    }

    public AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(ConnectionString).Options);

    public async Task<Guid> SeedAgentAsync(string name = "Atendente", string instructions = "Responda com simpatia.")
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agents ("Id", "Name", "Instructions", "IsActive", "Provider", "Model", "CreatedAt", "UpdatedAt")
             VALUES ({id}, {name}, {instructions}, {true}, {"openai"}, {"gpt-5.6-sol"}, {now}, {now})
             """);
        return id;
    }

    public async Task<Guid> SeedToolAsync(
        string baseUrl,
        string authType = "None",
        string? credential = null,
        string? encryptedCredential = null,
        string? authHeaderName = null,
        string? oauthTokenUrl = null,
        string? oauthClientId = null,
        string? oauthMethod = null,
        bool? oauthSendResource = null,
        string? oauthScope = null,
        int timeout = 15,
        int responseMax = 8000,
        bool isActive = true,
        string name = "Pedidos")
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        encryptedCredential ??= credential is null ? null : Encrypt(credential);
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO http_tools ("Id", "Name", "Description", "BaseUrl", "AuthType", "EncryptedCredential", "AuthHeaderName",
                 "OAuthTokenUrl", "OAuthClientId", "OAuthScope", "OAuthClientAuthMethod", "OAuthAudience", "OAuthSendResource",
                 "DefaultTimeoutSeconds", "ResponseMaxCharacters", "IsActive", "CreatedAt", "UpdatedAt")
             VALUES ({id}, {name}, {"Só do operador."}, {baseUrl}, {authType}, {encryptedCredential}, {authHeaderName},
                 {oauthTokenUrl}, {oauthClientId}, {oauthScope}, {oauthMethod}, {(string?)null}, {oauthSendResource},
                 {timeout}, {responseMax}, {isActive}, {now}, {now})
             """);
        return id;
    }

    /// <param name="parameters">O jsonb como o apps/api grava: PascalCase e enums pelo nome.</param>
    public async Task<Guid> SeedOperationAsync(
        Guid toolId,
        string functionName,
        string path = "/pedidos",
        string method = "GET",
        string parameters = "[]",
        string? bodySchema = null,
        int? timeout = null,
        int? responseMax = null,
        bool askConfirmation = false,
        string description = "Consulta pedidos.")
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO http_tool_operations ("Id", "HttpToolId", "Method", "PathTemplate", "FunctionName", "FunctionDescription",
                 "AskConfirmation", "TimeoutSeconds", "ResponseMaxCharacters", "Parameters", "BodySchema", "CreatedAt", "UpdatedAt")
             VALUES ({id}, {toolId}, {method}, {path}, {functionName}, {description},
                 {askConfirmation}, {timeout}, {responseMax}, {parameters}::jsonb, {bodySchema}::json, {now}, {now})
             """);
        return id;
    }

    public async Task BindAsync(Guid agentId, Guid operationId, string functionName)
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agent_http_tool_operations ("AgentId", "OperationId", "FunctionName")
             VALUES ({agentId}, {operationId}, {functionName})
             """);
    }

    public async Task ExecuteSqlAsync(FormattableString sql)
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(sql);
    }

    /// <summary>Um parâmetro no formato do jsonb do apps/api.</summary>
    public static JsonObject Parameter(string name, string location, string type = "String", string source = "Model", bool required = false,
        string? fixedValue = null, bool secret = false, string? encryptedFixedValue = null, string? description = null) =>
        new()
        {
            ["Name"] = name,
            ["Location"] = location,
            ["Type"] = type,
            ["Source"] = source,
            ["Required"] = required,
            ["Description"] = description,
            ["FixedValue"] = fixedValue,
            ["Secret"] = secret,
            ["EncryptedFixedValue"] = encryptedFixedValue,
        };

    public static string Parameters(params JsonObject[] parameters) => new JsonArray([.. parameters]).ToJsonString();

    public async Task<string> SeedTaskAsync(Guid agentId, string contextId, string userMessage = "Olá.")
    {
        var taskId = Guid.NewGuid().ToString("N");
        var task = new AgentTask
        {
            Id = taskId,
            ContextId = contextId,
            Status = new TaskStatus { State = TaskState.Submitted, Timestamp = DateTimeOffset.UtcNow },
            History =
            [
                new Message
                {
                    Role = Role.User,
                    Parts = [Part.FromText(userMessage)],
                    MessageId = Guid.NewGuid().ToString("N"),
                    ContextId = contextId,
                },
            ],
        };

        var store = new PostgresTaskStore(new ScopeFactory(ConnectionString), agentId);
        await store.SaveTaskAsync(taskId, task, CancellationToken.None);
        return taskId;
    }

    public async Task<A2ATaskRecord> PollUntilTerminalAsync(string taskId, int maxAttempts = 120)
    {
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            await using var db = CreateDbContext();
            var record = await db.A2ATasks.AsNoTracking().FirstOrDefaultAsync(task => task.TaskId == taskId);
            if (record is not null && record.State is nameof(TaskState.Completed) or nameof(TaskState.Failed) or nameof(TaskState.Rejected))
            {
                return record;
            }

            await Task.Delay(250);
        }

        Assert.Fail($"Task {taskId} não alcançou estado terminal.");
        throw new InvalidOperationException("inalcançável");
    }

    /// <summary>A sessão salva da task (o JSON da conversa, decodificado), como texto.</summary>
    public static string SavedSession(A2ATaskRecord record)
    {
        using var payload = JsonDocument.Parse(record.Payload);
        var metadata = payload.RootElement.GetProperty("metadata");
        foreach (var property in metadata.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String && property.Name.Contains("session", StringComparison.OrdinalIgnoreCase))
            {
                return ConversationSessionCodec.Decode(property.Value).GetRawText();
            }
        }

        throw new InvalidOperationException("A task não tem sessão salva.");
    }

    /// <summary>Os resultados de função gravados na sessão salva (objetos com <c>callId</c> e <c>result</c>).</summary>
    public static IReadOnlyList<string> SavedFunctionResults(A2ATaskRecord record)
    {
        var found = new List<string>();
        Walk(JsonNode.Parse(SavedSession(record)), found);
        return found;

        static void Walk(JsonNode? node, List<string> found)
        {
            switch (node)
            {
                case JsonObject obj:
                    if (obj.ContainsKey("callId") && obj["result"] is JsonValue result && result.TryGetValue<string>(out var text))
                    {
                        found.Add(text);
                    }

                    foreach (var (_, child) in obj)
                    {
                        Walk(child, found);
                    }

                    break;
                case JsonArray array:
                    foreach (var child in array)
                    {
                        Walk(child, found);
                    }

                    break;
            }
        }
    }

    public IHost BuildHost(IChatClient chatClient, CapturingLoggerProvider? logs = null, Action<IServiceCollection>? configure = null)
    {
        var builder = Host.CreateApplicationBuilder();
        if (logs is not null)
        {
            builder.Logging.AddProvider(logs);
        }

        builder.Logging.SetMinimumLevel(LogLevel.Information);
        builder.Configuration["ConnectionStrings:Postgres"] = ConnectionString;
        builder.Services.AddInfrastructure(builder.Configuration);

        var resolver = new Mock<IChatClientResolver>();
        resolver.Setup(r => r.Resolve(It.IsAny<string>(), It.IsAny<string>())).Returns(chatClient);
        builder.Services.AddSingleton(resolver.Object);

        builder.Services.AddSingleton<IMcpToolSetResolver, NullMcpToolSetResolver>();
        builder.Services.AddSingleton<IAgentDelegationToolSetResolver, NullAgentDelegationToolSetResolver>();
        builder.Services.AddSingleton<IKnowledgeToolSetResolver, NullKnowledgeToolSetResolver>();

        // As Ferramentas pelo MESMO registro do Program.cs (AddHttpTools: a chave pela configuração, a cifra, os dois
        // clients nomeados, o invocador e o resolvedor de verdade), mais o cache de token do processo. A guarda de
        // destino aceita loopback (o servidor falso), como em desenvolvimento.
        builder.Configuration["HttpTools:CredentialEncryptionKey"] = Key;
        builder.Services.AddHttpTools(builder.Configuration);
        builder.Services.Configure<DestinationPolicyOptions>(options => options.AllowLoopback = true);
        builder.Services.AddSingleton<OAuthTokenSchedule>();
        builder.Services.AddSingleton<OAuthTokenClient>();
        builder.Services.AddSingleton<OAuthTokenCache>();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddHttpClient(PushNotificationSender.HttpClientName)
            .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5));
        builder.Services.AddSingleton<PushNotificationSender>();
        builder.Services.AddSingleton<ToolNameDeduplicator>();
        builder.Services.AddSingleton<AgentExecutionService>();
        configure?.Invoke(builder.Services);

        return builder.Build();
    }

    /// <summary>Uma execução pelo AgentExecutionService (a entrada sem broker), até o estado terminal.</summary>
    public async Task<A2ATaskRecord> RunAsync(IHost host, Guid agentId, string? contextId = null, string userMessage = "Olá.")
    {
        contextId ??= Guid.NewGuid().ToString("N");
        var taskId = await SeedTaskAsync(agentId, contextId, userMessage);
        await TaskJobEntry.ExecuteAsync(host, new TaskJobMessage(taskId, agentId, contextId));
        return await PollUntilTerminalAsync(taskId);
    }

    private sealed class ScopeFactory(string connectionString) : IServiceScopeFactory
    {
        private readonly IServiceProvider provider = new ServiceCollection()
            .AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(connectionString))
            .BuildServiceProvider();

        public IServiceScope CreateScope() => provider.CreateScope();
    }
}

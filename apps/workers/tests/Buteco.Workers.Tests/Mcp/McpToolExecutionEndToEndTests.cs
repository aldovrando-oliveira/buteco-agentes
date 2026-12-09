using System.Net;
using System.Text.Json;
using global::A2A;
using Buteco.Workers.A2A;
using Buteco.Workers.AgentDelegations;
using Buteco.Workers.Agents;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.Knowledge.Execution;
using Buteco.Workers.Mcp;
using Buteco.Workers.Mcp.OAuth;
using Buteco.Workers.Mcp.Security;
using Buteco.Workers.Messaging;
using Buteco.Workers.Notifications;
using Buteco.Workers.Options;
using Buteco.Workers.Tests.Mcp.Support;
using Buteco.Workers.Tests.Support;
using Buteco.Workers.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using Moq;
using RabbitMQ.Client;
using TaskStatus = A2A.TaskStatus;

namespace Buteco.Workers.Tests.Mcp;

/// <summary>
/// Cobre a change apps-workers-execucao-mcp fim a fim: pipeline real
/// (RabbitMQ + Postgres + <see cref="TaskJobConsumer"/> +
/// <see cref="AgentExecutionService"/>) com uma tool MCP real (via
/// <see cref="FakeMcpServerHttpMessageHandler"/>) sendo de fato chamada pelo
/// <c>FunctionInvokingChatClient</c> que o <c>ChatClientAgent</c> insere
/// automaticamente (design.md, Decision 1). Mesmo estilo de
/// <c>HistorySummarizationTests</c>.
/// </summary>
[Collection(WorkerHostCollection.Name)]
public class McpToolExecutionEndToEndTests(WorkerInfrastructureFixture fixture) : IClassFixture<WorkerInfrastructureFixture>
{
    private const string EncryptionKey = "NtxqjqnKG3sqy52PFRh/SGk573bsE9TrDtKOsDiR8uc=";

    [Fact]
    public async Task RoundTrip_ToolCallDecidedByLlm_ReachesRealMcpServer_AndAffectsFinalTaskResult()
    {
        var agentId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            ToolCallResult = _ => "42 clientes ativos",
        });

        await SeedAgentAsync(agentId);
        var mcpServerId = await SeedMcpServerAsync("CRM", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        var chatClient = BuildToolCallingChatClientMock("CRM__search", toolCallCount: 1, out var finalResponseTextCapture);

        using var host = BuildHost(chatClient.Object, handler);
        await host.StartAsync();

        A2ATaskRecord record;
        try
        {
            record = await RunTurnAsync(agentId, contextId, "Quantos clientes ativos temos?");
        }
        finally
        {
            await host.StopAsync();
        }

        Assert.Equal(nameof(TaskState.Completed), record.State);
        Assert.NotNull(finalResponseTextCapture());
        Assert.Contains("42 clientes ativos", finalResponseTextCapture());
        Assert.Equal(1, handler.CountRequests(serverUrl, "tools/call"));
    }

    // Change mcp-autenticacao-header-customizado: a execução inteira — sonda,
    // initialize, tools/list, tools/call e o encerramento da sessão — leva o
    // token no header configurado, e nenhuma requisição leva Authorization.
    [Fact]
    public async Task RoundTrip_CustomHeaderServer_ToolCallReachesTheServer_WithTheTokenInTheConfiguredHeaderOnly()
    {
        var agentId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            RequiredHeader = ("X-API-TOKEN", "SEGREDO-ponta-a-ponta"),
            ToolCallResult = _ => "7 pedidos em aberto",
        });

        await SeedAgentAsync(agentId);
        var mcpServerId = await SeedMcpServerAsync("ERP", serverUrl, authType: "CustomHeader", credential: "SEGREDO-ponta-a-ponta", authHeaderName: "X-API-TOKEN");
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        var chatClient = BuildToolCallingChatClientMock("ERP__search", toolCallCount: 1, out var finalResponseTextCapture);

        using var host = BuildHost(chatClient.Object, handler);
        await host.StartAsync();

        A2ATaskRecord record;
        try
        {
            record = await RunTurnAsync(agentId, contextId, "Quantos pedidos estão em aberto?");
        }
        finally
        {
            await host.StopAsync();
        }

        Assert.Equal(nameof(TaskState.Completed), record.State);
        Assert.Contains("7 pedidos em aberto", finalResponseTextCapture());
        Assert.Equal(1, handler.CountRequests(serverUrl, "tools/call"));

        var received = handler.HeadersReceivedBy(serverUrl);
        Assert.NotEmpty(received);
        Assert.All(received, headers => Assert.Equal("SEGREDO-ponta-a-ponta", headers["X-API-TOKEN"]));
        Assert.All(received, headers => Assert.False(headers.ContainsKey("Authorization")));
    }

    // O tipo OAuthClientCredentials de ponta a ponta (change
    // mcp-autenticacao-oauth-client-credentials, 8.8): o token obtido no endpoint de token vai em
    // toda requisição ao servidor MCP, a task chega a completed, e o secret não sai para o servidor.
    [Fact]
    public async Task RoundTrip_OAuthServer_ToolCallReachesTheServer_WithTheObtainedToken()
    {
        var agentId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            Authorize = (_, bearer) => bearer == "TOKEN-ponta-a-ponta" ? null : HttpStatusCode.Unauthorized,
            ToolCallResult = _ => "3 chamados abertos",
        });
        var tokenEndpoint = new FakeOAuthTokenEndpointHandler
        {
            Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, """{"access_token":"TOKEN-ponta-a-ponta","token_type":"Bearer","expires_in":3600}"""),
        };

        await SeedAgentAsync(agentId);
        var mcpServerId = await SeedOAuthServerAsync("Suporte", serverUrl, "SEGREDO-oauth-ponta-a-ponta", "https://auth.example.com/oauth/token");
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        var chatClient = BuildToolCallingChatClientMock("Suporte__search", toolCallCount: 1, out var finalResponseTextCapture);

        using var host = BuildHost(chatClient.Object, handler, tokenEndpoint);
        await host.StartAsync();

        A2ATaskRecord record;
        try
        {
            record = await RunTurnAsync(agentId, contextId, "Quantos chamados estão abertos?");
        }
        finally
        {
            await host.StopAsync();
        }

        Assert.Equal(nameof(TaskState.Completed), record.State);
        Assert.Contains("3 chamados abertos", finalResponseTextCapture());
        Assert.Equal(1, handler.CountRequests(serverUrl, "tools/call"));
        Assert.Equal(1, tokenEndpoint.RequestCount);
        Assert.Equal("SEGREDO-oauth-ponta-a-ponta", tokenEndpoint.Requests[0].BasicClientSecret);

        var received = handler.HeadersReceivedBy(serverUrl);
        Assert.NotEmpty(received);
        Assert.All(received, headers => Assert.Equal("Bearer TOKEN-ponta-a-ponta", headers["Authorization"]));
        Assert.All(received, headers => Assert.DoesNotContain(headers.Values, value => value.Contains("SEGREDO-oauth-ponta-a-ponta", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task SameToolCalledTwiceInSameTurn_RoutesBothCalls_WithoutReconnecting()
    {
        var agentId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            ToolCallResult = _ => "ok",
        });

        await SeedAgentAsync(agentId);
        var mcpServerId = await SeedMcpServerAsync("CRM", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        // LLM fake decide chamar a mesma tool duas vezes antes de responder
        // com texto final — exercita o loop de tool-calling do
        // FunctionInvokingChatClient chamando a MESMA AITool (McpClientTool)
        // mais de uma vez dentro da mesma execução de RunAsync.
        var chatClient = BuildToolCallingChatClientMock("CRM__search", toolCallCount: 2, out _);

        using var host = BuildHost(chatClient.Object, handler);
        await host.StartAsync();

        A2ATaskRecord record;
        try
        {
            record = await RunTurnAsync(agentId, contextId, "Busque duas vezes, por favor.");
        }
        finally
        {
            await host.StopAsync();
        }

        Assert.Equal(nameof(TaskState.Completed), record.State);

        // As duas chamadas de tool foram roteadas com sucesso...
        Assert.Equal(2, handler.CountRequests(serverUrl, "tools/call"));

        // ...mas só houve UM handshake initialize — a conexão MCP aberta na
        // resolução (antes de RunAsync) foi reaproveitada para as duas
        // chamadas, não reaberta a cada uma (design.md, Decision 4).
        Assert.Equal(1, handler.CountRequests(serverUrl, "initialize"));
    }

    [Fact]
    public async Task ToolCallKeepsFailing_TaskEndsAsFailed_WithoutCrashingWorker()
    {
        var agentId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            FailToolCalls = true,
        });

        await SeedAgentAsync(agentId);
        var mcpServerId = await SeedMcpServerAsync("CRM", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        // LLM fake sempre pede a mesma tool, que sempre falha no servidor —
        // FunctionInvokingChatClient tenta algumas vezes antes de desistir
        // (MaximumConsecutiveErrorsPerRequest, default 3) e propagar a
        // exceção pra fora de RunAsync (task 4.3: confirma que o catch
        // (Exception) já existente de AgentExecutionService.ExecuteAsync
        // cobre esse caso, sem tratamento novo). callId precisa ser novo a
        // cada iteração — um callId repetido é tratado pelo
        // FunctionInvokingChatClient como já resolvido (não reinvoca a
        // tool), o que mascararia o cenário de falha repetida.
        var chatClient = new Mock<IChatClient>();
        var callIndex = 0;
        chatClient
            .Setup(c => c.GetResponseAsync(
                It.IsAny<IEnumerable<ChatMessage>>(),
                It.Is<ChatOptions?>(o => o != null),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callIndex++;
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                    new List<AIContent> { new FunctionCallContent($"call-{callIndex}", "CRM__search", new Dictionary<string, object?>()) })));
            });

        using var host = BuildHost(chatClient.Object, handler);
        await host.StartAsync();

        A2ATaskRecord record;
        try
        {
            record = await RunTurnAsync(agentId, contextId, "Busque algo que sempre falha.");
        }
        finally
        {
            await host.StopAsync();
        }

        // A task termina failed (não trava o worker, não fica pendente para
        // sempre) — mesmo comportamento já existente para qualquer outra
        // exceção não tratada dentro de ExecuteAsync.
        Assert.Equal(nameof(TaskState.Failed), record.State);
    }

    // A falha de chamada de tool chega ao modelo sem conteúdo da resposta (change
    // mcp-destino-das-requisicoes, V11 e D11; guarda G12): com a montagem real da execução,
    // o FunctionInvokingChatClient entrega só "Error: Function failed.", porque a execução
    // não liga IncludeDetailedErrors. O que o modelo recebe é o texto final do mock, que
    // junta os resultados de função; a sessão persistida fica no Payload das tasks.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ToolCallFailsWithServerContent_TheModelAndTheSession_NeverSeeIt(bool httpError)
    {
        const string sentinel = "SENTINELA-TOOLS-CALL-320";
        var agentId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            ToolCallErrorStatus = httpError ? HttpStatusCode.InternalServerError : null,
            ToolCallJsonRpcError = !httpError,
            ErrorBody = sentinel,
        });

        await SeedAgentAsync(agentId);
        var mcpServerId = await SeedMcpServerAsync("CRM", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        var chatClient = BuildToolCallingChatClientMock("CRM__search", toolCallCount: 1, out var finalResponseTextCapture);

        using var host = BuildHost(chatClient.Object, handler);
        await host.StartAsync();

        try
        {
            await RunTurnAsync(agentId, contextId, "Quantos clientes ativos temos?");
        }
        finally
        {
            await host.StopAsync();
        }

        Assert.Equal(1, handler.CountRequests(serverUrl, "tools/call"));
        Assert.NotNull(finalResponseTextCapture());
        Assert.DoesNotContain(sentinel, finalResponseTextCapture());
        Assert.Contains("Error: Function failed.", finalResponseTextCapture());

        await using var dbContext = CreateDbContext();
        var payloads = await dbContext.A2ATasks.AsNoTracking().Where(t => t.ContextId == contextId).Select(t => t.Payload).ToListAsync();
        Assert.NotEmpty(payloads);
        Assert.All(payloads, payload => Assert.DoesNotContain(sentinel, payload));
    }

    /// <summary>
    /// Constrói um mock de <see cref="IChatClient"/> que pede
    /// <paramref name="toolCallCount"/> chamadas sequenciais da mesma tool
    /// (<paramref name="toolFullName"/>, já com o prefixo de servidor, ver
    /// design.md Decision 3) antes de responder com texto final. A resposta
    /// final incorpora o resultado de todas as tool calls recebidas nas
    /// mensagens — prova de que o resultado real da tool (via
    /// <see cref="FakeMcpServerHttpMessageHandler"/>) chegou de volta ao LLM.
    /// </summary>
    private static Mock<IChatClient> BuildToolCallingChatClientMock(
        string toolFullName,
        int toolCallCount,
        out Func<string?> finalResponseTextCapture)
    {
        var mock = new Mock<IChatClient>();
        var callIndex = 0;
        string? finalText = null;

        mock.Setup(c => c.GetResponseAsync(
                It.IsAny<IEnumerable<ChatMessage>>(),
                It.Is<ChatOptions?>(o => o != null),
                It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<ChatMessage> messages, ChatOptions? _, CancellationToken _) =>
            {
                callIndex++;
                if (callIndex <= toolCallCount)
                {
                    var callId = $"call-{callIndex}";
                    return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                        new List<AIContent> { new FunctionCallContent(callId, toolFullName, new Dictionary<string, object?>()) })));
                }

                var toolResults = messages
                    .SelectMany(m => m.Contents)
                    .OfType<FunctionResultContent>()
                    .Select(r => r.Result?.ToString())
                    .Where(text => text is not null);

                finalText = $"resposta final incluindo: {string.Join(", ", toolResults)}";
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, finalText)));
            });

        finalResponseTextCapture = () => finalText;
        return mock;
    }

    private static string UniqueServerUrl() => $"https://fake-mcp-{Guid.NewGuid():N}.test/mcp";

    // #167 (change mcp-credencial-valor-validado, D4 e cenário "Servidor com credencial salva
    // inválida sai do conjunto e a execução termina"): pelo caminho de produção (fila, consumidor
    // e AgentExecutionService), uma credencial Bearer salva com CR/LF tira SÓ aquele servidor do
    // conjunto entregue ao modelo, nenhuma requisição sai para ele, a task termina, e o log tem o
    // evento com o servidor e o motivo e nunca a sentinela (convenção 4).
    [Fact]
    public async Task SavedBearerWithLineBreak_LeavesOnlyThatServerOut_AndTheExecutionCompletes()
    {
        const string sentinel = "sentinela-167";
        var agentId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var badUrl = UniqueServerUrl();
        var goodUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(badUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        handler.ConfigureServer(goodUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        await SeedAgentAsync(agentId);
        var badId = await SeedMcpServerAsync("Ruim", badUrl, authType: "BearerToken", credential: $"{sentinel}\r\nX-Injetado: 1");
        var goodId = await SeedMcpServerAsync("CRM", goodUrl);
        await SeedAgentMcpServerAsync(agentId, badId, ["search"]);
        await SeedAgentMcpServerAsync(agentId, goodId, ["search"]);

        // O modelo recebe o conjunto e responde direto, sem chamar tool: o que se afirma é o
        // conjunto entregue e o fim da execução.
        IReadOnlyList<string>? toolsOffered = null;
        var chatClient = new Mock<IChatClient>();
        chatClient
            .Setup(client => client.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.Is<ChatOptions?>(o => o != null), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<ChatMessage> _, ChatOptions? options, CancellationToken _) =>
            {
                toolsOffered ??= options!.Tools?.Select(tool => tool.Name).ToList() ?? [];
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "pronto")));
            });

        var logs = new CapturingLoggerProvider();
        using var host = BuildHost(chatClient.Object, handler, logs: logs);
        await host.StartAsync();

        A2ATaskRecord record;
        try
        {
            record = await RunTurnAsync(agentId, contextId, "Quantos clientes ativos temos?");
        }
        finally
        {
            await host.StopAsync();
        }

        Assert.Equal(nameof(TaskState.Completed), record.State);
        Assert.Equal(["CRM__search"], toolsOffered);
        Assert.Empty(handler.HeadersReceivedBy(badUrl));
        Assert.NotEmpty(handler.HeadersReceivedBy(goodUrl));

        var events = logs.Entries.Where(entry => entry.EventId.Name == "McpServerSavedCredentialRejected").ToList();
        var single = Assert.Single(events);
        Assert.Equal(LogLevel.Warning, single.Level);
        Assert.Null(single.Exception);
        Assert.Contains(badId.ToString(), single.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("BearerToken", single.Message);
        Assert.Contains("SavedCredentialInvalid", single.Message);
        Assert.DoesNotContain(logs.Entries, entry =>
            entry.Message.Contains(sentinel, StringComparison.Ordinal)
            || (entry.Exception?.ToString().Contains(sentinel, StringComparison.Ordinal) ?? false));
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<(LogLevel Level, EventId EventId, string Message, Exception? Exception)> _entries = new();

        public IReadOnlyList<(LogLevel Level, EventId EventId, string Message, Exception? Exception)> Entries => [.. _entries];

        public ILogger CreateLogger(string categoryName) => new SinkLogger(_entries);

        public void Dispose()
        {
        }

        private sealed class SinkLogger(ConcurrentQueue<(LogLevel Level, EventId EventId, string Message, Exception? Exception)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                entries.Enqueue((logLevel, eventId, formatter(state, exception), exception));
        }
    }

    private IHost BuildHost(IChatClient chatClient, FakeMcpServerHttpMessageHandler mcpHandler, FakeOAuthTokenEndpointHandler? tokenEndpoint = null, ILoggerProvider? logs = null)
    {
        var builder = Host.CreateApplicationBuilder();
        if (logs is not null)
        {
            builder.Logging.AddProvider(logs);
        }

        builder.Configuration["ConnectionStrings:Postgres"] = fixture.Postgres.GetConnectionString();
        builder.Services.AddInfrastructure(builder.Configuration);

        builder.Services.Configure<RabbitMqOptions>(options =>
        {
            options.Host = fixture.RabbitMq.Hostname;
            options.Port = fixture.RabbitMq.GetMappedPublicPort(5672);
            options.Username = "buteco";
            options.Password = "buteco_test_password";
        });

        builder.Services.Configure<McpCryptoOptions>(options => options.CredentialEncryptionKey = EncryptionKey);

        var resolverMock = new Mock<IChatClientResolver>();
        resolverMock.Setup(resolver => resolver.Resolve(It.IsAny<string>(), It.IsAny<string>())).Returns(chatClient);
        builder.Services.AddSingleton(resolverMock.Object);

        builder.Services.AddSingleton<IMcpCredentialCipher, AesGcmMcpCredentialCipher>();
        builder.Services.AddHttpClient(McpTransportFactory.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => mcpHandler);
        // O tipo OAuthClientCredentials (change mcp-autenticacao-oauth-client-credentials, 8.8): o
        // mesmo registro do Program.cs, com o endpoint de token falso no lugar do handler primário.
        builder.Services.AddSingleton<OAuthTokenSchedule>();
        builder.Services.AddSingleton<OAuthTokenClient>();
        builder.Services.AddSingleton<OAuthTokenCache>();
        builder.Services.AddHttpClient(OAuthTokenClient.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => (HttpMessageHandler?)tokenEndpoint ?? new FakeOAuthTokenEndpointHandler());
        builder.Services.AddSingleton<McpTransportFactory>();
        builder.Services.AddSingleton<IMcpToolSetResolver, McpToolSetResolver>();
        builder.Services.AddSingleton<IAgentDelegationToolSetResolver, NullAgentDelegationToolSetResolver>();
        builder.Services.AddSingleton<IKnowledgeToolSetResolver, NullKnowledgeToolSetResolver>();
        builder.Services.AddSingleton<Buteco.Workers.HttpTools.IHttpToolSetResolver, NullHttpToolSetResolver>();
        // TimeProvider: AgentExecutionService/TaskJobConsumer passaram a
        // exigi-lo (change apps-workers-contexto-temporal). PushNotificationSender:
        // gap pré-existente deste harness, não introduzido por esta change —
        // mesmo registro de Program.cs.
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddHttpClient(PushNotificationSender.HttpClientName)
            .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5));
        builder.Services.AddSingleton<PushNotificationSender>();
        builder.Services.AddSingleton<ToolNameDeduplicator>();
        builder.Services.AddSingleton<AgentExecutionService>();
        builder.Services.AddHostedService<TaskJobConsumer>();

        return builder.Build();
    }

    private async Task SeedAgentAsync(Guid agentId, string agentName = "Atendente", string instructions = "Responda com simpatia.", string provider = "openai", string model = "gpt-5.6-sol")
    {
        await using var dbContext = CreateDbContext();

        var now = DateTimeOffset.UtcNow;
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agents ("Id", "Name", "Instructions", "Provider", "Model", "CreatedAt", "UpdatedAt")
             VALUES ({agentId}, {agentName}, {instructions}, {provider}, {model}, {now}, {now})
             """);
    }

    private async Task<Guid> SeedMcpServerAsync(string name, string url, bool isActive = true, string authType = "None", string? credential = null, string? authHeaderName = null)
    {
        var encryptedCredential = credential is null
            ? null
            : new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey })).Encrypt(credential);
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO mcp_servers ("Id", "Name", "Description", "Url", "AuthType", "EncryptedCredential", "AuthHeaderName", "IsActive", "CreatedAt", "UpdatedAt")
             VALUES ({id}, {name}, {""}, {url}, {authType}, {encryptedCredential}, {authHeaderName}, {isActive}, {now}, {now})
             """);
        return id;
    }

    private async Task<Guid> SeedOAuthServerAsync(string name, string url, string secret, string tokenUrl)
    {
        var encryptedCredential = new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey })).Encrypt(secret);
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO mcp_servers ("Id", "Name", "Description", "Url", "AuthType", "EncryptedCredential", "OAuthTokenUrl", "OAuthClientId", "OAuthClientAuthMethod", "OAuthSendResource", "IsActive", "CreatedAt", "UpdatedAt")
             VALUES ({id}, {name}, {""}, {url}, {"OAuthClientCredentials"}, {encryptedCredential}, {tokenUrl}, {"cliente-e2e"}, {"ClientSecretBasic"}, {true}, {true}, {now}, {now})
             """);
        return id;
    }

    private async Task SeedAgentMcpServerAsync(Guid agentId, Guid mcpServerId, IReadOnlyList<string> allowedTools)
    {
        var allowedToolsJson = JsonSerializer.Serialize(allowedTools);
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agent_mcp_servers ("AgentId", "McpServerId", allowed_tools)
             VALUES ({agentId}, {mcpServerId}, {allowedToolsJson}::jsonb)
             """);
    }

    private AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(fixture.Postgres.GetConnectionString()).Options);

    private async Task SeedTaskAsync(string taskId, Guid agentId, string contextId, string userMessage)
    {
        await using var dbContext = CreateDbContext();

        var now = DateTimeOffset.UtcNow;
        var agentTask = new AgentTask
        {
            Id = taskId,
            ContextId = contextId,
            Status = new TaskStatus { State = TaskState.Submitted, Timestamp = now },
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

        var payload = JsonSerializer.Serialize(agentTask, A2AJsonUtilities.DefaultOptions);
        dbContext.A2ATasks.Add(new A2ATaskRecord(taskId, agentId, contextId, nameof(TaskState.Submitted), now, payload));
        await dbContext.SaveChangesAsync();
    }

    private async Task PublishJobAsync(string taskId, Guid agentId, string contextId)
    {
        var factory = new ConnectionFactory
        {
            HostName = fixture.RabbitMq.Hostname,
            Port = fixture.RabbitMq.GetMappedPublicPort(5672),
            UserName = "buteco",
            Password = "buteco_test_password",
        };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(TaskJobConsumer.QueueName, durable: true, exclusive: false, autoDelete: false);

        var message = new TaskJobMessage(taskId, agentId, contextId);
        var body = JsonSerializer.SerializeToUtf8Bytes(message);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: TaskJobConsumer.QueueName,
            mandatory: true,
            basicProperties: new BasicProperties { Persistent = true },
            body: body);
    }

    private async Task<A2ATaskRecord> PollUntilTerminalAsync(string taskId)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            await using var dbContext = CreateDbContext();
            var record = await dbContext.A2ATasks.AsNoTracking().FirstOrDefaultAsync(t => t.TaskId == taskId);

            if (record is not null && record.State is nameof(TaskState.Completed) or nameof(TaskState.Failed))
            {
                return record;
            }

            await Task.Delay(200);
        }

        throw new TimeoutException($"Task '{taskId}' não atingiu um estado terminal a tempo.");
    }

    private async Task<A2ATaskRecord> RunTurnAsync(Guid agentId, string contextId, string userMessage)
    {
        var taskId = Guid.NewGuid().ToString("N");
        await SeedTaskAsync(taskId, agentId, contextId, userMessage);
        await PublishJobAsync(taskId, agentId, contextId);
        return await PollUntilTerminalAsync(taskId);
    }
}

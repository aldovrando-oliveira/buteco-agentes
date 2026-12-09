using System.Text.Json;
using global::A2A;
using Buteco.Workers.A2A;
using Buteco.Workers.AgentDelegations;
using Buteco.Workers.Agents;
using Buteco.Workers.ExecutionMetrics;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.Knowledge.Execution;
using Buteco.Workers.Mcp;
using Buteco.Workers.Naming;
using Buteco.Workers.Messaging;
using Buteco.Workers.Notifications;
using Buteco.Workers.Options;
using Buteco.Workers.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moq;
using TaskStatus = A2A.TaskStatus;

namespace Buteco.Workers.Tests;

/// <summary>
/// Cobre a change apps-workers-delegacao-execucao: execução real de
/// delegação entre agentes durante o processamento de uma task. Pipeline real
/// de execução (Postgres + <see cref="AgentExecutionService"/>) com a tool de
/// delegação real (<see cref="AgentDelegationToolSetResolver"/>) sendo de fato
/// chamada pelo <c>FunctionInvokingChatClient</c> que o <c>ChatClientAgent</c>
/// insere automaticamente.
///
/// Sem RabbitMQ (change workers-sem-rabbitmq-nao-usado, D6): aqui o broker era só
/// transporte entre o Source e o Target. O job do Source entra pela chamada direta
/// a <see cref="AgentExecutionService.ExecuteAsync"/>, e o do Target sai pelo
/// <see cref="InMemoryTaskJobPublisher"/>, atrás do <see cref="ITaskJobPublisher"/>
/// de produção. Nos cenários de duas instâncias, ele despacha o Target para a
/// segunda, como o broker entregaria à instância livre enquanto a primeira espera
/// o resultado. Nos de uma instância, ele retém o Target, como a mensagem que fica
/// na fila enquanto o único slot está ocupado pelo Source. Os cenários que
/// retornam falha antes de publicar qualquer mensagem para o Target (Target
/// inválido, Source inválido) dispensam a segunda instância.
///
/// As duas instâncias de um cenário são configuradas de forma IDÊNTICA — o
/// <see cref="IChatClientResolver"/> resolve por <c>(provider, model)</c>,
/// exatamente como o resolver real, nunca "esta instância sempre processa o
/// Source": nenhuma asserção depende de qual instância processou qual task. A
/// entrega a consumidores concorrentes na mesma fila (slots, prefetch) continua
/// afirmada com broker real pela <c>AgentDelegationConcurrencyTests</c>, e o
/// caminho consumidor → serviço pela <c>TaskJobConsumerTests</c>.
/// </summary>
[Collection(WorkerHostCollection.Name)]
public class AgentDelegationExecutionTests(WorkerPostgresFixture fixture) : IClassFixture<WorkerPostgresFixture>, IAsyncLifetime
{
    // Um por caso (o xUnit cria a classe de novo a cada caso), compartilhado pelas
    // instâncias do caso. Retém por padrão; despacha para a segunda instância nos casos
    // que têm duas (D6).
    private readonly InMemoryTaskJobPublisher delegationPublisher = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await delegationPublisher.DisposeAsync();

    private const string SourceProvider = "openai";
    private const string SourceModel = "gpt-5.6-sol";
    private const string TargetProvider = "anthropic";
    private const string TargetModel = "claude-opus-5";

    [Fact]
    public async Task RoundTrip_ToolCallDecidedByLlm_DelegatesToTarget_AndResultReachesSource()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Preciso de um cálculo financeiro complexo.");

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Quanto é 2 + 2, considerando juros?");

        var targetChatClient = new Mock<IChatClient>();
        targetChatClient
            .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "O resultado é 4.")));

        var clients = ClientsByProviderModel(sourceChatClient.Object, targetChatClient.Object);

        using var instanceA = BuildHost(clients);
        using var instanceB = BuildHost(clients);
        delegationPublisher.DispatchTo(instanceB);

        await instanceA.StartAsync();
        await instanceB.StartAsync();

        try
        {
            await ExecuteJobAsync(instanceA, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);

            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
            var finalText = ExtractArtifactText(sourceRecord);
            Assert.NotNull(finalText);
            Assert.Contains("O resultado é 4.", finalText);
        }
        finally
        {
            await instanceA.StopAsync();
            await instanceB.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.Equal(nameof(TaskState.Completed), targetRecord!.State);
    }

    [Fact]
    public async Task DelegationDepthExceeded_TreatedAsToolFailure_SourceTaskCompletesNormally()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);

        // Profundidade já no teto (DelegationDepthLimit = 5 em
        // AgentExecutionService) — a task criada pela tool para o Target
        // nasce com profundidade 6, acima do teto.
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue mais uma vez, por favor.", delegationDepth: 5);

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Uma tarefa qualquer.");
        var targetChatClient = new Mock<IChatClient>();

        var clients = ClientsByProviderModel(sourceChatClient.Object, targetChatClient.Object);

        using var instanceA = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20));
        using var instanceB = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20));
        delegationPublisher.DispatchTo(instanceB);

        await instanceA.StartAsync();
        await instanceB.StartAsync();

        try
        {
            await ExecuteJobAsync(instanceA, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);

            // A task do Source segue seu fluxo normal — a profundidade
            // excedida é tratada como falha da tool, não como falha da
            // task de quem tentou delegar.
            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await instanceA.StopAsync();
            await instanceB.StopAsync();
        }

        // Prova direta: a task do Target foi rejeitada (não processada
        // pelo LLM) por exceder o teto — não "failed", ver design.md,
        // Decision 6.
        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.Equal(nameof(TaskState.Rejected), targetRecord!.State);

        targetChatClient.Verify(
            c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── Métricas (change metricas-execucao-coleta) ───────────────────────

    /// <summary>
    /// A rejeição por profundidade termina a task do alvo antes do lock e de
    /// qualquer chamada ao provedor — a linha pai tem de existir mesmo assim, e
    /// dizer em que fase parou.
    /// </summary>
    [Fact]
    public async Task DelegationDepthExceeded_TargetGetsRejectedExecutionRow_WithDepthPhase_AndNoCalls()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue mais uma vez, por favor.", delegationDepth: 5);

        var sourceChatClient = BuildDelegationToolCallingChatClientMock(ExpectedToolName("Financeiro"), "Uma tarefa qualquer.");
        var clients = ClientsByProviderModel(sourceChatClient.Object, new Mock<IChatClient>().Object);

        using var instanceA = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20));
        using var instanceB = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20));
        delegationPublisher.DispatchTo(instanceB);
        await instanceA.StartAsync();
        await instanceB.StartAsync();

        try
        {
            await ExecuteJobAsync(instanceA, sourceTaskId, sourceId, contextId);
            await ExecutionMetricsReader.WaitForClosedExecutionAsync(ConnectionString, sourceTaskId);
        }
        finally
        {
            await instanceA.StopAsync();
            await instanceB.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);

        var targetExecution = await ExecutionMetricsReader.WaitForClosedExecutionAsync(ConnectionString, targetRecord!.TaskId);
        Assert.Equal(nameof(TaskState.Rejected), targetExecution.TerminalState);
        Assert.Equal(ExecutionMetricsValues.FailurePhase.DelegationDepthExceeded, targetExecution.FailurePhase);
        Assert.Equal(6, targetExecution.DelegationDepth);
        Assert.Null(targetExecution.LockAcquiredAt);
        Assert.Empty(await ExecutionMetricsReader.ProviderCallsAsync(ConnectionString, targetRecord.TaskId));
    }

    /// <summary>
    /// As duas chaves de origem nascem no <c>Metadata</c> da task do alvo, junto
    /// de <c>delegationDepth</c> (delta de <c>agent-delegation-execution</c>).
    /// </summary>
    /// <remarks>
    /// <b>Por que o alvo não pode chegar a <c>Completed</c> aqui.</b> Na
    /// conclusão, <c>AgentExecutionService</c> SUBSTITUI o <c>Metadata</c>
    /// inteiro da task pelo metadata terminal — as chaves de origem, e o próprio
    /// <c>delegationDepth</c>, somem da task concluída. (Quem precisa delas é o
    /// worker do alvo, que as lê ANTES de qualquer escrita.) Por isso: uma
    /// instância só, prazo curto, e nenhum client para o provedor do alvo. Com o
    /// publisher em memória retendo o job do alvo, ele fica em <c>Submitted</c>.
    /// A asserção continua aceitando também <c>Failed</c> (o caminho de falha sem
    /// push notification preserva o <c>Metadata</c>), que era o estado quando o
    /// broker real entregava o alvo à mesma instância depois de o Source terminar;
    /// o que ela recusa é <c>Completed</c>.
    /// </remarks>
    [Fact]
    public async Task DelegatedTask_CarriesSourceAgentAndSourceTask_InItsMetadata()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var sourceChatClient = BuildDelegationToolCallingChatClientMock(ExpectedToolName("Financeiro"), "Uma tarefa qualquer.");

        using var singleInstance = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null), delegationTimeout: TimeSpan.FromSeconds(2));
        await singleInstance.StartAsync();

        try
        {
            await ExecuteJobAsync(singleInstance, sourceTaskId, sourceId, contextId);
            await PollUntilTerminalAsync(sourceTaskId);
        }
        finally
        {
            await singleInstance.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.NotEqual(nameof(TaskState.Completed), targetRecord!.State);

        var targetTask = JsonSerializer.Deserialize<AgentTask>(targetRecord.Payload, A2AJsonUtilities.DefaultOptions)!;
        var origin = DelegationOrigin.Read(targetTask);
        Assert.NotNull(origin);
        Assert.Equal(sourceId, origin!.Value.SourceAgentId);
        Assert.Equal(sourceTaskId, origin.Value.SourceTaskId);
        Assert.Equal(1, DelegationDepth.Read(targetTask));
    }

    [Fact]
    public async Task TargetInactive_RecordsNotStartedOutcome_WithoutTargetTask()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel, isActive: false);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var sourceChatClient = BuildDelegationToolCallingChatClientMock(ExpectedToolName("Financeiro"), "Uma tarefa qualquer.");

        using var host = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            await ExecutionMetricsReader.WaitForClosedExecutionAsync(ConnectionString, sourceTaskId);
        }
        finally
        {
            await host.StopAsync();
        }

        var outcome = Assert.Single(await ExecutionMetricsReader.DelegationOutcomesAsync(ConnectionString, sourceTaskId));
        Assert.Equal(ExecutionMetricsValues.DelegationOutcome.NotStarted, outcome.Outcome);
        Assert.Equal(sourceId, outcome.SourceAgentId);
        Assert.Equal(targetId, outcome.TargetAgentId);
        Assert.Null(outcome.TargetTaskId);
        Assert.Null(outcome.LastObservedTargetState);
        Assert.Equal(0, outcome.SuccessfulReadCount);
    }

    [Fact]
    public async Task TargetActiveButMissingProviderModel_DegradesGracefully_NoTaskCreatedForTarget()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", provider: null, model: null);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Uma tarefa qualquer.");

        // Target nunca chega a ter uma task criada (checagem acontece
        // antes de publicar qualquer mensagem) — uma única instância
        // basta.
        using var host = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);

            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await host.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.Null(targetRecord);
    }

    [Fact]
    public async Task TargetInactiveButProviderModelConfigured_DegradesGracefully_NoTaskCreatedForTarget()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel, isActive: false);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Uma tarefa qualquer.");

        using var host = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);

            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await host.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.Null(targetRecord);
    }

    [Fact]
    public async Task SourceDeactivatedDuringOwnProcessing_DegradesGracefully_NoTaskCreatedForTarget()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var toolName = ExpectedToolName("Financeiro");

        // O próprio primeiro GetResponseAsync (o que decide chamar a tool)
        // desativa o Source no banco como efeito colateral — simula a
        // desativação acontecendo DEPOIS que AgentExecutionService.ExecuteAsync
        // já carregou o Agent original (ativo), mas ANTES da tool
        // efetivamente rodar. Só é detectável porque a tool relê o Source
        // fresco do banco (Decision 5, corrigida durante a implementação —
        // ver design.md).
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(
            toolName,
            "Uma tarefa qualquer.",
            beforeFirstCall: () => DeactivateAgentAsync(sourceId).GetAwaiter().GetResult());

        using var host = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);

            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await host.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.Null(targetRecord);
    }

    [Fact]
    public async Task TimeoutExpires_WithoutTargetCompleting_SourceTaskDoesNotFail()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Uma tarefa qualquer.");

        // Só uma instância é iniciada, e o publisher em memória retém a task
        // delegada: ninguém a processa, como com o único slot ocupado pelo
        // Source (mesma mecânica da Decision 1). Timeout curto para o teste não
        // levar os 120s de produção.
        using var host = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null), delegationTimeout: TimeSpan.FromSeconds(3));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId, maxAttempts: 100);

            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
            var finalText = ExtractArtifactText(sourceRecord);
            Assert.NotNull(finalText);
            Assert.Contains("tempo limite", finalText, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await host.StopAsync();
        }

        // O teste não afirma nada sobre a task do Target: o que ele prova é
        // que o timeout expira de fato e que a task do Source não falha por
        // causa disso.
    }

    [Fact]
    public async Task TargetTaskFails_TreatedAsToolFailure_SourceTaskCompletesNormally()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Uma tarefa qualquer.");

        var targetChatClient = new Mock<IChatClient>();
        targetChatClient
            .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("LLM do Target indisponível"));

        var clients = ClientsByProviderModel(sourceChatClient.Object, targetChatClient.Object);

        using var instanceA = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20));
        using var instanceB = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20));
        delegationPublisher.DispatchTo(instanceB);

        await instanceA.StartAsync();
        await instanceB.StartAsync();

        try
        {
            await ExecuteJobAsync(instanceA, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);

            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await instanceA.StopAsync();
            await instanceB.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.Equal(nameof(TaskState.Failed), targetRecord!.State);
    }

    [Fact]
    public async Task AgentWithoutAnyDelegation_ReceivesNoDelegationTool()
    {
        var sourceId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var taskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Solo", SourceProvider, SourceModel);
        await SeedTaskAsync(taskId, sourceId, contextId, "Oi, tudo bem?");

        ChatOptions? capturedOptions = null;
        var chatClient = new Mock<IChatClient>();
        chatClient
            .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ChatMessage>, ChatOptions, CancellationToken>((_, options, _) => capturedOptions = options)
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Tudo bem, e você?")));

        using var host = BuildHost(ClientsByProviderModel(chatClient.Object, null));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, taskId, sourceId, contextId);
            var record = await PollUntilTerminalAsync(taskId);

            Assert.Equal(nameof(TaskState.Completed), record.State);
        }
        finally
        {
            await host.StopAsync();
        }

        Assert.NotNull(capturedOptions);
        Assert.DoesNotContain(capturedOptions!.Tools ?? [], tool => tool.Name.StartsWith("delegate_to_", StringComparison.Ordinal));
    }

    /// <summary>
    /// Cobre a change inbox-instante-mensagem, Tarefa 3.6: a task criada
    /// para o Target herda o mesmo `messageInstant` que o Source tinha
    /// disponível — checado direto no `Message.Metadata` persistido da task
    /// do Target, sem precisar que ela seja processada (mesmo padrão de
    /// <see cref="TimeoutExpires_WithoutTargetCompleting_SourceTaskDoesNotFail"/>,
    /// uma instância só, o Target nasce mas nunca é consumido).
    /// </summary>
    [Fact]
    public async Task DelegatedTask_WithMessageInstantOnSource_CarriesSameMessageInstantToTarget()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);

        var messageInstant = new DateTimeOffset(2026, 3, 10, 9, 58, 0, TimeSpan.FromHours(-3));
        await SeedTaskAsync(
            sourceTaskId, sourceId, contextId, "Preciso de um cálculo financeiro complexo.",
            messageMetadata: BuildMessageInstantMetadata(messageInstant));

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Uma tarefa qualquer.");

        using var host = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null), delegationTimeout: TimeSpan.FromSeconds(3));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);
            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await host.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.Equal(messageInstant, ExtractMessageInstantFromHistory(targetRecord!));
    }

    /// <summary>Contraparte "sem item" da Tarefa 3.6 — sem messageInstant no Source, o Target não inventa um valor.</summary>
    [Fact]
    public async Task DelegatedTask_WithoutMessageInstantOnSource_DoesNotInventOneForTarget()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Preciso de um cálculo financeiro complexo.");

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Uma tarefa qualquer.");

        using var host = BuildHost(ClientsByProviderModel(sourceChatClient.Object, null), delegationTimeout: TimeSpan.FromSeconds(3));
        await host.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);
            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await host.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.Null(ExtractMessageInstantFromHistory(targetRecord!));
    }

    /// <summary>
    /// Cobre a Tarefa 3.8 — a contraparte que prova a Decisão D3 do
    /// design.md de ponta a ponta: Source e Target processados por
    /// instâncias com <see cref="TimeProvider"/> diferentes (instantes de
    /// processamento T1 ≠ T2, gap real, mesma mecânica de duas instâncias já
    /// documentada na classe), mas ambos recebem o MESMO `messageInstant` —
    /// sem este teste, a Tarefa 3.6 sozinha só prova que a chave foi
    /// escrita, não que ela sobrevive a um cenário com defasagem real de
    /// relógio entre Source e Target (ver invariante nomeado na Decisão D3).
    /// </summary>
    [Fact]
    public async Task SourceAndTarget_ProcessedAtDifferentInstants_BothReceiveSameMessageInstant()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);

        var messageInstant = new DateTimeOffset(2026, 3, 10, 9, 58, 0, TimeSpan.FromHours(-3));
        await SeedTaskAsync(
            sourceTaskId, sourceId, contextId, "Preciso de um cálculo financeiro complexo.",
            messageMetadata: BuildMessageInstantMetadata(messageInstant));

        var toolName = ExpectedToolName("Financeiro");
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(toolName, "Quanto é 2 + 2, considerando juros?");

        ChatOptions? capturedTargetOptions = null;
        var targetChatClient = new Mock<IChatClient>();
        targetChatClient
            .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ChatMessage>, ChatOptions, CancellationToken>((_, options, _) => capturedTargetOptions = options)
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "O resultado é 4.")));

        var clients = ClientsByProviderModel(sourceChatClient.Object, targetChatClient.Object);

        // T1 e T2 — instantes de processamento diferentes por instância
        // (design.md, teste da Tarefa 3.8). O Source roda na instância A e o
        // publisher em memória despacha o Target para a B, como o broker
        // entregaria à instância livre enquanto A espera o resultado: T1 e T2
        // ficam associados a Source e Target, sempre diferentes entre si.
        var timeProviderA = new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 10, 0, 0, TimeSpan.Zero));
        var timeProviderB = new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 12, 30, 0, TimeSpan.Zero));

        using var instanceA = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20), timeProvider: timeProviderA);
        using var instanceB = BuildHost(clients, delegationTimeout: TimeSpan.FromSeconds(20), timeProvider: timeProviderB);
        delegationPublisher.DispatchTo(instanceB);

        await instanceA.StartAsync();
        await instanceB.StartAsync();

        try
        {
            await ExecuteJobAsync(instanceA, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);
            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await instanceA.StopAsync();
            await instanceB.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.Equal(nameof(TaskState.Completed), targetRecord!.State);

        Assert.NotNull(capturedTargetOptions);
        var targetInstructions = capturedTargetOptions!.Instructions!;

        // O mesmo messageInstant chegou ao Target, mesmo processado num
        // instante de relógio diferente do Source.
        Assert.Contains("Instante da mensagem", targetInstructions);
        Assert.Contains("2026-03-10T09:58:00-03:00", targetInstructions);

        // Prova de que os processing instants de fato divergiram (gap
        // real, não coincidência) — um dos dois instantes de processamento
        // aparece no bloco do Target, e é diferente do instante da
        // mensagem.
        var targetHasT1 = targetInstructions.Contains("2026-03-10T10:00:00+00:00");
        var targetHasT2 = targetInstructions.Contains("2026-03-10T12:30:00+00:00");
        Assert.True(targetHasT1 || targetHasT2, $"Instructions do Target não contêm nenhum dos dois instantes de processamento esperados: {targetInstructions}");
    }

    private static Dictionary<string, JsonElement> BuildMessageInstantMetadata(DateTimeOffset messageInstant) =>
        new() { [MessageInstantCodec.MetadataKey] = MessageInstantCodec.Encode(messageInstant) };

    private static DateTimeOffset? ExtractMessageInstantFromHistory(A2ATaskRecord record)
    {
        var task = JsonSerializer.Deserialize<AgentTask>(record.Payload, A2AJsonUtilities.DefaultOptions)!;
        var lastUserMessage = task.History?.LastOrDefault(m => m.Role == Role.User);
        if (lastUserMessage?.Metadata is null || !lastUserMessage.Metadata.TryGetValue(MessageInstantCodec.MetadataKey, out var value))
        {
            return null;
        }

        return DateTimeOffset.Parse(value.GetString()!);
    }

    private static string ExpectedToolName(string targetAgentName) =>
        ToolNameSanitizer.Sanitize($"delegate_to_{ToolNameSlugifier.Slugify(targetAgentName)}");

    private static string? ExtractArtifactText(A2ATaskRecord record)
    {
        var task = JsonSerializer.Deserialize<AgentTask>(record.Payload, A2AJsonUtilities.DefaultOptions)!;
        return task.Artifacts?.LastOrDefault()?.Parts.FirstOrDefault(part => part.Text is not null)?.Text;
    }

    private static Dictionary<(string Provider, string Model), IChatClient> ClientsByProviderModel(
        IChatClient sourceChatClient, IChatClient? targetChatClient)
    {
        var clients = new Dictionary<(string, string), IChatClient>
        {
            [(SourceProvider, SourceModel)] = sourceChatClient,
        };

        if (targetChatClient is not null)
        {
            clients[(TargetProvider, TargetModel)] = targetChatClient;
        }

        return clients;
    }

    /// <summary>
    /// Mock de <see cref="IChatClient"/> cuja primeira resposta pede a
    /// chamada da tool de delegação (<paramref name="toolName"/>) com
    /// <paramref name="delegatedMessage"/> como argumento; a segunda
    /// resposta incorpora o resultado da tool call (o texto devolvido pela
    /// delegação) na resposta final — mesmo padrão de
    /// <c>McpToolExecutionEndToEndTests.BuildToolCallingChatClientMock</c>.
    /// </summary>
    private static Mock<IChatClient> BuildDelegationToolCallingChatClientMock(
        string toolName, string delegatedMessage, Action? beforeFirstCall = null)
    {
        var mock = new Mock<IChatClient>();
        var callIndex = 0;

        mock.Setup(c => c.GetResponseAsync(
                It.IsAny<IEnumerable<ChatMessage>>(),
                It.Is<ChatOptions?>(o => o != null),
                It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<ChatMessage> messages, ChatOptions? _, CancellationToken _) =>
            {
                callIndex++;
                if (callIndex == 1)
                {
                    beforeFirstCall?.Invoke();

                    var arguments = new Dictionary<string, object?> { ["message"] = delegatedMessage };
                    return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                        new List<AIContent> { new FunctionCallContent("call-1", toolName, arguments) })));
                }

                var toolResults = messages
                    .SelectMany(m => m.Contents)
                    .OfType<FunctionResultContent>()
                    .Select(r => r.Result?.ToString())
                    .Where(text => text is not null);

                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                    $"Resposta final: {string.Join(", ", toolResults)}")));
            });

        return mock;
    }

    private IHost BuildHost(
        IReadOnlyDictionary<(string Provider, string Model), IChatClient> chatClientsByProviderModel,
        TimeSpan? delegationTimeout = null,
        TimeProvider? timeProvider = null)
    {
        var builder = Host.CreateApplicationBuilder();

        builder.Configuration["ConnectionStrings:Postgres"] = fixture.Postgres.GetConnectionString();
        builder.Services.AddInfrastructure(builder.Configuration);


        builder.Services.Configure<AgentDelegationToolOptions>(options =>
        {
            if (delegationTimeout is not null)
            {
                options.Timeout = delegationTimeout.Value;
                options.PollInterval = TimeSpan.FromMilliseconds(200);
            }
        });

        // Resolve por (provider, model), exatamente como o ChatClientResolver
        // real — nunca "esta instância sempre processa este agente" (ver
        // comentário na classe).
        var resolverMock = new Mock<IChatClientResolver>();
        resolverMock
            .Setup(resolver => resolver.Resolve(It.IsAny<string>(), It.IsAny<string>()))
            .Returns((string provider, string model) => chatClientsByProviderModel[(provider, model)]);
        builder.Services.AddSingleton(resolverMock.Object);
        builder.Services.AddSingleton<IMcpToolSetResolver, NullMcpToolSetResolver>();
        builder.Services.AddSingleton<ITaskJobPublisher>(delegationPublisher);
        builder.Services.AddSingleton<IAgentDelegationToolSetResolver, AgentDelegationToolSetResolver>();
        builder.Services.AddSingleton<IKnowledgeToolSetResolver, NullKnowledgeToolSetResolver>();
        builder.Services.AddSingleton<Buteco.Workers.HttpTools.IHttpToolSetResolver, NullHttpToolSetResolver>();
        builder.Services.AddSingleton(timeProvider ?? TimeProvider.System);
        builder.Services.AddHttpClient(PushNotificationSender.HttpClientName)
            .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5));
        builder.Services.AddSingleton<PushNotificationSender>();
        builder.Services.AddSingleton<ToolNameDeduplicator>();
        builder.Services.AddSingleton<AgentExecutionService>();

        return builder.Build();
    }

    // ----------------------------------------------- MODELO HABILITADO (change modelos-curados-por-provedor, D8)

    /// <summary>
    /// Target com modelo fora da lista curada: a delegação não passa pelo EnqueueingAgentHandler do
    /// apps/api, e sem esta conferência o Target recusado na rota A2A executaria como Target de
    /// delegação (R8).
    /// </summary>
    [Fact]
    public async Task TargetWithModelNotEnabled_RecordsNotStarted_WithoutTargetTask()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, "claude-alvo-nao-habilitado");
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var sourceChatClient = BuildDelegationToolCallingChatClientMock(ExpectedToolName("Financeiro"), "Uma tarefa qualquer.");
        var clients = new Dictionary<(string Provider, string Model), IChatClient>
        {
            [(SourceProvider, SourceModel)] = sourceChatClient.Object,
            [(TargetProvider, "claude-alvo-nao-habilitado")] = AnsweringTargetClient(),
        };

        // Duas réplicas, como o caso de ida e volta: o Target da mesma conversa só roda numa
        // réplica que não segura a trava do contexto do Source. Com uma só, sem a conferência o
        // Source esperaria o Target até o tempo da delegação, e o guarda reprovaria por timeout,
        // não pela asserção (convenção 15).
        using var host = BuildHost(clients);
        using var replica = BuildHost(clients);
        delegationPublisher.DispatchTo(replica);
        await host.StartAsync();
        await replica.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);
            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
            await ExecutionMetricsReader.WaitForClosedExecutionAsync(ConnectionString, sourceTaskId);
        }
        finally
        {
            await host.StopAsync();
            await replica.StopAsync();
        }

        Assert.Null(await GetLatestTaskRecordForAgentAsync(targetId));
        var outcome = Assert.Single(await ExecutionMetricsReader.DelegationOutcomesAsync(ConnectionString, sourceTaskId));
        Assert.Equal(ExecutionMetricsValues.DelegationOutcome.NotStarted, outcome.Outcome);
        Assert.Null(outcome.TargetTaskId);
    }

    [Fact]
    public async Task TargetWithModelEnabledAgain_ReceivesTheDelegation()
    {
        const string targetModel = "claude-reabilitado";
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await EnableModelAsync(TargetProvider, targetModel);
        await RetireModelAsync(TargetProvider, targetModel);
        await EnableModelAsync(TargetProvider, targetModel);

        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, SourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, targetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        var sourceChatClient = BuildDelegationToolCallingChatClientMock(ExpectedToolName("Financeiro"), "Quanto é 2 + 2?");
        var targetChatClient = new Mock<IChatClient>();
        targetChatClient
            .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "O resultado é 4.")));
        var clients = new Dictionary<(string Provider, string Model), IChatClient>
        {
            [(SourceProvider, SourceModel)] = sourceChatClient.Object,
            [(TargetProvider, targetModel)] = targetChatClient.Object,
        };

        using var instanceA = BuildHost(clients);
        using var instanceB = BuildHost(clients);
        delegationPublisher.DispatchTo(instanceB);
        await instanceA.StartAsync();
        await instanceB.StartAsync();

        try
        {
            await ExecuteJobAsync(instanceA, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);
            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await instanceA.StopAsync();
            await instanceB.StopAsync();
        }

        var targetRecord = await GetLatestTaskRecordForAgentAsync(targetId);
        Assert.NotNull(targetRecord);
        Assert.Equal(nameof(TaskState.Completed), targetRecord!.State);
    }

    [Fact]
    public async Task SourceModelRetiredDuringOwnProcessing_DegradesGracefully_NoTaskCreatedForTarget()
    {
        const string sourceModel = "modelo-do-source-retirado";
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var contextId = Guid.NewGuid().ToString("N");
        var sourceTaskId = Guid.NewGuid().ToString("N");

        await EnableModelAsync(SourceProvider, sourceModel);
        await SeedAgentAsync(sourceId, "Atendente Geral", SourceProvider, sourceModel);
        await SeedAgentAsync(targetId, "Financeiro", TargetProvider, TargetModel);
        await SeedAgentDelegationAsync(sourceId, targetId);
        await SeedTaskAsync(sourceTaskId, sourceId, contextId, "Delegue, por favor.");

        // Como no caso do Source desativado: a primeira chamada ao LLM (a que decide chamar a
        // tool) retira o modelo do Source, depois de a task dele ter começado.
        var sourceChatClient = BuildDelegationToolCallingChatClientMock(
            ExpectedToolName("Financeiro"),
            "Uma tarefa qualquer.",
            beforeFirstCall: () => RetireModelAsync(SourceProvider, sourceModel).GetAwaiter().GetResult());
        var clients = new Dictionary<(string Provider, string Model), IChatClient>
        {
            [(SourceProvider, sourceModel)] = sourceChatClient.Object,
            [(TargetProvider, TargetModel)] = AnsweringTargetClient(),
        };

        // Duas réplicas, como o caso de ida e volta: o Target da mesma conversa só roda numa
        // réplica que não segura a trava do contexto do Source. Com uma só, sem a conferência o
        // Source esperaria o Target até o tempo da delegação, e o guarda reprovaria por timeout,
        // não pela asserção (convenção 15).
        using var host = BuildHost(clients);
        using var replica = BuildHost(clients);
        delegationPublisher.DispatchTo(replica);
        await host.StartAsync();
        await replica.StartAsync();

        try
        {
            await ExecuteJobAsync(host, sourceTaskId, sourceId, contextId);
            var sourceRecord = await PollUntilTerminalAsync(sourceTaskId);
            Assert.Equal(nameof(TaskState.Completed), sourceRecord.State);
        }
        finally
        {
            await host.StopAsync();
            await replica.StopAsync();
        }

        Assert.Null(await GetLatestTaskRecordForAgentAsync(targetId));
    }

    /// <summary>
    /// Um Target que responde, mapeado para o par do Target nos casos de modelo não habilitado: se a
    /// conferência funcionar ele nunca é chamado; se ela sumir, a delegação conclui e a asserção que
    /// reprova é "nenhuma task para o Target", e não um timeout de espera (convenção 15).
    /// </summary>
    private static IChatClient AnsweringTargetClient()
    {
        var target = new Mock<IChatClient>();
        target
            .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Resposta do Target.")));
        return target.Object;
    }

    private async Task EnableModelAsync(string provider, string model)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO llm_enabled_models ("Provider", "Model") VALUES ({provider}, {model}) ON CONFLICT DO NOTHING""");
    }

    private async Task RetireModelAsync(string provider, string model)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM llm_enabled_models WHERE "Provider" = {provider} AND "Model" = {model}""");
    }

    private async Task SeedAgentAsync(
        Guid agentId, string agentName, string? provider = SourceProvider, string? model = SourceModel, bool isActive = true)
    {
        await using var dbContext = CreateDbContext();

        var now = DateTimeOffset.UtcNow;
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agents ("Id", "Name", "Instructions", "IsActive", "Provider", "Model", "CreatedAt", "UpdatedAt")
             VALUES ({agentId}, {agentName}, {"Instruções de teste."}, {isActive}, {provider}, {model}, {now}, {now})
             """);
    }

    private async Task DeactivateAgentAsync(Guid agentId)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE agents SET "IsActive" = false WHERE "Id" = {agentId}""");
    }

    private async Task SeedAgentDelegationAsync(Guid sourceAgentId, Guid targetAgentId)
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agent_delegations ("SourceAgentId", "TargetAgentId")
             VALUES ({sourceAgentId}, {targetAgentId})
             """);
    }

    private async Task SeedTaskAsync(
        string taskId, Guid agentId, string contextId, string userMessage, int? delegationDepth = null,
        Dictionary<string, JsonElement>? messageMetadata = null)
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
                    Metadata = messageMetadata,
                },
            ],
        };

        if (delegationDepth is not null)
        {
            agentTask.Metadata = new Dictionary<string, JsonElement>
            {
                [DelegationDepth.MetadataKey] = DelegationDepth.Encode(delegationDepth.Value),
            };
        }

        var payload = JsonSerializer.Serialize(agentTask, A2AJsonUtilities.DefaultOptions);
        dbContext.A2ATasks.Add(new A2ATaskRecord(taskId, agentId, contextId, nameof(TaskState.Submitted), now, payload));
        await dbContext.SaveChangesAsync();
    }

    // Entrada sem broker (change workers-sem-rabbitmq-nao-usado, D5 e D6): o job do Source
    // vai direto ao AgentExecutionService da instância dada, pela ida e volta JSON do fio; o
    // do Target sai pelo publisher em memória. Antes de o caso parar os hosts, toda execução
    // despachada termina, como a parada do consumidor esperaria a execução em voo.
    private async Task ExecuteJobAsync(IHost host, string taskId, Guid agentId, string contextId)
    {
        await TaskJobEntry.ExecuteAsync(host, new TaskJobMessage(taskId, agentId, contextId));
        await delegationPublisher.WaitForDispatchedAsync();
    }

    private string ConnectionString => fixture.Postgres.GetConnectionString();

    private AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(fixture.Postgres.GetConnectionString()).Options);

    private async Task<A2ATaskRecord> PollUntilTerminalAsync(string taskId, int maxAttempts = 50)
    {
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            await using var dbContext = CreateDbContext();
            var record = await dbContext.A2ATasks.AsNoTracking().FirstOrDefaultAsync(t => t.TaskId == taskId);

            if (record is not null && record.State is nameof(TaskState.Completed) or nameof(TaskState.Failed) or nameof(TaskState.Rejected))
            {
                return record;
            }

            await Task.Delay(200);
        }

        throw new TimeoutException($"Task '{taskId}' não atingiu um estado terminal a tempo.");
    }

    private async Task<A2ATaskRecord?> GetLatestTaskRecordForAgentAsync(Guid agentId)
    {
        await using var dbContext = CreateDbContext();
        return await dbContext.A2ATasks.AsNoTracking()
            .Where(t => t.AgentId == agentId)
            .OrderByDescending(t => t.StatusTimestamp)
            .FirstOrDefaultAsync();
    }
}

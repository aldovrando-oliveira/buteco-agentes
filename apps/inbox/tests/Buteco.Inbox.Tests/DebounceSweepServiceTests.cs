using System.Net.Http.Json;
using A2A;
using Buteco.Inbox.Channels.Entities;
using Buteco.Inbox.Infrastructure;
using Buteco.Inbox.Messages.Entities;
using Buteco.Inbox.Orchestration;
using Buteco.Inbox.Orchestration.Entities;
using Buteco.Inbox.Orchestration.PushNotifications.Endpoints;
using Buteco.Inbox.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MessageEntity = Buteco.Inbox.Messages.Entities.Message;

namespace Buteco.Inbox.Tests;

// OrchestrationFactoryFixture roda com janela de debounce curta (300ms; o caso do agrupamento usa a
// WideDebounceWindowFactoryFixture, com 1,2 s) e
// IA2AClientFactory substituído por FakeA2AClientFactory (tasks.md 6.2-6.4.1)
// — DebounceSweepService real disparando de verdade, sem rede real.
public class DebounceSweepServiceTests(OrchestrationFactoryFixture factory, WideDebounceWindowFactoryFixture wideWindow)
    : IClassFixture<OrchestrationFactoryFixture>, IClassFixture<WideDebounceWindowFactoryFixture>
{
    /// <summary>
    /// Roda no host da <see cref="WideDebounceWindowFactoryFixture"/>, com a janela de 1,2 s (5,7× o maior intervalo
    /// medido entre as duas mensagens; change testes-com-relogio-real, #398). Com a de 300 ms, ele reprovou em 11/12 (CPU
    /// 58) e no apply da F4c3 (CPU 100): a 1ª mensagem saía sozinha. O guarda é a varredura sem a janela.
    /// </summary>
    [Fact]
    public async Task MessagesWithinWindow_TriggerSingleSendMessage_WithAgentIdFromChannelAndContextIdFromSession()
    {
        var host = wideWindow;
        host.A2AClientFactory.Handler = FakeA2AClientFactory.DefaultHandler;

        var agentId = Guid.NewGuid();
        var channelId = await CreateChannelAsync(agentId, host);
        var externalId = UniqueExternalId();

        await ReceiveAsync(channelId, externalId, "Primeira", host);
        var gap = System.Diagnostics.Stopwatch.StartNew();
        await Task.Delay(TimeSpan.FromMilliseconds(80));
        await ReceiveAsync(channelId, externalId, "Segunda", host);
        Buteco.Inbox.Tests.Support.PrazoLine.Write("MessagesWithinWindow intervalo-entre-as-mensagens", gap.Elapsed);

        var expectedContextId = await ResolveContextIdAsync(channelId, externalId, host);

        // A janela de 1,2 s mais a varredura: o prazo de 10 s fica em ~7× o despacho esperado.
        await PollUntil(
            () => host.A2AClientFactory.Requests.Count(r => r.Message.ContextId == expectedContextId),
            count => count >= 1,
            TimeSpan.FromSeconds(10));

        // Espera mais um pouco para confirmar que não vem um segundo
        // disparo espúrio para a mesma sessão — as duas mensagens tinham
        // que ter sido agrupadas num único SendMessage.
        await Task.Delay(TimeSpan.FromMilliseconds(500));

        var requestsForSession = host.A2AClientFactory.Requests
            .Where(r => r.Message.ContextId == expectedContextId)
            .ToList();

        var request = Assert.Single(requestsForSession);
        Assert.Contains("Primeira", request.Message.Parts[0].Text);
        Assert.Contains("Segunda", request.Message.Parts[0].Text);

        // Isolado da prova de round-trip ponta a ponta (7.2, mais cara):
        // se a correspondência AgentId/ContextId quebrar, este teste
        // aponta a causa diretamente.
        Assert.Contains(agentId, host.A2AClientFactory.RequestedAgentIds);
        Assert.Equal(expectedContextId, request.Message.ContextId);
    }

    // inbox-contexto-canal, tasks.md 1.3: channelType e contactExternalId
    // gravados como chaves escalares separadas em Message.Metadata, nunca
    // agrupadas num objeto único (design.md, D3).
    [Fact]
    public async Task SendMessage_IncludesChannelTypeAndContactExternalIdAsSeparateScalarKeysInMetadata()
    {
        factory.A2AClientFactory.Handler = FakeA2AClientFactory.DefaultHandler;

        var channelId = await CreateChannelAsync(Guid.NewGuid());
        var externalId = UniqueExternalId();

        await ReceiveAsync(channelId, externalId, "Mensagem para contexto de canal");
        var expectedContextId = await ResolveContextIdAsync(channelId, externalId);

        await PollUntil(
            () => factory.A2AClientFactory.Requests.Count(r => r.Message.ContextId == expectedContextId),
            count => count >= 1,
            TimeSpan.FromSeconds(3));

        var request = factory.A2AClientFactory.Requests.Single(r => r.Message.ContextId == expectedContextId);
        var metadata = request.Message.Metadata!;

        Assert.True(metadata.TryGetValue("channelType", out var channelTypeValue));
        Assert.Equal(System.Text.Json.JsonValueKind.String, channelTypeValue.ValueKind);
        Assert.Equal("test-channel", channelTypeValue.GetString());

        Assert.True(metadata.TryGetValue("contactExternalId", out var contactExternalIdValue));
        Assert.Equal(System.Text.Json.JsonValueKind.String, contactExternalIdValue.ValueKind);
        Assert.Equal(externalId, contactExternalIdValue.GetString());

        // Nenhuma chave agrupando os dois valores num objeto — D3.
        Assert.False(metadata.ContainsKey("channelContext"));
    }

    [Fact]
    public async Task MessagesOutsideWindow_TriggerSeparateSendMessageCalls()
    {
        factory.A2AClientFactory.Handler = FakeA2AClientFactory.DefaultHandler;

        var channelId = await CreateChannelAsync(Guid.NewGuid());
        var externalId = UniqueExternalId();

        await ReceiveAsync(channelId, externalId, "Mensagem 1");
        var contextId = await ResolveContextIdAsync(channelId, externalId);
        var sessionId = await ResolveSessionIdAsync(channelId, externalId);

        await PollUntil(
            () => factory.A2AClientFactory.Requests.Count(r => r.Message.ContextId == contextId),
            count => count >= 1,
            TimeSpan.FromSeconds(3));

        // Encerra o primeiro ciclo pelo endpoint de push real ANTES da segunda
        // mensagem. Desde a inbox-serializacao-por-sessao (#162, D5 guarda 5) o sweep
        // não despacha uma sessão com linha em Dispatching: sem este passo, a segunda
        // mensagem esperaria o primeiro ciclo e o teste afirmaria o defeito corrigido
        // (dois disparos concorrentes no mesmo contexto). Verificado: com a correção e
        // sem este passo, o PollUntil abaixo estoura o tempo.
        var first = await PollUntilAsync(
            () => GetPendingDispatchAsync(sessionId),
            dispatch => dispatch is { Status: PendingDispatchStatus.Dispatching, TaskId: not null },
            TimeSpan.FromSeconds(3));
        await ResolveThroughPushAsync(first!);
        await PollUntilNoPendingDispatchAsync(sessionId, TimeSpan.FromSeconds(3));

        await ReceiveAsync(channelId, externalId, "Mensagem 2");

        await PollUntil(
            () => factory.A2AClientFactory.Requests.Count(r => r.Message.ContextId == contextId),
            count => count >= 2,
            TimeSpan.FromSeconds(3));

        var texts = factory.A2AClientFactory.Requests
            .Where(r => r.Message.ContextId == contextId)
            .Select(r => r.Message.Parts[0].Text)
            .ToList();

        Assert.Equal(2, texts.Count);
        Assert.Contains("Mensagem 1", texts);
        Assert.Contains("Mensagem 2", texts);
    }

    [Fact]
    public async Task SendMessage_Submitted_MessagesReflectDispatchingStatusWhileAwaitingPushNotification()
    {
        factory.A2AClientFactory.Handler = FakeA2AClientFactory.DefaultHandler;

        var channelId = await CreateChannelAsync(Guid.NewGuid());
        var externalId = UniqueExternalId();
        await ReceiveAsync(channelId, externalId, "Mensagem aguardando resposta");
        var sessionId = await ResolveSessionIdAsync(channelId, externalId);

        await PollUntilAsync(
            () => GetPendingDispatchAsync(sessionId),
            dispatch => dispatch is { Status: PendingDispatchStatus.Dispatching },
            TimeSpan.FromSeconds(3));

        var messages = await GetMessagesAsync(sessionId);
        Assert.Single(messages);
        Assert.Equal(MessageDispatchStatus.Dispatching, messages[0].DispatchStatus);
    }

    [Fact]
    public async Task SendMessage_ReturnsRejectedTask_ClosesDispatchWithoutAwaitingPushNotification()
    {
        factory.A2AClientFactory.Handler = FakeA2AClientFactory.RejectedHandler;

        var agentId = Guid.NewGuid();
        var channelId = await CreateChannelAsync(agentId);
        var externalId = UniqueExternalId();

        await ReceiveAsync(channelId, externalId, "Mensagem para agente inativo");
        var sessionId = await ResolveSessionIdAsync(channelId, externalId);

        await PollUntil(
            () => factory.A2AClientFactory.RequestedAgentIds.Count(id => id == agentId),
            count => count >= 1,
            TimeSpan.FromSeconds(3));

        await PollUntilNoPendingDispatchAsync(sessionId, TimeSpan.FromSeconds(3));

        // A partir da #47 o desfecho de falha também grava a saída do aviso à
        // conversa (pending-dispatch-orfa, D6): exatamente duas mensagens — a
        // entrada, Failed, e a saída do aviso.
        var messages = await GetMessagesAsync(sessionId);
        Assert.Equal(2, messages.Count);
        var inbound = Assert.Single(messages, m => m.Direction == MessageDirection.Inbound);
        Assert.Equal(MessageDispatchStatus.Failed, inbound.DispatchStatus);
        var notice = Assert.Single(messages, m => m.Direction == MessageDirection.Outbound);
        Assert.Equal(DispatchOutcomeProcessor.FailureNoticeText, notice.Content);
    }

    [Fact]
    public async Task SendMessage_ThrowsA2AException_ClosesDispatchWithMessagesMarkedFailed()
    {
        factory.A2AClientFactory.Handler = _ => throw new A2AException("Agente desconhecido.", A2AErrorCode.InvalidRequest);

        var channelId = await CreateChannelAsync(Guid.NewGuid());
        var externalId = UniqueExternalId();

        await ReceiveAsync(channelId, externalId, "Mensagem para agente inexistente");
        var sessionId = await ResolveSessionIdAsync(channelId, externalId);

        await PollUntilNoPendingDispatchAsync(sessionId, TimeSpan.FromSeconds(3));

        // A partir da #47 o desfecho de falha também grava a saída do aviso à
        // conversa (pending-dispatch-orfa, D6): exatamente duas mensagens — a
        // entrada, Failed, e a saída do aviso.
        var messages = await GetMessagesAsync(sessionId);
        Assert.Equal(2, messages.Count);
        var inbound = Assert.Single(messages, m => m.Direction == MessageDirection.Inbound);
        Assert.Equal(MessageDispatchStatus.Failed, inbound.DispatchStatus);
        var notice = Assert.Single(messages, m => m.Direction == MessageDirection.Outbound);
        Assert.Equal(DispatchOutcomeProcessor.FailureNoticeText, notice.Content);
    }

    [Fact]
    public async Task TransportFailure_RetriesOnNextSweep_SucceedsOnSecondAttempt()
    {
        var attempt = 0;
        factory.A2AClientFactory.Handler = request =>
        {
            var current = Interlocked.Increment(ref attempt);
            return current == 1
                ? throw new HttpRequestException("Simulated unreachable host.")
                : FakeA2AClientFactory.DefaultHandler(request);
        };

        var channelId = await CreateChannelAsync(Guid.NewGuid());
        var externalId = UniqueExternalId();
        await ReceiveAsync(channelId, externalId, "Mensagem com falha transitória");
        var sessionId = await ResolveSessionIdAsync(channelId, externalId);

        var pendingDispatch = await PollUntilAsync(
            () => GetPendingDispatchAsync(sessionId),
            dispatch => dispatch is { Status: PendingDispatchStatus.Dispatching, TaskId: not null },
            TimeSpan.FromSeconds(5));

        Assert.NotNull(pendingDispatch);
        Assert.Equal(1, pendingDispatch!.AttemptCount);
        Assert.True(attempt >= 2);

        // Espelhamento sobrevive ao ciclo Dispatching -> Pending (retry) ->
        // Dispatching de novo (design.md, Decisão 6, passo 5).
        var messages = await GetMessagesAsync(sessionId);
        Assert.Single(messages);
        Assert.Equal(MessageDispatchStatus.Dispatching, messages[0].DispatchStatus);
    }

    [Fact]
    public async Task TransportFailure_ExhaustsMaxAttempts_MarksFailedAndRemoves()
    {
        var agentId = Guid.NewGuid();
        factory.A2AClientFactory.Handler = _ => throw new HttpRequestException("Simulated unreachable host.");

        var channelId = await CreateChannelAsync(agentId);
        var externalId = UniqueExternalId();
        await ReceiveAsync(channelId, externalId, "Mensagem sempre falha");
        var sessionId = await ResolveSessionIdAsync(channelId, externalId);

        // MaxDispatchAttempts = 3 (OrchestrationFactoryFixture) — a
        // PendingDispatch só é removida depois da terceira falha, não na
        // primeira (design.md, Decisão 9).
        await PollUntilNoPendingDispatchAsync(sessionId, TimeSpan.FromSeconds(8));

        Assert.True(factory.A2AClientFactory.RequestedAgentIds.Count(id => id == agentId) >= 3);

        // DispatchStatus permanece consultável mesmo com a PendingDispatch
        // já removida (design.md, Decisão 6).
        // A partir da #47 o desfecho de falha também grava a saída do aviso à
        // conversa (pending-dispatch-orfa, D6): exatamente duas mensagens — a
        // entrada, Failed, e a saída do aviso.
        var messages = await GetMessagesAsync(sessionId);
        Assert.Equal(2, messages.Count);
        var inbound = Assert.Single(messages, m => m.Direction == MessageDirection.Inbound);
        Assert.Equal(MessageDispatchStatus.Failed, inbound.DispatchStatus);
        var notice = Assert.Single(messages, m => m.Direction == MessageDirection.Outbound);
        Assert.Equal(DispatchOutcomeProcessor.FailureNoticeText, notice.Content);
    }

    // inbox-sweep-service-resiliencia, tasks.md 2.3/2.4: DebounceSweepService
    // deixa de derrubar o processo quando a consulta de candidatos falha por
    // infraestrutura (o mesmo caminho onde o 57P01 real foi reproduzido).
    [Fact]
    public async Task InfrastructureFailure_DuringCandidateQuery_IsLoggedAndSweepRecoversNextCycle()
    {
        factory.A2AClientFactory.Handler = FakeA2AClientFactory.DefaultHandler;

        var channelId = await CreateChannelAsync(Guid.NewGuid());
        var externalId = UniqueExternalId();

        // Armar ANTES de a mensagem chegar, e só na consulta de candidatos (change
        // falha-forcada-na-consulta-de-candidatos, #61, D2/D3). Armada depois, a
        // falha dependia da janela de 300 ms: com o arranjo mais longo, a varredura
        // já processava o candidato e a consumia na releitura ou na reivindicação
        // (DbUpdateException), e o caso estourava o prazo. O predicado não casa com
        // a consulta do recebimento, e nenhuma consulta de antes do armar pode ter
        // achado a mensagem: todo disparo observado abaixo vem depois da falha.
        factory.CandidateQueryInterceptor.ArmNextMatchingCommand(ThrowOnceOnCommandTextInterceptor.IsSweepCandidateQuery);

        await ReceiveAsync(channelId, externalId, "Mensagem durante falha de infraestrutura na consulta");
        var expectedContextId = await ResolveContextIdAsync(channelId, externalId);

        // A falha forçada na consulta de candidatos é capturada e logada
        // em nível Error, sem propagar (Requirement: Falha de
        // infraestrutura durante a consulta de candidatos do ciclo de
        // varredura não derruba o processo, Scenario 1; Requirement:
        // Falha capturada durante o ciclo de varredura nunca é
        // silenciosa, Scenario de consulta).
        await PollUntil(
            () => factory.CapturedLogEntries.Count(e => e.Level == LogLevel.Error && e.Exception is InvalidOperationException),
            count => count >= 1,
            TimeSpan.FromSeconds(3));

        // O ciclo de varredura seguinte consulta e dispara normalmente,
        // sem reinício do processo — mesmo host, mesmo IServiceProvider
        // (Requirement: (...) não derruba o processo, Scenario 2).
        await PollUntil(
            () => factory.A2AClientFactory.Requests.Count(r => r.Message.ContextId == expectedContextId),
            count => count >= 1,
            TimeSpan.FromSeconds(3));
    }

    // inbox-sweep-service-resiliencia, tasks.md 2.5: falha determinística ao
    // processar um candidato não pode bloquear os demais candidatos do
    // mesmo ciclo (catch por candidato, precedente de TaskJobConsumer).
    [Fact]
    public async Task InfrastructureFailure_ProcessingOneCandidate_IsLoggedAndDoesNotBlockAnotherCandidate()
    {
        var channelId = await CreateChannelAsync(Guid.NewGuid());

        // A falha de A fica armada ANTES de A chegar, pelo texto da mensagem (change
        // testes-com-relogio-real, #398, #61). Armada depois, pelo ContextId, o arranjo
        // inteiro (receber A, resolver a sessão, receber B) tinha de caber na janela de
        // debounce de 300 ms em tempo real: passando dela, a varredura despachava A com
        // sucesso, e o log do erro nunca vinha. Reproduzido 3/3 com o arranjo acima de 300 ms.
        const string textA = "Candidato A — vai falhar de forma determinística";
        factory.A2AClientFactory.Handler = request =>
            request.Message.Parts[0].Text.Contains(textA, StringComparison.Ordinal)
                ? throw new InvalidOperationException("Falha determinística forçada pelo teste, só para o candidato A.")
                : FakeA2AClientFactory.DefaultHandler(request);

        var externalIdA = UniqueExternalId();
        await ReceiveAsync(channelId, externalIdA, textA);
        var sessionIdA = await ResolveSessionIdAsync(channelId, externalIdA);

        var externalIdB = UniqueExternalId();
        await ReceiveAsync(channelId, externalIdB, "Candidato B — deve disparar normalmente");
        var contextIdB = await ResolveContextIdAsync(channelId, externalIdB);

        // A falha de A é capturada e logada, identificando o candidato
        // (Requirement: Falha capturada durante o ciclo de varredura
        // nunca é silenciosa, Scenario de candidato). A exceção forçada
        // ocorre depois de MarkDispatching+SaveChangesAsync já terem
        // commitado A como Dispatching, então A permanece Dispatching
        // (não é removida nem volta a Pending) — não há retry automático
        // para este caminho de falha, e isso é esperado.
        var pendingDispatchA = await PollUntilAsync(
            () => GetPendingDispatchAsync(sessionIdA),
            dispatch => dispatch is { Status: PendingDispatchStatus.Dispatching },
            TimeSpan.FromSeconds(3));

        await PollUntil(
            () => factory.CapturedLogEntries.Count(e =>
                e.Level == LogLevel.Error
                && e.Exception is InvalidOperationException
                && e.Message.Contains(pendingDispatchA!.Id.ToString())),
            count => count >= 1,
            TimeSpan.FromSeconds(3));

        // B não depende de A ser resolvida para ser disparado — o catch
        // por candidato garante que a falha de A não aborta o
        // processamento dos candidatos seguintes no mesmo ciclo
        // (Requirement: Falha ao processar um candidato específico não
        // bloqueia os demais candidatos do mesmo ciclo). O SweepInterval
        // de 50ms desta fixture tornaria "ciclo seguinte" indistinguível
        // de "mesmo ciclo" só por tempo decorrido; o que este teste prova
        // é a garantia que importa operacionalmente — B nunca fica
        // bloqueado por A.
        await PollUntil(
            () => factory.A2AClientFactory.Requests.Count(r => r.Message.ContextId == contextIdB),
            count => count >= 1,
            TimeSpan.FromSeconds(3));
    }

    private async Task ReceiveAsync(Guid channelId, string externalId, string text, OrchestrationFactoryFixture? host = null)
    {
        using var scope = (host ?? factory).Services.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<IInboundMessageOrchestrator>();
        await orchestrator.ReceiveMessageAsync(
            channelId,
            externalId,
            text,
            MessageContentType.Text,
            Guid.NewGuid().ToString(),
            displayName: null,
            DateTimeOffset.UtcNow,
            new Dictionary<string, string>(),
            CancellationToken.None);
    }

    private async Task ResolveThroughPushAsync(PendingDispatch dispatch)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, PushNotificationEndpoints.RoutePattern)
        {
            Content = JsonContent.Create(new AgentTask
            {
                Id = dispatch.TaskId!,
                ContextId = Guid.NewGuid().ToString("N"),
                Status = new A2A.TaskStatus { State = TaskState.Completed, Timestamp = DateTimeOffset.UtcNow },
            }),
        };
        request.Headers.Add(PushNotificationEndpoints.TokenHeaderName, dispatch.ExpectedToken);

        var response = await factory.CreateClient().SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    private async Task<List<MessageEntity>> GetMessagesAsync(Guid sessionId)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Messages.AsNoTracking().Where(m => m.SessionId == sessionId).ToListAsync();
    }

    private async Task<string> ResolveContextIdAsync(Guid channelId, string externalId, OrchestrationFactoryFixture? host = null)
    {
        using var scope = (host ?? factory).Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.ChannelId == channelId && c.ExternalId == externalId);
        var session = await dbContext.Sessions.AsNoTracking().SingleAsync(s => s.ContactId == contact.Id);
        return session.ContextId;
    }

    private async Task<Guid> ResolveSessionIdAsync(Guid channelId, string externalId)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.ChannelId == channelId && c.ExternalId == externalId);
        var session = await dbContext.Sessions.AsNoTracking().SingleAsync(s => s.ContactId == contact.Id);
        return session.Id;
    }

    private async Task<PendingDispatch?> GetPendingDispatchAsync(Guid sessionId)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.PendingDispatches.AsNoTracking().SingleOrDefaultAsync(d => d.SessionId == sessionId);
    }

    private async Task PollUntilNoPendingDispatchAsync(Guid sessionId, TimeSpan timeout) =>
        await PollUntilAsync(
            () => GetPendingDispatchAsync(sessionId),
            dispatch => dispatch is null,
            timeout);

    private static async Task<T> PollUntil<T>(Func<T> probe, Func<T, bool> isDone, TimeSpan timeout, [System.Runtime.CompilerServices.CallerFilePath] string callerFile = "", [System.Runtime.CompilerServices.CallerLineNumber] int callerLine = 0)
    {
        var prazoWatch = System.Diagnostics.Stopwatch.StartNew();
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var value = probe();
            if (isDone(value))
            {
                Buteco.Inbox.Tests.Support.PrazoLine.Write(callerFile, callerLine, prazoWatch.Elapsed);
                return value;
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw new TimeoutException("Condição não satisfeita a tempo.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
    }

    private static async Task<T> PollUntilAsync<T>(Func<Task<T>> probeAsync, Func<T, bool> isDone, TimeSpan timeout, [System.Runtime.CompilerServices.CallerFilePath] string callerFile = "", [System.Runtime.CompilerServices.CallerLineNumber] int callerLine = 0)
    {
        var prazoWatch = System.Diagnostics.Stopwatch.StartNew();
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var value = await probeAsync();
            if (isDone(value))
            {
                Buteco.Inbox.Tests.Support.PrazoLine.Write(callerFile, callerLine, prazoWatch.Elapsed);
                return value;
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw new TimeoutException("Condição não satisfeita a tempo.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
    }

    private static string UniqueExternalId() => $"+5511{Guid.NewGuid():N}"[..15];

    private async Task<Guid> CreateChannelAsync(Guid agentId, OrchestrationFactoryFixture? host = null)
    {
        using var scope = (host ?? factory).Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var channel = new Channel("test-channel", $"Canal {Guid.NewGuid()}", "irrelevante-nesta-fatia", agentId);
        dbContext.Channels.Add(channel);
        await dbContext.SaveChangesAsync();
        return channel.Id;
    }
}

using System.Text.Json;
using global::A2A;
using Buteco.Workers.Messaging;
using Buteco.Workers.Options;
using Buteco.Tests.Shared;
using Buteco.Workers.Tests.HttpTools.Support;
using Buteco.Workers.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace Buteco.Workers.Tests.HttpTools;

/// <summary>
/// O round-trip real da #345 pelo caminho de produção (change execucao-de-ferramentas, D16; 5.7): a mensagem pela
/// fila, o consumidor, o <c>AgentExecutionService</c>, o resolvedor e o invocador reais; o modelo falso chama a
/// função, o servidor falso responde 200 JSON, e a task termina <c>completed</c> com a resposta que reflete o
/// resultado.
/// </summary>
[Collection(WorkerHostCollection.Name)]
public class HttpToolEndToEndTests(WorkerInfrastructureFixture fixture) : IClassFixture<WorkerInfrastructureFixture>
{
    private readonly HttpToolHarness _harness = new(fixture.Postgres.GetConnectionString());

    private IHost BuildHost(ScriptedChatClient chat, CapturingLoggerProvider logs) =>
        _harness.BuildHost(chat, logs, services =>
        {
            services.Configure<RabbitMqOptions>(options =>
            {
                options.Host = fixture.RabbitMq.Hostname;
                options.Port = fixture.RabbitMq.GetMappedPublicPort(5672);
                options.Username = "buteco";
                options.Password = "buteco_test_password";
            });
            services.AddHostedService<TaskJobConsumer>();
        });

    private async Task<Buteco.Workers.A2A.A2ATaskRecord> RunThroughTheQueueAsync(IHost host, Guid agentId)
    {
        await host.StartAsync();
        try
        {
            var contextId = Guid.NewGuid().ToString("N");
            var taskId = await _harness.SeedTaskAsync(agentId, contextId, "Qual o status do pedido 42?");
            await PublishJobAsync(taskId, agentId, contextId);
            return await _harness.PollUntilTerminalAsync(taskId);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Fact]
    public async Task RoundTrip_ModelCallsTheFunction_TheApiReceivesTheRequest_AndTheTaskCompletesWithTheResult()
    {
        await using var server = new RawHttpServer(RawHttpServer.Json(200, """{"status": "enviado"}"""));
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(server.BaseUrl + "/v1", "BearerToken", "tok-e2e");
        var operationId = await _harness.SeedOperationAsync(toolId, "status_do_pedido", "/pedidos/{id}",
            parameters: HttpToolHarness.Parameters(HttpToolHarness.Parameter("id", "Path", required: true)));
        await _harness.BindAsync(agentId, operationId, "status_do_pedido");
        var chat = new ScriptedChatClient("status_do_pedido", """{"id":"42"}""");
        var logs = new CapturingLoggerProvider();

        using var host = BuildHost(chat, logs);

        // A composição de produção: o host registra as Ferramentas pelo AddHttpTools do Program.cs, e o
        // AgentExecutionService resolvido pelo consumidor recebe o resolvedor de verdade (G75).
        Assert.IsType<Buteco.Workers.HttpTools.HttpToolSetResolver>(host.Services.GetRequiredService<Buteco.Workers.HttpTools.IHttpToolSetResolver>());
        Assert.NotNull(host.Services.GetRequiredService<Buteco.Workers.Agents.AgentExecutionService>());

        var record = await RunThroughTheQueueAsync(host, agentId);

        var request = Assert.Single(server.Requests);
        Assert.Equal("GET /v1/pedidos/42 HTTP/1.1", request.RequestLine);
        Assert.Equal("Bearer tok-e2e", request.Header("Authorization"));
        Assert.Equal(nameof(TaskState.Completed), record.State);
        var task = JsonSerializer.Deserialize<AgentTask>(record.Payload, A2AJsonUtilities.DefaultOptions)!;
        Assert.Contains(task.Artifacts!, artifact => artifact.Parts.Any(part =>
            part.Text?.Contains("HTTP 200\n{\"status\": \"enviado\"}", StringComparison.Ordinal) == true));
        Assert.Equal("Delivered", Assert.Single(logs.Event("HttpToolInvoked")).Values["Outcome"]);
    }

    // Cenário "Credencial salva com CR/LF tira a Ferramenta", pelo caminho de produção.
    [Fact]
    public async Task SavedCredentialWithCrLf_LeavesOnlyThatToolOut_AndTheTaskCompletes()
    {
        await using var bad = new RawHttpServer();
        await using var good = new RawHttpServer();
        var agentId = await _harness.SeedAgentAsync();
        var badTool = await _harness.SeedToolAsync(bad.BaseUrl, "BearerToken", "sentinela-345\r\nX-Injetado: 1");
        var goodTool = await _harness.SeedToolAsync(good.BaseUrl);
        await _harness.BindAsync(agentId, await _harness.SeedOperationAsync(badTool, "ruim"), "ruim");
        await _harness.BindAsync(agentId, await _harness.SeedOperationAsync(goodTool, "boa"), "boa");
        var chat = new ScriptedChatClient("boa");
        var logs = new CapturingLoggerProvider();

        using var host = BuildHost(chat, logs);
        var record = await RunThroughTheQueueAsync(host, agentId);

        Assert.Equal(["boa"], chat.OfferedToolNames);
        Assert.Equal(0, bad.Connections);
        Assert.Single(good.Requests);
        Assert.Equal(nameof(TaskState.Completed), record.State);
        var rejected = Assert.Single(logs.Event("HttpToolSavedCredentialRejected"));
        Assert.Equal(badTool, rejected.Values["HttpToolId"]);
        Assert.Equal("SavedCredentialInvalid", rejected.Values["Reason"]);
        Assert.DoesNotContain("sentinela-345", logs.AllText, StringComparison.Ordinal);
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
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: TaskJobConsumer.QueueName,
            mandatory: true,
            basicProperties: new BasicProperties { Persistent = true },
            body: JsonSerializer.SerializeToUtf8Bytes(new TaskJobMessage(taskId, agentId, contextId)));
    }
}

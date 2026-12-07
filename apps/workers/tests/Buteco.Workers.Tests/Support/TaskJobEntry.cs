using System.Text.Json;
using Buteco.Workers.Agents;
using Buteco.Workers.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// Entrada de gatilho sem broker: entrega o job ao <see cref="AgentExecutionService"/>
/// do host pela entrada pública que o <see cref="TaskJobConsumer"/> chama (convenção
/// 5, forma (a); change workers-sem-rabbitmq-nao-usado, D5).
/// </summary>
/// <remarks>
/// <para>
/// A mensagem passa antes pela mesma ida e volta JSON do fio, com as mesmas opções
/// padrão: <c>JsonSerializer.SerializeToUtf8Bytes(message)</c> em
/// <c>RabbitMqTaskJobPublisher.PublishAsync</c> (<c>Messaging/RabbitMqTaskJobPublisher.cs:30</c>)
/// e <c>JsonSerializer.Deserialize&lt;TaskJobMessage&gt;</c> em <c>TaskJobConsumer</c>
/// (<c>Messaging/TaskJobConsumer.cs:79</c>). Se alguma das duas passar a usar
/// <c>JsonSerializerOptions</c> próprias, esta cópia tem de acompanhar (convenção 11);
/// sem isso, um campo que só existe no fio deixa de ser exercitado aqui.
/// </para>
/// <para>
/// O caminho consumidor → serviço (ack, nack, redelivery, prefetch) continua guardado
/// com broker real pela <c>TaskJobConsumerTests</c>.
/// </para>
/// </remarks>
public static class TaskJobEntry
{
    public static TaskJobMessage ThroughTheWire(TaskJobMessage message) =>
        JsonSerializer.Deserialize<TaskJobMessage>(JsonSerializer.SerializeToUtf8Bytes(message))
        ?? throw new InvalidOperationException("A ida e volta JSON devolveu nulo.");

    public static Task ExecuteAsync(IHost host, TaskJobMessage message, CancellationToken cancellationToken = default) =>
        host.Services.GetRequiredService<AgentExecutionService>().ExecuteAsync(ThroughTheWire(message), cancellationToken);
}

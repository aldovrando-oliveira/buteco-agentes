using Buteco.Workers.Agents;
using Buteco.Workers.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// <see cref="ITaskJobPublisher"/> em memória, para as classes em que o RabbitMQ era
/// só transporte entre serviços (convenção 5, forma (a); change
/// workers-sem-rabbitmq-nao-usado, D6). Padrão de
/// <c>tests/ApiConnectorsRoundTrip.Tests/Support/InMemoryIndexingPublisher.cs</c>.
/// </summary>
/// <remarks>
/// <para>
/// Dois modos, escolhidos por caso. <b>Reter</b> (o padrão): guarda o job e não o
/// executa, como a mensagem que fica na fila enquanto o único slot está ocupado.
/// <b>Despachar</b> (<see cref="DispatchTo"/>): entrega o job ao
/// <see cref="AgentExecutionService"/> do host indicado, como o broker entregaria a
/// uma instância livre. As execuções despachadas são aguardadas por
/// <see cref="WaitForDispatchedAsync"/> antes de o caso parar os hosts, e de novo em
/// <see cref="DisposeAsync"/>, para nenhuma sobreviver ao caso.
/// </para>
/// <para>
/// A mensagem passa pela mesma ida e volta JSON do fio (<see cref="TaskJobEntry.ThroughTheWire"/>,
/// que aponta as duas linhas de produção que ela copia). A semântica de entrega a
/// consumidores concorrentes (slots, prefetch) continua afirmada com broker real pela
/// <c>AgentDelegationConcurrencyTests</c>.
/// </para>
/// </remarks>
public sealed class InMemoryTaskJobPublisher : ITaskJobPublisher, IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly List<TaskJobMessage> _published = [];
    private readonly List<Task> _dispatched = [];
    private IHost? _target;

    /// <summary>Todo job recebido, nos dois modos, na ordem de publicação.</summary>
    public IReadOnlyList<TaskJobMessage> Published
    {
        get { lock (_gate) { return [.. _published]; } }
    }

    /// <summary>Passa a despachar para o host dado, em vez de reter.</summary>
    public void DispatchTo(IHost host) => _target = host;

    public Task PublishAsync(TaskJobMessage message, CancellationToken cancellationToken = default)
    {
        var wire = TaskJobEntry.ThroughTheWire(message);
        lock (_gate)
        {
            _published.Add(wire);
            if (_target is { } host)
            {
                var service = host.Services.GetRequiredService<AgentExecutionService>();
                _dispatched.Add(Task.Run(() => service.ExecuteAsync(wire, CancellationToken.None)));
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Aguarda toda execução despachada até aqui. O caso chama antes de parar os hosts,
    /// como a parada do consumidor esperaria a execução em voo.
    /// </summary>
    public async Task WaitForDispatchedAsync()
    {
        Task[] pending;
        lock (_gate) { pending = [.. _dispatched]; }
        await Task.WhenAll(pending);
    }

    public async ValueTask DisposeAsync() => await WaitForDispatchedAsync();
}

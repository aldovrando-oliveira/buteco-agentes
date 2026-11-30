using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace Buteco.OutboundDestinations;

/// <summary>Resolve um nome para os endereços que a guarda classifica. Injetável para teste.</summary>
public delegate ValueTask<IPAddress[]> DestinationResolver(string host, CancellationToken cancellationToken);

/// <summary>Abre o socket no endereço conferido. Injetável para teste.</summary>
public delegate ValueTask<Stream> DestinationConnector(IPEndPoint endPoint, CancellationToken cancellationToken);

/// <summary>
/// A fábrica do <c>ConnectCallback</c> do <c>SocketsHttpHandler</c> (design.md da change
/// mcp-destino-das-requisicoes, D2 e D5). Resolve o nome, classifica TODOS os endereços,
/// recusa a conexão inteira se qualquer um for recusado, e conecta no endereço conferido,
/// por <see cref="IPEndPoint"/>: não há segunda resolução entre conferir e conectar (V3).
/// Vale para cada conexão nova; a conexão reaproveitada do pool continua no IP conferido
/// (V6). HTTP/3 não passa por aqui; o SDK pede 1.1 sem subida e as imagens não têm QUIC
/// (V16), e o guarda G15 reprova se isso mudar.
/// </summary>
public static class GuardedConnect
{
    public static Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>> Create(
        DestinationPolicyOptions options,
        DestinationResolver? resolver = null,
        DestinationConnector? connector = null)
    {
        var resolve = resolver ?? DefaultResolveAsync;
        var connect = connector ?? DefaultConnectAsync;

        return async (context, cancellationToken) =>
        {
            var host = context.DnsEndPoint.Host;
            var addresses = IPAddress.TryParse(host, out var literal)
                ? [literal]
                : await resolve(host, cancellationToken);

            foreach (var address in addresses)
            {
                var category = DestinationPolicy.Classify(address);
                if (DestinationPolicy.IsRefused(category, options))
                {
                    throw new DestinationBlockedException(category);
                }
            }

            Exception? lastFailure = null;
            foreach (var address in addresses)
            {
                try
                {
                    return await connect(new IPEndPoint(DestinationPolicy.ConnectAddress(address), context.DnsEndPoint.Port), cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    lastFailure = exception;
                }
            }

            throw lastFailure ?? new SocketException((int)SocketError.HostNotFound);
        };
    }

    /// <summary>
    /// O handler primário dos clientes de saída que a política protege (D2, D6, D7): a guarda
    /// no <c>ConnectCallback</c>, sem proxy do ambiente e sem seguir redirect. Quem chama
    /// acrescenta o que é próprio do cliente (o <c>PooledConnectionLifetime</c> e o
    /// <c>ConnectTimeout</c> do <c>apps/workers</c>).
    /// </summary>
    public static SocketsHttpHandler CreateHandler(DestinationPolicyOptions options, DestinationResolver? resolver = null) => new()
    {
        ConnectCallback = Create(options, resolver),
        UseProxy = false,
        AllowAutoRedirect = false,
    };

    private static async ValueTask<IPAddress[]> DefaultResolveAsync(string host, CancellationToken cancellationToken) =>
        await Dns.GetHostAddressesAsync(host, cancellationToken);

    private static async ValueTask<Stream> DefaultConnectAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
    {
        var socket = new Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(endPoint, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

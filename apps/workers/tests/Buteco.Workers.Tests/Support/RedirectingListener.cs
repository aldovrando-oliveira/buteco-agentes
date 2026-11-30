using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// Listener TCP em <c>127.0.0.1</c> que responde a toda requisição com um status fixo e,
/// se houver, um <c>Location</c>, e fecha a conexão. Conta as conexões aceitas, para os
/// testes provarem que um destino não recebeu nada (change mcp-destino-das-requisicoes,
/// D2 e D7).
/// </summary>
public sealed class RedirectingListener : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly string _response;
    private int _accepted;

    public RedirectingListener(int status = 307, string? location = null)
    {
        _response = $"HTTP/1.1 {status} Teste\r\n" + (location is null ? string.Empty : $"Location: {location}\r\n")
            + "Content-Length: 0\r\nConnection: close\r\n\r\n";
        _listener.Start();
        _ = AcceptLoopAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public string Url => $"http://127.0.0.1:{Port}";

    public int AcceptedConnections => Volatile.Read(ref _accepted);

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                Interlocked.Increment(ref _accepted);
                _ = RespondAsync(client);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task RespondAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var buffer = new byte[8192];
                var received = new StringBuilder();
                while (!received.ToString().Contains("\r\n\r\n"))
                {
                    var read = await stream.ReadAsync(buffer, _stop.Token);
                    if (read == 0)
                    {
                        return;
                    }

                    received.Append(Encoding.ASCII.GetString(buffer, 0, read));
                }

                await stream.WriteAsync(Encoding.ASCII.GetBytes(_response), _stop.Token);
            }
            catch (Exception)
            {
                // A conexão pode cair do lado do cliente; o teste só conta as aceitas.
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        _stop.Dispose();
    }
}

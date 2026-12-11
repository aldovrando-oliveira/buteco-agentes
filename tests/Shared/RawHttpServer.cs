using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Buteco.Tests.Shared;

/// <summary>Uma requisição como chegou no fio: a linha de requisição BRUTA, os headers e o corpo.</summary>
public sealed record RawHttpRequest(string RequestLine, IReadOnlyList<KeyValuePair<string, string>> Headers, byte[] Body)
{
    public string Method => RequestLine.Split(' ')[0];

    /// <summary>O alvo da linha de requisição como veio (sem decodificar): <c>/v1/pedidos/%2F?x=1</c>.</summary>
    public string Target => RequestLine.Split(' ')[1];

    public string? Header(string name) =>
        Headers.Where(header => string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value).FirstOrDefault();

    public string BodyText => Encoding.UTF8.GetString(Body);

    public string AllText => RequestLine + "\n" + string.Join("\n", Headers.Select(header => $"{header.Key}: {header.Value}")) + "\n" + BodyText;
}

/// <summary>
/// Servidor falso em loopback que lê a linha de requisição <b>crua</b> (change execucao-de-ferramentas, D16;
/// convenção 11). Em <c>tests/Shared</c> desde a change testar-operacao (D11), vinculado por <c>Compile Include</c>
/// no <c>Buteco.Workers.Tests</c>, no <c>Buteco.Api.Tests</c> e no <c>CrossAppTaskStoreCompatibility.Tests</c>
/// (regra 9 do <c>scripts/selecionar-testes.py</c>): não o <c>RequestUri</c> de quem envia, nem o <c>Request.Path</c> do Kestrel, que decodifica.
/// Cada conexão atende uma requisição e fecha. A resposta é escrita pelo <see cref="Respond"/>.
/// </summary>
public sealed class RawHttpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentQueue<TcpClient> _clients = new();
    private int _connections;

    public RawHttpServer(Func<RawHttpRequest, Stream, CancellationToken, Task>? respond = null)
    {
        Respond = respond ?? Json(200, """{"ok": true}""");
        _listener.Start();
        _ = AcceptLoopAsync();
    }

    public Func<RawHttpRequest, Stream, CancellationToken, Task> Respond { get; set; }

    public ConcurrentQueue<RawHttpRequest> Requests { get; } = new();

    public int Connections => Volatile.Read(ref _connections);

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public string BaseUrl => $"http://127.0.0.1:{Port}";

    public static Func<RawHttpRequest, Stream, CancellationToken, Task> Json(int status, string body, string contentType = "application/json") =>
        (_, stream, token) => WriteAsync(stream, status, contentType, Encoding.UTF8.GetBytes(body), token);

    public static Func<RawHttpRequest, Stream, CancellationToken, Task> Bytes(int status, string? contentType, byte[] body, params (string Name, string Value)[] extraHeaders) =>
        (_, stream, token) => WriteAsync(stream, status, contentType, body, token, extraHeaders);

    /// <summary>Aceita a requisição e nunca responde (até o cliente desistir).</summary>
    public static Func<RawHttpRequest, Stream, CancellationToken, Task> NeverRespond() =>
        (_, _, token) => Task.Delay(Timeout.Infinite, token);

    /// <summary>Fecha a conexão sem escrever nada.</summary>
    public static Func<RawHttpRequest, Stream, CancellationToken, Task> CloseWithoutResponse() =>
        (_, _, _) => Task.CompletedTask;

    /// <summary>Headers de 200 JSON sem tamanho, e o corpo para sempre, o mais rápido possível.</summary>
    public static Func<RawHttpRequest, Stream, CancellationToken, Task> InfiniteJson(char fill = 'a') =>
        async (_, stream, token) =>
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"), token);
            var block = Encoding.ASCII.GetBytes(new string(fill, 8192));
            while (!token.IsCancellationRequested)
            {
                await stream.WriteAsync(block, token);
            }
        };

    /// <summary>Headers de 200 JSON e um byte a cada <paramref name="interval"/>, sem terminar.</summary>
    public static Func<RawHttpRequest, Stream, CancellationToken, Task> TrickleJson(TimeSpan interval) =>
        async (_, stream, token) =>
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n["), token);
            await stream.FlushAsync(token);
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(interval, token);
                await stream.WriteAsync("1"u8.ToArray(), token);
                await stream.FlushAsync(token);
            }
        };

    /// <summary>Ecoa a linha de requisição, os headers e o corpo num JSON (o servidor que ecoa, D12).</summary>
    public static Func<RawHttpRequest, Stream, CancellationToken, Task> EchoJson() =>
        (request, stream, token) =>
        {
            var echo = System.Text.Json.JsonSerializer.Serialize(new
            {
                line = request.RequestLine,
                headers = request.Headers.Select(header => $"{header.Key}: {header.Value}").ToArray(),
                body = request.BodyText,
            });
            return WriteAsync(stream, 200, "application/json", Encoding.UTF8.GetBytes(echo), token);
        };

    public static async Task WriteAsync(Stream stream, int status, string? contentType, byte[] body, CancellationToken token, params (string Name, string Value)[] extraHeaders)
    {
        var head = new StringBuilder().Append("HTTP/1.1 ").Append(status).Append(" X\r\n");
        if (contentType is not null)
        {
            head.Append("Content-Type: ").Append(contentType).Append("\r\n");
        }

        foreach (var (name, value) in extraHeaders)
        {
            head.Append(name).Append(": ").Append(value).Append("\r\n");
        }

        head.Append("Content-Length: ").Append(body.Length).Append("\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head.ToString()), token);
        await stream.WriteAsync(body, token);
        await stream.FlushAsync(token);
    }

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                Interlocked.Increment(ref _connections);
                _clients.Enqueue(client);
                _ = ServeAsync(client);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
        {
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        try
        {
            using (client)
            {
                var stream = client.GetStream();
                var request = await ReadRequestAsync(stream, _stop.Token);
                if (request is null)
                {
                    return;
                }

                Requests.Enqueue(request);
                await Respond(request, stream, _stop.Token);
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException or SocketException)
        {
        }
    }

    private static async Task<RawHttpRequest?> ReadRequestAsync(Stream stream, CancellationToken token)
    {
        var buffer = new List<byte>();
        var one = new byte[1];
        while (true)
        {
            if (await stream.ReadAsync(one, token) == 0)
            {
                return null;
            }

            buffer.Add(one[0]);
            var count = buffer.Count;
            if (count >= 4 && buffer[count - 4] == '\r' && buffer[count - 3] == '\n' && buffer[count - 2] == '\r' && buffer[count - 1] == '\n')
            {
                break;
            }
        }

        var lines = Encoding.Latin1.GetString(buffer.ToArray()).Split("\r\n");
        var headers = lines.Skip(1).Where(line => line.Length > 0)
            .Select(line => new KeyValuePair<string, string>(line[..line.IndexOf(':')], line[(line.IndexOf(':') + 1)..].Trim()))
            .ToList();
        var length = headers.Where(header => string.Equals(header.Key, "Content-Length", StringComparison.OrdinalIgnoreCase))
            .Select(header => int.Parse(header.Value, System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault();
        var body = new byte[length];
        var read = 0;
        while (read < length)
        {
            var got = await stream.ReadAsync(body.AsMemory(read), token);
            if (got == 0)
            {
                break;
            }

            read += got;
        }

        return new RawHttpRequest(lines[0], headers, body);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        while (_clients.TryDequeue(out var client))
        {
            client.Dispose();
        }

        _stop.Dispose();
    }
}

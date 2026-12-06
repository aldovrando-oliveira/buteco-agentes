using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.OAuth;
using Buteco.OutboundDestinations;
using Buteco.Api.OutboundAuth;
using Microsoft.Extensions.Logging.Abstractions;

namespace Buteco.Api.Tests;

/// <summary>
/// A reconferência da credencial salva contra um SOCKET REAL (#167; change
/// mcp-credencial-valor-validado, tarefa 4.5 e guarda G2). O servidor falso em memória do
/// <c>McpConnectionTestFixture</c> registra o <see cref="HttpRequestMessage"/>, não os bytes
/// que o <see cref="SocketsHttpHandler"/> escreve, e por isso não mostra a injeção: só um
/// socket mostra que o CR/LF da credencial vira uma linha de header própria (convenção 11).
///
/// O tester é o de produção, sobre o handler da lib (<see cref="GuardedConnect"/>) com
/// loopback liberado, apontado para um <see cref="TcpListener"/> local que grava o texto bruto
/// de cada requisição e responde 401.
/// </summary>
public sealed class McpSavedCredentialRawSocketTests : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentQueue<string> _received = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _accepting;

    public McpSavedCredentialRawSocketTests()
    {
        _listener.Start();
        _accepting = AcceptAsync(_stop.Token);
    }

    private string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/mcp";

    // A precondição (convenção 15, vacuidade): um Bearer válido CHEGA ao socket, como uma linha
    // de header. Sem ela, "nada chegou" no caso abaixo passaria com um listener quebrado.
    [Fact]
    public async Task ValidSavedBearer_ReachesTheSocket_AsAnAuthorizationLine()
    {
        await NewTester().TestAsync(Url, Saved("abc"), CancellationToken.None);

        var raw = string.Concat(_received);
        Assert.Contains("\r\nAuthorization: Bearer abc\r\n", raw);
    }

    // Sem a checagem do McpConnectionTester (G2), a requisição sai e o texto bruto traz
    // "X-Injetado: 1" numa linha própria: a mensagem de falha mostra o que chegou.
    [Fact]
    public async Task SavedBearerWithLineBreak_NeverReachesTheSocket()
    {
        var result = await NewTester().TestAsync(Url, Saved("sentinela-167\r\nX-Injetado: 1"), CancellationToken.None);

        var raw = string.Concat(_received);
        Assert.True(raw.Length == 0, $"A requisição chegou ao socket:\n{raw}");
        Assert.Equal(McpConnectionTestFailureReason.SavedCredentialInvalid, result.FailureReason);
    }

    private static OutboundAuthConfiguration Saved(string credential) =>
        new(OutboundAuthType.BearerToken, credential, null, TargetId: Guid.NewGuid());

    private static McpConnectionTester NewTester() =>
        new(new LoopbackClientFactory(), new McpOAuthTokenClient(new LoopbackClientFactory(), TimeProvider.System), NullLogger<McpConnectionTester>.Instance);

    private async Task AcceptAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            _ = Task.Run(() => ServeAsync(client, cancellationToken), cancellationToken);
        }
    }

    // Lê até o fim dos headers, grava o texto, responde 401 e fecha.
    private async Task ServeAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            var stream = client.GetStream();
            var buffer = new byte[8192];
            var text = new StringBuilder();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                while (!text.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
                {
                    var read = await stream.ReadAsync(buffer, timeout.Token);
                    if (read == 0)
                    {
                        break;
                    }

                    text.Append(Encoding.Latin1.GetString(buffer, 0, read));
                }

                _received.Enqueue(text.ToString());
                await stream.WriteAsync("HTTP/1.1 401 Unauthorized\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), timeout.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or IOException)
            {
                if (text.Length > 0)
                {
                    _received.Enqueue(text.ToString());
                }
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _accepting;
        _stop.Dispose();
    }

    private sealed class LoopbackClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(GuardedConnect.CreateHandler(new DestinationPolicyOptions { AllowLoopback = true }));
    }
}

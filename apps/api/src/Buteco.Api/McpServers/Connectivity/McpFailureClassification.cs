using Buteco.Api.OutboundAuth;
using System.Net;
using System.Net.Http;
using Buteco.OutboundDestinations;
using ModelContextProtocol;

namespace Buteco.Api.McpServers.Connectivity;

/// <summary>
/// O motivo e o texto fixo de uma falha de conexão a servidor MCP (design.md da change
/// mcp-destino-das-requisicoes, D8 e D9). Nenhum texto lê a resposta do destino: nem o
/// corpo, nem a mensagem de erro do protocolo, nem a mensagem da exceção. O único dado da
/// resposta que entra é o status HTTP. Vale para o teste, o re-teste, a descoberta de tools
/// e o 502 do vínculo, que leem a mesma <c>message</c>.
/// </summary>
public static class McpFailureClassification
{
    public const string DestinationBlockedMessage = "O destino do servidor MCP não é permitido nesta instalação. Nenhuma requisição foi feita.";
    public const string CredentialRejectedMessage = "O servidor MCP rejeitou a credencial informada.";
    public const string HandshakeRefusedMessage = "O servidor MCP recusou o handshake do protocolo.";

    // Erro JSON-RPC depois de o handshake ter sido aceito: na descoberta e no vínculo, é o
    // tools/list que recusa (convenção 13; decisão do dono de 30/11/2026).
    public const string ToolsListRefusedMessage = "O servidor MCP aceitou a conexão, mas recusou a listagem de tools.";
    public const string NameResolutionMessage = OutboundNetworkMessages.NameResolution;
    public const string ConnectionMessage = OutboundNetworkMessages.Connection;
    public const string SecureConnectionMessage = OutboundNetworkMessages.SecureConnection;
    public const string TimeoutMessage = "O servidor não respondeu no tempo limite.";
    public const string OtherNetworkMessage = "Não foi possível conectar ao servidor MCP.";
    public const string InvalidSavedUrlMessage = "A Url salva deste servidor não é uma URL http ou https válida, sem usuário e senha. Edite o servidor.";

    public static string RedirectMessage(int status) =>
        $"O servidor MCP respondeu com HTTP {status}, um redirecionamento, que não é seguido. Cadastre a URL final do servidor.";

    public static string UnexpectedStatusMessage(int status) => $"O servidor MCP respondeu com HTTP {status}.";

    /// <summary>
    /// Classifica a exceção. <paramref name="unknownMessage"/> é o texto de "qualquer outra
    /// falha", que difere entre o teste e a descoberta.
    /// </summary>
    public static (McpConnectionTestFailureReason Reason, string Message) Classify(Exception exception, string unknownMessage, CancellationToken callerToken, bool handshakeAccepted = false)
    {
        if (DestinationBlockedException.FindIn(exception) is not null)
        {
            return (McpConnectionTestFailureReason.DestinationBlocked, DestinationBlockedMessage);
        }

        if (exception is HttpRequestException httpException)
        {
            if (httpException.StatusCode is { } statusCode)
            {
                var status = (int)statusCode;
                return statusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => (McpConnectionTestFailureReason.CredentialRejected, CredentialRejectedMessage),
                    // Toda resposta de 300 a 399, com ou sem Location, inclusive o 304 (D7, V15).
                    _ when status is >= 300 and <= 399 => (McpConnectionTestFailureReason.RedirectRefused, RedirectMessage(status)),
                    _ => (McpConnectionTestFailureReason.UnexpectedResponse, UnexpectedStatusMessage(status)),
                };
            }

            return (McpConnectionTestFailureReason.HostUnreachable, httpException.HttpRequestError switch
            {
                HttpRequestError.NameResolutionError => NameResolutionMessage,
                HttpRequestError.ConnectionError => ConnectionMessage,
                HttpRequestError.SecureConnectionError => SecureConnectionMessage,
                _ => OtherNetworkMessage,
            });
        }

        // Erro JSON-RPC devolvido pelo servidor (V2): a mensagem dele vem do corpo.
        if (exception is McpProtocolException)
        {
            return (McpConnectionTestFailureReason.UnexpectedResponse, handshakeAccepted ? ToolsListRefusedMessage : HandshakeRefusedMessage);
        }

        // Tempo esgotado: o HttpClient cancela pelo próprio timeout, não por quem chamou.
        if (exception is OperationCanceledException && !callerToken.IsCancellationRequested)
        {
            return (McpConnectionTestFailureReason.HostUnreachable, TimeoutMessage);
        }

        return (McpConnectionTestFailureReason.Unknown, unknownMessage);
    }
}

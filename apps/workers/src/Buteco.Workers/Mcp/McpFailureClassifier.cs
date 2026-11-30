using System.Net;
using System.Net.Http;
using Buteco.OutboundDestinations;
using ModelContextProtocol;

namespace Buteco.Workers.Mcp;

/// <summary>
/// O que o log do <c>apps/workers</c> registra de uma falha de conexão ou de
/// <c>tools/list</c> (design.md da change mcp-destino-das-requisicoes, D11; #318): o motivo,
/// no mesmo vocabulário do resultado de teste do <c>apps/api</c>, o tipo da exceção, o status
/// HTTP e a categoria de rede. Nunca a mensagem da exceção, que traz o corpo da resposta
/// (V2). Replicado, não compartilhado com o <c>apps/api</c>: lá o resultado vai à tela, aqui
/// ao log, e os textos de lá não servem aqui.
/// </summary>
public static class McpFailureClassifier
{
    public readonly record struct Failure(string Reason, string ExceptionType, int? Status, string? NetworkCategory, string? DestinationCategory);

    public static Failure Classify(Exception exception, CancellationToken executionToken)
    {
        var type = exception.GetType().Name;

        if (DestinationBlockedException.FindIn(exception) is { } blocked)
        {
            return new Failure("DestinationBlocked", nameof(DestinationBlockedException), null, null, blocked.Category.ToString());
        }

        if (exception is HttpRequestException httpException)
        {
            if (httpException.StatusCode is { } statusCode)
            {
                var status = (int)statusCode;
                var reason = statusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? "CredentialRejected"
                    : status is >= 300 and <= 399 ? "RedirectRefused" : "UnexpectedResponse";
                return new Failure(reason, type, status, null, null);
            }

            return new Failure("HostUnreachable", type, null, httpException.HttpRequestError.ToString(), null);
        }

        if (exception is McpProtocolException)
        {
            return new Failure("UnexpectedResponse", type, null, null, null);
        }

        if (exception is OperationCanceledException && !executionToken.IsCancellationRequested)
        {
            return new Failure("HostUnreachable", type, null, "Timeout", null);
        }

        return new Failure("Unknown", type, null, null, null);
    }
}

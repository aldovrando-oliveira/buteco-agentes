using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using Buteco.HttpToolContract;
using Buteco.OutboundDestinations;
using Buteco.Workers.HttpTools.Entities;
using Buteco.Workers.Mcp;
using Buteco.Workers.OutboundAuth;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// A chamada de uma função de Ferramenta (change execucao-de-ferramentas, D7): conferência dos argumentos e
/// montagem pela lib, um prazo só cobrindo token, conexão, resposta e corpo (D10), a autenticação da
/// Ferramenta, o envio pelo client nomeado com a guarda de destino, a resposta → texto pela lib (D11) com os
/// segredos omitidos (D12), e uma linha de log pelo nome da função e pela Ferramenta (D14). Devolve sempre um
/// texto: a falha da chamada não lança (D4); só a parada do processo propaga.
/// </summary>
public sealed class HttpToolInvoker(
    IHttpClientFactory httpClientFactory,
    IHttpMessageHandlerFactory handlerFactory,
    OAuthTokenCache tokenCache,
    TimeProvider timeProvider,
    ILogger<HttpToolInvoker> logger)
{
    public const string BuildRefusedRule = "a requisição não pôde ser montada com estes argumentos";

    public async Task<string> InvokeAsync(HttpToolCall call, AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var started = timeProvider.GetTimestamp();
        var functionName = call.Definition.Name;

        var json = HttpToolArguments.ToJsonObject(arguments);
        IReadOnlyList<HttpToolArgumentProblem> problems = json is null
            ? [new HttpToolArgumentProblem(HttpToolArgumentValidator.RootPath, HttpToolArgumentValidator.UnreadableRule)]
            : HttpToolArgumentValidator.Validate(call.Definition.Parameters, call.Parameters, json);
        if (problems.Count > 0)
        {
            Log(call, started, null, "InvalidArguments", null);
            return HttpToolModelText.InvalidArguments(functionName, problems);
        }

        // Rede de segurança: com argumentos conferidos e linha reconferida, a montagem não recusa.
        var built = HttpToolRequestBuilder.Build(call.Request, json!, out _);
        if (built is null)
        {
            Log(call, started, null, "InvalidArguments", null);
            return HttpToolModelText.InvalidArguments(functionName, [new(HttpToolArgumentValidator.RootPath, BuildRefusedRule)]);
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(call.TimeoutSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        HttpClient? ownedClient = null;
        try
        {
            using var request = ToMessage(call, built);
            var client = CreateClient(call, out ownedClient);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            var status = (int)response.StatusCode;

            if (call.OAuthTarget is not null && response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                Log(call, started, status, "AuthenticationFailed", null);
                return HttpToolModelText.AuthenticationFailed;
            }

            // O access token obtido também é segredo da chamada: está no Authorization da requisição que foi
            // de fato enviada (a do reenvio, quando houve).
            var secrets = call.Secrets.ToList();
            if (response.RequestMessage?.Headers.Authorization is { Scheme: "Bearer", Parameter: { Length: > 0 } token })
            {
                secrets.Add(token);
            }

            var limit = call.ResponseMaxCharacters;
            var text = await HttpToolResponseReader.ReadAsync(response, limit, secrets, linked.Token);
            Log(call, started, status, text.Outcome.ToString(), null);
            return text.Text;
        }
        catch (Exception exception) when (!(exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            if (deadline.IsCancellationRequested)
            {
                Log(call, started, null, "Timeout", "Timeout");
                return HttpToolModelText.Timeout(call.TimeoutSeconds);
            }

            if (DestinationBlockedException.FindIn(exception) is not null)
            {
                Log(call, started, null, "DestinationBlocked", null);
                return HttpToolModelText.DestinationBlocked;
            }

            if (FindTokenException(exception) is { } tokenFailure)
            {
                Log(call, started, tokenFailure.TokenStatus, "AuthenticationFailed", tokenFailure.NetworkCategory);
                return HttpToolModelText.AuthenticationFailed;
            }

            var failure = McpFailureClassifier.Classify(exception, cancellationToken);
            Log(call, started, null, "NetworkFailure", failure.NetworkCategory ?? failure.ExceptionType);
            return HttpToolModelText.NetworkFailure;
        }
        finally
        {
            ownedClient?.Dispose();
        }
    }

    private HttpClient CreateClient(HttpToolCall call, out HttpClient? owned)
    {
        if (call.OAuthTarget is null)
        {
            owned = null;
            return httpClientFactory.CreateClient(HttpToolHttpClients.ExecutionClientName);
        }

        // O OAuth vai num DelegatingHandler sobre o handler do client nomeado, como o BuildOAuthTransport do
        // MCP: o handler reenvia uma vez no 401 com token de cache (#341), dentro do mesmo prazo.
        var inner = handlerFactory.CreateHandler(HttpToolHttpClients.ExecutionClientName);
        owned = new HttpClient(new OAuthBearerHandler(call.OAuthTarget, call.Credential!, tokenCache) { InnerHandler = inner }, disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        return owned;
    }

    private static HttpRequestMessage ToMessage(HttpToolCall call, HttpToolBuiltRequest built)
    {
        var message = new HttpRequestMessage(new HttpMethod(built.Method), built.Uri);
        foreach (var (name, value) in built.Headers)
        {
            message.Headers.TryAddWithoutValidation(name, value);
        }

        switch (call.AuthType)
        {
            case HttpToolAuthType.BearerToken:
                message.Headers.TryAddWithoutValidation("Authorization", "Bearer " + call.Credential);
                break;
            case HttpToolAuthType.CustomHeader:
                message.Headers.TryAddWithoutValidation(call.Request.AuthHeaderName!, call.Credential);
                break;
        }

        if (built.Body is { } body)
        {
            // ByteArrayContent: reenviável, para o reenvio do OAuth no 401.
            message.Content = new ByteArrayContent(body);
            message.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(HttpToolBuiltRequest.BodyContentType);
        }

        return message;
    }

    private void Log(HttpToolCall call, long started, int? status, string outcome, string? networkCategory)
    {
        var level = outcome is nameof(HttpToolResponseOutcome.Delivered) or nameof(HttpToolResponseOutcome.DeliveredTruncated)
            ? LogLevel.Information
            : LogLevel.Warning;
        HttpToolLog.Invoked(
            logger,
            level,
            call.AgentId,
            call.Definition.Name,
            call.HttpToolId,
            call.HttpToolName,
            call.Request.Method,
            status,
            (long)timeProvider.GetElapsedTime(started).TotalMilliseconds,
            outcome,
            networkCategory);
    }

    private static OAuthTokenException? FindTokenException(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is OAuthTokenException tokenException)
            {
                return tokenException;
            }
        }

        return null;
    }
}

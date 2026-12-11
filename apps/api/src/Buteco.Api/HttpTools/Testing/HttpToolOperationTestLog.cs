namespace Buteco.Api.HttpTools.Testing;

/// <summary>
/// A linha de log do teste de uma operação (change testar-operacao, D10), na faixa das Ferramentas do apps/api. Como a
/// <c>HttpToolInvoked</c> do worker, acrescida de quem testou: sem o id da operação, URL, headers, corpo, argumentos,
/// credencial, token, segredo nem exceção.
/// </summary>
public static partial class HttpToolOperationTestLog
{
    [LoggerMessage(
        EventId = 3310,
        EventName = "HttpToolOperationTested",
        Message = "O usuário {UserId} testou a função {FunctionName} da Ferramenta {HttpToolId} ({HttpToolName}): {Method}, status {Status}, {DurationMs} ms, resultado {Outcome}, rede {NetworkCategory}.")]
    public static partial void Tested(
        ILogger logger,
        LogLevel level,
        Guid? userId,
        string functionName,
        Guid httpToolId,
        string httpToolName,
        string method,
        int? status,
        long durationMs,
        string outcome,
        string? networkCategory);
}

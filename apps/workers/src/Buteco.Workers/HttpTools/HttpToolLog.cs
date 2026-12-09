using Microsoft.Extensions.Logging;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// Os eventos das Ferramentas no worker, na faixa 5200 (o MCP usa a 5100; change execucao-de-ferramentas,
/// D5 e D14). Os nomes dos eventos e dos motivos são contrato da homologação; o texto não. Nenhum evento leva
/// valor, credencial, segredo, URL montada, header, argumento, exceção, nem o id da OPERAÇÃO (a chamada é
/// registrada pelo nome da função e pela Ferramenta: é a condição da exclusão real da operação).
/// </summary>
public static partial class HttpToolLog
{
    [LoggerMessage(
        EventId = 5200,
        EventName = "HttpToolSavedConfigurationRejected",
        Level = LogLevel.Warning,
        Message = "Ferramenta {HttpToolId}: a configuração salva não pode ser usada, e a Ferramenta ficou fora do conjunto de tools desta execução. Motivo {Reason}. Nenhuma requisição foi feita.")]
    public static partial void SavedConfigurationRejected(ILogger logger, Guid httpToolId, string reason);

    [LoggerMessage(
        EventId = 5201,
        EventName = "HttpToolSavedCredentialRejected",
        Level = LogLevel.Warning,
        Message = "Ferramenta {HttpToolId}: a credencial salva do tipo {AuthType} não foi enviada, e a Ferramenta ficou fora do conjunto de tools desta execução. Motivo {Reason}. Nenhuma requisição foi feita.")]
    public static partial void SavedCredentialRejected(ILogger logger, Guid httpToolId, string authType, string reason);

    [LoggerMessage(
        EventId = 5202,
        EventName = "HttpToolOperationRejected",
        Level = LogLevel.Warning,
        Message = "Ferramenta {HttpToolId}: a função {FunctionName} ficou fora do conjunto de tools desta execução. Motivo {Reason}. Nenhuma requisição foi feita.")]
    public static partial void OperationRejected(ILogger logger, Guid httpToolId, string functionName, string reason);

    [LoggerMessage(
        EventId = 5203,
        EventName = "HttpToolInvoked",
        Message = "Agente {AgentId} chamou a função {FunctionName} da Ferramenta {HttpToolId} ({HttpToolName}): {Method}, status {Status}, {DurationMs} ms, resultado {Outcome}, rede {NetworkCategory}.")]
    public static partial void Invoked(
        ILogger logger,
        LogLevel level,
        Guid agentId,
        string functionName,
        Guid httpToolId,
        string httpToolName,
        string method,
        int? status,
        long durationMs,
        string outcome,
        string? networkCategory);
}

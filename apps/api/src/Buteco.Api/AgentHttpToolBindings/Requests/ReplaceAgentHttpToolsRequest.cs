namespace Buteco.Api.AgentHttpToolBindings.Requests;

/// <summary>
/// O conjunto inteiro de operações de Ferramenta do agente (change vinculo-agente-operacao, D2). Plano, uma lista de
/// ids de operação: a operação tem id e pertence a uma Ferramenta só, então agrupar por Ferramenta repetiria o que o
/// banco já sabe. <see cref="OperationIds"/> é nullable de propósito: campo ausente vira 400, e não lista vazia que
/// removeria todos os vínculos (o idioma de <c>ReplaceAgentKnowledgeBasesRequest</c>).
/// </summary>
public sealed record ReplaceAgentHttpToolsRequest(IReadOnlyList<Guid>? OperationIds);

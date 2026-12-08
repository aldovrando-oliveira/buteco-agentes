using Buteco.Api.Agents.Responses;

namespace Buteco.Api.AgentHttpToolBindings.Commands.ReplaceAgentHttpTools;

/// <summary>
/// Sinal neutro do handler, sem tipos de <c>HttpResults</c>, no molde de <c>ReplaceAgentKnowledgeBasesResult</c>.
/// Toda recusa é atômica: nada do payload é gravado e nenhum vínculo anterior é removido.
/// </summary>
public sealed record ReplaceAgentHttpToolsResult(
    AgentResponse? Agent,
    bool AgentFound,
    IReadOnlyList<Guid> InvalidOperationIds,
    IReadOnlyList<HttpToolFunctionNameCollision> Collisions)
{
    public static ReplaceAgentHttpToolsResult AgentNotFound() => new(null, AgentFound: false, [], []);

    public static ReplaceAgentHttpToolsResult InvalidIds(IReadOnlyList<Guid> invalidIds) => new(null, AgentFound: true, invalidIds, []);

    public static ReplaceAgentHttpToolsResult Collided(IReadOnlyList<HttpToolFunctionNameCollision> collisions) => new(null, AgentFound: true, [], collisions);

    public static ReplaceAgentHttpToolsResult Success(AgentResponse agent) => new(agent, AgentFound: true, [], []);
}

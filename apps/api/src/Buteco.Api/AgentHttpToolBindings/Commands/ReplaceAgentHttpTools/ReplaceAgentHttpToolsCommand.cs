using Mediator;

namespace Buteco.Api.AgentHttpToolBindings.Commands.ReplaceAgentHttpTools;

public sealed record ReplaceAgentHttpToolsCommand(Guid AgentId, IReadOnlyList<Guid> OperationIds) : ICommand<ReplaceAgentHttpToolsResult>;

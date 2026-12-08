using Buteco.Api.A2A;
using Buteco.Api.AgentDelegations;
using Buteco.Api.AgentHttpToolBindings;
using Buteco.Api.AgentKnowledgeBindings;
using Buteco.Api.AgentMcpBindings;
using Buteco.Api.Agents.Responses;
using Buteco.Api.Infrastructure;
using Buteco.Api.Options;
using Buteco.Api.Providers;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Buteco.Api.Agents.Commands.UpdateAgent;

public sealed class UpdateAgentCommandHandler(
    AppDbContext dbContext,
    ProviderCatalogService providerCatalogService,
    IOptions<PublicUrlOptions> publicUrlOptions) : ICommandHandler<UpdateAgentCommand, UpdateAgentResult>
{
    public async ValueTask<UpdateAgentResult> Handle(UpdateAgentCommand command, CancellationToken cancellationToken)
    {
        var agent = await dbContext.Agents
            .FirstOrDefaultAsync(agent => agent.Id == command.Id, cancellationToken);

        if (agent is null)
        {
            return UpdateAgentResult.NotFound();
        }

        var validation = await providerCatalogService.ValidateAsync(command.Provider, command.Model, cancellationToken);
        if (validation != ProviderValidationOutcome.Valid)
        {
            return UpdateAgentResult.ValidationFailed(validation);
        }

        agent.UpdateDetails(command.Name, command.Instructions, command.Provider, command.Model, command.Description, command.Skills);
        await dbContext.SaveChangesAsync(cancellationToken);

        var mcpServers = await AgentMcpServerLookup.GetLinkedMcpServersAsync(dbContext, agent.Id, cancellationToken);
        var delegatesTo = await AgentDelegationLookup.GetDelegateTargetsAsync(dbContext, agent.Id, cancellationToken);
        var knowledgeBases = await AgentKnowledgeBaseLookup.GetLinkedKnowledgeBasesAsync(dbContext, agent.Id, cancellationToken);
        var httpTools = await AgentHttpToolLookup.GetLinkedHttpToolsAsync(dbContext, agent.Id, cancellationToken);

        return UpdateAgentResult.Success(AgentResponse.FromEntity(agent, mcpServers, delegatesTo, knowledgeBases, httpTools, AgentA2AAddressBuilder.Build(publicUrlOptions.Value, agent.Id)));
    }
}

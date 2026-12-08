using Buteco.Api.Agents.Responses;
using Buteco.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.AgentHttpToolBindings;

/// <summary>
/// <c>httpTools</c> de um agente, ou de todos de uma vez para a listagem (change vinculo-agente-operacao, D6), no
/// molde de <c>AgentKnowledgeBaseLookup</c> e das consultas em lote de <c>ListAgentsQueryHandler</c>.
/// </summary>
/// <remarks>
/// A ORDEM VEM DA CONSULTA: Ferramentas na ordem do catálogo (<c>CreatedAt</c>, <c>Id</c>, a de
/// <c>GET /http-tools</c>) e, dentro de cada uma, operações na ordem da lista delas (<c>CreatedAt</c>, <c>Id</c>). Os
/// dois <c>GroupBy</c> em memória preservam a ordem de origem, dos grupos e dentro deles (o argumento do D3 de
/// <c>api-response-ordering</c>). Não reordenar aqui.
/// </remarks>
public static class AgentHttpToolLookup
{
    public static async Task<IReadOnlyList<AgentHttpToolResponse>> GetLinkedHttpToolsAsync(
        AppDbContext dbContext, Guid agentId, CancellationToken cancellationToken)
    {
        var byAgent = await GetLinkedHttpToolsByAgentAsync(dbContext, agentId, cancellationToken);
        return byAgent.GetValueOrDefault(agentId, []);
    }

    /// <param name="agentId">Nulo: todos os agentes.</param>
    public static async Task<IReadOnlyDictionary<Guid, IReadOnlyList<AgentHttpToolResponse>>> GetLinkedHttpToolsByAgentAsync(
        AppDbContext dbContext, Guid? agentId, CancellationToken cancellationToken)
    {
        var bindings = dbContext.AgentHttpToolOperations.AsNoTracking();
        if (agentId is { } id)
        {
            bindings = bindings.Where(binding => binding.AgentId == id);
        }

        var rows = await bindings
            .Join(dbContext.HttpToolOperations, binding => binding.OperationId, operation => operation.Id, (binding, operation) => new { binding.AgentId, Operation = operation })
            .Join(dbContext.HttpTools, row => row.Operation.HttpToolId, tool => tool.Id, (row, tool) => new { row.AgentId, row.Operation, Tool = tool })
            .OrderBy(row => row.Tool.CreatedAt)
            .ThenBy(row => row.Tool.Id)
            .ThenBy(row => row.Operation.CreatedAt)
            .ThenBy(row => row.Operation.Id)
            .Select(row => new { row.AgentId, HttpToolId = row.Tool.Id, OperationId = row.Operation.Id })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(row => row.AgentId)
            .ToDictionary(
                agentGroup => agentGroup.Key,
                agentGroup => (IReadOnlyList<AgentHttpToolResponse>)agentGroup
                    .GroupBy(row => row.HttpToolId)
                    .Select(toolGroup => new AgentHttpToolResponse(toolGroup.Key, toolGroup.Select(row => row.OperationId).ToList()))
                    .ToList());
    }
}

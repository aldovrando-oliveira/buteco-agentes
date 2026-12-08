using Buteco.Api.A2A;
using Buteco.Api.AgentDelegations;
using Buteco.Api.AgentHttpToolBindings.Entities;
using Buteco.Api.AgentKnowledgeBindings;
using Buteco.Api.AgentMcpBindings;
using Buteco.Api.Agents.Entities;
using Buteco.Api.Agents.Responses;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.Infrastructure;
using Buteco.Api.Options;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Buteco.Api.AgentHttpToolBindings.Commands.ReplaceAgentHttpTools;

/// <summary>
/// Substitui o conjunto de operações de Ferramenta do agente (change vinculo-agente-operacao, D2, D5 e D8).
/// </summary>
/// <remarks>
/// <para>
/// Uma transação, nesta ordem: o agente em <c>FOR UPDATE</c> (dois <c>PUT</c>s do mesmo agente se esperam; de
/// agentes diferentes, não); as operações pedidas em <c>FOR SHARE</c>, numa consulta só, que é ao mesmo tempo a
/// conferência de existência e a leitura do nome a copiar (o renomear trava a operação em <c>FOR UPDATE</c>, então a
/// cópia nunca sai com o nome antigo, e uma exclusão no meio vira o 400 de inexistente); a troca do conjunto.
/// </para>
/// <para>
/// Sem conferência prévia da colisão: quem recusa é o índice único <c>(AgentId, FunctionName)</c>, e a mensagem é
/// montada depois da violação (D5). Sem filtro de <c>IsActive</c>, no agente ou na Ferramenta (D3).
/// </para>
/// </remarks>
public sealed class ReplaceAgentHttpToolsCommandHandler(AppDbContext dbContext, IOptions<PublicUrlOptions> publicUrlOptions)
    : ICommandHandler<ReplaceAgentHttpToolsCommand, ReplaceAgentHttpToolsResult>
{
    public async ValueTask<ReplaceAgentHttpToolsResult> Handle(ReplaceAgentHttpToolsCommand command, CancellationToken cancellationToken)
    {
        var requestedIds = command.OperationIds.Distinct().ToArray();
        Agent agent;
        List<HttpToolOperation> operations;

        await using (var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // Sem composição sobre o FromSql: o EF emite o SQL como está, com o bloqueio no nível de fora.
            var locked = await dbContext.Agents
                .FromSql($"""SELECT * FROM agents WHERE "Id" = {command.AgentId} FOR UPDATE""")
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            if (locked.Count == 0)
            {
                return ReplaceAgentHttpToolsResult.AgentNotFound();
            }

            agent = locked[0];

            operations = await dbContext.HttpToolOperations
                .FromSql($"""SELECT * FROM http_tool_operations WHERE "Id" = ANY({requestedIds}) FOR SHARE""")
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var invalidIds = requestedIds.Except(operations.Select(operation => operation.Id)).ToList();
            if (invalidIds.Count > 0)
            {
                return ReplaceAgentHttpToolsResult.InvalidIds(invalidIds);
            }

            await dbContext.AgentHttpToolOperations
                .Where(binding => binding.AgentId == command.AgentId)
                .ExecuteDeleteAsync(cancellationToken);

            dbContext.AgentHttpToolOperations.AddRange(operations.Select(operation =>
                new AgentHttpToolOperation(command.AgentId, operation.Id, operation.FunctionName)));

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (HttpToolFunctionNameCollisions.IsViolation(exception))
            {
                await transaction.RollbackAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                return ReplaceAgentHttpToolsResult.Collided(await CollisionsAsync(operations, cancellationToken));
            }

            await transaction.CommitAsync(cancellationToken);
        }

        var mcpServers = await AgentMcpServerLookup.GetLinkedMcpServersAsync(dbContext, agent.Id, cancellationToken);
        var delegatesTo = await AgentDelegationLookup.GetDelegateTargetsAsync(dbContext, agent.Id, cancellationToken);
        var knowledgeBases = await AgentKnowledgeBaseLookup.GetLinkedKnowledgeBasesAsync(dbContext, agent.Id, cancellationToken);
        var httpTools = await AgentHttpToolLookup.GetLinkedHttpToolsAsync(dbContext, agent.Id, cancellationToken);

        return ReplaceAgentHttpToolsResult.Success(AgentResponse.FromEntity(
            agent, mcpServers, delegatesTo, knowledgeBases, httpTools, AgentA2AAddressBuilder.Build(publicUrlOptions.Value, agent.Id)));
    }

    // Com o agente travado, todas as linhas dele na transação vinham do próprio payload: a colisão que o índice
    // acusou está no conjunto pedido, com os nomes lidos sob FOR SHARE.
    private async Task<IReadOnlyList<HttpToolFunctionNameCollision>> CollisionsAsync(
        IReadOnlyList<HttpToolOperation> operations, CancellationToken cancellationToken)
    {
        var toolIds = operations.Select(operation => operation.HttpToolId).Distinct().ToList();
        var toolNames = await dbContext.HttpTools
            .AsNoTracking()
            .Where(tool => toolIds.Contains(tool.Id))
            .ToDictionaryAsync(tool => tool.Id, tool => tool.Name, cancellationToken);

        return HttpToolFunctionNameCollisions.Find(operations.Select(operation => new HttpToolFunctionEntry(
            operation.Id, operation.FunctionName, operation.HttpToolId, toolNames.GetValueOrDefault(operation.HttpToolId, string.Empty))));
    }
}

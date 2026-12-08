using Buteco.Api.AgentHttpToolBindings;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Operations;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Commands.UpdateHttpToolOperation;

public sealed record UpdateHttpToolOperationCommand(Guid HttpToolId, Guid OperationId, HttpToolOperationDraft Draft) : ICommand<HttpToolOperationWriteResult>;

/// <summary>
/// A edição da operação (change operacoes-de-ferramenta, D1 e D6). O secreto sem valor mantém o valor cifrado
/// do parâmetro gravado com o mesmo lugar e o mesmo nome, se ele também era fixo e secreto; sem esse par,
/// 400 e nada é gravado. O gravado nunca é decifrado.
/// </summary>
/// <remarks>
/// O renomeio (change vinculo-agente-operacao, D5, D8 e D9): numa transação, a operação é lida com <c>FOR UPDATE</c>
/// e, se o nome muda, a cópia dele nos vínculos de agente é atualizada antes da gravação da operação. A violação do
/// índice único <c>(AgentId, FunctionName)</c> do vínculo desfaz tudo e vira o 400 em <c>functionName</c>, com os
/// agentes afetados; por vir antes da gravação da operação, ganha do 409 do índice dela. O bloqueio vale em toda
/// edição, e não só no renomeio: decidir "o nome mudou?" numa leitura sem bloqueio deixaria uma edição concorrente
/// regravar o nome antigo na operação sem tocar nos vínculos (divergência do D9, registrada no design).
/// </remarks>
public sealed class UpdateHttpToolOperationCommandHandler(AppDbContext dbContext, IHttpToolCredentialCipher cipher)
    : ICommandHandler<UpdateHttpToolOperationCommand, HttpToolOperationWriteResult>
{
    public async ValueTask<HttpToolOperationWriteResult> Handle(UpdateHttpToolOperationCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Sem composição sobre o FromSql: o EF emite o SQL como está, com o FOR UPDATE no nível de fora. Rastreada:
        // é a entidade que a edição altera.
        var locked = await dbContext.HttpToolOperations
            .FromSql($"""SELECT * FROM http_tool_operations WHERE "Id" = {command.OperationId} AND "HttpToolId" = {command.HttpToolId} FOR UPDATE""")
            .ToListAsync(cancellationToken);
        if (locked.Count == 0)
        {
            return new HttpToolOperationWriteResult(HttpToolOperationWriteOutcome.NotFound);
        }

        var operation = locked[0];

        var parameters = new List<HttpToolOperationParameter>();
        for (var index = 0; index < command.Draft.Parameters.Count; index++)
        {
            var draft = command.Draft.Parameters[index];
            string? kept = null;
            if (draft is { Secret: true, FixedValue: null })
            {
                kept = HttpToolOperationParameters.KeptEncryptedValue(operation.Parameters, draft);
                if (kept is null)
                {
                    return new HttpToolOperationWriteResult(HttpToolOperationWriteOutcome.SecretMissing, Field: $"parameters[{index}].fixedValue");
                }
            }

            parameters.Add(HttpToolOperationParameters.ToEntity(draft, cipher, kept));
        }

        var newName = command.Draft.FunctionName;
        if (!string.Equals(operation.FunctionName, newName, StringComparison.Ordinal))
        {
            try
            {
                await dbContext.AgentHttpToolOperations
                    .Where(binding => binding.OperationId == operation.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(binding => binding.FunctionName, newName), cancellationToken);
            }
            catch (Exception exception) when (HttpToolFunctionNameCollisions.IsViolation(exception))
            {
                await transaction.RollbackAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                var agents = await AffectedAgentsAsync(operation.Id, operation.HttpToolId, newName, cancellationToken);
                return HttpToolOperationWriteResult.FunctionNameCollision(HttpToolFunctionNameCollisions.RenameMessage(newName, agents));
            }
        }

        operation.Update(HttpToolOperationWrites.Details(command.Draft, parameters));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (HttpToolOperationWrites.ConflictTitle(exception) is { } title)
        {
            return HttpToolOperationWriteResult.Conflict(title);
        }

        await transaction.CommitAsync(cancellationToken);
        return HttpToolOperationWriteResult.Written(HttpToolOperationResponse.FromEntity(operation));
    }

    // Lida depois do rollback: a operação de outra Ferramenta com o nome novo está gravada (é por isso que o índice
    // acusou). A fonte do nome é a operação, não a cópia.
    private async Task<IReadOnlyList<HttpToolRenameCollision>> AffectedAgentsAsync(
        Guid operationId, Guid httpToolId, string newName, CancellationToken cancellationToken) =>
        await (
            from mine in dbContext.AgentHttpToolOperations
            where mine.OperationId == operationId
            join other in dbContext.AgentHttpToolOperations on mine.AgentId equals other.AgentId
            join otherOperation in dbContext.HttpToolOperations on other.OperationId equals otherOperation.Id
            where otherOperation.FunctionName == newName && otherOperation.HttpToolId != httpToolId
            join tool in dbContext.HttpTools on otherOperation.HttpToolId equals tool.Id
            join agent in dbContext.Agents on mine.AgentId equals agent.Id
            orderby agent.Name, agent.Id, tool.Name, tool.Id
            select new HttpToolRenameCollision(agent.Id, agent.Name, tool.Id, tool.Name))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
}

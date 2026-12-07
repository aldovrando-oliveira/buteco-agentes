using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Commands.DeleteHttpToolOperation;

/// <summary>
/// Exclusão real da operação (change operacoes-de-ferramenta, D10; V8 da #340 relido na #342): libera o
/// verbo e path e o nome da função. Condição: a execução (#345) registra a chamada pelo nome da função e pela
/// Ferramenta, nunca pelo id da operação. Os vínculos de agente com a operação nascem na #344, com a cascata.
/// </summary>
public sealed record DeleteHttpToolOperationCommand(Guid HttpToolId, Guid OperationId) : ICommand<bool>;

public sealed class DeleteHttpToolOperationCommandHandler(AppDbContext dbContext) : ICommandHandler<DeleteHttpToolOperationCommand, bool>
{
    public async ValueTask<bool> Handle(DeleteHttpToolOperationCommand command, CancellationToken cancellationToken)
    {
        var operation = await dbContext.HttpToolOperations.FirstOrDefaultAsync(
            operation => operation.Id == command.OperationId && operation.HttpToolId == command.HttpToolId,
            cancellationToken);
        if (operation is null)
        {
            return false;
        }

        dbContext.HttpToolOperations.Remove(operation);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}

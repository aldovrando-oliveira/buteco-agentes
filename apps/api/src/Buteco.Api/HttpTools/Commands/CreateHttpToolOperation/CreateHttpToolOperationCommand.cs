using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Operations;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Commands.CreateHttpToolOperation;

public sealed record CreateHttpToolOperationCommand(Guid HttpToolId, HttpToolOperationDraft Draft) : ICommand<HttpToolOperationWriteResult>;

/// <summary>O cadastro da operação (change operacoes-de-ferramenta, D1 e D6). A Ferramenta já foi conferida pelo endpoint.</summary>
public sealed class CreateHttpToolOperationCommandHandler(AppDbContext dbContext, IHttpToolCredentialCipher cipher)
    : ICommandHandler<CreateHttpToolOperationCommand, HttpToolOperationWriteResult>
{
    public async ValueTask<HttpToolOperationWriteResult> Handle(CreateHttpToolOperationCommand command, CancellationToken cancellationToken)
    {
        var draft = command.Draft;
        var operation = new HttpToolOperation(command.HttpToolId, HttpToolOperationWrites.Details(draft, [.. draft.Parameters.Select(parameter => HttpToolOperationParameters.ToEntity(parameter, cipher))]));
        dbContext.HttpToolOperations.Add(operation);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (HttpToolOperationWrites.ConflictTitle(exception) is { } title)
        {
            return HttpToolOperationWriteResult.Conflict(title);
        }

        return HttpToolOperationWriteResult.Written(HttpToolOperationResponse.FromEntity(operation));
    }
}

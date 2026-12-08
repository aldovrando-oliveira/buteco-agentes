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
public sealed class UpdateHttpToolOperationCommandHandler(AppDbContext dbContext, IHttpToolCredentialCipher cipher)
    : ICommandHandler<UpdateHttpToolOperationCommand, HttpToolOperationWriteResult>
{
    public async ValueTask<HttpToolOperationWriteResult> Handle(UpdateHttpToolOperationCommand command, CancellationToken cancellationToken)
    {
        var operation = await dbContext.HttpToolOperations.FirstOrDefaultAsync(
            operation => operation.Id == command.OperationId && operation.HttpToolId == command.HttpToolId,
            cancellationToken);
        if (operation is null)
        {
            return new HttpToolOperationWriteResult(HttpToolOperationWriteOutcome.NotFound);
        }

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

        operation.Update(HttpToolOperationWrites.Details(command.Draft, parameters));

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

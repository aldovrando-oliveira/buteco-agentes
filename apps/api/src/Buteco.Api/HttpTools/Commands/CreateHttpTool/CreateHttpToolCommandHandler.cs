using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.Infrastructure;
using Buteco.Api.OutboundAuth;
using Mediator;

namespace Buteco.Api.HttpTools.Commands.CreateHttpTool;

public sealed class CreateHttpToolCommandHandler(AppDbContext dbContext, IHttpToolCredentialCipher credentialCipher)
    : ICommandHandler<CreateHttpToolCommand, HttpToolResponse>
{
    public async ValueTask<HttpToolResponse> Handle(CreateHttpToolCommand command, CancellationToken cancellationToken)
    {
        var encryptedCredential = command.AuthType == OutboundAuthType.None
            ? null
            : credentialCipher.Encrypt(command.Credential!);

        var tool = new HttpTool(
            command.Name,
            command.Description,
            command.BaseUrl,
            command.AuthType,
            encryptedCredential,
            command.AuthHeaderName,
            command.OAuth,
            command.DefaultTimeoutSeconds,
            command.ResponseMaxCharacters);

        dbContext.HttpTools.Add(tool);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Recém-criada: nenhuma operação ainda.
        return HttpToolResponse.FromEntity(tool, operationCount: 0);
    }
}

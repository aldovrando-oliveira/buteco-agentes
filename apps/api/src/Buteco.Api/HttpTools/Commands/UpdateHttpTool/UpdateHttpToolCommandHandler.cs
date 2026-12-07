using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.Infrastructure;
using Buteco.Api.OutboundAuth;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Commands.UpdateHttpTool;

/// <summary>
/// A edição da Ferramenta (change catalogo-de-ferramentas, D3 e D4), na ordem existência (404) →
/// destino (403) → credencial (400) → gravação. Nas três recusas nada é gravado: elas acontecem antes
/// do <c>SaveChangesAsync</c>, e a entidade carregada é descartada com o escopo.
/// </summary>
public sealed partial class UpdateHttpToolCommandHandler(
    AppDbContext dbContext,
    IHttpToolCredentialCipher credentialCipher,
    ILogger<UpdateHttpToolCommandHandler> logger)
    : ICommandHandler<UpdateHttpToolCommand, UpdateHttpToolResult>
{
    public async ValueTask<UpdateHttpToolResult> Handle(UpdateHttpToolCommand command, CancellationToken cancellationToken)
    {
        var tool = await dbContext.HttpTools.FirstOrDefaultAsync(tool => tool.Id == command.Id, cancellationToken);
        if (tool is null)
        {
            return new UpdateHttpToolResult(UpdateHttpToolOutcome.NotFound);
        }

        // V2 da #340 (advisory GHSA-3j3v-pm5v-5jqv): o destino é decisão do Admin pelo papel gravado.
        if (!command.CallerIsAdmin && HttpToolDestinationChange.Changes(tool, command.BaseUrl, command.AuthType, command.OAuth?.TokenUrl))
        {
            return new UpdateHttpToolResult(UpdateHttpToolOutcome.DestinationChangeForbidden);
        }

        var previousBaseUrl = tool.BaseUrl;
        var previousTokenUrl = tool.OAuthTokenUrl;
        var previousClientId = tool.OAuthClientId;
        var credentialInformed = command.AuthType != OutboundAuthType.None && !string.IsNullOrWhiteSpace(command.Credential);

        var clearReason = tool.UpdateDetails(
            command.Name,
            command.Description,
            command.BaseUrl,
            command.AuthType,
            command.AuthHeaderName,
            command.OAuth,
            command.DefaultTimeoutSeconds ?? tool.DefaultTimeoutSeconds,
            command.ResponseMaxCharacters ?? tool.ResponseMaxCharacters,
            keepCredentialWhenUrlChanges: command.CredentialOnUrlChange == UrlChangeCredentialPolicy.Keep);

        if (credentialInformed)
        {
            tool.SetEncryptedCredential(credentialCipher.Encrypt(command.Credential!));
        }

        if (tool.AuthType != OutboundAuthType.None && tool.EncryptedCredential is null)
        {
            return new UpdateHttpToolResult(UpdateHttpToolOutcome.CredentialMissing, CredentialClearReason: clearReason);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // A credencial salva passou a valer num destino para o qual não foi informada (só o Admin chega
        // aqui, D4): quem e de qual origem para qual. Nunca caminho, query nem credencial.
        if (clearReason == CredentialClearReason.UrlChangedKept && !credentialInformed)
        {
            if (tool.AuthType == OutboundAuthType.OAuthClientCredentials)
            {
                LogOAuthTargetChangedSecretKept(logger, tool.Id, command.ActorUserId, DescribeOAuthChanges(previousBaseUrl, previousTokenUrl, previousClientId, tool));
            }
            else
            {
                LogBaseUrlChangedCredentialKept(logger, tool.Id, command.ActorUserId, OriginOf(previousBaseUrl), OriginOf(tool.BaseUrl));
            }
        }

        return new UpdateHttpToolResult(UpdateHttpToolOutcome.Updated, HttpToolResponse.FromEntity(tool));
    }

    private static string OriginOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : "(URL fora do formato)";

    private static string DescribeOAuthChanges(string previousBaseUrl, string? previousTokenUrl, string? previousClientId, HttpTool current)
    {
        var changes = new List<string>();
        if (OutboundCredentialBinding.Differs(previousBaseUrl, current.BaseUrl))
        {
            changes.Add($"URL base de {OriginOf(previousBaseUrl)} para {OriginOf(current.BaseUrl)}");
        }

        if (OutboundCredentialBinding.Differs(previousTokenUrl, current.OAuthTokenUrl))
        {
            changes.Add($"URL de token de {OriginOf(previousTokenUrl)} para {OriginOf(current.OAuthTokenUrl)}");
        }

        if (OutboundCredentialBinding.Differs(previousClientId, current.OAuthClientId))
        {
            changes.Add($"client id de {previousClientId} para {current.OAuthClientId}");
        }

        return string.Join("; ", changes);
    }

    [LoggerMessage(
        EventId = 3300,
        EventName = "HttpToolBaseUrlChangedCredentialKept",
        Level = LogLevel.Information,
        Message = "Ferramenta {HttpToolId}: a URL base mudou de {PreviousOrigin} para {NewOrigin} e a credencial salva foi mantida, pelo Admin {UserId}.")]
    private static partial void LogBaseUrlChangedCredentialKept(ILogger logger, Guid httpToolId, Guid? userId, string previousOrigin, string newOrigin);

    [LoggerMessage(
        EventId = 3301,
        EventName = "HttpToolOAuthTargetChangedSecretKept",
        Level = LogLevel.Information,
        Message = "Ferramenta {HttpToolId}: o client secret salvo foi mantido com a troca de {Changes}, pelo Admin {UserId}.")]
    private static partial void LogOAuthTargetChangedSecretKept(ILogger logger, Guid httpToolId, Guid? userId, string changes);
}

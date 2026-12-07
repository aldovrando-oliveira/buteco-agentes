using Buteco.Api.HttpTools.Responses;
using Buteco.Api.OutboundAuth;
using Mediator;

namespace Buteco.Api.HttpTools.Commands.UpdateHttpTool;

/// <param name="CallerIsAdmin">Pelo papel gravado (<c>CurrentUser.FindAdminAsync</c>), decidido pelo endpoint (D3).</param>
/// <param name="CredentialOnUrlChange">A política da #324, decidida pelo endpoint (<c>UrlChangeCredentialPolicyResolver</c>).</param>
/// <param name="AdminUserId">O id do Admin pelo papel gravado, ou nulo; usado no log dos valores secretos mantidos (change operacoes-de-ferramenta, D6).</param>
/// <param name="DefaultTimeoutSeconds">Nulo: mantém o gravado.</param>
/// <param name="ResponseMaxCharacters">Nulo: mantém o gravado.</param>
public sealed record UpdateHttpToolCommand(
    Guid Id,
    string Name,
    string Description,
    string BaseUrl,
    OutboundAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    OAuthClientCredentialsSettings? OAuth,
    int? DefaultTimeoutSeconds,
    int? ResponseMaxCharacters,
    bool CallerIsAdmin,
    UrlChangeCredentialPolicy CredentialOnUrlChange,
    Guid? ActorUserId,
    Guid? AdminUserId = null) : ICommand<UpdateHttpToolResult>;

public enum UpdateHttpToolOutcome
{
    Updated,
    NotFound,
    DestinationChangeForbidden,
    CredentialMissing,
}

/// <summary>O resultado neutro do handler, sem tipos de <c>HttpResults</c>.</summary>
/// <param name="CredentialClearReason">Com <see cref="UpdateHttpToolOutcome.CredentialMissing"/>: por que a credencial salva não serve.</param>
public sealed record UpdateHttpToolResult(UpdateHttpToolOutcome Outcome, HttpToolResponse? Tool = null, CredentialClearReason CredentialClearReason = CredentialClearReason.None);

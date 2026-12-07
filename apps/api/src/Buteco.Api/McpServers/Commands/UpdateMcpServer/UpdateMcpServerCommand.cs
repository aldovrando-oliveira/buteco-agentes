using Buteco.Api.McpServers.Entities;
using Buteco.Api.OutboundAuth;
using Mediator;

namespace Buteco.Api.McpServers.Commands.UpdateMcpServer;

/// <param name="CredentialOnUrlChange">Decidido pelo endpoint (change mcp-url-credencial-por-papel, D1).</param>
/// <param name="OAuth">A configuração do tipo OAuthClientCredentials, validada; nula nos outros tipos.</param>
/// <param name="ActorUserId">O usuário que chama, quando a política é <see cref="UrlChangeCredentialPolicy.Keep"/>; vai à linha de log (D6).</param>
public sealed record UpdateMcpServerCommand(
    Guid Id,
    string Name,
    string Description,
    string Url,
    OutboundAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    UrlChangeCredentialPolicy CredentialOnUrlChange = UrlChangeCredentialPolicy.Require,
    Guid? ActorUserId = null,
    OAuthClientCredentialsSettings? OAuth = null) : ICommand<UpdateMcpServerResult>;

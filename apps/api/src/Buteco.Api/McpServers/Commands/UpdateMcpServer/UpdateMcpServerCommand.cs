using Buteco.Api.McpServers.Entities;
using Mediator;

namespace Buteco.Api.McpServers.Commands.UpdateMcpServer;

/// <param name="CredentialOnUrlChange">Decidido pelo endpoint (change mcp-url-credencial-por-papel, D1).</param>
/// <param name="ActorUserId">O usuário que chama, quando a política é <see cref="UrlChangeCredentialPolicy.Keep"/>; vai à linha de log (D6).</param>
public sealed record UpdateMcpServerCommand(
    Guid Id,
    string Name,
    string Description,
    string Url,
    McpServerAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    UrlChangeCredentialPolicy CredentialOnUrlChange = UrlChangeCredentialPolicy.Require,
    Guid? ActorUserId = null) : ICommand<UpdateMcpServerResult>;

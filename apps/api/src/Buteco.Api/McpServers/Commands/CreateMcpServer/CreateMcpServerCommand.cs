using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.OutboundAuth;
using Mediator;

namespace Buteco.Api.McpServers.Commands.CreateMcpServer;

public sealed record CreateMcpServerCommand(
    string Name,
    string Description,
    string Url,
    OutboundAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    OAuthClientCredentialsSettings? OAuth = null) : ICommand<McpServerResponse>;

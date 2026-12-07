using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.OutboundAuth;
using Mediator;

namespace Buteco.Api.McpServers.Commands.TestUnsavedMcpServerConnection;

public sealed record TestUnsavedMcpServerConnectionCommand(
    string Url,
    OutboundAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    OAuthClientCredentialsSettings? OAuth = null) : ICommand<McpConnectionTestResult>;

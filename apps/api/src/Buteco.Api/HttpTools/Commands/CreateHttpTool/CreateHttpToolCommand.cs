using Buteco.Api.HttpTools.Responses;
using Buteco.Api.OutboundAuth;
using Mediator;

namespace Buteco.Api.HttpTools.Commands.CreateHttpTool;

public sealed record CreateHttpToolCommand(
    string Name,
    string Description,
    string BaseUrl,
    OutboundAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    OAuthClientCredentialsSettings? OAuth,
    int DefaultTimeoutSeconds,
    int ResponseMaxCharacters) : ICommand<HttpToolResponse>;

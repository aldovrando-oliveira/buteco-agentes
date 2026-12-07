using System.Text.Json.Serialization;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.HttpTools.Responses;

/// <summary>
/// A Ferramenta como a API a devolve. Nunca inclui a credencial nem o client secret, em claro ou
/// cifrados (convenção 3; spec http-tool-catalog).
/// </summary>
public sealed record HttpToolResponse(
    Guid Id,
    string Name,
    string Description,
    string BaseUrl,
    OutboundAuthType AuthType,
    string? AuthHeaderName,
    [property: JsonPropertyName("oauthTokenUrl")] string? OAuthTokenUrl,
    [property: JsonPropertyName("oauthClientId")] string? OAuthClientId,
    [property: JsonPropertyName("oauthScope")] string? OAuthScope,
    [property: JsonPropertyName("oauthClientAuthMethod")] OAuthClientAuthMethod? OAuthClientAuthMethod,
    [property: JsonPropertyName("oauthAudience")] string? OAuthAudience,
    [property: JsonPropertyName("oauthSendResource")] bool? OAuthSendResource,
    int DefaultTimeoutSeconds,
    int ResponseMaxCharacters,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static HttpToolResponse FromEntity(HttpTool tool) => new(
        tool.Id,
        tool.Name,
        tool.Description,
        tool.BaseUrl,
        tool.AuthType,
        tool.AuthHeaderName,
        tool.OAuthTokenUrl,
        tool.OAuthClientId,
        tool.OAuthScope,
        tool.OAuthClientAuthMethod,
        tool.OAuthAudience,
        tool.OAuthSendResource,
        tool.DefaultTimeoutSeconds,
        tool.ResponseMaxCharacters,
        tool.IsActive,
        tool.CreatedAt,
        tool.UpdatedAt);
}

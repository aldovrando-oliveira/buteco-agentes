using System.Text.Json;
using System.Text.Json.Serialization;

namespace Buteco.Api.HttpTools.Requests;

// Os nomes de fio dos campos OAuth são fixados, como no MCP: a política camelCase geraria
// "oAuthTokenUrl". O envio do resource e os dois limites chegam como JsonElement para um valor de
// outro tipo virar 400 no campo, e não um 400 genérico de leitura do corpo.

public sealed record CreateHttpToolRequest(
    string? Name,
    string? Description,
    string? BaseUrl,
    string? AuthType,
    string? Credential,
    string? AuthHeaderName = null,
    [property: JsonPropertyName("oauthTokenUrl")] string? OAuthTokenUrl = null,
    [property: JsonPropertyName("oauthClientId")] string? OAuthClientId = null,
    [property: JsonPropertyName("oauthScope")] string? OAuthScope = null,
    [property: JsonPropertyName("oauthClientAuthMethod")] string? OAuthClientAuthMethod = null,
    [property: JsonPropertyName("oauthAudience")] string? OAuthAudience = null,
    [property: JsonPropertyName("oauthSendResource")] JsonElement? OAuthSendResource = null,
    JsonElement? DefaultTimeoutSeconds = null,
    JsonElement? ResponseMaxCharacters = null);

public sealed record UpdateHttpToolRequest(
    string? Name,
    string? Description,
    string? BaseUrl,
    string? AuthType,
    string? Credential,
    string? AuthHeaderName = null,
    [property: JsonPropertyName("oauthTokenUrl")] string? OAuthTokenUrl = null,
    [property: JsonPropertyName("oauthClientId")] string? OAuthClientId = null,
    [property: JsonPropertyName("oauthScope")] string? OAuthScope = null,
    [property: JsonPropertyName("oauthClientAuthMethod")] string? OAuthClientAuthMethod = null,
    [property: JsonPropertyName("oauthAudience")] string? OAuthAudience = null,
    [property: JsonPropertyName("oauthSendResource")] JsonElement? OAuthSendResource = null,
    JsonElement? DefaultTimeoutSeconds = null,
    JsonElement? ResponseMaxCharacters = null);

/// <summary>O teste de token de uma configuração não salva: só OAuth, com o client secret em <c>credential</c>.</summary>
public sealed record TestHttpToolTokenRequest(
    string? BaseUrl,
    string? AuthType,
    string? Credential,
    [property: JsonPropertyName("oauthTokenUrl")] string? OAuthTokenUrl = null,
    [property: JsonPropertyName("oauthClientId")] string? OAuthClientId = null,
    [property: JsonPropertyName("oauthScope")] string? OAuthScope = null,
    [property: JsonPropertyName("oauthClientAuthMethod")] string? OAuthClientAuthMethod = null,
    [property: JsonPropertyName("oauthAudience")] string? OAuthAudience = null,
    [property: JsonPropertyName("oauthSendResource")] JsonElement? OAuthSendResource = null);

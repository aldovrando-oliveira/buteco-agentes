using System.Text.Json;
using System.Text.Json.Serialization;
namespace Buteco.Api.McpServers.Requests;

public record UpdateMcpServerRequest(
    string? Name,
    string? Description,
    string? Url,
    string? AuthType,
    string? Credential,
    string? AuthHeaderName = null,
    // Configuração do tipo OAuthClientCredentials (change mcp-autenticacao-oauth-client-credentials,
    // D1): o nome de fio é fixado, porque a política camelCase geraria "oAuthTokenUrl". O envio do
    // resource chega como JsonElement para um valor não booleano virar 400 no campo, e não um 400
    // genérico de leitura do corpo (D7).
    [property: JsonPropertyName("oauthTokenUrl")] string? OAuthTokenUrl = null,
    [property: JsonPropertyName("oauthClientId")] string? OAuthClientId = null,
    [property: JsonPropertyName("oauthScope")] string? OAuthScope = null,
    [property: JsonPropertyName("oauthClientAuthMethod")] string? OAuthClientAuthMethod = null,
    [property: JsonPropertyName("oauthAudience")] string? OAuthAudience = null,
    [property: JsonPropertyName("oauthSendResource")] JsonElement? OAuthSendResource = null);

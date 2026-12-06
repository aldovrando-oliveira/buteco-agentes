using System.Text.Json.Serialization;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.McpServers.Responses;

/// <summary>
/// Nunca inclui a credencial (nem em texto claro, nem criptografada) — ver
/// Requirement de cadastro/consulta/listagem em specs/mcp-server-catalog.
/// </summary>
public sealed record McpServerResponse(
    Guid Id,
    string Name,
    string Description,
    string Url,
    OutboundAuthType AuthType,
    // Nome do header do tipo CustomHeader, nulo nos demais. É configuração e
    // volta em claro (D2 da change mcp-autenticacao-header-customizado); a
    // credencial continua fora desta resposta.
    string? AuthHeaderName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    // Configuração do tipo OAuthClientCredentials, em claro e nula nos demais tipos; o secret
    // nunca volta (change mcp-autenticacao-oauth-client-credentials, D1 e D4).
    [property: JsonPropertyName("oauthTokenUrl")] string? OAuthTokenUrl = null,
    [property: JsonPropertyName("oauthClientId")] string? OAuthClientId = null,
    [property: JsonPropertyName("oauthScope")] string? OAuthScope = null,
    [property: JsonPropertyName("oauthClientAuthMethod")] OAuthClientAuthMethod? OAuthClientAuthMethod = null,
    [property: JsonPropertyName("oauthAudience")] string? OAuthAudience = null,
    [property: JsonPropertyName("oauthSendResource")] bool? OAuthSendResource = null)
{
    public static McpServerResponse FromEntity(McpServer mcpServer) => new(
        mcpServer.Id,
        mcpServer.Name,
        mcpServer.Description,
        mcpServer.Url,
        mcpServer.AuthType,
        mcpServer.AuthHeaderName,
        mcpServer.IsActive,
        mcpServer.CreatedAt,
        mcpServer.UpdatedAt,
        mcpServer.OAuthTokenUrl,
        mcpServer.OAuthClientId,
        mcpServer.OAuthScope,
        mcpServer.OAuthClientAuthMethod,
        mcpServer.OAuthAudience,
        mcpServer.OAuthSendResource);
}

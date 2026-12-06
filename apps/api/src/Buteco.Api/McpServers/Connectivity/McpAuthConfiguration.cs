using Buteco.Api.McpServers.Entities;

namespace Buteco.Api.McpServers.Connectivity;

/// <summary>
/// O que o tester precisa para autenticar a conexão, num valor só, para a assinatura não crescer a
/// cada tipo (change mcp-autenticacao-oauth-client-credentials, D5). <see cref="Credential"/> é a
/// credencial em claro (o client_secret no tipo OAuth); os campos OAuth ficam nulos nos outros tipos.
/// </summary>
public sealed record McpAuthConfiguration(
    McpServerAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    string? OAuthTokenUrl = null,
    string? OAuthClientId = null,
    string? OAuthScope = null,
    McpOAuthClientAuthMethod? OAuthClientAuthMethod = null,
    string? OAuthAudience = null,
    bool? OAuthSendResource = null,
    Guid? McpServerId = null)
{
    public static McpAuthConfiguration From(McpServerAuthType authType, string? credential, string? authHeaderName, McpOAuthSettings? oauth) =>
        new(authType, credential, authHeaderName, oauth?.TokenUrl, oauth?.ClientId, oauth?.Scope, oauth?.ClientAuthMethod, oauth?.Audience, oauth?.SendResource);

    // O id só existe na linha salva: é o que o evento McpServerSavedCredentialRejected registra
    // (change mcp-credencial-valor-validado, D3 e D10). Nulo no teste não salvo.
    public static McpAuthConfiguration FromSaved(McpServer server, string? credential) =>
        new(server.AuthType, credential, server.AuthHeaderName, server.OAuthTokenUrl, server.OAuthClientId, server.OAuthScope,
            server.OAuthClientAuthMethod, server.OAuthAudience, server.OAuthSendResource, server.Id);
}

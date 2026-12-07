using Buteco.Api.McpServers.Entities;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.McpServers.Connectivity;

/// <summary>
/// A configuração de autenticação de um servidor MCP salvo (change autenticacao-de-saida-compartilhada,
/// D6): o record neutro não recebe a entidade, então a montagem a partir da linha fica no MCP.
/// </summary>
public static class McpServerAuth
{
    // O id só existe na linha salva: é o que o evento McpServerSavedCredentialRejected registra
    // (change mcp-credencial-valor-validado, D3 e D10). Nulo no teste não salvo.
    public static OutboundAuthConfiguration FromSaved(McpServer server, string? credential) =>
        new(server.AuthType, credential, server.AuthHeaderName, server.OAuthTokenUrl, server.OAuthClientId, server.OAuthScope,
            server.OAuthClientAuthMethod, server.OAuthAudience, server.OAuthSendResource, server.Id);
}

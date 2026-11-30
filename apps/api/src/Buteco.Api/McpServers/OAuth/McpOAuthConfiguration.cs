using Buteco.Api.McpServers.Entities;

namespace Buteco.Api.McpServers.OAuth;

/// <summary>A configuração do pedido de token de um servidor (change mcp-autenticacao-oauth-client-credentials, D3).</summary>
public sealed record McpOAuthConfiguration(
    string McpServerUrl,
    string TokenUrl,
    string ClientId,
    string? Scope,
    McpOAuthClientAuthMethod ClientAuthMethod,
    string? Audience,
    bool SendResource);

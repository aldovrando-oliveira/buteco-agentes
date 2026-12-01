using Buteco.Api.McpServers.Connectivity;

namespace Buteco.Api.McpServers.OAuth;

/// <summary>
/// O resultado do pedido de token: o token, ou a falha já classificada num dos motivos do D12 da
/// change mcp-autenticacao-oauth-client-credentials, com a mensagem pronta (sem secret, sem
/// <c>error_description</c>, sem endereço resolvido).
/// </summary>
public sealed record McpOAuthTokenResult(string? AccessToken, int? ExpiresInSeconds, McpConnectionTestFailureReason? FailureReason, string? Message)
{
    public bool Succeeded => AccessToken is not null;

    public static McpOAuthTokenResult Token(string accessToken, int? expiresInSeconds) => new(accessToken, expiresInSeconds, null, null);

    public static McpOAuthTokenResult Failed(McpConnectionTestFailureReason reason, string message) => new(null, null, reason, message);
}

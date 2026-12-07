namespace Buteco.Api.OutboundAuth;

/// <summary>
/// A configuração OAuth informada no cadastro ou na edição, já validada (change
/// mcp-autenticacao-oauth-client-credentials, D3, D4 e D7). Os defaults do método e do envio do
/// resource já vêm aplicados.
/// </summary>
public sealed record OAuthClientCredentialsSettings(
    string TokenUrl,
    string ClientId,
    string? Scope,
    OAuthClientAuthMethod ClientAuthMethod,
    string? Audience,
    bool SendResource);

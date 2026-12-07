namespace Buteco.Api.OutboundAuth;

/// <summary>
/// O que o tester precisa para autenticar a conexão, num valor só, para a assinatura não crescer a
/// cada tipo (change mcp-autenticacao-oauth-client-credentials, D5). <see cref="Credential"/> é a
/// credencial em claro (o client_secret no tipo OAuth); os campos OAuth ficam nulos nos outros tipos.
/// Neutra quanto ao cadastro (change autenticacao-de-saida-compartilhada, D6): quem monta a partir de
/// uma linha salva é o código do cadastro.
/// </summary>
public sealed record OutboundAuthConfiguration(
    OutboundAuthType AuthType,
    string? Credential,
    string? AuthHeaderName,
    string? OAuthTokenUrl = null,
    string? OAuthClientId = null,
    string? OAuthScope = null,
    OAuthClientAuthMethod? OAuthClientAuthMethod = null,
    string? OAuthAudience = null,
    bool? OAuthSendResource = null,
    Guid? TargetId = null)
{
    public static OutboundAuthConfiguration From(OutboundAuthType authType, string? credential, string? authHeaderName, OAuthClientCredentialsSettings? oauth) =>
        new(authType, credential, authHeaderName, oauth?.TokenUrl, oauth?.ClientId, oauth?.Scope, oauth?.ClientAuthMethod, oauth?.Audience, oauth?.SendResource);
}

using Buteco.Api.OutboundAuth;

namespace Buteco.Api.HttpTools.Entities;

/// <summary>
/// Uma Ferramenta: uma API REST cadastrada para virar funções dos agentes (#340; change
/// catalogo-de-ferramentas, D1). Na tela, "Ferramenta". Mesmo molde do <c>McpServer</c> para a
/// autenticação e a credencial (as regras de <c>OutboundAuth/</c>), mais os dois limites da chamada.
/// Só se desativa: é catálogo referenciado (D6).
/// </summary>
public class HttpTool
{
    public const int DefaultTimeoutSecondsDefault = 15;
    public const int ResponseMaxCharactersDefault = 8000;

    public Guid Id { get; private set; }

    public string Name { get; private set; } = null!;

    // Só para o operador: nunca chega ao modelo (o que o modelo vê é da operação, #343/#345).
    public string Description { get; private set; } = null!;

    public string BaseUrl { get; private set; } = null!;

    public OutboundAuthType AuthType { get; private set; }

    // Já cifrada (IHttpToolCredentialCipher); nula com AuthType None.
    public string? EncryptedCredential { get; private set; }

    public string? AuthHeaderName { get; private set; }

    public string? OAuthTokenUrl { get; private set; }

    public string? OAuthClientId { get; private set; }

    public string? OAuthScope { get; private set; }

    public OAuthClientAuthMethod? OAuthClientAuthMethod { get; private set; }

    public string? OAuthAudience { get; private set; }

    // Sempre gravado no tipo OAuth (D10): a linha da Ferramenta nunca tem nulo aqui nesse tipo.
    public bool? OAuthSendResource { get; private set; }

    public int DefaultTimeoutSeconds { get; private set; }

    public int ResponseMaxCharacters { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private HttpTool()
    {
    }

    public HttpTool(string name, string description, string baseUrl, OutboundAuthType authType, string? encryptedCredential, string? authHeaderName, OAuthClientCredentialsSettings? oauth, int defaultTimeoutSeconds, int responseMaxCharacters)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        BaseUrl = baseUrl;
        AuthType = authType;
        EncryptedCredential = authType == OutboundAuthType.None ? null : encryptedCredential;
        AuthHeaderName = authType == OutboundAuthType.CustomHeader ? authHeaderName : null;
        ApplyOAuth(authType, oauth);
        DefaultTimeoutSeconds = defaultTimeoutSeconds;
        ResponseMaxCharacters = responseMaxCharacters;
        IsActive = true;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    // A credencial gravada está presa ao tipo e ao destino (URL base; no OAuth também a URL de token
    // e o client id): a regra é OutboundCredentialBinding.Decide, a mesma do McpServer (D4). Quem pode
    // trocar o destino é decisão anterior, do endpoint (D3). A entidade só aplica.
    public CredentialClearReason UpdateDetails(string name, string description, string baseUrl, OutboundAuthType authType, string? authHeaderName, OAuthClientCredentialsSettings? oauth, int defaultTimeoutSeconds, int responseMaxCharacters, bool keepCredentialWhenUrlChanges)
    {
        var decision = OutboundCredentialBinding.Decide(
            new CredentialDestination(AuthType, BaseUrl, OAuthTokenUrl, OAuthClientId),
            new CredentialDestination(authType, baseUrl, oauth?.TokenUrl, oauth?.ClientId),
            keepCredentialWhenUrlChanges);

        Name = name;
        Description = description;
        BaseUrl = baseUrl;
        AuthType = authType;
        AuthHeaderName = authType == OutboundAuthType.CustomHeader ? authHeaderName : null;
        ApplyOAuth(authType, oauth);
        DefaultTimeoutSeconds = defaultTimeoutSeconds;
        ResponseMaxCharacters = responseMaxCharacters;
        UpdatedAt = DateTimeOffset.UtcNow;

        if (decision.ClearsCredential)
        {
            EncryptedCredential = null;
        }

        return decision.Reason;
    }

    private void ApplyOAuth(OutboundAuthType authType, OAuthClientCredentialsSettings? oauth)
    {
        var isOAuth = authType == OutboundAuthType.OAuthClientCredentials && oauth is not null;
        OAuthTokenUrl = isOAuth ? oauth!.TokenUrl : null;
        OAuthClientId = isOAuth ? oauth!.ClientId : null;
        OAuthScope = isOAuth ? oauth!.Scope : null;
        OAuthClientAuthMethod = isOAuth ? oauth!.ClientAuthMethod : null;
        OAuthAudience = isOAuth ? oauth!.Audience : null;
        OAuthSendResource = isOAuth ? oauth!.SendResource : null;
    }

    public void SetEncryptedCredential(string encryptedCredential)
    {
        EncryptedCredential = encryptedCredential;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Activate()
    {
        IsActive = true;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

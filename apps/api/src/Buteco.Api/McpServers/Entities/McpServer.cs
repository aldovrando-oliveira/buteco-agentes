using Buteco.Api.OutboundAuth;

namespace Buteco.Api.McpServers.Entities;

public class McpServer
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    public string Url { get; private set; } = null!;

    public OutboundAuthType AuthType { get; private set; }

    // Já criptografada (ver IMcpCredentialCipher) — a entidade nunca vê o
    // valor em texto claro. Nula quando AuthType == None.
    public string? EncryptedCredential { get; private set; }

    // Nome do header em que a credencial vai quando AuthType == CustomHeader.
    // Configuração, não segredo: fica em claro e volta na resposta (D2 da change
    // mcp-autenticacao-header-customizado). Nulo em qualquer outro tipo.
    public string? AuthHeaderName { get; private set; }

    // Configuração do tipo OAuthClientCredentials (change
    // mcp-autenticacao-oauth-client-credentials, D3 e D4): em claro, devolvida na resposta, e
    // nula em qualquer outro tipo. O client_secret vai em EncryptedCredential, como os outros
    // tipos. No tipo OAuth, o método e o envio do resource são sempre gravados.
    public string? OAuthTokenUrl { get; private set; }

    public string? OAuthClientId { get; private set; }

    public string? OAuthScope { get; private set; }

    public OAuthClientAuthMethod? OAuthClientAuthMethod { get; private set; }

    public string? OAuthAudience { get; private set; }

    public bool? OAuthSendResource { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private McpServer()
    {
    }

    public McpServer(string name, string description, string url, OutboundAuthType authType, string? encryptedCredential, string? authHeaderName = null, OAuthClientCredentialsSettings? oauth = null)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        Url = url;
        AuthType = authType;
        EncryptedCredential = authType == OutboundAuthType.None ? null : encryptedCredential;
        AuthHeaderName = authType == OutboundAuthType.CustomHeader ? authHeaderName : null;
        ApplyOAuth(authType, oauth);
        IsActive = true;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    // Não recebe a credencial aqui — ver SetEncryptedCredential.
    //
    // A credencial persistida está vinculada ao tipo e ao destino para os quais foi informada; a
    // regra é OutboundCredentialBinding.Decide (change autenticacao-de-saida-compartilhada, D4), e
    // esta entidade aplica a decisão. Quem produz o 400 é o handler, não este método: com a
    // credencial limpa e nenhuma nova informada, a checagem "AuthType != None && sem credencial" de
    // UpdateMcpServerCommandHandler devolve CredentialMissing ANTES do SaveChanges, e o registro
    // persistido fica intacto. Devolve o motivo da limpeza, para o handler escolher a mensagem do
    // 400. A entidade recebe a decisão do papel (keepCredentialWhenUrlChanges), não o papel.
    public CredentialClearReason UpdateDetails(string name, string description, string url, OutboundAuthType authType, string? authHeaderName, bool keepCredentialWhenUrlChanges = false, OAuthClientCredentialsSettings? oauth = null)
    {
        var decision = OutboundCredentialBinding.Decide(
            new CredentialDestination(AuthType, Url, OAuthTokenUrl, OAuthClientId),
            new CredentialDestination(authType, url, oauth?.TokenUrl, oauth?.ClientId),
            keepCredentialWhenUrlChanges);

        Name = name;
        Description = description;
        Url = url;
        AuthType = authType;
        AuthHeaderName = authType == OutboundAuthType.CustomHeader ? authHeaderName : null;
        ApplyOAuth(authType, oauth);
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

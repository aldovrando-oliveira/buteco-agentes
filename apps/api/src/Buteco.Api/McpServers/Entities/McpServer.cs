using Buteco.OutboundDestinations;

namespace Buteco.Api.McpServers.Entities;

public class McpServer
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    public string Url { get; private set; } = null!;

    public McpServerAuthType AuthType { get; private set; }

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

    public McpOAuthClientAuthMethod? OAuthClientAuthMethod { get; private set; }

    public string? OAuthAudience { get; private set; }

    public bool? OAuthSendResource { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private McpServer()
    {
    }

    public McpServer(string name, string description, string url, McpServerAuthType authType, string? encryptedCredential, string? authHeaderName = null, McpOAuthSettings? oauth = null)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        Url = url;
        AuthType = authType;
        EncryptedCredential = authType == McpServerAuthType.None ? null : encryptedCredential;
        AuthHeaderName = authType == McpServerAuthType.CustomHeader ? authHeaderName : null;
        ApplyOAuth(authType, oauth);
        IsActive = true;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    // Não recebe a credencial aqui — ver SetEncryptedCredential.
    //
    // A credencial persistida está VINCULADA AO TIPO para o qual foi informada
    // (D4 da change mcp-autenticacao-header-customizado), e por isso é limpa
    // sempre que o AuthType MUDA — não só quando ele vai para None. Isso estende
    // a Decision 6 da change backend-mcp-catalogo-vinculo, que limpava só na
    // transição para None (segredo cifrado sem uso possível). O motivo da
    // extensão: um token digitado para Authorization: Bearer, mandado cru em
    // X-API-TOKEN (ou o inverso), falharia como "credencial rejeitada" sem
    // pista de que o valor era do tipo anterior.
    //
    // Quem produz o 400 é o handler, não este método: com a credencial limpa e
    // nenhuma nova informada, a checagem "AuthType != None && sem credencial"
    // de UpdateMcpServerCommandHandler devolve CredentialMissing ANTES do
    // SaveChanges, e o registro persistido fica intacto.
    //
    // A credencial também está vinculada à URL para a qual foi informada (change
    // mcp-edicao-servidor-url, D1 a D3; #316): com o tipo mantido, qualquer
    // mudança da URL limpa a credencial, e o mesmo "AuthType != None e sem
    // credencial" do handler devolve o 400 antes do SaveChanges. O caminho também
    // identifica o destino; a credencial salva não é reaproveitada quando a URL
    // muda. A comparação é de texto, sem normalização, só sem os espaços das
    // pontas (UrlChanged), e a tela faz a mesma (apps/frontend, utils/urlChanged.ts).
    //
    // Devolve o motivo da limpeza, para o handler escolher a mensagem do 400. A
    // troca de tipo tem precedência sobre a da URL: ela já exige a credencial, e é
    // a causa mais forte.
    //
    // A exceção por papel (change mcp-url-credencial-por-papel, D1; #324): com
    // keepCredentialWhenUrlChanges, a URL mudada com o tipo mantido mantém a
    // credencial (UrlChangedKept). A entidade recebe a decisão, não o papel: quem a
    // toma é o endpoint, pelo papel gravado. A troca de tipo e a ida para None não a
    // leem, para nenhum papel.
    //
    // No tipo OAuthClientCredentials mantido, a mesma regra vale para os três campos que
    // mudam o destino do secret ou do token obtido com ele: a Url do servidor, a URL de token
    // e o client id (change mcp-autenticacao-oauth-client-credentials, D6 e D-1), pela mesma
    // comparação (Differs). Escopo, audiência, envio do resource e método não entram.
    public CredentialClearReason UpdateDetails(string name, string description, string url, McpServerAuthType authType, string? authHeaderName, bool keepCredentialWhenUrlChanges = false, McpOAuthSettings? oauth = null)
    {
        var authTypeChanged = authType != AuthType;
        var urlChanged = UrlChanged(Url, url);
        if (!authTypeChanged && authType == McpServerAuthType.OAuthClientCredentials)
        {
            urlChanged = urlChanged || Differs(OAuthTokenUrl, oauth?.TokenUrl) || Differs(OAuthClientId, oauth?.ClientId);
        }

        Name = name;
        Description = description;
        Url = url;
        AuthType = authType;
        AuthHeaderName = authType == McpServerAuthType.CustomHeader ? authHeaderName : null;
        ApplyOAuth(authType, oauth);
        UpdatedAt = DateTimeOffset.UtcNow;

        if (authTypeChanged || authType == McpServerAuthType.None)
        {
            EncryptedCredential = null;
            return authTypeChanged ? CredentialClearReason.TypeChanged : CredentialClearReason.None;
        }

        if (urlChanged)
        {
            if (keepCredentialWhenUrlChanges)
            {
                return CredentialClearReason.UrlChangedKept;
            }

            EncryptedCredential = null;
            return CredentialClearReason.UrlChanged;
        }

        return CredentialClearReason.None;
    }

    // A lista de espaços das pontas vive em libs/OutboundDestinations (McpUrlRules,
    // change mcp-destino-das-requisicoes, D15): a mesma da validação do formato, e uma só.
    // A Url chega aqui já aparada pelo endpoint; a comparação apara os dois lados de novo
    // porque a linha persistida pode ser anterior à regra. Trocar por Trim() sem argumento
    // reprova o caso U+0085 dos testes.
    private static bool UrlChanged(string persisted, string informed) => Differs(persisted, informed);

    /// <summary>
    /// A comparação do UrlChanged, para qualquer dos campos de destino: ordinal, depois de
    /// aparar as pontas pela lista da lib nos dois lados. Pública para o handler saber quais
    /// campos mudaram (D-1), sem uma segunda regra.
    /// </summary>
    public static bool Differs(string? persisted, string? informed) =>
        !string.Equals(McpUrlRules.TrimEdges(persisted), McpUrlRules.TrimEdges(informed), StringComparison.Ordinal);

    private void ApplyOAuth(McpServerAuthType authType, McpOAuthSettings? oauth)
    {
        var isOAuth = authType == McpServerAuthType.OAuthClientCredentials && oauth is not null;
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

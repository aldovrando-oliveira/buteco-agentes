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

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private McpServer()
    {
    }

    public McpServer(string name, string description, string url, McpServerAuthType authType, string? encryptedCredential, string? authHeaderName = null)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        Url = url;
        AuthType = authType;
        EncryptedCredential = authType == McpServerAuthType.None ? null : encryptedCredential;
        AuthHeaderName = authType == McpServerAuthType.CustomHeader ? authHeaderName : null;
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
    public CredentialClearReason UpdateDetails(string name, string description, string url, McpServerAuthType authType, string? authHeaderName)
    {
        var authTypeChanged = authType != AuthType;
        var urlChanged = UrlChanged(Url, url);

        Name = name;
        Description = description;
        Url = url;
        AuthType = authType;
        AuthHeaderName = authType == McpServerAuthType.CustomHeader ? authHeaderName : null;
        UpdatedAt = DateTimeOffset.UtcNow;

        if (authTypeChanged || authType == McpServerAuthType.None)
        {
            EncryptedCredential = null;
            return authTypeChanged ? CredentialClearReason.TypeChanged : CredentialClearReason.None;
        }

        if (urlChanged)
        {
            EncryptedCredential = null;
            return CredentialClearReason.UrlChanged;
        }

        return CredentialClearReason.None;
    }

    // Os caracteres que string.Trim() do .NET e String.prototype.trim() do
    // navegador removem EM COMUM (medido, V10 do design da change
    // mcp-edicao-servidor-url): U+0085 e U+FEFF ficam de fora porque os dois
    // discordam neles. A mesma lista está em apps/frontend
    // (features/mcp-servers/utils/urlChanged.ts), e a tabela de casos se repete
    // nos testes dos dois lados. Trocar por Trim() sem argumento reprova o caso
    // U+0085 dos testes.
    private static readonly char[] UrlTrimCharacters =
    [
        '\u0009', '\u000A', '\u000B', '\u000C', '\u000D', '\u0020', '\u00A0', '\u1680',
        '\u2000', '\u2001', '\u2002', '\u2003', '\u2004', '\u2005', '\u2006', '\u2007',
        '\u2008', '\u2009', '\u200A', '\u2028', '\u2029', '\u202F', '\u205F', '\u3000',
    ];

    private static bool UrlChanged(string persisted, string informed) =>
        !string.Equals(persisted.Trim(UrlTrimCharacters), informed.Trim(UrlTrimCharacters), StringComparison.Ordinal);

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

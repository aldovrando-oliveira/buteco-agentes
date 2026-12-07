namespace Buteco.Api.HttpTools.Security;

/// <summary>A chave da credencial das Ferramentas (change catalogo-de-ferramentas, D8): <c>HttpTools:CredentialEncryptionKey</c>.</summary>
public sealed class HttpToolCryptoOptions
{
    public const string SectionName = "HttpTools";

    public const string KeyName = "HttpTools:CredentialEncryptionKey";

    public string? CredentialEncryptionKey { get; set; }
}

namespace Buteco.Workers.HttpTools.Security;

/// <summary>A chave da credencial das Ferramentas: <c>HttpTools:CredentialEncryptionKey</c>, a mesma do apps/api.</summary>
public sealed class HttpToolCryptoOptions
{
    public const string SectionName = "HttpTools";

    public const string KeyName = "HttpTools:CredentialEncryptionKey";

    public string? CredentialEncryptionKey { get; set; }
}

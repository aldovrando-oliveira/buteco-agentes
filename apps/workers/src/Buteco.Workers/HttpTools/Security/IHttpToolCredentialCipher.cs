namespace Buteco.Workers.HttpTools.Security;

/// <summary>
/// A cifra da credencial e dos valores fixos secretos das Ferramentas, com a chave
/// <c>HttpTools:CredentialEncryptionKey</c> (change execucao-de-ferramentas, D1). O worker só decifra.
/// </summary>
public interface IHttpToolCredentialCipher
{
    string Decrypt(string stored);
}

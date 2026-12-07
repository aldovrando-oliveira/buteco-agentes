namespace Buteco.Api.HttpTools.Security;

/// <summary>
/// Cifra e decifra a credencial da Ferramenta (change catalogo-de-ferramentas, D8), com a chave
/// própria, pela convenção 3 (uma chave por domínio).
/// </summary>
public interface IHttpToolCredentialCipher
{
    string Encrypt(string plaintext);

    string Decrypt(string stored);
}

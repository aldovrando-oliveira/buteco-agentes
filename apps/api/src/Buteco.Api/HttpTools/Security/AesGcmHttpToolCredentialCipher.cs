using System.Security.Cryptography;
using Buteco.Api.Infrastructure;
using Microsoft.Extensions.Options;

namespace Buteco.Api.HttpTools.Security;

/// <summary>
/// AES-256-GCM pelo <see cref="AesGcmEnvelope"/> (change catalogo-de-ferramentas, D8): base64 de
/// <c>nonce (12 bytes) || ciphertext || tag (16 bytes)</c>, sem dado associado, texto em UTF-8. É o
/// formato que o cifrador de MCP do apps/workers já lê; a cópia do worker para a Ferramenta, com
/// esta chave, é da #345 (D10). O quarto cifrador do envelope no apps/api, cada um com a própria
/// chave e as próprias mensagens.
/// </summary>
public sealed class AesGcmHttpToolCredentialCipher : IHttpToolCredentialCipher
{
    public const string MissingKeyMessage =
        HttpToolCryptoOptions.KeyName + " não configurado. Gere uma chave AES-256 em base64 (ex.: `openssl rand -base64 32`), distinta das outras chaves, e configure via variável de ambiente/configuração — nunca no banco.";

    private readonly byte[] _key;

    public AesGcmHttpToolCredentialCipher(IOptions<HttpToolCryptoOptions> options)
    {
        _key = ParseKey(options.Value.CredentialEncryptionKey);
    }

    public static byte[] ParseKey(string? configuredKey) =>
        AesGcmEnvelope.ParseKey(HttpToolCryptoOptions.KeyName, configuredKey, MissingKeyMessage);

    public string Encrypt(string plaintext) =>
        Convert.ToBase64String(AesGcmEnvelope.Seal(_key, System.Text.Encoding.UTF8.GetBytes(plaintext)));

    public string Decrypt(string stored)
    {
        byte[] storedBytes;
        try
        {
            storedBytes = Convert.FromBase64String(stored);
        }
        catch (FormatException exception)
        {
            throw new CryptographicException("Valor persistido não é uma string base64 válida.", exception);
        }

        return System.Text.Encoding.UTF8.GetString(
            AesGcmEnvelope.Open(_key, storedBytes, "Valor persistido é curto demais para conter nonce, ciphertext e tag."));
    }
}

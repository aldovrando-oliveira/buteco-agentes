using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace Buteco.Workers.HttpTools.Security;

/// <summary>
/// AES-256-GCM no formato do <c>AesGcmEnvelope</c> do apps/api: base64 de
/// <c>nonce (12 bytes) || ciphertext || tag (16 bytes)</c>, sem dado associado, texto em UTF-8 (change
/// execucao-de-ferramentas, D1). Cópia do <c>AesGcmMcpCredentialCipher</c> do worker, com a chave e as
/// mensagens das Ferramentas (convenção 3: uma chave por domínio). Copiar em vez de extrair para lib: são
/// dois consumidores no worker com chaves e mensagens distintas (convenção 2), e o acordo de formato com o
/// apps/api é provado pelo teste cross-app (D13), não por código compartilhado.
/// </summary>
public sealed class AesGcmHttpToolCredentialCipher : IHttpToolCredentialCipher
{
    public const int KeySizeBytes = 32;

    private const int NonceSizeBytes = 12;
    private const int TagSizeBytes = 16;

    public const string MissingKeyMessage =
        HttpToolCryptoOptions.KeyName + " não configurado. Use a mesma chave AES-256 em base64 do apps/api (HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY), distinta das outras chaves, configurada via variável de ambiente/configuração — nunca no banco.";

    private readonly byte[] _key;

    public AesGcmHttpToolCredentialCipher(IOptions<HttpToolCryptoOptions> options)
    {
        _key = ParseKey(options.Value.CredentialEncryptionKey);
    }

    /// <summary>A chave decodificada, ou a exceção com a mensagem que nomeia a chave e nunca traz o valor.</summary>
    public static byte[] ParseKey(string? configuredKey)
    {
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            throw new InvalidOperationException(MissingKeyMessage);
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(configuredKey);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"{HttpToolCryptoOptions.KeyName} não é uma string base64 válida.");
        }

        if (key.Length != KeySizeBytes)
        {
            throw new InvalidOperationException(
                $"{HttpToolCryptoOptions.KeyName} deve decodificar para {KeySizeBytes} bytes (AES-256); decodificou para {key.Length} bytes.");
        }

        return key;
    }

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

        if (storedBytes.Length < NonceSizeBytes + TagSizeBytes)
        {
            throw new CryptographicException("Valor persistido é curto demais para conter nonce, ciphertext e tag.");
        }

        var nonce = storedBytes[..NonceSizeBytes];
        var tag = storedBytes[^TagSizeBytes..];
        var ciphertext = storedBytes[NonceSizeBytes..^TagSizeBytes];
        var plaintextBytes = new byte[ciphertext.Length];

        using var aesGcm = new AesGcm(_key, TagSizeBytes);
        aesGcm.Decrypt(nonce, ciphertext, tag, plaintextBytes);

        return System.Text.Encoding.UTF8.GetString(plaintextBytes);
    }
}

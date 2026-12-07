using Buteco.Api.Identity;
using Buteco.Api.McpServers.Security;
using Microsoft.Extensions.Options;

namespace Buteco.Api.HttpTools.Security;

/// <summary>
/// Convenção 8 (change catalogo-de-ferramentas, D8; R9 da #342): sem a chave da credencial das
/// Ferramentas, o erro só apareceria no primeiro cadastro. No boot, a chave precisa existir, ser
/// base64 de 32 bytes e ser diferente das outras chaves de cifra do apps/api (convenção 3, uma por
/// domínio). As mensagens nomeiam as chaves e nunca trazem valor.
/// </summary>
public static class HttpToolCredentialKeyStartupValidation
{
    public static void ValidateHttpToolCredentialKey(this IHost host)
    {
        var key = AesGcmHttpToolCredentialCipher.ParseKey(
            host.Services.GetRequiredService<IOptions<HttpToolCryptoOptions>>().Value.CredentialEncryptionKey);

        var identity = host.Services.GetRequiredService<IOptions<IdentityIssuerOptions>>().Value;
        var others = new (string Name, string? Value)[]
        {
            ("Mcp:CredentialEncryptionKey", host.Services.GetRequiredService<IOptions<McpCryptoOptions>>().Value.CredentialEncryptionKey),
            ("Identity:SigningKeyEncryptionKey", identity.SigningKeyEncryptionKey),
            ("Identity:TwoFactorEncryptionKey", identity.TwoFactorEncryptionKey),
        };

        foreach (var (name, value) in others)
        {
            if (TryDecodeBase64(value) is { } other && other.AsSpan().SequenceEqual(key))
            {
                throw new InvalidOperationException(
                    $"{HttpToolCryptoOptions.KeyName} é igual a {name}: as chaves precisam ser distintas, uma por domínio. " +
                    "Gere outra com `openssl rand -base64 32`.");
            }
        }
    }

    private static byte[]? TryDecodeBase64(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            return Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

using Buteco.Workers.Mcp.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Buteco.Workers.HttpTools.Security;

/// <summary>
/// Convenção 8 (change execucao-de-ferramentas, D2): sem a chave das Ferramentas, o erro só apareceria na
/// primeira execução de um agente com Ferramenta, e como Ferramenta fora do conjunto. No boot, a chave
/// precisa existir, ser base64 de 32 bytes e ser diferente de <c>Mcp:CredentialEncryptionKey</c> (o worker
/// não tem as chaves do emissor; convenção 3, uma por domínio). Nasce agora porque agora há consumidor
/// (convenção 25). As mensagens nomeiam as chaves e nunca trazem valor.
/// <para>
/// <b>O REGISTRO da chamada não é provado por nenhum teste:</b> os testes de apps/workers montam o host à
/// mão. Remover a linha do <c>Program.cs</c> deixa HttpToolRegistrationTests verde e a produção sem ela.
/// </para>
/// </summary>
public static class HttpToolCredentialKeyStartupValidation
{
    public static void ValidateHttpToolCredentialKey(this IHost host) =>
        Validate(
            host.Services.GetRequiredService<IOptions<HttpToolCryptoOptions>>().Value.CredentialEncryptionKey,
            host.Services.GetRequiredService<IOptions<McpCryptoOptions>>().Value.CredentialEncryptionKey);

    public static void Validate(string? httpToolKey, string? mcpKey)
    {
        var key = AesGcmHttpToolCredentialCipher.ParseKey(httpToolKey);
        if (TryDecodeBase64(mcpKey) is { } other && other.AsSpan().SequenceEqual(key))
        {
            throw new InvalidOperationException(
                $"{HttpToolCryptoOptions.KeyName} é igual a Mcp:CredentialEncryptionKey: as chaves precisam ser distintas, uma por domínio.");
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

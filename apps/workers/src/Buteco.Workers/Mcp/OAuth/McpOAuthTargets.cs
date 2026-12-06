using System.Security.Cryptography;
using System.Text;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.OutboundAuth;

namespace Buteco.Workers.Mcp.OAuth;

/// <summary>
/// O alvo do cache de token montado a partir de um servidor MCP (change
/// autenticacao-de-saida-compartilhada, D8).
/// </summary>
public static class McpOAuthTargets
{
    /// <summary>O catálogo dos servidores MCP na chave do cache.</summary>
    public const string Catalog = "McpServer";

    /// <summary>
    /// O alvo de um servidor, com a configuração já montada pelo resolvedor (aparada, com o
    /// <c>resource</c> ausente como <c>true</c>).
    /// </summary>
    public static OAuthTarget From(McpServer server, OAuthClientCredentialsConfiguration configuration) =>
        new(new OAuthTargetKey(Catalog, server.Id), configuration, Fingerprint(server));

    // A impressão da linha usada no pedido (change mcp-autenticacao-oauth-client-credentials, D9):
    // toda mudança da configuração ou do secret a troca. Sobre os campos CRUS da linha, e não sobre
    // a configuração aparada: editar só espaço nas pontas da URL de token, ou gravar true onde havia
    // null no resource, pede token novo (os testes de caracterização da change
    // autenticacao-de-saida-compartilhada, D10, descrevem isso).
    private static string Fingerprint(McpServer server)
    {
        var text = string.Join('\n',
            server.Url, server.OAuthTokenUrl, server.OAuthClientId, server.OAuthScope,
            server.OAuthClientAuthMethod?.ToString(), server.OAuthAudience, server.OAuthSendResource?.ToString(), server.EncryptedCredential);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}

using System.Security.Cryptography;
using System.Text;
using Buteco.Workers.HttpTools.Entities;
using Buteco.Workers.OutboundAuth;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// O alvo do cache de token de uma Ferramenta (change execucao-de-ferramentas, D7): chave
/// <c>(HttpTool, Id)</c>, separada da do MCP; o client de token próprio das Ferramentas; e a impressão sobre
/// tudo que muda o token (URL base, URL de token, client id, escopo, método, audiência, resource e a
/// credencial cifrada), no idioma do <c>McpOAuthTargets</c>.
/// </summary>
public static class HttpToolOAuthTargets
{
    public const string Catalog = "HttpTool";

    public static OAuthTarget From(HttpTool tool, OAuthClientCredentialsConfiguration configuration) =>
        new(new OAuthTargetKey(Catalog, tool.Id), configuration, Fingerprint(tool), HttpToolHttpClients.OAuthTokenClientName);

    private static string Fingerprint(HttpTool tool)
    {
        var text = string.Join('\n',
            tool.BaseUrl, tool.OAuthTokenUrl, tool.OAuthClientId, tool.OAuthScope,
            tool.OAuthClientAuthMethod?.ToString(), tool.OAuthAudience, tool.OAuthSendResource?.ToString(), tool.EncryptedCredential);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}

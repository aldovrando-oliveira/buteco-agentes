using System.Reflection;
using System.Runtime.CompilerServices;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.OutboundAuth;

namespace Buteco.Workers.Tests.Mcp.Support;

/// <summary>
/// Um <c>McpServer</c> do espelho do apps/workers montado em memória, para os testes de unidade do
/// cache e do handler de token (change mcp-autenticacao-oauth-client-credentials, 7.6 e 8.6). O
/// espelho só é lido do banco em produção e não tem construtor público; os testes que passam pelo
/// banco gravam a linha por SQL, como os demais.
/// </summary>
public static class McpServerStub
{
    public static McpServer OAuth(
        Guid? id = null,
        string url = "https://mcp.example.com/mcp",
        string tokenUrl = "https://auth.example.com/oauth/token",
        string clientId = "cliente-1",
        string? scope = null,
        string? audience = null,
        bool sendResource = true,
        string encryptedCredential = "cifra-1")
    {
        var server = (McpServer)RuntimeHelpers.GetUninitializedObject(typeof(McpServer));
        Set(server, nameof(McpServer.Id), id ?? Guid.NewGuid());
        Set(server, nameof(McpServer.Name), "Servidor OAuth");
        Set(server, nameof(McpServer.Description), string.Empty);
        Set(server, nameof(McpServer.Url), url);
        Set(server, nameof(McpServer.AuthType), (McpServerAuthType?)McpServerAuthType.OAuthClientCredentials);
        Set(server, nameof(McpServer.EncryptedCredential), encryptedCredential);
        Set(server, nameof(McpServer.OAuthTokenUrl), tokenUrl);
        Set(server, nameof(McpServer.OAuthClientId), clientId);
        Set(server, nameof(McpServer.OAuthScope), scope);
        Set(server, nameof(McpServer.OAuthClientAuthMethod), (OAuthClientAuthMethod?)OAuthClientAuthMethod.ClientSecretBasic);
        Set(server, nameof(McpServer.OAuthAudience), audience);
        Set(server, nameof(McpServer.OAuthSendResource), (bool?)sendResource);
        Set(server, nameof(McpServer.IsActive), true);
        return server;
    }

    private static void Set(McpServer server, string property, object? value) =>
        typeof(McpServer).GetProperty(property, BindingFlags.Public | BindingFlags.Instance)!.SetValue(server, value);
}

using System.Text.Json.Serialization;

namespace Buteco.Api.McpServers.Entities;

/// <summary>
/// Como o cliente se autentica no endpoint de token (change
/// mcp-autenticacao-oauth-client-credentials, D1 e D3). O NOME DO MEMBRO é o contrato: vai assim
/// para o JSON e para a coluna <c>OAuthClientAuthMethod</c> (<c>HasConversion&lt;string&gt;()</c>), e o
/// espelho em apps/workers tem os mesmos nomes. <see cref="ClientSecretBasic"/> é o padrão, por
/// decisão do dono (D3).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<McpOAuthClientAuthMethod>))]
public enum McpOAuthClientAuthMethod
{
    // Header Authorization: Basic, com id e secret codificados como formulário antes do Base64
    // (RFC 6749 §2.3.1).
    ClientSecretBasic,

    // client_id e client_secret como campos do corpo do pedido de token.
    ClientSecretPost,
}

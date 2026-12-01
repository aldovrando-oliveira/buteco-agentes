using System.Text.Json.Serialization;

namespace Buteco.Workers.Mcp.Entities;

/// <summary>
/// Espelho de <c>McpOAuthClientAuthMethod</c> do apps/api (change
/// mcp-autenticacao-oauth-client-credentials, D1). O nome do membro é o contrato da coluna
/// <c>OAuthClientAuthMethod</c>; um valor desconhecido é lido como nulo (conversor tolerante em
/// AppDbContext), e a revalidação do D7 exclui o servidor.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<McpOAuthClientAuthMethod>))]
public enum McpOAuthClientAuthMethod
{
    ClientSecretBasic,
    ClientSecretPost,
}

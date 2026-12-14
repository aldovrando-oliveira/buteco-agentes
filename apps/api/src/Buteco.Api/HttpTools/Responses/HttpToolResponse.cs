using System.Text.Json.Serialization;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.Infrastructure;
using Buteco.Api.OutboundAuth;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Responses;

/// <summary>
/// A Ferramenta como a API a devolve. Nunca inclui a credencial nem o client secret, em claro ou
/// cifrados (convenção 3; spec http-tool-catalog). <see cref="OperationCount"/> é a quantidade de operações
/// gravadas, a fonte da coluna "Endpoints" da lista do painel (change telas-catalogo-de-ferramentas, D4): quem
/// monta a resposta conta no banco, e a lista conta na mesma consulta (<see cref="OperationCountOf"/>).
/// </summary>
public sealed record HttpToolResponse(
    Guid Id,
    string Name,
    string Description,
    string BaseUrl,
    OutboundAuthType AuthType,
    string? AuthHeaderName,
    [property: JsonPropertyName("oauthTokenUrl")] string? OAuthTokenUrl,
    [property: JsonPropertyName("oauthClientId")] string? OAuthClientId,
    [property: JsonPropertyName("oauthScope")] string? OAuthScope,
    [property: JsonPropertyName("oauthClientAuthMethod")] OAuthClientAuthMethod? OAuthClientAuthMethod,
    [property: JsonPropertyName("oauthAudience")] string? OAuthAudience,
    [property: JsonPropertyName("oauthSendResource")] bool? OAuthSendResource,
    int DefaultTimeoutSeconds,
    int ResponseMaxCharacters,
    int OperationCount,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static HttpToolResponse FromEntity(HttpTool tool, int operationCount) => new(
        tool.Id,
        tool.Name,
        tool.Description,
        tool.BaseUrl,
        tool.AuthType,
        tool.AuthHeaderName,
        tool.OAuthTokenUrl,
        tool.OAuthClientId,
        tool.OAuthScope,
        tool.OAuthClientAuthMethod,
        tool.OAuthAudience,
        tool.OAuthSendResource,
        tool.DefaultTimeoutSeconds,
        tool.ResponseMaxCharacters,
        operationCount,
        tool.IsActive,
        tool.CreatedAt,
        tool.UpdatedAt);

    /// <summary>A contagem de operações de uma Ferramenta, para as respostas de um registro só.</summary>
    public static Task<int> OperationCountOf(AppDbContext dbContext, Guid toolId, CancellationToken cancellationToken) =>
        dbContext.HttpToolOperations.CountAsync(operation => operation.HttpToolId == toolId, cancellationToken);
}

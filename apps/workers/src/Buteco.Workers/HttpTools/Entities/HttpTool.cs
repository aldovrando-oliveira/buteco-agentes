using Buteco.Workers.OutboundAuth;

namespace Buteco.Workers.HttpTools.Entities;

/// <summary>
/// Espelho somente-leitura de <c>http_tools</c>, gravada pelo apps/api (#342; change
/// execucao-de-ferramentas, D1). O apps/workers nunca grava. A descrição é só do operador: nunca chega ao
/// modelo (o que o modelo vê é da operação).
/// </summary>
public class HttpTool
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    public string BaseUrl { get; private set; } = null!;

    // Anulável SÓ no modelo, como o AuthType do McpServer: nulo é "valor que esta versão não conhece",
    // gravado por um apps/api mais novo; a resolução tira a Ferramenta (UnknownAuthType, D5).
    public HttpToolAuthType? AuthType { get; private set; }

    // Já cifrada (IHttpToolCredentialCipher); nula com AuthType None.
    public string? EncryptedCredential { get; private set; }

    public string? AuthHeaderName { get; private set; }

    public string? OAuthTokenUrl { get; private set; }

    public string? OAuthClientId { get; private set; }

    public string? OAuthScope { get; private set; }

    public OAuthClientAuthMethod? OAuthClientAuthMethod { get; private set; }

    public string? OAuthAudience { get; private set; }

    // O apps/api sempre grava no tipo OAuth (D10 da #342). Lido SEM "?? true": nulo num OAuth é linha
    // inutilizável (OAuthConfigurationInvalid, D5).
    public bool? OAuthSendResource { get; private set; }

    public int DefaultTimeoutSeconds { get; private set; }

    public int ResponseMaxCharacters { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private HttpTool()
    {
    }
}

/// <summary>
/// O tipo de autenticação da Ferramenta, pelo NOME do membro na coluna (o mesmo do <c>OutboundAuthType</c>
/// do apps/api; o teste de acordo em tests/CrossAppTaskStoreCompatibility.Tests compara os nomes).
/// </summary>
public enum HttpToolAuthType
{
    None,
    BearerToken,
    CustomHeader,
    OAuthClientCredentials,
}

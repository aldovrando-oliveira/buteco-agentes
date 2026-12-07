using Buteco.Api.OutboundAuth;

namespace Buteco.Api.McpServers.Connectivity;

/// <summary>
/// O MCP como quem pede o token ao <see cref="OAuthTokenClient"/> (change catalogo-de-ferramentas, D5):
/// o <c>HttpClient</c> continua <c>"McpOAuthToken"</c>, a categoria de log de sempre, e as mensagens
/// continuam terminando com a frase de hoje. A tradução dos motivos é por nome, para o enum de fio do
/// MCP, que o <c>McpFailureReasonWireAgreementTests</c> amarra ao apps/frontend.
/// </summary>
public static class McpOAuthTokenCaller
{
    public const string HttpClientName = "McpOAuthToken";

    public const string AfterFailure = " Nenhuma requisição foi feita ao servidor MCP.";

    public static OAuthTokenCaller Instance { get; } = new(HttpClientName, AfterFailure);

    public static McpConnectionTestFailureReason ToMcp(OAuthTokenFailureReason reason) => reason switch
    {
        OAuthTokenFailureReason.TokenEndpointBlocked => McpConnectionTestFailureReason.TokenEndpointBlocked,
        OAuthTokenFailureReason.TokenEndpointUnavailable => McpConnectionTestFailureReason.TokenEndpointUnavailable,
        OAuthTokenFailureReason.OAuthClientRejected => McpConnectionTestFailureReason.OAuthClientRejected,
        OAuthTokenFailureReason.TokenRequestRejected => McpConnectionTestFailureReason.TokenRequestRejected,
        OAuthTokenFailureReason.TokenResponseInvalid => McpConnectionTestFailureReason.TokenResponseInvalid,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Motivo de token sem par no MCP."),
    };
}

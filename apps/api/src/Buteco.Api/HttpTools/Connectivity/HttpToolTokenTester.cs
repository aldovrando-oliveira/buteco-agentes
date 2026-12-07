using System.Security.Cryptography;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.OutboundAuth;
using Buteco.OutboundDestinations;

namespace Buteco.Api.HttpTools.Connectivity;

/// <summary>
/// O teste de token OAuth da Ferramenta (change catalogo-de-ferramentas, D5, D7 e D9). Só obtém o
/// token: nenhuma conexão à URL base. Pede um token novo a cada chamada, pelo client próprio
/// <see cref="HttpClientName"/>, com a guarda de destino do registro do Program.cs. As mensagens de
/// falha terminam no fato, sem o fecho do MCP.
/// </summary>
public sealed class HttpToolTokenTester(OAuthTokenClient tokenClient, IHttpToolCredentialCipher credentialCipher)
{
    public const string HttpClientName = "HttpToolOAuthToken";

    public const string DecryptionFailedMessage =
        "Não foi possível decifrar o client secret salvo com a chave de criptografia atualmente configurada. Nenhuma requisição foi feita.";

    public static OAuthTokenCaller Caller { get; } = new(HttpClientName, string.Empty);

    /// <summary>A configuração não salva, já validada, com o secret informado.</summary>
    public Task<HttpToolTokenTestResult> TestAsync(string baseUrl, OAuthClientCredentialsSettings oauth, string clientSecret, CancellationToken cancellationToken) =>
        RequestAsync(baseUrl, oauth.TokenUrl, oauth.ClientId, oauth.Scope, oauth.ClientAuthMethod, oauth.Audience, oauth.SendResource, clientSecret, cancellationToken);

    /// <summary>A Ferramenta gravada, que o chamador já conferiu ser OAuth.</summary>
    public async Task<HttpToolTokenTestResult> TestAsync(HttpTool tool, CancellationToken cancellationToken)
    {
        if (OAuthClientCredentialsRules.SavedConfigurationProblem(tool.OAuthTokenUrl, tool.OAuthClientId, tool.OAuthClientAuthMethod) is { } field)
        {
            return HttpToolTokenTestResult.Failed(HttpToolTokenTestFailureReason.Unknown, HttpToolRules.SavedConfigurationMessage(field));
        }

        string secret;
        try
        {
            secret = credentialCipher.Decrypt(tool.EncryptedCredential ?? string.Empty);
        }
        catch (CryptographicException)
        {
            return HttpToolTokenTestResult.Failed(HttpToolTokenTestFailureReason.CredentialDecryptionFailed, DecryptionFailedMessage);
        }

        return await RequestAsync(
            tool.BaseUrl,
            McpUrlRules.TrimEdges(tool.OAuthTokenUrl),
            tool.OAuthClientId!,
            tool.OAuthScope,
            tool.OAuthClientAuthMethod!.Value,
            tool.OAuthAudience,
            // Sempre gravado no tipo OAuth (D10); o padrão da Ferramenta é false.
            tool.OAuthSendResource ?? false,
            secret,
            cancellationToken);
    }

    private async Task<HttpToolTokenTestResult> RequestAsync(string baseUrl, string tokenUrl, string clientId, string? scope, OAuthClientAuthMethod method, string? audience, bool sendResource, string clientSecret, CancellationToken cancellationToken)
    {
        var configuration = new OAuthClientCredentialsConfiguration(baseUrl, tokenUrl, clientId, scope, method, audience, sendResource);
        var result = await tokenClient.RequestAsync(configuration, clientSecret, Caller, cancellationToken);

        return result.Succeeded
            ? HttpToolTokenTestResult.Successful()
            : HttpToolTokenTestResult.Failed(ToWire(result.FailureReason!.Value), result.Message!);
    }

    public static HttpToolTokenTestFailureReason ToWire(OAuthTokenFailureReason reason) => reason switch
    {
        OAuthTokenFailureReason.TokenEndpointBlocked => HttpToolTokenTestFailureReason.TokenEndpointBlocked,
        OAuthTokenFailureReason.TokenEndpointUnavailable => HttpToolTokenTestFailureReason.TokenEndpointUnavailable,
        OAuthTokenFailureReason.OAuthClientRejected => HttpToolTokenTestFailureReason.OAuthClientRejected,
        OAuthTokenFailureReason.TokenRequestRejected => HttpToolTokenTestFailureReason.TokenRequestRejected,
        OAuthTokenFailureReason.TokenResponseInvalid => HttpToolTokenTestFailureReason.TokenResponseInvalid,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Motivo de token sem par na Ferramenta."),
    };
}

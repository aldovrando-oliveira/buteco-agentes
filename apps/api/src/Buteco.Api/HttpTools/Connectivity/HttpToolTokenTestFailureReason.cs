using System.Text.Json.Serialization;

namespace Buteco.Api.HttpTools.Connectivity;

/// <summary>
/// Os motivos de falha do teste de token da Ferramenta, no fio como o nome do membro (change
/// catalogo-de-ferramentas, D5). Os cinco do token têm os mesmos nomes dos motivos do MCP; cada
/// membro tem produtor nesta change (convenção 25). O acordo com o apps/frontend nasce com a tela da
/// Ferramenta: o <c>HttpToolFailureReasonWireAgreementTests</c> (#347). Aqui, o conjunto exato de nomes é afirmado por
/// <c>HttpToolTokenTestFailureReasonWireTests</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<HttpToolTokenTestFailureReason>))]
public enum HttpToolTokenTestFailureReason
{
    TokenEndpointBlocked,
    TokenEndpointUnavailable,
    OAuthClientRejected,
    TokenRequestRejected,
    TokenResponseInvalid,

    // O secret gravado não decifra com a chave configurada (a chave mudou).
    CredentialDecryptionFailed,

    // A configuração OAuth gravada está incompleta (OAuthClientCredentialsRules.SavedConfigurationProblem).
    Unknown,
}

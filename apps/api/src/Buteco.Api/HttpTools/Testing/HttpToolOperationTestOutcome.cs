using System.Text.Json.Serialization;

namespace Buteco.Api.HttpTools.Testing;

/// <summary>
/// O desfecho do teste de uma operação (change testar-operacao, D12), pelo NOME do membro no fio. Atravessa para o
/// frontend: nesta change só o teste de serialização; o acordo com a lista da tela nasce na #348.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<HttpToolOperationTestOutcome>))]
public enum HttpToolOperationTestOutcome
{
    Delivered,
    DeliveredTruncated,
    NotJson,
    Redirect,
    ServerError,
    InvalidArguments,
    DestinationBlocked,
    AuthenticationFailed,
    NetworkFailure,
    Timeout,

    // A Ferramenta salva não pode ser usada (credencial ausente ou que não decifra, configuração OAuth inutilizável).
    // Sem texto ao modelo: nesse caso a execução tira a Ferramenta do conjunto, e o modelo não recebe nada.
    SavedConfigurationInvalid,
}

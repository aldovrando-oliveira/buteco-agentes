using Buteco.Api.HttpTools.Entities;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.HttpTools.Validation;

/// <summary>
/// O que é trocar o destino de uma Ferramenta (change catalogo-de-ferramentas, D3; V2 da #340, que
/// cita o advisory GHSA-3j3v-pm5v-5jqv). A regra é "o Operador não cria nem altera destino" (dono,
/// 06/12/2026): só o Admin pelo papel gravado troca a URL base, entra no OAuth ou troca a URL de
/// token. Sair do OAuth não é troca: a URL de token sai e o destino continua a URL base aprovada.
/// A comparação é a da #324 (<see cref="OutboundCredentialBinding.Differs"/>: pontas aparadas,
/// ordinal).
/// </summary>
public static class HttpToolDestinationChange
{
    public static bool Changes(HttpTool saved, string informedBaseUrl, OutboundAuthType informedAuthType, string? informedTokenUrl)
    {
        if (OutboundCredentialBinding.Differs(saved.BaseUrl, informedBaseUrl))
        {
            return true;
        }

        if (informedAuthType != OutboundAuthType.OAuthClientCredentials)
        {
            return false;
        }

        var savedTokenUrl = saved.AuthType == OutboundAuthType.OAuthClientCredentials ? saved.OAuthTokenUrl : null;
        return savedTokenUrl is null || OutboundCredentialBinding.Differs(savedTokenUrl, informedTokenUrl);
    }
}

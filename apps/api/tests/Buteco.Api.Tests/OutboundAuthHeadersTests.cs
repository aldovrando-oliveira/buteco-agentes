using Buteco.Api.OutboundAuth;

namespace Buteco.Api.Tests;

/// <summary>
/// Os headers de autenticação de uma requisição de saída, um caso por tipo (change
/// autenticacao-de-saida-compartilhada, D5 e D10).
/// </summary>
public class OutboundAuthHeadersTests
{
    [Fact]
    public void Bearer_SendsTheCredentialInAuthorization()
    {
        var headers = OutboundAuthHeaders.For(new OutboundAuthConfiguration(OutboundAuthType.BearerToken, "token-fixo", null), accessToken: "nao-usado");

        Assert.Equal(new Dictionary<string, string> { ["Authorization"] = "Bearer token-fixo" }, headers);
    }

    [Fact]
    public void OAuth_SendsTheObtainedTokenInAuthorization()
    {
        var headers = OutboundAuthHeaders.For(new OutboundAuthConfiguration(OutboundAuthType.OAuthClientCredentials, "segredo", null), accessToken: "token-obtido");

        Assert.Equal(new Dictionary<string, string> { ["Authorization"] = "Bearer token-obtido" }, headers);
    }

    [Fact]
    public void CustomHeader_SendsTheRawValueInTheNamedHeader()
    {
        var headers = OutboundAuthHeaders.For(new OutboundAuthConfiguration(OutboundAuthType.CustomHeader, "valor cru", "X-API-TOKEN"), accessToken: null);

        Assert.Equal(new Dictionary<string, string> { ["X-API-TOKEN"] = "valor cru" }, headers);
    }

    [Fact]
    public void None_SendsNoHeader()
    {
        Assert.Null(OutboundAuthHeaders.For(new OutboundAuthConfiguration(OutboundAuthType.None, null, null), accessToken: null));
    }
}

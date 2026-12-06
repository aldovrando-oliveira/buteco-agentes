using Buteco.Api.OutboundAuth;

namespace Buteco.Api.Tests;

/// <summary>
/// A decisão de limpar a credencial salva, como unidade (change autenticacao-de-saida-compartilhada,
/// D4 e D10): tipo × destino × política. A cobertura de ponta a ponta pelos endpoints do MCP já existe
/// (<c>McpServerUrlChangeTests</c>, <c>McpServerUrlChangeByRoleTests</c>, <c>McpServerOAuthEndpointsTests</c>).
/// </summary>
public class OutboundCredentialBindingTests
{
    private const string Url = "https://mcp.example.com/mcp";
    private const string TokenUrl = "https://auth.example.com/oauth/token";

    private static CredentialDestination OAuth(string url = Url, string tokenUrl = TokenUrl, string clientId = "cliente-1") =>
        new(OutboundAuthType.OAuthClientCredentials, url, tokenUrl, clientId);

    private static CredentialDestination Of(OutboundAuthType authType, string url = Url) => new(authType, url, null, null);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TypeChanged_ClearsForAnyPolicy(bool keep)
    {
        var decision = OutboundCredentialBinding.Decide(Of(OutboundAuthType.BearerToken), Of(OutboundAuthType.CustomHeader), keep);

        Assert.Equal(new CredentialBindingDecision(CredentialClearReason.TypeChanged, ClearsCredential: true), decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TypeChangedAndUrlChanged_TypeWins(bool keep)
    {
        var decision = OutboundCredentialBinding.Decide(Of(OutboundAuthType.BearerToken), Of(OutboundAuthType.CustomHeader, "https://outro.example.com/mcp"), keep);

        Assert.Equal(CredentialClearReason.TypeChanged, decision.Reason);
        Assert.True(decision.ClearsCredential);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void None_ClearsWithoutReason(bool keep)
    {
        var decision = OutboundCredentialBinding.Decide(Of(OutboundAuthType.None), Of(OutboundAuthType.None, "https://outro.example.com/mcp"), keep);

        Assert.Equal(new CredentialBindingDecision(CredentialClearReason.None, ClearsCredential: true), decision);
    }

    [Theory]
    [InlineData(OutboundAuthType.BearerToken)]
    [InlineData(OutboundAuthType.CustomHeader)]
    [InlineData(OutboundAuthType.OAuthClientCredentials)]
    public void UrlChanged_WithRequire_Clears(OutboundAuthType authType)
    {
        var previous = new CredentialDestination(authType, Url, TokenUrl, "cliente-1");
        var informed = previous with { Url = "https://outro.example.com/mcp" };

        var decision = OutboundCredentialBinding.Decide(previous, informed, keepWhenDestinationChanges: false);

        Assert.Equal(new CredentialBindingDecision(CredentialClearReason.UrlChanged, ClearsCredential: true), decision);
    }

    [Theory]
    [InlineData(OutboundAuthType.BearerToken)]
    [InlineData(OutboundAuthType.CustomHeader)]
    [InlineData(OutboundAuthType.OAuthClientCredentials)]
    public void UrlChanged_WithKeep_Keeps(OutboundAuthType authType)
    {
        var previous = new CredentialDestination(authType, Url, TokenUrl, "cliente-1");
        var informed = previous with { Url = "https://outro.example.com/mcp" };

        var decision = OutboundCredentialBinding.Decide(previous, informed, keepWhenDestinationChanges: true);

        Assert.Equal(new CredentialBindingDecision(CredentialClearReason.UrlChangedKept, ClearsCredential: false), decision);
    }

    [Theory]
    [InlineData("tokenUrl", false, CredentialClearReason.UrlChanged, true)]
    [InlineData("tokenUrl", true, CredentialClearReason.UrlChangedKept, false)]
    [InlineData("clientId", false, CredentialClearReason.UrlChanged, true)]
    [InlineData("clientId", true, CredentialClearReason.UrlChangedKept, false)]
    public void OAuth_TokenUrlAndClientId_AreDestination(string field, bool keep, CredentialClearReason reason, bool clears)
    {
        var informed = field == "tokenUrl" ? OAuth(tokenUrl: "https://outro-auth.example.com/oauth/token") : OAuth(clientId: "cliente-2");

        var decision = OutboundCredentialBinding.Decide(OAuth(), informed, keep);

        Assert.Equal(new CredentialBindingDecision(reason, clears), decision);
    }

    // Escopo, audiência, método e resource não entram no destino: o record nem os carrega, e a
    // regra não os lê. A troca deles com o mesmo destino mantém a credencial.
    [Fact]
    public void OAuth_SameDestination_Keeps()
    {
        var decision = OutboundCredentialBinding.Decide(OAuth(), OAuth(), keepWhenDestinationChanges: false);

        Assert.Equal(new CredentialBindingDecision(CredentialClearReason.None, ClearsCredential: false), decision);
    }

    // A URL de token e o client id só contam no OAuth mantido; em outro tipo eles não existem.
    [Fact]
    public void NotOAuth_TokenUrlIsNotRead()
    {
        var previous = new CredentialDestination(OutboundAuthType.BearerToken, Url, TokenUrl, "cliente-1");
        var informed = previous with { OAuthTokenUrl = "https://outro-auth.example.com/oauth/token", OAuthClientId = "cliente-2" };

        var decision = OutboundCredentialBinding.Decide(previous, informed, keepWhenDestinationChanges: false);

        Assert.Equal(new CredentialBindingDecision(CredentialClearReason.None, ClearsCredential: false), decision);
    }

    // As pontas saem pela lista da lib (McpUrlRules.EdgeSpaceCharacters): U+3000 está nela, U+0085
    // não (o .NET e o navegador discordam nele), então U+0085 na ponta conta como destino mudado.
    [Theory]
    [InlineData(" https://mcp.example.com/mcp ", false)]
    [InlineData("\u3000https://mcp.example.com/mcp\u3000", false)]
    [InlineData("https://mcp.example.com/mcp\u0085", true)]
    [InlineData("https://MCP.example.com/mcp", true)]
    [InlineData(null, true)]
    public void Differs_TrimsTheEdgesAndComparesOrdinal(string? informed, bool differs) =>
        Assert.Equal(differs, OutboundCredentialBinding.Differs(Url, informed));
}

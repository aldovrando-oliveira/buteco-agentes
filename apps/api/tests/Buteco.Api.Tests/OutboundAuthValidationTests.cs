using System.Text.Json;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.Tests;

/// <summary>
/// O padrão do envio do <c>resource</c> é de quem chama a validação (change
/// autenticacao-de-saida-compartilhada, D3 e D10): o MCP passa <c>true</c>, as Ferramentas passarão
/// <c>false</c>. Com o campo informado, vale o informado.
/// </summary>
public class OutboundAuthValidationTests
{
    private static OAuthClientCredentialsSettings? Validate(bool defaultSendResource, JsonElement? sendResource = null)
    {
        var errors = new Dictionary<string, string[]>();
        var input = new OAuthInput("https://auth.example.com/oauth/token", "cliente-1", null, null, null, sendResource);
        OutboundAuthValidation.Validate("OAuthClientCredentials", null, "segredo", input, errors, defaultSendResource, out var authType, out var oauth);

        Assert.Empty(errors);
        Assert.Equal(OutboundAuthType.OAuthClientCredentials, authType);
        return oauth;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbsentResource_TakesTheCallersDefault(bool defaultSendResource)
    {
        var oauth = Validate(defaultSendResource);

        Assert.NotNull(oauth);
        Assert.Equal(defaultSendResource, oauth.SendResource);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullResource_TakesTheCallersDefault(bool defaultSendResource)
    {
        var oauth = Validate(defaultSendResource, JsonDocument.Parse("null").RootElement);

        Assert.NotNull(oauth);
        Assert.Equal(defaultSendResource, oauth.SendResource);
    }

    [Theory]
    [InlineData(false, "true", true)]
    [InlineData(true, "false", false)]
    public void InformedResource_WinsOverTheDefault(bool defaultSendResource, string informed, bool expected)
    {
        var oauth = Validate(defaultSendResource, JsonDocument.Parse(informed).RootElement);

        Assert.NotNull(oauth);
        Assert.Equal(expected, oauth.SendResource);
    }
}

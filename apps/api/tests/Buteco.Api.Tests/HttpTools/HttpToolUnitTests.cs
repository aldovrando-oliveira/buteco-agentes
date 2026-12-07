using System.Security.Cryptography;
using System.Text.Json;
using Buteco.Api.HttpTools.Connectivity;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>A cifra da Ferramenta (D8).</summary>
public class AesGcmHttpToolCredentialCipherTests
{
    private static AesGcmHttpToolCredentialCipher Cipher(string key) => new(Microsoft.Extensions.Options.Options.Create(new HttpToolCryptoOptions { CredentialEncryptionKey = key }));

    [Fact]
    public void RoundTrip_AndTheStoredValueIsNotThePlainText()
    {
        var cipher = Cipher(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

        var stored = cipher.Encrypt("segredo-de-teste");

        Assert.DoesNotContain("segredo-de-teste", stored);
        Assert.Equal("segredo-de-teste", cipher.Decrypt(stored));
        // O formato do envelope: nonce (12) || ciphertext || tag (16), sem dado associado.
        Assert.Equal(12 + "segredo-de-teste".Length + 16, Convert.FromBase64String(stored).Length);
    }

    [Fact]
    public void AnotherKey_DoesNotDecrypt()
    {
        var stored = Cipher(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))).Encrypt("x");

        Assert.ThrowsAny<CryptographicException>(() => Cipher(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))).Decrypt(stored));
    }
}

/// <summary>
/// O fio do teste de token da Ferramenta (D5): o conjunto exato de nomes que a serialização escreve,
/// escrito à parte aqui, e não lido do próprio enum. O acordo com o apps/frontend nasce na #347, com a
/// tela da Ferramenta.
/// </summary>
public class HttpToolTokenTestFailureReasonWireTests
{
    private static readonly string[] Expected =
    [
        "TokenEndpointBlocked", "TokenEndpointUnavailable", "OAuthClientRejected", "TokenRequestRejected",
        "TokenResponseInvalid", "CredentialDecryptionFailed", "Unknown",
    ];

    [Fact]
    public void TheNamesWritten_AreExactlyTheSeven()
    {
        var written = Enum.GetValues<HttpToolTokenTestFailureReason>()
            .Select(reason => JsonDocument.Parse(JsonSerializer.Serialize(reason, JsonSerializerOptions.Web)).RootElement.GetString()!)
            .ToList();

        Assert.Equal(Expected.Order(StringComparer.Ordinal), written.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheResult_WritesTheReasonAsAString()
    {
        var json = JsonSerializer.Serialize(HttpToolTokenTestResult.Failed(HttpToolTokenTestFailureReason.TokenRequestRejected, "m"), JsonSerializerOptions.Web);

        Assert.Contains("\"failureReason\":\"TokenRequestRejected\"", json);
    }
}

/// <summary>
/// Os motivos do cliente de token e os dois enums de fio (D5): todo motivo do cliente tem par de mesmo
/// nome no MCP e na Ferramenta, e as duas traduções o devolvem.
/// </summary>
public class OAuthTokenFailureReasonMappingTests
{
    public static TheoryData<OAuthTokenFailureReason> Reasons()
    {
        var data = new TheoryData<OAuthTokenFailureReason>();
        foreach (var reason in Enum.GetValues<OAuthTokenFailureReason>())
        {
            data.Add(reason);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    public void EachReason_MapsByName_ToTheMcpAndToTheTool(OAuthTokenFailureReason reason)
    {
        Assert.Equal(reason.ToString(), McpOAuthTokenCaller.ToMcp(reason).ToString());
        Assert.Equal(reason.ToString(), HttpToolTokenTester.ToWire(reason).ToString());
    }

    [Fact]
    public void TheReasons_AreTheFiveOfTheToken()
    {
        Assert.Equal(5, Enum.GetValues<OAuthTokenFailureReason>().Length);
    }
}

/// <summary>A reserva do prefixo Mcp- só no servidor MCP; o resto da lista vale para os dois (D7).</summary>
public class OutboundAuthHeaderRulesMcpPrefixTests
{
    [Fact]
    public void TheMcpReservesThePrefix_WithTheSameMessage()
    {
        Assert.Equal("Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.", OutboundAuthHeaderRules.ValidateHeaderName("Mcp-Chave", reserveMcpPrefix: true));
        Assert.Equal("Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.", OutboundAuthHeaderRules.ValidateHeaderName("mcp-session-id", reserveMcpPrefix: true));
    }

    [Fact]
    public void TheToolAcceptsThePrefix()
    {
        Assert.Null(OutboundAuthHeaderRules.ValidateHeaderName("Mcp-Chave", reserveMcpPrefix: false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HostAndTheOthers_StayReservedForBoth(bool reserveMcpPrefix)
    {
        Assert.NotNull(OutboundAuthHeaderRules.ValidateHeaderName("Host", reserveMcpPrefix));
        Assert.NotNull(OutboundAuthHeaderRules.ValidateHeaderName("Accept", reserveMcpPrefix));
        Assert.NotNull(OutboundAuthHeaderRules.ValidateHeaderName("Connection", reserveMcpPrefix));
    }
}

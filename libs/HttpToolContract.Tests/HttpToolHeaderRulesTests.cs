namespace Buteco.HttpToolContract.Tests;

/// <summary>
/// A lista reservada dos parâmetros de header e o valor aceito em header (change execucao-de-ferramentas, D6;
/// R2 e R3 da #340). O acordo com o cadastro do apps/api é testado lá.
/// </summary>
public class HttpToolHeaderRulesTests
{
    [Theory]
    [InlineData("Authorization")]
    [InlineData("authorization")]
    [InlineData("Proxy-Authorization")]
    [InlineData("Cookie")]
    [InlineData("Host")]
    [InlineData("Accept")]
    [InlineData("Transfer-Encoding")]
    [InlineData("Connection")]
    public void R3Header_IsReserved(string name) =>
        Assert.True(HttpToolHeaderRules.IsReservedParameterHeader(name, authHeaderName: null));

    [Fact]
    public void ToolAuthHeader_IsReserved_WithoutCase()
    {
        Assert.True(HttpToolHeaderRules.IsReservedParameterHeader("x-api-key", "X-Api-Key"));
        Assert.False(HttpToolHeaderRules.IsReservedParameterHeader("x-api-key", authHeaderName: null));
        Assert.False(HttpToolHeaderRules.IsReservedParameterHeader("X-Cliente", "X-Api-Key"));
    }

    [Theory]
    [InlineData("sentinela-345\r\nX-Injetado: 1")]
    [InlineData("a\nb")]
    [InlineData("tab\t")]
    [InlineData("São Paulo")]
    [InlineData("\u007F")]
    public void UnsafeValue_IsRefused(string value) => Assert.False(HttpToolHeaderRules.IsHeaderSafeValue(value));

    [Theory]
    [InlineData("")]
    [InlineData("abc 123 ~!")]
    public void SafeValue_IsAccepted(string value) => Assert.True(HttpToolHeaderRules.IsHeaderSafeValue(value));

    [Theory]
    [InlineData("Content-Type")]
    [InlineData("Content-Length")]
    [InlineData("X Cliente")]
    [InlineData("X:Cliente")]
    [InlineData("")]
    public void NameThatCannotBeARequestHeader_IsRefused(string name) =>
        Assert.False(HttpToolHeaderRules.IsAcceptedRequestHeaderName(name));

    [Fact]
    public void ClientHeader_IsAccepted() => Assert.True(HttpToolHeaderRules.IsAcceptedRequestHeaderName("X-Cliente"));
}

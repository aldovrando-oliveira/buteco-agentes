namespace Buteco.HttpToolContract.Tests;

/// <summary>
/// A junção da URL base com o path da operação, movida do apps/api (HttpToolPathRulesTests) com a junção e
/// com as mesmas asserções (change execucao-de-ferramentas, D6). Hosts .test.
/// </summary>
public class HttpToolOperationUrlTests
{
    [Theory]
    [InlineData("https://api.test", "/pedidos", "https://api.test/pedidos")]
    [InlineData("https://api.test/", "/pedidos", "https://api.test/pedidos")]
    [InlineData("https://api.test/v1", "/pedidos/{id}", "https://api.test/v1/pedidos/{id}")]
    [InlineData("https://api.test/v1/", "/pedidos/{id}", "https://api.test/v1/pedidos/{id}")]
    [InlineData("https://api.test?tenant=a", "/pedidos", "https://api.test/pedidos?tenant=a")]
    [InlineData("https://api.test/v1/?tenant=a#topo", "/pedidos", "https://api.test/v1/pedidos?tenant=a")]
    [InlineData("https://api.test/v1?tenant=a#topo", "/pedidos/{id}", "https://api.test/v1/pedidos/{id}?tenant=a")]
    [InlineData("https://api.test:8443/v1", "/", "https://api.test:8443/v1/")]
    public void Join_IsConcatenation_WithASingleSlash(string baseUrl, string path, string expected) =>
        Assert.Equal(expected, HttpToolOperationUrl.Join(baseUrl, path));

    // A resolução da RFC 3986 trocaria o último segmento da base sem barra final: a junção não é ela.
    [Fact]
    public void Join_KeepsTheLastSegmentOfABaseWithoutTrailingSlash()
    {
        Assert.Equal("https://api.test/v1/pedidos", HttpToolOperationUrl.Join("https://api.test/v1", "/pedidos"));
        Assert.NotEqual(new Uri(new Uri("https://api.test/v1"), "/pedidos").ToString(), HttpToolOperationUrl.Join("https://api.test/v1", "/pedidos"));
    }

}

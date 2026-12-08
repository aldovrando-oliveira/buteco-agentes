using Buteco.Api.HttpTools.Operations;
using Buteco.Api.HttpTools.Validation;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// O R1 da #340 no nível da validação (change operacoes-de-ferramenta, D3): os paths adversariais são
/// recusados, e todo path aceito, montado com a URL base, mantém esquema, host e porta, e fica dentro do path
/// da base. O teste com servidor falso registrando o path bruto da requisição é da #345. Hosts .test ou
/// .invalid.
/// </summary>
public class HttpToolPathRulesTests
{
    public static TheoryData<string> AdversarialPaths() =>
    [
        "..",
        "/..",
        "/.",
        "/a/..",
        "/a/.",
        "/a/../b",
        "/./a",
        "/%2e%2e/a",
        "/a%2Fb",
        "/..%2f",
        "/%40evil.test",
        "/%5Cevil.test",
        "//evil.test/a",
        "/a//b",
        "/@evil.test",
        "/a@evil.test",
        "\\evil.test",
        "/a\\b",
        "/a／b",
        "/ａdmin",
        "/＠evil.test",
        "http://evil.test/a",
        "/a/http://evil.test",
        "/a?b=1",
        "/a#b",
        "/a b",
        "/a\r\nHost: evil.test",
        "/a\tb",
        "/a\u0000b",
        "/a\u007Fb",
        "pedidos",
        "",
        "/a{b",
        "/a}b",
        "/{a{b}}",
        "/{x}/{x}",
        "/{}",
        "/{a b}",
        "/a|b",
        "/a\"b",
        "/a<b>",
        "/a[0]",
        "/a^b",
        "/a`b",
    ];

    public static TheoryData<string> AcceptedPaths() =>
    [
        "/",
        "/pedidos",
        "/pedidos/",
        "/pedidos/{id}",
        "/pedidos.json",
        "/v1.2/clientes",
        "/.well-known/config",
        "/arquivos/{nome}.tar.gz",
        "/a...b/...",
        "/v1/items:batchGet",
        "/lojas/{lojaId}/pedidos;versao=2",
        "/x=1/y=2",
        "/a-b_c~d!e$f&g'h(i)j*k+l,m",
        "/{a}{b}",
    ];

    public static TheoryData<string> BaseUrls() =>
    [
        "https://api.test",
        "https://api.test/",
        "https://api.test/v1",
        "https://api.test/v1/",
        "https://api.test/v1//",
        "https://api.test?tenant=a",
        "https://api.test/v1?tenant=a&x=%2F",
        "https://api.test/v1/?tenant=a#topo",
        "http://api.invalid:8443/a/b",
    ];

    [Theory]
    [MemberData(nameof(AdversarialPaths))]
    public void AdversarialPath_IsRefused(string path) =>
        Assert.NotNull(HttpToolPathRules.Validate(path, out _));

    [Theory]
    [MemberData(nameof(AcceptedPaths))]
    public void AcceptedPath_IsAccepted(string path) =>
        Assert.Null(HttpToolPathRules.Validate(path, out _));

    // O critério do R1, sobre o produto cartesiano das duas listas.
    [Fact]
    public void EveryAcceptedPath_KeepsSchemeHostAndPort_AndStaysUnderTheBasePath()
    {
        foreach (var baseUrl in BaseUrls().Cast<object[]>().Select(row => (string)row[0]))
        {
            var baseUri = new Uri(baseUrl);
            var basePath = baseUri.AbsolutePath.TrimEnd('/');
            foreach (var path in AcceptedPaths().Cast<object[]>().Select(row => (string)row[0]))
            {
                var joined = HttpToolOperationUrl.Join(baseUrl, path);
                var joinedUri = new Uri(joined);

                Assert.Equal(baseUri.Scheme, joinedUri.Scheme);
                Assert.Equal(baseUri.Host, joinedUri.Host);
                Assert.Equal(baseUri.Port, joinedUri.Port);
                Assert.Empty(joinedUri.UserInfo);
                Assert.StartsWith(basePath + "/", joinedUri.AbsolutePath, StringComparison.Ordinal);

                // A junção nunca cria //: depois do path da base, só a barra única do path da operação.
                var afterBase = joinedUri.AbsolutePath[basePath.Length..];
                Assert.DoesNotContain("//", afterBase, StringComparison.Ordinal);
            }
        }
    }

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

    [Theory]
    [InlineData("/pedidos.json")]
    [InlineData("/v1.2/clientes")]
    public void DotInsideASegment_IsAccepted(string path) => Assert.Null(HttpToolPathRules.Validate(path, out _));

    [Theory]
    [InlineData("/.")]
    [InlineData("/..")]
    [InlineData("/a/.")]
    [InlineData("/a/..")]
    public void DotAsAWholeSegment_IsRefused(string path) =>
        Assert.Equal(HttpToolPathRules.DotSegmentMessage, HttpToolPathRules.Validate(path, out _));

    [Theory]
    [InlineData("/a%2Fb", HttpToolPathRules.PercentMessage)]
    [InlineData("/@evil.test", HttpToolPathRules.AtMessage)]
    [InlineData("/a\\b", HttpToolPathRules.BackslashMessage)]
    [InlineData("//evil.test/a", HttpToolPathRules.DoubleSlashMessage)]
    [InlineData("/a?b=1", HttpToolPathRules.QueryMessage)]
    [InlineData("/a／b", HttpToolPathRules.NonAsciiMessage)]
    [InlineData("http://evil.test/a", HttpToolPathRules.NotRelativeMessage)]
    public void RefusedPath_SaysWhy(string path, string message) =>
        Assert.Equal(message, HttpToolPathRules.Validate(path, out _));

    [Fact]
    public void Variables_AreReadInOrder()
    {
        Assert.Null(HttpToolPathRules.Validate("/lojas/{lojaId}/pedidos/{numero}.json", out var variables));
        Assert.Equal(["lojaId", "numero"], variables);
    }
}

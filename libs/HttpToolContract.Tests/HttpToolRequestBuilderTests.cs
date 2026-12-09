using System.Text;
using System.Text.Json.Nodes;

namespace Buteco.HttpToolContract.Tests;

/// <summary>
/// A montagem da requisição (change execucao-de-ferramentas, D6a; R1–R3 da #340), com as URLs exatas. O teste
/// com servidor falso que lê a linha de requisição bruta é do apps/workers (D16). Hosts .test.
/// </summary>
public class HttpToolRequestBuilderTests
{
    private static HttpToolInvocationParameter Model(string name, HttpToolParameterLocation location, HttpToolParameterType type = HttpToolParameterType.String, bool required = false) =>
        new(new(name, location, type, HttpToolParameterSource.Model, required || location == HttpToolParameterLocation.Path, null), null, false);

    private static HttpToolInvocationParameter Fixed(string name, HttpToolParameterLocation location, string value, bool secret = false) =>
        new(new(name, location, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, null), value, secret);

    private static HttpToolInvocationShape Operation(string baseUrl, string path, params HttpToolInvocationParameter[] parameters) =>
        new("GET", baseUrl, path, parameters, HasBody: false, AuthHeaderName: null);

    private static HttpToolBuiltRequest Build(HttpToolInvocationShape operation, string arguments)
    {
        var request = HttpToolRequestBuilder.Build(operation, JsonNode.Parse(arguments)!.AsObject(), out var problem);
        Assert.Equal(HttpToolBuildProblem.None, problem);
        return request!;
    }

    // O valor do modelo vira UM segmento: nenhum / decodificado, o host nunca muda (R1).
    [Theory]
    [InlineData("%2F", "/v1/pedidos/%252F")]
    [InlineData("..%2f", "/v1/pedidos/..%252f")]
    [InlineData("//evil.test", "/v1/pedidos/%2F%2Fevil.test")]
    [InlineData("@evil.test", "/v1/pedidos/%40evil.test")]
    [InlineData("\\", "/v1/pedidos/%5C")]
    [InlineData("a/b", "/v1/pedidos/a%2Fb")]
    [InlineData("?x=1", "/v1/pedidos/%3Fx%3D1")]
    [InlineData("#x", "/v1/pedidos/%23x")]
    [InlineData("ｅvil", "/v1/pedidos/%EF%BD%85vil")]
    [InlineData("😀", "/v1/pedidos/%F0%9F%98%80")]
    [InlineData("a b", "/v1/pedidos/a%20b")]
    [InlineData("...", "/v1/pedidos/...")]
    public void PathValue_IsASingleEscapedSegment(string value, string expectedPath)
    {
        var request = Build(
            Operation("https://api.test/v1", "/pedidos/{id}", Model("id", HttpToolParameterLocation.Path)),
            new JsonObject { ["id"] = value }.ToJsonString());

        Assert.Equal("api.test", request.Uri.Host);
        Assert.Equal(expectedPath, request.Uri.AbsolutePath);
        Assert.Equal("https://api.test" + expectedPath, request.Uri.OriginalString);
    }

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    public void PathValue_DotSegment_IsRefused(string value)
    {
        var request = HttpToolRequestBuilder.Build(
            Operation("https://api.test/v1", "/pedidos/{id}", Model("id", HttpToolParameterLocation.Path)),
            new JsonObject { ["id"] = value },
            out var problem);

        Assert.Null(request);
        Assert.Equal(HttpToolBuildProblem.PathValueInvalid, problem);
    }

    [Fact]
    public void Query_ComesAfterTheBaseQuery_Escaped()
    {
        var request = Build(
            Operation("https://api.test/v1?tenant=a", "/pedidos", Model("q", HttpToolParameterLocation.Query)),
            """{"q":"São Paulo & cia"}""");

        Assert.Equal("https://api.test/v1/pedidos?tenant=a&q=S%C3%A3o%20Paulo%20%26%20cia", request.Uri.OriginalString);
        Assert.Equal("/v1/pedidos?tenant=a&q=S%C3%A3o%20Paulo%20%26%20cia", request.Uri.PathAndQuery);
    }

    [Fact]
    public void Query_InTheRegisteredOrder_WithFixedValues_AndScalarText()
    {
        var request = Build(
            Operation(
                "https://api.test",
                "/busca",
                Fixed("api_key", HttpToolParameterLocation.Query, "s3gr3do", secret: true),
                Model("pagina", HttpToolParameterLocation.Query, HttpToolParameterType.Integer),
                Model("ativo", HttpToolParameterLocation.Query, HttpToolParameterType.Boolean),
                Model("ausente", HttpToolParameterLocation.Query),
                Model("nulo", HttpToolParameterLocation.Query)),
            """{"pagina":2,"ativo":false,"nulo":null}""");

        Assert.Equal("https://api.test/busca?api_key=s3gr3do&pagina=2&ativo=false", request.Uri.OriginalString);
    }

    [Fact]
    public void Headers_FromParameters_PlusAccept()
    {
        var request = Build(
            Operation(
                "https://api.test",
                "/x",
                Model("X-Cliente", HttpToolParameterLocation.Header),
                Fixed("X-Versao", HttpToolParameterLocation.Header, "2")),
            """{"X-Cliente":"abc"}""");

        Assert.Equal(
            [new KeyValuePair<string, string>("X-Cliente", "abc"), new KeyValuePair<string, string>("X-Versao", "2"), new KeyValuePair<string, string>("Accept", "application/json")],
            request.Headers);
        Assert.Null(request.Body);
    }

    [Theory]
    [InlineData("Authorization", null)]
    [InlineData("Cookie", null)]
    [InlineData("x-cliente", "X-Cliente")]
    [InlineData("Content-Type", null)]
    public void ReservedHeader_IsRefused_EvenFromAFixedValue(string name, string? authHeaderName)
    {
        var operation = new HttpToolInvocationShape("GET", "https://api.test", "/x", [Fixed(name, HttpToolParameterLocation.Header, "v")], false, authHeaderName);

        Assert.Null(HttpToolRequestBuilder.Build(operation, new JsonObject(), out var problem));
        Assert.Equal(HttpToolBuildProblem.ReservedHeader, problem);
    }

    [Fact]
    public void HeaderValueWithCrLf_IsRefused()
    {
        var operation = Operation("https://api.test", "/x", Fixed("X-Versao", HttpToolParameterLocation.Header, "sentinela-345\r\nHost: evil.test"));

        Assert.Null(HttpToolRequestBuilder.Build(operation, new JsonObject(), out var problem));
        Assert.Equal(HttpToolBuildProblem.HeaderValueInvalid, problem);
    }

    [Fact]
    public void Body_IsJsonInUtf8_InTheReceivedOrder()
    {
        var operation = new HttpToolInvocationShape("POST", "https://api.test", "/pedidos", [], HasBody: true, AuthHeaderName: null);
        var request = Build(operation, """{"body":{"z":1,"cidade":"São Paulo","a":[true]}}""");

        Assert.Equal("""{"z":1,"cidade":"São Paulo","a":[true]}""", Encoding.UTF8.GetString(request.Body!));
        Assert.Equal("POST", request.Method);
    }

    [Theory]
    [InlineData("pedidos")]
    [InlineData("/a/../b")]
    [InlineData("//evil.test")]
    [InlineData("/a%2Fb")]
    [InlineData("/{id")]
    public void SavedPathThatTheRulesRefuse_IsNotBuilt(string path)
    {
        Assert.Null(HttpToolRequestBuilder.Build(Operation("https://api.test", path), new JsonObject(), out var problem));
        Assert.Equal(HttpToolBuildProblem.PathInvalid, problem);
    }

    [Fact]
    public void BuiltUrl_StaysUnderTheBase()
    {
        Assert.True(HttpToolPathGuard.StaysUnderBase("https://api.test/v1", new Uri("https://api.test/v1/pedidos")));
        Assert.False(HttpToolPathGuard.StaysUnderBase("https://api.test/v1", new Uri("https://evil.test/v1/pedidos")));
        Assert.False(HttpToolPathGuard.StaysUnderBase("https://api.test/v1", new Uri("https://api.test:8443/v1/pedidos")));
        Assert.False(HttpToolPathGuard.StaysUnderBase("https://api.test/v1", new Uri("http://api.test/v1/pedidos")));
        Assert.False(HttpToolPathGuard.StaysUnderBase("https://api.test/v1", new Uri("https://api.test/v2/pedidos")));
        Assert.False(HttpToolPathGuard.StaysUnderBase("https://api.test/v1", new Uri("https://api.test/v1x")));
    }
}

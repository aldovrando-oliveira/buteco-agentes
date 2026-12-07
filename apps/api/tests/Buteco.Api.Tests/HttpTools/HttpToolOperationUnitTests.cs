using System.Text.Json;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Requests;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.OutboundAuth;
using Buteco.HttpToolContract;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// As regras da operação sem banco (change operacoes-de-ferramenta, D1, D4, D5, D6 e D7): verbo, nome da
/// função, descrição, limites, parâmetros, headers reservados (R3), valor fixo (R2), o subconjunto do body (R6)
/// e a regra do segredo na troca da URL base.
/// </summary>
public class HttpToolOperationUnitTests
{
    private static readonly HttpTool NoneTool = new("Pedidos", "", "https://api.test/v1", OutboundAuthType.None, null, null, null, 15, 8000);

    private static readonly HttpTool CustomHeaderTool = new("Pedidos", "", "https://api.test/v1", OutboundAuthType.CustomHeader, "cifrado", "X-Api-Key", null, 15, 8000);

    private static HttpToolOperationParameterRequest Param(string name, string location = "Query", string type = "String", string source = "Model", bool? required = null, string? fixedValue = null, bool? secret = null) =>
        new(name, location, type, source, required, null, fixedValue, secret);

    private static HttpToolOperationRequest Request(
        string method = "GET",
        string path = "/pedidos",
        string functionName = "buscar_pedidos",
        string description = "Busca pedidos.",
        IReadOnlyList<HttpToolOperationParameterRequest?>? parameters = null,
        string? body = null,
        string? timeout = null,
        string? responseMax = null) =>
        new(method, path, functionName, description, false,
            timeout is null ? null : JsonDocument.Parse(timeout).RootElement.Clone(),
            responseMax is null ? null : JsonDocument.Parse(responseMax).RootElement.Clone(),
            parameters ?? [],
            body is null ? null : JsonDocument.Parse(body).RootElement.Clone());

    private static (HttpToolOperationDraft? Draft, Dictionary<string, string[]> Errors) Validate(HttpToolOperationRequest request, HttpTool? tool = null, bool allowSecretWithoutValue = false)
    {
        var errors = new Dictionary<string, string[]>();
        var draft = HttpToolOperationRules.Validate(request, tool ?? NoneTool, allowSecretWithoutValue, errors);
        return (draft, errors);
    }

    private static string ErrorOf(HttpToolOperationRequest request, string field, HttpTool? tool = null)
    {
        var (draft, errors) = Validate(request, tool);
        Assert.Null(draft);
        Assert.True(errors.TryGetValue(field, out var messages), $"Sem erro em {field}: {string.Join("; ", errors.Select(error => error.Key))}");
        return messages![0];
    }

    // Verbo (D1; D4 da #340).

    [Theory]
    [InlineData("DELETE")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    [InlineData("")]
    public void Method_OutsideTheFour_IsRefused_WithoutPromisingSafety(string method)
    {
        var message = ErrorOf(Request(method: method), "method");

        Assert.Equal("O verbo precisa ser GET, POST, PUT ou PATCH.", message);
        Assert.DoesNotContain("segur", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Method_InAnyCase_IsUppercased() =>
        Assert.Equal("PATCH", Validate(Request(method: "patch")).Draft!.Method);

    // Nome da função (D4; V3 da #340).

    [Theory]
    [InlineData("buscar__pedido")]
    [InlineData("1_pedido")]
    [InlineData("-pedido")]
    [InlineData("buscar pedido")]
    [InlineData("pedido!")]
    [InlineData("pedído")]
    [InlineData("pedido\n")]
    [InlineData("")]
    public void FunctionName_Invalid_IsRefused(string name) =>
        Assert.NotNull(ErrorOf(Request(functionName: name), "functionName"));

    [Fact]
    public void FunctionName_Of65Characters_IsRefused_And64IsAccepted()
    {
        Assert.NotNull(ErrorOf(Request(functionName: new string('a', 65)), "functionName"));
        Assert.NotNull(Validate(Request(functionName: new string('a', 64))).Draft);
    }

    [Fact]
    public void FunctionName_DoubleUnderscore_SaysWhy() =>
        Assert.Equal(HttpToolOperationRules.FunctionNameDoubleUnderscoreMessage, ErrorOf(Request(functionName: "buscar__pedido"), "functionName"));

    [Theory]
    [InlineData("search_orders")]
    [InlineData("delegate_to_estoque")]
    [InlineData("_interno")]
    [InlineData("Buscar-Pedido_2")]
    public void FunctionName_KnowledgeAndDelegationPrefixes_AreAccepted(string name) =>
        Assert.NotNull(Validate(Request(functionName: name)).Draft);

    // Descrição e limites (D1).

    [Fact]
    public void Description_Blank_IsRefused_AndIsStoredTrimmed()
    {
        Assert.Equal(HttpToolOperationRules.FunctionDescriptionMissingMessage, ErrorOf(Request(description: "   "), "functionDescription"));
        Assert.Equal("Busca.", Validate(Request(description: "  Busca.  ")).Draft!.FunctionDescription);
    }

    [Fact]
    public void Limits_OutOfRange_AreRefused_AndAbsentAreNull()
    {
        var (_, errors) = Validate(Request(timeout: "31", responseMax: "999"));
        Assert.Contains("timeoutSeconds", errors.Keys);
        Assert.Contains("responseMaxCharacters", errors.Keys);
        Assert.Contains("timeoutSeconds", Validate(Request(timeout: "1.5")).Errors.Keys);
        Assert.Contains("timeoutSeconds", Validate(Request(timeout: "\"10\"")).Errors.Keys);

        var draft = Validate(Request()).Draft!;
        Assert.Null(draft.TimeoutSeconds);
        Assert.Null(draft.ResponseMaxCharacters);
        Assert.Equal(30, Validate(Request(timeout: "30", responseMax: "20000")).Draft!.TimeoutSeconds);
    }

    // Parâmetros (D5).

    [Fact]
    public void PathVariable_WithoutParameter_IsRefused() =>
        Assert.Contains("id", ErrorOf(Request(path: "/pedidos/{id}"), "path"));

    [Fact]
    public void PathParameter_WithoutVariable_IsRefused() =>
        Assert.NotNull(ErrorOf(Request(path: "/pedidos", parameters: [Param("id", "Path", required: true)]), "parameters[0].name"));

    [Fact]
    public void PathParameter_NotRequired_IsRefused_AndOmittedIsRequired()
    {
        Assert.Equal(HttpToolOperationRules.PathParameterRequiredMessage, ErrorOf(Request(path: "/pedidos/{id}", parameters: [Param("id", "Path", required: false)]), "parameters[0].required"));
        Assert.True(Validate(Request(path: "/pedidos/{id}", parameters: [Param("id", "Path")])).Draft!.Parameters[0].Required);
    }

    [Fact]
    public void ParameterNames_AreUnique_AndHeadersIgnoreCase()
    {
        Assert.NotNull(ErrorOf(Request(parameters: [Param("canal", "Query"), Param("canal", "Header")]), "parameters[1].name"));
        Assert.NotNull(ErrorOf(Request(parameters: [Param("X-Canal", "Header"), Param("x-canal", "Header")]), "parameters[1].name"));
    }

    [Fact]
    public void Parameter_NamedBody_IsRefused_OnlyWithABody()
    {
        const string body = """{"type":"object","properties":{"a":{"type":"string"}}}""";
        Assert.Equal(HttpToolOperationRules.BodyParameterNameMessage, ErrorOf(Request(method: "POST", parameters: [Param("body")], body: body), "parameters[0].name"));
        Assert.NotNull(Validate(Request(parameters: [Param("body")])).Draft);
    }

    [Theory]
    [InlineData("filter[status]")]
    [InlineData("a b")]
    [InlineData("")]
    [InlineData("ção")]
    public void ParameterName_OutsideTheSet_IsRefused(string name) =>
        Assert.Equal(HttpToolOperationRules.ParameterNameMessage, ErrorOf(Request(parameters: [Param(name)]), "parameters[0].name"));

    [Theory]
    [InlineData("location", "Corpo")]
    [InlineData("location", "2")]
    [InlineData("type", "Date")]
    [InlineData("source", "Agente")]
    public void ParameterEnums_AreReadOnlyByMemberName(string field, string value)
    {
        var parameter = field switch
        {
            "location" => Param("a", location: value),
            "type" => Param("a", type: value),
            _ => Param("a", source: value),
        };

        Assert.NotNull(ErrorOf(Request(parameters: [parameter]), $"parameters[0].{field}"));
    }

    // Headers reservados (R3): um caso por header, e o da autenticação customizada da Ferramenta.

    [Theory]
    [InlineData("Authorization")]
    [InlineData("Host")]
    [InlineData("Proxy-Authorization")]
    [InlineData("Cookie")]
    [InlineData("Content-Length")]
    [InlineData("Transfer-Encoding")]
    [InlineData("authorization")]
    [InlineData("cookie")]
    public void ReservedHeader_IsRefusedAsParameter(string header) =>
        Assert.NotNull(ErrorOf(Request(parameters: [Param(header, "Header")]), "parameters[0].name"));

    [Fact]
    public void ToolCustomAuthHeader_IsRefusedAsParameter_InAnyCase()
    {
        Assert.Equal(
            HttpToolOperationRules.ReservedHeaderMessage("x-api-key"),
            ErrorOf(Request(parameters: [Param("x-api-key", "Header")]), "parameters[0].name", CustomHeaderTool));
        Assert.NotNull(Validate(Request(parameters: [Param("X-Api-Key", "Header")]), NoneTool).Draft);
    }

    [Fact]
    public void OrdinaryHeader_IsAccepted() =>
        Assert.NotNull(Validate(Request(parameters: [Param("X-Canal", "Header")])).Draft);

    // Valor fixo (R2) e secreto (V7).

    [Fact]
    public void FixedHeader_WithCrLf_IsRefused_WithoutTheValue()
    {
        var message = ErrorOf(Request(parameters: [Param("X-Canal", "Header", source: "Fixed", fixedValue: "a\r\nHost: evil.test")]), "parameters[0].fixedValue");

        Assert.Equal(HttpToolOperationRules.HeaderValueMessage, message);
        Assert.DoesNotContain("evil", message);
    }

    [Fact]
    public void FixedHeader_OutsideAscii_IsRefused() =>
        Assert.NotNull(ErrorOf(Request(parameters: [Param("X-Cidade", "Header", source: "Fixed", fixedValue: "São Paulo")]), "parameters[0].fixedValue"));

    [Fact]
    public void FixedQuery_WithControl_IsRefused_AndAccentedTextIsAccepted()
    {
        Assert.Equal(HttpToolOperationRules.ControlValueMessage, ErrorOf(Request(parameters: [Param("cidade", source: "Fixed", fixedValue: "a\u0000b")]), "parameters[0].fixedValue"));
        Assert.NotNull(Validate(Request(parameters: [Param("cidade", source: "Fixed", fixedValue: "São Paulo")])).Draft);
    }

    [Theory]
    [InlineData("Integer", "dez")]
    [InlineData("Integer", "1.5")]
    [InlineData("Number", "vinte")]
    [InlineData("Boolean", "True")]
    [InlineData("Boolean", "1")]
    public void FixedValue_OutsideItsType_IsRefused_WithoutTheValue(string type, string value)
    {
        var message = ErrorOf(Request(parameters: [Param("p", type: type, source: "Fixed", fixedValue: value)]), "parameters[0].fixedValue");

        Assert.DoesNotContain(value, message);
    }

    [Theory]
    [InlineData("Integer", "-10")]
    [InlineData("Number", "2.5e3")]
    [InlineData("Boolean", "false")]
    public void FixedValue_OfItsType_IsAccepted(string type, string value) =>
        Assert.NotNull(Validate(Request(parameters: [Param("p", type: type, source: "Fixed", fixedValue: value)])).Draft);

    [Fact]
    public void Fixed_WithoutValue_IsRefused_AndIsAlwaysRequired()
    {
        Assert.Equal(HttpToolOperationRules.FixedValueMissingMessage, ErrorOf(Request(parameters: [Param("p", source: "Fixed")]), "parameters[0].fixedValue"));
        Assert.True(Validate(Request(parameters: [Param("p", source: "Fixed", required: false, fixedValue: "x")])).Draft!.Parameters[0].Required);
    }

    [Fact]
    public void Secret_WithoutValue_IsRefusedOnCreate_AndAcceptedWhenKeeping()
    {
        var request = Request(parameters: [Param("api_key", source: "Fixed", secret: true)]);

        Assert.Equal(HttpToolOperationRules.SecretValueMissingMessage, ErrorOf(request, "parameters[0].fixedValue"));
        var kept = Validate(request, allowSecretWithoutValue: true).Draft!.Parameters[0];
        Assert.True(kept.Secret);
        Assert.Null(kept.FixedValue);
    }

    [Fact]
    public void Secret_OnModelParameter_IsRefused() =>
        Assert.Equal(HttpToolOperationRules.SecretOnlyFixedMessage, ErrorOf(Request(parameters: [Param("p", secret: true)]), "parameters[0].secret"));

    // Body (D7; R6).

    private const string EditorBody = """
        {"type":"object","properties":{
          "itens":{"type":"array","description":"Itens.","items":{"type":"object","properties":{
            "produto":{"type":"string","maxLength":80},"quantidade":{"type":"integer","minimum":1}},"required":["produto"]}},
          "pagamento":{"type":"string","enum":["pix","cartao"]},
          "gorjeta":{"type":"number","minimum":0},
          "retirar":{"type":"boolean"},
          "tags":{"type":"array","items":{"type":"string"}},
          "entrega":{"type":"object","properties":{"rua":{"type":"string"}}}},
         "required":["itens"]}
        """;

    [Fact]
    public void Body_FromTheEditor_IsAccepted_AsItCame()
    {
        var draft = Validate(Request(method: "POST", body: EditorBody)).Draft!;

        Assert.Equal(JsonDocument.Parse(EditorBody).RootElement.GetRawText().Replace(" ", "").Replace("\n", "").Replace("\r", ""), draft.BodyText);
    }

    [Fact]
    public void Body_InGet_IsRefused() =>
        Assert.Equal(HttpToolOperationRules.BodyOnlyWithPayloadMethodsMessage, ErrorOf(Request(method: "GET", body: EditorBody), "body"));

    [Theory]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string","pattern":"^x"}}}""", "pattern")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"array","items":{"type":"integer"}}}}""", "items")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"array","items":{"type":"array","items":{"type":"string"}}}}}""", "items")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string","enum":[]}}}""", "enum")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string","enum":["x","x"]}}}""", "enum")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string"}},"required":["b"]}""", "required")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string","minimum":1}}}""", "minimum")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"integer","maxLength":1}}}""", "maxLength")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string","maxLength":-1}}}""", "maxLength")]
    [InlineData("""{"type":"object","properties":{"a":{"type":["string","null"]}}}""", "type")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string"}},"additionalProperties":false}""", "additionalProperties")]
    [InlineData("""{"$schema":"https://json-schema.org/draft/2020-12/schema","type":"object","properties":{"a":{"type":"string"}}}""", "$schema")]
    [InlineData("""{"type":"object","properties":{"a b":{"type":"string"}}}""", "a b")]
    public void Body_OutsideTheSubset_IsRefused_SayingWhereAndWhy(string body, string expectedInMessage)
    {
        var message = ErrorOf(Request(method: "POST", body: body), "body");

        Assert.StartsWith("body", message);
        Assert.Contains(expectedInMessage, message);
    }

    [Theory]
    [InlineData("""{"type":"object","properties":{}}""")]
    [InlineData("""{"type":"string"}""")]
    [InlineData("""[]""")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string"},"a":{"type":"integer"}}}""")]
    public void Body_NotAnObjectSchema_IsRefused(string body) =>
        Assert.NotNull(ErrorOf(Request(method: "POST", body: body), "body"));

    [Fact]
    public void Body_DeeperThanFiveObjects_IsRefused()
    {
        var deep = """{"type":"string"}""";
        for (var level = 0; level < 5; level++)
        {
            deep = """{"type":"object","properties":{"n":""" + deep + "}}";
        }

        // Raiz + 5 níveis de objeto aninhado = 6.
        Assert.Contains("5 níveis", ErrorOf(Request(method: "POST", body: """{"type":"object","properties":{"n":""" + deep + "}}"), "body"));
        Assert.NotNull(Validate(Request(method: "POST", body: deep)).Draft);
    }

    [Fact]
    public void Body_WithMoreThanAHundredFields_IsRefused()
    {
        var fields = string.Join(",", Enumerable.Range(0, 101).Select(index => $"\"c{index}\":{{\"type\":\"string\"}}"));

        Assert.Contains("100", ErrorOf(Request(method: "POST", body: """{"type":"object","properties":{""" + fields + "}}"), "body"));
    }

    // A regra do segredo na troca da URL base (D6): a da credencial, com a exceção do Admin da #324.

    [Fact]
    public void KeepsFixedSecrets_OnBothBranches()
    {
        Assert.True(OutboundCredentialBinding.KeepsFixedSecrets("https://a.test/v1", "https://b.test/v1", keepWhenDestinationChanges: true));
        Assert.False(OutboundCredentialBinding.KeepsFixedSecrets("https://a.test/v1", "https://b.test/v1", keepWhenDestinationChanges: false));
        Assert.True(OutboundCredentialBinding.KeepsFixedSecrets("https://a.test/v1", " https://a.test/v1 ", keepWhenDestinationChanges: false));
    }

    // A extração de OutboundAuthHeaderRules (D5) não muda a regra da credencial.

    [Theory]
    [InlineData("Authorization", true, null)]
    [InlineData("Host", true, "O header Host é controlado pelo protocolo e não pode levar a credencial.")]
    [InlineData("Mcp-Chave", true, "Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.")]
    [InlineData("Mcp-Chave", false, null)]
    [InlineData("Content-Type", false, "O header Content-Type não pode ser usado em uma requisição (é um header de conteúdo ou de controle do .NET).")]
    public void CredentialHeaderRule_IsUnchanged(string name, bool reserveMcpPrefix, string? expected) =>
        Assert.Equal(expected, OutboundAuthHeaderRules.ValidateHeaderName(name, reserveMcpPrefix));

    [Fact]
    public void Projection_OfADraft_UsesOnlyModelParameters()
    {
        var draft = Validate(Request(parameters: [Param("cidade"), Param("api_key", source: "Fixed", fixedValue: "segredo", secret: true)])).Draft!;

        var text = HttpToolFunctionProjection.Project(draft.ToShape()).ToJson().ToJsonString();

        Assert.Contains("cidade", text);
        Assert.DoesNotContain("api_key", text);
        Assert.DoesNotContain("segredo", text);
    }
}

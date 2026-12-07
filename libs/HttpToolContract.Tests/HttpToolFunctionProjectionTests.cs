using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Buteco.HttpToolContract.Tests;

// Os casos de ouro da projeção (change operacoes-de-ferramenta, D8): cada arquivo de Golden/ tem a
// operação de entrada e a função esperada, e a comparação é texto a texto depois de serializar, com a
// ordem das chaves fazendo parte do caso.
public class HttpToolFunctionProjectionTests
{
    public static readonly JsonSerializerOptions ShapeOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions TextOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static TheoryData<string> GoldenCases()
    {
        var cases = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(GoldenDirectory(), "*.json").Order(StringComparer.Ordinal))
        {
            cases.Add(Path.GetFileNameWithoutExtension(file));
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(GoldenCases))]
    public void Projection_IsTheGoldenOutput(string name)
    {
        var (input, expected) = ReadGolden(name);

        var actual = HttpToolFunctionProjection.Project(input).ToJson();

        Assert.Equal(expected.ToJsonString(TextOptions), actual.ToJsonString(TextOptions));
    }

    [Fact]
    public void GoldenCases_CoverTheSixShapesOfTheDesign()
    {
        var names = GoldenCases().Cast<object[]>().Select(row => (string)row[0]).ToList();

        Assert.Equal(
            ["body-aninhado", "confirmacao-na-descricao", "fixos-excluidos", "path-query-header-no-topo", "sem-parametro-do-modelo", "so-parametros-do-modelo"],
            names);
    }

    [Fact]
    public void FixedParameters_NeverAppearInTheSchema()
    {
        var operation = new HttpToolOperationShape(
            "listar",
            "Lista.",
            false,
            [
                new("X-Canal", HttpToolParameterLocation.Header, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, "canal"),
                new("api_key", HttpToolParameterLocation.Query, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, null),
                new("cidade", HttpToolParameterLocation.Query, HttpToolParameterType.String, HttpToolParameterSource.Model, true, null),
            ],
            null);

        var text = HttpToolFunctionProjection.Project(operation).ToJson().ToJsonString();

        Assert.DoesNotContain("X-Canal", text);
        Assert.DoesNotContain("api_key", text);
        Assert.Contains("cidade", text);
    }

    [Fact]
    public void Projection_NeverEmitsJsonSchemaDialect()
    {
        var body = JsonNode.Parse("""{"type":"object","properties":{"a":{"type":"string"}}}""");
        var operation = new HttpToolOperationShape("criar", "Cria.", false, [], body);

        var text = HttpToolFunctionProjection.Project(operation).ToJson().ToJsonString();

        Assert.DoesNotContain("$schema", text);
    }

    [Fact]
    public void Projection_DoesNotChangeTheStoredBody()
    {
        var body = JsonNode.Parse("""{"type":"object","properties":{"a":{"type":"object","properties":{"b":{"type":"string"}}}}}""")!;
        var before = body.ToJsonString();

        HttpToolFunctionProjection.Project(new HttpToolOperationShape("criar", "Cria.", false, [], body));

        Assert.Equal(before, body.ToJsonString());
    }

    public static (HttpToolOperationShape Input, JsonNode Expected) ReadGolden(string name)
    {
        var root = JsonNode.Parse(File.ReadAllText(Path.Combine(GoldenDirectory(), name + ".json")))!;
        var input = root["input"].Deserialize<HttpToolOperationShape>(ShapeOptions)!;
        return (input, root["expected"]!);
    }

    private static string GoldenDirectory() => Path.Combine(AppContext.BaseDirectory, "Golden");
}

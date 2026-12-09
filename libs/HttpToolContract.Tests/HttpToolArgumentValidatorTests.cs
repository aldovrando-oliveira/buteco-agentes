using System.Text.Json;
using System.Text.Json.Nodes;

namespace Buteco.HttpToolContract.Tests;

/// <summary>
/// A conferência dos argumentos e o texto de argumento inválido (change execucao-de-ferramentas, D8). O texto
/// é afirmado exato; nenhum valor recebido nem nome não declarado aparece nele.
/// </summary>
public class HttpToolArgumentValidatorTests
{
    private static readonly HttpToolParameterShape[] Parameters =
    [
        new("id", HttpToolParameterLocation.Path, HttpToolParameterType.String, HttpToolParameterSource.Model, true, null),
        new("pagina", HttpToolParameterLocation.Query, HttpToolParameterType.Integer, HttpToolParameterSource.Model, false, null),
        new("X-Cliente", HttpToolParameterLocation.Header, HttpToolParameterType.String, HttpToolParameterSource.Model, false, null),
        new("ativo", HttpToolParameterLocation.Query, HttpToolParameterType.Boolean, HttpToolParameterSource.Model, false, null),
        new("tenant", HttpToolParameterLocation.Query, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, null),
    ];

    private const string Body = """
        {
          "type": "object",
          "properties": {
            "nome": { "type": "string", "maxLength": 10 },
            "tipo": { "type": "string", "enum": ["pf", "pj"] },
            "quantidade": { "type": "integer", "minimum": 1 },
            "preco": { "type": "number", "minimum": 0.5 },
            "itens": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": { "sku": { "type": "string" }, "qtd": { "type": "integer", "minimum": 1 } },
                "required": ["sku"]
              }
            },
            "tags": { "type": "array", "items": { "type": "string" } }
          },
          "required": ["nome", "tipo"]
        }
        """;

    private static readonly HttpToolFunctionDefinition Definition = HttpToolFunctionProjection.Project(
        new HttpToolOperationShape("criar_pedido", "Cria um pedido.", false, Parameters, JsonNode.Parse(Body)));

    private static IReadOnlyList<HttpToolArgumentProblem> Validate(string arguments) =>
        HttpToolArgumentValidator.Validate(Definition.Parameters, Parameters, JsonNode.Parse(arguments)!.AsObject());

    private static string Text(string arguments) => HttpToolModelText.InvalidArguments(Definition.Name, Validate(arguments));

    [Fact]
    public void ValidArguments_HaveNoProblem() =>
        Assert.Empty(Validate("""{"id":"42","pagina":2,"X-Cliente":"abc","ativo":true,"body":{"nome":"Ana","tipo":"pf","quantidade":1,"preco":0.5,"itens":[{"sku":"a","qtd":3}],"tags":["x"]}}"""));

    [Fact]
    public void OptionalNull_IsTreatedAsAbsent() =>
        Assert.Empty(Validate("""{"id":"42","pagina":null,"body":{"nome":"Ana","tipo":"pf"}}"""));

    [Fact]
    public void MaxLength_SaysTheLimit_WithoutTheValue()
    {
        var text = Text("""{"id":"42","body":{"nome":"12sentinela-arg","tipo":"pf"}}""");

        Assert.Equal(
            "Argumentos inválidos para criar_pedido; nenhuma requisição foi feita. Corrija e chame de novo:\n" +
            "- body.nome: no máximo 10 caracteres",
            text);
        Assert.DoesNotContain("sentinela-arg", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Enum_Minimum_AndRequired_OneLineEach_InSchemaOrder()
    {
        var problems = Validate("""{"pagina":2,"body":{"nome":"Ana","tipo":"sentinela-enum","quantidade":0}}""");

        Assert.Equal(
            [
                new HttpToolArgumentProblem("id", "obrigatório"),
                new HttpToolArgumentProblem("body.tipo", "deve ser um de: pf, pj"),
                new HttpToolArgumentProblem("body.quantidade", "deve ser no mínimo 1"),
            ],
            problems);
        Assert.DoesNotContain("sentinela-enum", Text("""{"body":{"nome":"Ana","tipo":"sentinela-enum"}}"""), StringComparison.Ordinal);
    }

    [Fact]
    public void Undeclared_ListsTheSchemaNames_WithoutTheUndeclaredName()
    {
        var text = Text("""{"id":"42","sentinela_extra":"x","body":{"nome":"Ana","tipo":"pf","sentinela_dentro":1}}""");

        Assert.Equal(
            "Argumentos inválidos para criar_pedido; nenhuma requisição foi feita. Corrija e chame de novo:\n" +
            "- body: há argumento não declarado; use só: nome, tipo, quantidade, preco, itens, tags\n" +
            "- argumentos: há argumento não declarado; use só: id, pagina, X-Cliente, ativo, body",
            text);
        Assert.DoesNotContain("sentinela", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"id":"42","pagina":"5","body":{"nome":"a","tipo":"pf"}}""", "pagina", "deve ser integer")]
    [InlineData("""{"id":"42","pagina":2.5,"body":{"nome":"a","tipo":"pf"}}""", "pagina", "deve ser integer")]
    [InlineData("""{"id":42,"body":{"nome":"a","tipo":"pf"}}""", "id", "deve ser string")]
    [InlineData("""{"id":"42","ativo":"true","body":{"nome":"a","tipo":"pf"}}""", "ativo", "deve ser boolean")]
    [InlineData("""{"id":"42","body":"texto"}""", "body", "deve ser object")]
    [InlineData("""{"id":"42","body":{"nome":"a","tipo":"pf","itens":{}}}""", "body.itens", "deve ser array")]
    [InlineData("""{"id":"42","body":{"nome":"a","tipo":"pf","preco":"1"}}""", "body.preco", "deve ser number")]
    public void WrongType_SaysTheType(string arguments, string path, string rule) =>
        Assert.Equal([new HttpToolArgumentProblem(path, rule)], Validate(arguments));

    [Fact]
    public void IntegerWithZeroFraction_IsAnInteger() =>
        Assert.Empty(Validate("""{"id":"42","pagina":2.0,"body":{"nome":"a","tipo":"pf"}}"""));

    [Fact]
    public void NestedArrayPath_HasTheIndex() =>
        Assert.Equal(
            [
                new HttpToolArgumentProblem("body.itens[1].sku", "obrigatório"),
                new HttpToolArgumentProblem("body.itens[2].qtd", "deve ser no mínimo 1"),
                new HttpToolArgumentProblem("body.tags[0]", "deve ser string"),
            ],
            Validate("""{"id":"42","body":{"nome":"a","tipo":"pf","itens":[{"sku":"a"},{"qtd":1},{"sku":"c","qtd":0}],"tags":[1]}}"""));

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    public void PathValue_EmptyOrDotSegment_IsRefused(string value) =>
        Assert.Equal(
            [new HttpToolArgumentProblem("id", "não pode ser vazio, '.' nem '..'")],
            Validate($$$"""{"id":{{{JsonSerializer.Serialize(value)}}},"body":{"nome":"a","tipo":"pf"}}"""));

    [Fact]
    public void HeaderValueWithCrLf_IsRefused_WithoutTheValue()
    {
        var text = Text("""{"id":"42","X-Cliente":"sentinela-345\r\nX-Injetado: 1","body":{"nome":"a","tipo":"pf"}}""");

        Assert.EndsWith("\n- X-Cliente: tem caractere não permitido em header", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sentinela-345", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FixedParameter_IsNotAnArgument()
    {
        var text = Text("""{"id":"42","tenant":"sentinela-fixo","body":{"nome":"a","tipo":"pf"}}""");

        Assert.Contains("- argumentos: há argumento não declarado", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sentinela-fixo", text, StringComparison.Ordinal);
    }

    [Fact]
    public void MoreThanTenProblems_ShowsTenLines_AndTheRest()
    {
        var items = string.Join(",", Enumerable.Range(0, 12).Select(_ => "{}"));
        var text = Text($$$"""{"id":"42","body":{"nome":"a","tipo":"pf","itens":[{{{items}}}]}}""");
        var lines = text.Split('\n');

        Assert.Equal(12, lines.Length);
        Assert.Equal("- body.itens[9].sku: obrigatório", lines[10]);
        Assert.Equal("- e mais 2 problemas", lines[11]);
    }

    [Fact]
    public void ArgumentsFromTheAdapter_BecomeJson()
    {
        using var document = JsonDocument.Parse("""{"id":"42","pagina":3}""");
        var arguments = HttpToolArguments.ToJsonObject(new Dictionary<string, object?>
        {
            ["id"] = document.RootElement.GetProperty("id"),
            ["pagina"] = 3,
            ["ativo"] = null,
            ["body"] = JsonNode.Parse("""{"nome":"a","tipo":"pf"}"""),
        });

        Assert.NotNull(arguments);
        Assert.Empty(HttpToolArgumentValidator.Validate(Definition.Parameters, Parameters, arguments!));
        Assert.Equal("3", HttpToolArguments.ScalarText(arguments!["pagina"]));
    }

    [Fact]
    public void ArgumentWithRepeatedKey_CannotBeRead()
    {
        using var document = JsonDocument.Parse("""{"body":{"nome":"a","nome":"b"}}""");
        Assert.Null(HttpToolArguments.ToJsonObject(new Dictionary<string, object?> { ["body"] = document.RootElement.GetProperty("body") }));
    }
}

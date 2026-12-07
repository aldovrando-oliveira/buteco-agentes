using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.HttpTools;

// As operações da Ferramenta pela API real (change operacoes-de-ferramenta; spec http-tool-operation-catalog e o
// cenário novo de route-roles). Arquivos da mesma classe parcial, para não subir outro contêiner.
public partial class HttpToolCatalogTests
{
    private static Dictionary<string, object?> Parameter(string name, string location = "Query", string type = "String", string source = "Model", bool? required = null, string? fixedValue = null, bool? secret = null, string? description = null) => new()
    {
        ["name"] = name,
        ["location"] = location,
        ["type"] = type,
        ["source"] = source,
        ["required"] = required,
        ["description"] = description,
        ["fixedValue"] = fixedValue,
        ["secret"] = secret,
    };

    private static Dictionary<string, object?> Operation(
        string method = "GET",
        string path = "/pedidos",
        string functionName = "buscar_pedidos",
        string description = "Busca pedidos.",
        IReadOnlyList<Dictionary<string, object?>>? parameters = null,
        object? body = null,
        bool askConfirmation = false,
        int? timeoutSeconds = null,
        int? responseMaxCharacters = null) => new()
    {
        ["method"] = method,
        ["path"] = path,
        ["functionName"] = functionName,
        ["functionDescription"] = description,
        ["askConfirmation"] = askConfirmation,
        ["timeoutSeconds"] = timeoutSeconds,
        ["responseMaxCharacters"] = responseMaxCharacters,
        ["parameters"] = parameters ?? [],
        ["body"] = body,
    };

    private static readonly JsonElement OrderBody = JsonDocument.Parse("""
        {"type":"object","properties":{
          "itens":{"type":"array","description":"Itens do pedido.","items":{"type":"object","properties":{
            "produto":{"type":"string","maxLength":80},"quantidade":{"type":"integer","minimum":1}},"required":["produto","quantidade"]}},
          "pagamento":{"type":"string","enum":["pix","cartao","dinheiro"]},
          "retirar":{"type":"boolean"},
          "tags":{"type":"array","items":{"type":"string"}},
          "observacao":{"type":"string","description":"Observação do cliente.","maxLength":280}},
         "required":["itens","pagamento"]}
        """).RootElement.Clone();

    private static Dictionary<string, object?> CompleteOperation(string functionName = "criar_pedido") => Operation(
        method: "POST",
        path: "/lojas/{lojaId}/pedidos",
        functionName: functionName,
        description: "Cria um pedido de delivery.",
        parameters:
        [
            Parameter("lojaId", "Path", description: "Loja."),
            Parameter("canal", "Query", required: true, description: "Canal de venda."),
            Parameter("X-Idioma", "Header", description: "Idioma."),
            Parameter("X-Origem", "Header", source: "Fixed", fixedValue: "whatsapp"),
        ],
        body: OrderBody);

    private static async Task<JsonElement> CreateOperationAsync(HttpClient client, Guid toolId, Dictionary<string, object?> body)
    {
        var response = await client.PostAsJsonAsync($"/http-tools/{toolId}/operations", body);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private async Task<HttpToolOperation?> ReadOperationAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().HttpToolOperations.AsNoTracking().SingleOrDefaultAsync(operation => operation.Id == id);
    }

    private async Task<int> CountOperationsAsync(Guid toolId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().HttpToolOperations.CountAsync(operation => operation.HttpToolId == toolId);
    }

    [Fact]
    public async Task Operator_CreatesACompleteOperation_AndGetReturnsTheSameFields()
    {
        var tool = await CreateAsync(await AdminAsync(), NoneBody("Operação completa"));
        var @operator = await OperatorAsync();

        var created = await CreateOperationAsync(@operator, IdOf(tool), CompleteOperation());
        var fetched = await @operator.GetFromJsonAsync<JsonElement>($"/http-tools/{IdOf(tool)}/operations/{created.GetProperty("id").GetGuid()}");

        Assert.Equal(created.GetRawText(), fetched.GetRawText());
        Assert.Equal("POST", fetched.GetProperty("method").GetString());
        Assert.Equal("/lojas/{lojaId}/pedidos", fetched.GetProperty("path").GetString());
        Assert.Equal(4, fetched.GetProperty("parameters").GetArrayLength());
        Assert.Equal("whatsapp", fetched.GetProperty("parameters")[3].GetProperty("fixedValue").GetString());
        Assert.Equal("Path", fetched.GetProperty("parameters")[0].GetProperty("location").GetString());
        Assert.True(fetched.GetProperty("parameters")[0].GetProperty("required").GetBoolean());
        // O body volta igual ao enviado, com a ordem dos campos (json, e não jsonb, D7).
        Assert.Equal(JsonNode.Parse(OrderBody.GetRawText())!.ToJsonString(), JsonNode.Parse(fetched.GetProperty("body").GetRawText())!.ToJsonString());
        Assert.Equal(JsonValueKind.Null, fetched.GetProperty("timeoutSeconds").ValueKind);
    }

    [Fact]
    public async Task OperationOfAnotherTool_IsNotFound_AndUnknownToolIsNotFound()
    {
        var admin = await AdminAsync();
        var toolA = await CreateAsync(admin, NoneBody("A"));
        var toolB = await CreateAsync(admin, NoneBody("B"));
        var operation = await CreateOperationAsync(admin, IdOf(toolB), Operation());
        var operationId = operation.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/http-tools/{IdOf(toolA)}/operations/{operationId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/http-tools/{IdOf(toolA)}/operations/{operationId}/preview")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/http-tools/{IdOf(toolA)}/operations/{operationId}", Operation())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/http-tools/{IdOf(toolA)}/operations/{operationId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/http-tools/{Guid.NewGuid()}/operations")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync($"/http-tools/{Guid.NewGuid()}/operations", Operation())).StatusCode);
        Assert.NotNull(await ReadOperationAsync(operationId));
    }

    [Fact]
    public async Task InactiveTool_StaysEditable_WithItsOperations()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Inativa"));
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/http-tools/{IdOf(tool)}/deactivate", null)).StatusCode);
        var @operator = await OperatorAsync();

        var operation = await CreateOperationAsync(@operator, IdOf(tool), Operation());
        var update = await @operator.PutAsJsonAsync($"/http-tools/{IdOf(tool)}/operations/{operation.GetProperty("id").GetGuid()}", Operation(description: "Outra descrição."));

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.False((await ReadPersistedAsync(IdOf(tool)))!.IsActive);
    }

    [Fact]
    public async Task List_IsOrderedByCreation()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Lista"));
        var first = await CreateOperationAsync(admin, IdOf(tool), Operation(functionName: "primeira", path: "/um"));
        var second = await CreateOperationAsync(admin, IdOf(tool), Operation(functionName: "segunda", path: "/dois"));

        var list = await (await ReaderAsync()).GetFromJsonAsync<JsonElement>($"/http-tools/{IdOf(tool)}/operations");

        Assert.Equal(
            [first.GetProperty("id").GetGuid(), second.GetProperty("id").GetGuid()],
            list.EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray());
    }

    [Fact]
    public async Task RepeatedFunctionName_OrMethodAndPath_IsAConflict_AndAnotherToolMayRepeat()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Conflito"));
        var other = await CreateAsync(admin, NoneBody("Outra"));
        await CreateOperationAsync(admin, IdOf(tool), Operation(functionName: "buscar", path: "/a"));

        var sameName = await admin.PostAsJsonAsync($"/http-tools/{IdOf(tool)}/operations", Operation(functionName: "buscar", path: "/b"));
        var samePath = await admin.PostAsJsonAsync($"/http-tools/{IdOf(tool)}/operations", Operation(functionName: "outra", path: "/a"));
        var otherCase = await admin.PostAsJsonAsync($"/http-tools/{IdOf(tool)}/operations", Operation(functionName: "Buscar", path: "/A"));

        Assert.Equal(HttpStatusCode.Conflict, sameName.StatusCode);
        Assert.Equal("Esta Ferramenta já tem uma função com este nome.", (await sameName.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Conflict, samePath.StatusCode);
        Assert.Equal("Esta Ferramenta já tem uma operação com o mesmo verbo e o mesmo path.", (await samePath.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Created, otherCase.StatusCode);
        Assert.Equal(2, await CountOperationsAsync(IdOf(tool)));
        await CreateOperationAsync(admin, IdOf(other), Operation(functionName: "buscar", path: "/a"));
    }

    [Fact]
    public async Task Delete_IsReal_AndFreesTheNameAndThePath()
    {
        var @operator = await OperatorAsync();
        var tool = await CreateAsync(await AdminAsync(), NoneBody("Exclusão"));
        var operation = await CreateOperationAsync(@operator, IdOf(tool), Operation(functionName: "buscar", path: "/a"));
        var operationId = operation.GetProperty("id").GetGuid();

        var deleted = await @operator.DeleteAsync($"/http-tools/{IdOf(tool)}/operations/{operationId}");
        var again = await @operator.DeleteAsync($"/http-tools/{IdOf(tool)}/operations/{operationId}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Null(await ReadOperationAsync(operationId));
        await CreateOperationAsync(@operator, IdOf(tool), Operation(functionName: "buscar", path: "/a"));
    }

    [Fact]
    public async Task Limits_AbsentInheritTheTool_AndPutWithoutThemInheritsAgain()
    {
        var admin = await AdminAsync();
        var toolBody = NoneBody("Limites");
        toolBody["defaultTimeoutSeconds"] = 20;
        toolBody["responseMaxCharacters"] = 5000;
        var tool = await CreateAsync(admin, toolBody);
        var operation = await CreateOperationAsync(admin, IdOf(tool), Operation(timeoutSeconds: 10));
        var operationId = operation.GetProperty("id").GetGuid();
        Assert.Equal(10, operation.GetProperty("timeoutSeconds").GetInt32());

        var updated = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}/operations/{operationId}", Operation());
        var preview = await admin.GetFromJsonAsync<JsonElement>($"/http-tools/{IdOf(tool)}/operations/{operationId}/preview");

        Assert.Equal(JsonValueKind.Null, (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("timeoutSeconds").ValueKind);
        Assert.Equal(20, preview.GetProperty("request").GetProperty("timeoutSeconds").GetInt32());
        Assert.Equal(5000, preview.GetProperty("request").GetProperty("responseMaxCharacters").GetInt32());
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync($"/http-tools/{IdOf(tool)}/operations", Operation(functionName: "x", path: "/x", timeoutSeconds: 31)), "timeoutSeconds");
    }

    [Fact]
    public async Task InvalidOperations_Answer400_AndNothingIsWritten()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Inválidas"));
        var url = $"/http-tools/{IdOf(tool)}/operations";

        var delete = await admin.PostAsJsonAsync(url, Operation(method: "DELETE"));
        await AssertFieldErrorAsync(delete, "method", "O verbo precisa ser GET, POST, PUT ou PATCH.");
        Assert.DoesNotContain("segur", await delete.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync(url, Operation(path: "//evil.test/a")), "path");
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync(url, Operation(path: "/a%2Fb")), "path");
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync(url, Operation(functionName: "buscar__pedido")), "functionName");
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync(url, Operation(description: "  ")), "functionDescription");
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync(url, Operation(path: "/pedidos/{id}")), "path");
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync(url, Operation(parameters: [Parameter("Cookie", "Header")])), "parameters[0].name");
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync(url, Operation(body: OrderBody)), "body");
        Assert.Equal(0, await CountOperationsAsync(IdOf(tool)));
    }

    [Theory]
    [InlineData("/pedidos.json", true)]
    [InlineData("/v1.2/clientes", true)]
    [InlineData("/.well-known/config", true)]
    [InlineData("/.", false)]
    [InlineData("/a/..", false)]
    public async Task DotSegments_AreRefusedOnlyWhole(string path, bool accepted)
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Pontos"));

        var response = await admin.PostAsJsonAsync($"/http-tools/{IdOf(tool)}/operations", Operation(path: path));

        Assert.Equal(accepted ? HttpStatusCode.Created : HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CustomAuthHeader_OfTheTool_IsRefusedAsParameter()
    {
        var admin = await AdminAsync();
        var body = BearerBody("credencial-x", "Header customizado");
        body["authType"] = "CustomHeader";
        body["authHeaderName"] = "X-Api-Key";
        var tool = await CreateAsync(admin, body);

        await AssertFieldErrorAsync(
            await admin.PostAsJsonAsync($"/http-tools/{IdOf(tool)}/operations", Operation(parameters: [Parameter("x-api-key", "Header")])),
            "parameters[0].name");
    }

    [Fact]
    public void OperationForeignKey_IsRestrict()
    {
        using var scope = factory.Services.CreateScope();
        var entity = scope.ServiceProvider.GetRequiredService<AppDbContext>().Model.FindEntityType(typeof(HttpToolOperation))!;

        var foreignKey = Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(HttpTool), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
    }

    // route-roles: "Operações da Ferramenta por papel".
    [Fact]
    public async Task OperationRoutes_ByRole()
    {
        var tool = await CreateAsync(await AdminAsync(), NoneBody("Papéis"));
        var url = $"/http-tools/{IdOf(tool)}/operations";
        var reader = await ReaderAsync();

        foreach (var client in new[] { await AdminAsync(), await OperatorAsync(), reader })
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Created, (await (await AdminAsync()).PostAsJsonAsync(url, Operation(functionName: "pelo_admin", path: "/admin"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await (await OperatorAsync()).PostAsJsonAsync(url, Operation(functionName: "pelo_operador", path: "/operador"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync(url, Operation(functionName: "pelo_leitor", path: "/leitor"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync($"{url}/preview", Operation())).StatusCode);
        Assert.Equal(2, await CountOperationsAsync(IdOf(tool)));
    }
}

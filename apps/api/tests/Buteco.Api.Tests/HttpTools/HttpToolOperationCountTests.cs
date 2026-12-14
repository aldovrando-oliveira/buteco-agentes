using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// <c>operationCount</c> na resposta da Ferramenta (change telas-catalogo-de-ferramentas, D4; spec
/// http-tool-catalog, "Listagem e consulta de Ferramentas"): a fonte da coluna "Endpoints" da lista do painel.
/// Na lista, a contagem sai da mesma consulta que lê as Ferramentas; o caso do SQL emitido prova isso sobre a
/// consulta de produção, e não sobre uma remontada no teste (convenção 11).
/// </summary>
public class HttpToolOperationCountTests(ApiFactoryFixture factory) : IClassFixture<ApiFactoryFixture>
{
    private async Task<HttpClient> AdminAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin)).Client;

    private async Task<HttpClient> OperatorAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Operator, UserRoleText.Operator)).Client;

    private async Task<HttpClient> ReaderAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Reader, UserRoleText.Reader)).Client;

    private static async Task<Guid> CreateToolAsync(HttpClient admin, string name)
    {
        var response = await admin.PostAsJsonAsync("/http-tools/", new Dictionary<string, object?>
        {
            ["name"] = name,
            ["baseUrl"] = "https://pedidos.exemplo.test/api",
            ["authType"] = "None",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        // O cadastro também traz a contagem: uma Ferramenta nova não tem operação.
        Assert.Equal(0, created.GetProperty("operationCount").GetInt32());
        return created.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateOperationAsync(HttpClient client, Guid toolId, string functionName)
    {
        var response = await client.PostAsJsonAsync($"/http-tools/{toolId}/operations", new Dictionary<string, object?>
        {
            ["method"] = "GET",
            ["path"] = $"/{functionName}",
            ["functionName"] = functionName,
            ["functionDescription"] = "Busca pedidos.",
            ["parameters"] = Array.Empty<object>(),
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static JsonElement ById(JsonElement list, Guid id) =>
        list.EnumerateArray().Single(tool => tool.GetProperty("id").GetGuid() == id);

    [Fact]
    public async Task List_CarriesTheOperationCountOfEachTool()
    {
        var admin = await AdminAsync();
        var empty = await CreateToolAsync(admin, "Sem operação");
        var withTwo = await CreateToolAsync(admin, "Com duas");
        await CreateOperationAsync(admin, withTwo, "buscar_pedidos");
        await CreateOperationAsync(admin, withTwo, "buscar_lojas");

        var list = await (await ReaderAsync()).GetFromJsonAsync<JsonElement>("/http-tools/");

        Assert.Equal(0, ById(list, empty).GetProperty("operationCount").GetInt32());
        Assert.Equal(2, ById(list, withTwo).GetProperty("operationCount").GetInt32());
    }

    [Fact]
    public async Task Detail_FollowsTheCreationAndTheDeletionOfAnOperation()
    {
        var admin = await AdminAsync();
        var operatorClient = await OperatorAsync();
        var toolId = await CreateToolAsync(admin, "Detalhe");
        var first = await CreateOperationAsync(operatorClient, toolId, "primeira");
        await CreateOperationAsync(operatorClient, toolId, "segunda");

        var withTwo = await operatorClient.GetFromJsonAsync<JsonElement>($"/http-tools/{toolId}");
        Assert.Equal(2, withTwo.GetProperty("operationCount").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await operatorClient.DeleteAsync($"/http-tools/{toolId}/operations/{first}")).StatusCode);

        var withOne = await operatorClient.GetFromJsonAsync<JsonElement>($"/http-tools/{toolId}");
        Assert.Equal(1, withOne.GetProperty("operationCount").GetInt32());
    }

    [Fact]
    public async Task WriteResponses_CarryTheCount()
    {
        var admin = await AdminAsync();
        var operatorClient = await OperatorAsync();
        var toolId = await CreateToolAsync(admin, "Escritas");
        await CreateOperationAsync(admin, toolId, "um");
        await CreateOperationAsync(admin, toolId, "dois");
        await CreateOperationAsync(admin, toolId, "tres");

        var updated = await operatorClient.PutAsJsonAsync($"/http-tools/{toolId}", new Dictionary<string, object?>
        {
            ["name"] = "Escritas renomeada",
            ["baseUrl"] = "https://pedidos.exemplo.test/api",
            ["authType"] = "None",
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(3, (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("operationCount").GetInt32());

        var deactivated = await operatorClient.PostAsync($"/http-tools/{toolId}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.Equal(3, (await deactivated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("operationCount").GetInt32());

        var activated = await operatorClient.PostAsync($"/http-tools/{toolId}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        Assert.Equal(3, (await activated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("operationCount").GetInt32());
    }

    // A metade sobre o SQL de produção: a lista lê http_tools e http_tool_operations num comando só. Com uma
    // consulta de contagem por Ferramenta, haveria cinco comandos sobre http_tool_operations.
    [Fact]
    public async Task List_CountsInASingleQuery()
    {
        var admin = await AdminAsync();
        for (var index = 0; index < 5; index++)
        {
            var toolId = await CreateToolAsync(admin, $"Consulta única {index}");
            await CreateOperationAsync(admin, toolId, $"funcao_{index}");
        }

        var reader = await ReaderAsync();
        var commands = await factory.SqlCapture.CaptureAsync(async () =>
        {
            (await reader.GetAsync("/http-tools/")).EnsureSuccessStatusCode();
        });

        var touchingOperations = commands.Where(command => command.Contains("http_tool_operations", StringComparison.Ordinal)).ToList();
        Assert.Single(touchingOperations);
        Assert.Contains("http_tools", touchingOperations[0], StringComparison.Ordinal);
    }
}

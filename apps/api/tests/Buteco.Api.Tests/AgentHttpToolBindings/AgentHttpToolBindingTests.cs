using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.Agents.Requests;
using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.AgentHttpToolBindings;

/// <summary>
/// O vínculo agente ↔ operação de Ferramenta pela API real (change vinculo-agente-operacao; spec
/// agent-http-tool-binding, os cenários de httpTools de agent-catalog, o cenário novo de route-roles e os de
/// http-tool-operation-catalog). Uma classe parcial, um contêiner (<see cref="ApiFactoryFixture"/>, sem contêiner
/// próprio: aviso da F2 da #354 na #340). A Ferramenta só é criada pelo Admin com papel gravado, então todos os
/// pedidos saem de um cliente Admin de <see cref="RecordedRoleClients"/>.
/// </summary>
public partial class AgentHttpToolBindingTests(ApiFactoryFixture factory) : IClassFixture<ApiFactoryFixture>
{
    private const string Provider = "openai";
    private const string Model = "gpt-5.6-sol";

    private HttpClient? _admin;

    private async Task<HttpClient> AdminAsync() =>
        _admin ??= (await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin)).Client;

    private async Task<Guid> CreateAgentAsync(string name)
    {
        var admin = await AdminAsync();
        var response = await admin.PostAsJsonAsync("/agents", new CreateAgentRequest(name, "Instruções.", Provider, Model));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<Guid> CreateToolAsync(string name)
    {
        var admin = await AdminAsync();
        var response = await admin.PostAsJsonAsync("/http-tools", new Dictionary<string, object?>
        {
            ["name"] = name,
            ["baseUrl"] = "https://api.exemplo.test/v1",
            ["authType"] = "None",
        });
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Dictionary<string, object?> OperationBody(string functionName, string path, string description = "Faz uma coisa.") => new()
    {
        ["method"] = "GET",
        ["path"] = path,
        ["functionName"] = functionName,
        ["functionDescription"] = description,
        ["askConfirmation"] = false,
        ["parameters"] = Array.Empty<object>(),
    };

    private async Task<Guid> CreateOperationAsync(Guid toolId, string functionName)
    {
        var admin = await AdminAsync();
        var response = await admin.PostAsJsonAsync($"/http-tools/{toolId}/operations", OperationBody(functionName, $"/{functionName}"));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<HttpResponseMessage> RenameAsync(Guid toolId, Guid operationId, string functionName, string description = "Faz uma coisa.")
    {
        var admin = await AdminAsync();
        // O path segue o nome antigo de propósito: só o nome da função muda.
        var current = await (await admin.GetAsync($"/http-tools/{toolId}/operations/{operationId}")).Content.ReadFromJsonAsync<JsonElement>();
        var body = OperationBody(functionName, current.GetProperty("path").GetString()!, description);
        return await admin.PutAsJsonAsync($"/http-tools/{toolId}/operations/{operationId}", body);
    }

    private async Task<HttpResponseMessage> PutHttpToolsAsync(Guid agentId, IReadOnlyList<Guid>? operationIds)
    {
        var admin = await AdminAsync();
        return await admin.PutAsJsonAsync($"/agents/{agentId}/http-tools", new Dictionary<string, object?> { ["operationIds"] = operationIds });
    }

    private async Task<JsonElement> GetAgentAsync(Guid agentId)
    {
        var admin = await AdminAsync();
        var response = await admin.GetAsync($"/agents/{agentId}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private async Task<JsonElement> GetListedAgentAsync(Guid agentId)
    {
        var admin = await AdminAsync();
        var response = await admin.GetAsync("/agents");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Single(agent => agent.GetProperty("id").GetGuid() == agentId).Clone();
    }

    // httpTools como (Ferramenta, [operações]), na ordem do fio.
    private static List<(Guid Tool, List<Guid> Operations)> HttpToolsOf(JsonElement agent) =>
        agent.GetProperty("httpTools").EnumerateArray()
            .Select(item => (item.GetProperty("id").GetGuid(), item.GetProperty("operationIds").EnumerateArray().Select(id => id.GetGuid()).ToList()))
            .ToList();

    private static async Task<List<(Guid Tool, List<Guid> Operations)>> HttpToolsOfAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return HttpToolsOf(await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static async Task<string[]> ErrorsAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out var fieldErrors), $"Sem erro em {field}: {errors}");
        return fieldErrors.EnumerateArray().Select(error => error.GetString()!).ToArray();
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<string> OperationNameAsync(Guid operationId) =>
        WithDbAsync(db => db.HttpToolOperations.AsNoTracking().Where(operation => operation.Id == operationId).Select(operation => operation.FunctionName).SingleAsync());

    // R2: nenhum vínculo deste banco com a cópia do nome diferente da operação.
    private async Task AssertCopiesInSyncAsync()
    {
        var drifted = await WithDbAsync(db => db.Database
            .SqlQueryRaw<string>("""
                SELECT b."FunctionName" || ' <> ' || o."FunctionName" AS "Value"
                FROM agent_http_tool_operations b JOIN http_tool_operations o ON o."Id" = b."OperationId"
                WHERE b."FunctionName" <> o."FunctionName"
                """)
            .ToListAsync());
        Assert.Empty(drifted);
    }
}

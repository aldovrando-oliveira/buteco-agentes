using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.AgentHttpToolBindings.Entities;
using Buteco.Api.Agents.Requests;
using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.AgentHttpToolBindings;

// Cascata, formato e ordem de httpTools, as respostas de agent-catalog, o papel e a persistência.
public partial class AgentHttpToolBindingTests
{
    [Fact]
    public async Task DeletingTheOperation_RemovesOnlyIt_FromEveryAgent()
    {
        var tool = await CreateToolAsync("Ferramenta Cascata 1");
        var deleted = await CreateOperationAsync(tool, "excluida");
        var kept = await CreateOperationAsync(tool, "mantida");
        var first = await CreateAgentAsync("Cascata 1 Alfa");
        var second = await CreateAgentAsync("Cascata 1 Beta");
        await PutHttpToolsAsync(first, [deleted, kept]);
        await PutHttpToolsAsync(second, [deleted, kept]);
        var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/http-tools/{tool}/operations/{deleted}")).StatusCode);

        Assert.Equal([kept], Assert.Single(HttpToolsOf(await GetAgentAsync(first))).Operations);
        Assert.Equal([kept], Assert.Single(HttpToolsOf(await GetAgentAsync(second))).Operations);
    }

    [Fact]
    public async Task DeletingTheLastBoundOperation_RemovesTheTool()
    {
        var tool = await CreateToolAsync("Ferramenta Cascata 2");
        var operation = await CreateOperationAsync(tool, "unica");
        var agent = await CreateAgentAsync("Cascata 2");
        await PutHttpToolsAsync(agent, [operation]);
        var admin = await AdminAsync();

        (await admin.DeleteAsync($"/http-tools/{tool}/operations/{operation}")).EnsureSuccessStatusCode();

        Assert.Empty(HttpToolsOf(await GetAgentAsync(agent)));
    }

    [Fact]
    public async Task DeletingTheAgentRow_DeletesItsBindings_AndKeepsTheOthers()
    {
        var operation = await CreateOperationAsync(await CreateToolAsync("Ferramenta Cascata 3"), "compartilhada");
        var deleted = await CreateAgentAsync("Cascata 3 apagado");
        var kept = await CreateAgentAsync("Cascata 3 mantido");
        await PutHttpToolsAsync(deleted, [operation]);
        await PutHttpToolsAsync(kept, [operation]);

        // O agente não tem DELETE: a cascata é conferida no banco.
        await WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM agents WHERE "Id" = {deleted}"""));

        Assert.Equal(0, await WithDbAsync(db => db.AgentHttpToolOperations.CountAsync(binding => binding.AgentId == deleted)));
        Assert.Single(HttpToolsOf(await GetAgentAsync(kept)));
    }

    [Fact]
    public async Task Model_BothForeignKeysCascade_AndTheIndexIsUnique()
    {
        await WithDbAsync(db =>
        {
            var entity = db.Model.FindEntityType(typeof(AgentHttpToolOperation))!;
            Assert.All(entity.GetForeignKeys(), key => Assert.Equal(DeleteBehavior.Cascade, key.DeleteBehavior));
            Assert.Equal(2, entity.GetForeignKeys().Count());
            var unique = Assert.Single(entity.GetIndexes(), index => index.IsUnique);
            Assert.Equal(["AgentId", "FunctionName"], unique.Properties.Select(property => property.Name));
            return Task.FromResult(0);
        });
    }

    [Fact]
    public async Task WireFormat_HasHttpTools_WithOnlyIdAndOperationIds()
    {
        var tool = await CreateToolAsync("Ferramenta Fio");
        var operation = await CreateOperationAsync(tool, "fio");
        var agent = await CreateAgentAsync("Fio");
        await PutHttpToolsAsync(agent, [operation]);
        var admin = await AdminAsync();

        foreach (var raw in new[] { await admin.GetStringAsync($"/agents/{agent}"), await admin.GetStringAsync("/agents") })
        {
            using var document = JsonDocument.Parse(raw);
            var agentJson = document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == agent)
                : document.RootElement;
            var item = Assert.Single(agentJson.GetProperty("httpTools").EnumerateArray());
            Assert.Equal(["id", "operationIds"], item.EnumerateObject().Select(property => property.Name));
            Assert.Equal(tool, item.GetProperty("id").GetGuid());
            Assert.Equal(operation, Assert.Single(item.GetProperty("operationIds").EnumerateArray()).GetGuid());
        }
    }

    [Fact]
    public async Task Order_FollowsTheCatalog_InBothRoutes()
    {
        var tools = new List<Guid>();
        var operations = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var tool = await CreateToolAsync($"Ferramenta Ordem {i}");
            tools.Add(tool);
            operations.Add(await CreateOperationAsync(tool, $"ordem_{i}_a"));
            operations.Add(await CreateOperationAsync(tool, $"ordem_{i}_b"));
        }

        // A ordem de criação das Ferramentas passa a ser a inversa da de cadastro, e a das operações também: nem a
        // ordem de inserção nem a do vínculo coincidem com a esperada.
        var instant = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
        await WithDbAsync(async db =>
        {
            for (var i = 0; i < 3; i++)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE http_tools SET "CreatedAt" = {instant.AddMinutes(-i)} WHERE "Id" = {tools[i]}""");
                await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE http_tool_operations SET "CreatedAt" = {instant.AddMinutes(-i).AddSeconds(2)} WHERE "Id" = {operations[2 * i]}""");
                await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE http_tool_operations SET "CreatedAt" = {instant.AddMinutes(-i).AddSeconds(1)} WHERE "Id" = {operations[2 * i + 1]}""");
            }

            return 0;
        });
        var agent = await CreateAgentAsync("Ordem");
        await PutHttpToolsAsync(agent, operations);

        var expected = Enumerable.Range(0, 3).Reverse()
            .Select(i => (tools[i], string.Join(",", operations[2 * i + 1], operations[2 * i])))
            .ToList();
        Assert.Equal(expected, HttpToolsOf(await GetAgentAsync(agent)).Select(item => (item.Tool, string.Join(",", item.Operations))));
        Assert.Equal(expected, HttpToolsOf(await GetListedAgentAsync(agent)).Select(item => (item.Tool, string.Join(",", item.Operations))));
    }

    // api-response-ordering: empate forçado no banco, inserção em ordem oposta à crescente dos ids.
    [Fact]
    public async Task TiedCreatedAt_IsOrderedById_InBothRoutes()
    {
        var tools = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            tools.Add(await CreateToolAsync($"Ferramenta Empate {i}"));
        }

        var operations = new List<Guid>();
        foreach (var tool in tools)
        {
            operations.Add(await CreateOperationAsync(tool, $"empate_{tool:N}"));
        }

        var sameTool = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            sameTool.Add(await CreateOperationAsync(tools[0], $"empate_mesma_{i}"));
        }

        await CreatedAtTie.ForceAsync(factory.Services, "http_tools", tools.OrderByDescending(id => id).ToList());
        await CreatedAtTie.ForceAsync(factory.Services, "http_tool_operations", operations.Concat(sameTool).OrderByDescending(id => id).ToList());
        var agent = await CreateAgentAsync("Empate");
        await PutHttpToolsAsync(agent, operations.Concat(sameTool).ToList());

        foreach (var agentJson in new[] { await GetAgentAsync(agent), await GetListedAgentAsync(agent) })
        {
            var httpTools = HttpToolsOf(agentJson);
            Assert.Equal(tools.OrderBy(id => id), httpTools.Select(item => item.Tool));
            Assert.Equal(sameTool.Append(operations[0]).OrderBy(id => id), httpTools.Single(item => item.Tool == tools[0]).Operations);
        }
    }

    [Fact]
    public async Task EveryAgentResponse_CarriesHttpTools_AndTheOtherReplacesDoNotTouchIt()
    {
        var admin = await AdminAsync();
        var created = await admin.PostAsJsonAsync("/agents", new CreateAgentRequest("Respostas", "Instruções.", Provider, Model));
        var createdJson = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(HttpToolsOf(createdJson));
        var agent = createdJson.GetProperty("id").GetGuid();

        var operation = await CreateOperationAsync(await CreateToolAsync("Ferramenta Respostas"), "respostas");
        await PutHttpToolsAsync(agent, [operation]);

        var responses = new[]
        {
            await admin.PutAsJsonAsync($"/agents/{agent}", new UpdateAgentRequest("Respostas 2", "Instruções.", Provider, Model)),
            await admin.PostAsync($"/agents/{agent}/deactivate", null),
            await admin.PostAsync($"/agents/{agent}/activate", null),
            await admin.PutAsJsonAsync($"/agents/{agent}/mcp-servers", new Dictionary<string, object?> { ["mcpServers"] = Array.Empty<object>() }),
            await admin.PutAsJsonAsync($"/agents/{agent}/delegations", new Dictionary<string, object?> { ["targetAgentIds"] = Array.Empty<Guid>() }),
            await admin.PutAsJsonAsync($"/agents/{agent}/knowledge-bases", new Dictionary<string, object?> { ["knowledgeBaseIds"] = Array.Empty<Guid>() }),
        };

        foreach (var response in responses)
        {
            Assert.Equal([operation], Assert.Single(await HttpToolsOfAsync(response)).Operations);
        }
    }

    [Fact]
    public async Task ReplacingHttpTools_KeepsTheOtherBindings()
    {
        var admin = await AdminAsync();
        var agent = await CreateAgentAsync("Outros vínculos");
        var target = await CreateAgentAsync("Outros vínculos alvo");
        (await admin.PutAsJsonAsync($"/agents/{agent}/delegations", new Dictionary<string, object?> { ["targetAgentIds"] = new[] { target } })).EnsureSuccessStatusCode();
        var operation = await CreateOperationAsync(await CreateToolAsync("Ferramenta Outros"), "outros");

        var response = await PutHttpToolsAsync(agent, [operation]);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(target, Assert.Single(json.GetProperty("delegatesTo").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Empty(json.GetProperty("mcpServers").EnumerateArray());
        Assert.Empty(json.GetProperty("knowledgeBases").EnumerateArray());
        Assert.Single(HttpToolsOf(json));
    }

    [Fact]
    public async Task Roles_AdminAndOperatorBind_ReaderIsRejected()
    {
        var agent = await CreateAgentAsync("Papéis");
        var operation = await CreateOperationAsync(await CreateToolAsync("Ferramenta Papéis"), "papeis");
        var body = new Dictionary<string, object?> { ["operationIds"] = new[] { operation } };
        var @operator = (await RecordedRoleClients.CreateAsync(factory, UserRole.Operator, UserRoleText.Operator)).Client;
        var reader = (await RecordedRoleClients.CreateAsync(factory, UserRole.Reader, UserRoleText.Reader)).Client;

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PutAsJsonAsync($"/agents/{agent}/http-tools", body)).StatusCode);
        Assert.Empty(HttpToolsOf(await GetAgentAsync(agent)));
        Assert.Equal(HttpStatusCode.OK, (await @operator.PutAsJsonAsync($"/agents/{agent}/http-tools", body)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await AdminAsync()).PutAsJsonAsync($"/agents/{agent}/http-tools", body)).StatusCode);
    }

    [Fact]
    public async Task WithoutToken_Is401_AndChangesNothing()
    {
        var agent = await CreateAgentAsync("Sem token");
        var operation = await CreateOperationAsync(await CreateToolAsync("Ferramenta Sem token"), "sem_token");
        using var anonymous = factory.CreateClient();
        anonymous.DefaultRequestHeaders.Authorization = null;

        var response = await anonymous.PutAsJsonAsync($"/agents/{agent}/http-tools", new Dictionary<string, object?> { ["operationIds"] = new[] { operation } });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(HttpToolsOf(await GetAgentAsync(agent)));
    }

    [Fact]
    public async Task Binding_SurvivesARestart()
    {
        var operation = await CreateOperationAsync(await CreateToolAsync("Ferramenta Restart"), "restart");
        var agent = await CreateAgentAsync("Restart");
        await PutHttpToolsAsync(agent, [operation]);

        // Outro host contra o mesmo banco: o processo novo só tem o que está no PostgreSQL.
        await using var restarted = factory.WithWebHostBuilder(_ => { });
        var client = (await RecordedRoleClients.CreateAsync(restarted, UserRole.Admin, UserRoleText.Admin)).Client;
        var json = await client.GetFromJsonAsync<JsonElement>($"/agents/{agent}");

        Assert.Equal([operation], Assert.Single(HttpToolsOf(json)).Operations);
    }
}

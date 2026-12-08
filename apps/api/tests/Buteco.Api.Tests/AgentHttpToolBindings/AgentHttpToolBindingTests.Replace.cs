using System.Net;
using System.Net.Http.Json;

namespace Buteco.Api.Tests.AgentHttpToolBindings;

// Requisitos "Substituição do conjunto", "Ferramenta inativa continua vinculável e vinculada" e "O vínculo é por
// operação, explícito" de agent-http-tool-binding.
public partial class AgentHttpToolBindingTests
{
    [Fact]
    public async Task Put_OperationsOfTwoTools_GroupsThemByTool()
    {
        var agent = await CreateAgentAsync("Vínculo 1");
        var toolA = await CreateToolAsync("Ferramenta A1");
        var toolB = await CreateToolAsync("Ferramenta B1");
        var a1 = await CreateOperationAsync(toolA, "buscar_cliente");
        var a2 = await CreateOperationAsync(toolA, "listar_pedidos");
        var b1 = await CreateOperationAsync(toolB, "reservar_mesa");

        var httpTools = await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [b1, a2, a1]));

        Assert.Equal(2, httpTools.Count);
        Assert.Equal(toolA, httpTools[0].Tool);
        Assert.Equal([a1, a2], httpTools[0].Operations);
        Assert.Equal(toolB, httpTools[1].Tool);
        Assert.Equal([b1], httpTools[1].Operations);
    }

    [Fact]
    public async Task Put_DifferentSet_ReplacesExactly()
    {
        var agent = await CreateAgentAsync("Vínculo 2");
        var tool = await CreateToolAsync("Ferramenta 2");
        var first = await CreateOperationAsync(tool, "um");
        var second = await CreateOperationAsync(tool, "dois");
        var third = await CreateOperationAsync(tool, "tres");

        await PutHttpToolsAsync(agent, [first, second]);
        var httpTools = await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [second, third]));

        Assert.Single(httpTools);
        Assert.Equal([second, third], httpTools[0].Operations);
    }

    [Fact]
    public async Task Put_EmptyList_RemovesAll()
    {
        var agent = await CreateAgentAsync("Vínculo 3");
        var tool = await CreateToolAsync("Ferramenta 3");
        var operation = await CreateOperationAsync(tool, "um");

        await PutHttpToolsAsync(agent, [operation]);
        var httpTools = await HttpToolsOfAsync(await PutHttpToolsAsync(agent, []));

        Assert.Empty(httpTools);
        Assert.Empty(HttpToolsOf(await GetAgentAsync(agent)));
    }

    [Fact]
    public async Task Put_SameSetTwice_IsIdempotent()
    {
        var agent = await CreateAgentAsync("Vínculo 4");
        var tool = await CreateToolAsync("Ferramenta 4");
        var operation = await CreateOperationAsync(tool, "um");

        var first = await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [operation]));
        var second = await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [operation]));

        Assert.Equal(first.Select(item => (item.Tool, string.Join(",", item.Operations))), second.Select(item => (item.Tool, string.Join(",", item.Operations))));
    }

    [Fact]
    public async Task Put_UnknownOperation_Is400_AndKeepsThePreviousSet()
    {
        var agent = await CreateAgentAsync("Vínculo 5");
        var tool = await CreateToolAsync("Ferramenta 5");
        var kept = await CreateOperationAsync(tool, "mantida");
        var other = await CreateOperationAsync(tool, "outra");
        await PutHttpToolsAsync(agent, [kept]);
        var unknown = Guid.NewGuid();

        var errors = await ErrorsAsync(await PutHttpToolsAsync(agent, [other, unknown]), "operationIds");

        Assert.Contains(unknown.ToString(), errors[0]);
        Assert.DoesNotContain(other.ToString(), errors[0]);
        var httpTools = HttpToolsOf(await GetAgentAsync(agent));
        Assert.Equal([kept], Assert.Single(httpTools).Operations);
    }

    [Fact]
    public async Task Put_UnknownAgent_Is404()
    {
        var tool = await CreateToolAsync("Ferramenta 6");
        var operation = await CreateOperationAsync(tool, "um");

        Assert.Equal(HttpStatusCode.NotFound, (await PutHttpToolsAsync(Guid.NewGuid(), [operation])).StatusCode);
    }

    [Fact]
    public async Task Put_WithoutTheSet_Is400_AndChangesNothing()
    {
        var agent = await CreateAgentAsync("Vínculo 7");
        var tool = await CreateToolAsync("Ferramenta 7");
        var operation = await CreateOperationAsync(tool, "um");
        await PutHttpToolsAsync(agent, [operation]);
        var admin = await AdminAsync();

        var nullSet = await ErrorsAsync(await PutHttpToolsAsync(agent, null), "operationIds");
        var absent = await ErrorsAsync(await admin.PutAsJsonAsync($"/agents/{agent}/http-tools", new Dictionary<string, object?>()), "operationIds");

        Assert.Contains("lista vazia", nullSet[0]);
        Assert.Contains("lista vazia", absent[0]);
        Assert.Single(HttpToolsOf(await GetAgentAsync(agent)));
    }

    [Fact]
    public async Task Put_RepeatedId_CountsOnce()
    {
        var agent = await CreateAgentAsync("Vínculo 8");
        var tool = await CreateToolAsync("Ferramenta 8");
        var operation = await CreateOperationAsync(tool, "um");

        var httpTools = await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [operation, operation]));

        Assert.Equal([operation], Assert.Single(httpTools).Operations);
    }

    [Fact]
    public async Task Put_InactiveAgent_IsAccepted()
    {
        var agent = await CreateAgentAsync("Vínculo 9");
        var tool = await CreateToolAsync("Ferramenta 9");
        var operation = await CreateOperationAsync(tool, "um");
        var admin = await AdminAsync();
        (await admin.PostAsync($"/agents/{agent}/deactivate", null)).EnsureSuccessStatusCode();

        Assert.Single(await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [operation])));
    }

    [Fact]
    public async Task Put_OperationOfInactiveTool_IsAccepted()
    {
        var agent = await CreateAgentAsync("Vínculo 10");
        var tool = await CreateToolAsync("Ferramenta 10");
        var operation = await CreateOperationAsync(tool, "um");
        var admin = await AdminAsync();
        (await admin.PostAsync($"/http-tools/{tool}/deactivate", null)).EnsureSuccessStatusCode();

        Assert.Equal(tool, Assert.Single(await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [operation]))).Tool);
    }

    [Fact]
    public async Task DeactivatingAndReactivatingTheTool_KeepsTheBinding()
    {
        var agent = await CreateAgentAsync("Vínculo 11");
        var tool = await CreateToolAsync("Ferramenta 11");
        var first = await CreateOperationAsync(tool, "um");
        var second = await CreateOperationAsync(tool, "dois");
        await PutHttpToolsAsync(agent, [first, second]);
        var admin = await AdminAsync();

        (await admin.PostAsync($"/http-tools/{tool}/deactivate", null)).EnsureSuccessStatusCode();
        var whileInactive = HttpToolsOf(await GetAgentAsync(agent));
        (await admin.PostAsync($"/http-tools/{tool}/activate", null)).EnsureSuccessStatusCode();
        var afterReactivation = HttpToolsOf(await GetAgentAsync(agent));

        Assert.Equal([first, second], Assert.Single(whileInactive).Operations);
        Assert.Equal([first, second], Assert.Single(afterReactivation).Operations);
    }

    [Fact]
    public async Task NewOperation_DoesNotJoinTheAgentByItself()
    {
        var agent = await CreateAgentAsync("Vínculo 12");
        var tool = await CreateToolAsync("Ferramenta 12");
        var first = await CreateOperationAsync(tool, "um");
        var second = await CreateOperationAsync(tool, "dois");
        await PutHttpToolsAsync(agent, [first, second]);

        await CreateOperationAsync(tool, "tres");

        Assert.Equal([first, second], Assert.Single(HttpToolsOf(await GetAgentAsync(agent))).Operations);
        Assert.Equal([first, second], Assert.Single(HttpToolsOf(await GetListedAgentAsync(agent))).Operations);
    }

    [Fact]
    public async Task WithoutAnyOperation_TheToolIsNotListed()
    {
        var agent = await CreateAgentAsync("Vínculo 13");
        var toolA = await CreateToolAsync("Ferramenta 13A");
        var toolB = await CreateToolAsync("Ferramenta 13B");
        var a = await CreateOperationAsync(toolA, "um");
        var b = await CreateOperationAsync(toolB, "dois");
        await PutHttpToolsAsync(agent, [a, b]);

        var httpTools = await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [b]));

        Assert.DoesNotContain(httpTools, item => item.Tool == toolA);
    }
}

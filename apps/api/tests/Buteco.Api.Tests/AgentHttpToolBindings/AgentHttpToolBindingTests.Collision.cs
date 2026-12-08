using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Buteco.Api.Tests.AgentHttpToolBindings;

// Requisitos de colisão de agent-http-tool-binding e "Edição da operação recusa o renomeio que colide num agente" de
// http-tool-operation-catalog. Quem recusa é o índice único (AgentId, FunctionName): nenhum destes casos passa sem ele.
public partial class AgentHttpToolBindingTests
{
    [Fact]
    public async Task Put_SameFunctionInTwoTools_Is400_NamingFunctionAndTools_AndKeepsThePreviousSet()
    {
        var agent = await CreateAgentAsync("Colisão 1");
        var toolA = await CreateToolAsync("API de Pedidos");
        var toolB = await CreateToolAsync("API Legado");
        var previous = await CreateOperationAsync(toolA, "listar_pedidos");
        var fromA = await CreateOperationAsync(toolA, "criar_pedido");
        var fromB = await CreateOperationAsync(toolB, "criar_pedido");
        await PutHttpToolsAsync(agent, [previous]);

        var errors = await ErrorsAsync(await PutHttpToolsAsync(agent, [fromA, fromB]), "operationIds");

        var message = Assert.Single(errors);
        Assert.Contains("criar_pedido", message);
        Assert.Contains($"API de Pedidos ({toolA})", message);
        Assert.Contains($"API Legado ({toolB})", message);
        Assert.Equal([previous], Assert.Single(HttpToolsOf(await GetAgentAsync(agent))).Operations);
    }

    [Fact]
    public async Task Put_PairWithoutCollision_Passes()
    {
        var agent = await CreateAgentAsync("Colisão 2");
        var fromA = await CreateOperationAsync(await CreateToolAsync("Ferramenta C2A"), "criar_pedido");
        var fromB = await CreateOperationAsync(await CreateToolAsync("Ferramenta C2B"), "cancelar_pedido");

        Assert.Equal(2, (await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [fromA, fromB]))).Count);
    }

    [Fact]
    public async Task Put_NamesDifferingOnlyInCase_DoNotCollide()
    {
        var agent = await CreateAgentAsync("Colisão 3");
        var fromA = await CreateOperationAsync(await CreateToolAsync("Ferramenta C3A"), "criar_pedido");
        var fromB = await CreateOperationAsync(await CreateToolAsync("Ferramenta C3B"), "Criar_pedido");

        Assert.Equal(2, (await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [fromA, fromB]))).Count);
    }

    [Fact]
    public async Task Put_InactiveToolCountsInTheCollision()
    {
        var agent = await CreateAgentAsync("Colisão 4");
        var toolB = await CreateToolAsync("Ferramenta C4B");
        var fromA = await CreateOperationAsync(await CreateToolAsync("Ferramenta C4A"), "criar_pedido");
        var fromB = await CreateOperationAsync(toolB, "criar_pedido");
        var admin = await AdminAsync();
        (await admin.PostAsync($"/http-tools/{toolB}/deactivate", null)).EnsureSuccessStatusCode();

        await ErrorsAsync(await PutHttpToolsAsync(agent, [fromA, fromB]), "operationIds");
        Assert.Empty(HttpToolsOf(await GetAgentAsync(agent)));
    }

    [Fact]
    public async Task Put_FunctionWithTheNameOfAnMcpTool_IsNotCheckedHere()
    {
        // A tool MCP não entra na conferência (D5): __ é proibido no nome da função, e o resto é do dedupe da #345.
        // Basta não haver regra: o caso grava o vínculo sem consultar servidor MCP nenhum.
        var agent = await CreateAgentAsync("Colisão 5");
        var operation = await CreateOperationAsync(await CreateToolAsync("Ferramenta C5"), "consultar_estoque");

        Assert.Single(await HttpToolsOfAsync(await PutHttpToolsAsync(agent, [operation])));
    }

    [Fact]
    public async Task Rename_ToTheFunctionOfAnotherToolOfTheAgent_Is400_AndKeepsTheName()
    {
        var agent = await CreateAgentAsync("Atendente Renomeio");
        var toolA = await CreateToolAsync("Ferramenta R1A");
        var toolB = await CreateToolAsync("API Legado R1");
        var renamed = await CreateOperationAsync(toolA, "buscar_cliente");
        var other = await CreateOperationAsync(toolB, "criar_pedido");
        await PutHttpToolsAsync(agent, [renamed, other]);

        var errors = await ErrorsAsync(await RenameAsync(toolA, renamed, "criar_pedido"), "functionName");

        var message = Assert.Single(errors);
        Assert.Contains("criar_pedido", message);
        Assert.Contains("Atendente Renomeio (API Legado R1)", message);
        Assert.Equal("buscar_cliente", await OperationNameAsync(renamed));
        await AssertCopiesInSyncAsync();
    }

    [Fact]
    public async Task Rename_WithoutAffectedAgent_Passes_AndUpdatesTheCopies()
    {
        var toolA = await CreateToolAsync("Ferramenta R2A");
        var toolB = await CreateToolAsync("Ferramenta R2B");
        var renamed = await CreateOperationAsync(toolA, "buscar_cliente_r2");
        var other = await CreateOperationAsync(toolB, "criar_pedido_r2");
        var usesRenamed = await CreateAgentAsync("Renomeio 2 com a operação");
        var usesOther = await CreateAgentAsync("Renomeio 2 sem a operação");
        var alsoUsesRenamed = await CreateAgentAsync("Renomeio 2 outra");
        await PutHttpToolsAsync(usesRenamed, [renamed]);
        await PutHttpToolsAsync(alsoUsesRenamed, [renamed]);
        await PutHttpToolsAsync(usesOther, [other]);

        var response = await RenameAsync(toolA, renamed, "criar_pedido_r2");

        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        Assert.Equal("criar_pedido_r2", await OperationNameAsync(renamed));
        await AssertCopiesInSyncAsync();
    }

    [Fact]
    public async Task Edit_WithoutRenaming_IsNotChecked()
    {
        var agent = await CreateAgentAsync("Renomeio 3");
        var tool = await CreateToolAsync("Ferramenta R3");
        var operation = await CreateOperationAsync(tool, "buscar_r3");
        await PutHttpToolsAsync(agent, [operation]);

        var response = await RenameAsync(tool, operation, "buscar_r3", description: "Outra descrição.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Rename_ListsEveryAffectedAgent()
    {
        var toolA = await CreateToolAsync("Ferramenta R4A");
        var toolB = await CreateToolAsync("Ferramenta R4B");
        var renamed = await CreateOperationAsync(toolA, "buscar_r4");
        var other = await CreateOperationAsync(toolB, "criar_r4");
        var first = await CreateAgentAsync("Renomeio 4 Alfa");
        var second = await CreateAgentAsync("Renomeio 4 Beta");
        await PutHttpToolsAsync(first, [renamed, other]);
        await PutHttpToolsAsync(second, [renamed, other]);

        var message = Assert.Single(await ErrorsAsync(await RenameAsync(toolA, renamed, "criar_r4"), "functionName"));

        Assert.Contains("Renomeio 4 Alfa (Ferramenta R4B), Renomeio 4 Beta (Ferramenta R4B)", message);
    }

    [Fact]
    public async Task Create_WithTheNameOfAnotherToolOfTheAgent_Is201_AndDoesNotJoin()
    {
        var agent = await CreateAgentAsync("Criação C6");
        var toolA = await CreateToolAsync("Ferramenta C6A");
        var toolB = await CreateToolAsync("Ferramenta C6B");
        var fromA = await CreateOperationAsync(toolA, "listar_c6");
        var fromB = await CreateOperationAsync(toolB, "criar_c6");
        await PutHttpToolsAsync(agent, [fromA, fromB]);

        await CreateOperationAsync(toolA, "criar_c6");

        var httpTools = HttpToolsOf(await GetAgentAsync(agent));
        Assert.Equal([fromA], httpTools.Single(item => item.Tool == toolA).Operations);
    }

    [Fact]
    public async Task TheIndexRejectsACollisionWrittenStraightIntoTheDatabase()
    {
        var agent = await CreateAgentAsync("Índice");
        var fromA = await CreateOperationAsync(await CreateToolAsync("Ferramenta IA"), "z_indice");
        var fromB = await CreateOperationAsync(await CreateToolAsync("Ferramenta IB"), "outro_indice");

        var exception = await Assert.ThrowsAsync<PostgresException>(() => WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO agent_http_tool_operations ("AgentId", "OperationId", "FunctionName")
            VALUES ({agent}, {fromA}, 'z_indice'), ({agent}, {fromB}, 'z_indice')
            """)));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
        Assert.Equal("IX_agent_http_tool_operations_agent_function_name", exception.ConstraintName);
    }
}

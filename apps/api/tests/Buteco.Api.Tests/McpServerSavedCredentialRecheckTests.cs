using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.AgentMcpBindings.Requests;
using Buteco.Api.Agents.Requests;
using Buteco.Api.Agents.Responses;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Security;
using Buteco.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests;

/// <summary>
/// A credencial SALVA que reprova na reconferência (#167; change mcp-credencial-valor-validado,
/// D2, D3 e D10): a linha gravada antes da regra, ou por SQL direto, nos três caminhos que
/// conectam a partir dela. A credencial é cifrada pelo cifrador real e gravada por SQL, sem
/// passar pela validação de entrada.
///
/// Toda asserção sobre o segredo lê o TEXTO BRUTO da resposta e as linhas de log capturadas; a
/// afirmação de que nada saiu é a contagem de requisições do servidor falso. A prova de que o
/// valor de verdade injetaria um header está em <see cref="McpSavedCredentialRawSocketTests"/>,
/// contra um socket real (convenção 11).
/// </summary>
public class McpServerSavedCredentialRecheckTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private const string Provider = "openai";
    private const string Model = "gpt-5.6-sol";
    private const string Sentinel = "sentinela-167";
    private const string EventName = "McpServerSavedCredentialRejected";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task SavedBearerWithLineBreak_TestAndTools_ReturnTheOwnReason_WithoutAnyRequestOrTheValue()
    {
        ResetHandler();
        var mcpServerId = await InsertRowAsync("BearerToken", null, $"{Sentinel}\r\nX-Injetado: 1");
        var requestsBefore = factory.McpServerHandler.RequestCount;

        var testBody = await (await _client.PostAsync($"/mcp-servers/{mcpServerId}/test", content: null)).Content.ReadAsStringAsync();
        var toolsBody = await (await _client.GetAsync($"/mcp-servers/{mcpServerId}/tools")).Content.ReadAsStringAsync();

        Assert.Equal("SavedCredentialInvalid", StringOf(testBody, "failureReason"));
        Assert.Equal("SavedCredentialInvalid", StringOf(toolsBody, "failureReason"));
        Assert.Equal(McpConnectionTester.SavedCredentialInvalidMessage, StringOf(testBody, "message"));
        Assert.Equal(McpConnectionTester.SavedCredentialInvalidMessage, StringOf(toolsBody, "message"));
        Assert.DoesNotContain(Sentinel, testBody);
        Assert.DoesNotContain(Sentinel, toolsBody);
        Assert.Equal(requestsBefore, factory.McpServerHandler.RequestCount);

        // Uma linha do evento por chamada, com o servidor, o tipo e o motivo, e nunca o valor.
        var events = EventsFor(mcpServerId);
        Assert.Equal(2, events.Count);
        Assert.All(events, line =>
        {
            Assert.Equal(3242, line.EventId.Id);
            Assert.Contains("BearerToken", line.Message);
            Assert.Contains("SavedCredentialInvalid", line.Message);
        });
        Assert.DoesNotContain(factory.Logs.Lines, line => line.Message.Contains(Sentinel, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SavedCustomHeaderWithLineBreak_AgentBinding_Is502WithTheFixedDetail_AndTheBindingIsUntouched()
    {
        ResetHandler();
        factory.McpServerHandler.AvailableTools = [new FakeMcpTool("read_file")];
        var mcpServerId = await InsertRowAsync("CustomHeader", "X-API-TOKEN", $"{Sentinel}\nX-Injetado: 1");
        var agent = await CreateAgentAsync($"Agente 167 {Guid.NewGuid():N}");
        var requestsBefore = factory.McpServerHandler.RequestCount;

        var response = await _client.PutAsJsonAsync(
            $"/agents/{agent.Id}/mcp-servers",
            new ReplaceAgentMcpServersRequest([new AgentMcpServerBindingRequest(mcpServerId, ["read_file"])]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(McpConnectionTester.SavedCredentialInvalidMessage, StringOf(body, "detail"));
        Assert.DoesNotContain(Sentinel, body);
        Assert.Equal(requestsBefore, factory.McpServerHandler.RequestCount);
        Assert.Empty((await GetAgentAsync(agent.Id)).McpServers);
        Assert.Single(EventsFor(mcpServerId));
        Assert.DoesNotContain(factory.Logs.Lines, line => line.Message.Contains(Sentinel, StringComparison.Ordinal));
    }

    // Espaço nas pontas não é reconferido na linha salva (D2): não injeta header, e recusá-lo
    // derrubaria um servidor que funciona hoje. O par negativo dos casos acima.
    [Fact]
    public async Task SavedBearerWithEdgeSpace_IsNotRejected_AndTheRequestIsMade()
    {
        ResetHandler();
        var mcpServerId = await InsertRowAsync("BearerToken", null, "abc ");
        var requestsBefore = factory.McpServerHandler.RequestCount;

        var body = await (await _client.PostAsync($"/mcp-servers/{mcpServerId}/test", content: null)).Content.ReadAsStringAsync();

        Assert.NotEqual("SavedCredentialInvalid", StringOf(body, "failureReason"));
        Assert.True(factory.McpServerHandler.RequestCount > requestsBefore);
        Assert.Empty(EventsFor(mcpServerId));
    }

    private List<(Microsoft.Extensions.Logging.LogLevel Level, Microsoft.Extensions.Logging.EventId EventId, string Message, string Category)> EventsFor(Guid mcpServerId) =>
        factory.Logs.Lines
            .Where(line => line.EventId.Name == EventName && line.Message.Contains(mcpServerId.ToString(), StringComparison.OrdinalIgnoreCase))
            .ToList();

    // Linha gravada por SQL direto, sem passar pela validação de entrada.
    private async Task<Guid> InsertRowAsync(string authType, string? headerName, string credential)
    {
        var id = Guid.NewGuid();
        var name = $"Linha 167 {id:N}";
        using var scope = factory.Services.CreateScope();
        var encrypted = scope.ServiceProvider.GetRequiredService<IMcpCredentialCipher>().Encrypt(credential);
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO mcp_servers ("Id", "Name", "Description", "Url", "AuthType", "EncryptedCredential", "AuthHeaderName", "IsActive", "CreatedAt", "UpdatedAt")
            VALUES ({id}, {name}, 'Descrição', 'https://mcp.example.com', {authType}, {encrypted}, {headerName}, true, now(), now())
            """);
        return id;
    }

    private async Task<AgentResponse> CreateAgentAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/agents", new CreateAgentRequest(name, "Instruções.", Provider, Model));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AgentResponse>())!;
    }

    private async Task<AgentResponse> GetAgentAsync(Guid id) =>
        (await _client.GetFromJsonAsync<AgentResponse>($"/agents/{id}"))!;

    private static string? StringOf(string body, string property)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private void ResetHandler()
    {
        factory.McpServerHandler.SimulateUnreachable = false;
        factory.McpServerHandler.RequiredBearerToken = null;
        factory.McpServerHandler.UnreachableUrls.Clear();
        factory.McpServerHandler.AvailableTools = [];
        factory.McpServerHandler.RequiredHeader = null;
    }
}

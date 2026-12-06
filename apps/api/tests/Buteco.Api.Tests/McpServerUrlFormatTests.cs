using System.Net;
using System.Net.Http.Json;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.Requests;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.Tests.Support;
using Buteco.Api.OutboundAuth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests;

/// <summary>
/// O formato da URL de servidor MCP (#317; change mcp-destino-das-requisicoes, D1 e D9):
/// 400 em <c>url</c> nas três rotas, e a linha salva fora da regra sai como falha, nunca 500.
/// </summary>
public class McpServerUrlFormatTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private const string FormatMessage = "Informe uma URL absoluta http ou https, sem usuário e senha.";

    private readonly HttpClient _client = factory.CreateClient();

    [Theory]
    [InlineData("abc")]
    [InlineData("ftp://mcp.exemplo.com/mcp")]
    [InlineData("https://usuario:senha@mcp.exemplo.com/mcp")]
    public async Task TestUnsaved_WithUrlOutOfFormat_Returns400InUrl_AndNo500(string url)
    {
        var requestsBefore = factory.McpServerHandler.RequestCount;

        var response = await _client.PostAsJsonAsync("/mcp-servers/test", new TestMcpServerConfigRequest(url, "None", null));

        await AssertUrlFormatProblemAsync(response);
        Assert.Equal(requestsBefore, factory.McpServerHandler.RequestCount);
    }

    [Fact]
    public async Task Create_WithFtpScheme_Returns400InUrl_AndCreatesNothing()
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest("Servidor FTP", "", "ftp://mcp.exemplo.com/mcp", "None", null));

        await AssertUrlFormatProblemAsync(response);
        var list = await _client.GetFromJsonAsync<List<McpServerResponse>>("/mcp-servers");
        Assert.DoesNotContain(list!, server => server.Name == "Servidor FTP");
    }

    [Fact]
    public async Task Update_WithUserInfo_Returns400InUrl_AndKeepsTheRecord()
    {
        var created = await CreateAsync("Servidor Para Userinfo", "https://mcp.exemplo.com/mcp");

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}",
            new UpdateMcpServerRequest("Servidor Para Userinfo", "", "https://usuario:senha@mcp.exemplo.com/mcp", "None", null));

        await AssertUrlFormatProblemAsync(response);
        var current = await _client.GetFromJsonAsync<McpServerResponse>($"/mcp-servers/{created.Id}");
        Assert.Equal("https://mcp.exemplo.com/mcp", current!.Url);
    }

    [Fact]
    public async Task SavedRowOutOfFormat_Retest_ReturnsUnknownWithFixedText_WithoutRequest()
    {
        var id = await SeedOutOfFormatRowAsync("ftp://mcp.exemplo.com/mcp");
        var requestsBefore = factory.McpServerHandler.RequestCount;

        var response = await _client.PostAsync($"/mcp-servers/{id}/test", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<McpConnectionTestResult>();
        Assert.False(result!.Success);
        Assert.Equal(McpConnectionTestFailureReason.Unknown, result.FailureReason);
        Assert.Equal(McpFailureClassification.InvalidSavedUrlMessage, result.Message);
        Assert.Equal(requestsBefore, factory.McpServerHandler.RequestCount);
    }

    [Fact]
    public async Task SavedRowThatIsNotAnAbsoluteUri_Discovery_ReturnsUnknown_Not500()
    {
        var id = await SeedOutOfFormatRowAsync("abc");

        var response = await _client.GetAsync($"/mcp-servers/{id}/tools");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<McpServerToolsResponse>();
        Assert.False(result!.Success);
        Assert.Equal(McpConnectionTestFailureReason.Unknown, result.FailureReason);
        Assert.Equal(McpFailureClassification.InvalidSavedUrlMessage, result.Message);
    }

    // A Url é gravada e usada sem os espaços das pontas (D15, decisão do dono de 30/11/2026).
    // Os caracteres entram pelo código, porque o editor não preserva os invisíveis.
    private static readonly string Nbsp = ((char)0x00A0).ToString();
    private static readonly string IdeographicSpace = ((char)0x3000).ToString();
    private const string Clean = "https://mcp.exemplo.com/mcp";

    [Fact]
    public async Task Create_WithSpacesAtTheEdges_StoresTheTrimmedUrl()
    {
        var created = await CreateAsync("Servidor Aparado No Cadastro", Nbsp + Clean + IdeographicSpace);

        Assert.Equal(Clean, created.Url);
        Assert.Equal(Clean, (await ReadPersistedAsync(created.Id)).Url);
    }

    [Fact]
    public async Task Update_AddingOnlyAnEdgeSpace_KeepsTheCredential_AndStoresTheTrimmedUrl()
    {
        var created = await CreateWithCredentialAsync("Servidor Aparado Na Edição", Clean);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}",
            new UpdateMcpServerRequest(created.Name, "", Clean + Nbsp, "BearerToken", null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal(Clean, persisted.Url);
        Assert.NotNull(persisted.EncryptedCredential);
    }

    [Fact]
    public async Task TestUnsaved_WithSpacesAtTheEdges_ConnectsToTheTrimmedUrl()
    {
        factory.McpServerHandler.RequestedUris.Clear();

        var response = await _client.PostAsJsonAsync("/mcp-servers/test", new TestMcpServerConfigRequest(Nbsp + Clean + Nbsp, "None", null));

        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
        Assert.True(result.Success, result.Message);
        Assert.All(factory.McpServerHandler.RequestedUris, uri => Assert.Equal("/mcp", uri.AbsolutePath));
    }

    // A linha salva antes da regra, com espaço nas pontas, é aparada na leitura: a conexão
    // vai à Url aparada.
    [Fact]
    public async Task SavedRowWithEdgeSpaces_IsTrimmedOnRead_AndConnectsToTheTrimmedUrl()
    {
        var id = await SeedOutOfFormatRowAsync(Nbsp + Clean + IdeographicSpace);
        factory.McpServerHandler.RequestedUris.Clear();

        var response = await _client.PostAsync($"/mcp-servers/{id}/test", null);

        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
        Assert.True(result.Success, result.Message);
        Assert.NotEmpty(factory.McpServerHandler.RequestedUris);
        Assert.All(factory.McpServerHandler.RequestedUris, uri => Assert.Equal("/mcp", uri.AbsolutePath));
    }

    private async Task<McpServerResponse> CreateWithCredentialAsync(string name, string url)
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest(name, "", url, "BearerToken", "token-aparado"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
    }

    private async Task<McpServer> ReadPersistedAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.McpServers.AsNoTracking().SingleAsync(server => server.Id == id);
    }

    private static async Task AssertUrlFormatProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([FormatMessage], problem!.Errors["url"]);
    }

    private async Task<McpServerResponse> CreateAsync(string name, string url)
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest(name, "", url, "None", null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
    }

    // A linha anterior à regra: gravada direto, sem passar pela validação.
    private async Task<Guid> SeedOutOfFormatRowAsync(string url)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var server = new McpServer($"Linha antiga {Guid.NewGuid():N}", "", url, OutboundAuthType.None, null);
        dbContext.Add(server);
        await dbContext.SaveChangesAsync();
        return server.Id;
    }
}

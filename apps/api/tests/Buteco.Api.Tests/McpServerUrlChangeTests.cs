using System.Net;
using System.Net.Http.Json;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.Requests;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.McpServers.Security;
using Buteco.Api.Tests.Support;
using Buteco.Api.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests;

/// <summary>
/// A credencial salva não é reaproveitada quando a URL muda (change
/// mcp-edicao-servidor-url, D1 a D3 e D6; #316). A tabela de casos é a do D2,
/// escrita aqui a partir do design e não do código (convenção 15, sexta forma), e
/// repetida em apps/frontend (utils/urlChanged.test.ts), que precisa dar o mesmo
/// resultado. Toda rejeição afirma também o registro persistido intacto, e todo
/// "mantém" afirma a credencial que o servidor MCP falso recebeu num re-teste.
/// </summary>
public class McpServerUrlChangeTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private const string SavedUrl = "https://mcp.example.com/mcp";
    private const string UrlChangedMessage =
        "A Url do servidor MCP mudou. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url.";
    private const string TypeMessage = "A credencial é obrigatória para o tipo de autenticação informado.";

    private readonly HttpClient _client = factory.CreateClient();

    // URL informada → mantém a credencial? (tabela do D2)
    public static TheoryData<string, bool> Cases => new()
    {
        { SavedUrl, true },
        { " " + SavedUrl + " ", true },
        { "\t" + SavedUrl + "\n", true },
        { "\u00A0" + SavedUrl + "\u3000", true },
        { "\u2028" + SavedUrl + "\u205F", true },
        // Os dois caracteres em que o trim do .NET e o do navegador discordam (V10):
        // fora da lista, contam como mudança nos dois lados.
        { SavedUrl + "\u0085", false },
        { "https://MCP.example.com/mcp", false },
        { "HTTPS://mcp.example.com/mcp", false },
        { "https://mcp.example.com:443/mcp", false },
        { "https://mcp.example.com/mcp/", false },
        { "https://mcp.example.com/v2/mcp", false },
        { "https://mcp.example.com/mcp?x=1", false },
        { "https://outro.example.com/mcp", false },
        { "https://mcp.example.com:8443/mcp", false },
        { "http://mcp.example.com/mcp", false },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Update_BearerToken_WithBlankCredential_KeepsOnlyWhenTheUrlIsTheSame(string informedUrl, bool keeps)
    {
        ResetHandler();
        var created = await CreateServerAsync("Bearer Tabela", "BearerToken", "SEGREDO-tabela", null);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, informedUrl, "BearerToken", null, null));

        if (keeps)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("SEGREDO-tabela", Decrypt((await ReadPersistedAsync(created.Id)).EncryptedCredential!));
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("\"credential\"", body);
            Assert.Contains(UrlChangedMessage, body);
            await AssertUntouchedAsync(created.Id, SavedUrl, "SEGREDO-tabela");
        }
    }

    // Expectativa ajustada pela change mcp-destino-das-requisicoes (D15, decisão do dono de
    // 30/11/2026). Antes: 400 em credential, com a mensagem da Url mudada. Depois: 400 em
    // url, pelo formato, porque o U+FEFF não sai das pontas e a Uri o recusa no início. O
    // registro continua intacto nos dois casos.
    [Fact]
    public async Task Update_WithFeffAtTheStart_IsRejectedByTheUrlFormat_AndKeepsTheRecord()
    {
        ResetHandler();
        var created = await CreateServerAsync("Bearer FEFF", "BearerToken", "SEGREDO-tabela", null);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, "\uFEFF" + SavedUrl, "BearerToken", null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"url\"", body);
        Assert.Contains("Informe uma URL absoluta http ou https, sem usuário e senha.", body);
        await AssertUntouchedAsync(created.Id, SavedUrl, "SEGREDO-tabela");
    }

    [Fact]
    public async Task Update_CustomHeader_OnlyThePathChanges_WithoutCredential_Returns400AndKeepsTheRecord()
    {
        ResetHandler();
        var created = await CreateServerAsync("Header Caminho", "CustomHeader", "SEGREDO-header", "X-API-TOKEN");

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, "https://mcp.example.com/v2/mcp", "CustomHeader", null, "X-API-TOKEN"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(UrlChangedMessage, await response.Content.ReadAsStringAsync());
        await AssertUntouchedAsync(created.Id, SavedUrl, "SEGREDO-header");
        Assert.Equal("X-API-TOKEN", (await ReadPersistedAsync(created.Id)).AuthHeaderName);
    }

    [Fact]
    public async Task Update_SameUrlWithSpaces_KeepsTheCredential_AndTheSavedTestUsesIt()
    {
        ResetHandler();
        var created = await CreateServerAsync("Bearer Espaco", "BearerToken", "SEGREDO-espaco", null);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, " " + SavedUrl + " ", "BearerToken", null, null));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        factory.McpServerHandler.RequiredBearerToken = "SEGREDO-espaco";
        var test = await (await _client.PostAsync($"/mcp-servers/{created.Id}/test", content: null)).Content.ReadFromJsonAsync<McpConnectionTestResult>();
        Assert.True(test!.Success);
    }

    [Fact]
    public async Task Update_UrlChanges_WithNewCredential_SavesTheNewCredential()
    {
        ResetHandler();
        var created = await CreateServerAsync("Bearer Nova", "BearerToken", "SEGREDO-antigo", null);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, "https://outro.example.com/mcp", "BearerToken", "SEGREDO-novo", null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal("https://outro.example.com/mcp", persisted.Url);
        Assert.Equal("SEGREDO-novo", Decrypt(persisted.EncryptedCredential!));
    }

    // Tipo e URL mudando juntos: a troca de tipo tem precedência (D3), com a
    // mensagem dela, e não a da URL.
    [Fact]
    public async Task Update_TypeAndUrlChangeTogether_WithoutCredential_ReturnsTheTypeMessage()
    {
        ResetHandler();
        var created = await CreateServerAsync("Tipo E Url", "BearerToken", "SEGREDO-tipo", null);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, "https://outro.example.com/mcp", "CustomHeader", null, "X-API-TOKEN"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(TypeMessage, body);
        Assert.DoesNotContain(UrlChangedMessage, body);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal(OutboundAuthType.BearerToken, persisted.AuthType);
        await AssertUntouchedAsync(created.Id, SavedUrl, "SEGREDO-tipo");
    }

    [Fact]
    public async Task Update_NoneServer_ChangesUrl_WithoutCredential()
    {
        ResetHandler();
        var created = await CreateServerAsync("Sem Autenticacao", "None", null, null);

        var response = await _client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, "https://outro.example.com/mcp", "None", null, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static UpdateMcpServerRequest Update(McpServerResponse current, string url, string authType, string? credential, string? authHeaderName) =>
        new(current.Name, current.Description, url, authType, credential, authHeaderName);

    private async Task<McpServerResponse> CreateServerAsync(string name, string authType, string? credential, string? authHeaderName)
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest(name, "Descrição", SavedUrl, authType, credential, authHeaderName));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
    }

    // O registro persistido não mudou: URL e credencial anteriores, e o re-teste
    // salvo ainda envia a credencial anterior ao servidor MCP falso.
    private async Task AssertUntouchedAsync(Guid id, string url, string credential)
    {
        var persisted = await ReadPersistedAsync(id);
        Assert.Equal(url, persisted.Url);
        Assert.Equal(credential, Decrypt(persisted.EncryptedCredential!));
    }

    private async Task<McpServer> ReadPersistedAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().McpServers.AsNoTracking().SingleAsync(server => server.Id == id);
    }

    private string Decrypt(string encrypted)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IMcpCredentialCipher>().Decrypt(encrypted);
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

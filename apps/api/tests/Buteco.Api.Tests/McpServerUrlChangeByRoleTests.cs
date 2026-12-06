using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Buteco.Api.Identity.Clients;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.Requests;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.McpServers.Security;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Buteco.Api.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Buteco.Api.Tests;

/// <summary>
/// A troca da Url por papel (change mcp-url-credencial-por-papel, D1 a D6; #324): o Admin pelo
/// papel <b>gravado</b> mantém a credencial salva, e todo o resto segue a regra da #316. Cada caso
/// usa um usuário gravado no banco e um access token do emissor real para o <c>sub</c> dele, com o
/// <c>role</c> que o caso pede: o token padrão das fixtures tem um <c>sub</c> que não é usuário
/// (<see cref="TestIssuerTokens.PanelSubject"/>) e cai do lado de quem não é Admin (V1), e por isso
/// não serve para provar o lado do Admin nem o do Operador.
/// </summary>
public class McpServerUrlChangeByRoleTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private const string SavedUrl = "https://mcp.example.com/mcp";
    private const string OtherUrl = "https://outro.example.com/mcp";
    private const string UrlChangedMessage =
        "A Url do servidor MCP mudou. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url.";
    private const string TypeMessage = "A credencial é obrigatória para o tipo de autenticação informado.";

    [Fact]
    public async Task Admin_ChangesTheUrl_WithBlankCredential_KeepsIt_AndTheSavedTestSendsItToTheNewUrl()
    {
        ResetHandler();
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var created = await CreateServerAsync(admin, "Admin Bearer", "BearerToken", "SEGREDO-admin", null);

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, OtherUrl, "BearerToken", null, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal(OtherUrl, persisted.Url);
        Assert.Equal("SEGREDO-admin", Decrypt(persisted.EncryptedCredential!));

        factory.McpServerHandler.RequiredBearerToken = "SEGREDO-admin";
        factory.McpServerHandler.RequestedUris.Clear();
        var test = await (await admin.PostAsync($"/mcp-servers/{created.Id}/test", content: null)).Content.ReadFromJsonAsync<McpConnectionTestResult>();
        Assert.True(test!.Success);
        Assert.NotEmpty(factory.McpServerHandler.RequestedUris);
        Assert.All(factory.McpServerHandler.RequestedUris, uri => Assert.Equal("outro.example.com", uri.Host));
    }

    [Fact]
    public async Task Admin_ChangesTheUrl_OfACustomHeaderServer_KeepsTheToken()
    {
        ResetHandler();
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var created = await CreateServerAsync(admin, "Admin Header", "CustomHeader", "SEGREDO-header", "X-API-TOKEN");

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, "https://mcp.example.com:8443/mcp", "CustomHeader", null, "X-API-TOKEN"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal("https://mcp.example.com:8443/mcp", persisted.Url);
        Assert.Equal("SEGREDO-header", Decrypt(persisted.EncryptedCredential!));
        Assert.Equal("X-API-TOKEN", persisted.AuthHeaderName);
    }

    [Fact]
    public async Task Operator_ChangesTheUrl_WithBlankCredential_Gets400_AndTheRecordIsUntouched()
    {
        ResetHandler();
        var @operator = await ClientForAsync(UserRole.Operator, UserRoleText.Operator);
        var created = await CreateServerAsync(@operator, "Operador Bearer", "BearerToken", "SEGREDO-operador", null);

        var response = await @operator.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, OtherUrl, "BearerToken", null, null));

        await AssertRefusedAsync(response, UrlChangedMessage);
        await AssertUntouchedAsync(created.Id, "SEGREDO-operador");
    }

    [Fact]
    public async Task Operator_ChangesOnlyThePath_OfACustomHeaderServer_Gets400()
    {
        ResetHandler();
        var @operator = await ClientForAsync(UserRole.Operator, UserRoleText.Operator);
        var created = await CreateServerAsync(@operator, "Operador Header", "CustomHeader", "SEGREDO-op-header", "X-API-TOKEN");

        var response = await @operator.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, "https://mcp.example.com/v2/mcp", "CustomHeader", null, "X-API-TOKEN"));

        await AssertRefusedAsync(response, UrlChangedMessage);
        await AssertUntouchedAsync(created.Id, "SEGREDO-op-header");
    }

    // O rebaixamento vale na requisição seguinte (D2): o token ainda diz admin, o banco diz Operador.
    [Fact]
    public async Task DemotedAdmin_WithTheTokenStillAdmin_Gets400()
    {
        ResetHandler();
        var demoted = await ClientForAsync(UserRole.Operator, UserRoleText.Admin);
        var created = await CreateServerAsync(demoted, "Admin Rebaixado", "BearerToken", "SEGREDO-rebaixado", null);

        var response = await demoted.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, OtherUrl, "BearerToken", null, null));

        await AssertRefusedAsync(response, UrlChangedMessage);
        await AssertUntouchedAsync(created.Id, "SEGREDO-rebaixado");
    }

    [Fact]
    public async Task InactiveAdmin_WithAnAdminToken_Gets400()
    {
        ResetHandler();
        var inactive = await ClientForAsync(UserRole.Admin, UserRoleText.Admin, active: false);
        var created = await CreateServerAsync(factory.CreateClient(), "Admin Inativo", "BearerToken", "SEGREDO-inativo", null);

        var response = await inactive.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, OtherUrl, "BearerToken", null, null));

        await AssertRefusedAsync(response, UrlChangedMessage);
        await AssertUntouchedAsync(created.Id, "SEGREDO-inativo");
    }

    // O token padrão das fixtures: role admin, sub que não é usuário (V1, D3).
    [Fact]
    public async Task TokenWithoutAUser_WithRoleAdmin_Gets400()
    {
        ResetHandler();
        var client = factory.CreateClient();
        var created = await CreateServerAsync(client, "Sem Usuario", "BearerToken", "SEGREDO-sem-usuario", null);

        var response = await client.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, OtherUrl, "BearerToken", null, null));

        await AssertRefusedAsync(response, UrlChangedMessage);
        await AssertUntouchedAsync(created.Id, "SEGREDO-sem-usuario");
    }

    [Fact]
    public async Task Admin_ChangingTheTypeAndTheUrl_WithBlankCredential_StillGetsTheTypeMessage()
    {
        ResetHandler();
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var created = await CreateServerAsync(admin, "Admin Tipo", "BearerToken", "SEGREDO-tipo", null);

        var response = await admin.PutAsJsonAsync($"/mcp-servers/{created.Id}", Update(created, OtherUrl, "CustomHeader", null, "X-API-TOKEN"));

        await AssertRefusedAsync(response, TypeMessage);
        var persisted = await ReadPersistedAsync(created.Id);
        Assert.Equal(OutboundAuthType.BearerToken, persisted.AuthType);
        await AssertUntouchedAsync(created.Id, "SEGREDO-tipo");
    }

    // A linha do D6: quem, a origem anterior e a nova; nem o caminho, nem a query, nem a credencial.
    [Fact]
    public async Task TheKeptChange_IsLogged_WithTheOriginsOnly()
    {
        ResetHandler();
        var (admin, adminId) = await ClientAndIdForAsync(UserRole.Admin, UserRoleText.Admin, active: true);
        var created = await CreateServerAsync(admin, "Admin Log", "BearerToken", "SEGREDO-do-log", null);
        var before = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync(
            $"/mcp-servers/{created.Id}",
            Update(created, "https://outro.example.com/caminho-sentinela/mcp?k=sentinela", "BearerToken", null, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var lines = factory.Logs.Lines.Skip(before).ToList();
        var kept = Assert.Single(lines, line => line.EventId.Name == "McpServerUrlChangedCredentialKept");
        Assert.Equal(LogLevel.Information, kept.Level);
        Assert.Contains(created.Id.ToString(), kept.Message);
        Assert.Contains(adminId.ToString(), kept.Message);
        Assert.Contains("https://mcp.example.com", kept.Message);
        Assert.Contains("https://outro.example.com", kept.Message);
        Assert.All(lines, line =>
        {
            Assert.DoesNotContain("caminho-sentinela", line.Message);
            Assert.DoesNotContain("k=sentinela", line.Message);
            Assert.DoesNotContain("SEGREDO-do-log", line.Message);
        });
    }

    // Recusa e troca com credencial nova não são "credencial mantida": nenhuma linha.
    [Fact]
    public async Task NoLogLine_WhenTheOperatorIsRefused_OrTheAdminInformsANewCredential()
    {
        ResetHandler();
        var admin = await ClientForAsync(UserRole.Admin, UserRoleText.Admin);
        var @operator = await ClientForAsync(UserRole.Operator, UserRoleText.Operator);
        var first = await CreateServerAsync(admin, "Sem Log 1", "BearerToken", "SEGREDO-1", null);
        var second = await CreateServerAsync(admin, "Sem Log 2", "BearerToken", "SEGREDO-2", null);
        var before = factory.Logs.Lines.Count;

        await @operator.PutAsJsonAsync($"/mcp-servers/{first.Id}", Update(first, OtherUrl, "BearerToken", null, null));
        var withNew = await admin.PutAsJsonAsync($"/mcp-servers/{second.Id}", Update(second, OtherUrl, "BearerToken", "SEGREDO-novo", null));

        Assert.Equal(HttpStatusCode.OK, withNew.StatusCode);
        Assert.DoesNotContain(factory.Logs.Lines.Skip(before), line => line.EventId.Name == "McpServerUrlChangedCredentialKept");
    }

    private async Task<HttpClient> ClientForAsync(UserRole recordedRole, string tokenRole, bool active = true) =>
        (await ClientAndIdForAsync(recordedRole, tokenRole, active)).Client;

    // Um usuário gravado com recordedRole (e desativado, se for o caso) e um access token do emissor
    // real para o sub dele, com tokenRole no claim role.
    private async Task<(HttpClient Client, Guid UserId)> ClientAndIdForAsync(UserRole recordedRole, string tokenRole, bool active)
    {
        Guid userId;
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTimeOffset.UtcNow;
            var user = User.Create($"papel-{Guid.NewGuid():N}@example.com", "Pessoa de Teste", passwordHash: null, now, recordedRole);
            if (!active)
            {
                user.Deactivate(now);
            }

            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();
            userId = user.Id;
        }

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            TestIssuerTokens.ForClient(factory.Services, IdentityClients.PanelClientId, userId.ToString(), tokenRole));
        return (client, userId);
    }

    private static UpdateMcpServerRequest Update(McpServerResponse current, string url, string authType, string? credential, string? authHeaderName) =>
        new(current.Name, current.Description, url, authType, credential, authHeaderName);

    private static async Task<McpServerResponse> CreateServerAsync(HttpClient client, string name, string authType, string? credential, string? authHeaderName)
    {
        var response = await client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest(name, "Descrição", SavedUrl, authType, credential, authHeaderName));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"credential\"", body);
        Assert.Contains(message, body);
    }

    private async Task AssertUntouchedAsync(Guid id, string credential)
    {
        var persisted = await ReadPersistedAsync(id);
        Assert.Equal(SavedUrl, persisted.Url);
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

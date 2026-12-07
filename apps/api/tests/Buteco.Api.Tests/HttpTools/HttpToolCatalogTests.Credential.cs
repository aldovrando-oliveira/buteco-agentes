using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Microsoft.Extensions.Logging;

namespace Buteco.Api.Tests.HttpTools;

// A credencial presa ao destino (D4) e a autenticação da Ferramenta, com as duas diferenças do MCP
// (resource desligado por padrão; prefixo Mcp- aceito no header, D7).
public partial class HttpToolCatalogTests
{
    [Fact]
    public async Task Operator_ChangesTheClientId_WithoutTheSecret_Gets400_AndNothingIsSaved()
    {
        var tool = await CreateAsync(await AdminAsync(), OAuthBody("secret-cliente"));
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("oauthClientId", "cliente-2")));

        await AssertFieldErrorAsync(response, "credential",
            "Informe o client secret de novo: o secret salvo não é reaproveitado com outra URL base, outra URL de token ou outro cliente.");
        await AssertUntouchedAsync(before!);
    }

    [Fact]
    public async Task Admin_ChangesTheBaseUrl_KeepingTheCredential_AndTheLogHasOnlyTheOrigins()
    {
        var (admin, adminId) = await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin);
        var tool = await CreateAsync(admin, BearerBody("segredo-mantido-342"));
        var before = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", "https://novo.exemplo.test/v2?chave=x")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("segredo-mantido-342", Decrypt((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential!));
        var line = Assert.Single(factory.Logs.Lines.Skip(before), line => line.EventId.Name == "HttpToolBaseUrlChangedCredentialKept");
        Assert.Equal(LogLevel.Information, line.Level);
        Assert.Equal(3300, line.EventId.Id);
        Assert.Contains(IdOf(tool).ToString(), line.Message);
        Assert.Contains(adminId.ToString(), line.Message);
        Assert.Contains("https://pedidos.exemplo.test", line.Message);
        Assert.Contains("https://novo.exemplo.test", line.Message);
        Assert.DoesNotContain("/v2", line.Message);
        Assert.DoesNotContain("chave=x", line.Message);
        Assert.DoesNotContain("/api", line.Message);
        Assert.DoesNotContain("segredo-mantido-342", line.Message);
    }

    [Fact]
    public async Task Admin_ChangesTheTokenUrl_KeepingTheSecret_LogsTheOAuthEvent()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, OAuthBody("secret-oauth-mantido"));
        var before = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("oauthTokenUrl", OtherTokenUrl)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("secret-oauth-mantido", Decrypt((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential!));
        var line = Assert.Single(factory.Logs.Lines.Skip(before), line => line.EventId.Name == "HttpToolOAuthTargetChangedSecretKept");
        Assert.Equal(3301, line.EventId.Id);
        Assert.Contains("https://auth2.exemplo.test", line.Message);
        Assert.DoesNotContain("/token", line.Message);
        Assert.DoesNotContain("secret-oauth-mantido", line.Message);
    }

    [Fact]
    public async Task ChangingTheType_RequiresANewCredential()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, BearerBody("segredo-tipo"));
        var before = await ReadPersistedAsync(IdOf(tool));

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("authType", "CustomHeader"), ("authHeaderName", "X-Chave")));

        await AssertFieldErrorAsync(response, "credential");
        await AssertUntouchedAsync(before!);
    }

    [Fact]
    public async Task TypeNone_RemovesTheCredential()
    {
        var tool = await CreateAsync(await AdminAsync(), BearerBody("segredo-some"));

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("authType", "None")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential);
    }

    [Fact]
    public async Task AHeaderWithTheMcpPrefix_IsAcceptedOnTheTool()
    {
        var response = await (await AdminAsync()).PostAsJsonAsync("/http-tools", new Dictionary<string, object?>
        {
            ["name"] = "Header Mcp",
            ["baseUrl"] = BaseUrl,
            ["authType"] = "CustomHeader",
            ["authHeaderName"] = "Mcp-Chave",
            ["credential"] = "valor",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task TheMcpServer_StillRefusesTheMcpPrefix()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/mcp-servers", new Dictionary<string, object?>
        {
            ["name"] = "Servidor",
            ["url"] = "https://mcp.exemplo.test/mcp",
            ["authType"] = "CustomHeader",
            ["authHeaderName"] = "Mcp-Chave",
            ["credential"] = "valor",
        });

        await AssertFieldErrorAsync(response, "authHeaderName", "Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.");
    }

    [Theory]
    [InlineData("Host")]
    [InlineData("Accept")]
    [InlineData("Transfer-Encoding")]
    public async Task TheOtherReservedHeaders_AreRefusedOnTheTool(string headerName)
    {
        var admin = await AdminAsync();
        var count = await CountAsync();

        var response = await admin.PostAsJsonAsync("/http-tools", new Dictionary<string, object?>
        {
            ["name"] = "Reservado",
            ["baseUrl"] = BaseUrl,
            ["authType"] = "CustomHeader",
            ["authHeaderName"] = headerName,
            ["credential"] = "valor",
        });

        await AssertFieldErrorAsync(response, "authHeaderName");
        Assert.Equal(count, await CountAsync());
    }

    [Fact]
    public async Task ACredentialWithALineBreak_IsRefused_WithoutEchoingIt()
    {
        var response = await (await AdminAsync()).PostAsJsonAsync("/http-tools", BearerBody("abc\r\nX-Injetado: sentinela-crlf"));

        await AssertFieldErrorAsync(response, "credential");
        Assert.DoesNotContain("sentinela-crlf", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ResourceOn_IsStoredWhenSent()
    {
        var body = OAuthBody("secret-resource");
        body["oauthSendResource"] = true;

        var tool = await CreateAsync(await AdminAsync(), body);

        Assert.True(tool.GetProperty("oauthSendResource").GetBoolean());
    }
}

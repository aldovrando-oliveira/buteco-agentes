using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.HttpTools;

// O teste de token OAuth da Ferramenta (D5, D7, D9): só OAuth, token novo a cada chamada, motivos no
// fio como string, mensagens sem o fecho do MCP, e o pedido pelo client próprio.
public partial class HttpToolCatalogTests
{
    private const string TokenHost = "auth.exemplo.test";

    private async Task<(Guid Id, HttpClient Operator)> SavedOAuthToolAsync(Dictionary<string, object?>? body = null)
    {
        var tool = await CreateAsync(await AdminAsync(), body ?? OAuthBody("secret-do-teste"));
        factory.TokenEndpoint.Reset();
        factory.McpTokenEndpoint.Reset();
        return (IdOf(tool), await OperatorAsync());
    }

    private static async Task<(JsonElement Result, string Raw)> ReadResultAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        return (JsonDocument.Parse(raw).RootElement.Clone(), raw);
    }

    [Fact]
    public async Task TokenObtained_IsSuccess_WithoutTheToken_AndGoesThroughTheToolsClient()
    {
        var (id, @operator) = await SavedOAuthToolAsync();
        factory.TokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, """{"access_token":"token-que-nao-volta","token_type":"Bearer","expires_in":3600}""");

        var (result, raw) = await ReadResultAsync(await @operator.PostAsync($"/http-tools/{id}/token-test", null));

        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("failureReason").ValueKind);
        Assert.DoesNotContain("token-que-nao-volta", raw);
        Assert.DoesNotContain("3600", raw);
        Assert.Equal(1, factory.TokenEndpoint.RequestCount);
        Assert.Equal(0, factory.McpTokenEndpoint.RequestCount);
        var request = Assert.Single(factory.TokenEndpoint.Requests);
        Assert.Equal(new Uri(TokenUrl), request.Uri);
        Assert.Equal("cliente-1", request.BasicClientId);
        Assert.Equal("secret-do-teste", request.BasicClientSecret);
    }

    [Fact]
    public async Task Resource_IsLeftOutByDefault_AndSentWhenOn()
    {
        var (offId, @operator) = await SavedOAuthToolAsync();
        await @operator.PostAsync($"/http-tools/{offId}/token-test", null);
        var withoutResource = Assert.Single(factory.TokenEndpoint.Requests);

        var body = OAuthBody("secret-com-resource", baseUrl: "https://Pedidos.Exemplo.test/api?chave=x");
        body["oauthSendResource"] = true;
        var (onId, _) = await SavedOAuthToolAsync(body);
        await @operator.PostAsync($"/http-tools/{onId}/token-test", null);
        var withResource = Assert.Single(factory.TokenEndpoint.Requests);

        Assert.False(withoutResource.Form.ContainsKey("resource"));
        Assert.Equal("https://pedidos.exemplo.test/api", withResource.Form["resource"]);
    }

    [Fact]
    public async Task ClientRejected_HasTheMessageWithoutTheMcpEnding()
    {
        var (id, @operator) = await SavedOAuthToolAsync();
        factory.TokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.Unauthorized, """{"error":"invalid_client"}""");

        var (result, _) = await ReadResultAsync(await @operator.PostAsync($"/http-tools/{id}/token-test", null));

        Assert.False(result.GetProperty("success").GetBoolean());
        Assert.Equal("OAuthClientRejected", result.GetProperty("failureReason").GetString());
        Assert.Equal($"O servidor de autorização {TokenHost} recusou o cliente (401, invalid_client).", result.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"invalid_scope"}""", "TokenRequestRejected")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", "TokenEndpointUnavailable")]
    [InlineData(HttpStatusCode.TooManyRequests, "", "TokenEndpointUnavailable")]
    [InlineData(HttpStatusCode.OK, """{"token_type":"Bearer"}""", "TokenResponseInvalid")]
    [InlineData(HttpStatusCode.TemporaryRedirect, "", "TokenResponseInvalid")]
    public async Task TheTokenReasons_TravelAsStrings_AndNoMessageEndsWithTheMcpSentence(HttpStatusCode status, string body, string reason)
    {
        var (id, @operator) = await SavedOAuthToolAsync();
        factory.TokenEndpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(status, body);

        var (result, raw) = await ReadResultAsync(await @operator.PostAsync($"/http-tools/{id}/token-test", null));

        Assert.Contains($"\"failureReason\":\"{reason}\"", raw);
        Assert.DoesNotContain("servidor MCP", result.GetProperty("message").GetString());
        Assert.Equal(1, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task TwoTests_TwoRequests()
    {
        var (id, @operator) = await SavedOAuthToolAsync();

        await @operator.PostAsync($"/http-tools/{id}/token-test", null);
        await @operator.PostAsync($"/http-tools/{id}/token-test", null);

        Assert.Equal(2, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task ASecretThatDoesNotDecrypt_IsCredentialDecryptionFailed_WithoutARequest()
    {
        var (id, @operator) = await SavedOAuthToolAsync();
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
                .ExecuteSqlRawAsync("UPDATE http_tools SET \"EncryptedCredential\" = {0} WHERE \"Id\" = {1}", Convert.ToBase64String(new byte[40]), id);
        }

        var (result, _) = await ReadResultAsync(await @operator.PostAsync($"/http-tools/{id}/token-test", null));

        Assert.Equal("CredentialDecryptionFailed", result.GetProperty("failureReason").GetString());
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task AnIncompleteSavedConfiguration_IsUnknown_WithoutARequest()
    {
        var (id, @operator) = await SavedOAuthToolAsync();
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
                .ExecuteSqlRawAsync("UPDATE http_tools SET \"OAuthClientId\" = NULL WHERE \"Id\" = {0}", id);
        }

        var (result, _) = await ReadResultAsync(await @operator.PostAsync($"/http-tools/{id}/token-test", null));

        Assert.Equal("Unknown", result.GetProperty("failureReason").GetString());
        Assert.Contains("oauthClientId", result.GetProperty("message").GetString());
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task AToolWithoutOAuth_Gets400_WithoutARequest()
    {
        var tool = await CreateAsync(await AdminAsync(), BearerBody("segredo-bearer-teste"));
        factory.TokenEndpoint.Reset();

        var response = await (await OperatorAsync()).PostAsync($"/http-tools/{IdOf(tool)}/token-test", null);

        await AssertFieldErrorAsync(response, "authType", "O teste de token existe só para o tipo de autenticação OAuthClientCredentials.");
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
    }

    [Fact]
    public async Task Admin_TestsAnUnsavedConfiguration()
    {
        var admin = await AdminAsync();
        factory.TokenEndpoint.Reset();

        var (result, _) = await ReadResultAsync(await admin.PostAsJsonAsync("/http-tools/token-test", OAuthBody("secret-nao-salvo")));

        Assert.True(result.GetProperty("success").GetBoolean());
        var request = Assert.Single(factory.TokenEndpoint.Requests);
        Assert.Equal("secret-nao-salvo", request.BasicClientSecret);
        Assert.False(request.Form.ContainsKey("resource"));
    }

    [Fact]
    public async Task UnsavedTest_WithoutOAuth_OrWithoutTheSecret_Gets400_WithoutARequest()
    {
        var admin = await AdminAsync();
        factory.TokenEndpoint.Reset();

        await AssertFieldErrorAsync(await admin.PostAsJsonAsync("/http-tools/token-test", BearerBody("x")), "authType");
        await AssertFieldErrorAsync(await admin.PostAsJsonAsync("/http-tools/token-test", OAuthBody(null)), "credential");
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// O catálogo de Ferramentas pela API real (change catalogo-de-ferramentas; spec http-tool-catalog e
/// os dois cenários novos de route-roles). Uma classe parcial, um contêiner: cada arquivo cobre um
/// requisito. Os casos de papel usam usuário gravado e token do emissor real
/// (<see cref="RecordedRoleClients"/>); o token padrão das fixtures tem um <c>sub</c> que não é
/// usuário e fica do lado de quem não é Admin.
/// </summary>
public partial class HttpToolCatalogTests(HttpToolTestFixture factory) : IClassFixture<HttpToolTestFixture>
{
    private const string BaseUrl = "https://pedidos.exemplo.test/api";
    private const string OtherBaseUrl = "https://outro.exemplo.test/api";
    private const string TokenUrl = "https://auth.exemplo.test/token";
    private const string OtherTokenUrl = "https://auth2.exemplo.test/token";
    private const string DestinationForbiddenTitle = "Só o Admin altera a URL base e a URL de token de uma Ferramenta.";

    private async Task<HttpClient> AdminAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin)).Client;

    private async Task<HttpClient> OperatorAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Operator, UserRoleText.Operator)).Client;

    private async Task<HttpClient> ReaderAsync() => (await RecordedRoleClients.CreateAsync(factory, UserRole.Reader, UserRoleText.Reader)).Client;

    private static Dictionary<string, object?> NoneBody(string name = "Pedidos", string baseUrl = BaseUrl) => new()
    {
        ["name"] = name,
        ["baseUrl"] = baseUrl,
        ["authType"] = "None",
    };

    private static Dictionary<string, object?> BearerBody(string credential, string name = "Pedidos Bearer", string baseUrl = BaseUrl) => new()
    {
        ["name"] = name,
        ["baseUrl"] = baseUrl,
        ["authType"] = "BearerToken",
        ["credential"] = credential,
    };

    private static Dictionary<string, object?> OAuthBody(string? secret, string name = "Pedidos OAuth", string baseUrl = BaseUrl, string tokenUrl = TokenUrl, string clientId = "cliente-1") => new()
    {
        ["name"] = name,
        ["baseUrl"] = baseUrl,
        ["authType"] = "OAuthClientCredentials",
        ["credential"] = secret,
        ["oauthTokenUrl"] = tokenUrl,
        ["oauthClientId"] = clientId,
    };

    // O corpo da edição a partir do que a API devolveu, com as trocas do caso por cima.
    private static Dictionary<string, object?> From(JsonElement tool, params (string Key, object? Value)[] changes)
    {
        var body = new Dictionary<string, object?>
        {
            ["name"] = tool.GetProperty("name").GetString(),
            ["description"] = tool.GetProperty("description").GetString(),
            ["baseUrl"] = tool.GetProperty("baseUrl").GetString(),
            ["authType"] = tool.GetProperty("authType").GetString(),
            ["authHeaderName"] = tool.GetProperty("authHeaderName").GetString(),
            ["oauthTokenUrl"] = tool.GetProperty("oauthTokenUrl").GetString(),
            ["oauthClientId"] = tool.GetProperty("oauthClientId").GetString(),
            ["oauthScope"] = tool.GetProperty("oauthScope").GetString(),
            ["oauthClientAuthMethod"] = tool.GetProperty("oauthClientAuthMethod").GetString(),
            ["oauthAudience"] = tool.GetProperty("oauthAudience").GetString(),
        };
        foreach (var (key, value) in changes)
        {
            body[key] = value;
        }

        return body;
    }

    private static async Task<JsonElement> CreateAsync(HttpClient admin, Dictionary<string, object?> body)
    {
        var response = await admin.PostAsJsonAsync("/http-tools", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private static Guid IdOf(JsonElement tool) => tool.GetProperty("id").GetGuid();

    private async Task<HttpTool?> ReadPersistedAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().HttpTools.AsNoTracking().SingleOrDefaultAsync(tool => tool.Id == id);
    }

    private async Task<int> CountAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().HttpTools.CountAsync();
    }

    private string Decrypt(string encrypted) => factory.Services.GetRequiredService<IHttpToolCredentialCipher>().Decrypt(encrypted);

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field, string? message = null)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var errors = body.GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out var fieldErrors), $"Sem erro em {field}: {errors}");
        if (message is not null)
        {
            Assert.Equal(message, fieldErrors[0].GetString());
        }
    }

    private static async Task AssertDestinationForbiddenAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(DestinationForbiddenTitle, body.GetProperty("title").GetString());
    }

    // A linha inteira relida igual: nada gravado (nem o campo que o pedido também mudava).
    private async Task AssertUntouchedAsync(HttpTool before)
    {
        var after = await ReadPersistedAsync(before.Id);
        Assert.NotNull(after);
        Assert.Equal(before.Name, after.Name);
        Assert.Equal(before.Description, after.Description);
        Assert.Equal(before.BaseUrl, after.BaseUrl);
        Assert.Equal(before.AuthType, after.AuthType);
        Assert.Equal(before.EncryptedCredential, after.EncryptedCredential);
        Assert.Equal(before.AuthHeaderName, after.AuthHeaderName);
        Assert.Equal(before.OAuthTokenUrl, after.OAuthTokenUrl);
        Assert.Equal(before.OAuthClientId, after.OAuthClientId);
        Assert.Equal(before.OAuthScope, after.OAuthScope);
        Assert.Equal(before.OAuthSendResource, after.OAuthSendResource);
        Assert.Equal(before.DefaultTimeoutSeconds, after.DefaultTimeoutSeconds);
        Assert.Equal(before.ResponseMaxCharacters, after.ResponseMaxCharacters);
        Assert.Equal(before.IsActive, after.IsActive);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
    }
}

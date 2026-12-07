using System.Net;
using System.Net.Http.Json;
using Buteco.Api.Tests.Support;

namespace Buteco.Api.Tests.HttpTools;

// Convenção 3: a credencial e o client secret nunca em resposta, log ou mensagem de erro (D11).
public partial class HttpToolCatalogTests
{
    private const string Sentinel = "sentinela-342";

    [Fact]
    public async Task TheSentinel_NeverShowsUp_InAResponse_OrInALogLine()
    {
        var admin = await AdminAsync();
        var @operator = await OperatorAsync();
        var bodies = new List<string>();
        var before = factory.Logs.Lines.Count;
        factory.TokenEndpoint.Reset();
        // O servidor de autorização ecoa o secret na descrição do erro.
        factory.TokenEndpoint.Respond = request => FakeOAuthTokenEndpointHandler.Json(
            HttpStatusCode.BadRequest,
            $$"""{"error":"invalid_request","error_description":"secret recebido: {{request.BasicClientSecret}}"}""");

        async Task<HttpResponseMessage> Keep(Task<HttpResponseMessage> call)
        {
            var response = await call;
            bodies.Add(await response.Content.ReadAsStringAsync());
            return response;
        }

        var bearer = await Keep(admin.PostAsJsonAsync("/http-tools", BearerBody($"bearer-{Sentinel}")));
        var bearerTool = (await bearer.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).Clone();
        await Keep(admin.PutAsJsonAsync($"/http-tools/{IdOf(bearerTool)}", From(bearerTool, ("credential", $"novo-{Sentinel}"))));
        await Keep(admin.PostAsJsonAsync("/http-tools", BearerBody($"quebra\n{Sentinel}")));
        await Keep(admin.PostAsJsonAsync("/http-tools", OAuthBody($"secret {Sentinel} ")));
        var oauth = await Keep(admin.PostAsJsonAsync("/http-tools", OAuthBody($"oauth-{Sentinel}")));
        var oauthTool = (await oauth.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).Clone();
        await Keep(@operator.PostAsync($"/http-tools/{IdOf(oauthTool)}/token-test", null));
        await Keep(admin.PostAsJsonAsync("/http-tools/token-test", OAuthBody($"nao-salvo-{Sentinel}")));
        await Keep(@operator.GetAsync($"/http-tools/{IdOf(oauthTool)}"));
        await Keep(@operator.GetAsync("/http-tools"));

        var encrypted = (await ReadPersistedAsync(IdOf(oauthTool)))!.EncryptedCredential!;
        Assert.Equal(2, factory.TokenEndpoint.RequestCount);
        Assert.All(bodies, body =>
        {
            Assert.DoesNotContain(Sentinel, body);
            Assert.DoesNotContain(encrypted, body);
        });
        Assert.All(factory.Logs.Lines.Skip(before), line =>
        {
            Assert.DoesNotContain(Sentinel, line.Message);
            Assert.DoesNotContain(encrypted, line.Message);
        });
    }
}

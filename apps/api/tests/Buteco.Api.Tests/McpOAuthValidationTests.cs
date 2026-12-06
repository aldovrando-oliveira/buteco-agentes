using System.Net;
using System.Net.Http.Json;
using Buteco.Api.Tests.Support;
using Buteco.Api.OutboundAuth;

namespace Buteco.Api.Tests;

/// <summary>
/// "Validação da configuração OAuth client credentials" (change
/// mcp-autenticacao-oauth-client-credentials, D7; tarefa 3.5): 400 no campo indicado, antes de
/// qualquer pedido de token e de qualquer conexão, sem ecoar o secret nem a URL com userinfo.
/// </summary>
public class McpOAuthValidationTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private readonly HttpClient _client = factory.CreateClient();

    internal static Dictionary<string, object?> Body(Action<Dictionary<string, object?>>? change = null, string url = "https://mcp.example.com/mcp")
    {
        var body = new Dictionary<string, object?>
        {
            ["name"] = "Servidor OAuth",
            ["description"] = "",
            ["url"] = url,
            ["authType"] = "OAuthClientCredentials",
            ["credential"] = "segredo-do-cliente",
            ["oauthTokenUrl"] = "https://auth.example.com/oauth/token",
            ["oauthClientId"] = "cliente-1",
        };
        change?.Invoke(body);
        return body;
    }

    private async Task<(HttpStatusCode Status, string Raw)> PostAsync(string path, Dictionary<string, object?> body)
    {
        factory.TokenEndpoint.Reset();
        factory.McpServerHandler.RequestedUris.Clear();
        var response = await _client.PostAsJsonAsync(path, body);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private void AssertNothingSent()
    {
        Assert.Equal(0, factory.TokenEndpoint.RequestCount);
        Assert.Empty(factory.McpServerHandler.RequestedUris);
    }

    [Fact]
    public async Task HttpTokenUrl_IsRejected()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthTokenUrl"] = "http://auth.example.com/token"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"oauthTokenUrl\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.TokenUrlHttpsMessage, raw);
        AssertNothingSent();
    }

    [Fact]
    public async Task TokenUrlWithUserInfo_IsRejected_WithoutEchoingIt()
    {
        var (status, raw) = await PostAsync("/mcp-servers/test", Body(b => b["oauthTokenUrl"] = "https://cliente:segredo@auth.example.com/token"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"oauthTokenUrl\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.TokenUrlUserInfoMessage, raw);
        Assert.DoesNotContain("segredo", raw.Replace("segredo-do-cliente", string.Empty, StringComparison.Ordinal));
        AssertNothingSent();
    }

    [Fact]
    public async Task TokenUrlWithFragment_IsRejected()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthTokenUrl"] = "https://auth.example.com/token#x"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(OAuthClientCredentialsRules.TokenUrlFragmentMessage, raw);
    }

    [Fact]
    public async Task MissingTokenUrl_IsRejected()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b.Remove("oauthTokenUrl")));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(OAuthClientCredentialsRules.TokenUrlMissingMessage, raw);
    }

    [Fact]
    public async Task TokenUrlWithQuery_IsAccepted_AndKept()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthTokenUrl"] = "https://auth.example.com/token?tenant=t1"));

        Assert.Equal(HttpStatusCode.Created, status);
        Assert.Contains("\"oauthTokenUrl\":\"https://auth.example.com/token?tenant=t1\"", raw);
    }

    [Fact]
    public async Task MissingClientId_IsRejected()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b.Remove("oauthClientId")));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"oauthClientId\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.ClientIdMissingMessage, raw);
    }

    [Fact]
    public async Task ClientIdWithEdgeSpace_IsRejected()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthClientId"] = " cliente"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(OAuthClientCredentialsRules.ClientIdInvalidMessage, raw);
    }

    [Fact]
    public async Task SecretWithLineBreak_IsRejected_WithoutEchoingIt()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["credential"] = "segredo\r\nX-Injetado: 1"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"credential\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.SecretInvalidCharactersMessage, raw);
        Assert.DoesNotContain("X-Injetado", raw);
    }

    [Fact]
    public async Task MissingSecret_IsRejected_InCreateAndInTheUnsavedTest()
    {
        var create = await PostAsync("/mcp-servers", Body(b => b.Remove("credential")));
        var test = await PostAsync("/mcp-servers/test", Body(b => b.Remove("credential")));

        Assert.Equal(HttpStatusCode.BadRequest, create.Status);
        Assert.Contains(OAuthClientCredentialsRules.SecretMissingMessage, create.Raw);
        Assert.Equal(HttpStatusCode.BadRequest, test.Status);
        Assert.Contains(OAuthClientCredentialsRules.SecretMissingMessage, test.Raw);
        AssertNothingSent();
    }

    [Theory]
    [InlineData("mcp:read  mcp:write")]
    [InlineData(" mcp:read")]
    [InlineData("mcp:\"admin\"")]
    [InlineData("")]
    public async Task InvalidScope_IsRejected(string scope)
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthScope"] = scope));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"oauthScope\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.ScopeInvalidMessage, raw);
    }

    [Fact]
    public async Task UnknownAuthMethod_IsRejected()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthClientAuthMethod"] = "PrivateKeyJwt"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"oauthClientAuthMethod\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.InvalidAuthMethodMessage, raw);
    }

    [Fact]
    public async Task AuthMethod_IgnoresCase()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthClientAuthMethod"] = "clientsecretpost"));

        Assert.Equal(HttpStatusCode.Created, status);
        Assert.Contains("\"oauthClientAuthMethod\":\"ClientSecretPost\"", raw);
    }

    [Fact]
    public async Task AudienceWithEdgeSpace_IsRejected()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthAudience"] = " api"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"oauthAudience\"", raw);
        Assert.Contains(OAuthClientCredentialsRules.AudienceInvalidMessage, raw);
    }

    [Fact]
    public async Task SendResourceThatIsNotABoolean_IsRejected_InTheField()
    {
        var (status, raw) = await PostAsync("/mcp-servers", Body(b => b["oauthSendResource"] = "sim"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("\"oauthSendResource\"", raw);
    }
}

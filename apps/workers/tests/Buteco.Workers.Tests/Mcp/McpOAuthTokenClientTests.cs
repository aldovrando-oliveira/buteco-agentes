using System.Net;
using Buteco.OutboundDestinations;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.Mcp.OAuth;
using Buteco.Workers.Tests.Mcp.Support;
using Buteco.Workers.OutboundAuth;
using Microsoft.Extensions.Time.Testing;

namespace Buteco.Workers.Tests.Mcp;

/// <summary>
/// A cópia do cliente de token no apps/workers (change mcp-autenticacao-oauth-client-credentials, D8,
/// D12 e D14; tarefa 7.1): o mesmo pedido e a mesma classificação do apps/api, com a falha como
/// <see cref="OAuthTokenException"/>. E as cópias do <c>resource</c> e da redação do token.
/// </summary>
public class McpOAuthTokenClientTests
{
    private const string Secret = "segredo-do-cliente";

    private readonly FakeOAuthTokenEndpointHandler _endpoint = new();

    private OAuthTokenClient Client(TimeProvider? time = null) =>
        new(new McpOAuthTokenCacheTests.ByHostFactory(new Dictionary<string, FakeOAuthTokenEndpointHandler> { ["auth.example.com"] = _endpoint }), time ?? TimeProvider.System, new OAuthTokenSchedule());

    private static OAuthClientCredentialsConfiguration Config(
        OAuthClientAuthMethod method = OAuthClientAuthMethod.ClientSecretBasic,
        string? scope = null,
        string? audience = null,
        bool sendResource = true,
        string mcpUrl = "https://mcp.example.com/mcp",
        string clientId = "cliente-1",
        string tokenUrl = "https://auth.example.com/oauth/token") =>
        new(mcpUrl, tokenUrl, clientId, scope, method, audience, sendResource);

    private void Responds(HttpStatusCode status, string body) => _endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(status, body);

    [Fact]
    public async Task Basic_WithSpecialCharacters_ArrivesIntact()
    {
        await Client().RequestAsync(Config(clientId: "cliente:1 é"), "s3+cr/et=%&: ç~", CancellationToken.None);

        var request = Assert.Single(_endpoint.Requests);
        Assert.Equal("cliente:1 é", request.BasicClientId);
        Assert.Equal("s3+cr/et=%&: ç~", request.BasicClientSecret);
        Assert.False(request.Form.ContainsKey("client_secret"));
    }

    [Fact]
    public async Task ClientSecretPost_AndTheConditionalParameters()
    {
        await Client().RequestAsync(Config(OAuthClientAuthMethod.ClientSecretPost, scope: "mcp:read", audience: "https://api.exemplo.com", mcpUrl: "HTTPS://MCP.Example.com:8443/mcp?k=x"), Secret, CancellationToken.None);
        await Client().RequestAsync(Config(sendResource: false), Secret, CancellationToken.None);

        var first = _endpoint.Requests[0];
        Assert.Equal(Secret, first.Form["client_secret"]);
        Assert.False(first.Headers.ContainsKey("Authorization"));
        Assert.Equal("mcp:read", first.Form["scope"]);
        Assert.Equal("https://api.exemplo.com", first.Form["audience"]);
        Assert.Equal("https://mcp.example.com:8443/mcp", first.Form["resource"]);
        var second = _endpoint.Requests[1];
        Assert.False(second.Form.ContainsKey("scope"));
        Assert.False(second.Form.ContainsKey("audience"));
        Assert.False(second.Form.ContainsKey("resource"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":"invalid_client","error_description":"x"}""", "OAuthClientRejected")]
    [InlineData(HttpStatusCode.Unauthorized, "", "OAuthClientRejected")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"invalid_scope"}""", "TokenRequestRejected")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"sentinela_fora_da_lista"}""", "TokenRequestRejected")]
    [InlineData(HttpStatusCode.TemporaryRedirect, "", "TokenResponseInvalid")]
    [InlineData(HttpStatusCode.OK, """{"access_token":"abc","token_type":"mac"}""", "TokenResponseInvalid")]
    [InlineData(HttpStatusCode.OK, """{"access_token":"a\r\nb","token_type":"Bearer"}""", "TokenResponseInvalid")]
    [InlineData(HttpStatusCode.OK, """{"access_token":"abc","token_type":"Bearer","expires_in":0}""", "TokenResponseInvalid")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", "TokenEndpointUnavailable")]
    [InlineData(HttpStatusCode.TooManyRequests, "", "TokenEndpointUnavailable")]
    public async Task Failures_HaveTheReasonOfTheApi(HttpStatusCode status, string body, string reason)
    {
        Responds(status, body);

        var failure = await Assert.ThrowsAsync<OAuthTokenException>(() => Client().RequestAsync(Config(), Secret, CancellationToken.None));

        Assert.Equal(reason, failure.Reason);
        Assert.Equal("auth.example.com", failure.TokenHost);
        Assert.Equal((int)status, failure.TokenStatus);
        Assert.DoesNotContain(Secret, failure.Message);
    }

    [Theory]
    [InlineData("""{"access_token":"abc","token_type":"bearer","expires_in":300}""", 300)]
    [InlineData("""{"access_token":"abc","token_type":"Bearer"}""", null)]
    [InlineData("""{"access_token":"abc","token_type":"Bearer","expires_in":"3599"}""", 3599)]
    public async Task AUsableToken_IsAccepted(string body, int? expiresIn)
    {
        Responds(HttpStatusCode.OK, body);

        var token = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal("abc", token.AccessToken);
        Assert.Equal(expiresIn, token.ExpiresInSeconds);
    }

    [Fact]
    public async Task ANetworkFailure_IsUnavailable_WithTheCategory()
    {
        _endpoint.ThrowOnSend = new HttpRequestException(HttpRequestError.NameResolutionError, "mensagem-sentinela");

        var failure = await Assert.ThrowsAsync<OAuthTokenException>(() => Client().RequestAsync(Config(), Secret, CancellationToken.None));

        Assert.Equal("TokenEndpointUnavailable", failure.Reason);
        Assert.Equal("NameResolutionError", failure.NetworkCategory);
        Assert.DoesNotContain("sentinela", failure.Message);
        Assert.Null(failure.InnerException);
    }

    [Fact]
    public async Task TheGuardsRefusal_IsTokenEndpointBlocked()
    {
        _endpoint.ThrowOnSend = new HttpRequestException(HttpRequestError.ConnectionError, "conexão", new DestinationBlockedException(DestinationCategory.AlwaysBlocked));

        var failure = await Assert.ThrowsAsync<OAuthTokenException>(() => Client().RequestAsync(Config(), Secret, CancellationToken.None));

        Assert.Equal("TokenEndpointBlocked", failure.Reason);
        Assert.Null(failure.InnerException);
    }

    [Fact]
    public async Task AnEndpointThatNeverAnswers_FailsAtTheDeadline()
    {
        var time = new FakeTimeProvider();
        _endpoint.Hold = new TaskCompletionSource().Task;

        var pending = Client(time).RequestAsync(Config(), Secret, CancellationToken.None);
        while (_endpoint.RequestCount == 0)
        {
            await Task.Delay(10);
        }

        time.Advance(TimeSpan.FromSeconds(5));
        var failure = await Assert.ThrowsAsync<OAuthTokenException>(() => pending.WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Equal("TokenEndpointUnavailable", failure.Reason);
        Assert.Equal("Timeout", failure.NetworkCategory);
    }

    [Fact]
    public void Resource_AndRedaction_BehaveAsTheApiCopies()
    {
        Assert.Equal("https://mcp.example.com:8443/mcp", OAuthResource.From("HTTPS://MCP.Example.com:8443/mcp?api_key=x#f"));
        Assert.Equal("https://mcp.example.com/mcp", OAuthResource.From("https://mcp.example.com:443/mcp"));
        Assert.Equal("erro com [redigido] no corpo", OAuthRedaction.Redact("erro com tok-123 no corpo", "tok-123"));
        Assert.Equal("sem token", OAuthRedaction.Redact("sem token", null));
    }
}

using System.Net;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.OutboundAuth;
using Buteco.Api.Tests.Support;
using Buteco.OutboundDestinations;
using Microsoft.Extensions.Time.Testing;

namespace Buteco.Api.Tests;

/// <summary>
/// O pedido de token e a leitura da resposta (change mcp-autenticacao-oauth-client-credentials, D8 e
/// D12; tarefa 4.6), em unidade, com o endpoint de token falso no lugar do handler primário. O que só
/// o registro de produção prova (redirect não seguido, guarda de destino) está nos testes de
/// composição e no 5.8.
/// </summary>
public class McpOAuthTokenClientTests
{
    private const string TokenUrl = "https://auth.example.com/oauth/token";
    private const string Host = "auth.example.com";
    private const string Secret = "segredo-do-cliente";

    private readonly FakeOAuthTokenEndpointHandler _endpoint = new();

    // O cliente saiu do MCP (change catalogo-de-ferramentas, D5): o auxiliar passa o caller do MCP, e
    // as mensagens afirmadas aqui continuam as de antes, com o fecho dele.
    private McpTokenRequests Client(TimeProvider? time = null) => new(new OAuthTokenClient(new SingleHandlerFactory(_endpoint), time ?? TimeProvider.System));

    private static OAuthClientCredentialsConfiguration Config(
        OAuthClientAuthMethod method = OAuthClientAuthMethod.ClientSecretBasic,
        string? scope = null,
        string? audience = null,
        bool sendResource = true,
        string mcpUrl = "https://mcp.example.com/mcp",
        string clientId = "cliente-1",
        string tokenUrl = TokenUrl) =>
        new(mcpUrl, tokenUrl, clientId, scope, method, audience, sendResource);

    private void Responds(HttpStatusCode status, string body) => _endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(status, body);

    [Fact]
    public async Task Basic_WithSpecialCharacters_ArrivesIntact_AndTheBodyHasNoCredentials()
    {
        var result = await Client().RequestAsync(Config(clientId: "cliente:1 é"), "s3+cr/et=%&: ç~", CancellationToken.None);

        Assert.True(result.Succeeded);
        var request = Assert.Single(_endpoint.Requests);
        Assert.Equal("cliente:1 é", request.BasicClientId);
        Assert.Equal("s3+cr/et=%&: ç~", request.BasicClientSecret);
        Assert.False(request.Form.ContainsKey("client_id"));
        Assert.False(request.Form.ContainsKey("client_secret"));
        Assert.Equal("client_credentials", request.Form["grant_type"]);
        Assert.StartsWith("application/x-www-form-urlencoded", request.Headers["Content-Type"]);
        Assert.Contains("application/json", request.Headers["Accept"]);
    }

    [Fact]
    public async Task ClientSecretPost_PutsTheCredentialsInTheBody_WithoutAuthorization()
    {
        await Client().RequestAsync(Config(OAuthClientAuthMethod.ClientSecretPost), Secret, CancellationToken.None);

        var request = Assert.Single(_endpoint.Requests);
        Assert.Equal("client_credentials", request.Form["grant_type"]);
        Assert.Equal("cliente-1", request.Form["client_id"]);
        Assert.Equal(Secret, request.Form["client_secret"]);
        Assert.False(request.Headers.ContainsKey("Authorization"));
    }

    [Fact]
    public async Task Scope_GoesOnlyWhenPresent()
    {
        await Client().RequestAsync(Config(scope: "mcp:read mcp:write"), Secret, CancellationToken.None);
        await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal("mcp:read mcp:write", _endpoint.Requests[0].Form["scope"]);
        Assert.False(_endpoint.Requests[1].Form.ContainsKey("scope"));
    }

    [Fact]
    public async Task Audience_GoesOnlyWhenPresent()
    {
        await Client().RequestAsync(Config(audience: "https://api.exemplo.com"), Secret, CancellationToken.None);
        await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal("https://api.exemplo.com", _endpoint.Requests[0].Form["audience"]);
        Assert.False(_endpoint.Requests[1].Form.ContainsKey("audience"));
    }

    [Fact]
    public async Task Resource_IsTheMcpUrl_WithoutQueryAndFragment_AndOffWhenDisabled()
    {
        await Client().RequestAsync(Config(mcpUrl: "HTTPS://MCP.Example.com:8443/mcp?api_key=x"), Secret, CancellationToken.None);
        await Client().RequestAsync(Config(sendResource: false), Secret, CancellationToken.None);

        Assert.Equal("https://mcp.example.com:8443/mcp", _endpoint.Requests[0].Form["resource"]);
        Assert.False(_endpoint.Requests[1].Form.ContainsKey("resource"));
    }

    [Fact]
    public async Task TheTokenUrlQuery_IsPreserved()
    {
        await Client().RequestAsync(Config(tokenUrl: "https://auth.example.com/oauth/token?tenant=t1"), Secret, CancellationToken.None);

        Assert.Equal("?tenant=t1", Assert.Single(_endpoint.Requests).Uri.Query);
    }

    [Fact]
    public async Task Redirect_IsAnUnusableResponse()
    {
        _endpoint.Respond = _ => new HttpResponseMessage(HttpStatusCode.TemporaryRedirect) { Headers = { Location = new Uri("https://outro.example.com/token") } };

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenResponseInvalid, result.FailureReason);
        Assert.Single(_endpoint.Requests);
        Assert.Equal($"A resposta do endpoint de token {Host} não pode ser usada: redirect para outro endereço, que não é seguido. Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    [Fact]
    public async Task AnEndpointThatNeverAnswers_FailsAtTheDeadline()
    {
        var time = new FakeTimeProvider();
        var never = new TaskCompletionSource();
        _endpoint.Hold = never.Task;

        var pending = Client(time).RequestAsync(Config(), Secret, CancellationToken.None);
        while (_endpoint.RequestCount == 0)
        {
            await Task.Delay(10);
        }

        Assert.False(pending.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(5));
        var result = await pending.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(OAuthTokenFailureReason.TokenEndpointUnavailable, result.FailureReason);
        Assert.Equal($"Não foi possível obter o token em {Host}: tempo esgotado (5 s). Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    [Fact]
    public async Task TheCallersCancellation_StaysACancellation()
    {
        _endpoint.Hold = new TaskCompletionSource().Task;
        using var caller = new CancellationTokenSource();

        var pending = Client().RequestAsync(Config(), Secret, caller.Token);
        caller.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Theory]
    [InlineData("""{"access_token":"abc","token_type":"bearer","expires_in":300}""", 300)]
    [InlineData("""{"access_token":"abc","token_type":"Bearer"}""", null)]
    [InlineData("""{"access_token":"abc","token_type":"Bearer","expires_in":"3599"}""", 3599)]
    public async Task AUsableToken_IsAccepted(string body, int? expiresIn)
    {
        Responds(HttpStatusCode.OK, body);

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal("abc", result.AccessToken);
        Assert.Equal(expiresIn, result.ExpiresInSeconds);
    }

    [Theory]
    [InlineData("""{"access_token":"abc","token_type":"mac"}""", "token_type diferente de Bearer")]
    [InlineData("""{"access_token":"abc"}""", "token_type diferente de Bearer")]
    [InlineData("""{"access_token":"a\r\nb","token_type":"Bearer"}""", "access_token com caractere não permitido")]
    [InlineData("<html>não é token</html>", "resposta que não é JSON")]
    [InlineData("""{"token_type":"Bearer"}""", "resposta sem access_token")]
    [InlineData("""{"access_token":"abc","token_type":"Bearer","expires_in":0}""", "expires_in inválido")]
    [InlineData("""{"access_token":"abc","token_type":"Bearer","expires_in":-1}""", "expires_in inválido")]
    [InlineData("""{"access_token":"abc","token_type":"Bearer","expires_in":3600.5}""", "expires_in inválido")]
    [InlineData("""{"access_token":"abc","token_type":"Bearer","expires_in":1e20}""", "expires_in inválido")]
    public async Task AnUnusableSuccess_IsTokenResponseInvalid(string body, string what)
    {
        Responds(HttpStatusCode.OK, body);

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenResponseInvalid, result.FailureReason);
        Assert.Null(result.AccessToken);
        Assert.Equal($"A resposta do endpoint de token {Host} não pode ser usada: {what}. Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    [Fact]
    public async Task InvalidClient_IsOAuthClientRejected_WithoutTheDescription()
    {
        Responds(HttpStatusCode.Unauthorized, """{"error":"invalid_client","error_description":"Client secret is wrong"}""");

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.OAuthClientRejected, result.FailureReason);
        Assert.Equal($"O servidor de autorização {Host} recusou o cliente (401, invalid_client). Nenhuma requisição foi feita ao servidor MCP.", result.Message);
        Assert.DoesNotContain("Client secret is wrong", result.Message);
    }

    [Fact]
    public async Task A401WithoutCode_IsOAuthClientRejected()
    {
        Responds(HttpStatusCode.Unauthorized, string.Empty);

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.OAuthClientRejected, result.FailureReason);
        Assert.Equal($"O servidor de autorização {Host} recusou o cliente (401). Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    [Fact]
    public async Task InvalidScope_IsTokenRequestRejected_WithTheCode()
    {
        Responds(HttpStatusCode.BadRequest, """{"error":"invalid_scope"}""");

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenRequestRejected, result.FailureReason);
        Assert.Equal($"O servidor de autorização {Host} recusou o pedido de token (400, invalid_scope). Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    [Fact]
    public async Task ARejectionWithoutJson_CitesHostAndStatus()
    {
        Responds(HttpStatusCode.BadRequest, string.Empty);

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenRequestRejected, result.FailureReason);
        Assert.Equal($"O servidor de autorização {Host} recusou o pedido de token (400). Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    [Fact]
    public async Task ADescriptionThatCitesResource_AddsTheHint_WithoutShowingTheDescription()
    {
        Responds(HttpStatusCode.BadRequest, """{"error":"invalid_request","error_description":"AADSTS901002: The 'resource' request parameter isn't supported."}""");

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenRequestRejected, result.FailureReason);
        Assert.Contains("(400, invalid_request)", result.Message);
        Assert.Contains(OAuthTokenClient.ResourceHint.Trim(), result.Message);
        Assert.DoesNotContain("AADSTS901002", result.Message);
    }

    [Fact]
    public async Task InvalidTarget_AddsTheHint_OnlyWhenTheResourceWasSent()
    {
        Responds(HttpStatusCode.BadRequest, """{"error":"invalid_target"}""");

        var sent = await Client().RequestAsync(Config(), Secret, CancellationToken.None);
        var notSent = await Client().RequestAsync(Config(sendResource: false), Secret, CancellationToken.None);

        Assert.Equal($"O servidor de autorização {Host} recusou o pedido de token (400, invalid_target).{OAuthTokenClient.ResourceHint} Nenhuma requisição foi feita ao servidor MCP.", sent.Message);
        Assert.DoesNotContain(OAuthTokenClient.ResourceHint.Trim(), notSent.Message);
    }

    [Fact]
    public async Task WithoutTheSignals_NoResourceHint()
    {
        Responds(HttpStatusCode.BadRequest, """{"error":"invalid_scope"}""");

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.DoesNotContain(OAuthTokenClient.ResourceHint.Trim(), result.Message);
    }

    [Theory]
    [InlineData("invalid_client")]
    [InlineData("invalid_scope")]
    public async Task TheDescription_NeverAppears_EvenWithTheSecret(string error)
    {
        Responds(HttpStatusCode.BadRequest, $$"""{"error":"{{error}}","error_description":"{{Secret}} descricao-sentinela"}""");

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.DoesNotContain(Secret, result.Message);
        Assert.DoesNotContain("descricao-sentinela", result.Message);
    }

    [Fact]
    public async Task AnErrorOutsideTheRegisteredList_IsNotShown()
    {
        Responds(HttpStatusCode.BadRequest, """{"error":"sentinela_fora_da_lista"}""");

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenRequestRejected, result.FailureReason);
        Assert.Equal($"O servidor de autorização {Host} recusou o pedido de token (400). Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    public async Task UnavailableStatuses_AreTokenEndpointUnavailable(HttpStatusCode status)
    {
        Responds(status, string.Empty);

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenEndpointUnavailable, result.FailureReason);
        Assert.Equal($"Não foi possível obter o token em {Host}: HTTP {(int)status}. Nenhuma requisição foi feita ao servidor MCP.", result.Message);
    }

    // A causa de rede é o texto de categoria do S2, comparado com a constante (D12).
    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, McpFailureClassification.NameResolutionMessage)]
    [InlineData(HttpRequestError.ConnectionError, McpFailureClassification.ConnectionMessage)]
    [InlineData(HttpRequestError.SecureConnectionError, McpFailureClassification.SecureConnectionMessage)]
    [InlineData(HttpRequestError.Unknown, "Não foi possível conectar ao servidor.")]
    public async Task NetworkFailures_UseTheCategoryTextOfTheS2(HttpRequestError error, string sentence)
    {
        _endpoint.ThrowOnSend = new HttpRequestException(error, "mensagem-da-excecao-sentinela");

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        var cause = char.ToLowerInvariant(sentence[0]) + sentence[1..^1];
        Assert.Equal(OAuthTokenFailureReason.TokenEndpointUnavailable, result.FailureReason);
        Assert.Equal($"Não foi possível obter o token em {Host}: {cause}. Nenhuma requisição foi feita ao servidor MCP.", result.Message);
        Assert.DoesNotContain("sentinela", result.Message);
        Assert.DoesNotContain(error.ToString(), result.Message);
    }

    // A recusa da guarda chega embrulhada numa HttpRequestException de conexão, e é reconhecida
    // antes da classificação de rede (D12).
    [Fact]
    public async Task TheGuardsRefusal_IsTokenEndpointBlocked_NotANetworkFailure()
    {
        _endpoint.ThrowOnSend = new HttpRequestException(HttpRequestError.ConnectionError, "conexão", new DestinationBlockedException(DestinationCategory.AlwaysBlocked));

        var result = await Client().RequestAsync(Config(), Secret, CancellationToken.None);

        Assert.Equal(OAuthTokenFailureReason.TokenEndpointBlocked, result.FailureReason);
        Assert.Equal("O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita.", result.Message);
    }

    private sealed class McpTokenRequests(OAuthTokenClient client)
    {
        public Task<OAuthTokenResult> RequestAsync(OAuthClientCredentialsConfiguration configuration, string clientSecret, CancellationToken cancellationToken) =>
            client.RequestAsync(configuration, clientSecret, McpOAuthTokenCaller.Instance, cancellationToken);
    }

    private sealed class SingleHandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
    }
}

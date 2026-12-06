using System.Net;
using Buteco.OutboundDestinations;
using Buteco.Workers.Http;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.Mcp;
using Buteco.Workers.Mcp.OAuth;
using Buteco.Workers.Mcp.Security;
using Buteco.Workers.Tests.Support;
using Buteco.Workers.Tests.Mcp.Support;
using Buteco.Workers.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Buteco.Workers.Tests.Mcp;

/// <summary>
/// A resolução de tools com o tipo OAuthClientCredentials (change
/// mcp-autenticacao-oauth-client-credentials, D7, D10, D11, D12 e D16; tarefas 8.7, 8.9, 10.2 e 10.4):
/// a degradação por servidor, o log sem segredo e sem exceção, o motivo próprio da URL de token
/// bloqueada e o registro de produção do client de token. As linhas de log são as reais do logger.
/// </summary>
public class McpToolSetResolverOAuthTests(WorkerInfrastructureFixture fixture) : IClassFixture<WorkerInfrastructureFixture>
{
    private const string EncryptionKey = "NtxqjqnKG3sqy52PFRh/SGk573bsE9TrDtKOsDiR8uc=";
    private const string Secret = "SEGREDO-oauth-do-cliente";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-30T12:00:00Z"));
    private readonly FakeMcpServerHttpMessageHandler _mcp = new();
    private readonly Dictionary<string, FakeOAuthTokenEndpointHandler> _endpoints = new(StringComparer.OrdinalIgnoreCase);
    private readonly CapturingLogger _logger = new();

    private FakeOAuthTokenEndpointHandler Endpoint(string host, string token = "token-emitido", int? expiresIn = 900)
    {
        var endpoint = new FakeOAuthTokenEndpointHandler();
        var expires = expiresIn is null ? string.Empty : $",\"expires_in\":{expiresIn}";
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.OK, $$"""{"access_token":"{{token}}","token_type":"Bearer"{{expires}}}""");
        _endpoints[host] = endpoint;
        return endpoint;
    }

    private McpToolSetResolver Resolver(IHttpClientFactory? tokenFactory = null)
    {
        var cipher = new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey }));
        var schedule = new OAuthTokenSchedule();
        var cache = new OAuthTokenCache(new OAuthTokenClient(tokenFactory ?? new McpOAuthTokenCacheTests.ByHostFactory(_endpoints), _time, schedule), schedule, _time);
        var factory = new McpTransportFactory(new SingleClientFactory(new HttpClient(_mcp)), new FixedHandlerFactory(_mcp), cache);
        return new McpToolSetResolver(cipher, factory, _logger);
    }

    private static string UniqueServerUrl() => $"https://fake-mcp-{Guid.NewGuid():N}.test/mcp";

    [Fact]
    public async Task ATokenFailure_DegradesOnlyThatServer_WithAWarningWithoutTheSecret()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var okUrl = UniqueServerUrl();
        _mcp.ConfigureServer(okUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("buscar")] });
        var okId = await SeedServerAsync("Servidor Sem Auth", okUrl, "None");
        var oauthUrl = UniqueServerUrl();
        _mcp.ConfigureServer(oauthUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("consultar")] });
        var endpoint = Endpoint("auth.example.com");
        endpoint.Respond = _ => FakeOAuthTokenEndpointHandler.Json(HttpStatusCode.Unauthorized, $$"""{"error":"invalid_client","error_description":"{{Secret}} descricao-sentinela"}""");
        var oauthId = await SeedServerAsync("Servidor OAuth", oauthUrl, "OAuthClientCredentials", tokenUrl: "https://auth.example.com/token");
        await BindAsync(agentId, okId, ["buscar"]);
        await BindAsync(agentId, oauthId, ["consultar"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await Resolver().ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Contains(toolSet.Tools, tool => tool.Name.EndsWith("buscar", StringComparison.Ordinal));
        Assert.DoesNotContain(toolSet.Tools, tool => tool.Name.EndsWith("consultar", StringComparison.Ordinal));
        Assert.Equal(0, _mcp.CountRequests(oauthUrl, "initialize"));
        var warning = Assert.Single(_logger.Lines, line => line.Contains(oauthId.ToString(), StringComparison.Ordinal));
        Assert.Contains("OAuthClientRejected", warning);
        Assert.Contains("auth.example.com", warning);
        Assert.All(_logger.Lines, line =>
        {
            Assert.DoesNotContain(Secret, line);
            Assert.DoesNotContain("descricao-sentinela", line);
        });
    }

    [Fact]
    public async Task ATokenEndpointThatNeverAnswers_DegradesWithinTheDeadline()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var url = UniqueServerUrl();
        _mcp.ConfigureServer(url, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("consultar")] });
        var endpoint = Endpoint("auth.example.com");
        endpoint.Hold = new TaskCompletionSource().Task;
        var id = await SeedServerAsync("Servidor Lento", url, "OAuthClientCredentials", tokenUrl: "https://auth.example.com/token");
        await BindAsync(agentId, id, ["consultar"]);

        await using var dbContext = CreateDbContext();
        var resolving = Resolver().ResolveAsync(dbContext, agentId, CancellationToken.None);
        while (endpoint.RequestCount == 0)
        {
            await Task.Delay(10);
        }

        _time.Advance(TimeSpan.FromSeconds(5));
        await using var toolSet = await resolving.WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Empty(toolSet.Tools);
        Assert.Contains(_logger.Lines, line => line.Contains("TokenEndpointUnavailable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnInvalidSavedConfiguration_DegradesWithoutAskingForAToken()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var url = UniqueServerUrl();
        _mcp.ConfigureServer(url, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("consultar")] });
        var endpoint = Endpoint("auth.example.com");
        var id = await SeedServerAsync("Servidor http", url, "OAuthClientCredentials", tokenUrl: "http://auth.example.com/token");
        await BindAsync(agentId, id, ["consultar"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await Resolver().ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.Equal(0, endpoint.RequestCount);
        Assert.Equal(0, _mcp.TotalRequestsReceived);
        Assert.Contains(_logger.Lines, line => line.Contains("oauthTokenUrl", StringComparison.Ordinal));
    }

    // A URL de token bloqueada pela guarda de produção sai com o motivo próprio, sem o endereço.
    [Fact]
    public async Task ABlockedTokenUrl_DegradesWithItsOwnReason()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var url = UniqueServerUrl();
        _mcp.ConfigureServer(url, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("consultar")] });
        var id = await SeedServerAsync("Servidor Bloqueado", url, "OAuthClientCredentials", tokenUrl: "https://metadados-token.teste/token");
        await BindAsync(agentId, id, ["consultar"]);
        var guarded = new GuardedFactory((host, _) => ValueTask.FromResult(host == "metadados-token.teste" ? [IPAddress.Parse("169.254.169.254")] : Array.Empty<IPAddress>()));

        await using var dbContext = CreateDbContext();
        await using var toolSet = await Resolver(guarded).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.Equal(0, _mcp.TotalRequestsReceived);
        var warning = Assert.Single(_logger.Lines, line => line.Contains(id.ToString(), StringComparison.Ordinal));
        Assert.Contains("TokenEndpointBlocked", warning);
        Assert.DoesNotContain("DestinationBlocked", warning);
        Assert.DoesNotContain("169.254", warning);
    }

    // O token ecoado no corpo de erro do servidor MCP não chega ao log (D10).
    [Fact]
    public async Task ATokenEchoedByTheMcpServer_DoesNotReachTheLog()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var url = UniqueServerUrl();
        Endpoint("auth.example.com", token: "token-ecoado-123");
        _mcp.ConfigureServer(url, new FakeMcpServerConfig { RespondWithStatus = HttpStatusCode.InternalServerError, ErrorBody = "erro com token-ecoado-123" });
        var id = await SeedServerAsync("Servidor Eco", url, "OAuthClientCredentials", tokenUrl: "https://auth.example.com/token");
        await BindAsync(agentId, id, ["consultar"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await Resolver().ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.NotEmpty(_logger.Lines);
        Assert.All(_logger.Lines, line => Assert.DoesNotContain("token-ecoado-123", line));
    }

    // 8.9 (D16): o servidor MCP de um servidor OAuth que responde 307, pelo handler primário do
    // registro de produção do client do MCP (sem redirect), sai do conjunto, e o destino do redirect
    // não recebe nenhuma conexão. Os dois são listeners reais em loopback (AllowLoopback ligado).
    [Fact]
    public async Task ARedirectOfTheMcpServer_DoesNotCarryTheToken()
    {
        using var target = new RedirectingListener(status: 200);
        using var server = new RedirectingListener(status: 307, location: $"{target.Url}/mcp");
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        Endpoint("auth.example.com");
        var id = await SeedServerAsync("Servidor Redirect", $"{server.Url}/mcp", "OAuthClientCredentials", tokenUrl: "https://auth.example.com/token");
        await BindAsync(agentId, id, ["consultar"]);

        var services = new ServiceCollection();
        services.AddLogging();
        McpTransportFactory.AddHttpClient(services);
        services.Configure<DestinationPolicyOptions>(options => options.AllowLoopback = true);
        await using var provider = services.BuildServiceProvider();
        var cipher = new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey }));
        var schedule = new OAuthTokenSchedule();
        var cache = new OAuthTokenCache(new OAuthTokenClient(new McpOAuthTokenCacheTests.ByHostFactory(_endpoints), _time, schedule), schedule, _time);
        var resolver = new McpToolSetResolver(cipher, new McpTransportFactory(provider.GetRequiredService<IHttpClientFactory>(), provider.GetRequiredService<IHttpMessageHandlerFactory>(), cache), _logger);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await resolver.ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.True(server.AcceptedConnections > 0);
        Assert.Equal(0, target.AcceptedConnections);
        var line = Assert.Single(_logger.Lines);
        Assert.Contains("RedirectRefused", line);
        Assert.Contains("307", line);
    }

    // 10.2 e 10.4: o client OAuthToken do registro de produção.
    [Fact]
    public void TheTokenClient_InTheProductionRegistration_HasTheGuard_NoProxy_NoRedirect_TheTimeout_AndRedaction()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        McpTransportFactory.AddHttpClient(services);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(OAuthTokenClient.HttpClientName);
        Assert.True(options.ShouldRedactHeaderValue("Authorization"));

        var builder = new TestHandlerBuilder(provider, OAuthTokenClient.HttpClientName);
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        var handler = Assert.IsType<SocketsHttpHandler>(builder.PrimaryHandler);
        Assert.NotNull(handler.ConnectCallback);
        Assert.False(handler.UseProxy);
        Assert.False(handler.AllowAutoRedirect);
        Assert.Equal(OutboundConnectTimeout.Value, handler.ConnectTimeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, provider.GetRequiredService<IHttpClientFactory>().CreateClient(OAuthTokenClient.HttpClientName).Timeout);
    }

    // 10.4: o HttpClient por servidor do tipo novo é montado sobre o handler do client do MCP, com o
    // mesmo ConnectTimeout.
    [Fact]
    public void ThePerServerClient_OfTheNewType_KeepsTheMcpClientsConnectTimeout()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        McpTransportFactory.AddHttpClient(services);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(McpTransportFactory.HttpClientName);
        var builder = new TestHandlerBuilder(provider, McpTransportFactory.HttpClientName);
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        Assert.Equal(OutboundConnectTimeout.Value, Assert.IsType<SocketsHttpHandler>(builder.PrimaryHandler).ConnectTimeout);
        Assert.NotNull(provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(McpTransportFactory.HttpClientName));
    }

    private AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(fixture.Postgres.GetConnectionString()).Options);

    private async Task SeedAgentAsync(Guid agentId)
    {
        var now = DateTimeOffset.UtcNow;
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agents ("Id", "Name", "Instructions", "Provider", "Model", "CreatedAt", "UpdatedAt")
             VALUES ({agentId}, {"Atendente"}, {"Responda."}, {(string?)null}, {(string?)null}, {now}, {now})
             """);
    }

    private async Task<Guid> SeedServerAsync(string name, string url, string authType, string? tokenUrl = null)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var isOAuth = authType == "OAuthClientCredentials";
        var credential = isOAuth ? new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey })).Encrypt(Secret) : null;
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO mcp_servers ("Id", "Name", "Description", "Url", "AuthType", "EncryptedCredential", "OAuthTokenUrl", "OAuthClientId", "OAuthClientAuthMethod", "OAuthSendResource", "IsActive", "CreatedAt", "UpdatedAt")
             VALUES ({id}, {name}, {""}, {url}, {authType}, {credential}, {tokenUrl}, {(isOAuth ? "cliente-1" : null)}, {(isOAuth ? "ClientSecretBasic" : null)}, {(isOAuth ? true : (bool?)null)}, {true}, {now}, {now})
             """);
        return id;
    }

    private async Task BindAsync(Guid agentId, Guid serverId, IReadOnlyList<string> allowedTools)
    {
        await using var dbContext = CreateDbContext();
        var json = System.Text.Json.JsonSerializer.Serialize(allowedTools);
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agent_mcp_servers ("AgentId", "McpServerId", allowed_tools)
             VALUES ({agentId}, {serverId}, {json}::jsonb)
             """);
    }

    private sealed class CapturingLogger : ILogger<McpToolSetResolver>
    {
        private readonly List<string> _lines = [];

        public IReadOnlyList<string> Lines
        {
            get
            {
                lock (_lines)
                {
                    return _lines.ToList();
                }
            }
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_lines)
            {
                _lines.Add(formatter(state, exception) + (exception is null ? string.Empty : Environment.NewLine + exception));
            }
        }
    }

    private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class FixedHandlerFactory(HttpMessageHandler inner) : IHttpMessageHandlerFactory
    {
        public HttpMessageHandler CreateHandler(string name) => new NonDisposing(inner);

        private sealed class NonDisposing(HttpMessageHandler inner) : DelegatingHandler(inner)
        {
            protected override void Dispose(bool disposing)
            {
            }
        }
    }

    // O client de token com o handler da guarda de produção e um DNS de teste.
    private sealed class GuardedFactory(DestinationResolver resolver) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(GuardedConnect.CreateHandler(new DestinationPolicyOptions(), resolver)) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private sealed class TestHandlerBuilder(IServiceProvider services, string name) : HttpMessageHandlerBuilder
    {
        public override string? Name { get; set; } = name;

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services { get; } = services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }
}

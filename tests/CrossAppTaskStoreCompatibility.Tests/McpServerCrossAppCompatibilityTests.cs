using CrossAppTaskStoreCompatibility.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;
using ApiAgent = Buteco.Api.Agents.Entities.Agent;
using ApiAgentMcpServer = Buteco.Api.AgentMcpBindings.Entities.AgentMcpServer;
using ApiAuthType = Buteco.Api.McpServers.Entities.McpServerAuthType;
using ApiCipher = Buteco.Api.McpServers.Security.AesGcmMcpCredentialCipher;
using ApiCryptoOptions = Buteco.Api.McpServers.Security.McpCryptoOptions;
using ApiDbContext = Buteco.Api.Infrastructure.AppDbContext;
using ApiMcpServer = Buteco.Api.McpServers.Entities.McpServer;
using ApiAuthMethod = Buteco.Api.McpServers.Entities.McpOAuthClientAuthMethod;
using ApiOAuthSettings = Buteco.Api.McpServers.Entities.McpOAuthSettings;
using WorkerCipher = Buteco.Workers.Mcp.Security.AesGcmMcpCredentialCipher;
using WorkerCryptoOptions = Buteco.Workers.Mcp.Security.McpCryptoOptions;
using WorkerDbContext = Buteco.Workers.Infrastructure.AppDbContext;
using WorkerResolver = Buteco.Workers.Mcp.McpToolSetResolver;
using WorkerTransportFactory = Buteco.Workers.Mcp.McpTransportFactory;
using WorkerTokenCache = Buteco.Workers.Mcp.OAuth.McpOAuthTokenCache;
using WorkerTokenClient = Buteco.Workers.Mcp.OAuth.McpOAuthTokenClient;
using WorkerTokenSchedule = Buteco.Workers.Mcp.OAuth.McpOAuthTokenSchedule;

namespace CrossAppTaskStoreCompatibility.Tests;

/// <summary>
/// Acordo entre <c>apps/api</c> e <c>apps/workers</c> sobre <c>mcp_servers</c>
/// (change mcp-autenticacao-header-customizado, D5, convenções 11 e 12): a
/// linha é gravada pelo contexto, pela entidade e pela cifra REAIS de
/// <c>apps/api</c>, e lida pelo contexto e pelo resolvedor REAIS de
/// <c>apps/workers</c> — nunca uma linha montada pelo teste com a configuração
/// dos dois lados. O banco é migrado só por <c>apps/api</c>, como em produção.
/// </summary>
public class McpServerCrossAppCompatibilityTests : IAsyncLifetime
{
    // Valor fictício de teste, o mesmo nos dois lados — em produção é a variável
    // MCP_CREDENTIAL_ENCRYPTION_KEY, byte-idêntica em api e workers.
    private const string EncryptionKey = "NtxqjqnKG3sqy52PFRh/SGk573bsE9TrDtKOsDiR8uc=";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("buteco_cross_app_mcp_test")
        .WithUsername("buteco")
        .WithPassword("buteco_test_password")
        .Build();

    private IServiceScopeFactory _apiScopeFactory = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        var apiServices = new ServiceCollection();
        apiServices.AddDbContext<ApiDbContext>(options => options.UseButecoAgentsNpgsql(_postgres.GetConnectionString()));
        _apiScopeFactory = apiServices.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        using var scope = _apiScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApiDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    // Guarda da tarefa 8.2. Afirma o NOME lido, não só "não lançou": com o
    // conversor tolerante de apps/workers (D5), um membro que faltasse lá
    // materializaria como null sem exceção — e é esse o caso que o guarda existe
    // para pegar.
    [Fact]
    public async Task EveryAuthTypeWrittenByApi_IsReadByWorkersWithTheSameName()
    {
        var written = new Dictionary<Guid, ApiAuthType>();

        using (var scope = _apiScopeFactory.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
            foreach (var authType in Enum.GetValues<ApiAuthType>())
            {
                var server = new ApiMcpServer(
                    $"Servidor {authType}",
                    "Descrição",
                    "https://mcp.example.com",
                    authType,
                    authType == ApiAuthType.None ? null : ApiCipher().Encrypt("SEGREDO-acordo"),
                    authType == ApiAuthType.CustomHeader ? "X-API-TOKEN" : null);
                dbContext.McpServers.Add(server);
                written[server.Id] = authType;
            }

            await dbContext.SaveChangesAsync();
        }

        await using var workerContext = CreateWorkerContext();
        var read = await workerContext.McpServers.AsNoTracking()
            .Where(server => written.Keys.Contains(server.Id))
            .ToDictionaryAsync(server => server.Id, server => server.AuthType);

        Assert.Equal(written.Count, read.Count);
        foreach (var (id, authType) in written)
        {
            Assert.Equal(authType.ToString(), read[id]?.ToString());
        }
    }

    // Tarefa 8.3: a credencial cifrada por apps/api, decifrada por apps/workers,
    // sai no header configurado, e nada vai em Authorization.
    [Fact]
    public async Task CustomHeaderRowWrittenByApi_IsResolvedByWorkers_AndTheServerReceivesTheOriginalCredential()
    {
        Guid agentId;
        using (var scope = _apiScopeFactory.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
            var agent = new ApiAgent("Agente MCP cruzado", "Instruções.", "openai", "gpt-5.6-sol", null, []);
            var server = new ApiMcpServer(
                "Servidor Header Cruzado",
                "Descrição",
                "https://mcp-cruzado.example.com/mcp",
                ApiAuthType.CustomHeader,
                ApiCipher().Encrypt("SEGREDO-cruzado"),
                "X-API-TOKEN");
            dbContext.Agents.Add(agent);
            dbContext.McpServers.Add(server);
            dbContext.AgentMcpServers.Add(new ApiAgentMcpServer(agent.Id, server.Id, ["search"]));
            await dbContext.SaveChangesAsync();
            agentId = agent.Id;
        }

        var handler = new CrossAppFakeMcpServerHandler(["search"]);
        var resolver = new WorkerResolver(
            new WorkerCipher(Microsoft.Extensions.Options.Options.Create(new WorkerCryptoOptions { CredentialEncryptionKey = EncryptionKey })),
            new WorkerTransportFactory(new SingleClientHttpClientFactory(new HttpClient(handler))),
            NullLogger<WorkerResolver>.Instance);

        await using var workerContext = CreateWorkerContext();
        await using (var toolSet = await resolver.ResolveAsync(workerContext, agentId, CancellationToken.None))
        {
            Assert.Single(toolSet.Tools);
        }

        var received = handler.ReceivedHeaders;
        Assert.NotEmpty(received);
        Assert.All(received, headers => Assert.Equal("SEGREDO-cruzado", headers["X-API-TOKEN"]));
        Assert.All(received, headers => Assert.False(headers.ContainsKey("Authorization")));
    }

    // Tarefa 9.3: os campos OAuth gravados pelo apps/api são lidos pelo apps/workers com os mesmos
    // valores, e o método pelo NOME (o conversor tolerante leria um nome que faltasse como null).
    [Fact]
    public async Task OAuthRowWrittenByApi_IsReadByWorkersWithTheSameValues()
    {
        Guid id;
        using (var scope = _apiScopeFactory.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
            var server = new ApiMcpServer(
                "Servidor OAuth Lido",
                "Descrição",
                "https://mcp.example.com/mcp",
                ApiAuthType.OAuthClientCredentials,
                ApiCipher().Encrypt("SEGREDO-oauth"),
                oauth: new ApiOAuthSettings("https://auth.example.com/token?tenant=t1", "cliente-acordo", "mcp:read mcp:write", ApiAuthMethod.ClientSecretPost, "https://api.exemplo.com", false));
            dbContext.McpServers.Add(server);
            await dbContext.SaveChangesAsync();
            id = server.Id;
        }

        await using var workerContext = CreateWorkerContext();
        var read = await workerContext.McpServers.AsNoTracking().SingleAsync(server => server.Id == id);

        Assert.Equal("OAuthClientCredentials", read.AuthType?.ToString());
        Assert.Equal("https://auth.example.com/token?tenant=t1", read.OAuthTokenUrl);
        Assert.Equal("cliente-acordo", read.OAuthClientId);
        Assert.Equal("mcp:read mcp:write", read.OAuthScope);
        Assert.Equal("ClientSecretPost", read.OAuthClientAuthMethod?.ToString());
        Assert.Equal("https://api.exemplo.com", read.OAuthAudience);
        Assert.False(read.OAuthSendResource);
    }

    // Tarefas 9.1 a 9.3 (convenção 11): a linha OAuth gravada pelo AppDbContext e pela cifra do
    // apps/api é resolvida pelo McpToolSetResolver real com a cifra do apps/workers; o endpoint de
    // token falso confere o pedido como um servidor faria, e o servidor MCP só aceita o token emitido.
    [Fact]
    public async Task OAuthRowWrittenByApi_IsResolvedByWorkers_WithTheTokenFromTheEndpoint()
    {
        Guid agentId;
        using (var scope = _apiScopeFactory.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
            var agent = new ApiAgent("Agente OAuth cruzado", "Instruções.", "openai", "gpt-5.6-sol", null, []);
            var server = new ApiMcpServer(
                "Servidor OAuth Cruzado",
                "Descrição",
                "https://mcp-oauth-cruzado.example.com/mcp?api_key=k",
                ApiAuthType.OAuthClientCredentials,
                ApiCipher().Encrypt("SEGREDO oauth: cruzado"),
                oauth: new ApiOAuthSettings("https://auth-cruzado.example.com/token", "cliente:cruzado", "mcp:read", ApiAuthMethod.ClientSecretBasic, null, true));
            dbContext.Agents.Add(agent);
            dbContext.McpServers.Add(server);
            dbContext.AgentMcpServers.Add(new ApiAgentMcpServer(agent.Id, server.Id, ["search"]));
            await dbContext.SaveChangesAsync();
            agentId = agent.Id;
        }

        var tokenEndpoint = new CrossAppFakeOAuthTokenEndpoint("cliente:cruzado", "SEGREDO oauth: cruzado", "mcp:read", "https://mcp-oauth-cruzado.example.com/mcp");
        var mcp = new CrossAppFakeMcpServerHandler(["search"], bearer => bearer is not null && tokenEndpoint.Issued.Contains(bearer));
        var schedule = new WorkerTokenSchedule();
        var cache = new WorkerTokenCache(new WorkerTokenClient(new SingleClientHttpClientFactory(new HttpClient(tokenEndpoint)), TimeProvider.System, schedule), schedule, TimeProvider.System);
        var resolver = new WorkerResolver(
            new WorkerCipher(Microsoft.Extensions.Options.Options.Create(new WorkerCryptoOptions { CredentialEncryptionKey = EncryptionKey })),
            new WorkerTransportFactory(new SingleClientHttpClientFactory(new HttpClient(mcp)), new FixedHandlerFactory(mcp), cache),
            NullLogger<WorkerResolver>.Instance);

        await using var workerContext = CreateWorkerContext();
        await using (var toolSet = await resolver.ResolveAsync(workerContext, agentId, CancellationToken.None))
        {
            Assert.Single(toolSet.Tools);
        }

        Assert.Empty(tokenEndpoint.Refusals);
        var token = Assert.Single(tokenEndpoint.Issued);
        Assert.NotEmpty(mcp.ReceivedHeaders);
        Assert.All(mcp.ReceivedHeaders, headers => Assert.Equal($"Bearer {token}", headers["Authorization"]));
        Assert.All(mcp.ReceivedHeaders, headers => Assert.DoesNotContain(headers.Values, value => value.Contains("SEGREDO", StringComparison.Ordinal)));
    }

    private static ApiCipher ApiCipher() =>
        new(Microsoft.Extensions.Options.Options.Create(new ApiCryptoOptions { CredentialEncryptionKey = EncryptionKey }));

    private WorkerDbContext CreateWorkerContext() =>
        new(new DbContextOptionsBuilder<WorkerDbContext>().UseButecoAgentsNpgsql(_postgres.GetConnectionString()).Options);

    private sealed class SingleClientHttpClientFactory(HttpClient client) : IHttpClientFactory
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
}

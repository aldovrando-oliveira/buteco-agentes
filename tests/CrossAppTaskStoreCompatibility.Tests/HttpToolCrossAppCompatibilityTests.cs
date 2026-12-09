using System.Text.Json.Nodes;
using Buteco.HttpToolContract;
using CrossAppTaskStoreCompatibility.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ApiAgent = Buteco.Api.Agents.Entities.Agent;
using ApiAuthMethod = Buteco.Api.OutboundAuth.OAuthClientAuthMethod;
using ApiAuthType = Buteco.Api.OutboundAuth.OutboundAuthType;
using ApiBinding = Buteco.Api.AgentHttpToolBindings.Entities.AgentHttpToolOperation;
using ApiCipher = Buteco.Api.HttpTools.Security.AesGcmHttpToolCredentialCipher;
using ApiCryptoOptions = Buteco.Api.HttpTools.Security.HttpToolCryptoOptions;
using ApiDbContext = Buteco.Api.Infrastructure.AppDbContext;
using ApiHttpTool = Buteco.Api.HttpTools.Entities.HttpTool;
using ApiOAuthSettings = Buteco.Api.OutboundAuth.OAuthClientCredentialsSettings;
using ApiOperation = Buteco.Api.HttpTools.Entities.HttpToolOperation;
using ApiOperationDetails = Buteco.Api.HttpTools.Entities.HttpToolOperationDetails;
using ApiParameter = Buteco.Api.HttpTools.Entities.HttpToolOperationParameter;
using ApiPreview = Buteco.Api.HttpTools.Operations.HttpToolOperationPreview;
using Testcontainers.PostgreSql;
using WorkerCipher = Buteco.Workers.HttpTools.Security.AesGcmHttpToolCredentialCipher;
using WorkerCryptoOptions = Buteco.Workers.HttpTools.Security.HttpToolCryptoOptions;
using WorkerDbContext = Buteco.Workers.Infrastructure.AppDbContext;
using WorkerHttpClients = Buteco.Workers.HttpTools.HttpToolHttpClients;
using WorkerInvoker = Buteco.Workers.HttpTools.HttpToolInvoker;
using WorkerParameterRow = Buteco.Workers.HttpTools.Entities.HttpToolOperationParameterRow;
using WorkerResolver = Buteco.Workers.HttpTools.HttpToolSetResolver;
using WorkerTokenCache = Buteco.Workers.OutboundAuth.OAuthTokenCache;
using WorkerTokenClient = Buteco.Workers.OutboundAuth.OAuthTokenClient;
using WorkerTokenSchedule = Buteco.Workers.OutboundAuth.OAuthTokenSchedule;

namespace CrossAppTaskStoreCompatibility.Tests;

/// <summary>
/// Acordo entre <c>apps/api</c> e <c>apps/workers</c> sobre as três tabelas das Ferramentas (change
/// execucao-de-ferramentas, D13; convenção 11): as linhas são gravadas pelo contexto, pelas entidades e pela cifra
/// REAIS do apps/api, e lidas pelo contexto, pela cifra e pelo resolvedor REAIS do apps/workers. O banco é migrado
/// só pelo apps/api, como em produção. A definição da função que o worker resolve é comparada com a prévia real do
/// apps/api para a mesma operação (R7 pelo artefato real, não por ida e volta do mesmo tipo).
/// </summary>
public class HttpToolCrossAppCompatibilityTests : IAsyncLifetime
{
    // Valor fictício de teste, o mesmo nos dois lados: em produção é HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY.
    private const string EncryptionKey = "QUVPYDZBoXc/5td07aAtb28F3M4Hoo3nYUxn8RX0b1w=";

    private const string Body = """{"type":"object","properties":{"zeta":{"type":"string","maxLength":10},"alfa":{"type":"object","properties":{"y":{"type":"integer","minimum":1}}},"meio":{"type":"array","items":{"type":"string"}}},"required":["zeta"]}""";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("buteco_cross_app_http_tool_test")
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

    private static ApiCipher ApiCipher() => new(Options.Create(new ApiCryptoOptions { CredentialEncryptionKey = EncryptionKey }));

    private static WorkerCipher WorkerCipher() => new(Options.Create(new WorkerCryptoOptions { CredentialEncryptionKey = EncryptionKey }));

    private WorkerDbContext CreateWorkerContext() =>
        new(new DbContextOptionsBuilder<WorkerDbContext>().UseButecoAgentsNpgsql(_postgres.GetConnectionString()).Options);

    // As quatro autenticações e os dois métodos OAuth: o nome lido é o gravado, a credencial decifra para a
    // original, e o resource é o gravado.
    [Fact]
    public async Task EveryToolWrittenByApi_IsReadByWorkers_WithTheSameNames_TheOriginalCredential_AndTheResourceFlag()
    {
        var written = new List<(Guid Id, ApiAuthType AuthType, ApiAuthMethod? Method, bool? SendResource, string? Credential)>();
        using (var scope = _apiScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
            var cases = new (ApiAuthType Type, ApiOAuthSettings? OAuth)[]
            {
                (ApiAuthType.None, null),
                (ApiAuthType.BearerToken, null),
                (ApiAuthType.CustomHeader, null),
                (ApiAuthType.OAuthClientCredentials, new ApiOAuthSettings("https://auth.test/token", "cliente", "ler", ApiAuthMethod.ClientSecretBasic, null, true)),
                (ApiAuthType.OAuthClientCredentials, new ApiOAuthSettings("https://auth.test/token", "cliente", null, ApiAuthMethod.ClientSecretPost, "aud", false)),
            };
            foreach (var (type, oauth) in cases)
            {
                var credential = type == ApiAuthType.None ? null : $"SEGREDO-{type}-ç";
                var tool = new ApiHttpTool($"Ferramenta {type} {oauth?.ClientAuthMethod}", "Descrição", "https://api.test/v1", type,
                    credential is null ? null : ApiCipher().Encrypt(credential), type == ApiAuthType.CustomHeader ? "X-Api-Key" : null, oauth, 15, 8000);
                db.HttpTools.Add(tool);
                written.Add((tool.Id, type, oauth?.ClientAuthMethod, oauth?.SendResource, credential));
            }

            await db.SaveChangesAsync();
        }

        await using var worker = CreateWorkerContext();
        var ids = written.Select(row => row.Id).ToList();
        var read = await worker.HttpTools.AsNoTracking().Where(tool => ids.Contains(tool.Id)).ToDictionaryAsync(tool => tool.Id);

        Assert.Equal(written.Count, read.Count);
        foreach (var row in written)
        {
            var tool = read[row.Id];
            Assert.Equal(row.AuthType.ToString(), tool.AuthType?.ToString());
            Assert.Equal(row.Method?.ToString(), tool.OAuthClientAuthMethod?.ToString());
            Assert.Equal(row.SendResource, tool.OAuthSendResource);
            Assert.Equal(row.Credential, tool.EncryptedCredential is null ? null : WorkerCipher().Decrypt(tool.EncryptedCredential));
        }
    }

    // Uma operação com parâmetros dos três lugares, valor fixo, valor fixo secreto e body com chaves fora da ordem
    // alfabética, vinculada a um agente: o worker lê os enums pelo nome, decifra o secreto, preserva a ordem do body,
    // e resolve uma função com a definição IGUAL à da prévia do apps/api.
    [Fact]
    public async Task OperationWrittenByApi_IsReadByWorkers_AndTheResolvedFunctionIsThePreview()
    {
        ApiHttpTool tool;
        ApiOperation operation;
        Guid agentId;
        using (var scope = _apiScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
            var agent = new ApiAgent("Agente Ferramenta cruzada", "Instruções.", "openai", "gpt-5.6-sol", null, []);
            tool = new ApiHttpTool("Pedidos", "Descrição", "https://api.test/v1?tenant=a", ApiAuthType.None, null, null, null, 15, 8000);
            db.Agents.Add(agent);
            db.HttpTools.Add(tool);
            await db.SaveChangesAsync();

            operation = new ApiOperation(tool.Id, new ApiOperationDetails(
                "POST",
                "/lojas/{loja}/pedidos",
                "criar_pedido",
                "Cria um pedido.",
                true,
                null,
                null,
                [
                    new ApiParameter("loja", HttpToolParameterLocation.Path, HttpToolParameterType.String, HttpToolParameterSource.Model, true, "A loja.", null, false, null),
                    new ApiParameter("pagina", HttpToolParameterLocation.Query, HttpToolParameterType.Integer, HttpToolParameterSource.Model, false, null, null, false, null),
                    new ApiParameter("X-Cliente", HttpToolParameterLocation.Header, HttpToolParameterType.String, HttpToolParameterSource.Model, false, null, null, false, null),
                    new ApiParameter("versao", HttpToolParameterLocation.Query, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, null, "2", false, null),
                    new ApiParameter("api_key", HttpToolParameterLocation.Query, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, null, null, true, ApiCipher().Encrypt("SEGREDO-fixo-ç")),
                ],
                JsonNode.Parse(Body)!.ToJsonString()));
            db.HttpToolOperations.Add(operation);
            db.AgentHttpToolOperations.Add(new ApiBinding(agent.Id, operation.Id, operation.FunctionName));
            await db.SaveChangesAsync();
            agentId = agent.Id;
        }

        await using var worker = CreateWorkerContext();
        var row = await worker.HttpToolOperations.AsNoTracking().SingleAsync(candidate => candidate.Id == operation.Id);
        var parameters = System.Text.Json.JsonSerializer.Deserialize<List<WorkerParameterRow>>(row.Parameters)!;

        Assert.Equal(["Path", "Query", "Header", "Query", "Query"], parameters.Select(parameter => parameter.Location.ToString()));
        Assert.Equal("2", parameters[3].FixedValue);
        Assert.Equal("SEGREDO-fixo-ç", WorkerCipher().Decrypt(parameters[4].EncryptedFixedValue!));
        Assert.Equal(["zeta", "alfa", "meio"], JsonNode.Parse(row.BodySchema!)!["properties"]!.AsObject().Select(property => property.Key));

        var services = new ServiceCollection();
        services.AddLogging();
        WorkerHttpClients.Add(services);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<WorkerTokenSchedule>();
        services.AddSingleton<WorkerTokenClient>();
        services.AddSingleton<WorkerTokenCache>();
        services.AddSingleton<Buteco.Workers.HttpTools.Security.IHttpToolCredentialCipher>(WorkerCipher());
        services.AddSingleton<WorkerInvoker>();
        services.AddSingleton<WorkerResolver>();
        await using var provider = services.BuildServiceProvider();
        var function = (AIFunction)Assert.Single(await provider.GetRequiredService<WorkerResolver>().ResolveAsync(worker, agentId, CancellationToken.None));

        var preview = ApiPreview.ForSaved(tool, operation).Function;
        var resolved = new JsonObject
        {
            ["name"] = function.Name,
            ["description"] = function.Description,
            ["parameters"] = JsonNode.Parse(function.JsonSchema.GetRawText()),
        };
        Assert.Equal(preview.ToJsonString(), resolved.ToJsonString());
        Assert.DoesNotContain("SEGREDO", resolved.ToJsonString(), StringComparison.Ordinal);
    }
}

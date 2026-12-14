using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.OutboundDestinations;
using Buteco.Tests.Shared;
using CrossAppTaskStoreCompatibility.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;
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
using ApiOperationParameters = Buteco.Api.HttpTools.Operations.HttpToolOperationParameters;
using ApiOperationRequest = Buteco.Api.HttpTools.Requests.HttpToolOperationRequest;
using ApiOperationRules = Buteco.Api.HttpTools.Validation.HttpToolOperationRules;
using ApiTester = Buteco.Api.HttpTools.Testing.HttpToolOperationTester;
using ApiTestHttpClient = Buteco.Api.HttpTools.Testing.HttpToolOperationTestHttpClient;
using ApiTokenClient = Buteco.Api.OutboundAuth.OAuthTokenClient;
using ApiTokenTester = Buteco.Api.HttpTools.Connectivity.HttpToolTokenTester;
using WorkerDbContext = Buteco.Workers.Infrastructure.AppDbContext;
using WorkerHttpTools = Buteco.Workers.HttpTools.HttpToolServiceCollectionExtensions;
using WorkerResolver = Buteco.Workers.HttpTools.IHttpToolSetResolver;
using WorkerTokenCache = Buteco.Workers.OutboundAuth.OAuthTokenCache;
using WorkerTokenClient = Buteco.Workers.OutboundAuth.OAuthTokenClient;
using WorkerTokenSchedule = Buteco.Workers.OutboundAuth.OAuthTokenSchedule;

namespace CrossAppTaskStoreCompatibility.Tests;

/// <summary>
/// O acordo do R7 (change testar-operacao, D11): a mesma operação, gravada pelo apps/api, chamada pelo "Testar" do
/// apps/api e pela execução do apps/workers (o resolvedor e o invocador reais), com os mesmos argumentos, contra o mesmo
/// servidor falso de linha HTTP bruta. Para cada linha do V1: a mesma linha de requisição e os mesmos headers (fora o
/// valor da autenticação), e o MESMO texto ao modelo.
/// </summary>
public class HttpToolTestExecutionAgreementTests : IAsyncLifetime
{
    private const string EncryptionKey = "QUVPYDZBoXc/5td07aAtb28F3M4Hoo3nYUxn8RX0b1w=";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("buteco_cross_app_http_tool_test_agreement")
        .WithUsername("buteco")
        .WithPassword("buteco_test_password")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var api = ApiContext();
        await api.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    private ApiDbContext ApiContext() =>
        new(new DbContextOptionsBuilder<ApiDbContext>().UseButecoAgentsNpgsql(_postgres.GetConnectionString()).Options);

    private static ApiCipher ApiCipherInstance() => new(Options.Create(new ApiCryptoOptions { CredentialEncryptionKey = EncryptionKey }));

    public static TheoryData<string> Cases() =>
    [
        "200-json", "422-problem", "200-cortado", "204-vazio", "200-html", "200-binario", "307", "500", "destino-recusado",
        "rede", "prazo", "falha-do-token",
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task TheTestAndTheExecution_SendTheSameRequest_AndProduceTheSameModelText(string scenario)
    {
        await using var server = new RawHttpServer(Responder(scenario));
        var baseUrl = scenario == "destino-recusado" ? "http://169.254.169.254" : server.BaseUrl + "/v1";
        var oauth = scenario == "falha-do-token";
        var timeout = scenario == "prazo" ? 2 : 15;

        var request = new ApiOperationRequest(
            "GET", "/pedidos/{id}", "buscar_pedido", "Busca um pedido.", false,
            JsonDocument.Parse(timeout.ToString(System.Globalization.CultureInfo.InvariantCulture)).RootElement.Clone(),
            JsonDocument.Parse("1000").RootElement.Clone(),
            [
                new("id", "Path", "String", "Model", null, null, null, null),
                new("X-Cliente", "Header", "String", "Model", null, null, null, null),
                new("api_key", "Query", "String", "Fixed", null, null, "segredo-fixo", true),
            ],
            null);
        var arguments = new JsonObject { ["id"] = "42", ["X-Cliente"] = "abc" };

        // O cadastro pelo apps/api: a Ferramenta, a operação (pelas regras e pela cifra reais) e o vínculo.
        ApiHttpTool tool;
        Buteco.Api.HttpTools.Validation.HttpToolOperationDraft draft;
        Guid agentId;
        await using (var api = ApiContext())
        {
            tool = new ApiHttpTool($"Pedidos {scenario}", "", baseUrl,
                oauth ? ApiAuthType.OAuthClientCredentials : ApiAuthType.BearerToken,
                ApiCipherInstance().Encrypt("credencial-do-acordo"), null,
                oauth ? new ApiOAuthSettings("https://auth.acordo.test/token", "cliente", null, ApiAuthMethod.ClientSecretBasic, null, false) : null,
                timeout, 1000);
            api.HttpTools.Add(tool);
            var agent = new ApiAgent($"Agente {scenario}", "Instruções.", "openai", "gpt-5.6-sol", null, []);
            api.Agents.Add(agent);
            await api.SaveChangesAsync();

            var errors = new Dictionary<string, string[]>();
            draft = ApiOperationRules.Validate(request, tool, false, errors) ?? throw new InvalidOperationException(string.Join("; ", errors.Keys));
            var operation = new ApiOperation(tool.Id, new ApiOperationDetails(
                draft.Method, draft.PathTemplate, draft.FunctionName, draft.FunctionDescription, draft.AskConfirmation,
                draft.TimeoutSeconds, draft.ResponseMaxCharacters,
                [.. draft.Parameters.Select(parameter => ApiOperationParameters.ToEntity(parameter, ApiCipherInstance()))],
                draft.BodyText));
            api.HttpToolOperations.Add(operation);
            api.AgentHttpToolOperations.Add(new ApiBinding(agent.Id, operation.Id, operation.FunctionName));
            await api.SaveChangesAsync();
            agentId = agent.Id;
        }

        // A execução: o resolvedor e o invocador reais do worker.
        await using var workerProvider = WorkerServices();
        await using var worker = new WorkerDbContext(new DbContextOptionsBuilder<WorkerDbContext>().UseButecoAgentsNpgsql(_postgres.GetConnectionString()).Options);
        var function = (AIFunction)Assert.Single(await workerProvider.GetRequiredService<WorkerResolver>().ResolveAsync(worker, agentId, CancellationToken.None));
        var executionText = (string)(await function.InvokeAsync(new AIFunctionArguments { ["id"] = "42", ["X-Cliente"] = "abc" }))!;

        // O teste: o serviço real do apps/api.
        await using var apiProvider = ApiServices();
        var test = await apiProvider.GetRequiredService<ApiTester>().TestAsync(tool, draft, null, arguments, null, CancellationToken.None);

        Assert.Equal(executionText, test.ModelText);
        var requests = server.Requests.ToList();
        if (scenario is "destino-recusado" or "falha-do-token")
        {
            Assert.Empty(requests);
            return;
        }

        // Na conexão que cai sem resposta, o HttpClient reenvia sozinho, igual nos dois caminhos: todas as requisições
        // recebidas, da execução e do teste, são a mesma.
        Assert.True(requests.Count >= 2, $"{requests.Count} requisições");
        Assert.All(requests, received =>
        {
            Assert.Equal(requests[0].RequestLine, received.RequestLine);
            Assert.Equal(WithoutAuthorization(requests[0]), WithoutAuthorization(received));
        });
    }

    private static List<KeyValuePair<string, string>> WithoutAuthorization(RawHttpRequest request) =>
        [.. request.Headers.Where(header => !string.Equals(header.Key, "Authorization", StringComparison.OrdinalIgnoreCase))
            .OrderBy(header => header.Key, StringComparer.OrdinalIgnoreCase)];

    private static Func<RawHttpRequest, Stream, CancellationToken, Task> Responder(string scenario) => scenario switch
    {
        "200-json" => RawHttpServer.Json(200, """{"pedido": 42}"""),
        "422-problem" => RawHttpServer.Json(422, """{"erro": "campo"}""", "application/problem+json"),
        "200-cortado" => RawHttpServer.Json(200, "\"" + new string('a', 1500) + "\""),
        "204-vazio" => RawHttpServer.Json(204, ""),
        "200-html" => RawHttpServer.Json(200, "<p>oi</p>", "text/html"),
        "200-binario" => RawHttpServer.Bytes(200, "application/json", [(byte)'{', 0xC3, 0x28, (byte)'}']),
        "307" => RawHttpServer.Bytes(307, "application/json", "{}"u8.ToArray(), ("Location", "http://127.0.0.1:9/x")),
        "500" => RawHttpServer.Json(500, """{"erro": "interno"}"""),
        "rede" => RawHttpServer.CloseWithoutResponse(),
        "prazo" => RawHttpServer.NeverRespond(),
        _ => RawHttpServer.Json(200, "{}"),
    };

    private ServiceProvider WorkerServices()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HttpTools:CredentialEncryptionKey"] = EncryptionKey,
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        WorkerHttpTools.AddHttpTools(services, configuration);
        services.Configure<DestinationPolicyOptions>(options => options.AllowLoopback = true);
        services.AddHttpClient(Buteco.Workers.HttpTools.HttpToolHttpClients.OAuthTokenClientName).ConfigurePrimaryHttpMessageHandler(() => new InvalidClientTokenEndpoint());
        services.AddSingleton<WorkerTokenSchedule>();
        services.AddSingleton<WorkerTokenClient>();
        services.AddSingleton<WorkerTokenCache>();
        return services.BuildServiceProvider();
    }

    private static ServiceProvider ApiServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        ApiTestHttpClient.Add(services);
        services.Configure<DestinationPolicyOptions>(options => options.AllowLoopback = true);
        services.AddHttpClient(ApiTokenTester.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new InvalidClientTokenEndpoint());
        services.AddSingleton<ApiTokenClient>();
        services.AddSingleton<Buteco.Api.HttpTools.Security.IHttpToolCredentialCipher>(ApiCipherInstance());
        services.AddSingleton<ApiTester>();
        return services.BuildServiceProvider();
    }

    // O endpoint de token das duas pontas no caso da falha do token: responde invalid_client.
    private sealed class InvalidClientTokenEndpoint : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("""{"error":"invalid_client"}""", Encoding.UTF8, "application/json"),
            });
    }
}

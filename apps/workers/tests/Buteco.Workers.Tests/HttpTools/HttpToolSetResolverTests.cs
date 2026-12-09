using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.HttpToolContract;
using Buteco.Workers.HttpTools;
using Buteco.Workers.Tests.HttpTools.Support;
using Buteco.Workers.Tests.Support;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using P = Buteco.Workers.Tests.HttpTools.Support.HttpToolHarness;

namespace Buteco.Workers.Tests.HttpTools;

/// <summary>
/// A resolução do quarto conjunto contra Postgres real (change execucao-de-ferramentas, D3–D5): as linhas gravadas
/// por SQL direto no formato do apps/api, cada motivo do D5 (Ferramenta e função) com o evento e sem valor no log,
/// a Ferramenta inativa, a ordem estável, o agente sem vínculo, e a definição igual à projeção da lib.
/// </summary>
[Collection(WorkerHostCollection.Name)]
public class HttpToolSetResolverTests(WorkerPostgresFixture fixture) : IClassFixture<WorkerPostgresFixture>
{
    private const string BaseUrl = "https://api.test/v1";
    private readonly HttpToolHarness _harness = new(fixture.Postgres.GetConnectionString());

    private async Task<(IReadOnlyList<AITool> Tools, CapturingLoggerProvider Logs)> ResolveAsync(Guid agentId)
    {
        var logs = new CapturingLoggerProvider();
        using var host = _harness.BuildHost(new ScriptedChatClient(null), logs);
        await using var db = _harness.CreateDbContext();
        var tools = await host.Services.GetRequiredService<IHttpToolSetResolver>().ResolveAsync(db, agentId, CancellationToken.None);
        return (tools, logs);
    }

    private async Task<Guid> BindAsync(Guid agentId, Guid toolId, string functionName, string path = "/pedidos", string method = "GET",
        string parameters = "[]", string? bodySchema = null, int? timeout = null, int? responseMax = null)
    {
        var operationId = await _harness.SeedOperationAsync(toolId, functionName, path, method, parameters, bodySchema, timeout, responseMax);
        await _harness.BindAsync(agentId, operationId, functionName);
        return operationId;
    }

    [Fact]
    public async Task AgentWithoutBinding_GetsNoFunction_AndNoLog()
    {
        var agentId = await _harness.SeedAgentAsync();

        var (tools, logs) = await ResolveAsync(agentId);

        Assert.Empty(tools);
        Assert.DoesNotContain(logs.Entries, entry => entry.EventName?.StartsWith("HttpTool", StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task BoundOperation_BecomesAFunctionWithTheOperationName()
    {
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(BaseUrl);
        await BindAsync(agentId, toolId, "buscar_pedidos");

        var (tools, _) = await ResolveAsync(agentId);

        var function = Assert.IsType<HttpToolFunction>(Assert.Single(tools));
        Assert.Equal("buscar_pedidos", function.Name);
        Assert.Equal(toolId, function.HttpToolId);
    }

    // O nome é o da OPERAÇÃO, nunca a cópia do vínculo (D1).
    [Fact]
    public async Task FunctionName_IsTheOperationName_NotTheBindingCopy()
    {
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(BaseUrl);
        var operationId = await _harness.SeedOperationAsync(toolId, "nome_da_operacao");
        await _harness.BindAsync(agentId, operationId, "copia_desatualizada");

        var (tools, _) = await ResolveAsync(agentId);

        Assert.Equal("nome_da_operacao", Assert.Single(tools).Name);
    }

    [Fact]
    public async Task InactiveTool_IsNotOffered_AndComesBackWhenReactivated()
    {
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(BaseUrl, isActive: false);
        await BindAsync(agentId, toolId, "buscar");

        Assert.Empty((await ResolveAsync(agentId)).Tools);

        await _harness.ExecuteSqlAsync($"""UPDATE http_tools SET "IsActive" = true WHERE "Id" = {toolId}""");
        Assert.Equal("buscar", Assert.Single((await ResolveAsync(agentId)).Tools).Name);
    }

    [Fact]
    public async Task Order_IsStable_ByToolAndOperationIds()
    {
        var agentId = await _harness.SeedAgentAsync();
        foreach (var tool in new[] { "Zeta", "Alfa" })
        {
            var toolId = await _harness.SeedToolAsync(BaseUrl, name: tool);
            await BindAsync(agentId, toolId, $"{tool.ToLowerInvariant()}_b", "/b");
            await BindAsync(agentId, toolId, $"{tool.ToLowerInvariant()}_a", "/a");
        }

        var first = (await ResolveAsync(agentId)).Tools.Select(tool => tool.Name).ToList();
        var second = (await ResolveAsync(agentId)).Tools.Select(tool => tool.Name).ToList();

        Assert.Equal(4, first.Count);
        Assert.Equal(first, second);
    }

    // R7: nome, descrição e schema iguais, chave a chave e na mesma ordem, à projeção da lib (a da prévia).
    [Fact]
    public async Task Definition_IsTheLibProjection_KeyByKey_WithoutAnyFixedValue()
    {
        const string body = """{"type":"object","properties":{"z":{"type":"string","maxLength":5},"a":{"type":"object","properties":{"y":{"type":"integer","minimum":1}}}},"required":["z"]}""";
        var parameters = P.Parameters(
            P.Parameter("id", "Path", required: true, description: "O pedido."),
            P.Parameter("pagina", "Query", "Integer"),
            P.Parameter("tenant", "Query", source: "Fixed", required: true, fixedValue: "sentinela-fixo"),
            P.Parameter("api_key", "Header", source: "Fixed", required: true, secret: true, encryptedFixedValue: HttpToolHarness.Encrypt("sentinela-secreto")));
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(BaseUrl);
        var operationId = await _harness.SeedOperationAsync(toolId, "criar_pedido", "/pedidos/{id}", "POST", parameters, body, askConfirmation: true, description: "Cria um pedido.");
        await _harness.BindAsync(agentId, operationId, "criar_pedido");

        var function = (AIFunction)Assert.Single((await ResolveAsync(agentId)).Tools);

        var expected = HttpToolFunctionProjection.Project(new HttpToolOperationShape(
            "criar_pedido",
            "Cria um pedido.",
            true,
            [
                new("id", HttpToolParameterLocation.Path, HttpToolParameterType.String, HttpToolParameterSource.Model, true, "O pedido."),
                new("pagina", HttpToolParameterLocation.Query, HttpToolParameterType.Integer, HttpToolParameterSource.Model, false, null),
                new("tenant", HttpToolParameterLocation.Query, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, null),
                new("api_key", HttpToolParameterLocation.Header, HttpToolParameterType.String, HttpToolParameterSource.Fixed, true, null),
            ],
            JsonNode.Parse(body))).ToJson();
        var actual = new JsonObject
        {
            ["name"] = function.Name,
            ["description"] = function.Description,
            ["parameters"] = JsonNode.Parse(function.JsonSchema.GetRawText()),
        };

        Assert.Equal(expected.ToJsonString(), actual.ToJsonString());
        Assert.DoesNotContain("sentinela", actual.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownAuthType_LeavesThatToolOut_AndTheOtherIn()
    {
        var agentId = await _harness.SeedAgentAsync();
        var unknown = await _harness.SeedToolAsync(BaseUrl, authType: "MutualTls");
        var healthy = await _harness.SeedToolAsync(BaseUrl);
        await BindAsync(agentId, unknown, "desconhecida");
        await BindAsync(agentId, healthy, "saudavel");

        var (tools, logs) = await ResolveAsync(agentId);

        Assert.Equal("saudavel", Assert.Single(tools).Name);
        var rejected = Assert.Single(logs.Event("HttpToolSavedConfigurationRejected"));
        Assert.Equal(unknown, rejected.Values["HttpToolId"]);
        Assert.Equal("UnknownAuthType", rejected.Values["Reason"]);
    }

    public static TheoryData<string, string> ToolReasons() => new()
    {
        { "BaseUrlInvalid", "base" },
        { "AuthHeaderNameInvalid", "header" },
        { "OAuthConfigurationInvalid", "oauth-sem-resource" },
        { "OAuthConfigurationInvalid", "oauth-token-http" },
        { "CredentialUndecryptable", "outra-chave" },
        { "CredentialMissing", "sem-credencial" },
        { "LimitsInvalid", "timeout" },
        { "LimitsInvalid", "resposta" },
    };

    [Theory]
    [MemberData(nameof(ToolReasons))]
    public async Task SavedToolThatFailsTheRecheck_LeavesTheToolOut_WithTheEventAndReason(string reason, string scenario)
    {
        var agentId = await _harness.SeedAgentAsync();
        var toolId = scenario switch
        {
            "base" => await _harness.SeedToolAsync("ftp://api.test"),
            "header" => await _harness.SeedToolAsync(BaseUrl, "CustomHeader", "segredo", authHeaderName: "Content-Type"),
            "oauth-sem-resource" => await _harness.SeedToolAsync(BaseUrl, "OAuthClientCredentials", "segredo",
                oauthTokenUrl: "https://auth.test/token", oauthClientId: "c", oauthMethod: "ClientSecretPost", oauthSendResource: null),
            "oauth-token-http" => await _harness.SeedToolAsync(BaseUrl, "OAuthClientCredentials", "segredo",
                oauthTokenUrl: "http://auth.test/token", oauthClientId: "c", oauthMethod: "ClientSecretPost", oauthSendResource: true),
            "outra-chave" => await _harness.SeedToolAsync(BaseUrl, "BearerToken",
                encryptedCredential: HttpToolHarness.Encrypt("sentinela-345", "Ws5x9l0J6Lr0m4C6b3N2v1Q8z7Y5x3W1u9T7s5R3q1o=")),
            "sem-credencial" => await _harness.SeedToolAsync(BaseUrl, "BearerToken"),
            "timeout" => await _harness.SeedToolAsync(BaseUrl, timeout: 31),
            _ => await _harness.SeedToolAsync(BaseUrl, responseMax: 999),
        };
        await BindAsync(agentId, toolId, "buscar");

        var (tools, logs) = await ResolveAsync(agentId);

        Assert.Empty(tools);
        var rejected = Assert.Single(logs.Event("HttpToolSavedConfigurationRejected"));
        Assert.Equal(toolId, rejected.Values["HttpToolId"]);
        Assert.Equal(reason, rejected.Values["Reason"]);
        Assert.DoesNotContain("sentinela", logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedCredentialWithCrLf_LeavesTheToolOut_WithItsOwnEvent_AndNoValueInTheLog()
    {
        var agentId = await _harness.SeedAgentAsync();
        var bad = await _harness.SeedToolAsync(BaseUrl, "BearerToken", "sentinela-345\r\nX-Injetado: 1");
        var healthy = await _harness.SeedToolAsync(BaseUrl);
        await BindAsync(agentId, bad, "ruim");
        await BindAsync(agentId, healthy, "boa");

        var (tools, logs) = await ResolveAsync(agentId);

        Assert.Equal("boa", Assert.Single(tools).Name);
        var rejected = Assert.Single(logs.Event("HttpToolSavedCredentialRejected"));
        Assert.Equal(bad, rejected.Values["HttpToolId"]);
        Assert.Equal("SavedCredentialInvalid", rejected.Values["Reason"]);
        Assert.DoesNotContain("sentinela-345", logs.AllText, StringComparison.Ordinal);
    }

    public static TheoryData<string, string> OperationReasons() => new()
    {
        { "MethodInvalid", "delete" },
        { "FunctionNameInvalid", "nome" },
        { "PathInvalid", "path" },
        { "ParametersUnreadable", "jsonb" },
        { "ParametersUnreadable", "enum" },
        { "ParametersUnreadable", "variavel-sem-parametro" },
        { "ParametersUnreadable", "repetido" },
        { "BodySchemaUnreadable", "body" },
        { "ReservedHeader", "authorization" },
        { "SavedFixedValueInvalid", "fixo-crlf" },
        { "SavedFixedValueInvalid", "fixo-path-ponto" },
        { "SecretUndecryptable", "segredo" },
        { "LimitsInvalid", "limite" },
    };

    [Theory]
    [MemberData(nameof(OperationReasons))]
    public async Task SavedOperationThatFailsTheRecheck_LeavesOnlyThatFunctionOut(string reason, string scenario)
    {
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(BaseUrl);
        var functionName = scenario == "nome" ? "1-nome invalido" : "ruim";
        _ = scenario switch
        {
            "delete" => await BindAsync(agentId, toolId, functionName, method: "DELETE"),
            "nome" => await BindAsync(agentId, toolId, functionName),
            "path" => await BindAsync(agentId, toolId, functionName, path: "/a/../b"),
            "jsonb" => await BindAsync(agentId, toolId, functionName, parameters: """{"nao":"lista"}"""),
            "enum" => await BindAsync(agentId, toolId, functionName, parameters: P.Parameters(P.Parameter("q", "Cookie"))),
            "variavel-sem-parametro" => await BindAsync(agentId, toolId, functionName, path: "/pedidos/{id}"),
            "repetido" => await BindAsync(agentId, toolId, functionName, parameters: P.Parameters(P.Parameter("q", "Query"), P.Parameter("q", "Header"))),
            "body" => await BindAsync(agentId, toolId, functionName, method: "POST", bodySchema: """{"type":"string"}"""),
            "authorization" => await BindAsync(agentId, toolId, functionName, parameters: P.Parameters(P.Parameter("Authorization", "Header"))),
            "fixo-crlf" => await BindAsync(agentId, toolId, functionName, parameters: P.Parameters(
                P.Parameter("X-Versao", "Header", source: "Fixed", required: true, fixedValue: "sentinela-345\r\nHost: evil.test"))),
            "fixo-path-ponto" => await BindAsync(agentId, toolId, functionName, path: "/pedidos/{id}", parameters: P.Parameters(
                P.Parameter("id", "Path", source: "Fixed", required: true, fixedValue: ".."))),
            "segredo" => await BindAsync(agentId, toolId, functionName, parameters: P.Parameters(
                P.Parameter("api_key", "Query", source: "Fixed", required: true, secret: true,
                    encryptedFixedValue: HttpToolHarness.Encrypt("sentinela-345", "Ws5x9l0J6Lr0m4C6b3N2v1Q8z7Y5x3W1u9T7s5R3q1o=")))),
            _ => await BindAsync(agentId, toolId, functionName, timeout: 0),
        };
        await BindAsync(agentId, toolId, "boa", "/boa");

        var (tools, logs) = await ResolveAsync(agentId);

        Assert.Equal("boa", Assert.Single(tools).Name);
        var rejected = Assert.Single(logs.Event("HttpToolOperationRejected"));
        Assert.Equal(toolId, rejected.Values["HttpToolId"]);
        Assert.Equal(functionName, rejected.Values["FunctionName"]);
        Assert.Equal(reason, rejected.Values["Reason"]);
        Assert.DoesNotContain("sentinela-345", logs.AllText, StringComparison.Ordinal);
    }

    // O caso que a #343 deixou aberto (rede de segurança; a recusa na edição é a #365): o Admin troca o header da
    // autenticação para o nome de um parâmetro de header que já existia.
    [Fact]
    public async Task AuthHeaderChangedAfterTheOperation_LeavesThatFunctionOut_AsReservedHeader()
    {
        var agentId = await _harness.SeedAgentAsync();
        var toolId = await _harness.SeedToolAsync(BaseUrl);
        await BindAsync(agentId, toolId, "com_cliente", parameters: P.Parameters(P.Parameter("X-Cliente", "Header")));
        await BindAsync(agentId, toolId, "sem_cliente", "/outra");
        await _harness.ExecuteSqlAsync(
            $"""UPDATE http_tools SET "AuthType" = 'CustomHeader', "AuthHeaderName" = 'x-cliente', "EncryptedCredential" = {HttpToolHarness.Encrypt("segredo")} WHERE "Id" = {toolId}""");

        var (tools, logs) = await ResolveAsync(agentId);

        Assert.Equal("sem_cliente", Assert.Single(tools).Name);
        var rejected = Assert.Single(logs.Event("HttpToolOperationRejected"));
        Assert.Equal("com_cliente", rejected.Values["FunctionName"]);
        Assert.Equal("ReservedHeader", rejected.Values["Reason"]);
    }

    [Fact]
    public void ReasonNames_AreTheHomologationContract() =>
        Assert.Equal(
            ["UnknownAuthType", "BaseUrlInvalid", "AuthHeaderNameInvalid", "OAuthConfigurationInvalid", "CredentialMissing", "CredentialUndecryptable",
                "SavedCredentialInvalid", "LimitsInvalid", "MethodInvalid", "FunctionNameInvalid", "PathInvalid", "ParametersUnreadable",
                "BodySchemaUnreadable", "ReservedHeader", "SavedFixedValueInvalid", "SecretUndecryptable"],
            new[]
            {
                HttpToolSetResolver.UnknownAuthType, HttpToolSetResolver.BaseUrlInvalid, HttpToolSetResolver.AuthHeaderNameInvalid,
                HttpToolSetResolver.OAuthConfigurationInvalid, HttpToolSetResolver.CredentialMissing, HttpToolSetResolver.CredentialUndecryptable,
                HttpToolSetResolver.SavedCredentialInvalid, HttpToolSetResolver.LimitsInvalid, HttpToolSetResolver.MethodInvalid,
                HttpToolSetResolver.FunctionNameInvalid, HttpToolSetResolver.PathInvalid, HttpToolSetResolver.ParametersUnreadable,
                HttpToolSetResolver.BodySchemaUnreadable, HttpToolSetResolver.ReservedHeader, HttpToolSetResolver.SavedFixedValueInvalid,
                HttpToolSetResolver.SecretUndecryptable,
            });
}

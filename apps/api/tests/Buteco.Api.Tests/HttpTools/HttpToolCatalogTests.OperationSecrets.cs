using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.Api.HttpTools.Operations;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Buteco.HttpToolContract;
using Microsoft.Extensions.Logging;

namespace Buteco.Api.Tests.HttpTools;

// O valor fixo secreto (V7 da #340; change operacoes-de-ferramenta, D6) e a prévia "O que o agente vê" (D9).
public partial class HttpToolCatalogTests
{
    private const string OperationSentinel = "sentinela-343";

    private static Dictionary<string, object?> SecretOperation(string? secretValue, string secretName = "api_key", string description = "Lista as lojas.") => Operation(
        path: "/lojas",
        functionName: "listar_lojas",
        description: description,
        parameters:
        [
            Parameter("cidade", "Query", required: true, description: "Cidade."),
            Parameter("X-Canal", "Header", source: "Fixed", fixedValue: "whatsapp"),
            Parameter(secretName, "Query", source: "Fixed", fixedValue: secretValue, secret: true),
        ]);

    [Fact]
    public async Task SecretValue_IsWriteOnly_AndKeptOnEdit_AndRenamedNeedsTheValue()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Secreto"));
        var created = await CreateOperationAsync(admin, IdOf(tool), SecretOperation("valor-secreto-1"));
        var operationId = created.GetProperty("id").GetGuid();
        var secretParameter = created.GetProperty("parameters")[2];
        Assert.True(secretParameter.GetProperty("secret").GetBoolean());
        Assert.Equal(JsonValueKind.Null, secretParameter.GetProperty("fixedValue").ValueKind);
        Assert.DoesNotContain("encryptedFixedValue", created.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var stored = (await ReadOperationAsync(operationId))!.Parameters[2];
        Assert.Null(stored.FixedValue);
        Assert.Equal("valor-secreto-1", Decrypt(stored.EncryptedFixedValue!));

        var kept = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}/operations/{operationId}", SecretOperation(null, description: "Outra descrição."));
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        var afterKeep = await ReadOperationAsync(operationId);
        Assert.Equal("Outra descrição.", afterKeep!.FunctionDescription);
        Assert.Equal(stored.EncryptedFixedValue, afterKeep.Parameters[2].EncryptedFixedValue);

        var renamed = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}/operations/{operationId}", SecretOperation(null, secretName: "key", description: "Renomeado."));
        await AssertFieldErrorAsync(renamed, "parameters[2].fixedValue", "Informe o valor secreto.");
        var afterRename = await ReadOperationAsync(operationId);
        Assert.Equal("Outra descrição.", afterRename!.FunctionDescription);
        Assert.Equal("api_key", afterRename.Parameters[2].Name);

        var replaced = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}/operations/{operationId}", SecretOperation("valor-secreto-2"));
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        Assert.Equal("valor-secreto-2", Decrypt((await ReadOperationAsync(operationId))!.Parameters[2].EncryptedFixedValue!));
    }

    [Fact]
    public async Task Preview_IsTheLibProjection_AndShowsWhatStaysOnTheServer()
    {
        var admin = await AdminAsync();
        var toolBody = NoneBody("Prévia", "https://api.exemplo.test/v1?tenant=a");
        toolBody["description"] = "descricao-so-do-operador";
        var tool = await CreateAsync(admin, toolBody);
        var operation = await CreateOperationAsync(admin, IdOf(tool), SecretOperation("valor-da-previa"));
        var operationId = operation.GetProperty("id").GetGuid();

        var response = await (await ReaderAsync()).GetAsync($"/http-tools/{IdOf(tool)}/operations/{operationId}/preview");
        var text = await response.Content.ReadAsStringAsync();
        var preview = JsonDocument.Parse(text).RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await ReadOperationAsync(operationId))!;
        var expected = HttpToolFunctionProjection.Project(new HttpToolOperationShape(
            saved.FunctionName, saved.FunctionDescription, saved.AskConfirmation, [.. saved.Parameters.Select(parameter => parameter.ToShape())], null)).ToJson();
        Assert.Equal(expected.ToJsonString(), JsonNode.Parse(preview.GetProperty("function").GetRawText())!.ToJsonString());

        var request = preview.GetProperty("request");
        Assert.Equal("GET", request.GetProperty("method").GetString());
        Assert.Equal("https://api.exemplo.test/v1/lojas?tenant=a", request.GetProperty("url").GetString());
        var fixedValues = request.GetProperty("fixedValues").EnumerateArray().ToList();
        Assert.Equal(2, fixedValues.Count);
        Assert.Equal("whatsapp", fixedValues[0].GetProperty("value").GetString());
        Assert.False(fixedValues[0].GetProperty("secret").GetBoolean());
        Assert.Equal(HttpToolOperationPreview.SecretMask, fixedValues[1].GetProperty("value").GetString());
        Assert.True(fixedValues[1].GetProperty("secret").GetBoolean());
        Assert.Equal(15, request.GetProperty("timeoutSeconds").GetInt32());

        Assert.DoesNotContain("valor-da-previa", text);
        Assert.DoesNotContain("descricao-so-do-operador", text);
        Assert.DoesNotContain("X-Canal", preview.GetProperty("function").GetRawText());
        Assert.DoesNotContain("api_key", preview.GetProperty("function").GetRawText());
    }

    [Fact]
    public async Task DraftPreview_ValidatesLikeTheCreation_WritesNothing_AndCarriesTheConfirmation()
    {
        var @operator = await OperatorAsync();
        var tool = await CreateAsync(await AdminAsync(), NoneBody("Rascunho"));
        var url = $"/http-tools/{IdOf(tool)}/operations/preview";

        await AssertFieldErrorAsync(await @operator.PostAsJsonAsync(url, Operation(path: "//evil.test")), "path");
        var response = await @operator.PostAsJsonAsync(url, Operation(method: "POST", path: "/pedidos", functionName: "criar_pedido", description: "Cria um pedido.", body: OrderBody, askConfirmation: true));
        var preview = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var function = preview.GetProperty("function");
        Assert.Equal("Cria um pedido. Antes de chamar esta função, peça ao contato que confirme a ação.", function.GetProperty("description").GetString());
        Assert.Equal("object", function.GetProperty("parameters").GetProperty("properties").GetProperty("body").GetProperty("type").GetString());
        Assert.Equal(0, await CountOperationsAsync(IdOf(tool)));
    }

    [Fact]
    public async Task Admin_ChangesTheBaseUrl_KeepingTheOperationSecrets_WithEvent3302()
    {
        var (admin, adminId) = await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin);
        var tool = await CreateAsync(admin, NoneBody("Troca de URL"));
        var operation = await CreateOperationAsync(admin, IdOf(tool), SecretOperation($"chave-{OperationSentinel}"));
        var before = (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue;
        var logsBefore = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", "https://novo.exemplo.test/v2?chave=x")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before, (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue);
        var line = Assert.Single(factory.Logs.Lines.Skip(logsBefore), line => line.EventId.Name == "HttpToolBaseUrlChangedFixedSecretsKept");
        Assert.Equal(3302, line.EventId.Id);
        Assert.Equal(LogLevel.Information, line.Level);
        Assert.Contains(IdOf(tool).ToString(), line.Message);
        Assert.Contains(adminId.ToString(), line.Message);
        Assert.Contains("https://pedidos.exemplo.test", line.Message);
        Assert.Contains("https://novo.exemplo.test", line.Message);
        Assert.Contains(" 1 ", line.Message);
        Assert.DoesNotContain("/v2", line.Message);
        Assert.DoesNotContain("chave=x", line.Message);
        Assert.DoesNotContain("api_key", line.Message);
        Assert.DoesNotContain(OperationSentinel, line.Message);
        Assert.DoesNotContain(before!, line.Message);
    }

    // Os caminhos da #324 no mesmo PUT (D6): o "manter" é implícito, pelo papel gravado relido na requisição, e
    // não um campo que o Admin marca. A credencial em branco é mantida (3300); informada, é trocada. Em nenhum
    // dos dois o segredo das operações é limpo, e o 3302 sai nos dois.
    [Fact]
    public async Task Admin_ChangesTheBaseUrl_WithTheCredentialBlank_KeepsTheCredentialAndTheSecrets_InTheSamePut()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, BearerBody("credencial-mantida-343"));
        var operation = await CreateOperationAsync(admin, IdOf(tool), SecretOperation("segredo-mantido-343"));
        var before = (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue;
        var logsBefore = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", OtherBaseUrl)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("credencial-mantida-343", Decrypt((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential!));
        Assert.Equal(before, (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue);
        var lines = factory.Logs.Lines.Skip(logsBefore).ToList();
        Assert.Single(lines, line => line.EventId.Id == 3300);
        Assert.Single(lines, line => line.EventId.Id == 3302);
    }

    [Fact]
    public async Task Admin_ChangesTheBaseUrl_WithANewCredential_ReplacesTheCredential_AndKeepsTheSecrets()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, BearerBody("credencial-antiga-343"));
        var operation = await CreateOperationAsync(admin, IdOf(tool), SecretOperation("segredo-com-credencial-nova"));
        var before = (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue;
        var logsBefore = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", OtherBaseUrl), ("credential", "credencial-nova-343")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("credencial-nova-343", Decrypt((await ReadPersistedAsync(IdOf(tool)))!.EncryptedCredential!));
        Assert.Equal(before, (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue);
        var lines = factory.Logs.Lines.Skip(logsBefore).ToList();
        Assert.DoesNotContain(lines, line => line.EventId.Id == 3300);
        Assert.Single(lines, line => line.EventId.Id == 3302);
    }

    // URL de token e client id mudam para onde vai o client secret, não o parâmetro: o segredo não é afetado.
    [Fact]
    public async Task Admin_ChangesTheTokenUrlAndClientId_DoesNotTouchTheSecrets_AndHasNoEvent3302()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, OAuthBody("secret-oauth-343"));
        var operation = await CreateOperationAsync(admin, IdOf(tool), SecretOperation("segredo-no-oauth"));
        var before = (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue;
        var logsBefore = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("oauthTokenUrl", OtherTokenUrl), ("oauthClientId", "cliente-2")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before, (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue);
        var lines = factory.Logs.Lines.Skip(logsBefore).ToList();
        Assert.Single(lines, line => line.EventId.Id == 3301);
        Assert.DoesNotContain(lines, line => line.EventId.Id == 3302);
    }

    [Fact]
    public async Task Operator_CannotChangeTheBaseUrl_AndTheSecretStays()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Operador e URL"));
        var operation = await CreateOperationAsync(admin, IdOf(tool), SecretOperation("valor-do-operador"));
        var before = (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue;

        var response = await (await OperatorAsync()).PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", "https://outro.exemplo.test/api")));

        await AssertDestinationForbiddenAsync(response);
        Assert.Equal(BaseUrl, (await ReadPersistedAsync(IdOf(tool)))!.BaseUrl);
        Assert.Equal(before, (await ReadOperationAsync(operation.GetProperty("id").GetGuid()))!.Parameters[2].EncryptedFixedValue);
    }

    [Fact]
    public async Task BaseUrlChange_WithoutSecrets_HasNoEvent3302()
    {
        var admin = await AdminAsync();
        var tool = await CreateAsync(admin, NoneBody("Sem segredo"));
        await CreateOperationAsync(admin, IdOf(tool), Operation());
        var logsBefore = factory.Logs.Lines.Count;

        var response = await admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", "https://outro.exemplo.test/api")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(factory.Logs.Lines.Skip(logsBefore), line => line.EventId.Id == 3302);
    }

    // Convenção 3: o valor secreto nunca em resposta, prévia, log ou mensagem de erro (D11).
    [Fact]
    public async Task TheOperationSentinel_NeverShowsUp_InAResponse_OrInALogLine()
    {
        var admin = await AdminAsync();
        var @operator = await OperatorAsync();
        var bodies = new List<string>();
        var logsBefore = factory.Logs.Lines.Count;
        var tool = await CreateAsync(admin, NoneBody("Sentinela 343"));
        var url = $"/http-tools/{IdOf(tool)}/operations";

        async Task<HttpResponseMessage> Keep(Task<HttpResponseMessage> call)
        {
            var response = await call;
            bodies.Add(await response.Content.ReadAsStringAsync());
            return response;
        }

        var created = await Keep(@operator.PostAsJsonAsync(url, SecretOperation($"criado-{OperationSentinel}")));
        var operationId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await Keep(@operator.PutAsJsonAsync($"{url}/{operationId}", SecretOperation(null, description: "Mantém.")));
        await Keep(@operator.PutAsJsonAsync($"{url}/{operationId}", SecretOperation($"trocado-{OperationSentinel}")));
        await Keep(@operator.GetAsync($"{url}/{operationId}"));
        await Keep(@operator.GetAsync(url));
        await Keep(@operator.GetAsync($"{url}/{operationId}/preview"));
        await Keep(@operator.PostAsJsonAsync($"{url}/preview", SecretOperation($"rascunho-{OperationSentinel}")));
        await Keep(@operator.PostAsJsonAsync(url, SecretOperation($"quebra\r\n{OperationSentinel}")));
        await Keep(@operator.PostAsJsonAsync(url, Operation(functionName: "tipo_errado", path: "/tipo", parameters: [Parameter("n", type: "Integer", source: "Fixed", fixedValue: OperationSentinel, secret: true)])));
        await Keep(@operator.PostAsJsonAsync(url, Operation(functionName: "outro__campo", path: "/outro", parameters: [Parameter("k", source: "Fixed", fixedValue: $"recusado-{OperationSentinel}", secret: true)])));
        await Keep(admin.PutAsJsonAsync($"/http-tools/{IdOf(tool)}", From(tool, ("baseUrl", "https://sentinela.exemplo.test/api"))));

        var encrypted = (await ReadOperationAsync(operationId))!.Parameters[2].EncryptedFixedValue!;
        Assert.All(bodies, body =>
        {
            Assert.DoesNotContain(OperationSentinel, body);
            Assert.DoesNotContain(encrypted, body);
        });
        Assert.All(factory.Logs.Lines.Skip(logsBefore), line =>
        {
            Assert.DoesNotContain(OperationSentinel, line.Message);
            Assert.DoesNotContain(encrypted, line.Message);
        });
        Assert.Contains(factory.Logs.Lines.Skip(logsBefore), line => line.EventId.Id == 3302);
    }
}

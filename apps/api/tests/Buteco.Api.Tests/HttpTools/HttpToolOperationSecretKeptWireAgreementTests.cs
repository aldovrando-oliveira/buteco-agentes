using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Buteco.Tests.Shared;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// Acordo do segredo mantido entre o editor de endpoint do apps/frontend e o PUT da operação (change
/// telas-da-operacao, D5; acréscimo A8 do <c>scripts/selecionar-testes.py</c>). Lê o fixture REAL
/// <c>features/http-tools/test/operationPutSecretKept.json</c>, que o teste do editor compara chave a chave com o corpo
/// que a tela envia ao salvar uma operação com segredo gravado mudando só a descrição. Aqui: a operação é criada com o
/// segredo, o PUT leva o fixture, e a rota de teste da operação salva prova, contra o servidor falso, que o segredo
/// continua valendo, sem que nenhuma resposta da API o traga.
/// </summary>
public class HttpToolOperationSecretKeptWireAgreementTests(HttpToolOperationTestFixture factory) : IClassFixture<HttpToolOperationTestFixture>
{
    private const string FixturePath = "apps/frontend/src/features/http-tools/test/operationPutSecretKept.json";
    private const string Sentinel = "sentinela-a8-segredo";

    [Fact]
    public void Fixture_SaysKeep_TheSecretParameterHasNoFixedValue()
    {
        var secret = SecretParameter(JsonNode.Parse(FixtureText())!.AsObject());

        Assert.Equal("Fixed", secret["source"]!.GetValue<string>());
        Assert.True(secret["secret"]!.GetValue<bool>());
        Assert.False(secret.ContainsKey("fixedValue"), $"{FixturePath}: o secreto leva fixedValue; a tela deixou de dizer \"manter\".");
    }

    [Fact]
    public async Task ThePutTheEditorSends_KeepsTheSecret_ProvedByTheTestRoute()
    {
        await using var server = new RawHttpServer(RawHttpServer.Json(200, """{"pedido": 42}"""));
        var admin = (await RecordedRoleClients.CreateAsync(factory, UserRole.Admin, UserRoleText.Admin)).Client;
        var toolId = await CreateToolAsync(admin, server.BaseUrl);
        var fixture = FixtureText();

        // A operação gravada antes, com o mesmo parâmetro secreto e um valor.
        var created = JsonNode.Parse(fixture)!.AsObject();
        created["functionDescription"] = "Busca um pedido pelo número.";
        SecretParameter(created)["fixedValue"] = Sentinel;
        var createResponse = await admin.PostAsync($"/http-tools/{toolId}/operations", Json(created.ToJsonString()));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createText = await createResponse.Content.ReadAsStringAsync();
        var operationId = JsonDocument.Parse(createText).RootElement.GetProperty("id").GetGuid();

        var (client, _) = await RecordedRoleClients.CreateAsync(factory, UserRole.Operator, UserRoleText.Operator);
        var put = await client.PutAsync($"/http-tools/{toolId}/operations/{operationId}", Json(fixture));
        var putText = await put.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var read = await client.GetFromJsonAsync<JsonElement>($"/http-tools/{toolId}/operations/{operationId}");
        Assert.Equal("Busca um pedido pelo número, com o status.", read.GetProperty("functionDescription").GetString());
        var secret = read.GetProperty("parameters").EnumerateArray().Single(parameter => parameter.GetProperty("name").GetString() == "api_key");
        Assert.True(secret.GetProperty("secret").GetBoolean());
        Assert.Equal(JsonValueKind.Null, secret.GetProperty("fixedValue").ValueKind);

        // O teste da operação salva, com o mesmo rascunho que a tela manda: o pedido que chega leva o valor gravado.
        var test = new JsonObject
        {
            ["operation"] = JsonNode.Parse(fixture),
            ["arguments"] = new JsonObject { ["id"] = "42" },
        };
        var testResponse = await client.PostAsync($"/http-tools/{toolId}/operations/{operationId}/test", Json(test.ToJsonString()));
        var testText = await testResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, testResponse.StatusCode);
        Assert.Equal("Delivered", JsonDocument.Parse(testText).RootElement.GetProperty("outcome").GetString());
        Assert.Equal($"GET /pedidos/42?api_key={Sentinel} HTTP/1.1", Assert.Single(server.Requests).RequestLine);

        foreach (var text in new[] { createText, putText, read.GetRawText(), testText })
        {
            Assert.DoesNotContain(Sentinel, text, StringComparison.Ordinal);
        }
    }

    private static async Task<Guid> CreateToolAsync(HttpClient admin, string baseUrl)
    {
        var response = await admin.PostAsJsonAsync("/http-tools", new { name = $"Pedidos {Guid.NewGuid():N}", baseUrl, authType = "None" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static JsonObject SecretParameter(JsonObject operation) =>
        operation["parameters"]!.AsArray().Select(node => node!.AsObject()).Single(parameter => parameter["name"]!.GetValue<string>() == "api_key");

    private static StringContent Json(string text) => new(text, Encoding.UTF8, "application/json");

    private static string FixtureText() => File.ReadAllText(Path.Combine(RepositoryRoot(), FixturePath));

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }
}

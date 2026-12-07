using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.HttpTools;

// Caso de ouro da ordem do body (change operacoes-de-ferramenta, divergência do D6 da #340: body em json, e não
// jsonb). O jsonb guarda as chaves de objeto por tamanho e depois por bytes; o json guarda o texto como veio.
// As chaves daqui estão fora da ordem alfabética e fora da ordem do jsonb, em todos os níveis, para que
// qualquer reordenação no caminho (coluna, EF/Npgsql, resposta ou projeção) mude o resultado.
public partial class HttpToolCatalogTests
{
    private const string OutOfOrderBody = """
        {"type":"object","required":["zeta","alfa"],"properties":{
          "zeta":{"description":"Último no alfabeto, primeiro aqui.","type":"string"},
          "alfa":{"type":"integer","minimum":1},
          "meio":{"type":"object","properties":{"z":{"type":"boolean"},"b":{"type":"number"}}},
          "lista":{"items":{"type":"string"},"type":"array"}}}
        """;

    // O que o modelo recebe: o body aninhado em "body", com additionalProperties: false ao fim de todo object,
    // e nenhuma outra chave mudando de lugar.
    private const string OutOfOrderGoldenFunction = """
        {"name":"registrar_ordem","description":"Registra uma ordem.","parameters":{"type":"object","properties":{
          "body":{"type":"object","required":["zeta","alfa"],"properties":{
            "zeta":{"description":"Último no alfabeto, primeiro aqui.","type":"string"},
            "alfa":{"type":"integer","minimum":1},
            "meio":{"type":"object","properties":{"z":{"type":"boolean"},"b":{"type":"number"}},"additionalProperties":false},
            "lista":{"items":{"type":"string"},"type":"array"}},"additionalProperties":false}},
          "required":["body"],"additionalProperties":false}}
        """;

    private static string Compact(string json) => JsonNode.Parse(json)!.ToJsonString();

    [Fact]
    public async Task BodyKeyOrder_SurvivesTheColumn_TheApi_AndThePreview()
    {
        var tool = await CreateAsync(await AdminAsync(), NoneBody("Ordem do body"));
        var @operator = await OperatorAsync();
        var created = await CreateOperationAsync(@operator, IdOf(tool), Operation(
            method: "POST",
            path: "/ordens",
            functionName: "registrar_ordem",
            description: "Registra uma ordem.",
            body: JsonDocument.Parse(OutOfOrderBody).RootElement.Clone()));
        var operationId = created.GetProperty("id").GetGuid();

        // A coluna: o texto gravado, lido direto pelo Postgres, sem passar pelo mapeamento.
        string stored;
        using (var scope = factory.Services.CreateScope())
        {
            stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
                .SqlQueryRaw<string>("SELECT \"BodySchema\"::text AS \"Value\" FROM http_tool_operations WHERE \"Id\" = {0}", operationId)
                .SingleAsync();
        }

        // A API e a prévia em requisições novas: o handler lê do banco por EF/Npgsql, e a prévia passa pela projeção.
        var fetched = await @operator.GetFromJsonAsync<JsonElement>($"/http-tools/{IdOf(tool)}/operations/{operationId}");
        var preview = await @operator.GetFromJsonAsync<JsonElement>($"/http-tools/{IdOf(tool)}/operations/{operationId}/preview");

        Assert.Equal(Compact(OutOfOrderBody), Compact(stored));
        Assert.Equal(Compact(OutOfOrderBody), Compact(fetched.GetProperty("body").GetRawText()));
        Assert.Equal(Compact(OutOfOrderGoldenFunction), Compact(preview.GetProperty("function").GetRawText()));
    }
}

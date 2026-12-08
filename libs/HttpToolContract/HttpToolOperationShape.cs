using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Buteco.HttpToolContract;

// Os enums vão pelo NOME do membro no fio e no jsonb, como o authType da Ferramenta (design.md, D5).

/// <summary>Onde o valor do parâmetro vai na requisição.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HttpToolParameterLocation>))]
public enum HttpToolParameterLocation
{
    Path,
    Query,
    Header,
}

/// <summary>O tipo do valor do parâmetro, como o modelo o recebe no schema.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HttpToolParameterType>))]
public enum HttpToolParameterType
{
    String,
    Integer,
    Number,
    Boolean,
}

/// <summary>Quem preenche o parâmetro: o modelo, ou um valor fixo guardado no servidor.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HttpToolParameterSource>))]
public enum HttpToolParameterSource
{
    Model,
    Fixed,
}

/// <summary>
/// Um parâmetro da operação como a projeção o lê. <b>Não tem campo de valor fixo</b> (change
/// operacoes-de-ferramenta, D8): nenhum valor fixo, secreto ou não, entra na lib, então nenhum pode sair
/// no schema da função.
/// </summary>
public sealed record HttpToolParameterShape(
    string Name,
    HttpToolParameterLocation Location,
    HttpToolParameterType Type,
    HttpToolParameterSource Source,
    bool Required,
    string? Description);

/// <summary>
/// A operação (salva ou rascunho) como a projeção a lê: o nome e a descrição da função, o pedido de
/// confirmação, os parâmetros na ordem cadastrada e o body (o JSON Schema guardado, ou nulo). A descrição
/// da Ferramenta não é entrada: ela é só do operador e não chega ao modelo por aqui.
/// </summary>
public sealed record HttpToolOperationShape(
    string FunctionName,
    string FunctionDescription,
    bool AskConfirmation,
    IReadOnlyList<HttpToolParameterShape> Parameters,
    JsonNode? Body);

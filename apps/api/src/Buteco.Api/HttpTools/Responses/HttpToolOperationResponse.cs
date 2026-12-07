using System.Text.Json.Nodes;
using Buteco.Api.HttpTools.Entities;
using Buteco.HttpToolContract;

namespace Buteco.Api.HttpTools.Responses;

/// <summary>
/// A operação como a API a devolve (change operacoes-de-ferramenta, D1). O valor fixo secreto nunca volta,
/// em claro ou cifrado: o parâmetro vem com <c>secret: true</c> e <c>fixedValue: null</c> (convenção 3; V7
/// da #340). Os limites nulos querem dizer "vale o da Ferramenta".
/// </summary>
public sealed record HttpToolOperationResponse(
    Guid Id,
    Guid HttpToolId,
    string Method,
    string Path,
    string FunctionName,
    string FunctionDescription,
    bool AskConfirmation,
    int? TimeoutSeconds,
    int? ResponseMaxCharacters,
    IReadOnlyList<HttpToolOperationParameterResponse> Parameters,
    JsonNode? Body,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static HttpToolOperationResponse FromEntity(HttpToolOperation operation) => new(
        operation.Id,
        operation.HttpToolId,
        operation.Method,
        operation.PathTemplate,
        operation.FunctionName,
        operation.FunctionDescription,
        operation.AskConfirmation,
        operation.TimeoutSeconds,
        operation.ResponseMaxCharacters,
        [.. operation.Parameters.Select(HttpToolOperationParameterResponse.FromEntity)],
        operation.BodySchema is null ? null : JsonNode.Parse(operation.BodySchema),
        operation.CreatedAt,
        operation.UpdatedAt);
}

public sealed record HttpToolOperationParameterResponse(
    string Name,
    HttpToolParameterLocation Location,
    HttpToolParameterType Type,
    HttpToolParameterSource Source,
    bool Required,
    string? Description,
    string? FixedValue,
    bool Secret)
{
    // Só o valor do fixo não secreto volta. O cifrado nunca é lido aqui.
    public static HttpToolOperationParameterResponse FromEntity(HttpToolOperationParameter parameter) => new(
        parameter.Name,
        parameter.Location,
        parameter.Type,
        parameter.Source,
        parameter.Required,
        parameter.Description,
        parameter.IsFixedSecret ? null : parameter.FixedValue,
        parameter.IsFixedSecret);
}

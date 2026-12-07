using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Validation;
using Buteco.HttpToolContract;

namespace Buteco.Api.HttpTools.Operations;

/// <summary>
/// Monta a prévia "O que o agente vê" (change operacoes-de-ferramenta, D9): a função pela projeção de
/// libs/HttpToolContract, e o que fica no servidor. Nunca decifra: o valor secreto é a máscara fixa.
/// </summary>
public static class HttpToolOperationPreview
{
    /// <summary>A máscara do valor secreto. Fixa, para não revelar nem o tamanho do valor.</summary>
    public const string SecretMask = "********";

    public static HttpToolOperationPreviewResponse ForSaved(HttpTool tool, HttpToolOperation operation)
    {
        var shape = new HttpToolOperationShape(
            operation.FunctionName,
            operation.FunctionDescription,
            operation.AskConfirmation,
            [.. operation.Parameters.Select(parameter => parameter.ToShape())],
            operation.BodySchema is null ? null : System.Text.Json.Nodes.JsonNode.Parse(operation.BodySchema));
        var fixedValues = operation.Parameters
            .Where(parameter => parameter.Source == HttpToolParameterSource.Fixed)
            .Select(parameter => Fixed(parameter.Name, parameter.Location, parameter.FixedValue, parameter.IsFixedSecret));
        return Build(tool, shape, operation.Method, operation.PathTemplate, fixedValues, operation.TimeoutSeconds, operation.ResponseMaxCharacters);
    }

    public static HttpToolOperationPreviewResponse ForDraft(HttpTool tool, HttpToolOperationDraft draft)
    {
        var fixedValues = draft.Parameters
            .Where(parameter => parameter.Source == HttpToolParameterSource.Fixed)
            .Select(parameter => Fixed(parameter.Name, parameter.Location, parameter.FixedValue, parameter.Secret));
        return Build(tool, draft.ToShape(), draft.Method, draft.PathTemplate, fixedValues, draft.TimeoutSeconds, draft.ResponseMaxCharacters);
    }

    private static HttpToolOperationPreviewFixedValue Fixed(string name, HttpToolParameterLocation location, string? value, bool secret) =>
        new(name, location, secret ? SecretMask : value ?? string.Empty, secret);

    private static HttpToolOperationPreviewResponse Build(
        HttpTool tool,
        HttpToolOperationShape shape,
        string method,
        string pathTemplate,
        IEnumerable<HttpToolOperationPreviewFixedValue> fixedValues,
        int? timeoutSeconds,
        int? responseMaxCharacters) =>
        new(
            HttpToolFunctionProjection.Project(shape).ToJson(),
            new HttpToolOperationPreviewRequest(
                method,
                HttpToolOperationUrl.Join(tool.BaseUrl, pathTemplate),
                [.. fixedValues],
                timeoutSeconds ?? tool.DefaultTimeoutSeconds,
                responseMaxCharacters ?? tool.ResponseMaxCharacters));
}

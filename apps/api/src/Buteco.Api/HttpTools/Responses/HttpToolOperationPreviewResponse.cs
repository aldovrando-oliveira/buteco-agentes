using System.Text.Json.Nodes;
using Buteco.HttpToolContract;

namespace Buteco.Api.HttpTools.Responses;

/// <summary>
/// A prévia "O que o agente vê" (change operacoes-de-ferramenta, D9). <see cref="Function"/> é a saída de
/// <c>libs/HttpToolContract</c> sem transformação; <see cref="Request"/> é o que fica no servidor. Não tem a
/// descrição nem a autenticação da Ferramenta.
/// </summary>
public sealed record HttpToolOperationPreviewResponse(JsonObject Function, HttpToolOperationPreviewRequest Request);

/// <param name="Url">A URL base juntada ao path, ainda com as variáveis do path.</param>
/// <param name="TimeoutSeconds">O efetivo: o da operação ou, sem ele, o da Ferramenta.</param>
/// <param name="ResponseMaxCharacters">O efetivo: o da operação ou, sem ele, o da Ferramenta.</param>
public sealed record HttpToolOperationPreviewRequest(
    string Method,
    string Url,
    IReadOnlyList<HttpToolOperationPreviewFixedValue> FixedValues,
    int TimeoutSeconds,
    int ResponseMaxCharacters);

/// <param name="Value">No secreto, a máscara fixa <c>********</c>, que não depende do valor.</param>
public sealed record HttpToolOperationPreviewFixedValue(string Name, HttpToolParameterLocation Location, string Value, bool Secret);

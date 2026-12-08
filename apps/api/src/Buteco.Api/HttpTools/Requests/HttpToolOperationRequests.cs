using System.Text.Json;

namespace Buteco.Api.HttpTools.Requests;

// A operação no cadastro, na edição e na prévia do rascunho (change operacoes-de-ferramenta, D1, D5 e D7).
// Os limites chegam como JsonElement para um valor de outro tipo virar 400 no campo, como na Ferramenta; o
// body chega como JsonElement porque é guardado como veio. Os enums do parâmetro chegam como texto e são lidos
// só pelo nome do membro.

public sealed record HttpToolOperationRequest(
    string? Method,
    string? Path,
    string? FunctionName,
    string? FunctionDescription,
    bool? AskConfirmation = null,
    JsonElement? TimeoutSeconds = null,
    JsonElement? ResponseMaxCharacters = null,
    IReadOnlyList<HttpToolOperationParameterRequest?>? Parameters = null,
    JsonElement? Body = null);

/// <param name="FixedValue">Só no parâmetro fixo. No secreto, em branco na edição mantém o valor gravado do
/// parâmetro com o mesmo lugar e o mesmo nome (D6).</param>
public sealed record HttpToolOperationParameterRequest(
    string? Name,
    string? Location,
    string? Type,
    string? Source,
    bool? Required = null,
    string? Description = null,
    string? FixedValue = null,
    bool? Secret = null);

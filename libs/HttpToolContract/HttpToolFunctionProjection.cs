using System.Text.Json.Nodes;

namespace Buteco.HttpToolContract;

/// <summary>A função como o modelo a recebe: nome, descrição e o JSON Schema dos argumentos.</summary>
public sealed record HttpToolFunctionDefinition(string Name, string Description, JsonObject Parameters)
{
    /// <summary>A definição como objeto JSON, na ordem <c>name</c>, <c>description</c>, <c>parameters</c>.</summary>
    public JsonObject ToJson() => new()
    {
        ["name"] = Name,
        ["description"] = Description,
        ["parameters"] = Parameters.DeepClone(),
    };
}

/// <summary>
/// A projeção de uma operação da Ferramenta na função que o modelo recebe (#340, R7; change
/// operacoes-de-ferramenta, D8). Pura: sem rede, sem relógio, sem configuração. O apps/api a usa na
/// prévia "O que o agente vê"; o apps/workers vai usar a mesma na execução (#345), para que a prévia
/// mostre exatamente o que o modelo recebe.
/// <para>
/// O schema é o do modo <b>sem strict</b>, que é o que o worker usa com os três provedores. Para ligar o
/// strict da OpenAI, esta projeção teria de pôr todo campo em <c>required</c> e marcar o opcional como
/// união com <c>null</c>: o adaptador do Microsoft.Extensions.AI.OpenAI põe todos em <c>required</c> sem
/// acrescentar o <c>null</c>, e um campo opcional viraria obrigatório (design.md, D7).
/// </para>
/// <para>
/// <c>minimum</c> e <c>maxLength</c> vão no schema, mas o modelo não é obrigado a segui-los: o adaptador
/// da Anthropic os move para a descrição, e o Gemini descarta o <c>maxLength</c>. Quem confere os
/// argumentos contra o schema é a execução (#345).
/// </para>
/// </summary>
public static class HttpToolFunctionProjection
{
    /// <summary>
    /// A frase do V6 da #340, acrescentada ao fim da descrição quando a operação pede confirmação. É uma
    /// instrução ao modelo, que pode não segui-la.
    /// </summary>
    public const string ConfirmationSentence = "Antes de chamar esta função, peça ao contato que confirme a ação.";

    /// <summary>A chave do body no schema: o body fica aninhado, para não colidir com os parâmetros.</summary>
    public const string BodyPropertyName = "body";

    public static HttpToolFunctionDefinition Project(HttpToolOperationShape operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var parameter in operation.Parameters)
        {
            // Valor fixo fica no servidor: só o que o modelo preenche entra no schema.
            if (parameter.Source != HttpToolParameterSource.Model)
            {
                continue;
            }

            var schema = new JsonObject { ["type"] = TypeName(parameter.Type) };
            if (!string.IsNullOrWhiteSpace(parameter.Description))
            {
                schema["description"] = parameter.Description;
            }

            properties[parameter.Name] = schema;
            if (parameter.Location == HttpToolParameterLocation.Path || parameter.Required)
            {
                required.Add(parameter.Name);
            }
        }

        if (operation.Body is not null)
        {
            properties[BodyPropertyName] = WithClosedObjects(operation.Body.DeepClone());
            required.Add(BodyPropertyName);
        }

        var parameters = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = required,
            ["additionalProperties"] = false,
        };

        return new HttpToolFunctionDefinition(operation.FunctionName, Describe(operation), parameters);
    }

    private static string Describe(HttpToolOperationShape operation) =>
        operation.AskConfirmation
            ? $"{operation.FunctionDescription.TrimEnd()} {ConfirmationSentence}"
            : operation.FunctionDescription;

    private static string TypeName(HttpToolParameterType type) => type switch
    {
        HttpToolParameterType.String => "string",
        HttpToolParameterType.Integer => "integer",
        HttpToolParameterType.Number => "number",
        HttpToolParameterType.Boolean => "boolean",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Tipo de parâmetro desconhecido."),
    };

    // Acrescenta additionalProperties: false a todo object do body, que é o que a OpenAI strict e a
    // Anthropic strict exigem e o que os dois adaptadores já põem na raiz (design.md, D7). Nada mais muda
    // no schema guardado.
    private static JsonNode? WithClosedObjects(JsonNode? node)
    {
        if (node is not JsonObject schema)
        {
            return node;
        }

        if (schema["properties"] is JsonObject properties)
        {
            foreach (var property in properties.ToList())
            {
                WithClosedObjects(property.Value);
            }
        }

        if (schema["items"] is JsonObject items)
        {
            WithClosedObjects(items);
        }

        if (schema["type"] is JsonValue type && type.TryGetValue<string>(out var typeName) && typeName == "object")
        {
            schema.Remove("additionalProperties");
            schema["additionalProperties"] = false;
        }

        return schema;
    }
}

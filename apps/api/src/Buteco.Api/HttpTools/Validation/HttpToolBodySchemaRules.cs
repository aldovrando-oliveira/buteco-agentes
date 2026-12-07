using System.Text.Json;
using System.Text.Json.Nodes;

namespace Buteco.Api.HttpTools.Validation;

/// <summary>
/// O body da operação: um JSON Schema guardado como veio (D6 da #340), aceito só no subconjunto que o editor
/// do protótipo aprovado produz (change operacoes-de-ferramenta, D7): string, integer, number, boolean,
/// object, array de object e array de string; enum em string, minimum em integer e number, maxLength em
/// string; description por campo. O subconjunto passa pelos três provedores verificados (V1); minimum e
/// maxLength vão ao modelo, mas não o obrigam: quem confere os argumentos é a execução (#345).
/// </summary>
public static class HttpToolBodySchemaRules
{
    // Abaixo dos limites do modo mais restrito verificado (OpenAI strict: 10 níveis e 5.000 propriedades),
    // para o schema não depender do modo (D7).
    public const int MaxObjectDepth = 5;
    public const int MaxProperties = 100;

    public const string NotObjectMessage = "O body precisa ser um JSON Schema com \"type\": \"object\" e ao menos uma propriedade.";
    public const string InvalidJsonMessage = "O body não é um JSON válido (há chave repetida?).";

    private static readonly string[] Types = ["string", "integer", "number", "boolean", "object", "array"];

    // Em que tipos cada palavra-chave se aplica. type e description valem para todos.
    private static readonly Dictionary<string, string[]> KeywordTypes = new(StringComparer.Ordinal)
    {
        ["type"] = Types,
        ["description"] = Types,
        ["properties"] = ["object"],
        ["required"] = ["object"],
        ["items"] = ["array"],
        ["enum"] = ["string"],
        ["minimum"] = ["integer", "number"],
        ["maxLength"] = ["string"],
    };

    /// <summary>Devolve a mensagem do primeiro problema, ou nulo com o schema em <paramref name="schema"/>.</summary>
    public static string? Validate(JsonElement element, out JsonObject? schema)
    {
        schema = null;
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(element.GetRawText());
            // O JsonObject materializa as chaves só quando é percorrido; a chave repetida aparece aí.
            Materialize(node);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            return InvalidJsonMessage;
        }

        if (node is not JsonObject root || !IsType(root, "object") || root["properties"] is not JsonObject { Count: > 0 })
        {
            return NotObjectMessage;
        }

        var propertyCount = 0;
        if (ValidateNode(root, "body", objectDepth: 1, ref propertyCount) is { } problem)
        {
            return problem;
        }

        schema = root;
        return null;
    }

    private static string? ValidateNode(JsonNode? node, string path, int objectDepth, ref int propertyCount)
    {
        if (node is not JsonObject schema)
        {
            return $"{path}: precisa ser um objeto de schema.";
        }

        if (schema["type"] is not JsonValue typeValue || !typeValue.TryGetValue<string>(out var type) || !Types.Contains(type))
        {
            return $"{path}: \"type\" precisa ser um de string, integer, number, boolean, object e array.";
        }

        foreach (var (keyword, _) in schema)
        {
            if (!KeywordTypes.TryGetValue(keyword, out var types))
            {
                return $"{path}: a palavra-chave \"{keyword}\" não é aceita.";
            }

            if (!types.Contains(type))
            {
                return $"{path}: \"{keyword}\" não se aplica ao tipo {type}.";
            }
        }

        if (schema.ContainsKey("description") && !IsString(schema["description"]))
        {
            return $"{path}: \"description\" precisa ser um texto.";
        }

        return type switch
        {
            "object" => ValidateObject(schema, path, objectDepth, ref propertyCount),
            "array" => ValidateArray(schema, path, objectDepth, ref propertyCount),
            "string" => ValidateString(schema, path),
            "integer" or "number" => schema.ContainsKey("minimum") && !IsNumber(schema["minimum"])
                ? $"{path}: \"minimum\" precisa ser um número."
                : null,
            _ => null,
        };
    }

    private static string? ValidateObject(JsonObject schema, string path, int objectDepth, ref int propertyCount)
    {
        if (objectDepth > MaxObjectDepth)
        {
            return $"{path}: o body passa de {MaxObjectDepth} níveis de objeto.";
        }

        if (schema["properties"] is not JsonObject properties)
        {
            return $"{path}: um object precisa de \"properties\".";
        }

        foreach (var (name, child) in properties)
        {
            var childPath = $"{path}.properties.{name}";
            if (!HttpToolOperationRules.IsValidParameterName(name))
            {
                return $"{childPath}: o nome do campo só pode ter letras, números, _, . e -, até 64 caracteres.";
            }

            if (++propertyCount > MaxProperties)
            {
                return $"{path}: o body passa de {MaxProperties} campos.";
            }

            var childDepth = IsType(child as JsonObject, "object") ? objectDepth + 1 : objectDepth;
            if (ValidateNode(child, childPath, childDepth, ref propertyCount) is { } problem)
            {
                return problem;
            }
        }

        if (schema.ContainsKey("required"))
        {
            if (schema["required"] is not JsonArray required || required.Any(item => !IsString(item)))
            {
                return $"{path}: \"required\" precisa ser uma lista de nomes de campo.";
            }

            var names = required.Select(item => item!.GetValue<string>()).ToList();
            if (names.Distinct(StringComparer.Ordinal).Count() != names.Count)
            {
                return $"{path}: \"required\" repete um campo.";
            }

            if (names.FirstOrDefault(name => !properties.ContainsKey(name)) is { } missing)
            {
                return $"{path}: \"required\" cita o campo {missing}, que não existe em \"properties\".";
            }
        }

        return null;
    }

    // Array de string ou array de object (D7). Array de array, de número ou de booleano fica de fora.
    private static string? ValidateArray(JsonObject schema, string path, int objectDepth, ref int propertyCount)
    {
        var itemsPath = $"{path}.items";
        if (schema["items"] is not JsonObject items)
        {
            return $"{path}: um array precisa de \"items\".";
        }

        if (IsType(items, "string"))
        {
            return items.Any(entry => entry.Key is not ("type" or "description"))
                ? $"{itemsPath}: o item de um array de string só aceita \"type\" e \"description\"."
                : ValidateNode(items, itemsPath, objectDepth, ref propertyCount);
        }

        return IsType(items, "object")
            ? ValidateNode(items, itemsPath, objectDepth + 1, ref propertyCount)
            : $"{itemsPath}: o array só pode ser de string ou de object.";
    }

    private static string? ValidateString(JsonObject schema, string path)
    {
        if (schema.ContainsKey("enum"))
        {
            if (schema["enum"] is not JsonArray values || values.Count == 0 || values.Any(item => !IsString(item)))
            {
                return $"{path}: \"enum\" precisa ser uma lista não vazia de textos.";
            }

            var texts = values.Select(item => item!.GetValue<string>()).ToList();
            if (texts.Distinct(StringComparer.Ordinal).Count() != texts.Count)
            {
                return $"{path}: \"enum\" repete um valor.";
            }
        }

        if (schema.ContainsKey("maxLength") &&
            (schema["maxLength"] is not JsonValue length || !length.TryGetValue<int>(out var max) || max < 0))
        {
            return $"{path}: \"maxLength\" precisa ser um inteiro não negativo.";
        }

        return null;
    }

    private static void Materialize(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var (_, child) in jsonObject)
                {
                    Materialize(child);
                }

                break;
            case JsonArray jsonArray:
                foreach (var child in jsonArray)
                {
                    Materialize(child);
                }

                break;
        }
    }

    private static bool IsType(JsonObject? schema, string type) =>
        schema?["type"] is JsonValue value && value.TryGetValue<string>(out var text) && text == type;

    private static bool IsString(JsonNode? node) => node is JsonValue value && value.GetValueKind() == JsonValueKind.String;

    private static bool IsNumber(JsonNode? node) => node is JsonValue value && value.GetValueKind() == JsonValueKind.Number;
}

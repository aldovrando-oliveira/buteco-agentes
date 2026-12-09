using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Buteco.HttpToolContract;

/// <summary>Um problema de argumento: o caminho, só com nomes do schema, e a regra, de uma lista fechada.</summary>
public sealed record HttpToolArgumentProblem(string Path, string Rule);

/// <summary>Os argumentos do modelo como JSON, e o texto de um valor escalar na requisição.</summary>
public static class HttpToolArguments
{
    /// <summary>
    /// Os argumentos como chegam do adaptador (valores <see cref="JsonElement"/>, <see cref="JsonNode"/> ou
    /// CLR) num <see cref="JsonObject"/>. Nulo quando algum não pode ser lido como JSON (chave repetida, por
    /// exemplo).
    /// </summary>
    public static JsonObject? ToJsonObject(IEnumerable<KeyValuePair<string, object?>> arguments)
    {
        try
        {
            var result = new JsonObject();
            foreach (var (name, value) in arguments)
            {
                var node = value switch
                {
                    null => null,
                    JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
                    JsonElement element => JsonNode.Parse(element.GetRawText()),
                    JsonNode existing => existing.DeepClone(),
                    _ => JsonSerializer.SerializeToNode(value, value.GetType()),
                };
                Materialize(node);
                result[name] = node;
            }

            return result;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// O texto de um valor escalar na URL ou no header: o texto da string como está; o número pelo texto JSON
    /// dele (ASCII, sem cultura); o booleano como <c>true</c>/<c>false</c>. Nulo para objeto e array.
    /// </summary>
    public static string? ScalarText(JsonNode? node) => node switch
    {
        JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>(),
        JsonValue value when value.GetValueKind() == JsonValueKind.Number => value.ToJsonString(),
        JsonValue value when value.GetValueKind() == JsonValueKind.True => "true",
        JsonValue value when value.GetValueKind() == JsonValueKind.False => "false",
        _ => null,
    };

    // O JsonObject materializa as chaves só quando é percorrido; a chave repetida aparece aqui.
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
}

/// <summary>
/// A conferência dos argumentos do modelo contra o schema da função, antes de qualquer requisição (change
/// execucao-de-ferramentas, D8). O modelo não é obrigado a seguir o schema (o adaptador da Anthropic move
/// <c>minimum</c> e <c>maxLength</c> para a descrição, o Gemini descarta o <c>maxLength</c>): quem confere é
/// aqui. Só o subconjunto da #343: type, properties, required, additionalProperties falso, items, enum,
/// minimum e maxLength. Nenhum problema cita valor recebido nem nome de argumento não declarado.
/// </summary>
public static class HttpToolArgumentValidator
{
    public const string RootPath = "argumentos";
    public const string RequiredRule = "obrigatório";
    public const string DotSegmentRule = "não pode ser vazio, '.' nem '..'";
    public const string HeaderValueRule = "tem caractere não permitido em header";
    public const string UnreadableRule = "não puderam ser lidos como JSON";

    public static string TypeRule(string type) => $"deve ser {type}";

    public static string EnumRule(IEnumerable<string> values) => $"deve ser um de: {string.Join(", ", values)}";

    public static string MinimumRule(string minimum) => $"deve ser no mínimo {minimum}";

    public static string MaxLengthRule(int maxLength) => $"no máximo {maxLength.ToString(CultureInfo.InvariantCulture)} caracteres";

    public static string UndeclaredRule(IReadOnlyList<string> declared) =>
        declared.Count == 0
            ? "há argumento não declarado; esta parte não recebe argumentos"
            : $"há argumento não declarado; use só: {string.Join(", ", declared)}";

    /// <summary>
    /// Os problemas, na ordem do schema. <paramref name="parametersSchema"/> é o <c>parameters</c> da
    /// projeção; <paramref name="parameters"/>, os parâmetros da operação, para as regras de path e header.
    /// </summary>
    public static IReadOnlyList<HttpToolArgumentProblem> Validate(
        JsonObject parametersSchema,
        IReadOnlyList<HttpToolParameterShape> parameters,
        JsonObject arguments)
    {
        ArgumentNullException.ThrowIfNull(parametersSchema);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(arguments);

        var problems = new List<HttpToolArgumentProblem>();
        ValidateObject(parametersSchema, arguments, path: null, problems, parameters);
        return problems;
    }

    private static void ValidateObject(
        JsonObject schema,
        JsonObject value,
        string? path,
        List<HttpToolArgumentProblem> problems,
        IReadOnlyList<HttpToolParameterShape>? rootParameters)
    {
        var properties = schema["properties"] as JsonObject ?? new JsonObject();
        var required = (schema["required"] as JsonArray)?
            .Select(item => item?.GetValue<string>())
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal) ?? [];

        foreach (var (name, childSchema) in properties)
        {
            var childPath = path is null ? name : $"{path}.{name}";
            value.TryGetPropertyValue(name, out var childValue);
            if (childValue is null)
            {
                if (required.Contains(name))
                {
                    problems.Add(new(childPath, RequiredRule));
                }

                continue;
            }

            if (childSchema is not JsonObject childObject || !ValidateNode(childObject, childValue, childPath, problems))
            {
                continue;
            }

            var parameter = rootParameters?.FirstOrDefault(candidate =>
                candidate.Source == HttpToolParameterSource.Model && string.Equals(candidate.Name, name, StringComparison.Ordinal));
            if (parameter is not null && HttpToolArguments.ScalarText(childValue) is { } text)
            {
                if (parameter.Location == HttpToolParameterLocation.Path && (text.Length == 0 || HttpToolPathGuard.IsDotSegment(text)))
                {
                    problems.Add(new(childPath, DotSegmentRule));
                }
                else if (parameter.Location == HttpToolParameterLocation.Header && !HttpToolHeaderRules.IsHeaderSafeValue(text))
                {
                    problems.Add(new(childPath, HeaderValueRule));
                }
            }
        }

        if (value.Any(entry => !properties.ContainsKey(entry.Key)))
        {
            problems.Add(new(path ?? RootPath, UndeclaredRule([.. properties.Select(entry => entry.Key)])));
        }
    }

    // Devolve falso quando o tipo não confere (as outras regras daquele valor não são conferidas).
    private static bool ValidateNode(JsonObject schema, JsonNode value, string path, List<HttpToolArgumentProblem> problems)
    {
        var type = (schema["type"] as JsonValue)?.GetValue<string>();
        if (type is null)
        {
            return true;
        }

        if (!HasType(value, type))
        {
            problems.Add(new(path, TypeRule(type)));
            return false;
        }

        switch (type)
        {
            case "object":
                ValidateObject(schema, (JsonObject)value, path, problems, rootParameters: null);
                break;
            case "array":
                if (schema["items"] is JsonObject items)
                {
                    var array = (JsonArray)value;
                    for (var index = 0; index < array.Count; index++)
                    {
                        var itemPath = $"{path}[{index.ToString(CultureInfo.InvariantCulture)}]";
                        if (array[index] is null)
                        {
                            problems.Add(new(itemPath, TypeRule((items["type"] as JsonValue)?.GetValue<string>() ?? "object")));
                        }
                        else
                        {
                            ValidateNode(items, array[index]!, itemPath, problems);
                        }
                    }
                }

                break;
            case "string":
                var text = value.GetValue<string>();
                if (schema["enum"] is JsonArray allowed)
                {
                    var values = allowed.Select(item => item?.GetValue<string>()).OfType<string>().ToList();
                    if (!values.Contains(text, StringComparer.Ordinal))
                    {
                        problems.Add(new(path, EnumRule(values)));
                        break;
                    }
                }

                if (schema["maxLength"] is JsonValue maxLength && maxLength.TryGetValue<int>(out var max) && text.Length > max)
                {
                    problems.Add(new(path, MaxLengthRule(max)));
                }

                break;
            case "integer" or "number":
                if (schema["minimum"] is JsonValue minimum && IsBelow(value.ToJsonString(), minimum.ToJsonString()))
                {
                    problems.Add(new(path, MinimumRule(minimum.ToJsonString())));
                }

                break;
        }

        return true;
    }

    private static bool HasType(JsonNode value, string type) => type switch
    {
        "object" => value is JsonObject,
        "array" => value is JsonArray,
        "string" => value is JsonValue text && text.GetValueKind() == JsonValueKind.String,
        "boolean" => value is JsonValue flag && flag.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
        "number" => value is JsonValue number && number.GetValueKind() == JsonValueKind.Number,
        "integer" => value is JsonValue integer && integer.GetValueKind() == JsonValueKind.Number && IsIntegral(integer.ToJsonString()),
        _ => true,
    };

    private static bool IsIntegral(string raw)
    {
        if (decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact))
        {
            return exact == decimal.Truncate(exact);
        }

        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var approximate)
            && double.IsFinite(approximate) && approximate == Math.Floor(approximate);
    }

    private static bool IsBelow(string raw, string minimumRaw)
    {
        if (decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) &&
            decimal.TryParse(minimumRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var exactMinimum))
        {
            return exact < exactMinimum;
        }

        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var approximate) &&
            double.TryParse(minimumRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var approximateMinimum) &&
            approximate < approximateMinimum;
    }
}

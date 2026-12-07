using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Requests;
using Buteco.Api.OutboundAuth;
using Buteco.HttpToolContract;

namespace Buteco.Api.HttpTools.Validation;

/// <summary>Um parâmetro validado, com o valor fixo ainda em claro (o handler cifra o secreto).</summary>
/// <param name="FixedValue">Nulo no parâmetro do modelo e no secreto que mantém o valor gravado (edição e prévia).</param>
public sealed record HttpToolOperationParameterDraft(
    string Name,
    HttpToolParameterLocation Location,
    HttpToolParameterType Type,
    HttpToolParameterSource Source,
    bool Required,
    string? Description,
    string? FixedValue,
    bool Secret)
{
    public HttpToolParameterShape ToShape() => new(Name, Location, Type, Source, Required, Description);
}

/// <summary>A operação validada, antes de cifrar e gravar.</summary>
public sealed record HttpToolOperationDraft(
    string Method,
    string PathTemplate,
    string FunctionName,
    string FunctionDescription,
    bool AskConfirmation,
    int? TimeoutSeconds,
    int? ResponseMaxCharacters,
    IReadOnlyList<HttpToolOperationParameterDraft> Parameters,
    JsonObject? Body)
{
    public string? BodyText => Body?.ToJsonString();

    public HttpToolOperationShape ToShape() =>
        new(FunctionName, FunctionDescription, AskConfirmation, [.. Parameters.Select(parameter => parameter.ToShape())], Body);
}

/// <summary>
/// As regras de entrada da operação da Ferramenta (change operacoes-de-ferramenta, D1, D4 e D5). O path e
/// o body têm regras próprias (<see cref="HttpToolPathRules"/>, <see cref="HttpToolBodySchemaRules"/>).
/// Nenhuma mensagem cita valor fixo, secreto ou não.
/// </summary>
public static partial class HttpToolOperationRules
{
    // DELETE fica fora (D4 da #340). Isso não torna a Ferramenta segura: POST, PUT e PATCH também alteram e
    // apagam dados, e nenhuma mensagem diz o contrário (convenção 13).
    public static readonly IReadOnlyList<string> Methods = ["GET", "POST", "PUT", "PATCH"];

    public const int MaxNameLength = 64;

    public const string MethodMessage = "O verbo precisa ser GET, POST, PUT ou PATCH.";
    public const string FunctionNameMissingMessage = "O nome da função é obrigatório.";
    public const string FunctionNameFormatMessage =
        "O nome da função precisa começar com letra ou _ e ter só letras, números, _ e -, até 64 caracteres.";
    public const string FunctionNameDoubleUnderscoreMessage = "O nome da função não pode ter __ (é o separador das tools de servidor MCP).";
    public const string FunctionDescriptionMissingMessage = "A descrição da função para o modelo é obrigatória.";
    public const string BodyOnlyWithPayloadMethodsMessage = "O body só existe em POST, PUT e PATCH.";
    public const string ParameterNameMessage = "O nome do parâmetro só pode ter letras, números, _, . e -, até 64 caracteres.";
    public const string LocationMessage = "O lugar do parâmetro precisa ser Path, Query ou Header.";
    public const string TypeMessage = "O tipo do parâmetro precisa ser String, Integer, Number ou Boolean.";
    public const string SourceMessage = "Quem preenche o parâmetro precisa ser Model ou Fixed.";
    public const string BodyParameterNameMessage = "Com body, nenhum parâmetro pode se chamar body: é a chave do body na função.";
    public const string PathParameterRequiredMessage = "Parâmetro de path é sempre obrigatório.";
    public const string FixedValueMissingMessage = "Informe o valor fixo.";
    public const string SecretValueMissingMessage = "Informe o valor secreto.";
    public const string SecretOnlyFixedMessage = "Só um valor fixo pode ser secreto.";
    public const string FixedValueOnModelMessage = "Parâmetro preenchido pelo modelo não tem valor fixo.";
    public const string HeaderValueMessage =
        "O valor fixo de um header só pode ter caracteres ASCII visíveis ou espaço, sem quebra de linha nem caractere de controle.";
    public const string ControlValueMessage = "O valor fixo não pode ter quebra de linha nem caractere de controle.";

    // Os headers do R3 que a lista reservada de OutboundAuthHeaderRules não tem: lá, Authorization é aceito
    // de propósito para LEVAR a credencial; aqui, um parâmetro nele a sobrescreveria.
    private static readonly HashSet<string> OperationReservedHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization",
        "Proxy-Authorization",
        "Cookie",
    };

    public static string TimeoutOutOfRangeMessage =>
        $"O timeout da operação precisa ser um número inteiro de segundos, de {HttpToolRules.TimeoutMinSeconds} a {HttpToolRules.TimeoutMaxSeconds}.";

    public static string ResponseOutOfRangeMessage =>
        $"O limite da resposta da operação precisa ser um número inteiro de caracteres, de {HttpToolRules.ResponseMinCharacters} a {HttpToolRules.ResponseMaxCharacters}.";

    public static string DuplicateParameterMessage(string name) => $"Já existe um parâmetro {name} nesta operação.";

    public static string PathParameterWithoutVariableMessage(string name) => $"O parâmetro de path {name} não tem a variável {{{name}}} no path.";

    public static string VariableWithoutParameterMessage(string name) => $"A variável {{{name}}} do path não tem parâmetro de path com o mesmo nome.";

    public static string ReservedHeaderMessage(string name) =>
        $"O header {name} é controlado pela requisição ou pela autenticação da Ferramenta e não pode ser parâmetro.";

    public static string FixedValueTypeMessage(HttpToolParameterType type) => $"O valor fixo precisa ser do tipo {type}.";

    public static bool IsValidParameterName(string name) => ParameterNamePattern().IsMatch(name);

    /// <summary>
    /// Valida a operação recebida. Devolve o rascunho validado, ou nulo com os erros em
    /// <paramref name="errors"/>. <paramref name="allowSecretWithoutValue"/>: na edição e na prévia, o
    /// secreto sem valor é aceito aqui (o handler da edição decide se há valor gravado para manter).
    /// </summary>
    public static HttpToolOperationDraft? Validate(HttpToolOperationRequest request, HttpTool tool, bool allowSecretWithoutValue, Dictionary<string, string[]> errors)
    {
        var method = (request.Method ?? string.Empty).Trim().ToUpperInvariant();
        if (!Methods.Contains(method))
        {
            errors["method"] = [MethodMessage];
        }

        var path = HttpToolPathRules.Trim(request.Path);
        IReadOnlyList<string> variables = [];
        if (HttpToolPathRules.Validate(path, out var found) is { } pathProblem)
        {
            errors["path"] = [pathProblem];
        }
        else
        {
            variables = found;
        }

        var functionName = request.FunctionName ?? string.Empty;
        if (ValidateFunctionName(functionName) is { } nameProblem)
        {
            errors["functionName"] = [nameProblem];
        }

        var description = (request.FunctionDescription ?? string.Empty).Trim();
        if (description.Length == 0)
        {
            errors["functionDescription"] = [FunctionDescriptionMissingMessage];
        }

        var timeout = HttpToolRules.ReadLimit(request.TimeoutSeconds, HttpToolRules.TimeoutMinSeconds, HttpToolRules.TimeoutMaxSeconds, "timeoutSeconds", TimeoutOutOfRangeMessage, errors);
        var responseMax = HttpToolRules.ReadLimit(request.ResponseMaxCharacters, HttpToolRules.ResponseMinCharacters, HttpToolRules.ResponseMaxCharacters, "responseMaxCharacters", ResponseOutOfRangeMessage, errors);

        JsonObject? body = null;
        if (request.Body is { ValueKind: not JsonValueKind.Null } bodyElement)
        {
            if (method == "GET")
            {
                errors["body"] = [BodyOnlyWithPayloadMethodsMessage];
            }
            else if (HttpToolBodySchemaRules.Validate(bodyElement, out var parsed) is { } bodyProblem)
            {
                errors["body"] = [bodyProblem];
            }
            else
            {
                body = parsed;
            }
        }

        var hasBody = request.Body is { ValueKind: not JsonValueKind.Null };
        var parameters = ValidateParameters(request.Parameters ?? [], tool, hasBody, allowSecretWithoutValue, errors);

        // Só com todos os parâmetros aceitos: assim o índice do rascunho é o do pedido.
        if (!errors.ContainsKey("path") && !errors.Keys.Any(key => key.StartsWith("parameters[", StringComparison.Ordinal)))
        {
            CheckPathVariables(variables, parameters, errors);
        }

        if (errors.Count > 0)
        {
            return null;
        }

        return new HttpToolOperationDraft(method, path, functionName, description, request.AskConfirmation ?? false, timeout, responseMax, parameters, body);
    }

    public static string? ValidateFunctionName(string name)
    {
        if (name.Length == 0)
        {
            return FunctionNameMissingMessage;
        }

        if (!FunctionNamePattern().IsMatch(name))
        {
            return FunctionNameFormatMessage;
        }

        return name.Contains("__", StringComparison.Ordinal) ? FunctionNameDoubleUnderscoreMessage : null;
    }

    private static List<HttpToolOperationParameterDraft> ValidateParameters(
        IReadOnlyList<HttpToolOperationParameterRequest?> requested,
        HttpTool tool,
        bool hasBody,
        bool allowSecretWithoutValue,
        Dictionary<string, string[]> errors)
    {
        var drafts = new List<HttpToolOperationParameterDraft>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var headerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < requested.Count; index++)
        {
            var key = $"parameters[{index}]";
            var parameter = requested[index] ?? new HttpToolOperationParameterRequest(null, null, null, null, null, null, null, null);
            var failed = false;

            void Fail(string field, string message)
            {
                errors[$"{key}.{field}"] = [message];
                failed = true;
            }

            var name = parameter.Name ?? string.Empty;
            if (!IsValidParameterName(name))
            {
                Fail("name", ParameterNameMessage);
            }

            var locationOk = TryParseMember<HttpToolParameterLocation>(parameter.Location, out var location);
            if (!locationOk)
            {
                Fail("location", LocationMessage);
            }

            if (!TryParseMember<HttpToolParameterType>(parameter.Type, out var type))
            {
                Fail("type", TypeMessage);
            }

            if (!TryParseMember<HttpToolParameterSource>(parameter.Source, out var source))
            {
                Fail("source", SourceMessage);
            }

            if (!failed)
            {
                var isHeader = location == HttpToolParameterLocation.Header;
                if (!names.Add(name) || (isHeader && !headerNames.Add(name)))
                {
                    Fail("name", DuplicateParameterMessage(name));
                }
                else if (hasBody && name == HttpToolFunctionProjection.BodyPropertyName)
                {
                    Fail("name", BodyParameterNameMessage);
                }
                else if (isHeader && HeaderNameProblem(name, tool) is { } headerProblem)
                {
                    Fail("name", headerProblem);
                }
            }

            var secret = parameter.Secret ?? false;
            var fixedValue = parameter.FixedValue;
            if (!failed && source == HttpToolParameterSource.Model)
            {
                if (secret)
                {
                    Fail("secret", SecretOnlyFixedMessage);
                }
                else if (fixedValue is not null)
                {
                    Fail("fixedValue", FixedValueOnModelMessage);
                }
            }
            else if (!failed && source == HttpToolParameterSource.Fixed)
            {
                if (string.IsNullOrEmpty(fixedValue))
                {
                    if (!(secret && allowSecretWithoutValue))
                    {
                        Fail("fixedValue", secret ? SecretValueMissingMessage : FixedValueMissingMessage);
                    }

                    fixedValue = null;
                }
                else if (FixedValueProblem(fixedValue, location, type) is { } valueProblem)
                {
                    Fail("fixedValue", valueProblem);
                }
            }

            var required = source == HttpToolParameterSource.Fixed || (parameter.Required ?? false);
            if (!failed && location == HttpToolParameterLocation.Path && source == HttpToolParameterSource.Model && parameter.Required == false)
            {
                Fail("required", PathParameterRequiredMessage);
            }

            if (location == HttpToolParameterLocation.Path)
            {
                required = true;
            }

            if (!failed)
            {
                var description = string.IsNullOrWhiteSpace(parameter.Description) ? null : parameter.Description.Trim();
                drafts.Add(new HttpToolOperationParameterDraft(name, location, type, source, required, description, fixedValue, source == HttpToolParameterSource.Fixed && secret));
            }
        }

        return drafts;
    }

    // Todo {x} do path tem parâmetro de path com o mesmo nome, e vice-versa (D5).
    private static void CheckPathVariables(IReadOnlyList<string> variables, List<HttpToolOperationParameterDraft> parameters, Dictionary<string, string[]> errors)
    {
        var pathParameters = parameters.Where(parameter => parameter.Location == HttpToolParameterLocation.Path).Select(parameter => parameter.Name).ToList();
        if (variables.FirstOrDefault(variable => !pathParameters.Contains(variable, StringComparer.Ordinal)) is { } orphanVariable)
        {
            errors["path"] = [VariableWithoutParameterMessage(orphanVariable)];
        }

        for (var index = 0; index < parameters.Count; index++)
        {
            var parameter = parameters[index];
            if (parameter.Location == HttpToolParameterLocation.Path && !variables.Contains(parameter.Name, StringComparer.Ordinal))
            {
                errors[$"parameters[{index}].name"] = [PathParameterWithoutVariableMessage(parameter.Name)];
            }
        }
    }

    private static string? HeaderNameProblem(string name, HttpTool tool)
    {
        if (OutboundAuthHeaderRules.ValidateHeaderNameFormat(name) is { } formatProblem)
        {
            return formatProblem;
        }

        var isToolAuthHeader = tool.AuthType == OutboundAuthType.CustomHeader &&
            string.Equals(tool.AuthHeaderName, name, StringComparison.OrdinalIgnoreCase);

        return OutboundAuthHeaderRules.IsReservedHeaderName(name) || OperationReservedHeaders.Contains(name) || isToolAuthHeader
            ? ReservedHeaderMessage(name)
            : null;
    }

    // R2: no header, a regra da credencial da #167 (só 0x20–0x7E); no path e na query, sem controle (o
    // valor será codificado pela #345, e texto fora do ASCII é legítimo ali). Nenhuma mensagem cita o valor.
    private static string? FixedValueProblem(string value, HttpToolParameterLocation location, HttpToolParameterType type)
    {
        if (location == HttpToolParameterLocation.Header)
        {
            if (!OutboundAuthHeaderRules.HasOnlyHeaderSafeCharacters(value))
            {
                return HeaderValueMessage;
            }
        }
        else if (value.Any(char.IsControl))
        {
            return ControlValueMessage;
        }

        var matchesType = type switch
        {
            HttpToolParameterType.Integer => long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _),
            HttpToolParameterType.Number => double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number),
            HttpToolParameterType.Boolean => value is "true" or "false",
            _ => true,
        };

        return matchesType ? null : FixedValueTypeMessage(type);
    }

    // Só o NOME de um membro, sem diferenciar caixa: Enum.TryParse aceitaria "2" e "Path,Query" (a lição do
    // TryParseAuthType, D9 da change mcp-autenticacao-header-customizado).
    public static bool TryParseMember<TEnum>(string? raw, out TEnum value)
        where TEnum : struct, Enum
    {
        value = default;
        var name = raw is null
            ? null
            : Enum.GetNames<TEnum>().FirstOrDefault(member => string.Equals(member, raw, StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return false;
        }

        value = Enum.Parse<TEnum>(name);
        return true;
    }

    // \z, e não $: o $ do .NET casa antes de um \n final, e "nome\n" passaria.
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_-]{0,63}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex FunctionNamePattern();

    [GeneratedRegex("^[A-Za-z0-9_.-]{1,64}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex ParameterNamePattern();
}

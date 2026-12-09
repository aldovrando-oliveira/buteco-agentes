using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Buteco.HttpToolContract;
using Buteco.OutboundDestinations;
using Buteco.Workers.HttpTools.Entities;
using Buteco.Workers.HttpTools.Security;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// O quarto conjunto de tools (change execucao-de-ferramentas, D3 e D5): uma consulta, a Ferramenta inativa
/// filtrada nela, ordem pelos ids; por Ferramenta, a reconferência da autenticação e a decifra da credencial;
/// por operação, a reconferência da operação, a decifra dos segredos e a projeção pela lib. Sem rede: o token
/// OAuth é pedido na invocação. O que não passa sai do conjunto com um Warning de evento fixo, só com id, nome
/// da função e motivo, e a execução segue (convenção 4).
/// </summary>
public sealed partial class HttpToolSetResolver(
    IHttpToolCredentialCipher cipher,
    HttpToolInvoker invoker,
    ILogger<HttpToolSetResolver> logger) : IHttpToolSetResolver
{
    // Motivos (D5). São texto, como o SavedCredentialInvalid do MCP, para a busca da homologação.
    public const string UnknownAuthType = nameof(UnknownAuthType);
    public const string BaseUrlInvalid = nameof(BaseUrlInvalid);
    public const string AuthHeaderNameInvalid = nameof(AuthHeaderNameInvalid);
    public const string OAuthConfigurationInvalid = nameof(OAuthConfigurationInvalid);
    public const string CredentialMissing = nameof(CredentialMissing);
    public const string CredentialUndecryptable = nameof(CredentialUndecryptable);
    public const string SavedCredentialInvalid = nameof(SavedCredentialInvalid);
    public const string LimitsInvalid = nameof(LimitsInvalid);
    public const string MethodInvalid = nameof(MethodInvalid);
    public const string FunctionNameInvalid = nameof(FunctionNameInvalid);
    public const string PathInvalid = nameof(PathInvalid);
    public const string ParametersUnreadable = nameof(ParametersUnreadable);
    public const string BodySchemaUnreadable = nameof(BodySchemaUnreadable);
    public const string ReservedHeader = nameof(ReservedHeader);
    public const string SavedFixedValueInvalid = nameof(SavedFixedValueInvalid);
    public const string SecretUndecryptable = nameof(SecretUndecryptable);

    // As faixas do apps/api (HttpToolRules), reconferidas na linha salva.
    public const int TimeoutMinSeconds = 1;
    public const int TimeoutMaxSeconds = 30;
    public const int ResponseMinCharacters = 1000;
    public const int ResponseMaxCharacters = 20000;

    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH"];

    public async Task<IReadOnlyList<AITool>> ResolveAsync(AppDbContext dbContext, Guid agentId, CancellationToken cancellationToken)
    {
        var rows = await (
            from binding in dbContext.AgentHttpToolOperations.AsNoTracking()
            join operation in dbContext.HttpToolOperations.AsNoTracking() on binding.OperationId equals operation.Id
            join tool in dbContext.HttpTools.AsNoTracking() on operation.HttpToolId equals tool.Id
            where binding.AgentId == agentId && tool.IsActive
            orderby tool.Id, operation.Id
            select new { Tool = tool, Operation = operation }
        ).ToListAsync(cancellationToken);

        var functions = new List<AITool>();
        foreach (var group in rows.GroupBy(row => row.Tool.Id))
        {
            var tool = group.First().Tool;
            if (PrepareTool(tool) is not { } prepared)
            {
                continue;
            }

            foreach (var row in group)
            {
                if (PrepareCall(agentId, tool, prepared, row.Operation) is { } call)
                {
                    functions.Add(new HttpToolFunction(invoker, call));
                }
            }
        }

        return functions;
    }

    private sealed record PreparedTool(HttpToolAuthType AuthType, string BaseUrl, string? Credential, OAuthTarget? OAuthTarget);

    private PreparedTool? PrepareTool(HttpTool tool)
    {
        if (tool.AuthType is not { } authType || !Enum.IsDefined(authType))
        {
            return RejectTool(tool, UnknownAuthType);
        }

        var baseUrl = McpUrlRules.TrimEdges(tool.BaseUrl);
        if (!McpUrlRules.IsAccepted(baseUrl))
        {
            return RejectTool(tool, BaseUrlInvalid);
        }

        if (authType == HttpToolAuthType.CustomHeader && !HttpToolHeaderRules.IsAcceptedRequestHeaderName(tool.AuthHeaderName))
        {
            return RejectTool(tool, AuthHeaderNameInvalid);
        }

        if (authType == HttpToolAuthType.OAuthClientCredentials && !IsUsableOAuth(tool))
        {
            return RejectTool(tool, OAuthConfigurationInvalid);
        }

        if (tool.DefaultTimeoutSeconds is < TimeoutMinSeconds or > TimeoutMaxSeconds ||
            tool.ResponseMaxCharacters is < ResponseMinCharacters or > ResponseMaxCharacters)
        {
            return RejectTool(tool, LimitsInvalid);
        }

        string? credential = null;
        if (authType != HttpToolAuthType.None)
        {
            // Sem credencial gravada: a troca de destino limpa a credencial (#324), e a Ferramenta fica sem uso
            // até o Admin informar outra.
            if (string.IsNullOrEmpty(tool.EncryptedCredential))
            {
                return RejectTool(tool, CredentialMissing);
            }

            try
            {
                credential = cipher.Decrypt(tool.EncryptedCredential);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                return RejectTool(tool, CredentialUndecryptable);
            }

            if (authType is HttpToolAuthType.BearerToken or HttpToolAuthType.CustomHeader && !HttpToolHeaderRules.IsHeaderSafeValue(credential))
            {
                HttpToolLog.SavedCredentialRejected(logger, tool.Id, authType.ToString(), SavedCredentialInvalid);
                return null;
            }
        }

        OAuthTarget? target = null;
        if (authType == HttpToolAuthType.OAuthClientCredentials)
        {
            var configuration = new OAuthClientCredentialsConfiguration(
                baseUrl,
                McpUrlRules.TrimEdges(tool.OAuthTokenUrl),
                tool.OAuthClientId!,
                tool.OAuthScope,
                tool.OAuthClientAuthMethod!.Value,
                tool.OAuthAudience,
                tool.OAuthSendResource!.Value);
            target = HttpToolOAuthTargets.From(tool, configuration);
        }

        return new PreparedTool(authType, baseUrl, credential, target);
    }

    private HttpToolCall? PrepareCall(Guid agentId, HttpTool tool, PreparedTool prepared, HttpToolOperation operation)
    {
        var name = operation.FunctionName;
        if (!FunctionNamePattern().IsMatch(name ?? string.Empty))
        {
            return RejectOperation(tool, name ?? string.Empty, FunctionNameInvalid);
        }

        if (!Methods.Contains(operation.Method, StringComparer.Ordinal))
        {
            return RejectOperation(tool, name!, MethodInvalid);
        }

        if (operation.TimeoutSeconds is < TimeoutMinSeconds or > TimeoutMaxSeconds ||
            operation.ResponseMaxCharacters is < ResponseMinCharacters or > ResponseMaxCharacters)
        {
            return RejectOperation(tool, name!, LimitsInvalid);
        }

        if (!HttpToolPathGuard.IsAcceptedTemplate(operation.PathTemplate, out var variables))
        {
            return RejectOperation(tool, name!, PathInvalid);
        }

        if (ReadParameters(operation.Parameters, variables) is not { } rows)
        {
            return RejectOperation(tool, name!, ParametersUnreadable);
        }

        JsonObject? body = null;
        if (operation.BodySchema is not null)
        {
            try
            {
                body = JsonNode.Parse(operation.BodySchema) as JsonObject;
                Materialize(body);
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
            {
                body = null;
            }

            if (body?["type"] is not JsonValue type || !type.TryGetValue<string>(out var typeName) || typeName != "object")
            {
                return RejectOperation(tool, name!, BodySchemaUnreadable);
            }
        }

        var authHeaderName = prepared.AuthType == HttpToolAuthType.CustomHeader ? tool.AuthHeaderName : null;
        var parameters = new List<HttpToolInvocationParameter>();
        foreach (var row in rows)
        {
            var shape = new HttpToolParameterShape(row.Name, row.Location, row.Type, row.Source, row.Required, row.Description);
            if (row.Location == HttpToolParameterLocation.Header &&
                (HttpToolHeaderRules.IsReservedParameterHeader(row.Name, authHeaderName) || !HttpToolHeaderRules.IsAcceptedRequestHeaderName(row.Name)))
            {
                return RejectOperation(tool, name!, ReservedHeader);
            }

            if (row.Source != HttpToolParameterSource.Fixed)
            {
                parameters.Add(new(shape, null, false));
                continue;
            }

            string? value;
            if (row.Secret)
            {
                if (string.IsNullOrEmpty(row.EncryptedFixedValue))
                {
                    return RejectOperation(tool, name!, SecretUndecryptable);
                }

                try
                {
                    value = cipher.Decrypt(row.EncryptedFixedValue);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    return RejectOperation(tool, name!, SecretUndecryptable);
                }
            }
            else
            {
                value = row.FixedValue;
            }

            if (value is null || !IsAcceptedFixedValue(value, row.Location))
            {
                return RejectOperation(tool, name!, SavedFixedValueInvalid);
            }

            parameters.Add(new(shape, value, row.Secret));
        }

        var request = new HttpToolInvocationShape(operation.Method, prepared.BaseUrl, operation.PathTemplate, parameters, body is not null, authHeaderName);

        // O critério do R1 sobre a montagem, com um valor qualquer em cada variável do modelo: a mesma
        // montagem da invocação, como rede de segurança da reconferência acima.
        var probe = new JsonObject();
        foreach (var parameter in parameters.Where(p => p.Shape.Source == HttpToolParameterSource.Model && p.Shape.Location == HttpToolParameterLocation.Path))
        {
            probe[parameter.Shape.Name] = "x";
        }

        if (HttpToolRequestBuilder.Build(request, probe, out var problem) is null)
        {
            return RejectOperation(tool, name!, problem switch
            {
                HttpToolBuildProblem.ReservedHeader => ReservedHeader,
                HttpToolBuildProblem.HeaderValueInvalid or HttpToolBuildProblem.PathValueInvalid => SavedFixedValueInvalid,
                _ => PathInvalid,
            });
        }

        var definition = HttpToolFunctionProjection.Project(new HttpToolOperationShape(
            name!,
            operation.FunctionDescription,
            operation.AskConfirmation,
            [.. parameters.Select(parameter => parameter.Shape)],
            body));

        return new HttpToolCall(
            agentId,
            tool.Id,
            tool.Name,
            prepared.AuthType,
            definition,
            request,
            [.. parameters.Select(parameter => parameter.Shape)],
            operation.TimeoutSeconds ?? tool.DefaultTimeoutSeconds,
            operation.ResponseMaxCharacters ?? tool.ResponseMaxCharacters,
            prepared.Credential,
            prepared.OAuthTarget);
    }

    // O jsonb dos parâmetros: desserializável, enums conhecidos, nomes válidos e sem repetição, e cada variável
    // do path com exatamente um parâmetro de path (e o contrário).
    private static List<HttpToolOperationParameterRow>? ReadParameters(string json, IReadOnlyList<string> variables)
    {
        List<HttpToolOperationParameterRow>? rows;
        try
        {
            rows = JsonSerializer.Deserialize<List<HttpToolOperationParameterRow>>(json);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or ArgumentException)
        {
            return null;
        }

        if (rows is null || rows.Any(row => row is null || row.Name is null ||
                !Enum.IsDefined(row.Location) || !Enum.IsDefined(row.Type) || !Enum.IsDefined(row.Source) ||
                !HttpToolPathGuard.IsValidVariableName(row.Name)))
        {
            return null;
        }

        if (rows.Select(row => row.Name).Distinct(StringComparer.Ordinal).Count() != rows.Count)
        {
            return null;
        }

        var pathNames = rows.Where(row => row.Location == HttpToolParameterLocation.Path).Select(row => row.Name).ToHashSet(StringComparer.Ordinal);
        return pathNames.SetEquals(variables) && pathNames.Count == variables.Count ? rows : null;
    }

    // Header: só 0x20–0x7E (R2). Path e query: sem controle; no path, também não vazio nem segmento-ponto.
    private static bool IsAcceptedFixedValue(string value, HttpToolParameterLocation location) => location switch
    {
        HttpToolParameterLocation.Header => HttpToolHeaderRules.IsHeaderSafeValue(value),
        HttpToolParameterLocation.Path => value.Length > 0 && !HttpToolPathGuard.IsDotSegment(value) && !value.Any(char.IsControl),
        _ => !value.Any(char.IsControl),
    };

    // A regra de SavedOAuthProblem do MCP, mais o resource gravado: o apps/api sempre o grava no tipo OAuth.
    private static bool IsUsableOAuth(HttpTool tool)
    {
        var tokenUrl = McpUrlRules.TrimEdges(tool.OAuthTokenUrl);
        return !string.IsNullOrEmpty(tokenUrl)
            && Uri.TryCreate(tokenUrl, UriKind.Absolute, out var uri)
            && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            && string.IsNullOrEmpty(uri.UserInfo)
            && !tokenUrl.Contains('#')
            && !string.IsNullOrEmpty(tool.OAuthClientId)
            && tool.OAuthClientAuthMethod is { } method && Enum.IsDefined(method)
            && tool.OAuthSendResource is not null;
    }

    private PreparedTool? RejectTool(HttpTool tool, string reason)
    {
        HttpToolLog.SavedConfigurationRejected(logger, tool.Id, reason);
        return null;
    }

    private HttpToolCall? RejectOperation(HttpTool tool, string functionName, string reason)
    {
        HttpToolLog.OperationRejected(logger, tool.Id, functionName, reason);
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

    // A regra do nome da função do apps/api: um nome fora dela faria o provedor recusar a requisição inteira.
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_-]{0,63}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex FunctionNamePattern();
}

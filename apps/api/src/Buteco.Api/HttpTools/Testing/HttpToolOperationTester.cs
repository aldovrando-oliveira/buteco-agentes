using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Connectivity;
using Buteco.Api.HttpTools.Operations;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.OutboundAuth;
using Buteco.HttpToolContract;
using Buteco.OutboundDestinations;

namespace Buteco.Api.HttpTools.Testing;

/// <summary>
/// O "Testar" de uma operação (change testar-operacao, D1–D10): a Ferramenta SALVA (URL base, autenticação,
/// credencial) e o rascunho da operação já validado. Confere os argumentos, monta a requisição, autentica, envia pelo
/// client com a guarda de destino, lê a resposta com o limite no stream e compõe o texto ao modelo pela MESMA lib da
/// execução (R7). Devolve sempre um resultado: a falha da chamada vira o desfecho e o texto fixo, como na execução.
/// </summary>
public sealed class HttpToolOperationTester(
    IHttpClientFactory httpClientFactory,
    IHttpToolCredentialCipher cipher,
    OAuthTokenClient tokenClient,
    TimeProvider timeProvider,
    ILogger<HttpToolOperationTester> logger)
{
    public const string BuildRefusedRule = "a requisição não pôde ser montada com estes argumentos";
    public const string CredentialMissingMessage = "A Ferramenta não tem credencial gravada: informe a credencial na Ferramenta antes de testar. Nenhuma requisição foi feita.";
    public const string CredentialUndecryptableMessage = "A credencial gravada não decifra com a chave atual. Nenhuma requisição foi feita.";
    public const string CredentialInvalidMessage = "A credencial gravada tem caractere não permitido em header. Nenhuma requisição foi feita.";
    public const string SecretUndecryptableMessage = "Um valor secreto gravado da operação não decifra com a chave atual. Nenhuma requisição foi feita.";
    public const string OAuthConfigurationMessage = "A configuração OAuth gravada da Ferramenta não pode ser usada. Nenhuma requisição foi feita.";

    /// <param name="savedParameters">Os parâmetros da operação salva (rascunho sobre ela), para o segredo não reenviado.</param>
    /// <param name="userId">Quem testou (claim <c>sub</c>), para o log.</param>
    public async Task<HttpToolOperationTestResponse> TestAsync(
        HttpTool tool,
        HttpToolOperationDraft draft,
        IReadOnlyList<HttpToolOperationParameter>? savedParameters,
        JsonObject arguments,
        Guid? userId,
        CancellationToken cancellationToken)
    {
        var started = timeProvider.GetTimestamp();
        var definition = HttpToolFunctionProjection.Project(draft.ToShape());
        var timeoutSeconds = draft.TimeoutSeconds ?? tool.DefaultTimeoutSeconds;
        var limit = draft.ResponseMaxCharacters ?? tool.ResponseMaxCharacters;

        // A Ferramenta salva precisa poder ser usada, como a execução reconfere (#345, D5).
        if (SavedToolProblem(tool, out var credential) is { } toolProblem)
        {
            return Finish(tool, draft, userId, started, null, HttpToolOperationTestOutcome.SavedConfigurationInvalid, null, null, null, [], toolProblem);
        }

        // Os valores fixos, os secretos decifrados (o do rascunho, ou o gravado quando o rascunho não o reenvia).
        var parameters = new List<HttpToolInvocationParameter>();
        foreach (var parameter in draft.Parameters)
        {
            string? value = null;
            if (parameter.Source == HttpToolParameterSource.Fixed)
            {
                value = parameter.FixedValue;
                if (parameter.Secret && value is null)
                {
                    var kept = savedParameters is null ? null : HttpToolOperationParameters.KeptEncryptedValue(savedParameters, parameter);
                    try
                    {
                        value = kept is null ? null : cipher.Decrypt(kept);
                    }
                    catch (CryptographicException)
                    {
                        value = null;
                    }

                    if (value is null)
                    {
                        return Finish(tool, draft, userId, started, null, HttpToolOperationTestOutcome.SavedConfigurationInvalid, null, null, null, [], SecretUndecryptableMessage);
                    }
                }
            }

            parameters.Add(new(parameter.ToShape(), value, parameter.Secret));
        }

        var authHeaderName = tool.AuthType == OutboundAuthType.CustomHeader ? tool.AuthHeaderName : null;
        var shape = new HttpToolInvocationShape(draft.Method, tool.BaseUrl, draft.PathTemplate, parameters, draft.Body is not null, authHeaderName);

        // Argumentos: a conferência e o texto da execução (D7). Inválido: nada sai.
        var problems = HttpToolArgumentValidator.Validate(definition.Parameters, [.. parameters.Select(parameter => parameter.Shape)], arguments);
        if (problems.Count > 0)
        {
            return Finish(tool, draft, userId, started, null, HttpToolOperationTestOutcome.InvalidArguments, null, null,
                HttpToolModelText.InvalidArguments(definition.Name, problems), [.. problems.Select(problem => new HttpToolOperationTestProblem(problem.Path, problem.Rule))], null);
        }

        var built = HttpToolRequestBuilder.Build(shape, arguments, out _);
        if (built is null)
        {
            HttpToolArgumentProblem refused = new(HttpToolArgumentValidator.RootPath, BuildRefusedRule);
            return Finish(tool, draft, userId, started, null, HttpToolOperationTestOutcome.InvalidArguments, null, null,
                HttpToolModelText.InvalidArguments(definition.Name, [refused]), [new(refused.Path, refused.Rule)], null);
        }

        var secrets = new List<string>(shape.SecretValues);
        if (!string.IsNullOrEmpty(credential))
        {
            secrets.Add(credential);
        }

        var shown = Shown(built, parameters, tool, authHeaderName, credential);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var sent = Stopwatch.StartNew();
        try
        {
            string? accessToken = null;
            if (tool.AuthType == OutboundAuthType.OAuthClientCredentials)
            {
                // Token novo a cada teste, pelo cliente de token do apps/api, que não tem cache (D8).
                var configuration = new OAuthClientCredentialsConfiguration(
                    tool.BaseUrl,
                    McpUrlRules.TrimEdges(tool.OAuthTokenUrl),
                    tool.OAuthClientId!,
                    tool.OAuthScope,
                    tool.OAuthClientAuthMethod!.Value,
                    tool.OAuthAudience,
                    tool.OAuthSendResource ?? false);
                var token = await tokenClient.RequestAsync(configuration, credential!, HttpToolTokenTester.Caller, linked.Token);
                linked.Token.ThrowIfCancellationRequested();
                if (!token.Succeeded)
                {
                    var blocked = token.FailureReason == OAuthTokenFailureReason.TokenEndpointBlocked;
                    return Finish(tool, draft, userId, started, null,
                        HttpToolOperationTestOutcome.AuthenticationFailed, null, null, HttpToolModelText.AuthenticationFailed, [], null,
                        blocked ? "TokenEndpointBlocked" : token.FailureReason?.ToString());
                }

                accessToken = token.AccessToken;
                secrets.Add(accessToken!);
            }

            using var message = ToMessage(built, tool, credential, authHeaderName, accessToken);
            var client = httpClientFactory.CreateClient(HttpToolOperationTestHttpClient.Name);
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            var status = (int)response.StatusCode;
            var contentType = response.Content.Headers.ContentType;

            // O teste lê sempre, pela mesma janela da execução, com o mesmo teto (D5).
            var body = await HttpToolResponseReader.ReadWindowAsync(response.Content, limit, secrets, linked.Token);
            sent.Stop();
            var apiResponse = ToApiResponse(response, contentType, body, limit, sent.ElapsedMilliseconds);

            if (accessToken is not null && response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Finish(tool, draft, userId, started, status, HttpToolOperationTestOutcome.AuthenticationFailed, shown, apiResponse,
                    HttpToolModelText.AuthenticationFailed, [], null);
            }

            // O texto ao modelo pela MESMA composição da execução (D3).
            var text = HttpToolResponseReader.Compose(status, HttpToolResponseReader.Decide(status, contentType), body, limit);
            return Finish(tool, draft, userId, started, status, ToOutcome(text.Outcome), shown, apiResponse, text.Text, [], null);
        }
        catch (Exception exception) when (!(exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            if (deadline.IsCancellationRequested)
            {
                return Finish(tool, draft, userId, started, null, HttpToolOperationTestOutcome.Timeout, shown, null,
                    HttpToolModelText.Timeout(timeoutSeconds), [], null, "Timeout");
            }

            if (DestinationBlockedException.FindIn(exception) is not null)
            {
                // A guarda recusou antes de conectar: nada foi enviado.
                return Finish(tool, draft, userId, started, null, HttpToolOperationTestOutcome.DestinationBlocked, null, null,
                    HttpToolModelText.DestinationBlocked, [], null);
            }

            var category = exception is HttpRequestException http ? http.HttpRequestError.ToString() : exception.GetType().Name;
            return Finish(tool, draft, userId, started, null, HttpToolOperationTestOutcome.NetworkFailure, shown, null,
                HttpToolModelText.NetworkFailure, [], null, category);
        }
    }

    private string? SavedToolProblem(HttpTool tool, out string? credential)
    {
        credential = null;
        if (tool.AuthType == OutboundAuthType.None)
        {
            return null;
        }

        if (tool.AuthType == OutboundAuthType.OAuthClientCredentials &&
            OAuthClientCredentialsRules.SavedConfigurationProblem(tool.OAuthTokenUrl, tool.OAuthClientId, tool.OAuthClientAuthMethod) is not null)
        {
            return OAuthConfigurationMessage;
        }

        if (string.IsNullOrEmpty(tool.EncryptedCredential))
        {
            return CredentialMissingMessage;
        }

        try
        {
            credential = cipher.Decrypt(tool.EncryptedCredential);
        }
        catch (CryptographicException)
        {
            return CredentialUndecryptableMessage;
        }

        return tool.AuthType is OutboundAuthType.BearerToken or OutboundAuthType.CustomHeader && !HttpToolHeaderRules.IsHeaderSafeValue(credential)
            ? CredentialInvalidMessage
            : null;
    }

    // A autenticação como a execução aplica (#345, D7): Bearer, o header customizado, ou o Bearer do access token.
    private static HttpRequestMessage ToMessage(HttpToolBuiltRequest built, HttpTool tool, string? credential, string? authHeaderName, string? accessToken)
    {
        var message = new HttpRequestMessage(new HttpMethod(built.Method), built.Uri);
        foreach (var (name, value) in built.Headers)
        {
            message.Headers.TryAddWithoutValidation(name, value);
        }

        switch (tool.AuthType)
        {
            case OutboundAuthType.BearerToken:
                message.Headers.TryAddWithoutValidation("Authorization", "Bearer " + credential);
                break;
            case OutboundAuthType.CustomHeader:
                message.Headers.TryAddWithoutValidation(authHeaderName!, credential);
                break;
            case OutboundAuthType.OAuthClientCredentials:
                message.Headers.TryAddWithoutValidation("Authorization", "Bearer " + accessToken);
                break;
        }

        if (built.Body is { } body)
        {
            message.Content = new ByteArrayContent(body);
            message.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(HttpToolBuiltRequest.BodyContentType);
        }

        return message;
    }

    // A requisição enviada como o operador a vê (D4): o mesmo método, URL, headers e body, com a credencial, o token e
    // os valores fixos secretos trocados pela máscara da prévia.
    private static HttpToolOperationTestSentRequest Shown(HttpToolBuiltRequest built, IReadOnlyList<HttpToolInvocationParameter> parameters, HttpTool tool, string? authHeaderName, string? credential)
    {
        const string mask = HttpToolOperationPreview.SecretMask;
        // O valor da autenticação mostrado: nunca a credencial nem o access token (V7).
        _ = credential;
        var authShown = mask;
        var url = built.Uri.OriginalString;
        var secretHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in parameters.Where(parameter => parameter.Secret && !string.IsNullOrEmpty(parameter.FixedValue)))
        {
            if (parameter.Shape.Location == HttpToolParameterLocation.Header)
            {
                secretHeaders.Add(parameter.Shape.Name);
            }
            else
            {
                url = url.Replace(Uri.EscapeDataString(parameter.FixedValue!), mask, StringComparison.Ordinal)
                    .Replace(parameter.FixedValue!, mask, StringComparison.Ordinal);
            }
        }

        var headers = built.Headers
            .Select(header => new HttpToolOperationTestHeader(header.Key, secretHeaders.Contains(header.Key) ? mask : header.Value))
            .ToList();
        switch (tool.AuthType)
        {
            case OutboundAuthType.BearerToken or OutboundAuthType.OAuthClientCredentials:
                headers.Add(new("Authorization", "Bearer " + authShown));
                break;
            case OutboundAuthType.CustomHeader:
                headers.Add(new(authHeaderName!, authShown));
                break;
        }

        if (built.Body is not null)
        {
            headers.Add(new("Content-Type", HttpToolBuiltRequest.BodyContentType));
        }

        return new(built.Method, url, headers, built.Body is null ? null : Encoding.UTF8.GetString(built.Body));
    }

    private static HttpToolOperationTestApiResponse ToApiResponse(HttpResponseMessage response, MediaTypeHeaderValue? contentType, HttpToolBodyWindow body, int limit, long durationMs)
    {
        var length = response.Content.Headers.ContentLength;
        if (body.IsBinary)
        {
            return new((int)response.StatusCode, durationMs, contentType?.ToString(), length ?? body.BytesRead, length is null && !body.Complete, null, false, true);
        }

        var (text, truncated) = HttpToolResponseReader.CutToLimit(body, limit);
        return new((int)response.StatusCode, durationMs, contentType?.ToString(), length ?? body.BytesRead, length is null && !body.Complete,
            text.Length == 0 ? null : text, truncated, false);
    }

    private static HttpToolOperationTestOutcome ToOutcome(HttpToolResponseOutcome outcome) => outcome switch
    {
        HttpToolResponseOutcome.Delivered => HttpToolOperationTestOutcome.Delivered,
        HttpToolResponseOutcome.DeliveredTruncated => HttpToolOperationTestOutcome.DeliveredTruncated,
        HttpToolResponseOutcome.NotJson => HttpToolOperationTestOutcome.NotJson,
        HttpToolResponseOutcome.Redirect => HttpToolOperationTestOutcome.Redirect,
        _ => HttpToolOperationTestOutcome.ServerError,
    };

    private HttpToolOperationTestResponse Finish(
        HttpTool tool,
        HttpToolOperationDraft draft,
        Guid? userId,
        long started,
        int? status,
        HttpToolOperationTestOutcome outcome,
        HttpToolOperationTestSentRequest? request,
        HttpToolOperationTestApiResponse? response,
        string? modelText,
        IReadOnlyList<HttpToolOperationTestProblem> problems,
        string? message,
        string? networkCategory = null)
    {
        var level = outcome is HttpToolOperationTestOutcome.Delivered or HttpToolOperationTestOutcome.DeliveredTruncated ? LogLevel.Information : LogLevel.Warning;
        HttpToolOperationTestLog.Tested(
            logger,
            level,
            userId,
            draft.FunctionName,
            tool.Id,
            tool.Name,
            draft.Method,
            status,
            (long)timeProvider.GetElapsedTime(started).TotalMilliseconds,
            outcome.ToString(),
            networkCategory);
        return new(outcome, request, response, modelText, problems, message);
    }
}

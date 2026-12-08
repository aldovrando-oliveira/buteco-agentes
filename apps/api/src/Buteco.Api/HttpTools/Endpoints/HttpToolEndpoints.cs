using Buteco.Api.HttpTools.Commands.ActivateHttpTool;
using Buteco.Api.HttpTools.Commands.CreateHttpTool;
using Buteco.Api.HttpTools.Commands.DeactivateHttpTool;
using Buteco.Api.HttpTools.Commands.UpdateHttpTool;
using Buteco.Api.HttpTools.Connectivity;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Queries.GetHttpToolById;
using Buteco.Api.HttpTools.Queries.ListHttpTools;
using Buteco.Api.HttpTools.Requests;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.Infrastructure;
using Buteco.Api.OutboundAuth;
using Buteco.Api.Users;
using Buteco.OutboundDestinations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Endpoints;

/// <summary>
/// O catálogo de Ferramentas (change catalogo-de-ferramentas; spec http-tool-catalog). Os papéis por
/// rota estão na <c>RoleRoutes</c> (D2). O destino (URL base e URL de token) é decisão do Admin pelo
/// papel gravado, relido do banco nesta requisição (D3; V2 da #340, advisory GHSA-3j3v-pm5v-5jqv):
/// por isso o cadastro e o teste de token não salvo conferem o papel gravado além da tabela, e a
/// edição recusa a troca de destino de quem não é Admin. Sem DELETE: a Ferramenta só se desativa (D6).
/// </summary>
public static class HttpToolEndpoints
{
    public static IEndpointRouteBuilder MapHttpToolEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/http-tools");

        group.MapPost("/", CreateAsync);
        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", GetByIdAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPost("/{id:guid}/activate", ActivateAsync);
        group.MapPost("/{id:guid}/deactivate", DeactivateAsync);
        group.MapPost("/token-test", TestUnsavedTokenAsync);
        group.MapPost("/{id:guid}/token-test", TestSavedTokenAsync);

        return app;
    }

    private static async Task<IResult> CreateAsync(
        CreateHttpToolRequest request,
        HttpContext httpContext,
        AppDbContext dbContext,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        if (await CurrentUser.FindAdminAsync(httpContext.User, dbContext, cancellationToken) is null)
        {
            return Forbidden(HttpToolRules.CreateForbiddenTitle);
        }

        var baseUrl = McpUrlRules.TrimEdges(request.BaseUrl);
        var errors = new Dictionary<string, string[]>();
        HttpToolRules.ValidateName(request.Name, errors);
        HttpToolRules.ValidateBaseUrl(baseUrl, errors);
        ValidateAuthentication(request.AuthType, request.AuthHeaderName, request.Credential, OAuthInputOf(request.OAuthTokenUrl, request.OAuthClientId, request.OAuthScope, request.OAuthClientAuthMethod, request.OAuthAudience, request.OAuthSendResource), errors, out var authType, out var oauth);
        var timeout = HttpToolRules.ReadLimit(request.DefaultTimeoutSeconds, HttpToolRules.TimeoutMinSeconds, HttpToolRules.TimeoutMaxSeconds, "defaultTimeoutSeconds", HttpToolRules.TimeoutOutOfRangeMessage, errors) ?? HttpTool.DefaultTimeoutSecondsDefault;
        var responseMax = HttpToolRules.ReadLimit(request.ResponseMaxCharacters, HttpToolRules.ResponseMinCharacters, HttpToolRules.ResponseMaxCharacters, "responseMaxCharacters", HttpToolRules.ResponseOutOfRangeMessage, errors) ?? HttpTool.ResponseMaxCharactersDefault;

        if (errors.Count == 0 && authType != OutboundAuthType.None && string.IsNullOrWhiteSpace(request.Credential))
        {
            errors["credential"] = [MissingCredentialMessage(authType)];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var command = new CreateHttpToolCommand(request.Name!, request.Description ?? string.Empty, baseUrl, authType, request.Credential, request.AuthHeaderName, oauth, timeout, responseMax);
        var created = await mediator.Send(command, cancellationToken);

        return TypedResults.Created($"/http-tools/{created.Id}", created);
    }

    private static async Task<Ok<IReadOnlyList<HttpToolResponse>>> ListAsync(IMediator mediator, CancellationToken cancellationToken) =>
        TypedResults.Ok(await mediator.Send(new ListHttpToolsQuery(), cancellationToken));

    private static async Task<Results<Ok<HttpToolResponse>, NotFound>> GetByIdAsync(Guid id, IMediator mediator, CancellationToken cancellationToken) =>
        await mediator.Send(new GetHttpToolByIdQuery(id), cancellationToken) is { } tool
            ? TypedResults.Ok(tool)
            : TypedResults.NotFound();

    // Ordem (D3): forma (400) → existência (404) → destino (403) → credencial (400). Nada é gravado
    // em nenhuma das recusas.
    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateHttpToolRequest request,
        HttpContext httpContext,
        AppDbContext dbContext,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var baseUrl = McpUrlRules.TrimEdges(request.BaseUrl);
        var errors = new Dictionary<string, string[]>();
        HttpToolRules.ValidateName(request.Name, errors);
        HttpToolRules.ValidateBaseUrl(baseUrl, errors);
        ValidateAuthentication(request.AuthType, request.AuthHeaderName, request.Credential, OAuthInputOf(request.OAuthTokenUrl, request.OAuthClientId, request.OAuthScope, request.OAuthClientAuthMethod, request.OAuthAudience, request.OAuthSendResource), errors, out var authType, out var oauth);
        var timeout = HttpToolRules.ReadLimit(request.DefaultTimeoutSeconds, HttpToolRules.TimeoutMinSeconds, HttpToolRules.TimeoutMaxSeconds, "defaultTimeoutSeconds", HttpToolRules.TimeoutOutOfRangeMessage, errors);
        var responseMax = HttpToolRules.ReadLimit(request.ResponseMaxCharacters, HttpToolRules.ResponseMinCharacters, HttpToolRules.ResponseMaxCharacters, "responseMaxCharacters", HttpToolRules.ResponseOutOfRangeMessage, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var admin = await CurrentUser.FindAdminAsync(httpContext.User, dbContext, cancellationToken);
        var (policy, actorUserId) = await UrlChangeCredentialPolicyResolver.ResolveAsync(authType, request.Credential, httpContext.User, dbContext, cancellationToken);

        // Limite ausente (null): mantém o gravado.
        var command = new UpdateHttpToolCommand(
            id,
            request.Name!,
            request.Description ?? string.Empty,
            baseUrl,
            authType,
            request.Credential,
            request.AuthHeaderName,
            oauth,
            timeout,
            responseMax,
            CallerIsAdmin: admin is not null,
            policy,
            actorUserId,
            AdminUserId: admin?.Id);
        var result = await mediator.Send(command, cancellationToken);

        return result.Outcome switch
        {
            UpdateHttpToolOutcome.NotFound => TypedResults.NotFound(),
            UpdateHttpToolOutcome.DestinationChangeForbidden => Forbidden(HttpToolRules.DestinationChangeForbiddenTitle),
            UpdateHttpToolOutcome.CredentialMissing => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["credential"] = [result.CredentialClearReason == CredentialClearReason.UrlChanged
                    ? (authType == OutboundAuthType.OAuthClientCredentials ? HttpToolRules.SecretKeptElsewhereMessage : HttpToolRules.BaseUrlChangedCredentialMessage)
                    : MissingCredentialMessage(authType)],
            }),
            _ => TypedResults.Ok(result.Tool!),
        };
    }

    private static async Task<Results<Ok<HttpToolResponse>, NotFound>> ActivateAsync(Guid id, IMediator mediator, CancellationToken cancellationToken) =>
        await mediator.Send(new ActivateHttpToolCommand(id), cancellationToken) is { } tool ? TypedResults.Ok(tool) : TypedResults.NotFound();

    private static async Task<Results<Ok<HttpToolResponse>, NotFound>> DeactivateAsync(Guid id, IMediator mediator, CancellationToken cancellationToken) =>
        await mediator.Send(new DeactivateHttpToolCommand(id), cancellationToken) is { } tool ? TypedResults.Ok(tool) : TypedResults.NotFound();

    // Só o Admin pelo papel gravado (D3): o pedido sai para a URL de token escolhida no corpo.
    private static async Task<IResult> TestUnsavedTokenAsync(
        TestHttpToolTokenRequest request,
        HttpContext httpContext,
        AppDbContext dbContext,
        HttpToolTokenTester tester,
        CancellationToken cancellationToken)
    {
        if (await CurrentUser.FindAdminAsync(httpContext.User, dbContext, cancellationToken) is null)
        {
            return Forbidden(HttpToolRules.UnsavedTokenTestForbiddenTitle);
        }

        var baseUrl = McpUrlRules.TrimEdges(request.BaseUrl);
        var errors = new Dictionary<string, string[]>();
        HttpToolRules.ValidateBaseUrl(baseUrl, errors);
        ValidateAuthentication(request.AuthType, null, request.Credential, OAuthInputOf(request.OAuthTokenUrl, request.OAuthClientId, request.OAuthScope, request.OAuthClientAuthMethod, request.OAuthAudience, request.OAuthSendResource), errors, out var authType, out var oauth);
        if (!errors.ContainsKey("authType") && authType != OutboundAuthType.OAuthClientCredentials)
        {
            errors["authType"] = [HttpToolRules.TokenTestOnlyOAuthMessage];
        }
        else if (authType == OutboundAuthType.OAuthClientCredentials && string.IsNullOrWhiteSpace(request.Credential) && !errors.ContainsKey("credential"))
        {
            errors["credential"] = [OAuthClientCredentialsRules.SecretMissingMessage];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok(await tester.TestAsync(baseUrl, oauth!, request.Credential!, cancellationToken));
    }

    private static async Task<IResult> TestSavedTokenAsync(
        Guid id,
        AppDbContext dbContext,
        HttpToolTokenTester tester,
        CancellationToken cancellationToken)
    {
        var tool = await dbContext.HttpTools.AsNoTracking().FirstOrDefaultAsync(tool => tool.Id == id, cancellationToken);
        if (tool is null)
        {
            return TypedResults.NotFound();
        }

        if (tool.AuthType != OutboundAuthType.OAuthClientCredentials)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["authType"] = [HttpToolRules.TokenTestOnlyOAuthMessage] });
        }

        return TypedResults.Ok(await tester.TestAsync(tool, cancellationToken));
    }

    // As regras de OutboundAuth/ com os dois parâmetros da Ferramenta: resource desligado por padrão
    // (#340) e o prefixo Mcp- aceito no nome do header (D7).
    private static void ValidateAuthentication(string? authTypeRaw, string? authHeaderName, string? credential, OAuthInput oauthInput, Dictionary<string, string[]> errors, out OutboundAuthType authType, out OAuthClientCredentialsSettings? oauth) =>
        OutboundAuthValidation.Validate(authTypeRaw, authHeaderName, credential, oauthInput, errors, defaultSendResource: false, out authType, out oauth, reserveMcpPrefix: false);

    private static OAuthInput OAuthInputOf(string? tokenUrl, string? clientId, string? scope, string? method, string? audience, System.Text.Json.JsonElement? sendResource) =>
        new(tokenUrl, clientId, scope, method, audience, sendResource);

    private static string MissingCredentialMessage(OutboundAuthType authType) =>
        authType == OutboundAuthType.OAuthClientCredentials ? OAuthClientCredentialsRules.SecretMissingMessage : HttpToolRules.CredentialMissingMessage;

    private static IResult Forbidden(string title) =>
        TypedResults.Problem(title: title, statusCode: StatusCodes.Status403Forbidden);
}

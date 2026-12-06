using Buteco.OutboundDestinations;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Commands.ActivateMcpServer;
using Buteco.Api.McpServers.Commands.CreateMcpServer;
using Buteco.Api.McpServers.Commands.DeactivateMcpServer;
using Buteco.Api.McpServers.Commands.TestSavedMcpServerConnection;
using Buteco.Api.McpServers.Commands.TestUnsavedMcpServerConnection;
using Buteco.Api.McpServers.Commands.UpdateMcpServer;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.Queries.GetMcpServerById;
using Buteco.Api.McpServers.Queries.ListMcpServers;
using Buteco.Api.McpServers.Queries.ListMcpServerTools;
using Buteco.Api.McpServers.Requests;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.OutboundAuth;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Buteco.Api.McpServers.Endpoints;

public static class McpServerEndpoints
{
    public static IEndpointRouteBuilder MapMcpServerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/mcp-servers");

        group.MapPost("/", CreateMcpServerAsync);
        group.MapGet("/", ListMcpServersAsync);
        group.MapGet("/{id:guid}", GetMcpServerByIdAsync);
        group.MapGet("/{id:guid}/tools", ListMcpServerToolsAsync);
        group.MapPut("/{id:guid}", UpdateMcpServerAsync);
        group.MapPost("/{id:guid}/activate", ActivateMcpServerAsync);
        group.MapPost("/{id:guid}/deactivate", DeactivateMcpServerAsync);
        group.MapPost("/test", TestUnsavedMcpServerConnectionAsync);
        group.MapPost("/{id:guid}/test", TestSavedMcpServerConnectionAsync);

        return app;
    }

    private static async Task<Results<Created<McpServerResponse>, ValidationProblem>> CreateMcpServerAsync(
        CreateMcpServerRequest request,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        // A Url é aparada antes da validação e gravada aparada (change
        // mcp-destino-das-requisicoes, D15): o formato vale sobre o valor que a conexão usa.
        var url = McpUrlRules.TrimEdges(request.Url);
        var oauthInput = new OAuthInput(request.OAuthTokenUrl, request.OAuthClientId, request.OAuthScope, request.OAuthClientAuthMethod, request.OAuthAudience, request.OAuthSendResource);
        var shapeErrors = ValidateShape(request.Name, url, request.AuthType, request.AuthHeaderName, request.Credential, oauthInput, out var authType, out var oauth);
        if (shapeErrors is not null)
        {
            return TypedResults.ValidationProblem(shapeErrors);
        }

        if (authType != OutboundAuthType.None && string.IsNullOrWhiteSpace(request.Credential))
        {
            return TypedResults.ValidationProblem(BuildMissingCredentialErrors(authType));
        }

        var command = new CreateMcpServerCommand(request.Name!, request.Description ?? string.Empty, url, authType, request.Credential, request.AuthHeaderName, oauth);
        var result = await mediator.Send(command, cancellationToken);

        return TypedResults.Created($"/mcp-servers/{result.Id}", result);
    }

    private static async Task<Ok<IReadOnlyList<McpServerResponse>>> ListMcpServersAsync(
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var mcpServers = await mediator.Send(new ListMcpServersQuery(), cancellationToken);

        return TypedResults.Ok(mcpServers);
    }

    private static async Task<Results<Ok<McpServerResponse>, NotFound>> GetMcpServerByIdAsync(
        Guid id,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var mcpServer = await mediator.Send(new GetMcpServerByIdQuery(id), cancellationToken);

        return mcpServer is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(mcpServer);
    }

    private static async Task<Results<Ok<McpServerToolsResponse>, NotFound>> ListMcpServerToolsAsync(
        Guid id,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ListMcpServerToolsQuery(id), cancellationToken);

        return result.Found
            ? TypedResults.Ok(result.Result!)
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<McpServerResponse>, NotFound, ValidationProblem>> UpdateMcpServerAsync(
        Guid id,
        UpdateMcpServerRequest request,
        HttpContext httpContext,
        AppDbContext dbContext,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        // A Url é aparada antes da validação e gravada aparada (change
        // mcp-destino-das-requisicoes, D15): o formato vale sobre o valor que a conexão usa.
        var url = McpUrlRules.TrimEdges(request.Url);
        var oauthInput = new OAuthInput(request.OAuthTokenUrl, request.OAuthClientId, request.OAuthScope, request.OAuthClientAuthMethod, request.OAuthAudience, request.OAuthSendResource);
        var shapeErrors = ValidateShape(request.Name, url, request.AuthType, request.AuthHeaderName, request.Credential, oauthInput, out var authType, out var oauth);
        if (shapeErrors is not null)
        {
            return TypedResults.ValidationProblem(shapeErrors);
        }

        // A política do Admin pelo papel gravado (#324): UrlChangeCredentialPolicyResolver.
        var (policy, actorUserId) = await UrlChangeCredentialPolicyResolver.ResolveAsync(authType, request.Credential, httpContext.User, dbContext, cancellationToken);

        // No tipo OAuth, a mesma política vale para a Url do servidor, a URL de token e o client id
        // (change mcp-autenticacao-oauth-client-credentials, D-1): nenhuma decisão a mais aqui.
        var command = new UpdateMcpServerCommand(id, request.Name!, request.Description ?? string.Empty, url, authType, request.Credential, request.AuthHeaderName, policy, actorUserId, oauth);
        var result = await mediator.Send(command, cancellationToken);

        if (!result.Found)
        {
            return TypedResults.NotFound();
        }

        if (result.MissingCredential)
        {
            return TypedResults.ValidationProblem(
                result.MissingCredentialReason == MissingCredentialReason.UrlChanged
                    ? BuildUrlChangedCredentialErrors(authType)
                    : BuildMissingCredentialErrors(authType));
        }

        return TypedResults.Ok(result.McpServer!);
    }

    private static async Task<Results<Ok<McpServerResponse>, NotFound>> ActivateMcpServerAsync(
        Guid id,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new ActivateMcpServerCommand(id), cancellationToken);

        return response is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<McpServerResponse>, NotFound>> DeactivateMcpServerAsync(
        Guid id,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new DeactivateMcpServerCommand(id), cancellationToken);

        return response is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<McpConnectionTestResult>, ValidationProblem>> TestUnsavedMcpServerConnectionAsync(
        TestMcpServerConfigRequest request,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var url = McpUrlRules.TrimEdges(request.Url);
        var oauthInput = new OAuthInput(request.OAuthTokenUrl, request.OAuthClientId, request.OAuthScope, request.OAuthClientAuthMethod, request.OAuthAudience, request.OAuthSendResource);
        var shapeErrors = ValidateTestShape(url, request.AuthType, request.AuthHeaderName, request.Credential, oauthInput, out var authType, out var oauth);
        if (shapeErrors is not null)
        {
            return TypedResults.ValidationProblem(shapeErrors);
        }

        var command = new TestUnsavedMcpServerConnectionCommand(url, authType, request.Credential, request.AuthHeaderName, oauth);
        var result = await mediator.Send(command, cancellationToken);

        return TypedResults.Ok(result);
    }

    private static async Task<Results<Ok<McpConnectionTestResult>, NotFound>> TestSavedMcpServerConnectionAsync(
        Guid id,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new TestSavedMcpServerConnectionCommand(id), cancellationToken);

        return result.Found
            ? TypedResults.Ok(result.Result!)
            : TypedResults.NotFound();
    }

    // Teste de configuração não salva: além do que o cadastro valida, com
    // CustomHeader a credencial é OBRIGATÓRIA aqui (D3 da change
    // mcp-autenticacao-header-customizado). Sem ela o header sairia vazio, e um
    // "credencial rejeitada" seria verdade sobre um teste que não testou nada. O
    // BearerToken não muda: exigir credencial nele é contrato de tipo existente.
    // Tudo isso responde 400 ANTES de qualquer conexão — um nome que o .NET
    // recusa, se chegasse ao SDK, viraria exceção com o segredo na mensagem (V3).
    private static Dictionary<string, string[]>? ValidateTestShape(string? url, string? authTypeRaw, string? authHeaderName, string? credential, OAuthInput oauthInput, out OutboundAuthType authType, out OAuthClientCredentialsSettings? oauth)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(url))
        {
            errors["url"] = ["A URL do servidor MCP é obrigatória."];
        }
        else if (!McpUrlRules.IsAccepted(url))
        {
            // Formato da URL (#317; change mcp-destino-das-requisicoes, D1): 400 antes de
            // qualquer conexão, no cadastro, na atualização e no teste não salvo.
            errors["url"] = [McpUrlRules.InvalidUrlMessage];
        }

        // O padrão do envio do resource no MCP é true (change autenticacao-de-saida-compartilhada, D3).
        OutboundAuthValidation.Validate(authTypeRaw, authHeaderName, credential, oauthInput, errors, defaultSendResource: true, out authType, out oauth);

        if (authType == OutboundAuthType.CustomHeader && string.IsNullOrWhiteSpace(credential) && !errors.ContainsKey("credential"))
        {
            errors["credential"] = ["A credencial é obrigatória para testar o tipo de autenticação CustomHeader."];
        }

        // O teste não salvo do tipo OAuth exige o secret (D7): sem ele não há pedido de token.
        if (authType == OutboundAuthType.OAuthClientCredentials && string.IsNullOrWhiteSpace(credential) && !errors.ContainsKey("credential"))
        {
            errors["credential"] = [OAuthClientCredentialsRules.SecretMissingMessage];
        }

        return errors.Count > 0 ? errors : null;
    }

    private static Dictionary<string, string[]>? ValidateShape(string? name, string? url, string? authTypeRaw, string? authHeaderName, string? credential, OAuthInput oauthInput, out OutboundAuthType authType, out OAuthClientCredentialsSettings? oauth)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["O nome do servidor MCP é obrigatório."];
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            errors["url"] = ["A URL do servidor MCP é obrigatória."];
        }
        else if (!McpUrlRules.IsAccepted(url))
        {
            // Formato da URL (#317; change mcp-destino-das-requisicoes, D1): 400 antes de
            // qualquer conexão, no cadastro, na atualização e no teste não salvo.
            errors["url"] = [McpUrlRules.InvalidUrlMessage];
        }

        // O padrão do envio do resource no MCP é true (change autenticacao-de-saida-compartilhada, D3).
        OutboundAuthValidation.Validate(authTypeRaw, authHeaderName, credential, oauthInput, errors, defaultSendResource: true, out authType, out oauth);

        return errors.Count > 0 ? errors : null;
    }

    private static Dictionary<string, string[]> BuildMissingCredentialErrors(OutboundAuthType authType) =>
        new()
        {
            ["credential"] = [authType == OutboundAuthType.OAuthClientCredentials
                ? OAuthClientCredentialsRules.SecretMissingMessage
                : "A credencial é obrigatória para o tipo de autenticação informado."],
        };

    // Tipo mantido e URL mudada sem credencial nova (change mcp-edicao-servidor-url,
    // D6). A tela de edição mostra um aviso equivalente antes do envio; esta é a
    // mensagem da API, a autoridade.
    private static Dictionary<string, string[]> BuildUrlChangedCredentialErrors(OutboundAuthType authType) =>
        new()
        {
            ["credential"] = [authType == OutboundAuthType.OAuthClientCredentials
                ? OAuthClientCredentialsRules.SecretKeptElsewhereMessage
                : "A Url do servidor MCP mudou. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url."],
        };

}

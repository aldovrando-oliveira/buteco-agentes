using Buteco.Api.HttpTools.Commands;
using Buteco.Api.HttpTools.Commands.CreateHttpToolOperation;
using Buteco.Api.HttpTools.Commands.DeleteHttpToolOperation;
using Buteco.Api.HttpTools.Commands.UpdateHttpToolOperation;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Operations;
using Buteco.Api.HttpTools.Queries.GetHttpToolOperationById;
using Buteco.Api.HttpTools.Queries.ListHttpToolOperations;
using Buteco.Api.HttpTools.Requests;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Endpoints;

/// <summary>
/// As operações de uma Ferramenta (change operacoes-de-ferramenta; spec http-tool-operation-catalog). Os papéis
/// estão na <c>RoleRoutes</c> (D2): o Operador cria, edita e exclui dentro de uma Ferramenta que o Admin
/// aprovou, e o path relativo (D3) é o que o mantém no host aprovado (V2 da #340). Por isso nenhuma rota daqui
/// relê o papel gravado. Ferramenta inativa continua aceitando todas as rotas.
/// Ordem: Ferramenta (404) → forma (400) → operação (404) → valor secreto a manter (400) → índices (409).
/// </summary>
public static class HttpToolOperationEndpoints
{
    public static IEndpointRouteBuilder MapHttpToolOperationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/http-tools/{id:guid}/operations");

        group.MapGet("/", ListAsync);
        group.MapGet("/{operationId:guid}", GetByIdAsync);
        group.MapGet("/{operationId:guid}/preview", PreviewSavedAsync);
        group.MapPost("/", CreateAsync);
        group.MapPut("/{operationId:guid}", UpdateAsync);
        group.MapDelete("/{operationId:guid}", DeleteAsync);
        group.MapPost("/preview", PreviewDraftAsync);

        return app;
    }

    private static async Task<Results<Ok<IReadOnlyList<HttpToolOperationResponse>>, NotFound>> ListAsync(Guid id, AppDbContext dbContext, IMediator mediator, CancellationToken cancellationToken) =>
        await FindToolAsync(dbContext, id, cancellationToken) is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(await mediator.Send(new ListHttpToolOperationsQuery(id), cancellationToken));

    private static async Task<Results<Ok<HttpToolOperationResponse>, NotFound>> GetByIdAsync(Guid id, Guid operationId, IMediator mediator, CancellationToken cancellationToken) =>
        await mediator.Send(new GetHttpToolOperationByIdQuery(id, operationId), cancellationToken) is { } operation
            ? TypedResults.Ok(operation)
            : TypedResults.NotFound();

    private static async Task<IResult> CreateAsync(Guid id, HttpToolOperationRequest request, AppDbContext dbContext, IMediator mediator, CancellationToken cancellationToken)
    {
        if (await FindToolAsync(dbContext, id, cancellationToken) is not { } tool)
        {
            return TypedResults.NotFound();
        }

        var errors = new Dictionary<string, string[]>();
        if (HttpToolOperationRules.Validate(request, tool, allowSecretWithoutValue: false, errors) is not { } draft)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var result = await mediator.Send(new CreateHttpToolOperationCommand(id, draft), cancellationToken);
        return result.Outcome == HttpToolOperationWriteOutcome.Written
            ? TypedResults.Created($"/http-tools/{id}/operations/{result.Operation!.Id}", result.Operation)
            : WriteFailure(result);
    }

    private static async Task<IResult> UpdateAsync(Guid id, Guid operationId, HttpToolOperationRequest request, AppDbContext dbContext, IMediator mediator, CancellationToken cancellationToken)
    {
        if (await FindToolAsync(dbContext, id, cancellationToken) is not { } tool)
        {
            return TypedResults.NotFound();
        }

        var errors = new Dictionary<string, string[]>();
        if (HttpToolOperationRules.Validate(request, tool, allowSecretWithoutValue: true, errors) is not { } draft)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var result = await mediator.Send(new UpdateHttpToolOperationCommand(id, operationId, draft), cancellationToken);
        return result.Outcome == HttpToolOperationWriteOutcome.Written ? TypedResults.Ok(result.Operation) : WriteFailure(result);
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(Guid id, Guid operationId, IMediator mediator, CancellationToken cancellationToken) =>
        await mediator.Send(new DeleteHttpToolOperationCommand(id, operationId), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static async Task<IResult> PreviewSavedAsync(Guid id, Guid operationId, AppDbContext dbContext, CancellationToken cancellationToken)
    {
        if (await FindToolAsync(dbContext, id, cancellationToken) is not { } tool)
        {
            return TypedResults.NotFound();
        }

        var operation = await dbContext.HttpToolOperations.AsNoTracking().FirstOrDefaultAsync(
            operation => operation.Id == operationId && operation.HttpToolId == id,
            cancellationToken);
        return operation is null ? TypedResults.NotFound() : TypedResults.Ok(HttpToolOperationPreview.ForSaved(tool, operation));
    }

    // A prévia do rascunho: a mesma validação do cadastro, sem conferir os índices e sem gravar. O secreto
    // sem valor é aceito (o editor de uma operação salva não tem o valor) e sai mascarado como os outros.
    private static async Task<IResult> PreviewDraftAsync(Guid id, HttpToolOperationRequest request, AppDbContext dbContext, CancellationToken cancellationToken)
    {
        if (await FindToolAsync(dbContext, id, cancellationToken) is not { } tool)
        {
            return TypedResults.NotFound();
        }

        var errors = new Dictionary<string, string[]>();
        return HttpToolOperationRules.Validate(request, tool, allowSecretWithoutValue: true, errors) is { } draft
            ? TypedResults.Ok(HttpToolOperationPreview.ForDraft(tool, draft))
            : TypedResults.ValidationProblem(errors);
    }

    private static Task<HttpTool?> FindToolAsync(AppDbContext dbContext, Guid id, CancellationToken cancellationToken) =>
        dbContext.HttpTools.AsNoTracking().FirstOrDefaultAsync(tool => tool.Id == id, cancellationToken);

    private static IResult WriteFailure(HttpToolOperationWriteResult result) => result.Outcome switch
    {
        HttpToolOperationWriteOutcome.NotFound => TypedResults.NotFound(),
        HttpToolOperationWriteOutcome.Conflict => TypedResults.Problem(title: result.ConflictTitle, statusCode: StatusCodes.Status409Conflict),
        HttpToolOperationWriteOutcome.SecretMissing => TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            [result.Field!] = [HttpToolOperationRules.SecretValueMissingMessage],
        }),
        HttpToolOperationWriteOutcome.FunctionNameCollision => TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["functionName"] = [result.CollisionMessage!],
        }),
        _ => throw new InvalidOperationException($"Resultado inesperado da escrita da operação: {result.Outcome}."),
    };
}

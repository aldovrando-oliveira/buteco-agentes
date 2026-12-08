using Buteco.Api.AgentHttpToolBindings.Commands.ReplaceAgentHttpTools;
using Buteco.Api.AgentHttpToolBindings.Requests;
using Buteco.Api.Agents.Responses;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Buteco.Api.AgentHttpToolBindings.Endpoints;

public static class AgentHttpToolBindingEndpoints
{
    public static IEndpointRouteBuilder MapAgentHttpToolBindingEndpoints(this IEndpointRouteBuilder app)
    {
        // Sem rota inversa "agentes que usam esta Ferramenta": a #347 deriva de GET /agents (httpTools[].id), como o
        // McpServerAgentsCard faz para MCP (change vinculo-agente-operacao, Non-Goals).
        app.MapPut("/agents/{id:guid}/http-tools", ReplaceAgentHttpToolsAsync);

        return app;
    }

    private static async Task<Results<Ok<AgentResponse>, NotFound, ValidationProblem>> ReplaceAgentHttpToolsAsync(
        Guid id,
        ReplaceAgentHttpToolsRequest request,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        if (request.OperationIds is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["operationIds"] = ["O conjunto de operações vinculadas é obrigatório (envie uma lista vazia para remover todos os vínculos)."],
            });
        }

        var result = await mediator.Send(new ReplaceAgentHttpToolsCommand(id, request.OperationIds), cancellationToken);

        if (!result.AgentFound)
        {
            return TypedResults.NotFound();
        }

        if (result.InvalidOperationIds.Count > 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["operationIds"] = [$"Os seguintes ids não correspondem a nenhuma operação cadastrada: {string.Join(", ", result.InvalidOperationIds)}."],
            });
        }

        if (result.Collisions.Count > 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["operationIds"] = [.. result.Collisions.Select(HttpToolFunctionNameCollisions.BindingMessage)],
            });
        }

        return TypedResults.Ok(result.Agent!);
    }
}

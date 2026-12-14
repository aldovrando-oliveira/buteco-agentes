using Buteco.Api.HttpTools.Responses;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Queries.ListHttpTools;

public sealed record ListHttpToolsQuery : IQuery<IReadOnlyList<HttpToolResponse>>;

public sealed class ListHttpToolsQueryHandler(AppDbContext dbContext) : IQueryHandler<ListHttpToolsQuery, IReadOnlyList<HttpToolResponse>>
{
    public async ValueTask<IReadOnlyList<HttpToolResponse>> Handle(ListHttpToolsQuery query, CancellationToken cancellationToken)
    {
        // A contagem na mesma consulta, por subconsulta correlacionada: a lista não faz uma consulta por
        // Ferramenta (change telas-catalogo-de-ferramentas, D4).
        var rows = await dbContext.HttpTools
            .AsNoTracking()
            // Desempate pelo id: CreatedAt não é único (api-response-ordering).
            .OrderBy(tool => tool.CreatedAt)
            .ThenBy(tool => tool.Id)
            .Select(tool => new { Tool = tool, OperationCount = dbContext.HttpToolOperations.Count(operation => operation.HttpToolId == tool.Id) })
            .ToListAsync(cancellationToken);
        return rows.Select(row => HttpToolResponse.FromEntity(row.Tool, row.OperationCount)).ToList();
    }
}

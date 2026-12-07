using Buteco.Api.HttpTools.Responses;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Queries.ListHttpTools;

public sealed record ListHttpToolsQuery : IQuery<IReadOnlyList<HttpToolResponse>>;

public sealed class ListHttpToolsQueryHandler(AppDbContext dbContext) : IQueryHandler<ListHttpToolsQuery, IReadOnlyList<HttpToolResponse>>
{
    public async ValueTask<IReadOnlyList<HttpToolResponse>> Handle(ListHttpToolsQuery query, CancellationToken cancellationToken) =>
        await dbContext.HttpTools
            .AsNoTracking()
            // Desempate pelo id: CreatedAt não é único (api-response-ordering).
            .OrderBy(tool => tool.CreatedAt)
            .ThenBy(tool => tool.Id)
            .Select(tool => HttpToolResponse.FromEntity(tool))
            .ToListAsync(cancellationToken);
}

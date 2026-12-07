using Buteco.Api.HttpTools.Responses;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Queries.ListHttpToolOperations;

public sealed record ListHttpToolOperationsQuery(Guid HttpToolId) : IQuery<IReadOnlyList<HttpToolOperationResponse>>;

/// <summary>As operações de uma Ferramenta, por <c>CreatedAt</c> e desempate por <c>Id</c> (<c>api-response-ordering</c>).</summary>
public sealed class ListHttpToolOperationsQueryHandler(AppDbContext dbContext)
    : IQueryHandler<ListHttpToolOperationsQuery, IReadOnlyList<HttpToolOperationResponse>>
{
    public async ValueTask<IReadOnlyList<HttpToolOperationResponse>> Handle(ListHttpToolOperationsQuery query, CancellationToken cancellationToken)
    {
        var operations = await dbContext.HttpToolOperations.AsNoTracking()
            .Where(operation => operation.HttpToolId == query.HttpToolId)
            .OrderBy(operation => operation.CreatedAt)
            .ThenBy(operation => operation.Id)
            .ToListAsync(cancellationToken);
        return [.. operations.Select(HttpToolOperationResponse.FromEntity)];
    }
}

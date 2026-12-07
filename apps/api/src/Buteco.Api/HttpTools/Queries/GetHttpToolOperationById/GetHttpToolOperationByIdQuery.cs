using Buteco.Api.HttpTools.Responses;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Queries.GetHttpToolOperationById;

/// <summary>A operação, só se for da Ferramenta informada: a de outra Ferramenta é <c>404</c>, como a inexistente.</summary>
public sealed record GetHttpToolOperationByIdQuery(Guid HttpToolId, Guid OperationId) : IQuery<HttpToolOperationResponse?>;

public sealed class GetHttpToolOperationByIdQueryHandler(AppDbContext dbContext) : IQueryHandler<GetHttpToolOperationByIdQuery, HttpToolOperationResponse?>
{
    public async ValueTask<HttpToolOperationResponse?> Handle(GetHttpToolOperationByIdQuery query, CancellationToken cancellationToken)
    {
        var operation = await dbContext.HttpToolOperations.AsNoTracking().FirstOrDefaultAsync(
            operation => operation.Id == query.OperationId && operation.HttpToolId == query.HttpToolId,
            cancellationToken);
        return operation is null ? null : HttpToolOperationResponse.FromEntity(operation);
    }
}

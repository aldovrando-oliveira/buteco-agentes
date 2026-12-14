using Buteco.Api.HttpTools.Responses;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Queries.GetHttpToolById;

public sealed record GetHttpToolByIdQuery(Guid Id) : IQuery<HttpToolResponse?>;

public sealed class GetHttpToolByIdQueryHandler(AppDbContext dbContext) : IQueryHandler<GetHttpToolByIdQuery, HttpToolResponse?>
{
    public async ValueTask<HttpToolResponse?> Handle(GetHttpToolByIdQuery query, CancellationToken cancellationToken)
    {
        var tool = await dbContext.HttpTools.AsNoTracking().FirstOrDefaultAsync(tool => tool.Id == query.Id, cancellationToken);
        return tool is null ? null : HttpToolResponse.FromEntity(tool, await HttpToolResponse.OperationCountOf(dbContext, tool.Id, cancellationToken));
    }
}

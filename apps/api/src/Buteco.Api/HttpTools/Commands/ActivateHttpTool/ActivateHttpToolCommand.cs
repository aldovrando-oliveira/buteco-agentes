using Buteco.Api.HttpTools.Responses;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Commands.ActivateHttpTool;

public sealed record ActivateHttpToolCommand(Guid Id) : ICommand<HttpToolResponse?>;

public sealed class ActivateHttpToolCommandHandler(AppDbContext dbContext) : ICommandHandler<ActivateHttpToolCommand, HttpToolResponse?>
{
    public async ValueTask<HttpToolResponse?> Handle(ActivateHttpToolCommand command, CancellationToken cancellationToken)
    {
        var tool = await dbContext.HttpTools.FirstOrDefaultAsync(tool => tool.Id == command.Id, cancellationToken);
        if (tool is null)
        {
            return null;
        }

        tool.Activate();
        await dbContext.SaveChangesAsync(cancellationToken);

        return HttpToolResponse.FromEntity(tool, await HttpToolResponse.OperationCountOf(dbContext, tool.Id, cancellationToken));
    }
}

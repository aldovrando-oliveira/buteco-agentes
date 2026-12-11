using Buteco.Api.HttpTools.Responses;
using Buteco.Api.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Commands.DeactivateHttpTool;

public sealed record DeactivateHttpToolCommand(Guid Id) : ICommand<HttpToolResponse?>;

public sealed class DeactivateHttpToolCommandHandler(AppDbContext dbContext) : ICommandHandler<DeactivateHttpToolCommand, HttpToolResponse?>
{
    public async ValueTask<HttpToolResponse?> Handle(DeactivateHttpToolCommand command, CancellationToken cancellationToken)
    {
        var tool = await dbContext.HttpTools.FirstOrDefaultAsync(tool => tool.Id == command.Id, cancellationToken);
        if (tool is null)
        {
            return null;
        }

        tool.Deactivate();
        await dbContext.SaveChangesAsync(cancellationToken);

        return HttpToolResponse.FromEntity(tool, await HttpToolResponse.OperationCountOf(dbContext, tool.Id, cancellationToken));
    }
}

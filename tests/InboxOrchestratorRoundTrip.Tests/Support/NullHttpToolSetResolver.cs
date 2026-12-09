using Buteco.Workers.HttpTools;
using Buteco.Workers.Infrastructure;
using Microsoft.Extensions.AI;

namespace InboxOrchestratorRoundTrip.Tests.Support;

/// <summary>
/// <see cref="IHttpToolSetResolver"/> que sempre resolve para nenhuma função (change execucao-de-ferramentas, D3):
/// o round-trip não exercita Ferramentas, mesmo papel do <see cref="NullKnowledgeToolSetResolver"/>.
/// </summary>
public sealed class NullHttpToolSetResolver : IHttpToolSetResolver
{
    public Task<IReadOnlyList<AITool>> ResolveAsync(AppDbContext dbContext, Guid agentId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AITool>>([]);
}

using Buteco.Workers.HttpTools;
using Buteco.Workers.Infrastructure;
using Microsoft.Extensions.AI;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// <see cref="IHttpToolSetResolver"/> que sempre resolve para nenhuma função — usado nos testes que não
/// exercitam Ferramentas, mesmo papel de <see cref="NullKnowledgeToolSetResolver"/> (change
/// execucao-de-ferramentas, D3). Cobertura real fica em <c>HttpTools/</c>.
/// </summary>
public sealed class NullHttpToolSetResolver : IHttpToolSetResolver
{
    public Task<IReadOnlyList<AITool>> ResolveAsync(AppDbContext dbContext, Guid agentId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AITool>>([]);
}

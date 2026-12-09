using Buteco.Workers.Infrastructure;
using Microsoft.Extensions.AI;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// O quarto conjunto do namespace de tool (change execucao-de-ferramentas, D3): uma função para cada operação
/// vinculada ao agente cuja Ferramenta está ativa, sem nenhuma requisição de rede na resolução. Mesmo papel do
/// <c>IKnowledgeToolSetResolver</c>: lista simples, não descartável (não há conexão viva por trás; o
/// <c>HttpClient</c> é pedido na invocação).
/// </summary>
public interface IHttpToolSetResolver
{
    /// <param name="dbContext">O contexto do escopo já aberto por quem chama, como nos outros resolvedores.</param>
    /// <param name="agentId">O agente da execução: vai também ao log de cada chamada (D14).</param>
    Task<IReadOnlyList<AITool>> ResolveAsync(AppDbContext dbContext, Guid agentId, CancellationToken cancellationToken);
}

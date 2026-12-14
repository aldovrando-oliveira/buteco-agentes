import type { Agent } from '../../agents/types/agent';

export interface AgentHttpToolUsage {
  agent: Agent;
  // Quantas operações da Ferramenta estão vinculadas ao agente.
  operationCount: number;
}

// A API não tem consulta inversa (não existe GET /http-tools/{id}/agents): tudo aqui é derivado de
// GET /agents, pelo `httpTools` que a #344 pôs no agente, como o MCP faz com `mcpServers` (change
// telas-catalogo-de-ferramentas, D7). Três lugares consomem isto: a coluna da lista, o card do detalhe e o
// modal de desativação. A API só lista a Ferramenta num agente com pelo menos uma operação vinculada
// (spec agent-http-tool-binding: "Ferramenta vinculada" é derivada).
export function agentsUsingHttpTool(agents: Agent[], httpToolId: string): AgentHttpToolUsage[] {
  return agents.flatMap((agent) => {
    const binding = (agent.httpTools ?? []).find((tool) => tool.id === httpToolId);
    return binding ? [{ agent, operationCount: binding.operationIds.length }] : [];
  });
}

// Os agentes que têm a operação vinculada (change telas-da-operacao): a coluna "Agentes" da tabela de endpoints
// e a lista do modal de exclusão. Também derivado de GET /agents (`httpTools[].operationIds`).
export function agentsUsingOperation(agents: Agent[], httpToolId: string, operationId: string): Agent[] {
  return agents.filter((agent) =>
    (agent.httpTools ?? []).some(
      (tool) => tool.id === httpToolId && tool.operationIds.includes(operationId),
    ),
  );
}

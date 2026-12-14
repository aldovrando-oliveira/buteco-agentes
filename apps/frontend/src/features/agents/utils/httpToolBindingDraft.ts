import type { Agent } from '../types/agent';
import type { HttpTool } from '../../http-tools/types/httpTool';
import type { HttpToolOperation } from '../../http-tools/types/httpToolOperation';

// O rascunho do vínculo do agente com as operações de Ferramenta (change aba-ferramentas-do-agente, D3): por
// Ferramenta, os ids das operações marcadas. Sem chave para Ferramenta sem operação marcada: "vinculada" é derivada
// (pelo menos uma operação), como na API (#344), e a "Ferramenta marcada sem função" do protótipo não é
// representável. O id da Ferramenta como chave é o que permite desmarcar todas sem ter lido a lista de funções.
export type HttpToolDraft = Record<string, string[]>;

// As listas de funções já lidas, por Ferramenta. Ferramenta ausente = lista não lida.
export type OperationsByTool = Record<string, HttpToolOperation[]>;

export type ToolBoxState = 'checked' | 'unchecked' | 'indeterminate';

// `httpTools` é opcional no tipo (fixtures anteriores à #344): ausente e vazio são lidos igual.
export function draftFromAgent(agent: Agent): HttpToolDraft {
  return Object.fromEntries(
    (agent.httpTools ?? []).map((binding) => [binding.id, [...binding.operationIds]]),
  );
}

// O `M` de "N de M" (D4): o `operationCount` do catálogo até a lista ser lida, e a lista depois. Se divergirem
// (operação criada ou excluída entre as duas leituras), a lista vale, sem erro.
export function totalOperations(tool: HttpTool, operations: HttpToolOperation[] | undefined): number {
  return operations ? operations.length : tool.operationCount;
}

export function boxState(marked: number, total: number): ToolBoxState {
  if (marked === 0) {
    return 'unchecked';
  }
  return marked >= total ? 'checked' : 'indeterminate';
}

function withTool(draft: HttpToolDraft, httpToolId: string, ids: string[]): HttpToolDraft {
  const next = { ...draft };
  if (ids.length === 0) {
    delete next[httpToolId];
  } else {
    next[httpToolId] = ids;
  }
  return next;
}

export function markAll(
  draft: HttpToolDraft,
  httpToolId: string,
  operations: HttpToolOperation[],
): HttpToolDraft {
  return withTool(
    draft,
    httpToolId,
    operations.map((operation) => operation.id),
  );
}

export function unmarkAll(draft: HttpToolDraft, httpToolId: string): HttpToolDraft {
  return withTool(draft, httpToolId, []);
}

export function toggleOperation(
  draft: HttpToolDraft,
  httpToolId: string,
  operationId: string,
  checked: boolean,
): HttpToolDraft {
  const current = draft[httpToolId] ?? [];
  const next = checked
    ? current.includes(operationId)
      ? current
      : [...current, operationId]
    : current.filter((id) => id !== operationId);
  return withTool(draft, httpToolId, next);
}

// Operação vinculada que a lista lida não tem mais (excluída entre as duas leituras; a cascata já tirou o vínculo)
// sai do rascunho em silêncio, como a tool MCP que o servidor deixou de oferecer (D3). Devolve o mesmo objeto quando
// nada muda, para não disparar renderização à toa.
export function pruneToOperations(
  draft: HttpToolDraft,
  httpToolId: string,
  operations: HttpToolOperation[],
): HttpToolDraft {
  const current = draft[httpToolId];
  if (!current) {
    return draft;
  }
  const known = new Set(operations.map((operation) => operation.id));
  const kept = current.filter((id) => known.has(id));
  return kept.length === current.length ? draft : withTool(draft, httpToolId, kept);
}

// Forma canônica: a ordem em que as funções foram marcadas não é diferença.
function normalize(draft: HttpToolDraft): string {
  return JSON.stringify(
    Object.keys(draft)
      .filter((id) => draft[id].length > 0)
      .sort()
      .map((id) => [id, [...draft[id]].sort()]),
  );
}

export function isDraftDirty(draft: HttpToolDraft, saved: HttpToolDraft): boolean {
  return normalize(draft) !== normalize(saved);
}

// O corpo do PUT (D3): as Ferramentas na ordem do catálogo e, dentro de cada uma, os ids na ordem da lista lida, ou
// na do rascunho quando não lida. Ferramenta do rascunho fora do catálogo vai no fim. A ordem não é contrato da API;
// é só determinismo.
export function operationIdsToSend(
  draft: HttpToolDraft,
  catalog: HttpTool[],
  operationsByTool: OperationsByTool,
): string[] {
  const order = [
    ...catalog.map((tool) => tool.id).filter((id) => id in draft),
    ...Object.keys(draft).filter((id) => !catalog.some((tool) => tool.id === id)),
  ];
  return order.flatMap((httpToolId) => {
    const marked = draft[httpToolId];
    const operations = operationsByTool[httpToolId];
    if (!operations) {
      return marked;
    }
    const listed = operations.map((operation) => operation.id).filter((id) => marked.includes(id));
    return [...listed, ...marked.filter((id) => !listed.includes(id))];
  });
}

export interface SeenCollision {
  functionName: string;
  httpTools: { id: string; name: string }[];
  operationIds: string[];
}

// A colisão que a tela consegue ver (D6): funções marcadas, de Ferramentas diferentes e com a lista lida, com o
// mesmo `functionName`, comparado com sensibilidade a caixa, como a API (`HttpToolFunctionNameCollisions` e o índice
// único). Ferramenta inativa conta. A seção não busca listas para conferir (D4): a colisão com uma Ferramenta que
// ninguém expandiu fica para o `400` da API.
export function seenCollisions(
  draft: HttpToolDraft,
  catalog: HttpTool[],
  operationsByTool: OperationsByTool,
): SeenCollision[] {
  const byName = new Map<string, { tools: { id: string; name: string }[]; operationIds: string[] }>();
  for (const tool of catalog) {
    const marked = draft[tool.id];
    const operations = operationsByTool[tool.id];
    if (!marked || !operations) {
      continue;
    }
    for (const operation of operations) {
      if (!marked.includes(operation.id)) {
        continue;
      }
      const entry = byName.get(operation.functionName) ?? { tools: [], operationIds: [] };
      if (!entry.tools.some((seen) => seen.id === tool.id)) {
        entry.tools.push({ id: tool.id, name: tool.name });
      }
      entry.operationIds.push(operation.id);
      byName.set(operation.functionName, entry);
    }
  }
  return [...byName.entries()]
    .filter(([, entry]) => entry.tools.length > 1)
    .map(([functionName, entry]) => ({
      functionName,
      httpTools: entry.tools,
      operationIds: entry.operationIds,
    }));
}

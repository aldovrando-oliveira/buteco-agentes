import type { ProviderCatalogEntry } from '../types/agent';

// A REGRA DO SELO "MODELO NÃO HABILITADO", escrita uma vez e lida pela lista, pelo detalhe e pela
// edição (design.md da change telas-curadoria-modelos, D5; spec `agent-catalog-ui`).
//
// Só afirma `true` quando SABE: `GET /providers` respondeu, o agente tem provedor e modelo, o
// provedor dele está na resposta, e o modelo não está na lista desse provedor. Cada um dos outros
// casos é "não sei" ou "é outro indicador", e devolve `false` (convenção 13):
//
// - `providers` ausente: a consulta está em voo ou falhou. Tratar como lista vazia poria o selo em
//   TODO agente durante a carga.
// - provedor ou modelo nulo: é o "Precisa de reconfiguração", e os dois selos não convivem.
// - provedor fora da resposta: sem chave no ambiente o agente já recusa por outra causa, e a
//   decisão do dono é não ganhar indicador novo nesta change.
//
// A comparação é por igualdade exata, como o `EXISTS` do par no `apps/api`.
export function modelNotEnabled(
  agent: { provider: string | null; model: string | null },
  providers: ProviderCatalogEntry[] | undefined,
): boolean {
  if (!providers) return false;
  if (agent.provider === null || agent.model === null) return false;
  const provider = providers.find((entry) => entry.id === agent.provider);
  if (!provider) return false;
  return !provider.models.includes(agent.model);
}

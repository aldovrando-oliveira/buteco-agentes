// O texto do modal, do dono (aprovação da proposta, 10/12/2026), com N o `operationCount`: cada operação é
// uma função para o modelo. Os casos de uma e de nenhuma operação, que o texto aprovado não cobre, ficam no
// mesmo tom (design.md, Open Questions). Afirmação estrutural sobre o apps/workers (convenção 13): a
// Ferramenta inativa não produz função, e o vínculo continua valendo ao reativar (spec http-tool-execution,
// "Uma função por operação vinculada de Ferramenta ativa"). GATILHO: o worker passar a oferecer funções de
// Ferramenta inativa, ou a desativação passar a apagar vínculos, torna o texto falso.
export function deactivationText(operationCount: number): string {
  const rest = 'O cadastro e os vínculos continuam, e dá para ativar de novo.';
  if (operationCount === 0) return `Esta ferramenta não tem funções. ${rest}`;
  if (operationCount === 1)
    return `A função desta ferramenta sai de todos os agentes na próxima execução. ${rest}`;
  return `As ${operationCount} funções desta ferramenta saem de todos os agentes na próxima execução. ${rest}`;
}

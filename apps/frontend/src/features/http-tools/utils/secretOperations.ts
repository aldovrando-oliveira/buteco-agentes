import type { HttpToolOperationParameter } from '../types/httpToolOperation';

// Quantas operações têm pelo menos um valor fixo secreto: o N do aviso da troca da URL base (requisito da
// #343, decidido na revisão da proposta da #347; change telas-catalogo-de-ferramentas, D3). Conta
// operações, não parâmetros: uma operação com dois segredos conta uma vez.
export function operationsWithSecrets(operations: { parameters: Pick<HttpToolOperationParameter, 'secret'>[] }[]): number {
  return operations.filter((operation) =>
    operation.parameters.some((parameter) => parameter.secret),
  ).length;
}

// O aviso, pelo texto do dono (aprovação da proposta, 10/12/2026), com singular e plural. Nulo sem segredo.
export function secretsWarningText(count: number): string | null {
  if (count <= 0) return null;
  return count === 1
    ? '1 operação tem valor fixo secreto e continuará enviando o segredo ao novo destino, junto com a credencial. Se o novo destino é outro serviço, edite essa operação antes de salvar.'
    : `${count} operações têm valor fixo secreto e continuarão enviando o segredo ao novo destino, junto com a credencial. Se o novo destino é outro serviço, edite essas operações antes de salvar.`;
}

// Sem a lista das operações (falha ou carregando), a tela não sabe a contagem e não afirma zero (convenção 13).
export const SECRETS_UNKNOWN_WARNING =
  'Não foi possível conferir se alguma operação tem valor fixo secreto. Se tiver, ela continuará enviando o segredo ao novo destino.';

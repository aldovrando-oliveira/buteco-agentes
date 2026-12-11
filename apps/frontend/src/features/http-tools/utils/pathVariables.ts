import type { ParameterRow } from './operationParameters';

export interface PathVariableLabel {
  name: string;
  declared: boolean;
}

/**
 * As etiquetas das variáveis `{x}` do path digitado: declarada quando a tabela tem um parâmetro de path com o
 * nome. Só leitura do texto: a regra do path (caracteres, segmentos, chaves) é da API, e o erro vale o do 400.
 */
export function pathVariableLabels(path: string, rows: ParameterRow[]): PathVariableLabel[] {
  const names = [...path.matchAll(/\{([^{}]*)\}/g)].map((match) => match[1]);
  const declared = new Set(rows.filter((row) => row.location === 'Path').map((row) => row.name));
  return [...new Set(names)].map((name) => ({ name, declared: declared.has(name) }));
}

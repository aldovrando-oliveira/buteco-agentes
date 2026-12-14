import type { HttpToolOperationPreview } from '../types/httpToolOperation';
import { keysOf, member, stringifyOrderedJson, type OrderedJson } from './orderedJson';

// O resumo de "O que o agente vê", contado da resposta da prévia, e não do editor: a função é a que a API
// devolve (D7). O body fica aninhado na propriedade `body` da função (libs/HttpToolContract).

export interface PreviewSummary {
  modelParameters: number;
  fixedValues: number;
  bodyFields: number;
  functionCharacters: number;
}

function countSchemaFields(schema: OrderedJson | undefined): number {
  const properties = member(schema, 'properties') ?? member(member(schema, 'items'), 'properties');
  if (properties?.kind !== 'object') return 0;
  return properties.entries.reduce((total, [, child]) => total + 1 + countSchemaFields(child), 0);
}

export function previewSummary(preview: HttpToolOperationPreview): PreviewSummary {
  const properties = member(member(preview.function, 'parameters'), 'properties');
  return {
    modelParameters: keysOf(properties).filter((key) => key !== 'body').length,
    fixedValues: preview.request.fixedValues.length,
    bodyFields: countSchemaFields(member(properties, 'body')),
    functionCharacters: stringifyOrderedJson(preview.function).length,
  };
}

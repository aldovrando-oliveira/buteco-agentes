import type { HttpToolMethod, HttpToolOperation, HttpToolOperationInput } from '../types/httpToolOperation';
import { schemaToTree, treeToSchema, type BodyField } from './bodySchema';
import type { OrderedJson } from './orderedJson';
import { parameterInput, rowsFromParameters, type ParameterRow } from './operationParameters';

// O estado do editor de endpoint e o corpo que ele envia ao cadastro, à edição, à prévia e ao teste (change
// telas-da-operacao, D1, D4, D5 e D7): os três usam o mesmo rascunho.

export const METHODS: HttpToolMethod[] = ['GET', 'POST', 'PUT', 'PATCH'];
export const methodHasBody = (method: string) => method === 'POST' || method === 'PUT' || method === 'PATCH';

export interface OperationDraft {
  method: HttpToolMethod;
  path: string;
  functionName: string;
  functionDescription: string;
  askConfirmation: boolean;
  // Como digitado; vazio = nulo ("vale o da Ferramenta").
  timeoutSeconds: string;
  responseMaxCharacters: string;
  rows: ParameterRow[];
  bodyFields: BodyField[];
  // O body gravado que a árvore não representa: enviado como foi lido (D4).
  rawBody: OrderedJson | null;
}

export function emptyDraft(): OperationDraft {
  return {
    method: 'GET',
    path: '',
    functionName: '',
    functionDescription: '',
    askConfirmation: false,
    timeoutSeconds: '',
    responseMaxCharacters: '',
    rows: [],
    bodyFields: [],
    rawBody: null,
  };
}

export function draftFromOperation(operation: HttpToolOperation): OperationDraft {
  const tree = operation.body ? schemaToTree(operation.body) : [];
  return {
    method: (METHODS as string[]).includes(operation.method) ? (operation.method as HttpToolMethod) : 'GET',
    path: operation.path,
    functionName: operation.functionName,
    functionDescription: operation.functionDescription,
    askConfirmation: operation.askConfirmation,
    timeoutSeconds: operation.timeoutSeconds?.toString() ?? '',
    responseMaxCharacters: operation.responseMaxCharacters?.toString() ?? '',
    rows: rowsFromParameters(operation.parameters),
    bodyFields: tree ?? [],
    rawBody: tree ? null : operation.body,
  };
}

// O limite digitado vai como número quando é inteiro; outro texto vai como está, e a API responde 400 no campo
// (a faixa e o tipo são regra dela).
function limit(text: string): number | string | null {
  const trimmed = text.trim();
  if (!trimmed) return null;
  return /^-?\d+$/.test(trimmed) ? Number(trimmed) : trimmed;
}

export function draftToInput(draft: OperationDraft): HttpToolOperationInput {
  const body = methodHasBody(draft.method) ? (draft.rawBody ?? treeToSchema(draft.bodyFields)) : null;
  return {
    method: draft.method,
    path: draft.path,
    functionName: draft.functionName,
    functionDescription: draft.functionDescription,
    askConfirmation: draft.askConfirmation,
    timeoutSeconds: limit(draft.timeoutSeconds),
    responseMaxCharacters: limit(draft.responseMaxCharacters),
    parameters: draft.rows.map(parameterInput),
    ...(body ? { body } : {}),
  };
}

/** O vazio que a tela barra antes de enviar: só o path, o nome e a descrição da função. */
export function requiredFieldErrors(draft: OperationDraft): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!draft.path.trim()) errors.path = 'Informe o path.';
  if (!draft.functionName.trim()) errors.functionName = 'Informe o nome da função.';
  if (!draft.functionDescription.trim()) errors.functionDescription = 'Informe a descrição para o modelo.';
  return errors;
}

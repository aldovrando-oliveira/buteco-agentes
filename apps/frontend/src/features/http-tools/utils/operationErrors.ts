import { ApiError } from '../api/httpToolsApi';

// O 400 e o 409 da API como erros do editor (change telas-da-operacao, D6). Cada chave do ValidationProblemDetails
// vai ao campo de mesmo nome; o teste manda as do rascunho com o prefixo `operation.`, que sai aqui. Uma chave que
// o editor não tem como campo vai, com a mensagem, para o aviso do formulário. O 409 vai ao aviso pelo `title`, sem
// casar o texto do título com um campo (seria um segundo contrato de texto entre os apps).

export interface OperationErrors {
  // Chave do campo do editor → a primeira mensagem da API.
  fields: Record<string, string>;
  // As mensagens das chaves sem campo na tela.
  others: string[];
  // O `title` do 409.
  conflict?: string;
}

const FORM_FIELDS = new Set([
  'method',
  'path',
  'functionName',
  'functionDescription',
  'askConfirmation',
  'timeoutSeconds',
  'responseMaxCharacters',
  'body',
]);
const PARAMETER_FIELD = /^parameters\[\d+\]\.(name|location|type|source|required|description|fixedValue|secret)$/;

export const isEditorField = (key: string) => FORM_FIELDS.has(key) || PARAMETER_FIELD.test(key);

function fromEntries(entries: [string, string[]][]): OperationErrors {
  const result: OperationErrors = { fields: {}, others: [] };
  for (const [key, messages] of entries) {
    const message = messages[0] ?? '';
    if (isEditorField(key)) result.fields[key] = message;
    else result.others.push(message);
  }
  return result;
}

/** Os erros do salvar e da prévia; indefinido quando a falha não é 400 com erros nem 409. */
export function operationErrorsFrom(error: unknown): OperationErrors | undefined {
  if (!(error instanceof ApiError)) return undefined;
  if (error.status === 409) return { fields: {}, others: [], conflict: error.title ?? error.message };
  if (error.status === 400 && error.problem?.errors) return fromEntries(Object.entries(error.problem.errors));
  return undefined;
}

/**
 * Os erros do teste: as chaves `operation` e `operation.*` são do rascunho e vão ao editor, sem o prefixo (o modal
 * fecha); as outras (`arguments`, `confirmSideEffects`, campo não aceito) ficam no modal. Indefinido quando a
 * falha não é 400 com erros.
 */
export function testErrorsFrom(
  error: unknown,
): { editor?: OperationErrors; modal: string[] } | undefined {
  if (!(error instanceof ApiError) || error.status !== 400 || !error.problem?.errors) return undefined;
  const editorEntries: [string, string[]][] = [];
  const modal: string[] = [];
  for (const [key, messages] of Object.entries(error.problem.errors)) {
    if (key === 'operation') editorEntries.push(['', messages]);
    else if (key.startsWith('operation.')) editorEntries.push([key.slice('operation.'.length), messages]);
    else modal.push(messages[0] ?? '');
  }
  return { editor: editorEntries.length > 0 ? fromEntries(editorEntries) : undefined, modal };
}

/** Há o que mostrar no editor (campo, aviso ou 409). */
export const hasEditorErrors = (errors: OperationErrors | undefined) =>
  !!errors && (Object.keys(errors.fields).length > 0 || errors.others.length > 0 || !!errors.conflict);

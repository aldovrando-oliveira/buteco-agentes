import type {
  HttpToolOperation,
  HttpToolOperationInput,
  HttpToolOperationPreview,
  HttpToolOperationTestRequest,
  HttpToolOperationTestResult,
} from '../types/httpToolOperation';
import { sessionFetch } from '../../../auth/session';
import { retryAfterSeconds } from '../../../auth/transient';
import {
  Ordered,
  fromPlain,
  member,
  parseOrderedJson,
  stringifyOrderedJson,
  toPlain,
  type OrderedJson,
} from '../utils/orderedJson';
import { ApiError, type ValidationProblemDetails } from './httpToolsApi';

// O cliente das operações da Ferramenta (change telas-da-operacao, D3). As respostas são lidas como texto e
// convertidas pelo parser ordenado, e não por `response.json()`: o `body` da operação e o `function` da prévia têm
// a ordem das chaves como contrato, e o `JSON.parse` põe na frente as chaves que parecem número. Os corpos enviados
// são escritos da mesma árvore. O erro é o `ApiError` do catálogo, lido pelos mesmos utilitários de campo.

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5017';

async function requestTree(path: string, init?: RequestInit): Promise<OrderedJson | undefined> {
  const response = await sessionFetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: { 'Content-Type': 'application/json', ...init?.headers },
  });

  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as ValidationProblemDetails | undefined;
    throw new ApiError(
      response.status,
      problem?.title ?? `Erro ${response.status} ao chamar ${path}`,
      problem,
      retryAfterSeconds(response),
    );
  }

  if (response.status === 204) return undefined;
  return parseOrderedJson(await response.text());
}

function bodyOf(input: unknown): string {
  return stringifyOrderedJson(fromPlain(input));
}

function inputBody(input: HttpToolOperationInput) {
  return { ...input, body: input.body ? new Ordered(input.body) : undefined };
}

/** O texto que o cadastro, a edição e a prévia enviam para o rascunho: o fio, como a API o lê. */
export function operationRequestBody(input: HttpToolOperationInput): string {
  return bodyOf(inputBody(input));
}

/** A operação da resposta: os campos do contrato pelo valor JS, e o `body` como árvore ordenada. */
export function operationFrom(tree: OrderedJson): HttpToolOperation {
  const body = member(tree, 'body');
  return {
    ...(toPlain(tree) as Omit<HttpToolOperation, 'body'>),
    body: body && body.kind !== 'null' ? body : null,
  };
}

function previewFrom(tree: OrderedJson): HttpToolOperationPreview {
  return {
    function: member(tree, 'function') ?? { kind: 'null' },
    request: toPlain(member(tree, 'request') ?? { kind: 'null' }) as HttpToolOperationPreview['request'],
  };
}

const base = (id: string) => `/http-tools/${id}/operations`;

export async function listHttpToolOperations(id: string): Promise<HttpToolOperation[]> {
  const tree = await requestTree(base(id));
  return tree?.kind === 'array' ? tree.items.map(operationFrom) : [];
}

export async function getHttpToolOperation(id: string, operationId: string): Promise<HttpToolOperation> {
  return operationFrom((await requestTree(`${base(id)}/${operationId}`))!);
}

export async function createHttpToolOperation(
  id: string,
  input: HttpToolOperationInput,
): Promise<HttpToolOperation> {
  const tree = await requestTree(base(id), { method: 'POST', body: operationRequestBody(input) });
  return operationFrom(tree!);
}

export async function updateHttpToolOperation(
  id: string,
  operationId: string,
  input: HttpToolOperationInput,
): Promise<HttpToolOperation> {
  const tree = await requestTree(`${base(id)}/${operationId}`, {
    method: 'PUT',
    body: operationRequestBody(input),
  });
  return operationFrom(tree!);
}

export async function deleteHttpToolOperation(id: string, operationId: string): Promise<void> {
  await requestTree(`${base(id)}/${operationId}`, { method: 'DELETE' });
}

/** "O que o agente vê": sempre o rascunho, também na edição (D7). */
export async function previewHttpToolOperationDraft(
  id: string,
  input: HttpToolOperationInput,
): Promise<HttpToolOperationPreview> {
  const tree = await requestTree(`${base(id)}/preview`, { method: 'POST', body: operationRequestBody(input) });
  return previewFrom(tree!);
}

/**
 * "Testar": o rascunho novo vai a `/test`; na edição, a `/{operationId}/test`, para o segredo não redigitado valer
 * o gravado (#346). O corpo tem só `operation`, `arguments` e `confirmSideEffects`.
 */
export async function testHttpToolOperation(
  id: string,
  operationId: string | undefined,
  request: HttpToolOperationTestRequest,
): Promise<HttpToolOperationTestResult> {
  const path = operationId ? `${base(id)}/${operationId}/test` : `${base(id)}/test`;
  const body = bodyOf({
    operation: inputBody(request.operation),
    arguments: new Ordered(request.arguments),
    confirmSideEffects: request.confirmSideEffects,
  });
  const tree = await requestTree(path, { method: 'POST', body });
  return toPlain(tree!) as HttpToolOperationTestResult;
}

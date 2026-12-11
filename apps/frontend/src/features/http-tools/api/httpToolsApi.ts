import type {
  HttpTool,
  HttpToolInput,
  HttpToolOperationSummary,
  HttpToolTokenTestInput,
  HttpToolTokenTestResult,
} from '../types/httpTool';
import { sessionFetch } from '../../../auth/session';
import { retryAfterSeconds } from '../../../auth/transient';

// Cada feature tem a sua cópia do `request<T>` e do `ApiError` (convenção 2; utils/failureNotice.ts lê o
// erro pelos campos). Esta é a do catálogo de Ferramentas (change telas-catalogo-de-ferramentas).
export interface ValidationProblemDetails {
  title?: string;
  status?: number;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly problem?: ValidationProblemDetails;
  readonly title?: string;
  /** O `Retry-After` do `503`, em segundos, para o QueryClient esperar (auth/transient.ts). */
  readonly retryAfter?: number;

  constructor(
    status: number,
    message: string,
    problem?: ValidationProblemDetails,
    retryAfter?: number,
  ) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
    // O `title` do problem+json, para o `403` de destino ("Só o Admin altera a URL base…") aparecer no
    // aviso da ação (spec panel-roles, "O 403 na carga e na ação").
    this.title = problem?.title;
    this.retryAfter = retryAfter;
  }
}

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5017';

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await sessionFetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...init?.headers,
    },
  });

  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as
      ValidationProblemDetails | undefined;
    throw new ApiError(
      response.status,
      problem?.title ?? `Erro ${response.status} ao chamar ${path}`,
      problem,
      retryAfterSeconds(response),
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function listHttpTools(): Promise<HttpTool[]> {
  return request<HttpTool[]>('/http-tools');
}

export function getHttpTool(id: string): Promise<HttpTool> {
  return request<HttpTool>(`/http-tools/${id}`);
}

export function createHttpTool(input: HttpToolInput): Promise<HttpTool> {
  return request<HttpTool>('/http-tools', { method: 'POST', body: JSON.stringify(input) });
}

export function updateHttpTool(id: string, input: HttpToolInput): Promise<HttpTool> {
  return request<HttpTool>(`/http-tools/${id}`, { method: 'PUT', body: JSON.stringify(input) });
}

export function activateHttpTool(id: string): Promise<HttpTool> {
  return request<HttpTool>(`/http-tools/${id}/activate`, { method: 'POST' });
}

export function deactivateHttpTool(id: string): Promise<HttpTool> {
  return request<HttpTool>(`/http-tools/${id}/deactivate`, { method: 'POST' });
}

export function listHttpToolOperations(id: string): Promise<HttpToolOperationSummary[]> {
  return request<HttpToolOperationSummary[]>(`/http-tools/${id}/operations`);
}

export function testUnsavedHttpToolToken(
  input: HttpToolTokenTestInput,
): Promise<HttpToolTokenTestResult> {
  return request<HttpToolTokenTestResult>('/http-tools/token-test', {
    method: 'POST',
    body: JSON.stringify(input),
  });
}

export function testSavedHttpToolToken(id: string): Promise<HttpToolTokenTestResult> {
  return request<HttpToolTokenTestResult>(`/http-tools/${id}/token-test`, { method: 'POST' });
}

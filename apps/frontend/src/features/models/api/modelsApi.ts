import { sessionFetch } from '../../../auth/session';
import { retryAfterSeconds } from '../../../auth/transient';
import type { CuratedProvider, EnabledModel, VendorModels } from '../types';

// `request<T>` E `ApiError` PRÓPRIOS DA FEATURE (convenção 7; design.md da change
// telas-curadoria-modelos, D1). As rotas são as quatro da curadoria da #296, todas só do Admin
// com o papel gravado (`ProviderCurationEndpoints.cs`).
//
// O `ProblemDetails` das falhas traz um `code` estável e, só no `502 vendor-error`, o
// `vendorStatus` (`ProviderCurationErrors.cs`). A tela escolhe o texto por esses dois campos e
// NUNCA pelo `detail` nem pelo `title` (decisão do dono da #296, achado A1).

export interface CurationProblem {
  title?: string;
  detail?: string;
  status?: number;
  code?: unknown;
  vendorStatus?: unknown;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly problem?: CurationProblem;
  /** O `Retry-After` do `503` do emissor, para o QueryClient esperar (auth/transient.ts). */
  readonly retryAfter?: number;
  /** O `title` do servidor, para os avisos genéricos (`utils/failureNotice.ts`); a tela não o lê. */
  readonly title?: string;

  constructor(status: number, message: string, problem?: CurationProblem, retryAfter?: number) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
    this.retryAfter = retryAfter;
    this.title = problem?.title;
  }
}

// Default alinhado ao profile "http" do launchSettings.json de apps/api.
const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5017';

export async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await sessionFetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...init?.headers,
    },
  });

  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as CurationProblem | undefined;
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

/** O `code` do `ProblemDetails`, quando o erro é desta feature e o campo é texto. */
export function problemCode(error: unknown): string | undefined {
  if (!(error instanceof ApiError)) return undefined;
  const code = error.problem?.code;
  return typeof code === 'string' ? code : undefined;
}

/**
 * O `vendorStatus` do `502 vendor-error`, com os TRÊS estados do fio separados: um número (o
 * status que o fornecedor devolveu), `null` ESCRITO (o fornecedor respondeu `200` fora do
 * contrato) e `undefined` (o campo não veio, ou veio de outro tipo). Juntar o `null` e o
 * `undefined` faria uma resposta sem o campo passar por "fora do contrato", o que ela não disse.
 */
export function vendorStatusOf(error: unknown): number | null | undefined {
  if (!(error instanceof ApiError) || !error.problem) return undefined;
  if (!Object.prototype.hasOwnProperty.call(error.problem, 'vendorStatus')) return undefined;
  const value = error.problem.vendorStatus;
  if (value === null) return null;
  return typeof value === 'number' && Number.isInteger(value) ? value : undefined;
}

export function listCuratedModels(): Promise<CuratedProvider[]> {
  return request<CuratedProvider[]>('/providers/models');
}

export function listVendorModels(provider: string): Promise<VendorModels> {
  return request<VendorModels>(`/providers/${encodeURIComponent(provider)}/vendor-models`);
}

export function enableModel(provider: string, model: string): Promise<EnabledModel> {
  return request<EnabledModel>(`/providers/${encodeURIComponent(provider)}/models`, {
    method: 'POST',
    body: JSON.stringify({ model }),
  });
}

/**
 * O id vai na consulta, codificado: id de gateway compatível com OpenAI pode ter `/` (o cenário
 * "Id com barra" da #296), e `&`, `+` ou espaço quebrariam o parâmetro (design.md, D1, R7).
 */
export function retireModel(provider: string, model: string): Promise<void> {
  return request<void>(
    `/providers/${encodeURIComponent(provider)}/models?model=${encodeURIComponent(model)}`,
    { method: 'DELETE' },
  );
}

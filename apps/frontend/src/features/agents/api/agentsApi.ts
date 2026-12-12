import type {
  Agent,
  AgentMcpServerBinding,
  CreateAgentInput,
  UpdateAgentInput,
} from '../types/agent';
import { sessionFetch } from '../../../auth/session';
import { retryAfterSeconds } from '../../../auth/transient';

export interface ValidationProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly problem?: ValidationProblemDetails;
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
    this.retryAfter = retryAfter;
  }
}

// Default alinhado ao profile "http" do launchSettings.json de apps/api — sem
// isso, um `npm run dev` sem `.env` local monta a URL como "undefined/agents"
// (import.meta.env.VITE_API_BASE_URL fica undefined), que o browser resolve
// como caminho relativo em vez de falhar de forma clara.
const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5017';

export async function request<T>(path: string, init?: RequestInit): Promise<T> {
  // O token, a renovação e o `401` são do `sessionFetch` (design.md da change
  // painel-entra-pelo-emissor, D5 e D13); a URL, o erro e o corpo continuam daqui.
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

export function listAgents(): Promise<Agent[]> {
  return request<Agent[]>('/agents');
}

export function getAgent(id: string): Promise<Agent> {
  return request<Agent>(`/agents/${id}`);
}

export function createAgent(input: CreateAgentInput): Promise<Agent> {
  return request<Agent>('/agents', {
    method: 'POST',
    body: JSON.stringify(input),
  });
}

export function updateAgent(id: string, input: UpdateAgentInput): Promise<Agent> {
  return request<Agent>(`/agents/${id}`, {
    method: 'PUT',
    body: JSON.stringify(input),
  });
}

export function activateAgent(id: string): Promise<Agent> {
  return request<Agent>(`/agents/${id}/activate`, { method: 'POST' });
}

export function deactivateAgent(id: string): Promise<Agent> {
  return request<Agent>(`/agents/${id}/deactivate`, { method: 'POST' });
}

export function replaceAgentMcpServers(
  agentId: string,
  bindings: AgentMcpServerBinding[],
): Promise<Agent> {
  return request<Agent>(`/agents/${agentId}/mcp-servers`, {
    method: 'PUT',
    body: JSON.stringify({ mcpServers: bindings }),
  });
}

export function replaceAgentDelegations(agentId: string, targetAgentIds: string[]): Promise<Agent> {
  return request<Agent>(`/agents/${agentId}/delegations`, {
    method: 'PUT',
    body: JSON.stringify({ targetAgentIds }),
  });
}

// Substituição do conjunto inteiro, não vínculo por base: a API expõe uma rota
// só, PUT, e ela troca todo o conjunto (AgentKnowledgeBindingEndpoints). Enviar
// uma lista vazia é como se removem todos os vínculos — omitir o campo faz o
// servidor responder 400, então `knowledgeBaseIds` sempre vai no corpo
// (design.md, D3).
// O conjunto inteiro das operações de Ferramenta vinculadas (PUT /agents/{id}/http-tools; spec
// agent-http-tool-binding). A lista vazia remove todos os vínculos, e o campo ausente é 400, então `operationIds`
// sempre vai no corpo. A resposta é o agente, sem chave cuja ordem seja contrato: o `request<T>` daqui basta
// (change aba-ferramentas-do-agente, D11).
export function replaceAgentHttpTools(agentId: string, operationIds: string[]): Promise<Agent> {
  return request<Agent>(`/agents/${agentId}/http-tools`, {
    method: 'PUT',
    body: JSON.stringify({ operationIds }),
  });
}

export function replaceAgentKnowledgeBases(
  agentId: string,
  knowledgeBaseIds: string[],
): Promise<Agent> {
  return request<Agent>(`/agents/${agentId}/knowledge-bases`, {
    method: 'PUT',
    body: JSON.stringify({ knowledgeBaseIds }),
  });
}

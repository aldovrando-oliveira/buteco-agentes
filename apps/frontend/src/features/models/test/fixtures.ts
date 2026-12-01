import type { FakeReply } from '../../account/test/fakeAccountApi';
import type { CuratedProvider, VendorModels } from '../types';

// Os dados do quadro `ModelosProvedores.dc.html` (versão `1795578020-1055`), no formato do fio de
// `ProviderCurationResponses.cs` e `ProviderCurationErrors.cs` (`00e5afc`).

export { fakeAccountApi as fakeModelsApi, type FakeReply } from '../../account/test/fakeAccountApi';

export const CURATED = 'GET /providers/models';
export const vendorRoute = (provider: string) => `GET /providers/${provider}/vendor-models`;
export const enableRoute = (provider: string) => `POST /providers/${provider}/models`;
export const retireRoute = (provider: string) => `DELETE /providers/${provider}/models`;

export const OPENAI: CuratedProvider = {
  provider: 'openai',
  configured: true,
  models: [
    { id: 'gpt-5.6-luna', agentCount: 0 },
    { id: 'gpt-5.6-sol', agentCount: 6 },
    { id: 'gpt-5.6-terra', agentCount: 2 },
  ],
};

export const ANTHROPIC: CuratedProvider = {
  provider: 'anthropic',
  configured: true,
  models: [
    { id: 'claude-haiku-4-5', agentCount: 0 },
    { id: 'claude-opus-5', agentCount: 4 },
    { id: 'claude-sonnet-5', agentCount: 3 },
  ],
};

/** O Gemini do tweak `chaveGemini=sem-chave`. */
export const GEMINI_SEM_CHAVE: CuratedProvider = {
  provider: 'gemini',
  configured: false,
  models: [{ id: 'gemini-3.6-flash', agentCount: 1 }],
};

export const CURATED_LIST: CuratedProvider[] = [OPENAI, ANTHROPIC, GEMINI_SEM_CHAVE];

export const OPENAI_VENDOR: VendorModels = {
  provider: 'openai',
  filter: 'none',
  models: [
    { id: 'gpt-4o', displayName: null, enabled: false },
    { id: 'gpt-4o-mini', displayName: null, enabled: false },
    { id: 'gpt-5.6-luna', displayName: null, enabled: true },
    { id: 'gpt-5.6-sol', displayName: null, enabled: true },
    { id: 'gpt-5.6-terra', displayName: null, enabled: true },
    { id: 'text-embedding-3-large', displayName: null, enabled: false },
    { id: 'whisper-1', displayName: null, enabled: false },
  ],
};

export const ANTHROPIC_VENDOR: VendorModels = {
  provider: 'anthropic',
  filter: 'lifecycle-active',
  models: [
    { id: 'claude-haiku-4-5', displayName: 'Claude Haiku 4.5', enabled: true },
    { id: 'claude-opus-5', displayName: 'Claude Opus 5', enabled: true },
    { id: 'claude-opus-5-5', displayName: 'Claude Opus 5.5', enabled: false },
    { id: 'claude-sonnet-5', displayName: 'Claude Sonnet 5', enabled: true },
    { id: 'claude-sonnet-5-5', displayName: 'Claude Sonnet 5.5', enabled: false },
  ],
};

/** Um `ProblemDetails` da curadoria, com o `code` e os membros extras no corpo, como o fio. */
export function curationProblem(
  status: number,
  code: string,
  extra: Record<string, unknown> = {},
): FakeReply {
  return new Response(
    JSON.stringify({ title: 'título do servidor', status, code, ...extra }),
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  );
}

/** O `502 vendor-error`, com o `vendorStatus` escrito (número ou `null`). */
export function vendorError(vendorStatus: number | null, detail = 'detalhe do servidor'): FakeReply {
  return curationProblem(502, 'vendor-error', { vendorStatus, detail });
}

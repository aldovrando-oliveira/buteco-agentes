import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  createMcpServer,
  listMcpServers,
  testUnsavedMcpServerConnection,
  updateMcpServer,
} from './mcpServersApi';
import { signInForTest, signOutForTest } from '../../../test/authFakes';
import { sessionFetchContract } from '../../../test/sessionContract';

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('mcpServersApi: sessão pelo sessionFetch', () => {
  sessionFetchContract(() => listMcpServers());
});

// Nomes de fio do tipo OAuthClientCredentials, escritos aqui a partir da API
// (apps/api/src/Buteco.Api/McpServers/Requests/CreateMcpServerRequest.cs:16-21, com
// JsonPropertyName) e não derivados do tipo do frontend: se o código e o teste lessem a mesma
// fonte, um nome errado passaria nos dois (convenção 15, sexta forma; change
// telas-mcp-oauth-client-credentials, G4).
const OAUTH_WIRE_KEYS = [
  'oauthTokenUrl',
  'oauthClientId',
  'oauthScope',
  'oauthClientAuthMethod',
  'oauthAudience',
  'oauthSendResource',
];

describe('mcpServersApi: campos OAuth no fio', () => {
  function jsonResponse(body: unknown) {
    return new Response(JSON.stringify(body), {
      status: 200,
      headers: { 'Content-Type': 'application/json' },
    });
  }

  const oauthInput = {
    name: 'Ferramentas internas',
    description: '',
    url: 'https://mcp.exemplo.com/mcp',
    authType: 'OAuthClientCredentials' as const,
    credential: 's3cr3t',
    oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
    oauthClientId: 'buteco-agentes',
    oauthScope: 'mcp:tools',
    oauthClientAuthMethod: 'ClientSecretPost' as const,
    oauthAudience: 'https://api.exemplo.com',
    oauthSendResource: false,
  };

  async function bodyOf(call: () => Promise<unknown>) {
    signInForTest('token-de-teste');
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse({}));
    vi.stubGlobal('fetch', fetchMock);
    await call();
    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    signOutForTest();
    return JSON.parse(init.body as string) as Record<string, unknown>;
  }

  it('o cadastro envia os seis campos com os nomes de fio da API', async () => {
    const body = await bodyOf(() => createMcpServer(oauthInput));
    expect(
      Object.keys(body)
        .filter((key) => key.toLowerCase().startsWith('oauth'))
        .sort(),
    ).toEqual([...OAUTH_WIRE_KEYS].sort());
    expect(body).toMatchObject({
      authType: 'OAuthClientCredentials',
      oauthClientAuthMethod: 'ClientSecretPost',
      oauthSendResource: false,
    });
  });

  it('a atualização envia os seis campos com os nomes de fio da API', async () => {
    const body = await bodyOf(() => updateMcpServer('id-1', oauthInput));
    for (const key of OAUTH_WIRE_KEYS) expect(body).toHaveProperty(key);
  });

  it('o teste não salvo envia os seis campos com os nomes de fio da API', async () => {
    const testInput = {
      url: oauthInput.url,
      authType: oauthInput.authType,
      credential: oauthInput.credential,
      oauthTokenUrl: oauthInput.oauthTokenUrl,
      oauthClientId: oauthInput.oauthClientId,
      oauthScope: oauthInput.oauthScope,
      oauthClientAuthMethod: oauthInput.oauthClientAuthMethod,
      oauthAudience: oauthInput.oauthAudience,
      oauthSendResource: oauthInput.oauthSendResource,
    };
    const body = await bodyOf(() => testUnsavedMcpServerConnection(testInput));
    for (const key of OAUTH_WIRE_KEYS) expect(body).toHaveProperty(key);
  });
});

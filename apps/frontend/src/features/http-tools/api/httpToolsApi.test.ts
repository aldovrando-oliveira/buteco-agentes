import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  ApiError,
  listHttpTools,
  testSavedHttpToolToken,
  testUnsavedHttpToolToken,
  updateHttpTool,
} from './httpToolsApi';
import { sessionFetchContract } from '../../../test/sessionContract';

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('httpToolsApi: sessão pelo sessionFetch', () => {
  sessionFetchContract(() => listHttpTools());
});

describe('httpToolsApi: rotas e corpo', () => {
  function stubFetch(status = 200, body: unknown = {}) {
    const fetchMock = vi.fn(
      async () =>
        new Response(status === 204 ? null : JSON.stringify(body), {
          status,
          headers: { 'Content-Type': 'application/json' },
        }),
    );
    vi.stubGlobal('fetch', fetchMock);
    return fetchMock;
  }

  const call = (fetchMock: ReturnType<typeof stubFetch>) =>
    fetchMock.mock.calls[0] as unknown as [string, RequestInit];

  it('PUT /http-tools/{id} com o corpo como veio', async () => {
    const fetchMock = stubFetch(200, { id: 'f1' });
    await updateHttpTool('f1', {
      name: 'Pedidos',
      description: '',
      baseUrl: 'https://pedidos.exemplo.test/api',
      defaultTimeoutSeconds: 15,
      responseMaxCharacters: 8000,
      authType: 'None',
    });

    const [url, init] = call(fetchMock);
    expect(url).toMatch(/\/http-tools\/f1$/);
    expect(init.method).toBe('PUT');
    expect(JSON.parse(String(init.body))).toMatchObject({ baseUrl: 'https://pedidos.exemplo.test/api' });
  });

  it('os dois testes de token', async () => {
    let fetchMock = stubFetch(200, { success: true, failureReason: null, message: null });
    await testSavedHttpToolToken('f1');
    expect(call(fetchMock)[0]).toMatch(/\/http-tools\/f1\/token-test$/);

    fetchMock = stubFetch(200, { success: true, failureReason: null, message: null });
    await testUnsavedHttpToolToken({ baseUrl: 'https://b.test', authType: 'OAuthClientCredentials' });
    expect(call(fetchMock)[0]).toMatch(/\/http-tools\/token-test$/);
  });

  it('o 403 traz o title do problem+json', async () => {
    stubFetch(403, { title: 'Só o Admin altera a URL base e a URL de token de uma Ferramenta.' });
    const error = await listHttpTools().catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(403);
    expect((error as ApiError).title).toBe(
      'Só o Admin altera a URL base e a URL de token de uma Ferramenta.',
    );
  });
});

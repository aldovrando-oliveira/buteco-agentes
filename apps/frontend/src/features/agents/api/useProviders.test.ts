import { afterEach, describe, expect, it, vi } from 'vitest';
import { createElement, type PropsWithChildren } from 'react';
import { renderHook, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { PROVIDERS_KEY, useProvidersQuery } from './useProviders';
import type { ProviderCatalogEntry } from '../types/agent';

const providers: ProviderCatalogEntry[] = [
  { id: 'openai', models: ['gpt-5.6-sol', 'gpt-5.6-terra'] },
];

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

function createWrapper() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return {
    queryClient,
    Wrapper: ({ children }: PropsWithChildren) =>
      createElement(QueryClientProvider, { client: queryClient }, children),
  };
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('useProvidersQuery', () => {
  it('retorna a lista de providers em caso de sucesso', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse(providers)));
    const { Wrapper } = createWrapper();

    const { result } = renderHook(() => useProvidersQuery(), { wrapper: Wrapper });

    await waitFor(() => expect(result.current.isSuccess).toBe(true));
    expect(result.current.data).toEqual(providers);
  });

  it('expõe erro quando a chamada falha', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse({ title: 'Erro interno' }, 500)));
    const { Wrapper } = createWrapper();

    const { result } = renderHook(() => useProvidersQuery(), { wrapper: Wrapper });

    await waitFor(() => expect(result.current.isError).toBe(true));
  });

  // Spec `agent-catalog-ui`, "Tela montada de novo relê os provedores" (change
  // telas-curadoria-modelos, D5, R1; guarda 9.1). A `Infinity` da change frontend-selecao-provider-modelo
  // supunha uma lista que só muda com reinício, e a #296 desfez a premissa.
  it('remontar com a consulta obsoleta chama GET /providers de novo', async () => {
    const fetchMock = vi.fn().mockImplementation(async () => jsonResponse(providers));
    vi.stubGlobal('fetch', fetchMock);
    const { Wrapper } = createWrapper();

    const primeiro = renderHook(() => useProvidersQuery(), { wrapper: Wrapper });
    await waitFor(() => expect(primeiro.result.current.isSuccess).toBe(true));
    primeiro.unmount();

    const segundo = renderHook(() => useProvidersQuery(), { wrapper: Wrapper });
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(segundo.result.current.isFetching).toBe(false));
  });

  it('a chave é PROVIDERS_KEY, a que a curadoria invalida', () => {
    expect(PROVIDERS_KEY).toEqual(['providers']);
  });
});

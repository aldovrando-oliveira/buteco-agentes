import { describe, expect, it } from 'vitest';
import { renderHook, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { PropsWithChildren } from 'react';
import { PROVIDERS_KEY } from '../../agents/api/useProviders';
import { curatedModelsKey } from '../queryKeys';
import { useEnableModelMutation, useRetireModelMutation, useVendorModelsQuery } from './useModels';
import {
  OPENAI_VENDOR,
  curationProblem,
  enableRoute,
  fakeModelsApi,
  retireRoute,
  vendorRoute,
} from '../test/fixtures';

// As invalidações da D5 (R1, guarda 9.1): habilitar e retirar marcam obsoletas a lista curada E
// `GET /providers`, que alimenta o formulário e o selo do agente.

function setup() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  queryClient.setQueryData(curatedModelsKey, []);
  queryClient.setQueryData(PROVIDERS_KEY, []);
  const wrapper = ({ children }: PropsWithChildren) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  );
  const invalidated = () => ({
    curated: queryClient.getQueryState(curatedModelsKey)?.isInvalidated,
    providers: queryClient.getQueryState(PROVIDERS_KEY)?.isInvalidated,
  });
  return { queryClient, wrapper, invalidated };
}

describe('useModels', () => {
  it('habilitar invalida a lista curada e GET /providers', async () => {
    fakeModelsApi({ [enableRoute('openai')]: { status: 201, body: { provider: 'openai', model: 'gpt-4o' } } });
    const { wrapper, invalidated } = setup();
    const { result } = renderHook(() => useEnableModelMutation(), { wrapper });

    await result.current.mutateAsync({ provider: 'openai', model: 'gpt-4o' });

    expect(invalidated()).toEqual({ curated: true, providers: true });
  });

  it('retirar invalida a lista curada e GET /providers', async () => {
    fakeModelsApi({ [retireRoute('openai')]: { status: 204 } });
    const { wrapper, invalidated } = setup();
    const { result } = renderHook(() => useRetireModelMutation(), { wrapper });

    await result.current.mutateAsync({ provider: 'openai', model: 'gpt-5.6-luna' });

    expect(invalidated()).toEqual({ curated: true, providers: true });
  });

  it('o 404 model-not-enabled também invalida; o 403 não', async () => {
    const api = fakeModelsApi({ [retireRoute('openai')]: curationProblem(404, 'model-not-enabled') });
    const a = setup();
    const r1 = renderHook(() => useRetireModelMutation(), { wrapper: a.wrapper });
    await r1.result.current.mutateAsync({ provider: 'openai', model: 'x' }).catch(() => undefined);
    await waitFor(() => expect(a.invalidated()).toEqual({ curated: true, providers: true }));

    api.on(retireRoute('openai'), { status: 403 });
    const b = setup();
    const r2 = renderHook(() => useRetireModelMutation(), { wrapper: b.wrapper });
    await r2.result.current.mutateAsync({ provider: 'openai', model: 'x' }).catch(() => undefined);
    expect(b.invalidated()).toEqual({ curated: false, providers: false });
  });

  it('habilitar que falha não invalida nada', async () => {
    fakeModelsApi({ [enableRoute('openai')]: curationProblem(422, 'model-not-listed') });
    const { wrapper, invalidated } = setup();
    const { result } = renderHook(() => useEnableModelMutation(), { wrapper });

    await result.current.mutateAsync({ provider: 'openai', model: 'x' }).catch(() => undefined);

    expect(invalidated()).toEqual({ curated: false, providers: false });
  });

  it('as opções só consultam com o painel aberto, e sem repetir a falha', async () => {
    const api = fakeModelsApi({ [vendorRoute('openai')]: curationProblem(503, 'vendor-unavailable') });
    const { wrapper } = setup();

    const fechado = renderHook(() => useVendorModelsQuery(null), { wrapper });
    expect(fechado.result.current.fetchStatus).toBe('idle');

    const aberto = renderHook(() => useVendorModelsQuery('openai'), { wrapper });
    await waitFor(() => expect(aberto.result.current.isError).toBe(true));
    expect(api.calls(vendorRoute('openai'))).toHaveLength(1);

    api.on(vendorRoute('openai'), { status: 200, body: OPENAI_VENDOR });
  });
});

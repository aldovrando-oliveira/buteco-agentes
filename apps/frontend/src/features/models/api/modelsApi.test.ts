import { describe, expect, it } from 'vitest';
import {
  ApiError,
  enableModel,
  listCuratedModels,
  listVendorModels,
  problemCode,
  retireModel,
  vendorStatusOf,
} from './modelsApi';
import {
  CURATED,
  CURATED_LIST,
  OPENAI_VENDOR,
  curationProblem,
  enableRoute,
  fakeModelsApi,
  retireRoute,
  vendorError,
  vendorRoute,
} from '../test/fixtures';

// As quatro rotas da curadoria da #296 (spec `llm-model-curation`), pelo `request<T>` real em
// cima do `fetch` falso: método, caminho, consulta e corpo.

const urlOf = (api: ReturnType<typeof fakeModelsApi>, index = 0) =>
  new URL(api.fetch.mock.calls[index][0] as string, 'http://localhost');

describe('modelsApi', () => {
  it('lê a lista curada em GET /providers/models', async () => {
    const api = fakeModelsApi({ [CURATED]: { status: 200, body: CURATED_LIST } });

    await expect(listCuratedModels()).resolves.toEqual(CURATED_LIST);
    expect(api.calls(CURATED)).toHaveLength(1);
  });

  it('lê as opções do fornecedor em GET /providers/{provider}/vendor-models', async () => {
    const api = fakeModelsApi({ [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR } });

    await expect(listVendorModels('openai')).resolves.toEqual(OPENAI_VENDOR);
    expect(api.calls(vendorRoute('openai'))).toHaveLength(1);
  });

  it('habilita com POST e o corpo { model }', async () => {
    const api = fakeModelsApi({
      [enableRoute('openai')]: { status: 201, body: { provider: 'openai', model: 'gpt-4o' } },
    });

    await expect(enableModel('openai', 'gpt-4o')).resolves.toEqual({ provider: 'openai', model: 'gpt-4o' });
    expect(api.calls(enableRoute('openai'))[0].body).toEqual({ model: 'gpt-4o' });
  });

  it('retira com DELETE ?model=, e o 204 resolve sem corpo', async () => {
    const api = fakeModelsApi({ [retireRoute('openai')]: { status: 204 } });

    await expect(retireModel('openai', 'gpt-5.6-luna')).resolves.toBeUndefined();
    expect(urlOf(api).search).toBe('?model=gpt-5.6-luna');
  });

  // R7: id de gateway com barra (cenário "Id com barra" da #296) e com os caracteres que
  // quebrariam a consulta.
  it.each([
    ['org/modelo-x', '?model=org%2Fmodelo-x', 'org/modelo-x'],
    ['a&b=c', '?model=a%26b%3Dc', 'a&b=c'],
    ['m+1 2', '?model=m%2B1%202', 'm+1 2'],
  ])('o id %s vai codificado na consulta', async (id, search, lido) => {
    const api = fakeModelsApi({ [retireRoute('openai')]: { status: 204 } });

    await retireModel('openai', id);

    expect(urlOf(api).search).toBe(search);
    // E o servidor lê o mesmo id de volta, como o `[FromQuery] string model` do apps/api.
    expect(urlOf(api).searchParams.get('model')).toBe(lido);
  });

  it('a falha vira ApiError com o ProblemDetails inteiro', async () => {
    fakeModelsApi({ [vendorRoute('openai')]: vendorError(401) });

    const error = await listVendorModels('openai').catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(502);
    expect(problemCode(error)).toBe('vendor-error');
    expect(vendorStatusOf(error)).toBe(401);
  });
});

describe('vendorStatusOf', () => {
  const erro = (problem: Record<string, unknown>) => new ApiError(502, 't', problem);

  it('separa o número, o null escrito e o campo ausente', () => {
    expect(vendorStatusOf(erro({ code: 'vendor-error', vendorStatus: 404 }))).toBe(404);
    expect(vendorStatusOf(erro({ code: 'vendor-error', vendorStatus: null }))).toBeNull();
    expect(vendorStatusOf(erro({ code: 'vendor-error' }))).toBeUndefined();
  });

  it('valor de outro tipo não é status', () => {
    expect(vendorStatusOf(erro({ vendorStatus: '401' }))).toBeUndefined();
    expect(vendorStatusOf(erro({ vendorStatus: 401.5 }))).toBeUndefined();
  });

  it('erro que não é desta feature não tem status nem code', () => {
    expect(vendorStatusOf(new Error('x'))).toBeUndefined();
    expect(problemCode(new Error('x'))).toBeUndefined();
  });

  it('o 409 da chave que saiu traz o code e nenhum vendorStatus', async () => {
    fakeModelsApi({ [enableRoute('gemini')]: curationProblem(409, 'provider-not-configured') });

    const error = await enableModel('gemini', 'x').catch((e: unknown) => e);

    expect(problemCode(error)).toBe('provider-not-configured');
    expect(vendorStatusOf(error)).toBeUndefined();
  });
});

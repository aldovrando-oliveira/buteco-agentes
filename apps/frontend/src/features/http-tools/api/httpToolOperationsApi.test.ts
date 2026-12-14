import { afterEach, describe, expect, it, vi } from 'vitest';
import { sessionFetchContract } from '../../../test/sessionContract';
import { keysOf, member, parseOrderedJson } from '../utils/orderedJson';
import type { HttpToolOperationInput } from '../types/httpToolOperation';
import { ApiError } from './httpToolsApi';
import {
  createHttpToolOperation,
  deleteHttpToolOperation,
  getHttpToolOperation,
  listHttpToolOperations,
  previewHttpToolOperationDraft,
  testHttpToolOperation,
  updateHttpToolOperation,
} from './httpToolOperationsApi';

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('httpToolOperationsApi: sessão pelo sessionFetch', () => {
  sessionFetchContract(() => listHttpToolOperations('f1'));
});

// O texto como a API manda: a ordem das chaves é a da resposta, inclusive a chave numérica "10".
const OPERATION_TEXT =
  '{"id":"o1","httpToolId":"f1","method":"POST","path":"/pedidos","functionName":"criar_pedido",' +
  '"functionDescription":"Cria.","askConfirmation":true,"timeoutSeconds":null,"responseMaxCharacters":null,' +
  '"parameters":[],"body":{"type":"object","properties":{"zeta":{"type":"string"},"10":{"type":"integer"},' +
  '"alfa":{"type":"boolean"}},"required":["zeta","10"]},"createdAt":"x","updatedAt":"y"}';

const DRAFT: HttpToolOperationInput = {
  method: 'POST',
  path: '/pedidos',
  functionName: 'criar_pedido',
  functionDescription: 'Cria.',
  askConfirmation: false,
  timeoutSeconds: null,
  responseMaxCharacters: null,
  parameters: [{ name: 'api_key', location: 'Query', type: 'String', source: 'Fixed', secret: true }],
  body: parseOrderedJson('{"type":"object","properties":{"zeta":{"type":"string"},"10":{"type":"integer"}}}'),
};

function stubText(status: number, text: string | null) {
  const fetchMock = vi.fn(
    async () => new Response(text, { status, headers: { 'Content-Type': 'application/json' } }),
  );
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

const call = (fetchMock: ReturnType<typeof stubText>) =>
  fetchMock.mock.calls[0] as unknown as [string, RequestInit];

describe('httpToolOperationsApi: ordem das chaves (D3)', () => {
  // GUARDA G112: reprova com a resposta lida por response.json() (a chave "10" vai para a frente).
  it('a operação lida mantém a ordem do body, com a chave numérica', async () => {
    stubText(200, OPERATION_TEXT);

    const operation = await getHttpToolOperation('f1', 'o1');

    expect(keysOf(member(operation.body!, 'properties'))).toEqual(['zeta', '10', 'alfa']);
    expect(operation.functionName).toBe('criar_pedido');
    expect(operation.timeoutSeconds).toBeNull();
  });

  it('a lista lê cada operação pelo parser ordenado', async () => {
    stubText(200, `[${OPERATION_TEXT}]`);

    const [operation] = await listHttpToolOperations('f1');

    expect(keysOf(member(operation.body!, 'properties'))).toEqual(['zeta', '10', 'alfa']);
  });

  it('a função da prévia mantém a ordem da resposta', async () => {
    stubText(
      200,
      '{"function":{"name":"f","description":"d","parameters":{"type":"object","properties":{"body":' +
        '{"type":"object","properties":{"zeta":{},"10":{}}}}}},"request":{"method":"POST","url":"u",' +
        '"fixedValues":[{"name":"api_key","location":"Query","value":"********","secret":true}],' +
        '"timeoutSeconds":15,"responseMaxCharacters":8000}}',
    );

    const preview = await previewHttpToolOperationDraft('f1', DRAFT);

    const body = member(member(member(preview.function, 'parameters'), 'properties'), 'body');
    expect(keysOf(member(body, 'properties'))).toEqual(['zeta', '10']);
    expect(preview.request.fixedValues[0].value).toBe('********');
  });
});

describe('httpToolOperationsApi: rotas e corpos', () => {
  it('POST da operação com o body na ordem da árvore e o secreto sem fixedValue', async () => {
    const fetchMock = stubText(201, OPERATION_TEXT);

    await createHttpToolOperation('f1', DRAFT);

    const [url, init] = call(fetchMock);
    expect(url).toMatch(/\/http-tools\/f1\/operations$/);
    expect(init.method).toBe('POST');
    expect(init.body).toBe(
      '{"method":"POST","path":"/pedidos","functionName":"criar_pedido","functionDescription":"Cria.",' +
        '"askConfirmation":false,"timeoutSeconds":null,"responseMaxCharacters":null,' +
        '"parameters":[{"name":"api_key","location":"Query","type":"String","source":"Fixed","secret":true}],' +
        '"body":{"type":"object","properties":{"zeta":{"type":"string"},"10":{"type":"integer"}}}}',
    );
  });

  it('PUT da operação, sem body quando não há', async () => {
    const fetchMock = stubText(200, OPERATION_TEXT);

    await updateHttpToolOperation('f1', 'o1', { ...DRAFT, method: 'GET', body: undefined });

    const [url, init] = call(fetchMock);
    expect(url).toMatch(/\/http-tools\/f1\/operations\/o1$/);
    expect(init.method).toBe('PUT');
    expect(JSON.parse(init.body as string)).not.toHaveProperty('body');
  });

  it('DELETE com 204', async () => {
    const fetchMock = stubText(204, null);

    await expect(deleteHttpToolOperation('f1', 'o1')).resolves.toBeUndefined();

    const [url, init] = call(fetchMock);
    expect(url).toMatch(/\/http-tools\/f1\/operations\/o1$/);
    expect(init.method).toBe('DELETE');
  });

  it('prévia sempre pelo rascunho', async () => {
    const fetchMock = stubText(200, '{"function":{},"request":{}}');

    await previewHttpToolOperationDraft('f1', DRAFT);

    const [url, init] = call(fetchMock);
    expect(url).toMatch(/\/http-tools\/f1\/operations\/preview$/);
    expect(init.method).toBe('POST');
  });

  it('teste do rascunho novo e da salva, só com os três campos', async () => {
    const result =
      '{"outcome":"Delivered","request":null,"response":null,"modelText":"ok","problems":[],"message":null}';
    const fetchMock = stubText(200, result);

    await testHttpToolOperation('f1', undefined, {
      operation: DRAFT,
      arguments: parseOrderedJson('{"id":"42"}'),
      confirmSideEffects: true,
    });
    const [newUrl, newInit] = call(fetchMock);
    expect(newUrl).toMatch(/\/http-tools\/f1\/operations\/test$/);
    expect(Object.keys(JSON.parse(newInit.body as string) as object)).toEqual([
      'operation',
      'arguments',
      'confirmSideEffects',
    ]);
    expect(JSON.parse(newInit.body as string)).toMatchObject({
      arguments: { id: '42' },
      confirmSideEffects: true,
    });

    fetchMock.mockClear();
    fetchMock.mockResolvedValue(new Response(result, { status: 200 }));
    await testHttpToolOperation('f1', 'o1', {
      operation: DRAFT,
      arguments: parseOrderedJson('{}'),
      confirmSideEffects: false,
    });
    expect(call(fetchMock)[0]).toMatch(/\/http-tools\/f1\/operations\/o1\/test$/);
  });

  it('400 vira ApiError com os erros por campo', async () => {
    stubText(400, '{"title":"x","status":400,"errors":{"parameters[0].fixedValue":["Informe o valor secreto."]}}');

    const error = await createHttpToolOperation('f1', DRAFT).catch((failure: unknown) => failure);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).problem?.errors?.['parameters[0].fixedValue']).toEqual([
      'Informe o valor secreto.',
    ]);
  });
});

import { describe, expect, it } from 'vitest';
import { ApiError } from './api/modelsApi';
import { vendorOutcome, vendorPanelState } from './vendorState';
import { OPENAI_VENDOR } from './test/fixtures';

// A tabela da D4 (design.md da change telas-curadoria-modelos), linha a linha.

const erro = (status: number, problem?: Record<string, unknown>) => new ApiError(status, 't', problem);

describe('vendorOutcome', () => {
  it.each([
    ['503 vendor-unavailable', erro(503, { code: 'vendor-unavailable' }), { kind: 'indisponivel' }],
    ['502 vendorStatus 401', erro(502, { code: 'vendor-error', vendorStatus: 401 }), { kind: 'erro-chave' }],
    ['502 vendorStatus 403', erro(502, { code: 'vendor-error', vendorStatus: 403 }), { kind: 'erro-chave' }],
    ['502 vendorStatus 404', erro(502, { code: 'vendor-error', vendorStatus: 404 }), { kind: 'erro-sem-lista' }],
    ['502 vendorStatus 500', erro(502, { code: 'vendor-error', vendorStatus: 500 }), { kind: 'erro-outro', status: 500 }],
    ['502 vendorStatus 429', erro(502, { code: 'vendor-error', vendorStatus: 429 }), { kind: 'erro-outro', status: 429 }],
    ['502 vendorStatus null', erro(502, { code: 'vendor-error', vendorStatus: null }), { kind: 'erro-sem-status' }],
    ['502 sem vendorStatus', erro(502, { code: 'vendor-error' }), { kind: 'erro-sem-status' }],
    ['409 provider-not-configured', erro(409, { code: 'provider-not-configured' }), { kind: 'sem-chave' }],
    ['403 do papel', erro(403), { kind: 'negado' }],
    ['404 provider-not-found', erro(404, { code: 'provider-not-found' }), { kind: 'erro-sem-status' }],
    ['400 do campo', erro(400, { errors: { model: ['Informe o modelo.'] } }), { kind: 'erro-sem-status' }],
    ['rede', new TypeError('Failed to fetch'), { kind: 'erro-sem-status' }],
  ])('%s', (_nome, error, esperado) => {
    expect(vendorOutcome(error)).toEqual(esperado);
  });

  // R2: o texto sai de `code` e `vendorStatus`, nunca do `detail` nem do `title`.
  it('NEGATIVO: o detail e o title não mudam o estado', () => {
    const a = erro(502, { code: 'vendor-error', vendorStatus: 401, detail: 'Invalid API key', title: 'A' });
    const b = erro(502, { code: 'vendor-error', vendorStatus: 401, detail: 'status 404 not found', title: 'B' });
    const c = erro(502, { code: 'vendor-error', vendorStatus: 500, detail: 'vendorStatus 401' });

    expect(vendorOutcome(a)).toEqual(vendorOutcome(b));
    expect(vendorOutcome(c)).toEqual({ kind: 'erro-outro', status: 500 });
  });

  it('NEGATIVO: o code certo com o status errado não é aceito como o caso', () => {
    expect(vendorOutcome(erro(500, { code: 'vendor-unavailable' }))).toEqual({ kind: 'erro-sem-status' });
  });
});

describe('vendorPanelState', () => {
  it('em voo é carregando, mesmo com dado ou erro antigos', () => {
    expect(vendorPanelState(OPENAI_VENDOR, undefined, true)).toEqual({ kind: 'carregando' });
    expect(vendorPanelState(undefined, erro(503, { code: 'vendor-unavailable' }), true)).toEqual({
      kind: 'carregando',
    });
  });

  it('com itens é a lista', () => {
    expect(vendorPanelState(OPENAI_VENDOR, null, false)).toEqual({ kind: 'lista', data: OPENAI_VENDOR });
  });

  // Convenção 13: `200` com `[]` é a resposta que chegou dizendo que não há, e não falha (R3).
  it('200 com models: [] é vazio, não erro', () => {
    const vazio = { provider: 'openai', filter: 'none', models: [] };
    expect(vendorPanelState(vazio, null, false)).toEqual({ kind: 'vazio', data: vazio });
  });
});

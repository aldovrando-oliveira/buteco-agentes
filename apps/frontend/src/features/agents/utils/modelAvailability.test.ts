import { describe, expect, it } from 'vitest';
import { modelNotEnabled } from './modelAvailability';
import type { ProviderCatalogEntry } from '../types/agent';

// A regra da D5 (design.md da change telas-curadoria-modelos; spec `agent-catalog-ui`,
// "Indicador de modelo não habilitado na lista e no detalhe"), ramo a ramo.

const PROVIDERS: ProviderCatalogEntry[] = [
  { id: 'openai', models: ['gpt-5.6-sol', 'gpt-5.6-terra'] },
  { id: 'anthropic', models: ['claude-haiku-4-5', 'claude-sonnet-5'] },
];

describe('modelNotEnabled', () => {
  it('provedor na resposta e modelo fora da lista dele: true', () => {
    expect(modelNotEnabled({ provider: 'anthropic', model: 'claude-opus-5' }, PROVIDERS)).toBe(true);
  });

  it('modelo na lista do provedor: false', () => {
    expect(modelNotEnabled({ provider: 'openai', model: 'gpt-5.6-sol' }, PROVIDERS)).toBe(false);
  });

  it('modelo habilitado só para OUTRO provedor: true', () => {
    expect(modelNotEnabled({ provider: 'openai', model: 'claude-sonnet-5' }, PROVIDERS)).toBe(true);
  });

  it('provedor com models: [] (chave e nenhum modelo): true', () => {
    expect(modelNotEnabled({ provider: 'openai', model: 'gpt-5.6-sol' }, [{ id: 'openai', models: [] }])).toBe(true);
  });

  it('igualdade exata, como o EXISTS do par: caixa diferente não é o mesmo modelo', () => {
    expect(modelNotEnabled({ provider: 'openai', model: 'GPT-5.6-sol' }, PROVIDERS)).toBe(true);
  });

  // Os três "não sei" e o "é outro indicador" (convenção 13; guarda 9.5).
  it('NEGATIVO: sem a resposta de GET /providers (em voo ou em falha), false', () => {
    expect(modelNotEnabled({ provider: 'anthropic', model: 'claude-opus-5' }, undefined)).toBe(false);
  });

  it('NEGATIVO: provedor fora da resposta (sem chave), false', () => {
    expect(modelNotEnabled({ provider: 'gemini', model: 'gemini-3.6-flash' }, PROVIDERS)).toBe(false);
  });

  it('NEGATIVO: lista vazia de provedores (nenhum com chave), false', () => {
    expect(modelNotEnabled({ provider: 'openai', model: 'gpt-5.6-sol' }, [])).toBe(false);
  });

  it.each([
    [null, 'gpt-5.6-sol'],
    ['openai', null],
    [null, null],
  ])('NEGATIVO: provider %s / model %s é o "Precisa de reconfiguração", false', (provider, model) => {
    expect(modelNotEnabled({ provider, model }, PROVIDERS)).toBe(false);
  });
});

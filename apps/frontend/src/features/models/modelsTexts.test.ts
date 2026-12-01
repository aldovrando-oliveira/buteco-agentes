import { describe, expect, it } from 'vitest';
import {
  KNOWN_FILTERS,
  agentCountText,
  emptyProviderText,
  enabledText,
  filterText,
  panelTitle,
  providerName,
  retireConfirmText,
  retiredText,
  vendorFailureText,
} from './modelsTexts';

// Os textos do quadro `ModelosProvedores` (versão `1795578020-1055`) e os da tabela M/A do
// design.md da change telas-curadoria-modelos. Literais escritos aqui, e não lidos do módulo, para
// que o teste não seja circular (convenção 15, sexta forma).

const AINDA = 'Os modelos já habilitados continuam valendo e podem ser retirados.';

describe('modelsTexts', () => {
  it('o critério pelo valor de filter, os três do quadro', () => {
    expect(KNOWN_FILTERS).toEqual(['none', 'lifecycle-active', 'supports-generate-content']);
    expect(filterText('none')).toBe(
      'A OpenAI não informa o tipo de cada modelo. A lista traz tudo o que a chave alcança, inclusive modelos de embedding, imagem e áudio, que não servem para agentes.',
    );
    expect(filterText('lifecycle-active')).toBe(
      'Só os modelos que a Anthropic mantém ativos. Os descontinuados não são oferecidos para habilitar.',
    );
    expect(filterText('supports-generate-content')).toBe(
      'Só os modelos que o Gemini declara aceitar geração de conteúdo. Isso não garante que o modelo converse: alguns geram imagem ou áudio.',
    );
  });

  // R9 e convenção 13: valor desconhecido é neutro, sem texto, nem o de outro valor.
  it.each(['family-chat', '', 'toString', 'constructor'])(
    'NEGATIVO: o critério desconhecido %j não tem texto',
    (filtro) => {
      expect(filterText(filtro)).toBeNull();
    },
  );

  it('os textos de falha do fornecedor, pelo estado', () => {
    expect(vendorFailureText({ kind: 'indisponivel' })).toBe(
      `O fornecedor não respondeu. Não é possível habilitar modelo novo agora. ${AINDA}`,
    );
    expect(vendorFailureText({ kind: 'erro-chave' })).toBe(
      `O fornecedor recusou a consulta. Confira a chave deste provedor no ambiente do servidor. ${AINDA}`,
    );
    expect(vendorFailureText({ kind: 'erro-sem-lista' })).toBe(
      `O fornecedor não publica a lista de modelos neste endereço. Sem a lista, não há modelo novo para habilitar. ${AINDA}`,
    );
    expect(vendorFailureText({ kind: 'erro-outro', status: 500 })).toBe(
      `O fornecedor respondeu com erro (resposta 500). Não é possível habilitar modelo novo agora. ${AINDA}`,
    );
    expect(vendorFailureText({ kind: 'erro-outro', status: 429 })).toContain('(resposta 429)');
    expect(vendorFailureText({ kind: 'erro-sem-status' })).toBe(
      `O fornecedor respondeu de um jeito que o painel não reconhece. Não é possível habilitar modelo novo agora. ${AINDA}`,
    );
  });

  it('nome e título do painel por id, e o desconhecido neutro (M4)', () => {
    expect(panelTitle('openai')).toBe('Modelos que a OpenAI lista para a chave deste ambiente');
    expect(panelTitle('anthropic')).toBe('Modelos que a Anthropic lista para a chave deste ambiente');
    expect(panelTitle('gemini')).toBe('Modelos que o Gemini lista para a chave deste ambiente');
    expect(panelTitle('mistral')).toBe('Modelos que o fornecedor lista para a chave deste ambiente');
    expect(providerName('gemini')).toBe('Gemini');
    expect(providerName('mistral')).toBe('mistral');
  });

  it('a contagem medida, com o zero dito', () => {
    expect(agentCountText(0)).toBe('Nenhum');
    expect(agentCountText(1)).toBe('1 agente');
    expect(agentCountText(6)).toBe('6 agentes');
  });

  it('o provedor sem modelo, pelos dois valores de configured (V3 da #296)', () => {
    expect(emptyProviderText(true)).toBe(
      'Nenhum modelo habilitado para este provedor. Ele aparece no formulário de agente, mas sem modelo para escolher.',
    );
    expect(emptyProviderText(false)).toBe('Nenhum modelo habilitado para este provedor.');
  });

  it('a confirmação com a chave, os textos do quadro', () => {
    expect(retireConfirmText(4, true)).toBe(
      '4 agentes usam este modelo e passam a recusar novas tarefas até serem editados para um modelo habilitado.',
    );
    expect(retireConfirmText(1, true)).toBe(
      '1 agente usa este modelo e passa a recusar novas tarefas até ser editado para um modelo habilitado.',
    );
    expect(retireConfirmText(0, true)).toBe(
      'Nenhum agente usa este modelo. Ele deixa de aparecer no formulário de agente.',
    );
  });

  // R13 e M1 (Q1, decidida pelo dono em 25/11/2026).
  it('a confirmação sem a chave não afirma mudança que a retirada não causa', () => {
    expect(retireConfirmText(3, false)).toBe(
      '3 agentes usam este modelo. Eles já recusam tarefas pela falta da chave e, sem o modelo habilitado, continuarão recusando quando a chave voltar, até serem editados.',
    );
    expect(retireConfirmText(1, false)).toBe(
      '1 agente usa este modelo. Ele já recusa tarefas pela falta da chave e, sem o modelo habilitado, continuará recusando quando a chave voltar, até ser editado.',
    );
    expect(retireConfirmText(0, false)).toBe('Nenhum agente usa este modelo.');
    for (const n of [0, 1, 3]) {
      expect(retireConfirmText(n, false)).not.toMatch(/passa(m)? a recusar|deixa de aparecer/);
    }
  });

  it('a faixa depois de retirar', () => {
    expect(retiredText('claude-opus-5', 4, true, true)).toBe(
      'claude-opus-5 retirado. 4 agentes passam a recusar novas tarefas.',
    );
    expect(retiredText('x', 1, true, true)).toBe('x retirado. 1 agente passa a recusar novas tarefas.');
    expect(retiredText('gpt-5.6-luna', 0, true, true)).toBe('gpt-5.6-luna retirado.');
    // Sem a chave (M1) e no 404 de outra pessoa (M9): sem contagem.
    expect(retiredText('gemini-3.6-flash', 1, false, true)).toBe('gemini-3.6-flash retirado.');
    expect(retiredText('claude-opus-5', 4, true, false)).toBe('claude-opus-5 retirado.');
  });

  it('a faixa depois de habilitar', () => {
    expect(enabledText('gpt-4o')).toBe('gpt-4o habilitado. Já pode ser escolhido no formulário de agente.');
  });
});

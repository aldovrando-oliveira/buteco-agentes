import { describe, expect, it } from 'vitest';
import {
  boxState,
  draftFromAgent,
  isDraftDirty,
  markAll,
  operationIdsToSend,
  pruneToOperations,
  seenCollisions,
  toggleOperation,
  totalOperations,
  unmarkAll,
} from './httpToolBindingDraft';
import { BEARER_TOOL, OAUTH_TOOL, agentWith, operationWith } from '../../http-tools/test/fixtures';

const A = { ...BEARER_TOOL, id: 'A', name: 'Pedidos', operationCount: 3 };
const B = { ...OAUTH_TOOL, id: 'B', name: 'Estoque', operationCount: 2, isActive: false };
const opsA = [
  operationWith({ id: 'a1', httpToolId: 'A', functionName: 'buscar_pedido' }),
  operationWith({ id: 'a2', httpToolId: 'A', functionName: 'criar_pedido', method: 'POST' }),
  operationWith({ id: 'a3', httpToolId: 'A', functionName: 'cancelar_pedido', method: 'POST' }),
];
const opsB = [
  operationWith({ id: 'b1', httpToolId: 'B', functionName: 'criar_pedido', method: 'POST' }),
  operationWith({ id: 'b2', httpToolId: 'B', functionName: 'consultar_estoque' }),
];

describe('draftFromAgent', () => {
  it('lê httpTools por Ferramenta', () => {
    expect(draftFromAgent(agentWith('ag', 'Agente', [{ id: 'A', operationIds: ['a1', 'a2'] }]))).toEqual({
      A: ['a1', 'a2'],
    });
  });

  it('httpTools ausente vale como vazio', () => {
    const agent = agentWith('ag', 'Agente', undefined);
    delete agent.httpTools;
    expect(draftFromAgent(agent)).toEqual({});
  });
});

describe('totalOperations e boxState', () => {
  it('o M vem do operationCount até a lista ser lida, e da lista depois (a lista vale se divergir)', () => {
    expect(totalOperations(A, undefined)).toBe(3);
    expect(totalOperations(A, [...opsA, operationWith({ id: 'a4' })])).toBe(4);
  });

  it('os três estados da caixa', () => {
    expect(boxState(0, 3)).toBe('unchecked');
    expect(boxState(2, 3)).toBe('indeterminate');
    expect(boxState(3, 3)).toBe('checked');
  });
});

describe('marcar e desmarcar', () => {
  it('marcar todas põe todas as operações da lista', () => {
    expect(markAll({}, 'A', opsA)).toEqual({ A: ['a1', 'a2', 'a3'] });
  });

  it('desmarcar todas tira a Ferramenta do rascunho, sem precisar da lista', () => {
    expect(unmarkAll({ A: ['a1'], B: ['b1'] }, 'A')).toEqual({ B: ['b1'] });
  });

  it('marcar uma função de Ferramenta não vinculada a vincula; desmarcar a última a desvincula', () => {
    const marcado = toggleOperation({}, 'B', 'b1', true);
    expect(marcado).toEqual({ B: ['b1'] });
    expect(toggleOperation(marcado, 'B', 'b1', false)).toEqual({});
  });

  it('marcar duas vezes não repete o id', () => {
    expect(toggleOperation({ A: ['a1'] }, 'A', 'a1', true)).toEqual({ A: ['a1'] });
  });
});

describe('pruneToOperations', () => {
  it('a operação vinculada que a lista não tem mais sai em silêncio', () => {
    expect(pruneToOperations({ A: ['a1', 'x'] }, 'A', opsA)).toEqual({ A: ['a1'] });
  });

  it('sem mudança devolve o mesmo objeto', () => {
    const draft = { A: ['a1'] };
    expect(pruneToOperations(draft, 'A', opsA)).toBe(draft);
  });
});

describe('isDraftDirty', () => {
  it('a ordem não é diferença', () => {
    expect(isDraftDirty({ A: ['a2', 'a1'] }, { A: ['a1', 'a2'] })).toBe(false);
  });

  it('uma função a mais é diferença', () => {
    expect(isDraftDirty({ A: ['a1', 'a2'] }, { A: ['a1'] })).toBe(true);
  });
});

describe('operationIdsToSend', () => {
  it('Ferramentas na ordem do catálogo e operações na ordem da lista lida', () => {
    expect(operationIdsToSend({ B: ['b2', 'b1'], A: ['a3', 'a1'] }, [A, B], { A: opsA, B: opsB })).toEqual([
      'a1',
      'a3',
      'b1',
      'b2',
    ]);
  });

  it('sem lista lida, os ids vão na ordem do rascunho', () => {
    expect(operationIdsToSend({ A: ['a3', 'a1'] }, [A, B], {})).toEqual(['a3', 'a1']);
  });

  it('rascunho vazio envia a lista vazia', () => {
    expect(operationIdsToSend({}, [A, B], {})).toEqual([]);
  });
});

describe('seenCollisions', () => {
  it('duas funções marcadas com o mesmo nome em Ferramentas diferentes (a inativa conta)', () => {
    expect(seenCollisions({ A: ['a2'], B: ['b1'] }, [A, B], { A: opsA, B: opsB })).toEqual([
      {
        functionName: 'criar_pedido',
        httpTools: [
          { id: 'A', name: 'Pedidos' },
          { id: 'B', name: 'Estoque' },
        ],
        operationIds: ['a2', 'b1'],
      },
    ]);
  });

  it('a comparação é sensível a caixa', () => {
    const opsBCaixa = [operationWith({ id: 'b1', httpToolId: 'B', functionName: 'Criar_pedido' })];
    expect(seenCollisions({ A: ['a2'], B: ['b1'] }, [A, B], { A: opsA, B: opsBCaixa })).toEqual([]);
  });

  it('a função desmarcada não colide', () => {
    expect(seenCollisions({ A: ['a1'], B: ['b1'] }, [A, B], { A: opsA, B: opsB })).toEqual([]);
  });

  it('Ferramenta sem a lista lida não entra na conferência', () => {
    expect(seenCollisions({ A: ['a2'], B: ['b1'] }, [A, B], { A: opsA })).toEqual([]);
  });
});

import { describe, expect, it } from 'vitest';
import { ApiError } from '../api/httpToolsApi';
import { operationErrorsFrom, testErrorsFrom } from './operationErrors';

const bad = (errors: Record<string, string[]>) => new ApiError(400, 'x', { status: 400, errors });

describe('operationErrorsFrom (D6)', () => {
  it('cada chave no campo de mesmo nome, e a sem campo no aviso', () => {
    const errors = operationErrorsFrom(
      bad({
        path: ['O path é inválido.'],
        'parameters[1].fixedValue': ['Informe o valor secreto.'],
        body: ['body.itens: tipo não aceito.'],
        parameters: ['No máximo 30 parâmetros.'],
      }),
    );

    expect(errors).toEqual({
      fields: {
        path: 'O path é inválido.',
        'parameters[1].fixedValue': 'Informe o valor secreto.',
        body: 'body.itens: tipo não aceito.',
      },
      others: ['No máximo 30 parâmetros.'],
    });
  });

  it('o 409 pelo title, sem campo', () => {
    const conflict = new ApiError(409, 'Esta Ferramenta já tem uma função com este nome.', {
      title: 'Esta Ferramenta já tem uma função com este nome.',
      status: 409,
    });
    expect(operationErrorsFrom(conflict)).toEqual({
      fields: {},
      others: [],
      conflict: 'Esta Ferramenta já tem uma função com este nome.',
    });
  });

  it('o renomeio que colide cai no campo do nome, com a mensagem da API', () => {
    const message =
      'O nome criar_pedido já é de uma função de outra Ferramenta em agentes que usam esta operação: Atendimento (Pedidos), Vendas (Pedidos).';
    expect(operationErrorsFrom(bad({ functionName: [message] }))?.fields.functionName).toBe(message);
  });

  it('outras falhas: indefinido', () => {
    expect(operationErrorsFrom(new ApiError(500, 'x'))).toBeUndefined();
    expect(operationErrorsFrom(new Error('rede'))).toBeUndefined();
  });
});

describe('testErrorsFrom', () => {
  // GUARDA G120: reprova sem tirar o prefixo operation.
  it('as chaves operation.* vão ao editor sem o prefixo; as outras ficam no modal', () => {
    const result = testErrorsFrom(
      bad({
        'operation.path': ['O path é inválido.'],
        'operation.parameters[0].name': ['Nome inválido.'],
        confirmSideEffects: ['A confirmação precisa ser verdadeiro ou falso.'],
      }),
    );

    expect(result?.editor?.fields).toEqual({
      path: 'O path é inválido.',
      'parameters[0].name': 'Nome inválido.',
    });
    expect(result?.modal).toEqual(['A confirmação precisa ser verdadeiro ou falso.']);
  });

  it('a chave operation sozinha vai ao aviso do editor', () => {
    const result = testErrorsFrom(bad({ operation: ['O rascunho da operação não pôde ser lido.'] }));
    expect(result?.editor).toEqual({ fields: {}, others: ['O rascunho da operação não pôde ser lido.'] });
  });

  it('sem chave do rascunho, nada ao editor', () => {
    expect(testErrorsFrom(bad({ arguments: ['Os argumentos precisam ser um objeto JSON.'] }))?.editor).toBeUndefined();
  });
});

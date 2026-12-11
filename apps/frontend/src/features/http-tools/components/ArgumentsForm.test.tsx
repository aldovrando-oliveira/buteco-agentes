import { describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderPlain } from '../test/fixtures';
import { member, parseOrderedJson, stringifyOrderedJson } from '../utils/orderedJson';
import { buildArguments, stateFromArguments } from '../utils/argumentsState';
import { ArgumentsForm } from './ArgumentsForm';

const PARAMETERS = parseOrderedJson(
  '{"type":"object","properties":{"id":{"type":"string","description":"Número."},"qtd":{"type":"integer"},' +
    '"ativo":{"type":"boolean"},"body":{"type":"object","properties":{"zeta":{"type":"string","enum":["a","b"]},' +
    '"10":{"type":"number"},"tags":{"type":"array","items":{"type":"string"}},"itens":{"type":"array","items":' +
    '{"type":"object","properties":{"x":{"type":"string"}}}}}}},"required":["id"],"additionalProperties":false}',
);

describe('buildArguments', () => {
  it('na ordem do schema, com os tipos, sem o vazio', () => {
    const args = buildArguments(PARAMETERS, {
      body: { itens: [{ x: '1' }], '10': '2.5', zeta: 'a', tags: ['t'] },
      ativo: 'false',
      qtd: '3',
      id: '42',
    });

    expect(stringifyOrderedJson(args)).toBe(
      '{"id":"42","qtd":3,"ativo":false,"body":{"zeta":"a","10":2.5,"tags":["t"],"itens":[{"x":"1"}]}}',
    );
  });

  it('número que não é número vai como texto, para a API apontar', () => {
    expect(stringifyOrderedJson(buildArguments(PARAMETERS, { qtd: 'abc' }))).toBe('{"qtd":"abc"}');
  });

  it('vazio: objeto vazio', () => {
    expect(stringifyOrderedJson(buildArguments(PARAMETERS, { id: '', body: {} }))).toBe('{}');
  });
});

describe('stateFromArguments', () => {
  it('ida e volta pelo schema', () => {
    const args = parseOrderedJson('{"id":"42","qtd":3,"ativo":true,"body":{"zeta":"b","tags":["u"],"itens":[{"x":"9"}]}}');
    expect(stringifyOrderedJson(buildArguments(PARAMETERS, stateFromArguments(PARAMETERS, args)))).toBe(
      stringifyOrderedJson(args),
    );
  });
});

describe('ArgumentsForm', () => {
  it('um campo por propriedade, o body aninhado, na ordem da função, e o problema no campo', () => {
    renderPlain(
      <ArgumentsForm
        schema={PARAMETERS}
        state={{}}
        onChange={vi.fn()}
        problems={{ 'body.10': 'no mínimo 1' }}
      />,
    );

    const labels = screen.getAllByLabelText(/^Argumento /).map((input) => input.getAttribute('aria-label'));
    expect(labels.slice(0, 5)).toEqual([
      'Argumento id',
      'Argumento qtd',
      'Argumento ativo',
      'Argumento body.zeta',
      'Argumento body.10',
    ]);
    expect(screen.getByText('no mínimo 1')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: '+ item' })).toBeInTheDocument();
  });

  it('+ item acrescenta um objeto à lista', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    renderPlain(<ArgumentsForm schema={PARAMETERS} state={{}} onChange={onChange} problems={{}} />);

    await user.click(screen.getByRole('button', { name: '+ item' }));

    expect(onChange).toHaveBeenCalledWith({ body: { itens: [{}] } });
  });

  it('sem argumentos', () => {
    renderPlain(
      <ArgumentsForm schema={member(parseOrderedJson('{"parameters":{}}'), 'parameters')!} state={{}} onChange={vi.fn()} problems={{}} />,
    );
    expect(screen.getByText('Esta função não tem argumentos.')).toBeInTheDocument();
  });
});

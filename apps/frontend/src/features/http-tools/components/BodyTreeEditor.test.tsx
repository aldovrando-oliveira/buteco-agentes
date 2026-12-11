import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderPlain } from '../test/fixtures';
import { newBodyField, type BodyField } from '../utils/bodySchema';
import { BodyTreeEditor, UNREPRESENTABLE_BODY_NOTE } from './BodyTreeEditor';

function Harness({ initial, error }: { initial: BodyField[]; error?: string }) {
  const [fields, setFields] = useState(initial);
  return <BodyTreeEditor fields={fields} onChange={setFields} error={error} unrepresentable={false} />;
}

const names = () => screen.getAllByTestId('body-field').map((field) => field.dataset.name);

describe('BodyTreeEditor', () => {
  it('"+ campo dentro" só no object e no array de objeto, e a remoção em cascata', async () => {
    const user = userEvent.setup();
    renderPlain(
      <Harness
        initial={[
          newBodyField({ name: 'pai', kind: 'object', children: [newBodyField({ name: 'a' }), newBodyField({ name: 'b' })] }),
          newBodyField({ name: 'lista', kind: 'array-object' }),
          newBodyField({ name: 'texto' }),
        ]}
      />,
    );

    expect(names()).toEqual(['pai', 'a', 'b', 'lista', 'texto']);
    expect(screen.getAllByRole('button', { name: '+ campo dentro' })).toHaveLength(2);
    await user.click(screen.getByRole('button', { name: 'Remover o campo pai' }));
    expect(names()).toEqual(['lista', 'texto']);
  });

  it('as restrições por tipo', () => {
    renderPlain(
      <Harness
        initial={[
          newBodyField({ name: 's' }),
          newBodyField({ name: 'n', kind: 'integer' }),
          newBodyField({ name: 'e', kind: 'enum' }),
          newBodyField({ name: 'b', kind: 'boolean' }),
        ]}
      />,
    );

    expect(screen.getByLabelText('Tamanho máximo do campo s')).toBeInTheDocument();
    expect(screen.getByLabelText('Mínimo do campo n')).toBeInTheDocument();
    expect(screen.getAllByLabelText('Valores do campo e').length).toBeGreaterThan(0);
    expect(within(screen.getAllByTestId('body-field')[3]).queryByPlaceholderText(/Mínimo|Tamanho/)).toBeNull();
  });

  it('o 400 em body no alto da seção', () => {
    renderPlain(<Harness initial={[newBodyField({ name: 'itens' })]} error="body.itens: tipo não aceito." />);
    expect(screen.getByTestId('body-error')).toHaveTextContent('body.itens: tipo não aceito.');
  });

  it('o body que a árvore não representa: só a nota', () => {
    renderPlain(<BodyTreeEditor fields={[]} onChange={() => undefined} unrepresentable />);
    expect(screen.getByText(UNREPRESENTABLE_BODY_NOTE)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: '+ campo' })).not.toBeInTheDocument();
  });

  it('o texto não promete que o modelo respeita as restrições', () => {
    renderPlain(<Harness initial={[newBodyField({ name: 's' })]} />);
    expect(document.body.textContent).not.toMatch(/garant|respeita/i);
  });
});

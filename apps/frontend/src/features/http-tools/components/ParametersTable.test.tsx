import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { param, renderPlain, secretParam } from '../test/fixtures';
import { rowsFromParameters, type ParameterRow } from '../utils/operationParameters';
import { ParametersTable } from './ParametersTable';

function Harness({ initial, errors = {}, onRows }: { initial: ParameterRow[]; errors?: Record<string, string>; onRows?: (rows: ParameterRow[]) => void }) {
  const [rows, setRows] = useState(initial);
  return (
    <ParametersTable
      rows={rows}
      errors={errors}
      onChange={(next) => {
        setRows(next);
        onRows?.(next);
      }}
    />
  );
}

describe('ParametersTable', () => {
  it('o secreto gravado vazio, em password, com a nota; o fixo com Secreto; o modelo com a descrição', () => {
    renderPlain(
      <Harness
        initial={rowsFromParameters([
          param('id', { location: 'Path', required: true, description: 'Número.' }),
          secretParam('api_key'),
          param('canal', { source: 'Fixed', required: true, fixedValue: 'wa', location: 'Header' }),
        ])}
      />,
    );

    expect(screen.getByLabelText('Descrição do parâmetro 1')).toHaveValue('Número.');
    const secret = screen.getByLabelText('Valor fixo do parâmetro 2');
    expect(secret).toHaveValue('');
    expect(secret).toHaveAttribute('type', 'password');
    expect(screen.getByText('Gravado · digite para trocar')).toBeInTheDocument();
    expect(screen.getByLabelText('Valor fixo do parâmetro 3')).toHaveValue('wa');
    expect(screen.getByLabelText('Valor fixo do parâmetro 3')).toHaveAttribute('type', 'text');
    expect(screen.getByRole('checkbox', { name: 'Parâmetro 3 secreto' })).not.toBeChecked();
    expect(screen.queryByRole('button', { name: /mostrar/i })).not.toBeInTheDocument();
  });

  it('a nota some ao digitar e volta ao apagar', async () => {
    const user = userEvent.setup();
    renderPlain(<Harness initial={rowsFromParameters([secretParam('api_key')])} />);
    const field = screen.getByLabelText('Valor fixo do parâmetro 1');

    await user.type(field, 'x');
    expect(screen.queryByText('Gravado · digite para trocar')).not.toBeInTheDocument();
    await user.clear(field);
    expect(screen.getByText('Gravado · digite para trocar')).toBeInTheDocument();
  });

  it('o path sempre obrigatório', () => {
    renderPlain(<Harness initial={rowsFromParameters([param('id', { location: 'Path', required: false })])} />);

    const required = screen.getByRole('checkbox', { name: 'Parâmetro 1 obrigatório' });
    expect(required).toBeChecked();
    expect(required).toBeDisabled();
  });

  it('o erro da API na célula da linha', () => {
    renderPlain(
      <Harness
        initial={rowsFromParameters([param('a'), secretParam('api_key')])}
        errors={{ 'parameters[1].fixedValue': 'Informe o valor secreto.', 'parameters[0].name': 'Nome inválido.' }}
      />,
    );

    expect(within(screen.getByTestId('parameter-row-1')).getByText('Informe o valor secreto.')).toBeInTheDocument();
    expect(within(screen.getByTestId('parameter-row-0')).getByText('Nome inválido.')).toBeInTheDocument();
  });

  it('+ parâmetro e remover', async () => {
    const user = userEvent.setup();
    const onRows = vi.fn();
    renderPlain(<Harness initial={rowsFromParameters([param('a')])} onRows={onRows} />);

    await user.click(screen.getByRole('button', { name: '+ parâmetro' }));
    expect(screen.getAllByTestId(/^parameter-row-/)).toHaveLength(2);
    await user.click(screen.getByRole('button', { name: 'Remover o parâmetro 1' }));
    expect(screen.getAllByTestId(/^parameter-row-/)).toHaveLength(1);
    expect(onRows.mock.calls.at(-1)![0][0].name).toBe('');
  });
});

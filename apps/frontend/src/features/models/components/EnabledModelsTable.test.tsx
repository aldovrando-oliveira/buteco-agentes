import { describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MantineProvider } from '@mantine/core';
import { theme } from '../../../theme';
import { EnabledModelsTable, type EnabledModelsTableProps } from './EnabledModelsTable';
import { ANTHROPIC } from '../test/fixtures';

// O componente só apresenta: a confirmação, o envio e o aviso vêm por prop (convenção 7).

function renderTable(props: Partial<EnabledModelsTableProps> = {}) {
  const handlers = { onAsk: vi.fn(), onCancel: vi.fn(), onConfirm: vi.fn() };
  render(
    <MantineProvider theme={theme}>
      <EnabledModelsTable
        models={ANTHROPIC.models}
        configured
        confirming={null}
        retiring={null}
        denied={null}
        {...handlers}
        {...props}
      />
    </MantineProvider>,
  );
  return handlers;
}

const linha = (id: string) => screen.getByText(id, { selector: 'td p' }).closest('tr')!;

describe('EnabledModelsTable', () => {
  it('a linha normal pede a confirmação pelo id', async () => {
    const { onAsk } = renderTable();

    await userEvent.click(screen.getByRole('button', { name: 'Retirar claude-sonnet-5' }));

    expect(onAsk).toHaveBeenCalledWith('claude-sonnet-5');
  });

  it('a linha em confirmação confirma com o modelo inteiro, e cancela', async () => {
    const { onConfirm, onCancel } = renderTable({ confirming: 'claude-opus-5' });
    const tr = linha('claude-opus-5');

    await userEvent.click(within(tr).getByRole('button', { name: 'Retirar modelo' }));
    await userEvent.click(within(tr).getByRole('button', { name: 'Cancelar' }));

    expect(onConfirm).toHaveBeenCalledWith({ id: 'claude-opus-5', agentCount: 4 });
    expect(onCancel).toHaveBeenCalled();
    expect(within(linha('claude-sonnet-5')).getByRole('button', { name: 'Retirar claude-sonnet-5' })).toBeInTheDocument();
  });

  it.each([
    [true, 4, '4 agentes usam este modelo e passam a recusar novas tarefas até serem editados para um modelo habilitado.'],
    [true, 0, 'Nenhum agente usa este modelo. Ele deixa de aparecer no formulário de agente.'],
    [false, 4, '4 agentes usam este modelo. Eles já recusam tarefas pela falta da chave e, sem o modelo habilitado, continuarão recusando quando a chave voltar, até serem editados.'],
    [false, 0, 'Nenhum agente usa este modelo.'],
  ])('configured=%s, agentCount=%s: o texto da confirmação', (configured, n, texto) => {
    renderTable({ configured, models: [{ id: 'm1', agentCount: n }], confirming: 'm1' });

    expect(screen.getByTestId('retire-confirm-text')).toHaveTextContent(texto);
  });

  it('com um DELETE em voo, os outros "Retirar" ficam desabilitados', () => {
    renderTable({ confirming: 'claude-opus-5', retiring: 'claude-opus-5' });

    expect(screen.getByRole('button', { name: 'Retirar claude-haiku-4-5' })).toBeDisabled();
    expect(within(linha('claude-opus-5')).getByRole('button', { name: 'Cancelar' })).toBeDisabled();
  });

  it('o 403 aparece abaixo da linha recusada', () => {
    renderTable({ denied: 'claude-opus-5' });

    const proxima = linha('claude-opus-5').nextElementSibling as HTMLElement;
    expect(within(proxima).getByText('Você não tem permissão para esta ação.')).toBeInTheDocument();
  });
});

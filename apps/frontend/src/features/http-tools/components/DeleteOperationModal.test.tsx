import { describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { agentWith, renderPlain } from '../test/fixtures';
import { DeleteOperationModal } from './DeleteOperationModal';

const props = {
  opened: true,
  functionName: 'buscar_pedido',
  agentsLoading: false,
  deleting: false,
  onCancel: vi.fn(),
  onConfirm: vi.fn(),
};

describe('DeleteOperationModal', () => {
  it('o texto, os agentes e os dois botões; só Excluir confirma', async () => {
    const user = userEvent.setup();
    const onConfirm = vi.fn();
    const onCancel = vi.fn();
    renderPlain(
      <DeleteOperationModal
        {...props}
        onConfirm={onConfirm}
        onCancel={onCancel}
        agents={[agentWith('a', 'Atendimento', []), agentWith('b', 'Vendas', [])]}
      />,
    );

    expect(screen.getByText(/deixa de existir e sai de todos os agentes que a usam, junto com o/)).toBeInTheDocument();
    expect(screen.getByText(/Não dá para desfazer\./)).toBeInTheDocument();
    expect(screen.getByTestId('delete-affected-agents')).toHaveTextContent('Afeta 2 agentes: Atendimento, Vendas');
    await user.click(screen.getByRole('button', { name: 'Cancelar' }));
    expect(onCancel).toHaveBeenCalled();
    expect(onConfirm).not.toHaveBeenCalled();
    await user.click(screen.getByRole('button', { name: 'Excluir' }));
    expect(onConfirm).toHaveBeenCalledTimes(1);
    expect(document.body.textContent?.toLowerCase()).not.toMatch(/segur/);
  });

  it('nenhum agente, falha e carregando', () => {
    const none = renderPlain(<DeleteOperationModal {...props} agents={[]} />);
    expect(screen.getByText('Nenhum agente usa este endpoint.')).toBeInTheDocument();
    none.unmount();

    const failed = renderPlain(<DeleteOperationModal {...props} />);
    expect(screen.getByText('Não foi possível conferir os agentes que usam este endpoint.')).toBeInTheDocument();
    failed.unmount();

    renderPlain(<DeleteOperationModal {...props} agentsLoading />);
    expect(screen.queryByText('Nenhum agente usa este endpoint.')).not.toBeInTheDocument();
    expect(screen.queryByText('Não foi possível conferir os agentes que usam este endpoint.')).not.toBeInTheDocument();
  });
});

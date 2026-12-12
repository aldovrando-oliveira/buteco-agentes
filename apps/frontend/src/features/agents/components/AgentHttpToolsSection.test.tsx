import { describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { AgentHttpToolsSection } from './AgentHttpToolsSection';
import { BEARER_TOOL, renderPlain } from '../../http-tools/test/fixtures';

const A = { ...BEARER_TOOL, id: 'A', name: 'Pedidos' };

function renderSection(overrides: Partial<Parameters<typeof AgentHttpToolsSection>[0]> = {}) {
  renderPlain(
    <AgentHttpToolsSection
      httpTools={[A]}
      isLoading={false}
      isError={false}
      draft={{}}
      expanded={{}}
      markAllPending={{}}
      boundOnOpen={{}}
      readOnly={false}
      locked={false}
      collisions={[]}
      submitError={undefined}
      canCreate
      onToggleTool={vi.fn()}
      onToggleOperation={vi.fn()}
      onToggleExpanded={vi.fn()}
      onOperationsLoaded={vi.fn()}
      onOperationsFailed={vi.fn()}
      {...overrides}
    />,
  );
}

describe('AgentHttpToolsSection', () => {
  it('carregando o catálogo', () => {
    renderSection({ httpTools: undefined, isLoading: true });

    expect(screen.getByText('Carregando Ferramentas…')).toBeInTheDocument();
  });

  it('falha do catálogo', () => {
    renderSection({ httpTools: undefined, isError: true });

    expect(screen.getByText('Não foi possível carregar as Ferramentas.')).toBeInTheDocument();
  });

  it('a colisão em três Ferramentas nomeia as três', () => {
    renderSection({
      collisions: [
        {
          functionName: 'criar_pedido',
          httpTools: [
            { id: 'A', name: 'Pedidos' },
            { id: 'B', name: 'Estoque' },
            { id: 'C', name: 'Frete' },
          ],
          operationIds: ['a1', 'b1', 'c1'],
        },
      ],
    });

    expect(screen.getByTestId('http-tools-collision-criar_pedido')).toHaveTextContent(
      'A função criar_pedido está marcada em Pedidos, Estoque e em Frete. Um agente não recebe duas funções com o mesmo nome: desmarque uma delas para salvar.',
    );
  });

  it('a recusa da API com o título e cada mensagem', () => {
    renderSection({ submitError: { title: 'Nenhuma alteração foi salva', messages: ['um', 'dois'] } });

    expect(screen.getByTestId('http-tools-submit-error')).toHaveTextContent('Nenhuma alteração foi salva');
    expect(screen.getByText('um')).toBeInTheDocument();
    expect(screen.getByText('dois')).toBeInTheDocument();
  });

  it('a nota da trava só com a seção travada', () => {
    renderSection({ locked: true });

    expect(screen.getByTestId('http-tools-locked-note')).toBeInTheDocument();
    expect(screen.getByRole('checkbox', { name: 'Pedidos' })).toBeDisabled();
  });
});

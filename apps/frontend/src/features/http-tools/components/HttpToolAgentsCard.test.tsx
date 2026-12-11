import { describe, expect, it } from 'vitest';
import { screen, within } from '@testing-library/react';
import { agentWith, renderPlain } from '../test/fixtures';
import { HttpToolAgentsCard } from './HttpToolAgentsCard';

describe('HttpToolAgentsCard', () => {
  it('cada agente com o link, os endpoints vinculados e o estado', () => {
    renderPlain(
      <HttpToolAgentsCard
        httpToolId="f1"
        agents={[
          agentWith('a', 'Atendimento', [{ id: 'f1', operationIds: ['o1'] }]),
          agentWith('b', 'Vendas', [{ id: 'f1', operationIds: ['o1', 'o2', 'o3'] }], false),
          agentWith('c', 'Outro', [{ id: 'f9', operationIds: ['o1'] }]),
        ]}
      />,
    );

    const a = within(screen.getByTestId('http-tool-agent-row-a'));
    expect(a.getByRole('link', { name: 'Atendimento' })).toHaveAttribute('href', '/agents/a');
    expect(a.getByText('1 endpoint vinculado')).toBeInTheDocument();
    expect(a.getByText('Ativo')).toBeInTheDocument();
    const b = within(screen.getByTestId('http-tool-agent-row-b'));
    expect(b.getByText('3 endpoints vinculados')).toBeInTheDocument();
    expect(b.getByText('Inativo')).toBeInTheDocument();
    expect(screen.queryByText('Outro')).not.toBeInTheDocument();
  });

  it('sem agente, e sem a consulta', () => {
    const { unmount } = renderPlain(<HttpToolAgentsCard httpToolId="f1" agents={[]} />);
    expect(screen.getByText('Nenhum agente usa esta ferramenta.')).toBeInTheDocument();
    unmount();
    renderPlain(<HttpToolAgentsCard httpToolId="f1" />);
    expect(screen.getByText('Não foi possível carregar os agentes.')).toBeInTheDocument();
  });
});

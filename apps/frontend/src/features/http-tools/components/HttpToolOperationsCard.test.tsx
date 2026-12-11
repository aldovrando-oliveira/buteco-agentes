import { describe, expect, it } from 'vitest';
import { screen, within } from '@testing-library/react';
import { agentWith, operationWith, param, renderPlain, secretParam } from '../test/fixtures';
import { HttpToolOperationsCard } from './HttpToolOperationsCard';

const BUSCAR = operationWith();
const CRIAR = operationWith({
  id: 'o2',
  method: 'POST',
  path: '/pedidos',
  functionName: 'criar_pedido',
  askConfirmation: true,
  parameters: [param('canal', { source: 'Fixed', required: true, fixedValue: 'whatsapp', location: 'Header' })],
});
const AGENTS = [agentWith('a', 'Atendimento', [{ id: 'f1', operationIds: ['o1'] }])];

describe('HttpToolOperationsCard', () => {
  it('a tabela carregada, na ordem da API, com "Novo endpoint" para quem edita', () => {
    renderPlain(
      <HttpToolOperationsCard httpToolId="f1" operations={[BUSCAR, CRIAR]} failed={false} agents={AGENTS} canEdit />,
    );

    const first = within(screen.getByTestId('operation-row-o1'));
    expect(first.getByText('GET')).toBeInTheDocument();
    expect(first.getByRole('link', { name: 'buscar_pedido' })).toHaveAttribute(
      'href',
      '/http-tools/f1/operations/o1/edit',
    );
    expect(first.getByText('/pedidos/{id}')).toBeInTheDocument();
    expect(first.getByText('id')).toBeInTheDocument();
    expect(first.getByText('api_key=••••')).toBeInTheDocument();
    expect(first.getByTestId('operation-agents')).toHaveTextContent('Atendimento');
    expect(first.queryByText('Confirmar com o contato')).not.toBeInTheDocument();

    const second = within(screen.getByTestId('operation-row-o2'));
    expect(second.getByText('POST')).toBeInTheDocument();
    expect(second.getByText('canal=whatsapp')).toBeInTheDocument();
    expect(second.getByText('Confirmar com o contato')).toBeInTheDocument();
    expect(second.getByTestId('operation-agents')).toHaveTextContent('Nenhum');

    const rows = screen.getAllByTestId(/^operation-row-/).map((row) => row.dataset.testid);
    expect(rows).toEqual(['operation-row-o1', 'operation-row-o2']);
    expect(screen.getByRole('link', { name: 'Novo endpoint' })).toHaveAttribute(
      'href',
      '/http-tools/f1/operations/new',
    );
  });

  // GUARDA G115: reprova com o valor fixo secreto mostrado na tabela.
  it('o segredo nunca na tabela, mesmo que um valor chegasse', () => {
    const leaked = operationWith({ parameters: [{ ...secretParam('api_key'), fixedValue: 'SENTINELA-SEGREDO' }] });

    renderPlain(<HttpToolOperationsCard httpToolId="f1" operations={[leaked]} failed={false} canEdit />);

    expect(screen.getByText('api_key=••••')).toBeInTheDocument();
    expect(document.body.textContent).not.toContain('SENTINELA-SEGREDO');
  });

  it('o Leitor só lê: a função é texto e não há "Novo endpoint"', () => {
    renderPlain(
      <HttpToolOperationsCard httpToolId="f1" operations={[BUSCAR]} failed={false} agents={AGENTS} canEdit={false} />,
    );

    expect(screen.getByText('buscar_pedido')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'buscar_pedido' })).not.toBeInTheDocument();
    expect(screen.queryByText('Novo endpoint')).not.toBeInTheDocument();
  });

  it('vazio, falha, e agentes em falha', () => {
    const empty = renderPlain(<HttpToolOperationsCard httpToolId="f1" operations={[]} failed={false} canEdit />);
    expect(screen.getByText('Nenhum endpoint cadastrado.')).toBeInTheDocument();
    empty.unmount();

    const failed = renderPlain(<HttpToolOperationsCard httpToolId="f1" failed canEdit />);
    expect(screen.getByText('Não foi possível carregar os endpoints.')).toBeInTheDocument();
    failed.unmount();

    renderPlain(<HttpToolOperationsCard httpToolId="f1" operations={[BUSCAR]} failed={false} canEdit />);
    expect(screen.getByTestId('operation-agents')).toHaveTextContent('—');
  });

  it('sem importação de OpenAPI', () => {
    renderPlain(<HttpToolOperationsCard httpToolId="f1" operations={[BUSCAR]} failed={false} canEdit />);
    expect(screen.getByTestId('http-tool-operations-card').textContent).not.toMatch(/openapi/i);
  });
});

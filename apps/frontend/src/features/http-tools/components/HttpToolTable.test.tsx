import { describe, expect, it } from 'vitest';
import { screen, within } from '@testing-library/react';
import { BEARER_TOOL, OAUTH_TOOL, agentWith, renderPlain } from '../test/fixtures';
import { HttpToolTable } from './HttpToolTable';

describe('HttpToolTable', () => {
  it('as colunas: nome com link e descrição, URL base, autenticação, endpoints, agentes e status', () => {
    const inactive = { ...BEARER_TOOL, id: 'f3', name: 'Antiga', isActive: false, operationCount: 0, description: '' };
    renderPlain(
      <HttpToolTable
        httpTools={[OAUTH_TOOL, inactive]}
        agents={[
          agentWith('a', 'Atendimento', [{ id: 'f2', operationIds: ['o1'] }]),
          agentWith('b', 'Vendas', [{ id: 'f2', operationIds: ['o1', 'o2'] }]),
        ]}
      />,
    );

    const oauth = within(screen.getByTestId('http-tool-row-f2'));
    expect(oauth.getByRole('link', { name: 'Estoque' })).toHaveAttribute('href', '/http-tools/f2');
    expect(oauth.getByText('API de pedidos da loja.')).toBeInTheDocument();
    expect(oauth.getByText('https://pedidos.exemplo.test/api')).toBeInTheDocument();
    expect(oauth.getByText('OAuth (client credentials)')).toBeInTheDocument();
    expect(oauth.getByText('4')).toBeInTheDocument();
    expect(oauth.getByText('2')).toBeInTheDocument();
    expect(oauth.getByText('Ativa')).toBeInTheDocument();

    const old = within(screen.getByTestId('http-tool-row-f3'));
    expect(old.getByText('Bearer Token')).toBeInTheDocument();
    expect(old.getByText('0')).toBeInTheDocument();
    expect(old.getByText('Nenhum')).toBeInTheDocument();
    expect(old.getByText('Inativa')).toBeInTheDocument();
  });

  it('sem os agentes, a coluna mostra — e o resto continua', () => {
    renderPlain(<HttpToolTable httpTools={[BEARER_TOOL]} />);
    const row = within(screen.getByTestId('http-tool-row-f1'));
    expect(row.getByText('—')).toBeInTheDocument();
    expect(row.getByText('Bearer Token')).toBeInTheDocument();
  });
});

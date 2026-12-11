import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { BEARER_TOOL, OAUTH_TOOL, renderPlain } from '../test/fixtures';
import { HttpToolConfigCard } from './HttpToolConfigCard';

describe('HttpToolConfigCard', () => {
  it('o destino, os limites, os endpoints e as linhas OAuth do MCP, sem credencial', () => {
    renderPlain(<HttpToolConfigCard httpTool={OAUTH_TOOL} />);

    expect(screen.getByText('https://pedidos.exemplo.test/api')).toBeInTheDocument();
    expect(screen.getByText('15 s')).toBeInTheDocument();
    expect(screen.getByText('8.000 caracteres')).toBeInTheDocument();
    expect(screen.getByTestId('operation-count-row')).toHaveTextContent('4');
    expect(screen.getByText('OAuth (client credentials)')).toBeInTheDocument();
    expect(screen.getByTestId('oauth-send-resource-row')).toHaveTextContent('Não enviado');
    expect(screen.getByTestId('credential-row')).toHaveTextContent(
      '•••••••• cifrado, nunca devolvido pela API',
    );
  });

  it('Bearer: a linha da credencial, sem linhas OAuth', () => {
    renderPlain(<HttpToolConfigCard httpTool={BEARER_TOOL} />);
    expect(screen.getByText('Credencial')).toBeInTheDocument();
    expect(screen.queryByText('URL de token')).not.toBeInTheDocument();
  });
});

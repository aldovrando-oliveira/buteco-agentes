import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MantineProvider } from '@mantine/core';
import { theme } from '../../../theme';
import { OAuthTokenFlowPreview } from './OAuthTokenFlowPreview';

// Cenários do requisito "Caixa de como o token OAuth é obtido e enviado" (change
// telas-mcp-oauth-client-credentials, D10 e DP1), com os textos do protótipo aprovado.
type Props = Parameters<typeof OAuthTokenFlowPreview>[0];

const base: Props = {
  url: 'https://mcp.exemplo.com/mcp?k=1',
  tokenUrl: 'https://auth.exemplo.com/oauth/token',
  clientId: 'buteco-agentes',
  scope: 'mcp:read mcp:tools',
  audience: '',
  clientAuthMethod: 'ClientSecretBasic',
  sendResource: true,
};

function renderPreview(overrides: Partial<Props> = {}) {
  return render(
    <MantineProvider theme={theme}>
      <OAuthTokenFlowPreview {...base} {...overrides} />
    </MantineProvider>,
  );
}

describe('OAuthTokenFlowPreview', () => {
  it('Basic e resource: o pedido, o header Basic mascarado, o corpo e a nota', () => {
    renderPreview();

    expect(
      screen.getByText('1. A plataforma pede o token ao servidor de autorização'),
    ).toBeInTheDocument();
    expect(screen.getByTestId('oauth-preview-request')).toHaveTextContent(
      'POST https://auth.exemplo.com/oauth/token',
    );
    expect(screen.getByTestId('oauth-preview-basic')).toHaveTextContent(
      'Authorization: Basic ••••••••',
    );
    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&scope=mcp:read+mcp:tools&resource=https://mcp.exemplo.com/mcp',
    );
    expect(
      screen.getByText('2. E envia o token obtido em cada requisição ao servidor MCP'),
    ).toBeInTheDocument();
    expect(screen.getByTestId('oauth-preview-bearer')).toHaveTextContent(
      'Authorization: Bearer <token obtido>',
    );
    expect(screen.getByTestId('oauth-preview-note').textContent).toBe(
      'O parâmetro resource é a Url do servidor MCP, sem a query. O token não é digitado nem gravado no banco. Na execução dos agentes ele fica em memória: é renovado antes de vencer quando o servidor de autorização informa a validade, e trocado quando o servidor MCP o recusa. Cada teste de conexão pede um token novo.',
    );
  });

  it('corpo do pedido e resource desligado', () => {
    renderPreview({ clientAuthMethod: 'ClientSecretPost', sendResource: false, scope: '' });

    expect(screen.queryByTestId('oauth-preview-basic')).not.toBeInTheDocument();
    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&client_id=buteco-agentes&client_secret=••••••••',
    );
    expect(screen.getByTestId('oauth-preview-note').textContent).toMatch(
      /^O parâmetro resource não é enviado\. /,
    );
  });

  it('audiência preenchida vai no corpo', () => {
    renderPreview({ audience: 'https://api.exemplo.com', sendResource: false });

    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&scope=mcp:read+mcp:tools&audience=https://api.exemplo.com',
    );
  });

  it('resource com esquema, host e porta como a API envia', () => {
    renderPreview({ url: 'HTTPS://MCP.Exemplo.com:443/mcp', scope: '' });

    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&resource=https://mcp.exemplo.com/mcp',
    );
  });

  it('Url sem caminho ganha a barra, como na API', () => {
    renderPreview({ url: 'https://mcp.exemplo.com', scope: '' });

    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&resource=https://mcp.exemplo.com/',
    );
  });

  it('caso de discordância com a API e Url vazia mostram o marcador', () => {
    const { unmount } = renderPreview({ url: 'https://mcp.exemplo.com/%7Emcp', scope: '' });
    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&resource=<url do servidor MCP>',
    );
    unmount();

    renderPreview({
      url: '',
      tokenUrl: '',
      clientId: '',
      scope: '',
      clientAuthMethod: 'ClientSecretPost',
    });
    expect(screen.getByTestId('oauth-preview-request')).toHaveTextContent('POST <url de token>');
    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&client_id=<client id>&client_secret=••••••••&resource=<url do servidor MCP>',
    );
  });

  it('nenhum segredo é renderizado: a caixa não recebe o secret, e só há máscaras', () => {
    const { container } = renderPreview({ clientAuthMethod: 'ClientSecretPost' });

    expect(container.textContent).not.toMatch(/client_secret=(?!••••••••)/);
    expect(container.textContent).not.toMatch(/Bearer (?!<token obtido>)/);
  });
});

import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MantineProvider } from '@mantine/core';
import { theme } from '../../../theme';
import { McpServerConfigCard } from './McpServerConfigCard';
import type { McpServer } from '../types/mcpServer';

const mcpServer: McpServer = {
  id: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
  name: 'Zendesk MCP',
  description: 'Servidor MCP do Zendesk',
  url: 'https://mcp.zendesk.example/sse',
  authType: 'BearerToken',
  authHeaderName: null,
  isActive: true,
  createdAt: '2026-08-01T00:00:00Z',
  updatedAt: '2026-08-01T00:00:00Z',
};

function renderCard(server: McpServer) {
  return render(
    <MantineProvider theme={theme}>
      <McpServerConfigCard mcpServer={server} />
    </MantineProvider>,
  );
}

describe('McpServerConfigCard', () => {
  it('exibe url, tipo de autenticação e as datas de criação e atualização', () => {
    renderCard(mcpServer);

    expect(screen.getByText(mcpServer.url)).toBeInTheDocument();
    expect(screen.getByText('Bearer Token')).toBeInTheDocument();
    expect(screen.getByText('Criado em')).toBeInTheDocument();
    expect(screen.getByText('Atualizado em')).toBeInTheDocument();
  });

  it('exibe a linha de credencial cifrada, sem nenhum valor, quando a autenticação exige credencial', () => {
    renderCard(mcpServer);

    const credential = screen.getByTestId('credential-row');
    expect(credential).toHaveTextContent('cifrada');
    expect(credential).toHaveTextContent('nunca devolvida pela API');
    expect(credential.textContent).toContain('••••');
  });

  it('não exibe linha de credencial quando o tipo de autenticação é None', () => {
    renderCard({ ...mcpServer, authType: 'None' });

    expect(screen.queryByTestId('credential-row')).not.toBeInTheDocument();
    expect(screen.getByText('Nenhuma')).toBeInTheDocument();
  });

  describe('token em header customizado', () => {
    const customHeaderServer: McpServer = {
      ...mcpServer,
      authType: 'CustomHeader',
      authHeaderName: 'X-API-TOKEN',
    };

    it('exibe o rótulo do tipo e a linha "Header" com o nome em monoespaçado', () => {
      renderCard(customHeaderServer);

      expect(screen.getByText('Token em header customizado')).toBeInTheDocument();
      expect(screen.getByText('Header')).toBeInTheDocument();
      const header = screen.getByTestId('auth-header-row');
      expect(header).toHaveTextContent('X-API-TOKEN');
      expect(header).toHaveStyle({ fontFamily: 'var(--mantine-font-family-monospace)' });
      expect(screen.getByTestId('credential-row')).toBeInTheDocument();
    });

    it('com o nome do header nulo, a linha diz que o dado não veio', () => {
      renderCard({ ...customHeaderServer, authHeaderName: null });

      expect(screen.getByTestId('auth-header-row')).toHaveTextContent('—');
    });
  });

  it('não exibe a linha "Header" com Bearer Token', () => {
    renderCard(mcpServer);

    expect(screen.queryByTestId('auth-header-row')).not.toBeInTheDocument();
    expect(screen.queryByText('Header')).not.toBeInTheDocument();
  });

  it('não exibe a linha "Header" com Nenhuma', () => {
    renderCard({ ...mcpServer, authType: 'None' });

    expect(screen.queryByTestId('auth-header-row')).not.toBeInTheDocument();
    expect(screen.queryByText('Header')).not.toBeInTheDocument();
  });
});

// Tipo OAuth client credentials (change telas-mcp-oauth-client-credentials, D9, grupo 8, G14).
// Rótulos e frases do quadro `Detalhe` do protótipo aprovado, escritos aqui.
describe('McpServerConfigCard com OAuth client credentials', () => {
  const oauthServer: McpServer = {
    ...mcpServer,
    url: 'https://mcp.exemplo.com/mcp',
    authType: 'OAuthClientCredentials',
    oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
    oauthClientId: 'buteco-agentes',
    oauthScope: 'mcp:tools',
    oauthAudience: 'https://api.exemplo.com',
    oauthSendResource: true,
    oauthClientAuthMethod: 'ClientSecretBasic',
  };

  function rowLabels() {
    return Array.from(document.querySelectorAll('p'))
      .map((p) => p.textContent ?? '')
      .filter((text) =>
        [
          'Url',
          'Autenticação',
          'URL de token',
          'Client ID',
          'Escopo',
          'Audiência',
          'Parâmetro resource',
          'Autenticação do cliente',
          'Client secret',
          'Credencial',
          'Criado em',
          'Atualizado em',
        ].includes(text),
      );
  }

  it('mostra o rótulo, a configuração em claro e o secret mascarado, na ordem do protótipo', () => {
    renderCard(oauthServer);

    expect(rowLabels()).toEqual([
      'Url',
      'Autenticação',
      'URL de token',
      'Client ID',
      'Escopo',
      'Audiência',
      'Parâmetro resource',
      'Autenticação do cliente',
      'Client secret',
      'Criado em',
      'Atualizado em',
    ]);
    expect(screen.getByText('OAuth (client credentials)')).toBeInTheDocument();
    expect(screen.getByTestId('oauth-token-url-row')).toHaveTextContent(
      'https://auth.exemplo.com/oauth/token',
    );
    expect(screen.getByTestId('oauth-client-id-row')).toHaveTextContent('buteco-agentes');
    expect(screen.getByTestId('oauth-scope-row')).toHaveTextContent('mcp:tools');
    expect(screen.getByTestId('oauth-audience-row')).toHaveTextContent('https://api.exemplo.com');
    expect(screen.getByTestId('oauth-send-resource-row')).toHaveTextContent('Enviado');
    expect(screen.getByTestId('oauth-client-auth-method-row')).toHaveTextContent(
      'Header Authorization: Basic',
    );
    expect(screen.getByTestId('credential-row').textContent).toBe(
      '•••••••• cifrado, nunca devolvido pela API',
    );
  });

  it('opcionais em branco e resource desligado', () => {
    renderCard({
      ...oauthServer,
      oauthScope: null,
      oauthAudience: null,
      oauthSendResource: false,
      oauthClientAuthMethod: 'ClientSecretPost',
    });

    expect(screen.getByTestId('oauth-scope-row').textContent).toBe(
      'Nenhum (o pedido de token vai sem escopo)',
    );
    expect(screen.getByTestId('oauth-audience-row').textContent).toBe(
      'Nenhuma (o pedido de token vai sem audience)',
    );
    expect(screen.getByTestId('oauth-send-resource-row').textContent).toBe('Não enviado');
    expect(screen.getByTestId('oauth-client-auth-method-row').textContent).toBe('Corpo do pedido');
  });

  it('campo que a API sempre grava e chegou nulo mostra o travessão', () => {
    renderCard({ ...oauthServer, oauthClientAuthMethod: null, oauthSendResource: null });

    expect(screen.getByTestId('oauth-client-auth-method-row').textContent).toBe('—');
    expect(screen.getByTestId('oauth-send-resource-row').textContent).toBe('—');
  });

  it('o secret nunca é exibido, mesmo que um valor chegue no objeto (G14)', () => {
    const { container } = renderCard({
      ...oauthServer,
      credential: 'sentinela-do-secret',
    } as McpServer & { credential: string });

    expect(container.textContent).not.toContain('sentinela-do-secret');
  });

  it('sem linhas OAuth nos outros tipos, e a linha da credencial se chama "Credencial"', () => {
    renderCard(mcpServer);

    expect(screen.queryByText('URL de token')).not.toBeInTheDocument();
    expect(screen.queryByText('Client secret')).not.toBeInTheDocument();
    expect(screen.getByText('Credencial')).toBeInTheDocument();
  });
});

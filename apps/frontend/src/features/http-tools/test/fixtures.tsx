import type { ReactNode } from 'react';
import { render } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { MemoryRouter, Route, Routes } from 'react-router';
import { theme } from '../../../theme';
import type { Agent } from '../../agents/types/agent';
import type { HttpTool } from '../types/httpTool';

export const BEARER_TOOL: HttpTool = {
  id: 'f1',
  name: 'Pedidos',
  description: 'API de pedidos da loja.',
  baseUrl: 'https://pedidos.exemplo.test/api',
  authType: 'BearerToken',
  authHeaderName: null,
  oauthTokenUrl: null,
  oauthClientId: null,
  oauthScope: null,
  oauthClientAuthMethod: null,
  oauthAudience: null,
  oauthSendResource: null,
  defaultTimeoutSeconds: 15,
  responseMaxCharacters: 8000,
  operationCount: 4,
  isActive: true,
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-02T10:00:00Z',
};

export const OAUTH_TOOL: HttpTool = {
  ...BEARER_TOOL,
  id: 'f2',
  name: 'Estoque',
  authType: 'OAuthClientCredentials',
  oauthTokenUrl: 'https://auth.exemplo.test/token',
  oauthClientId: 'cliente-1',
  oauthScope: 'estoque:ler',
  oauthClientAuthMethod: 'ClientSecretBasic',
  oauthAudience: null,
  oauthSendResource: false,
};

export function agentWith(id: string, name: string, httpTools: Agent['httpTools'], isActive = true): Agent {
  return {
    id,
    name,
    instructions: '',
    isActive,
    provider: null,
    model: null,
    description: null,
    skills: [],
    createdAt: '2026-12-01T10:00:00Z',
    updatedAt: '2026-12-01T10:00:00Z',
    mcpServers: [],
    delegatesTo: [],
    knowledgeBases: [],
    httpTools,
  };
}

export function renderAt(path: string, routePath: string, element: ReactNode) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <MantineProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <MemoryRouter initialEntries={[path]}>
          <Routes>
            <Route path={routePath} element={element} />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>
    </MantineProvider>,
  );
}

export function renderPlain(element: ReactNode) {
  return renderAt('/', '/', element);
}

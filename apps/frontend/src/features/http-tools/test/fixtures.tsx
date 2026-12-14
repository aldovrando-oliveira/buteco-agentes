import type { ReactNode } from 'react';
import { render } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { MemoryRouter, Route, Routes } from 'react-router';
import { theme } from '../../../theme';
import type { Agent } from '../../agents/types/agent';
import type { HttpTool } from '../types/httpTool';
import type { HttpToolOperation, HttpToolOperationParameter } from '../types/httpToolOperation';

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

// `mantineEnv: 'test'` (change telas-da-operacao): o Mantine desliga o `hideDetached` do Popover, que no jsdom (toda
// caixa mede zero) esconde a lista de um Select como se o campo estivesse fora de vista.
export function renderAt(
  path: string,
  routePath: string,
  element: ReactNode,
  options: { mantineEnv?: 'test' } = {},
) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <MantineProvider theme={theme} env={options.mantineEnv}>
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

// Operações (change telas-da-operacao). O valor fixo secreto nunca vem da API: `fixedValue: null`.
export function param(
  name: string,
  overrides: Partial<HttpToolOperationParameter> = {},
): HttpToolOperationParameter {
  return {
    name,
    location: 'Query',
    type: 'String',
    source: 'Model',
    required: false,
    description: null,
    fixedValue: null,
    secret: false,
    ...overrides,
  };
}

export const secretParam = (name: string, location: HttpToolOperationParameter['location'] = 'Query') =>
  param(name, { location, source: 'Fixed', required: true, secret: true });

export function operationWith(overrides: Partial<HttpToolOperation> = {}): HttpToolOperation {
  return {
    id: 'o1',
    httpToolId: 'f1',
    method: 'GET',
    path: '/pedidos/{id}',
    functionName: 'buscar_pedido',
    functionDescription: 'Busca um pedido pelo número.',
    askConfirmation: false,
    timeoutSeconds: null,
    responseMaxCharacters: null,
    parameters: [
      param('id', { location: 'Path', required: true, description: 'Número do pedido.' }),
      secretParam('api_key'),
    ],
    body: null,
    createdAt: '2026-12-01T10:00:00Z',
    updatedAt: '2026-12-01T10:00:00Z',
    ...overrides,
  };
}

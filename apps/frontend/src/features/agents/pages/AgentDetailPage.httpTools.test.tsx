import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { RouterProvider, createMemoryRouter } from 'react-router';
import { theme } from '../../../theme';
import { AgentDetailPage } from './AgentDetailPage';
import { getAgent, listAgents } from '../api/agentsApi';
import { listProviders } from '../api/providersApi';
import { listMcpServers } from '../../mcp-servers/api/mcpServersApi';
import { listHttpTools } from '../../http-tools/api/httpToolsApi';
import { listHttpToolOperations } from '../../http-tools/api/httpToolOperationsApi';
import { BEARER_TOOL, operationWith } from '../../http-tools/test/fixtures';
import { signInAsRole } from '../../../test/authFakes';
import type { Agent } from '../types/agent';
import type { McpServer } from '../../mcp-servers/types/mcpServer';

// O contador da aba Ferramentas (V4 da #340: cadastros, não funções) e a seção Ferramentas na página, por papel
// (specs agent-catalog-ui, agent-http-tool-binding-ui e panel-roles; change aba-ferramentas-do-agente). Os casos de
// hoje do detalhe ficam no AgentDetailPage.test.tsx, sem asserção alterada.

vi.mock('../api/agentsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/agentsApi')>();
  return { ...actual, getAgent: vi.fn(), listAgents: vi.fn() };
});

vi.mock('../api/providersApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/providersApi')>();
  return { ...actual, listProviders: vi.fn() };
});

vi.mock('../../mcp-servers/api/mcpServersApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../mcp-servers/api/mcpServersApi')>();
  return { ...actual, listMcpServers: vi.fn(), listMcpServerTools: vi.fn() };
});

vi.mock('../../http-tools/api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../http-tools/api/httpToolsApi')>();
  return { ...actual, listHttpTools: vi.fn() };
});

vi.mock('../../http-tools/api/httpToolOperationsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../http-tools/api/httpToolOperationsApi')>();
  return { ...actual, listHttpToolOperations: vi.fn() };
});

vi.mock('../../applications/api/applicationsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../applications/api/applicationsApi')>();
  return {
    ...actual,
    countAgentApplications: vi.fn(async () => ({ total: 0, ativas: 0 })),
    listAgentApplications: vi.fn(async () => []),
  };
});

const mcpServer: McpServer = {
  id: '22222222-2222-2222-2222-222222222222',
  name: 'Zendesk MCP',
  description: '',
  url: 'https://mcp.exemplo.test/sse',
  authType: 'None',
  authHeaderName: null,
  isActive: true,
  createdAt: '2026-07-26T00:00:00Z',
  updatedAt: '2026-07-26T00:00:00Z',
};

const agent: Agent = {
  id: '33333333-3333-3333-3333-333333333333',
  name: 'Atendente',
  instructions: 'Você é um atendente simpático.',
  isActive: true,
  provider: 'openai',
  model: 'gpt-5.6-sol',
  description: null,
  skills: [],
  createdAt: '2026-07-26T00:00:00Z',
  updatedAt: '2026-07-26T00:00:00Z',
  mcpServers: [{ id: mcpServer.id, name: mcpServer.name, allowedTools: ['read', 'write'] }],
  delegatesTo: [],
  knowledgeBases: [],
  httpTools: [
    { id: 'A', operationIds: ['a1', 'a2', 'a3'] },
    { id: 'B', operationIds: ['b1'] },
  ],
  a2a: null,
};

const A = { ...BEARER_TOOL, id: 'A', name: 'Pedidos', operationCount: 3 };

function renderPage(search = '') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter([{ path: '/agents/:id', element: <AgentDetailPage /> }], {
    initialEntries: [`/agents/${agent.id}${search}`],
  });
  render(
    <MantineProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <RouterProvider router={router} />
      </QueryClientProvider>
    </MantineProvider>,
  );
}

function toolsTab() {
  return screen.getByRole('tab', { name: /ferramentas/i });
}

describe('AgentDetailPage — contador da aba Ferramentas (V4)', () => {
  beforeEach(() => {
    signInAsRole('admin');
    vi.mocked(listProviders).mockReset();
    vi.mocked(listProviders).mockResolvedValue([]);
    vi.mocked(listAgents).mockReset();
    vi.mocked(listAgents).mockResolvedValue([agent]);
    vi.mocked(getAgent).mockReset();
    vi.mocked(listMcpServers).mockReset();
    vi.mocked(listMcpServers).mockResolvedValue([mcpServer]);
    vi.mocked(listHttpTools).mockReset();
    vi.mocked(listHttpTools).mockResolvedValue([A]);
    vi.mocked(listHttpToolOperations).mockReset();
    vi.mocked(listHttpToolOperations).mockResolvedValue([
      operationWith({ id: 'a1', httpToolId: 'A' }),
      operationWith({ id: 'a2', httpToolId: 'A', functionName: 'criar_pedido' }),
      operationWith({ id: 'a3', httpToolId: 'A', functionName: 'cancelar_pedido' }),
    ]);
  });

  it('soma servidores MCP e Ferramentas, e não tools nem funções', async () => {
    vi.mocked(getAgent).mockResolvedValue(agent);
    renderPage();

    await screen.findByRole('heading', { name: agent.name });
    expect(within(toolsTab()).getByText('3')).toBeInTheDocument();
  });

  it('só Ferramentas vinculadas', async () => {
    vi.mocked(getAgent).mockResolvedValue({
      ...agent,
      mcpServers: [],
      httpTools: [{ id: 'A', operationIds: ['a1'] }],
    });
    renderPage();

    await screen.findByRole('heading', { name: agent.name });
    expect(within(toolsTab()).getByText('1')).toBeInTheDocument();
  });

  it('httpTools ausente na resposta vale como vazio', async () => {
    const semChave: Agent = { ...agent };
    delete semChave.httpTools;
    vi.mocked(getAgent).mockResolvedValue(semChave);
    renderPage();

    await screen.findByRole('heading', { name: agent.name });
    expect(within(toolsTab()).getByText('1')).toBeInTheDocument();
  });

  it('oculto com servidores MCP e Ferramentas vazios', async () => {
    vi.mocked(getAgent).mockResolvedValue({ ...agent, mcpServers: [], httpTools: [] });
    renderPage();

    await screen.findByRole('heading', { name: agent.name });
    expect(within(toolsTab()).queryByText(/^\d+$/)).not.toBeInTheDocument();
  });
});

describe('AgentDetailPage — seção Ferramentas por papel', () => {
  beforeEach(() => {
    vi.mocked(listProviders).mockResolvedValue([]);
    vi.mocked(listAgents).mockResolvedValue([agent]);
    vi.mocked(getAgent).mockResolvedValue({ ...agent, httpTools: [{ id: 'A', operationIds: ['a1'] }] });
    vi.mocked(listMcpServers).mockResolvedValue([mcpServer]);
    vi.mocked(listHttpTools).mockResolvedValue([A]);
    vi.mocked(listHttpToolOperations).mockResolvedValue([
      operationWith({ id: 'a1', httpToolId: 'A' }),
      operationWith({ id: 'a2', httpToolId: 'A', functionName: 'criar_pedido' }),
      operationWith({ id: 'a3', httpToolId: 'A', functionName: 'cancelar_pedido' }),
    ]);
  });

  it('Leitor: a caixa da Ferramenta marcada como o vínculo lido e desabilitada, sem "Salvar vínculo"', async () => {
    signInAsRole('leitor');
    renderPage('?tab=ferramentas');

    const linha = within(await screen.findByTestId('agent-http-tool-row-A'));
    expect(linha.getByRole('checkbox', { name: 'Pedidos' })).toBeDisabled();
    expect(linha.getByText('1 de 3 selecionadas')).toBeInTheDocument();
    expect(linha.getByRole('button', { name: 'Ver funções' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Salvar vínculo' })).not.toBeInTheDocument();
  });

  it('Operador: as caixas das duas seções habilitadas', async () => {
    signInAsRole('operador');
    renderPage('?tab=ferramentas');

    const linha = within(await screen.findByTestId('agent-http-tool-row-A'));
    expect(linha.getByRole('checkbox', { name: 'Pedidos' })).toBeEnabled();
    expect(await screen.findByRole('checkbox', { name: mcpServer.name })).toBeEnabled();
  });
});

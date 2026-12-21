import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { RouterProvider, createMemoryRouter } from 'react-router';
import { notifications } from '@mantine/notifications';
import { theme } from '../../../theme';
import { AgentToolsTab } from './AgentToolsTab';
import { ApiError, replaceAgentHttpTools, replaceAgentMcpServers } from '../api/agentsApi';
import { listMcpServerTools } from '../../mcp-servers/api/mcpServersApi';
import { listHttpTools } from '../../http-tools/api/httpToolsApi';
import { listHttpToolOperations } from '../../http-tools/api/httpToolOperationsApi';
import { BEARER_TOOL, OAUTH_TOOL, operationWith } from '../../http-tools/test/fixtures';
import { signInAsRole } from '../../../test/authFakes';
import type { Agent } from '../types/agent';
import type { McpServer } from '../../mcp-servers/types/mcpServer';
import type { HttpTool } from '../../http-tools/types/httpTool';

// A seção Ferramentas da aba do agente e a edição exclusiva com a seção Servidores MCP (spec
// agent-http-tool-binding-ui e agent-mcp-binding-ui; change aba-ferramentas-do-agente). Os casos de hoje do MCP ficam
// no AgentToolsTab.test.tsx, sem asserção alterada.

vi.mock('../api/agentsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/agentsApi')>();
  return { ...actual, replaceAgentMcpServers: vi.fn(), replaceAgentHttpTools: vi.fn() };
});

vi.mock('../../mcp-servers/api/mcpServersApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../mcp-servers/api/mcpServersApi')>();
  return { ...actual, listMcpServerTools: vi.fn() };
});

vi.mock('../../http-tools/api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../http-tools/api/httpToolsApi')>();
  return { ...actual, listHttpTools: vi.fn() };
});

vi.mock('../../http-tools/api/httpToolOperationsApi', async (importOriginal) => {
  const actual =
    await importOriginal<typeof import('../../http-tools/api/httpToolOperationsApi')>();
  return { ...actual, listHttpToolOperations: vi.fn() };
});

vi.mock('@mantine/notifications', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@mantine/notifications')>();
  return { ...actual, notifications: { ...actual.notifications, show: vi.fn() } };
});

const A: HttpTool = { ...BEARER_TOOL, id: 'A', name: 'Pedidos', operationCount: 3 };
const B: HttpTool = { ...OAUTH_TOOL, id: 'B', name: 'Estoque', operationCount: 2, isActive: false };
const opsA = [
  operationWith({ id: 'a1', httpToolId: 'A', functionName: 'buscar_pedido' }),
  operationWith({
    id: 'a2',
    httpToolId: 'A',
    functionName: 'criar_pedido',
    method: 'POST',
    path: '/pedidos',
  }),
  operationWith({
    id: 'a3',
    httpToolId: 'A',
    functionName: 'cancelar_pedido',
    method: 'POST',
    path: '/x',
  }),
];
const opsB = [
  operationWith({
    id: 'b1',
    httpToolId: 'B',
    functionName: 'criar_pedido',
    method: 'POST',
    path: '/y',
  }),
  operationWith({ id: 'b2', httpToolId: 'B', functionName: 'consultar_estoque', path: '/z' }),
];

const mcpServer: McpServer = {
  id: 'srv-1',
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
  id: '11111111-1111-1111-1111-111111111111',
  name: 'Atendente',
  instructions: 'Você é um atendente.',
  isActive: true,
  provider: 'openai',
  model: 'gpt-5.6-sol',
  description: null,
  skills: [],
  createdAt: '2026-07-26T00:00:00Z',
  updatedAt: '2026-07-26T00:00:00Z',
  mcpServers: [{ id: 'srv-1', name: 'Zendesk MCP', allowedTools: ['read'] }],
  delegatesTo: [],
  knowledgeBases: [],
  httpTools: [{ id: 'A', operationIds: ['a1', 'a2'] }],
};

function renderTab(overrides?: { agent?: Agent; mcpServers?: McpServer[] }) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [
      {
        path: '/agents/:id',
        element: (
          <AgentToolsTab
            agent={overrides?.agent ?? agent}
            mcpServers={overrides?.mcpServers ?? [mcpServer]}
          />
        ),
      },
      { path: '/agents/:id/edit', element: <p>edição de agente</p> },
      { path: '/http-tools/new', element: <p>cadastro de Ferramenta</p> },
    ],
    { initialEntries: [`/agents/${agent.id}?tab=ferramentas`] },
  );

  render(
    <MantineProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <RouterProvider router={router} />
      </QueryClientProvider>
    </MantineProvider>,
  );

  return router;
}

async function httpRow(id: string) {
  return within(await screen.findByTestId(`agent-http-tool-row-${id}`));
}

function operationsCalls(id: string) {
  return vi.mocked(listHttpToolOperations).mock.calls.filter(([toolId]) => toolId === id).length;
}

describe('AgentToolsTab — seção Ferramentas', () => {
  beforeEach(() => {
    signInAsRole('admin');
    vi.mocked(replaceAgentMcpServers).mockReset();
    vi.mocked(replaceAgentHttpTools).mockReset();
    vi.mocked(notifications.show).mockReset();
    vi.mocked(listMcpServerTools).mockReset();
    vi.mocked(listMcpServerTools).mockResolvedValue({
      success: true,
      tools: [{ name: 'read', description: 'Lê dados' }],
      failureReason: null,
      message: null,
    });
    vi.mocked(listHttpTools).mockReset();
    vi.mocked(listHttpTools).mockResolvedValue([A, B]);
    vi.mocked(listHttpToolOperations).mockReset();
    vi.mocked(listHttpToolOperations).mockImplementation(async (id: string) =>
      id === 'A' ? opsA : id === 'B' ? opsB : [],
    );
  });

  it('as duas seções, na ordem, cada uma com o seu título', async () => {
    renderTab();

    const titulos = await screen.findAllByRole('heading', { level: 3 });
    expect(titulos.map((titulo) => titulo.textContent)).toEqual(['Servidores MCP', 'Ferramentas']);
  });

  it('linhas: nome como link para o detalhe, URL base, "Inativa" só na inativa', async () => {
    renderTab();

    const linhaA = await httpRow('A');
    expect(linhaA.getByRole('link', { name: 'Pedidos' })).toHaveAttribute('href', '/http-tools/A');
    expect(linhaA.getByText(A.baseUrl)).toBeInTheDocument();
    expect(linhaA.queryByText('Inativa')).not.toBeInTheDocument();
    expect((await httpRow('B')).getByText('Inativa')).toBeInTheDocument();
  });

  it('"N de M" com o M do operationCount enquanto a lista não chega', async () => {
    vi.mocked(listHttpToolOperations).mockImplementation(() => new Promise(() => {}));
    renderTab();

    expect((await httpRow('A')).getByText('2 de 3 selecionadas')).toBeInTheDocument();
    expect((await httpRow('B')).getByText('Não vinculado')).toBeInTheDocument();
  });

  it('ao abrir a aba, busca só as funções da Ferramenta já vinculada', async () => {
    renderTab();

    await httpRow('A');
    await waitFor(() => expect(operationsCalls('A')).toBe(1));
    expect(operationsCalls('B')).toBe(0);
  });

  it('colisão com a Ferramenta já vinculada, sem expandi-la: o aviso e "Salvar vínculo" desabilitado antes de qualquer PUT', async () => {
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    await waitFor(() => expect(operationsCalls('A')).toBe(1));
    await user.click((await httpRow('B')).getByRole('checkbox', { name: 'Estoque' }));

    const aviso = await screen.findByTestId('http-tools-collision-criar_pedido');
    expect(aviso).toHaveTextContent('A função criar_pedido está marcada em Pedidos e em Estoque.');
    expect(screen.getByRole('button', { name: 'Salvar vínculo' })).toBeDisabled();
    expect(linhaA.getByRole('button', { name: 'Ver funções' })).toBeInTheDocument();
    expect(replaceAgentHttpTools).not.toHaveBeenCalled();
  });

  it('a lista de funções vale sobre o operationCount, sem aviso de erro', async () => {
    vi.mocked(listHttpToolOperations).mockImplementation(async (id: string) =>
      id === 'A'
        ? [...opsA, operationWith({ id: 'a4', httpToolId: 'A', functionName: 'novo' })]
        : opsB,
    );
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));

    expect(await linhaA.findByText('2 de 4 selecionadas')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('o aviso do endpoint novo e a nota do dedupe, sem nome com sufixo', async () => {
    renderTab();

    expect(await screen.findByText(/não entra sozinho no agente/)).toBeInTheDocument();
    expect(screen.getByTestId('http-tools-dedupe-note')).toHaveTextContent(
      /a função chega ao modelo com outro nome/,
    );
    expect(screen.getByTestId('http-tools-dedupe-note').textContent).not.toMatch(/-2/);
  });

  it('"Ver funções" mostra verbo, nome e descrição; recolher e reabrir não busca de novo', async () => {
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));

    const funcao = within(await screen.findByTestId('agent-http-tool-operation-a2'));
    expect(funcao.getByText('POST')).toBeInTheDocument();
    expect(funcao.getByText('criar_pedido')).toBeInTheDocument();
    expect(funcao.getByText(opsA[1].functionDescription)).toBeInTheDocument();
    expect(linhaA.getByRole('checkbox', { name: 'criar_pedido' })).toBeChecked();
    expect(linhaA.getByRole('checkbox', { name: 'cancelar_pedido' })).not.toBeChecked();

    await user.click(linhaA.getByRole('button', { name: 'Ocultar funções' }));
    await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));
    expect(operationsCalls('A')).toBe(1);
    expect(operationsCalls('B')).toBe(0);
  });

  it('estado intermediário: duas de três marcadas, e acionar a caixa marca as três', async () => {
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    const caixa = linhaA.getByRole('checkbox', { name: 'Pedidos' });
    expect(caixa).not.toBeChecked();
    expect(caixa).toHaveAttribute('data-indeterminate', 'true');

    await user.click(caixa);

    expect(await linhaA.findByText('3 de 3 selecionadas')).toBeInTheDocument();
    expect(linhaA.getByRole('checkbox', { name: 'Pedidos' })).toBeChecked();
    // A lista da vinculada já chegou ao abrir: marcar todas não precisa expandir a linha.
    expect(linhaA.getByRole('button', { name: 'Ver funções' })).toBeInTheDocument();
  });

  it('marcar antes de a lista chegar: expande, busca e marca todas quando ela responde', async () => {
    const user = userEvent.setup();
    renderTab();

    const linhaB = await httpRow('B');
    await user.click(linhaB.getByRole('checkbox', { name: 'Estoque' }));

    expect(await linhaB.findByText('2 de 2 selecionadas')).toBeInTheDocument();
    expect(linhaB.getByRole('checkbox', { name: 'consultar_estoque' })).toBeChecked();
    expect(linhaB.getByRole('button', { name: 'Ocultar funções' })).toBeInTheDocument();
  });

  it('desmarcar todas, sem ter lido a lista, deixa a Ferramenta "Não vinculado"', async () => {
    vi.mocked(listHttpToolOperations).mockImplementation(() => new Promise(() => {}));
    const user = userEvent.setup();
    renderTab({ agent: { ...agent, httpTools: [{ id: 'A', operationIds: ['a1', 'a2', 'a3'] }] } });

    const linhaA = await httpRow('A');
    const caixa = linhaA.getByRole('checkbox', { name: 'Pedidos' });
    expect(caixa).toBeChecked();

    await user.click(caixa);

    expect(linhaA.getByText('Não vinculado')).toBeInTheDocument();
    expect(linhaA.getByRole('checkbox', { name: 'Pedidos' })).not.toBeChecked();
  });

  it('marcar uma função de Ferramenta não vinculada a vincula', async () => {
    const user = userEvent.setup();
    renderTab();

    const linhaB = await httpRow('B');
    await user.click(linhaB.getByRole('button', { name: 'Ver funções' }));
    await user.click(await linhaB.findByRole('checkbox', { name: 'consultar_estoque' }));

    expect(linhaB.getByText('1 de 2 selecionadas')).toBeInTheDocument();
  });

  it('Ferramenta sem endpoint: caixa desabilitada e "Sem endpoints"', async () => {
    vi.mocked(listHttpTools).mockResolvedValue([{ ...A, operationCount: 0 }]);
    renderTab({ agent: { ...agent, httpTools: [] } });

    const linhaA = await httpRow('A');
    expect(linhaA.getByText('Sem endpoints')).toBeInTheDocument();
    expect(linhaA.getByRole('checkbox', { name: 'Pedidos' })).toBeDisabled();
  });

  it('falha ao buscar as funções: a falha na linha, e "Tentar novamente" repete só a dela', async () => {
    vi.mocked(listHttpToolOperations).mockImplementation(async (id: string) => {
      if (id === 'A') throw new Error('falhou');
      return opsB;
    });
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));

    expect(
      await linhaA.findByText('Não foi possível carregar as funções desta Ferramenta.'),
    ).toBeInTheDocument();
    expect(linhaA.getByText('2 de 3 selecionadas')).toBeInTheDocument();

    await user.click(await linhaA.findByRole('button', { name: 'Tentar novamente' }));
    await waitFor(() => expect(operationsCalls('A')).toBe(2));
    expect(operationsCalls('B')).toBe(0);
  });

  it('a falha ao buscar descarta o "marcar todas" pendente sem marcar nada', async () => {
    vi.mocked(listHttpToolOperations).mockRejectedValue(new Error('falhou'));
    const user = userEvent.setup();
    renderTab();

    const linhaB = await httpRow('B');
    await user.click(linhaB.getByRole('checkbox', { name: 'Estoque' }));

    expect(
      await linhaB.findByText('Não foi possível carregar as funções desta Ferramenta.'),
    ).toBeInTheDocument();
    expect(linhaB.getByText('Não vinculado')).toBeInTheDocument();
    expect(screen.queryByTestId('unsaved-changes-bar')).not.toBeInTheDocument();
  });

  it('Ferramenta inativa: aviso só com função marcada, e a caixa continua habilitada', async () => {
    const user = userEvent.setup();
    renderTab();

    const linhaB = await httpRow('B');
    expect(screen.queryByTestId('inactive-bound-http-tool-B')).not.toBeInTheDocument();
    expect(linhaB.getByRole('checkbox', { name: 'Estoque' })).toBeEnabled();

    await user.click(linhaB.getByRole('checkbox', { name: 'Estoque' }));

    expect(await screen.findByTestId('inactive-bound-http-tool-B')).toHaveTextContent(
      'Ferramenta inativa: o vínculo continua gravado, mas as funções marcadas aqui não são oferecidas ao agente enquanto ela estiver inativa.',
    );
  });

  it('NEGATIVO: a Ferramenta ativa e vinculada não diz que as funções são oferecidas ao agente', async () => {
    renderTab();

    const linhaA = await httpRow('A');
    expect(screen.queryByTestId('inactive-bound-http-tool-A')).not.toBeInTheDocument();
    expect(linhaA.queryByText(/oferecid/i)).not.toBeInTheDocument();
    expect(linhaA.queryByText(/em uso|ativa no agente/i)).not.toBeInTheDocument();
  });

  it('colisão vista: aviso, selo nas duas funções, e "Salvar vínculo" desabilitado; desmarcar libera', async () => {
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    const linhaB = await httpRow('B');
    await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));
    await user.click(linhaB.getByRole('button', { name: 'Ver funções' }));
    await user.click(await linhaB.findByRole('checkbox', { name: 'criar_pedido' }));

    const aviso = await screen.findByTestId('http-tools-collision-criar_pedido');
    expect(aviso).toHaveTextContent('A função criar_pedido está marcada em Pedidos e em Estoque.');
    expect(
      within(screen.getByTestId('agent-http-tool-operation-a2')).getByText('Nome repetido'),
    ).toBeInTheDocument();
    expect(
      within(screen.getByTestId('agent-http-tool-operation-b1')).getByText('Nome repetido'),
    ).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Salvar vínculo' })).toBeDisabled();

    await user.click(linhaB.getByRole('checkbox', { name: 'criar_pedido' }));
    await user.click(linhaB.getByRole('checkbox', { name: 'consultar_estoque' }));

    expect(screen.queryByTestId('http-tools-collision-criar_pedido')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Salvar vínculo' })).toBeEnabled();
  });

  it('nomes que diferem só na caixa não colidem', async () => {
    vi.mocked(listHttpToolOperations).mockImplementation(async (id: string) =>
      id === 'A'
        ? opsA
        : [operationWith({ id: 'b1', httpToolId: 'B', functionName: 'Criar_pedido' })],
    );
    vi.mocked(listHttpTools).mockResolvedValue([A, { ...B, operationCount: 1 }]);
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));
    await user.click((await httpRow('B')).getByRole('checkbox', { name: 'Estoque' }));

    await screen.findByRole('checkbox', { name: 'Criar_pedido' });
    expect(screen.queryByTestId(/http-tools-collision-/)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Salvar vínculo' })).toBeEnabled();
  });

  it('função com o nome de uma tool MCP vinculada não é colisão vista', async () => {
    vi.mocked(listHttpToolOperations).mockImplementation(async () => [
      operationWith({ id: 'b1', httpToolId: 'B', functionName: 'read' }),
    ]);
    vi.mocked(listHttpTools).mockResolvedValue([{ ...B, operationCount: 1 }]);
    const user = userEvent.setup();
    renderTab({ agent: { ...agent, httpTools: [] } });

    await user.click((await httpRow('B')).getByRole('checkbox', { name: 'Estoque' }));

    expect(await screen.findByText('1 de 1 selecionadas')).toBeInTheDocument();
    expect(screen.queryByTestId(/http-tools-collision-/)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Salvar vínculo' })).toBeEnabled();
  });

  it('salvar envia só o PUT das Ferramentas, com as operações marcadas, e libera o MCP', async () => {
    vi.mocked(replaceAgentHttpTools).mockResolvedValue({
      ...agent,
      httpTools: [
        { id: 'A', operationIds: ['a1'] },
        { id: 'B', operationIds: ['b1', 'b2'] },
      ],
    });
    const user = userEvent.setup();
    renderTab();

    const linhaA = await httpRow('A');
    await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));
    await user.click(await linhaA.findByRole('checkbox', { name: 'criar_pedido' }));
    await user.click((await httpRow('B')).getByRole('checkbox', { name: 'Estoque' }));
    await screen.findByText('2 de 2 selecionadas');

    await user.click(screen.getByRole('button', { name: 'Salvar vínculo' }));

    await waitFor(() =>
      expect(replaceAgentHttpTools).toHaveBeenCalledWith(agent.id, ['a1', 'b1', 'b2']),
    );
    expect(replaceAgentMcpServers).not.toHaveBeenCalled();
    await waitFor(() =>
      expect(notifications.show).toHaveBeenCalledWith(
        expect.objectContaining({ color: 'green', title: 'Ferramentas salvas' }),
      ),
    );
    await waitFor(() =>
      expect(screen.queryByTestId('unsaved-changes-bar')).not.toBeInTheDocument(),
    );
    expect(screen.getByRole('checkbox', { name: 'Zendesk MCP' })).toBeEnabled();
  });

  it('desmarcar tudo e salvar envia a lista vazia', async () => {
    vi.mocked(replaceAgentHttpTools).mockResolvedValue({ ...agent, httpTools: [] });
    const user = userEvent.setup();
    renderTab();

    // Intermediária marca todas (quando a lista chega); marcada desmarca todas.
    await user.click((await httpRow('A')).getByRole('checkbox', { name: 'Pedidos' }));
    await screen.findByText('3 de 3 selecionadas');
    await user.click((await httpRow('A')).getByRole('checkbox', { name: 'Pedidos' }));
    expect((await httpRow('A')).getByText('Não vinculado')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Salvar vínculo' }));

    await waitFor(() => expect(replaceAgentHttpTools).toHaveBeenCalledWith(agent.id, []));
  });

  it('recusa da API: as mensagens de operationIds no aviso, sem notificação genérica, rascunho e trava intactos', async () => {
    vi.mocked(replaceAgentHttpTools).mockRejectedValue(
      new ApiError(400, 'Requisição inválida', {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: {
          operationIds: [
            'A função criar_pedido aparece em mais de uma Ferramenta deste conjunto: Pedidos (A), Estoque (B). Um agente não pode receber duas funções com o mesmo nome.',
            'Os seguintes ids não correspondem a nenhuma operação cadastrada: zz.',
          ],
        },
      }),
    );
    const user = userEvent.setup();
    renderTab();

    // Só consultar_estoque: nenhuma colisão vista, e a recusa é a da API.
    const linhaB = await httpRow('B');
    await user.click(linhaB.getByRole('button', { name: 'Ver funções' }));
    await user.click(await linhaB.findByRole('checkbox', { name: 'consultar_estoque' }));
    await user.click(screen.getByRole('button', { name: 'Salvar vínculo' }));

    const aviso = await screen.findByTestId('http-tools-submit-error');
    expect(within(aviso).getByText('Nenhuma alteração foi salva')).toBeInTheDocument();
    expect(
      within(aviso).getByText(/A função criar_pedido aparece em mais de uma Ferramenta/),
    ).toBeInTheDocument();
    expect(
      within(aviso).getByText(/não correspondem a nenhuma operação cadastrada/),
    ).toBeInTheDocument();
    expect(notifications.show).not.toHaveBeenCalled();
    expect((await httpRow('B')).getByText('1 de 2 selecionadas')).toBeInTheDocument();
    expect(screen.getByTestId('unsaved-changes-bar')).toBeInTheDocument();
    expect(screen.getByRole('checkbox', { name: 'Zendesk MCP' })).toBeDisabled();
  });

  it('alterar as Ferramentas trava os Servidores MCP, com a nota, e "Ver tools" continua', async () => {
    const user = userEvent.setup();
    renderTab();

    await user.click((await httpRow('A')).getByRole('checkbox', { name: 'Pedidos' }));

    expect(await screen.findByTestId('mcp-servers-locked-note')).toHaveTextContent(
      'Salve ou descarte as alterações em Ferramentas para editar os servidores MCP.',
    );
    expect(screen.getByRole('checkbox', { name: 'Zendesk MCP' })).toBeDisabled();
    expect(screen.getByRole('button', { name: /ver tools/i })).toBeEnabled();
    expect(
      within(screen.getByTestId('unsaved-changes-bar')).getByText(
        'Alterações não salvas nas Ferramentas deste agente',
      ),
    ).toBeInTheDocument();
  });

  it('alterar os Servidores MCP trava as Ferramentas, com a nota, e "Ver funções" continua', async () => {
    const user = userEvent.setup();
    renderTab();

    await user.click(await screen.findByRole('checkbox', { name: 'Zendesk MCP' }));

    expect(await screen.findByTestId('http-tools-locked-note')).toHaveTextContent(
      'Salve ou descarte as alterações em Servidores MCP para editar as Ferramentas.',
    );
    const linhaA = await httpRow('A');
    expect(linhaA.getByRole('checkbox', { name: 'Pedidos' })).toBeDisabled();
    expect(linhaA.getByRole('button', { name: 'Ver funções' })).toBeEnabled();
    expect(
      within(screen.getByTestId('unsaved-changes-bar')).getByText(
        'Alterações não salvas neste vínculo',
      ),
    ).toBeInTheDocument();
  });

  it('descartar devolve só as Ferramentas ao salvo, sem PUT, e libera o MCP', async () => {
    const user = userEvent.setup();
    renderTab();

    await user.click((await httpRow('A')).getByRole('checkbox', { name: 'Pedidos' }));
    await user.click(await screen.findByRole('button', { name: 'Descartar' }));

    expect((await httpRow('A')).getByText('2 de 3 selecionadas')).toBeInTheDocument();
    expect(replaceAgentHttpTools).not.toHaveBeenCalled();
    expect(screen.queryByTestId('unsaved-changes-bar')).not.toBeInTheDocument();
    expect(screen.getByRole('checkbox', { name: 'Zendesk MCP' })).toBeEnabled();
  });

  it('a guarda de saída nomeia as Ferramentas', async () => {
    const user = userEvent.setup();
    const router = renderTab();

    await user.click((await httpRow('A')).getByRole('checkbox', { name: 'Pedidos' }));
    await screen.findByText('3 de 3 selecionadas');
    await router.navigate(`/agents/${agent.id}/edit`);

    expect(
      await screen.findByText('As alterações nas Ferramentas deste agente serão descartadas.'),
    ).toBeInTheDocument();
  });

  it('a falha do catálogo de Ferramentas fica na seção, e o MCP aparece', async () => {
    vi.mocked(listHttpTools).mockRejectedValue(new Error('falhou'));
    renderTab();

    expect(
      await screen.findByText('Não foi possível carregar as Ferramentas.'),
    ).toBeInTheDocument();
    expect(screen.getByRole('checkbox', { name: 'Zendesk MCP' })).toBeEnabled();
  });

  it('catálogo de servidores MCP vazio: a seção Ferramentas continua com as caixas dela', async () => {
    renderTab({ mcpServers: [] });

    expect(await screen.findByText(/nenhum servidor mcp cadastrado/i)).toBeInTheDocument();
    expect((await httpRow('A')).getByRole('checkbox', { name: 'Pedidos' })).toBeEnabled();
  });

  it('catálogo de Ferramentas vazio: o texto, e "Nova ferramenta" para o Admin', async () => {
    vi.mocked(listHttpTools).mockResolvedValue([]);
    renderTab();

    expect(await screen.findByText('Nenhuma Ferramenta cadastrada ainda.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Nova ferramenta' })).toHaveAttribute(
      'href',
      '/http-tools/new',
    );
  });

  it('httpTools ausente no agente vale como vazio', async () => {
    const semChave: Agent = { ...agent };
    delete semChave.httpTools;
    renderTab({ agent: semChave });

    expect((await httpRow('A')).getByText('Não vinculado')).toBeInTheDocument();
  });

  describe('papéis', () => {
    it('Operador: caixas habilitadas e sem "Nova ferramenta" no vazio', async () => {
      signInAsRole('operador');
      renderTab();

      expect((await httpRow('A')).getByRole('checkbox', { name: 'Pedidos' })).toBeEnabled();
    });

    it('Operador: sem "Nova ferramenta" no catálogo vazio', async () => {
      signInAsRole('operador');
      vi.mocked(listHttpTools).mockResolvedValue([]);
      renderTab();

      expect(await screen.findByText('Nenhuma Ferramenta cadastrada ainda.')).toBeInTheDocument();
      expect(screen.queryByRole('link', { name: 'Nova ferramenta' })).not.toBeInTheDocument();
    });

    it('Leitor: caixas marcadas e desabilitadas, "Ver funções" e o link, sem barra', async () => {
      signInAsRole('leitor');
      const user = userEvent.setup();
      renderTab();

      const linhaA = await httpRow('A');
      expect(linhaA.getByRole('checkbox', { name: 'Pedidos' })).toBeDisabled();
      expect(linhaA.getByRole('link', { name: 'Pedidos' })).toBeInTheDocument();
      await user.click(linhaA.getByRole('button', { name: 'Ver funções' }));
      const funcao = await linhaA.findByRole('checkbox', { name: 'criar_pedido' });
      expect(funcao).toBeChecked();
      expect(funcao).toBeDisabled();
      expect(screen.queryByTestId('unsaved-changes-bar')).not.toBeInTheDocument();
      expect(screen.queryByRole('button', { name: 'Salvar vínculo' })).not.toBeInTheDocument();
    });

    it('Leitor: sem "Nova ferramenta" no catálogo vazio', async () => {
      signInAsRole('leitor');
      vi.mocked(listHttpTools).mockResolvedValue([]);
      renderTab();

      expect(await screen.findByText('Nenhuma Ferramenta cadastrada ainda.')).toBeInTheDocument();
      expect(screen.queryByRole('link', { name: 'Nova ferramenta' })).not.toBeInTheDocument();
    });
  });
});

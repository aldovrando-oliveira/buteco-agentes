import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { MemoryRouter, Route, Routes } from 'react-router';
import { notifications } from '@mantine/notifications';
import { theme } from '../../../theme';
import { McpServerDetailPage } from './McpServerDetailPage';
import {
  ApiError,
  activateMcpServer,
  deactivateMcpServer,
  getMcpServer,
  testSavedMcpServerConnection,
} from '../api/mcpServersApi';
import { listAgents } from '../../agents/api/agentsApi';
import { listMcpServerTools } from '../api/mcpServersApi';
import type { McpServer } from '../types/mcpServer';
import type { Agent } from '../../agents/types/agent';
import { signInAsRole } from '../../../test/authFakes';

vi.mock('../api/mcpServersApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/mcpServersApi')>();
  return {
    ...actual,
    getMcpServer: vi.fn(),
    activateMcpServer: vi.fn(),
    deactivateMcpServer: vi.fn(),
    testSavedMcpServerConnection: vi.fn(),
    listMcpServerTools: vi.fn(),
  };
});

vi.mock('../../agents/api/agentsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../agents/api/agentsApi')>();
  return { ...actual, listAgents: vi.fn() };
});

vi.mock('@mantine/notifications', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@mantine/notifications')>();
  return { ...actual, notifications: { ...actual.notifications, show: vi.fn() } };
});

const activeMcpServer: McpServer = {
  id: 'eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee',
  name: 'Zendesk MCP',
  description: 'Servidor MCP do Zendesk',
  url: 'https://mcp.zendesk.example/sse',
  authType: 'BearerToken',
  authHeaderName: null,
  isActive: true,
  createdAt: '2026-08-01T00:00:00Z',
  updatedAt: '2026-08-01T00:00:00Z',
};

const inactiveMcpServer: McpServer = { ...activeMcpServer, isActive: false };

function agent(overrides: Partial<Agent>): Agent {
  return {
    id: 'agent-1',
    name: 'Atendente',
    instructions: 'Você é um atendente simpático.',
    isActive: true,
    provider: 'openai',
    model: 'gpt-5.6-sol',
    description: null,
    skills: [],
    createdAt: '2026-07-26T00:00:00Z',
    updatedAt: '2026-07-26T00:00:00Z',
    mcpServers: [],
    delegatesTo: [],
    knowledgeBases: [],
    a2a: null,
    ...overrides,
  };
}

function agentUsing(overrides: Partial<Agent>, allowedTools: string[] = ['read']): Agent {
  return agent({
    ...overrides,
    mcpServers: [{ id: activeMcpServer.id, name: activeMcpServer.name, allowedTools }],
  });
}

function renderPage(id: string) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <MantineProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <MemoryRouter initialEntries={[`/mcp-servers/${id}`]}>
          <Routes>
            <Route path="/mcp-servers/:id" element={<McpServerDetailPage />} />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>
    </MantineProvider>,
  );
}

describe('McpServerDetailPage', () => {
  beforeEach(() => {
    vi.mocked(getMcpServer).mockReset();
    vi.mocked(activateMcpServer).mockReset();
    vi.mocked(deactivateMcpServer).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
    vi.mocked(notifications.show).mockReset();
    vi.mocked(listAgents).mockReset();
    vi.mocked(listAgents).mockResolvedValue([]);
    vi.mocked(listMcpServerTools).mockReset();
    vi.mocked(listMcpServerTools).mockResolvedValue({
      success: true,
      tools: [{ name: 'read', description: 'Lê dados' }],
      failureReason: null,
      message: null,
    });
  });

  it('exibe nome, url, autenticação, estado, link de edição e ação de desativar de um servidor ativo', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);

    renderPage(activeMcpServer.id);

    expect(await screen.findByRole('heading', { name: activeMcpServer.name })).toBeInTheDocument();
    expect(screen.getByText('Ativo')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /editar/i })).toHaveAttribute(
      'href',
      `/mcp-servers/${activeMcpServer.id}/edit`,
    );
    expect(screen.getByRole('button', { name: /desativar/i })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^ativar$/i })).not.toBeInTheDocument();
  });

  it('exibe estado de "não encontrado" quando o servidor MCP não existe', async () => {
    vi.mocked(getMcpServer).mockRejectedValue(new ApiError(404, 'Não encontrado'));

    renderPage('inexistente');

    expect(await screen.findByText('Servidor MCP não encontrado.')).toBeInTheDocument();
  });

  it('exibe a ação "Ativar" (e não "Desativar") para um servidor inativo', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(inactiveMcpServer);

    renderPage(inactiveMcpServer.id);

    expect(await screen.findByText('Inativo')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^ativar$/i })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /desativar/i })).not.toBeInTheDocument();
  });

  it('ao ativar, envia a requisição imediatamente sem confirmação e atualiza o indicador', async () => {
    vi.mocked(getMcpServer)
      .mockResolvedValueOnce(inactiveMcpServer)
      .mockResolvedValue(activeMcpServer);
    vi.mocked(activateMcpServer).mockResolvedValue(activeMcpServer);
    const user = userEvent.setup();

    renderPage(inactiveMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /^ativar$/i }));

    expect(activateMcpServer).toHaveBeenCalledWith(inactiveMcpServer.id);
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    await waitFor(() =>
      expect(notifications.show).toHaveBeenCalledWith(expect.objectContaining({ color: 'green' })),
    );
    expect(await screen.findByText('Ativo')).toBeInTheDocument();
  });

  it('ao clicar em "Desativar", abre o modal de confirmação sem enviar a requisição', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /desativar/i }));

    expect(await screen.findByRole('dialog')).toBeInTheDocument();
    expect(deactivateMcpServer).not.toHaveBeenCalled();
  });

  it('confirmar a desativação envia a requisição, notifica sucesso e atualiza o indicador para inativo', async () => {
    vi.mocked(getMcpServer)
      .mockResolvedValueOnce(activeMcpServer)
      .mockResolvedValue(inactiveMcpServer);
    vi.mocked(deactivateMcpServer).mockResolvedValue(inactiveMcpServer);
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /desativar/i }));
    await screen.findByRole('dialog');
    await user.click(screen.getByRole('button', { name: /confirmar desativação/i }));

    expect(deactivateMcpServer).toHaveBeenCalledWith(activeMcpServer.id);
    await waitFor(() =>
      expect(notifications.show).toHaveBeenCalledWith(expect.objectContaining({ color: 'green' })),
    );
    expect(await screen.findByText('Inativo')).toBeInTheDocument();
  });

  it('teste de conexão salvo bem-sucedido exibe indicação inline de sucesso, sem toast nem modal', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Conexão bem-sucedida')).toBeInTheDocument();
    expect(testSavedMcpServerConnection).toHaveBeenCalledWith(activeMcpServer.id);
    expect(notifications.show).not.toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('teste de conexão salvo com falha exibe o motivo retornado, sem toast nem modal', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: false,
      failureReason: 'CredentialDecryptionFailed',
      message: 'Não foi possível decifrar a credencial persistida.',
    });
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Falha na conexão')).toBeInTheDocument();
    expect(
      screen.getByText('Não foi possível decifrar a credencial persistida.'),
    ).toBeInTheDocument();
    expect(notifications.show).not.toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  // #167 (change mcp-credencial-valor-validado, D5): o re-teste de um servidor salvo cuja
  // credencial reprova na reconferência mostra a orientação e a mensagem fixa da API.
  it('re-teste com credencial salva inválida orienta a informar a credencial de novo', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: false,
      failureReason: 'SavedCredentialInvalid',
      message:
        'A credencial salva para este servidor tem um caractere que não pode ser enviado numa requisição. Edite o servidor e informe a credencial de novo. Nenhuma requisição foi feita.',
    });
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /testar conexão/i }));

    expect(
      await screen.findByText(
        'A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo.',
      ),
    ).toBeInTheDocument();
    expect(screen.getByText('SavedCredentialInvalid')).toBeInTheDocument();
    expect(screen.getByText(/Nenhuma requisição foi feita\./)).toBeInTheDocument();
  });

  it('exibe a linha de credencial cifrada quando a autenticação exige credencial', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);

    renderPage(activeMcpServer.id);

    expect(await screen.findByTestId('credential-row')).toHaveTextContent('cifrada');
  });

  it('não exibe linha de credencial quando o tipo de autenticação é None', async () => {
    vi.mocked(getMcpServer).mockResolvedValue({ ...activeMcpServer, authType: 'None' });

    renderPage(activeMcpServer.id);

    await screen.findByRole('heading', { name: activeMcpServer.name });
    expect(screen.queryByTestId('credential-row')).not.toBeInTheDocument();
  });

  it('o catálogo de tools começa ocioso e só consulta o servidor ao ser acionado', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await screen.findByTestId('mcp-server-tools-catalog');
    expect(listMcpServerTools).not.toHaveBeenCalled();

    await user.click(screen.getByRole('button', { name: 'Atualizar' }));

    expect(await screen.findByText('read')).toBeInTheDocument();
    expect(listMcpServerTools).toHaveBeenCalledWith(activeMcpServer.id);
  });

  it('exibe os agentes que usam o servidor, com as tools permitidas', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    vi.mocked(listAgents).mockResolvedValue([agentUsing({ id: 'a1', name: 'Atendente' })]);

    renderPage(activeMcpServer.id);

    const card = within(await screen.findByTestId('mcp-server-agents-card'));
    expect(card.getByRole('link', { name: 'Atendente' })).toHaveAttribute('href', '/agents/a1');
    expect(card.getByText('read')).toBeInTheDocument();
  });

  it('informa que desativar não afeta ninguém quando nenhum agente usa o servidor', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);

    renderPage(activeMcpServer.id);

    const card = within(await screen.findByTestId('mcp-server-agents-card'));
    expect(card.getByText(/não afeta nenhum agente agora/)).toBeInTheDocument();
  });

  it('o diálogo de desativação nomeia os agentes afetados', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    vi.mocked(listAgents).mockResolvedValue([
      agentUsing({ id: 'a1', name: 'Atendente' }),
      agentUsing({ id: 'a2', name: 'Cobrança' }, []),
    ]);
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /desativar/i }));

    const affected = await screen.findByTestId('deactivate-affected-agents');
    expect(affected).toHaveTextContent('Afeta 2 agentes');
    expect(affected).toHaveTextContent('Atendente, Cobrança');
  });

  it('o diálogo de desativação informa quando nenhum agente é afetado', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /desativar/i }));

    expect(await screen.findByTestId('deactivate-no-agents')).toBeInTheDocument();
    expect(screen.queryByTestId('deactivate-affected-agents')).not.toBeInTheDocument();
  });

  it('falha ao carregar o catálogo de agentes não quebra o detalhe do servidor', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    vi.mocked(listAgents).mockRejectedValue(new Error('falha de rede'));

    renderPage(activeMcpServer.id);

    expect(await screen.findByRole('heading', { name: activeMcpServer.name })).toBeInTheDocument();
    const card = within(screen.getByTestId('mcp-server-agents-card'));
    expect(card.getByText(/Não foi possível carregar a informação de uso/)).toBeInTheDocument();
  });

  it('o resultado do teste indica que não é persistido', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();

    renderPage(activeMcpServer.id);

    await user.click(await screen.findByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText(/resultado não é persistido/)).toBeInTheDocument();
  });

  it('oferece volta para a listagem, inclusive em acesso direto pela URL', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);

    renderPage(activeMcpServer.id);

    // O harness monta a página de detalhe como primeira entrada do histórico:
    // não há para onde voltar, e o link precisa funcionar mesmo assim.
    const volta = await screen.findByRole('link', { name: 'Servidores MCP' });

    expect(volta).toHaveAttribute('href', '/mcp-servers');
  });
});

// Spec `panel-roles`, "Leitor no MCP" (change papeis-no-painel).
describe('McpServerDetailPage por papel', () => {
  it('Leitor no MCP', async () => {
    signInAsRole('leitor');
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    renderPage(activeMcpServer.id);

    await screen.findByRole('heading', { name: activeMcpServer.name });
    expect(screen.queryByRole('button', { name: 'Testar conexão' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Editar' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /desativar/i })).not.toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /ver tools|carregar tools|atualizar/i }),
    ).toBeInTheDocument();
  });

  it('o Operador vê Testar conexão', async () => {
    signInAsRole('operador');
    vi.mocked(getMcpServer).mockResolvedValue(activeMcpServer);
    renderPage(activeMcpServer.id);

    expect(await screen.findByRole('button', { name: 'Testar conexão' })).toBeInTheDocument();
  });
});

// Re-teste de um servidor OAuth no detalhe (change telas-mcp-oauth-client-credentials, 8.3).
describe('McpServerDetailPage — OAuth client credentials', () => {
  const oauthServer = {
    ...activeMcpServer,
    authType: 'OAuthClientCredentials' as const,
    oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
    oauthClientId: 'buteco-agentes',
    oauthScope: null,
    oauthClientAuthMethod: 'ClientSecretBasic' as const,
    oauthAudience: null,
    oauthSendResource: true,
  };

  beforeEach(() => {
    vi.mocked(getMcpServer).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
    vi.mocked(listAgents).mockReset();
    vi.mocked(listAgents).mockResolvedValue([]);
  });

  it('mostra o rótulo e a configuração OAuth no card', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);

    renderPage(oauthServer.id);

    expect(await screen.findByText('OAuth (client credentials)')).toBeInTheDocument();
    expect(screen.getByTestId('oauth-token-url-row')).toHaveTextContent(oauthServer.oauthTokenUrl);
  });

  it('sucesso do re-teste diz que o token foi obtido', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();

    renderPage(oauthServer.id);
    await user.click(await screen.findByRole('button', { name: /testar conexão/i }));

    expect(
      await screen.findByText(
        'O token foi obtido e a conexão com o servidor MCP foi estabelecida.',
      ),
    ).toBeInTheDocument();
  });

  it('URL de token bloqueada: a orientação e a mensagem da API', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: false,
      failureReason: 'TokenEndpointBlocked',
      message:
        'O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita.',
    });
    const user = userEvent.setup();

    renderPage(oauthServer.id);
    await user.click(await screen.findByRole('button', { name: /testar conexão/i }));

    expect(
      await screen.findByText(
        'URL de token bloqueada — a URL de token aponta para um endereço que esta instalação não acessa. Use o endereço do servidor de autorização que a plataforma pode alcançar.',
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        'O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita.',
      ),
    ).toBeInTheDocument();
  });
});

import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { MemoryRouter } from 'react-router';
import { theme } from '../../../theme';
import { AgentListPage } from './AgentListPage';
import { listAgents } from '../api/agentsApi';
import { listProviders } from '../api/providersApi';
import type { ProviderCatalogEntry } from '../types/agent';
import type { Agent } from '../types/agent';
import { signInAsRole } from '../../../test/authFakes';

vi.mock('../api/agentsApi', () => ({
  listAgents: vi.fn(),
}));

vi.mock('../api/providersApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/providersApi')>();
  return { ...actual, listProviders: vi.fn() };
});

const agent: Agent = {
  id: '11111111-1111-1111-1111-111111111111',
  name: 'Atendente',
  instructions: 'Você é um atendente simpático.',
  isActive: true,
  provider: 'openai',
  model: 'gpt-5.6-sol',
  createdAt: '2026-07-26T00:00:00Z',
  updatedAt: '2026-07-26T00:00:00Z',
  mcpServers: [],
  description: null,
  skills: [],
  delegatesTo: [],
  knowledgeBases: [],
  a2a: null,
};

function renderPage() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <MantineProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <AgentListPage />
        </MemoryRouter>
      </QueryClientProvider>
    </MantineProvider>,
  );
}

describe('AgentListPage', () => {
  beforeEach(() => {
    vi.mocked(listAgents).mockReset();
    // `GET /providers` para o selo; sem resposta de teste, uma lista sem provedor: nenhum selo.
    vi.mocked(listProviders).mockReset();
    vi.mocked(listProviders).mockResolvedValue([]);
  });

  it('exibe um indicador de carregamento enquanto a lista não chega', () => {
    vi.mocked(listAgents).mockReturnValue(new Promise(() => {}));

    renderPage();

    expect(screen.getByText('Carregando agentes...')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Novo agente' })).toBeInTheDocument();
  });

  it('renderiza a lista quando existem agentes cadastrados', async () => {
    vi.mocked(listAgents).mockResolvedValue([agent]);

    renderPage();

    expect(await screen.findByRole('link', { name: agent.name })).toBeInTheDocument();
  });

  it('exibe mensagem de lista vazia e mantém o botão de criar visível', async () => {
    vi.mocked(listAgents).mockResolvedValue([]);

    renderPage();

    expect(await screen.findByText('Nenhum agente cadastrado ainda.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Novo agente' })).toBeInTheDocument();
  });

  it('exibe estado de erro quando a lista falha ao carregar', async () => {
    vi.mocked(listAgents).mockRejectedValue(new Error('falha de rede'));

    renderPage();

    expect(await screen.findByText('Não foi possível carregar os agentes.')).toBeInTheDocument();
  });

  const cobranca: Agent = {
    ...agent,
    id: '22222222-2222-2222-2222-222222222222',
    name: 'Cobrança Ativa',
    description: 'Negocia dívidas em atraso',
  };

  const inativo: Agent = {
    ...agent,
    id: '33333333-3333-3333-3333-333333333333',
    name: 'Triagem',
    isActive: false,
  };

  const semProvedor: Agent = {
    ...agent,
    id: '44444444-4444-4444-4444-444444444444',
    name: 'Legado',
    provider: null,
    model: null,
  };

  async function renderWithAgents(agents: Agent[]) {
    vi.mocked(listAgents).mockResolvedValue(agents);
    renderPage();
    await screen.findByLabelText('Buscar por nome ou descrição');
  }

  // Restrito à tabela: fora dela existe o link de cadastrar agente.
  function visibleAgentNames() {
    const table = screen.queryByRole('table');
    return table
      ? within(table)
          .getAllByRole('link')
          .map((link) => link.textContent)
      : [];
  }

  it('exibe a quantidade de agentes cadastrados', async () => {
    await renderWithAgents([agent, cobranca]);

    expect(screen.getByText(/2 agentes cadastrados/)).toBeInTheDocument();
  });

  it('usa o singular quando há um único agente cadastrado', async () => {
    await renderWithAgents([agent]);

    expect(screen.getByText(/1 agente cadastrado/)).toBeInTheDocument();
  });

  it('busca por nome do agente', async () => {
    const user = userEvent.setup();
    await renderWithAgents([agent, cobranca]);

    await user.type(screen.getByLabelText('Buscar por nome ou descrição'), 'triagem');

    expect(screen.getByText('Nenhum agente corresponde à busca.')).toBeInTheDocument();

    await user.clear(screen.getByLabelText('Buscar por nome ou descrição'));
    await user.type(screen.getByLabelText('Buscar por nome ou descrição'), 'atendente');

    expect(visibleAgentNames()).toContain('Atendente');
    expect(visibleAgentNames()).not.toContain('Cobrança Ativa');
  });

  it('busca também pela descrição do agente', async () => {
    const user = userEvent.setup();
    await renderWithAgents([agent, cobranca]);

    await user.type(screen.getByLabelText('Buscar por nome ou descrição'), 'dívidas');

    expect(visibleAgentNames()).toEqual(['Cobrança Ativa']);
  });

  it('busca ignorando acentuação e caixa', async () => {
    const user = userEvent.setup();
    await renderWithAgents([agent, cobranca]);

    await user.type(screen.getByLabelText('Buscar por nome ou descrição'), 'COBRANCA');

    expect(visibleAgentNames()).toEqual(['Cobrança Ativa']);
  });

  it('filtra por agentes ativos e inativos', async () => {
    const user = userEvent.setup();
    await renderWithAgents([agent, inativo]);

    await user.click(screen.getByRole('radio', { name: 'Ativos' }));
    expect(visibleAgentNames()).toEqual(['Atendente']);

    await user.click(screen.getByRole('radio', { name: 'Inativos' }));
    expect(visibleAgentNames()).toEqual(['Triagem']);

    await user.click(screen.getByRole('radio', { name: 'Todos' }));
    expect(visibleAgentNames()).toHaveLength(2);
  });

  it('filtra pelos agentes que precisam de reconfiguração', async () => {
    const user = userEvent.setup();
    await renderWithAgents([agent, semProvedor]);

    await user.click(screen.getByRole('radio', { name: 'Reconfigurar' }));

    expect(visibleAgentNames()).toEqual(['Legado']);
  });

  it('aplica busca e filtro em conjunto', async () => {
    const user = userEvent.setup();
    await renderWithAgents([agent, cobranca, inativo]);

    await user.type(screen.getByLabelText('Buscar por nome ou descrição'), 'a');
    await user.click(screen.getByRole('radio', { name: 'Inativos' }));

    expect(visibleAgentNames()).toEqual(['Triagem']);
  });

  it('mensagem de nenhum resultado é distinta da de catálogo vazio', async () => {
    const user = userEvent.setup();
    await renderWithAgents([agent]);

    await user.type(screen.getByLabelText('Buscar por nome ou descrição'), 'inexistente');

    expect(screen.getByText('Nenhum agente corresponde à busca.')).toBeInTheDocument();
    expect(screen.queryByText('Nenhum agente cadastrado ainda.')).not.toBeInTheDocument();
  });

  it('catálogo vazio não exibe campo de busca nem filtro', async () => {
    vi.mocked(listAgents).mockResolvedValue([]);

    renderPage();

    await screen.findByText('Nenhum agente cadastrado ainda.');
    expect(screen.queryByLabelText('Buscar por nome ou descrição')).not.toBeInTheDocument();
    expect(screen.queryByRole('radio', { name: 'Ativos' })).not.toBeInTheDocument();
  });

  it('mantém a busca alcançável sem rótulo visível', async () => {
    await renderWithAgents([agent]);

    // O rótulo visível saiu; o texto de exemplo virou o nome acessível. Sem
    // isto, a busca deixaria de ser alcançável por quem usa leitor de tela.
    expect(screen.getByLabelText('Buscar por nome ou descrição')).toBeInTheDocument();
    expect(screen.queryByText('Buscar')).not.toBeInTheDocument();
  });
});

// O que cada papel vê (spec `panel-roles`; change papeis-no-painel). O papel é gravado: o
// padrão do setup é o Admin.
describe('AgentListPage por papel', () => {
  it('o Leitor não vê "Novo agente", e vê a lista', async () => {
    signInAsRole('leitor');
    vi.mocked(listAgents).mockResolvedValue([agent]);
    renderPage();

    expect(await screen.findByText(agent.name)).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Novo agente' })).not.toBeInTheDocument();
  });

  it('o Operador vê "Novo agente"', async () => {
    signInAsRole('operador');
    vi.mocked(listAgents).mockResolvedValue([agent]);
    renderPage();

    expect(await screen.findByRole('link', { name: 'Novo agente' })).toBeInTheDocument();
  });
});

// Spec `agent-catalog-ui`, "Indicador de modelo não habilitado na lista e no detalhe" (change
// telas-curadoria-modelos; quadro `AgenteModeloRetirado`, `tela=lista`).
describe('AgentListPage — modelo não habilitado', () => {
  const PROVIDERS: ProviderCatalogEntry[] = [
    { id: 'anthropic', models: ['claude-haiku-4-5', 'claude-sonnet-5'] },
    { id: 'openai', models: ['gpt-5.6-sol'] },
  ];
  const retirado: Agent = { ...agent, id: 'a-varejo', name: 'Atendimento Varejo', provider: 'anthropic', model: 'claude-opus-5' };
  const habilitado: Agent = { ...agent, id: 'a-pedidos', name: 'Triagem de Pedidos' };
  const semChave: Agent = { ...agent, id: 'a-gemini', name: 'Gemini', provider: 'gemini', model: 'gemini-3.6-flash' };
  const legado: Agent = { ...agent, id: 'a-cobranca', name: 'Cobrança', provider: null, model: null, isActive: false };
  const linhaDe = async (nome: string) => (await screen.findByRole('link', { name: nome })).closest('tr')!;

  beforeEach(() => {
    vi.mocked(listAgents).mockResolvedValue([retirado, habilitado, semChave, legado]);
  });

  it('o selo antes do estado, só no agente com o modelo fora da lista do provedor', async () => {
    vi.mocked(listProviders).mockResolvedValue(PROVIDERS);

    renderPage();

    const varejo = await linhaDe('Atendimento Varejo');
    const selo = await within(varejo).findByText('Modelo não habilitado');
    const estados = [...varejo.querySelectorAll('.mantine-Badge-root')].map((b) => b.textContent);
    expect(estados).toEqual(['Modelo não habilitado', 'Ativo']);
    expect(selo).toBeInTheDocument();
    expect(within(await linhaDe('Triagem de Pedidos')).queryByText('Modelo não habilitado')).not.toBeInTheDocument();
  });

  it('NEGATIVO: provedor fora de GET /providers, e os dois selos não convivem', async () => {
    vi.mocked(listProviders).mockResolvedValue(PROVIDERS);

    renderPage();

    await within(await linhaDe('Atendimento Varejo')).findByText('Modelo não habilitado');
    expect(within(await linhaDe('Gemini')).queryByText('Modelo não habilitado')).not.toBeInTheDocument();
    const cobranca = await linhaDe('Cobrança');
    expect(within(cobranca).getByText('Precisa de reconfiguração')).toBeInTheDocument();
    expect(within(cobranca).queryByText('Modelo não habilitado')).not.toBeInTheDocument();
  });

  it('NEGATIVO: com GET /providers em voo, a lista aparece e nenhum selo', async () => {
    vi.mocked(listProviders).mockReturnValue(new Promise(() => {}));

    renderPage();

    await linhaDe('Atendimento Varejo');
    expect(screen.queryByText('Modelo não habilitado')).not.toBeInTheDocument();
  });

  it('NEGATIVO: com GET /providers em falha, a lista aparece e nenhum selo', async () => {
    vi.mocked(listProviders).mockRejectedValue(new Error('500'));

    renderPage();

    await linhaDe('Atendimento Varejo');
    await waitFor(() => expect(listProviders).toHaveBeenCalled());
    await new Promise((r) => setTimeout(r, 0));
    expect(screen.queryByText('Modelo não habilitado')).not.toBeInTheDocument();
  });
});

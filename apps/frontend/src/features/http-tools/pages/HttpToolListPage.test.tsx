import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { signInAsRole } from '../../../test/authFakes';
import { listAgents } from '../../agents/api/agentsApi';
import { ApiError, getHttpTool, listHttpTools } from '../api/httpToolsApi';
import { BEARER_TOOL, OAUTH_TOOL, agentWith, renderAt } from '../test/fixtures';
import { HttpToolListPage } from './HttpToolListPage';

vi.mock('../api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolsApi')>();
  return { ...actual, listHttpTools: vi.fn(), getHttpTool: vi.fn() };
});

vi.mock('../../agents/api/agentsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../agents/api/agentsApi')>();
  return { ...actual, listAgents: vi.fn() };
});

function renderList() {
  return renderAt('/http-tools', '/http-tools', <HttpToolListPage />);
}

beforeEach(() => {
  vi.mocked(listHttpTools).mockReset();
  vi.mocked(getHttpTool).mockReset();
  vi.mocked(listAgents).mockReset();
});

describe('HttpToolListPage', () => {
  it('título, descrição e a tabela, para o Admin com "Nova ferramenta"', async () => {
    vi.mocked(listHttpTools).mockResolvedValue([BEARER_TOOL, OAUTH_TOOL]);
    vi.mocked(listAgents).mockResolvedValue([
      agentWith('a', 'Atendimento', [{ id: 'f2', operationIds: ['o1'] }]),
    ]);
    renderList();

    expect(await screen.findByRole('link', { name: 'Pedidos' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Ferramentas' })).toBeInTheDocument();
    expect(screen.getByText('APIs REST que os agentes chamam como funções.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Nova ferramenta' })).toHaveAttribute(
      'href',
      '/http-tools/new',
    );
  });

  // Nenhuma chamada por linha (D4).
  it('só GET /http-tools e GET /agents, nenhuma consulta por Ferramenta', async () => {
    vi.mocked(listHttpTools).mockResolvedValue([BEARER_TOOL, OAUTH_TOOL, { ...BEARER_TOOL, id: 'f3' }]);
    vi.mocked(listAgents).mockResolvedValue([]);
    renderList();

    await screen.findByRole('link', { name: 'Estoque' });
    expect(listHttpTools).toHaveBeenCalledTimes(1);
    expect(getHttpTool).not.toHaveBeenCalled();
  });

  // GUARDA G107: reprova com "Nova ferramenta" para o Operador.
  it.each(['operador', 'leitor'] as const)('%s não vê "Nova ferramenta"', async (papel) => {
    signInAsRole(papel);
    vi.mocked(listHttpTools).mockResolvedValue([BEARER_TOOL]);
    vi.mocked(listAgents).mockResolvedValue([]);
    renderList();

    await screen.findByRole('link', { name: 'Pedidos' });
    expect(screen.queryByRole('link', { name: 'Nova ferramenta' })).not.toBeInTheDocument();
  });

  it('lista vazia', async () => {
    vi.mocked(listHttpTools).mockResolvedValue([]);
    vi.mocked(listAgents).mockResolvedValue([]);
    renderList();
    expect(await screen.findByText('Nenhuma ferramenta cadastrada.')).toBeInTheDocument();
  });

  it('erro ao carregar', async () => {
    vi.mocked(listHttpTools).mockRejectedValue(new ApiError(500, 'erro'));
    vi.mocked(listAgents).mockResolvedValue([]);
    renderList();
    expect(await screen.findByText('Não foi possível carregar as ferramentas.')).toBeInTheDocument();
  });

  it('sem quadros de contagem', async () => {
    vi.mocked(listHttpTools).mockResolvedValue([BEARER_TOOL, OAUTH_TOOL]);
    vi.mocked(listAgents).mockResolvedValue([]);
    renderList();
    await screen.findByRole('link', { name: 'Pedidos' });
    expect(screen.queryByText(/cadastrad/)).not.toBeInTheDocument();
    expect(screen.queryByText(/ativas/i)).not.toBeInTheDocument();
  });
});

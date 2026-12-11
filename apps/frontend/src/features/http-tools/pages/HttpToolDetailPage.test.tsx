import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { signInAsRole } from '../../../test/authFakes';
import { listAgents } from '../../agents/api/agentsApi';
import {
  ApiError,
  activateHttpTool,
  deactivateHttpTool,
  getHttpTool,
  testSavedHttpToolToken,
} from '../api/httpToolsApi';
import { listHttpToolOperations } from '../api/httpToolOperationsApi';
import { BEARER_TOOL, OAUTH_TOOL, agentWith, operationWith, renderAt } from '../test/fixtures';
import type { HttpTool } from '../types/httpTool';
import { HttpToolDetailPage } from './HttpToolDetailPage';

vi.mock('../api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolsApi')>();
  return {
    ...actual,
    getHttpTool: vi.fn(),
    activateHttpTool: vi.fn(),
    deactivateHttpTool: vi.fn(),
    testSavedHttpToolToken: vi.fn(),
  };
});

vi.mock('../api/httpToolOperationsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolOperationsApi')>();
  return { ...actual, listHttpToolOperations: vi.fn() };
});

vi.mock('../../agents/api/agentsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../agents/api/agentsApi')>();
  return { ...actual, listAgents: vi.fn() };
});

vi.mock('@mantine/notifications', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@mantine/notifications')>();
  return { ...actual, notifications: { ...actual.notifications, show: vi.fn() } };
});

const AGENTS = [
  agentWith('a', 'Atendimento', [{ id: 'f2', operationIds: ['o1'] }]),
  agentWith('b', 'Vendas', [{ id: 'f2', operationIds: ['o1', 'o2'] }]),
];

function renderDetail(tool: HttpTool) {
  vi.mocked(getHttpTool).mockResolvedValue(tool);
  return renderAt(`/http-tools/${tool.id}`, '/http-tools/:id', <HttpToolDetailPage />);
}

const headerActions = () =>
  [...screen.getByRole('link', { name: 'Editar' }).parentElement!.querySelectorAll('a, button')].map(
    (element) => element.textContent,
  );

beforeEach(() => {
  vi.mocked(getHttpTool).mockReset();
  vi.mocked(activateHttpTool).mockReset();
  vi.mocked(deactivateHttpTool).mockReset();
  vi.mocked(testSavedHttpToolToken).mockReset();
  vi.mocked(listAgents).mockReset();
  vi.mocked(listAgents).mockResolvedValue(AGENTS);
  vi.mocked(listHttpToolOperations).mockReset();
  vi.mocked(listHttpToolOperations).mockResolvedValue([]);
});

describe('HttpToolDetailPage', () => {
  it('OAuth ativa: Editar, Testar conexão e Desativar, nesta ordem, e o quadro', async () => {
    renderDetail(OAUTH_TOOL);

    expect(await screen.findByRole('heading', { name: 'Estoque' })).toBeInTheDocument();
    expect(headerActions()).toEqual(['Editar', 'Testar conexão', 'Desativar']);
    expect(screen.getByTestId('operation-count-row')).toHaveTextContent('4');
    expect(screen.getByTestId('oauth-send-resource-row')).toHaveTextContent('Não enviado');
    expect(await screen.findByTestId('http-tool-agent-row-b')).toHaveTextContent(
      '2 endpoints vinculados',
    );
  });

  // GUARDA G103 (detalhe).
  it('sem OAuth, sem Testar conexão', async () => {
    renderDetail({ ...BEARER_TOOL, authType: 'CustomHeader', authHeaderName: 'X-Api-Key' });
    await screen.findByRole('heading', { name: 'Pedidos' });
    expect(headerActions()).toEqual(['Editar', 'Desativar']);
  });

  it('inativa: Ativar sem modal', async () => {
    vi.mocked(activateHttpTool).mockResolvedValue(BEARER_TOOL);
    const user = userEvent.setup();
    renderDetail({ ...BEARER_TOOL, isActive: false });

    await user.click(await screen.findByRole('button', { name: 'Ativar' }));
    await waitFor(() => expect(activateHttpTool).toHaveBeenCalledWith(BEARER_TOOL.id));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('o modal de desativação: o texto do dono, os agentes, cancelar e confirmar', async () => {
    vi.mocked(deactivateHttpTool).mockResolvedValue({ ...OAUTH_TOOL, isActive: false });
    const user = userEvent.setup();
    renderDetail(OAUTH_TOOL);
    await screen.findByTestId('http-tool-agent-row-a');

    await user.click(screen.getByRole('button', { name: 'Desativar' }));
    const dialog = await screen.findByRole('dialog', { name: 'Desativar ferramenta' });
    expect(within(dialog).getByTestId('deactivate-text')).toHaveTextContent(
      'As 4 funções desta ferramenta saem de todos os agentes na próxima execução. O cadastro e os vínculos continuam, e dá para ativar de novo.',
    );
    expect(within(dialog).getByTestId('deactivate-affected-agents')).toHaveTextContent(
      'Afeta 2 agentes: Atendimento, Vendas',
    );
    expect(deactivateHttpTool).not.toHaveBeenCalled();

    await user.click(within(dialog).getByRole('button', { name: 'Cancelar' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(deactivateHttpTool).not.toHaveBeenCalled();

    await user.click(screen.getByRole('button', { name: 'Desativar' }));
    const again = await screen.findByRole('dialog', { name: 'Desativar ferramenta' });
    await user.click(within(again).getByRole('button', { name: 'Desativar' }));
    await waitFor(() => expect(deactivateHttpTool).toHaveBeenCalledWith(OAUTH_TOOL.id));
  });

  // Convenção 13 (D4 da #340). GUARDA G109: reprova com um "Excluir" no detalhe.
  it('sem exclusão: nenhum texto da página nem do modal fala em excluir', async () => {
    const user = userEvent.setup();
    renderDetail(OAUTH_TOOL);
    await screen.findByTestId('http-tool-agent-row-a');
    expect(document.body.textContent?.toLowerCase()).not.toContain('exclu');

    await user.click(screen.getByRole('button', { name: 'Desativar' }));
    await screen.findByRole('dialog');
    expect(document.body.textContent?.toLowerCase()).not.toContain('exclu');
  });

  it('Testar conexão usa a configuração salva e mostra o resultado inline', async () => {
    vi.mocked(testSavedHttpToolToken).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    signInAsRole('operador');
    const user = userEvent.setup();
    renderDetail(OAUTH_TOOL);

    await user.click(await screen.findByRole('button', { name: 'Testar conexão' }));
    await waitFor(() => expect(testSavedHttpToolToken).toHaveBeenCalledWith(OAUTH_TOOL.id));
    expect(await screen.findByText('Token obtido')).toBeInTheDocument();
  });

  it('Leitor: nenhuma ação, e o quadro e os agentes aparecem', async () => {
    signInAsRole('leitor');
    renderDetail(OAUTH_TOOL);

    await screen.findByRole('heading', { name: 'Estoque' });
    for (const name of ['Editar', 'Testar conexão', 'Desativar', 'Ativar']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
      expect(screen.queryByRole('link', { name })).not.toBeInTheDocument();
    }
    expect(screen.getByTestId('operation-count-row')).toBeInTheDocument();
    expect(await screen.findByTestId('http-tool-agent-row-a')).toBeInTheDocument();
  });

  it('inexistente', async () => {
    vi.mocked(getHttpTool).mockRejectedValue(new ApiError(404, 'x'));
    renderAt('/http-tools/zz', '/http-tools/:id', <HttpToolDetailPage />);
    expect(await screen.findByText('Ferramenta não encontrada.')).toBeInTheDocument();
  });

  // change telas-da-operacao: a tabela de endpoints, para os três papéis.
  describe('endpoints', () => {
    const OPERATION = operationWith({ id: 'o1', httpToolId: 'f2' });

    it('Operador: a tabela com o link da função e "Novo endpoint"', async () => {
      signInAsRole('operador');
      vi.mocked(listHttpToolOperations).mockResolvedValue([OPERATION]);
      renderDetail(OAUTH_TOOL);

      expect(await screen.findByRole('link', { name: 'buscar_pedido' })).toHaveAttribute(
        'href',
        '/http-tools/f2/operations/o1/edit',
      );
      expect(screen.getByRole('link', { name: 'Novo endpoint' })).toBeInTheDocument();
      expect(listHttpToolOperations).toHaveBeenCalledWith('f2');
    });

    it('Admin: "Novo endpoint" e a mesma tabela', async () => {
      signInAsRole('admin');
      vi.mocked(listHttpToolOperations).mockResolvedValue([OPERATION]);
      renderDetail(OAUTH_TOOL);

      expect(await screen.findByRole('link', { name: 'buscar_pedido' })).toBeInTheDocument();
      expect(screen.getByRole('link', { name: 'Novo endpoint' })).toBeInTheDocument();
    });

    // GUARDA G126: reprova com "Novo endpoint" para o Leitor.
    it('Leitor: a linha aparece, a função é texto, e não há "Novo endpoint"', async () => {
      signInAsRole('leitor');
      vi.mocked(listHttpToolOperations).mockResolvedValue([OPERATION]);
      renderDetail(OAUTH_TOOL);

      expect(await screen.findByText('buscar_pedido')).toBeInTheDocument();
      expect(screen.queryByRole('link', { name: 'buscar_pedido' })).not.toBeInTheDocument();
      expect(screen.queryByText('Novo endpoint')).not.toBeInTheDocument();
    });

    it('a falha dos endpoints não impede o resto do detalhe', async () => {
      signInAsRole('operador');
      vi.mocked(listHttpToolOperations).mockRejectedValue(new ApiError(500, 'erro'));
      renderDetail(OAUTH_TOOL);

      expect(await screen.findByText('Não foi possível carregar os endpoints.')).toBeInTheDocument();
      expect(screen.getByTestId('operation-count-row')).toBeInTheDocument();
      expect(screen.getByTestId('http-tool-agents-card')).toBeInTheDocument();
    });

    it('com endpoints, nenhum texto do detalhe fala em excluir nem em OpenAPI', async () => {
      signInAsRole('admin');
      vi.mocked(listHttpToolOperations).mockResolvedValue([OPERATION]);
      renderDetail(OAUTH_TOOL);

      await screen.findByRole('link', { name: 'buscar_pedido' });
      expect(document.body.textContent?.toLowerCase()).not.toContain('exclu');
      expect(document.body.textContent?.toLowerCase()).not.toContain('openapi');
    });
  });
});

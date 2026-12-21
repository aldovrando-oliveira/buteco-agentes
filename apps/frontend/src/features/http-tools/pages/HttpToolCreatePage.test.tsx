import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError, createHttpTool, testUnsavedHttpToolToken } from '../api/httpToolsApi';
import { BEARER_TOOL, renderAt } from '../test/fixtures';
import { HttpToolCreatePage } from './HttpToolCreatePage';

vi.mock('../api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolsApi')>();
  return { ...actual, createHttpTool: vi.fn(), testUnsavedHttpToolToken: vi.fn() };
});

// Colar em vez de digitar (design.md da change frontend-casos-lentos, D2, L1): cada tecla renderiza o formulário
// inteiro, e com a CPU estrangulada o caso passava do prazo. O caso que afirma o comportamento tecla a tecla
// continua com `user.type`.
async function typeIn(
  user: ReturnType<typeof userEvent.setup>,
  element: HTMLElement,
  text: string,
) {
  await user.click(element);
  await user.paste(text);
}

const navigateMock = vi.fn();
vi.mock('react-router', async (importOriginal) => {
  const actual = await importOriginal<typeof import('react-router')>();
  return { ...actual, useNavigate: () => navigateMock };
});

vi.mock('@mantine/notifications', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@mantine/notifications')>();
  return { ...actual, notifications: { ...actual.notifications, show: vi.fn() } };
});

function renderCreate() {
  return renderAt('/http-tools/new', '/http-tools/new', <HttpToolCreatePage />);
}

async function fillBasics(user: ReturnType<typeof userEvent.setup>) {
  await typeIn(user, screen.getByLabelText(/^Nome/), 'Pedidos');
  await typeIn(user, screen.getByLabelText(/URL base/), 'https://pedidos.exemplo.test/api');
}

beforeEach(() => {
  vi.mocked(createHttpTool).mockReset();
  vi.mocked(testUnsavedHttpToolToken).mockReset();
  navigateMock.mockReset();
});

describe('HttpToolCreatePage', () => {
  it('as três seções, as ajudas do dono e os padrões dos limites', () => {
    renderCreate();

    for (const section of ['Identificação', 'Destino', 'Autenticação']) {
      expect(screen.getByText(section)).toBeInTheDocument();
    }
    expect(
      screen.getByText('Só para quem opera o painel: não vai para o modelo.'),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        'De 1 a 30 s. Enquanto a chamada espera, a conversa do contato fica parada.',
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        'De 1.000 a 20.000. Acima do limite, a resposta é cortada e o modelo é avisado.',
      ),
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/Timeout/)).toHaveValue('15');
    expect(screen.getByLabelText(/Limite da resposta/)).toHaveValue('8.000');
  });

  it('cadastra sem autenticação e vai ao detalhe', async () => {
    vi.mocked(createHttpTool).mockResolvedValue(BEARER_TOOL);
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user);

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    await waitFor(() =>
      expect(createHttpTool).toHaveBeenCalledWith({
        name: 'Pedidos',
        description: '',
        baseUrl: 'https://pedidos.exemplo.test/api',
        defaultTimeoutSeconds: 15,
        responseMaxCharacters: 8000,
        authType: 'None',
        credential: undefined,
      }),
    );
    await waitFor(() => expect(navigateMock).toHaveBeenCalledWith(`/http-tools/${BEARER_TOOL.id}`));
  });

  // GUARDA G103 (formulário): reprova com "Testar conexão" visível sem OAuth.
  it('sem OAuth, não há Testar conexão; com OAuth, as ações na ordem do dono', async () => {
    const user = userEvent.setup();
    renderCreate();

    expect(screen.queryByRole('button', { name: 'Testar conexão' })).not.toBeInTheDocument();
    await user.click(screen.getByRole('radio', { name: /OAuth \(client credentials\)/ }));

    const actions = within(screen.getByRole('button', { name: 'Cadastrar' }).parentElement!)
      .getAllByRole('button')
      .map((button) => button.textContent);
    expect(actions).toEqual(['Cadastrar', 'Cancelar', 'Testar conexão']);
  });

  it('OAuth: o resource vai desligado por padrão', async () => {
    vi.mocked(createHttpTool).mockResolvedValue(BEARER_TOOL);
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user);
    await user.click(screen.getByRole('radio', { name: /OAuth \(client credentials\)/ }));
    await typeIn(user, screen.getByLabelText(/URL de token/), 'https://auth.exemplo.test/token');
    await typeIn(user, screen.getByLabelText(/Client ID/), 'cliente-1');
    await typeIn(user, screen.getByLabelText(/Client secret/), 'secreto');

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    await waitFor(() =>
      expect(createHttpTool).toHaveBeenCalledWith(
        expect.objectContaining({
          authType: 'OAuthClientCredentials',
          oauthSendResource: false,
          credential: 'secreto',
        }),
      ),
    );
  });

  it('o teste de token do cadastro leva os valores do formulário', async () => {
    vi.mocked(testUnsavedHttpToolToken).mockResolvedValue({
      success: false,
      failureReason: 'OAuthClientRejected',
      message:
        'O servidor de autorização auth.exemplo.test recusou o cliente (401, invalid_client).',
    });
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user);
    await user.click(screen.getByRole('radio', { name: /OAuth \(client credentials\)/ }));
    await typeIn(user, screen.getByLabelText(/URL de token/), 'https://auth.exemplo.test/token');
    await typeIn(user, screen.getByLabelText(/Client ID/), 'cliente-1');
    await typeIn(user, screen.getByLabelText(/Client secret/), 'secreto');

    await user.click(screen.getByRole('button', { name: 'Testar conexão' }));

    await waitFor(() =>
      expect(testUnsavedHttpToolToken).toHaveBeenCalledWith({
        baseUrl: 'https://pedidos.exemplo.test/api',
        authType: 'OAuthClientCredentials',
        credential: 'secreto',
        oauthTokenUrl: 'https://auth.exemplo.test/token',
        oauthClientId: 'cliente-1',
        oauthClientAuthMethod: 'ClientSecretBasic',
        oauthSendResource: false,
      }),
    );
    expect(await screen.findByText('Falha ao obter o token')).toBeInTheDocument();
    expect(screen.getByText(/Cliente recusado/)).toBeInTheDocument();

    // Mudar um campo da autenticação apaga o resultado.
    await typeIn(user, screen.getByLabelText(/Escopo/), 'x');
    expect(screen.queryByText('Falha ao obter o token')).not.toBeInTheDocument();
  });

  it('testar sem os obrigatórios é barrado antes da requisição', async () => {
    const user = userEvent.setup();
    renderCreate();
    await user.click(screen.getByRole('radio', { name: /OAuth \(client credentials\)/ }));

    await user.click(screen.getByRole('button', { name: 'Testar conexão' }));

    expect(
      screen.getByText(
        'Corrija os campos destacados antes de testar. Nenhuma requisição foi feita.',
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Informe a URL de token do servidor de autorização.'),
    ).toBeInTheDocument();
    expect(testUnsavedHttpToolToken).not.toHaveBeenCalled();
  });

  it('o 400 da API vai ao campo', async () => {
    vi.mocked(createHttpTool).mockRejectedValue(
      new ApiError(400, 'x', {
        errors: { defaultTimeoutSeconds: ['O timeout precisa estar entre 1 e 30 segundos.'] },
      }),
    );
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user);
    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    expect(
      await screen.findByText('O timeout precisa estar entre 1 e 30 segundos.'),
    ).toBeInTheDocument();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('Cancelar volta à lista sem requisição', async () => {
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user);
    await user.click(screen.getByRole('button', { name: 'Cancelar' }));

    expect(navigateMock).toHaveBeenCalledWith('/http-tools');
    expect(createHttpTool).not.toHaveBeenCalled();
  });
});

import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { signInAsRole } from '../../../test/authFakes';
import {
  ApiError,
  getHttpTool,
  testSavedHttpToolToken,
  testUnsavedHttpToolToken,
  updateHttpTool,
} from '../api/httpToolsApi';
import { listHttpToolOperations } from '../api/httpToolOperationsApi';
import { BEARER_TOOL, OAUTH_TOOL, operationWith, param, renderAt } from '../test/fixtures';
import type { HttpTool } from '../types/httpTool';
import type { HttpToolOperation } from '../types/httpToolOperation';
import { HttpToolEditPage } from './HttpToolEditPage';

vi.mock('../api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolsApi')>();
  return {
    ...actual,
    getHttpTool: vi.fn(),
    updateHttpTool: vi.fn(),
    testSavedHttpToolToken: vi.fn(),
    testUnsavedHttpToolToken: vi.fn(),
  };
});

vi.mock('../api/httpToolOperationsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolOperationsApi')>();
  return { ...actual, listHttpToolOperations: vi.fn() };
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

const op = (id: string, secrets: boolean[]): HttpToolOperation =>
  operationWith({
    id,
    parameters: secrets.map((secret, index) =>
      param(`p${index}`, secret ? { source: 'Fixed', required: true, secret } : {}),
    ),
  });

function renderEdit(tool: HttpTool) {
  vi.mocked(getHttpTool).mockResolvedValue(tool);
  return renderAt(`/http-tools/${tool.id}/edit`, '/http-tools/:id/edit', <HttpToolEditPage />);
}

const NEW_BASE_URL = 'https://novo.exemplo.test/api';

beforeEach(() => {
  vi.mocked(getHttpTool).mockReset();
  vi.mocked(updateHttpTool).mockReset();
  vi.mocked(listHttpToolOperations).mockReset();
  vi.mocked(testSavedHttpToolToken).mockReset();
  vi.mocked(testUnsavedHttpToolToken).mockReset();
  navigateMock.mockReset();
});

describe('HttpToolEditPage, Operador', () => {
  beforeEach(() => signInAsRole('operador'));

  // GUARDA G97: reprova com a URL base editável para o Operador.
  it('o destino travado, com as notas, e o client id editável', async () => {
    renderEdit(OAUTH_TOOL);

    const baseUrl = await screen.findByLabelText(/URL base/);
    expect(baseUrl).toBeDisabled();
    expect(baseUrl).toHaveValue(OAUTH_TOOL.baseUrl);
    expect(
      screen.getByText(
        'Só o Admin altera a URL base: ela decide para onde vão as chamadas e a credencial.',
      ),
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/URL de token/)).toBeDisabled();
    expect(screen.getByText('Só o Admin altera a URL de token.')).toBeInTheDocument();
    expect(screen.getByLabelText(/Client ID/)).not.toBeDisabled();
    expect(screen.getByLabelText(/Escopo/)).not.toBeDisabled();
  });

  // GUARDA G96: reprova com o cartão OAuth habilitado para o Operador numa Ferramenta Bearer.
  it('numa Ferramenta Bearer, o cartão OAuth desabilitado com a nota', async () => {
    renderEdit(BEARER_TOOL);

    expect(
      await screen.findByRole('radio', { name: /OAuth \(client credentials\)/ }),
    ).toBeDisabled();
    expect(screen.getByRole('radio', { name: /Token em header customizado/ })).not.toBeDisabled();
    expect(
      screen.getByText('Entrar no OAuth acrescenta um destino: só o Admin.'),
    ).toBeInTheDocument();
  });

  it('sai do OAuth: a credencial nova é obrigatória, e o envio não leva campo OAuth', async () => {
    vi.mocked(updateHttpTool).mockResolvedValue({ ...OAUTH_TOOL, authType: 'BearerToken' });
    const user = userEvent.setup();
    renderEdit(OAUTH_TOOL);

    await user.click(await screen.findByRole('radio', { name: /Bearer Token/ }));
    expect(screen.getByTestId('type-change-warning')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Salvar' }));
    expect(
      await screen.findByText('Informe a credencial nova para o tipo Bearer Token.'),
    ).toBeInTheDocument();
    expect(updateHttpTool).not.toHaveBeenCalled();

    await typeIn(user, screen.getByLabelText(/Credencial/), 'token-novo');
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() =>
      expect(updateHttpTool).toHaveBeenCalledWith(OAUTH_TOOL.id, {
        name: OAUTH_TOOL.name,
        description: OAUTH_TOOL.description,
        baseUrl: OAUTH_TOOL.baseUrl,
        defaultTimeoutSeconds: 15,
        responseMaxCharacters: 8000,
        authType: 'BearerToken',
        credential: 'token-novo',
      }),
    );
  });

  it('muda o client id: o aviso do Operador e o secret obrigatório', async () => {
    const user = userEvent.setup();
    renderEdit(OAUTH_TOOL);

    const clientId = await screen.findByLabelText(/Client ID/);
    await user.clear(clientId);
    await typeIn(user, clientId, 'cliente-2');

    expect(screen.getByTestId('url-change-warning')).toHaveTextContent(
      'Mudou o client id. Informe o client secret de novo: o secret salvo não é reaproveitado com outra URL base, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.',
    );
    await user.click(screen.getByRole('button', { name: 'Salvar' }));
    expect(
      await screen.findByText('Informe o client secret de novo para salvar esta alteração.'),
    ).toBeInTheDocument();
    expect(updateHttpTool).not.toHaveBeenCalled();
  });

  // GUARDA G99: reprova com o aviso dos segredos para o Operador.
  it('não vê o aviso dos segredos, e não consulta as operações', async () => {
    renderEdit(BEARER_TOOL);
    await screen.findByLabelText(/URL base/);

    expect(screen.queryByTestId('secret-operations-warning')).not.toBeInTheDocument();
    expect(listHttpToolOperations).not.toHaveBeenCalled();
  });

  it('testa sempre a configuração salva, com a nota do dono', async () => {
    vi.mocked(testSavedHttpToolToken).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderEdit(OAUTH_TOOL);

    await typeIn(user, await screen.findByLabelText(/Client secret/), 'secret-digitado');
    expect(
      screen.getByText(
        'O teste usa a configuração salva. Salve as alterações para testar com elas.',
      ),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Testar conexão' }));

    await waitFor(() => expect(testSavedHttpToolToken).toHaveBeenCalledWith(OAUTH_TOOL.id));
    expect(testUnsavedHttpToolToken).not.toHaveBeenCalled();
    expect(await screen.findByText('Token obtido')).toBeInTheDocument();
  });
});

describe('HttpToolEditPage, Admin', () => {
  beforeEach(() => signInAsRole('admin'));

  async function changeBaseUrl(value: string) {
    const user = userEvent.setup();
    const baseUrl = await screen.findByLabelText(/URL base/);
    await user.clear(baseUrl);
    await typeIn(user, baseUrl, value);
    return user;
  }

  // Os quatro casos da #347 (o Operador está no describe acima).
  it('URL trocada com operações com segredo: o aviso com N', async () => {
    vi.mocked(listHttpToolOperations).mockResolvedValue([
      op('o1', [true]),
      op('o2', [false, true]),
      op('o3', [false]),
    ]);
    renderEdit(BEARER_TOOL);
    await changeBaseUrl(NEW_BASE_URL);

    expect(await screen.findByTestId('secret-operations-warning')).toHaveTextContent(
      '2 operações têm valor fixo secreto e continuarão enviando o segredo ao novo destino, junto com a credencial. Se o novo destino é outro serviço, edite essas operações antes de salvar.',
    );
  });

  it('URL trocada sem segredo: sem aviso', async () => {
    vi.mocked(listHttpToolOperations).mockResolvedValue([op('o1', [false])]);
    renderEdit(BEARER_TOOL);
    await changeBaseUrl(NEW_BASE_URL);
    await waitFor(() => expect(listHttpToolOperations).toHaveBeenCalled());

    expect(screen.queryByTestId('secret-operations-warning')).not.toBeInTheDocument();
  });

  // GUARDA G98: reprova com o aviso sem comparar com a URL salva.
  it('URL igual com segredo, inclusive com espaço no fim: sem aviso', async () => {
    vi.mocked(listHttpToolOperations).mockResolvedValue([op('o1', [true])]);
    renderEdit(BEARER_TOOL);
    const user = userEvent.setup();
    await typeIn(user, await screen.findByLabelText(/URL base/), ' ');
    await waitFor(() => expect(listHttpToolOperations).toHaveBeenCalled());

    expect(screen.queryByTestId('secret-operations-warning')).not.toBeInTheDocument();
  });

  // GUARDA G101: reprova com o aviso omitido quando as operações falham.
  it('operações indisponíveis: o aviso neutro, sem afirmar zero', async () => {
    vi.mocked(listHttpToolOperations).mockRejectedValue(new ApiError(500, 'erro'));
    renderEdit(BEARER_TOOL);
    await changeBaseUrl(NEW_BASE_URL);

    expect(await screen.findByTestId('secret-operations-warning')).toHaveTextContent(
      'Não foi possível conferir se alguma operação tem valor fixo secreto. Se tiver, ela continuará enviando o segredo ao novo destino.',
    );
  });

  it('troca a URL base mantendo a credencial: o aviso do Admin e o PUT sem credencial', async () => {
    vi.mocked(listHttpToolOperations).mockResolvedValue([]);
    vi.mocked(updateHttpTool).mockResolvedValue({ ...BEARER_TOOL, baseUrl: NEW_BASE_URL });
    renderEdit(BEARER_TOOL);
    const user = await changeBaseUrl(NEW_BASE_URL);

    expect(screen.getByTestId('url-change-kept-warning')).toHaveTextContent(
      'Mudou a URL base. Ao salvar, a credencial salva passa a ser usada na URL nova. Para usar outra credencial, informe-a abaixo.',
    );
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() =>
      expect(updateHttpTool).toHaveBeenCalledWith(
        BEARER_TOOL.id,
        expect.objectContaining({ baseUrl: NEW_BASE_URL, credential: undefined }),
      ),
    );
  });

  it('403 da API com title: o aviso da ação, sem navegar', async () => {
    vi.mocked(listHttpToolOperations).mockResolvedValue([]);
    vi.mocked(updateHttpTool).mockRejectedValue(
      new ApiError(403, 'x', {
        title: 'Só o Admin altera a URL base e a URL de token de uma Ferramenta.',
      }),
    );
    renderEdit(BEARER_TOOL);
    const user = await changeBaseUrl(NEW_BASE_URL);
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByTestId('http-tool-action-denied')).toHaveTextContent(
      'Só o Admin altera a URL base e a URL de token de uma Ferramenta.',
    );
    expect(navigateMock).not.toHaveBeenCalled();
    // O alerta também é rotulado pelo título, que cita a URL base: a busca fica no campo.
    expect(screen.getByRole('textbox', { name: /URL base/ })).toHaveValue(NEW_BASE_URL);
  });

  it('com a URL de token mudada e o secret em branco, o teste fica desabilitado com a nota do Admin', async () => {
    vi.mocked(listHttpToolOperations).mockResolvedValue([]);
    const user = userEvent.setup();
    renderEdit(OAUTH_TOOL);
    const tokenUrl = await screen.findByLabelText(/URL de token/);
    await user.clear(tokenUrl);
    await typeIn(user, tokenUrl, 'https://auth2.exemplo.test/token');

    expect(screen.getByRole('button', { name: 'Testar conexão' })).toBeDisabled();
    expect(
      screen.getByText(
        'Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret.',
      ),
    ).toBeInTheDocument();
  });

  it('o botão diz só a ação', async () => {
    vi.mocked(listHttpToolOperations).mockResolvedValue([]);
    renderEdit(BEARER_TOOL);
    await screen.findByLabelText(/URL base/);

    expect(screen.getByRole('button', { name: 'Salvar' })).toBeInTheDocument();
    for (const button of screen.getAllByRole('button')) {
      expect(button.textContent?.toLowerCase()).not.toContain('ferramenta');
    }
  });
});

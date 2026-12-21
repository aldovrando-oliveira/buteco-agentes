import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { MemoryRouter, Route, Routes } from 'react-router';
import { notifications } from '@mantine/notifications';
import { theme } from '../../../theme';
import { McpServerEditPage } from './McpServerEditPage';
import { ApiError, getMcpServer, updateMcpServer } from '../api/mcpServersApi';
import type { McpServer } from '../types/mcpServer';
import { signInAsRole } from '../../../test/authFakes';

vi.mock('../api/mcpServersApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/mcpServersApi')>();
  return { ...actual, getMcpServer: vi.fn(), updateMcpServer: vi.fn() };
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

const mcpServer: McpServer = {
  id: 'dddddddd-dddd-dddd-dddd-dddddddddddd',
  name: 'Zendesk MCP',
  description: 'Servidor MCP do Zendesk',
  url: 'https://mcp.zendesk.example/sse',
  authType: 'BearerToken',
  authHeaderName: null,
  isActive: true,
  createdAt: '2026-08-01T00:00:00Z',
  updatedAt: '2026-08-01T00:00:00Z',
};

// A mensagem pertence ao campo quando o campo aponta para ela em
// `aria-describedby`, e o campo se declara inválido em `aria-invalid`. O
// PasswordInput do Mantine não põe `aria-invalid` sozinho (PasswordInput.mjs:159 e
// :165 na 9.4.2); o campo da credencial é o PasswordField, que passa o atributo
// (#170), e este helper o afirma nos dois campos.
function expectErrorOnField(field: HTMLElement, message: string) {
  const errorElement = screen.getByText(message);
  // Sem id, o `toContain('')` abaixo passaria sempre.
  expect(errorElement.id).not.toBe('');
  expect((field.getAttribute('aria-describedby') ?? '').split(' ')).toContain(errorElement.id);
  expect(field).toHaveAttribute('aria-invalid', 'true');
}

function renderPage(id: string) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <MantineProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <MemoryRouter initialEntries={[`/mcp-servers/${id}/edit`]}>
          <Routes>
            <Route path="/mcp-servers/:id/edit" element={<McpServerEditPage />} />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>
    </MantineProvider>,
  );
}

describe('McpServerEditPage', () => {
  beforeEach(() => {
    vi.mocked(getMcpServer).mockReset();
    vi.mocked(updateMcpServer).mockReset();
    navigateMock.mockReset();
    vi.mocked(notifications.show).mockReset();
  });

  it('exibe o formulário pré-preenchido, sem preencher a credencial, e mantém a credencial atual quando o campo fica em branco', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    const updated = { ...mcpServer, name: 'Zendesk MCP (renomeado)' };
    vi.mocked(updateMcpServer).mockResolvedValue(updated);
    const user = userEvent.setup();

    renderPage(mcpServer.id);

    expect(await screen.findByLabelText(/nome/i)).toHaveValue(mcpServer.name);
    expect(screen.getByLabelText(/url/i)).toHaveValue(mcpServer.url);
    expect(screen.getByLabelText(/credencial/i)).toHaveValue('');

    await user.clear(screen.getByLabelText(/nome/i));
    await typeIn(user, screen.getByLabelText(/nome/i), updated.name);
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await waitFor(() =>
      expect(updateMcpServer).toHaveBeenCalledWith(mcpServer.id, {
        name: updated.name,
        description: mcpServer.description,
        url: mcpServer.url,
        authType: mcpServer.authType,
        credential: undefined,
      }),
    );
    await waitFor(() => expect(navigateMock).toHaveBeenCalledWith(`/mcp-servers/${mcpServer.id}`));
    expect(notifications.show).toHaveBeenCalledWith(expect.objectContaining({ color: 'green' }));
  });

  it('em edição trocando a credencial, envia a nova credencial informada', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    vi.mocked(updateMcpServer).mockResolvedValue(mcpServer);
    const user = userEvent.setup();

    renderPage(mcpServer.id);

    await screen.findByLabelText(/nome/i);
    await typeIn(user, screen.getByLabelText(/credencial/i), 'novo-token');
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await waitFor(() =>
      expect(updateMcpServer).toHaveBeenCalledWith(mcpServer.id, {
        name: mcpServer.name,
        description: mcpServer.description,
        url: mcpServer.url,
        authType: mcpServer.authType,
        credential: 'novo-token',
      }),
    );
  });

  it('trocar o tipo de autenticação para None oculta o campo de credencial e não o envia', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    vi.mocked(updateMcpServer).mockResolvedValue({ ...mcpServer, authType: 'None' });
    const user = userEvent.setup();

    renderPage(mcpServer.id);

    await screen.findByLabelText(/nome/i);
    await user.click(screen.getByRole('radio', { name: /^Nenhuma/ }));

    expect(screen.queryByLabelText(/credencial/i)).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await waitFor(() =>
      expect(updateMcpServer).toHaveBeenCalledWith(mcpServer.id, {
        name: mcpServer.name,
        description: mcpServer.description,
        url: mcpServer.url,
        authType: 'None',
        credential: undefined,
      }),
    );
  });

  // Reescrito (design.md, D5, "Corrigido na implementação", decisão do dono em
  // 18/10/2026). Antes: a troca de None para Bearer Token com a credencial em
  // branco saía no PUT e o 400 da API aparecia no campo. Agora a credencial nova
  // é obrigatória no cliente, e o PUT não sai.
  it('trocar None por Bearer Token com a credencial em branco é barrado no cliente, sem PUT e sem navegar', async () => {
    vi.mocked(getMcpServer).mockResolvedValue({ ...mcpServer, authType: 'None' });
    const user = userEvent.setup();

    renderPage(mcpServer.id);

    await screen.findByLabelText(/nome/i);
    await user.click(screen.getByRole('radio', { name: /^Bearer Token/ }));
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    expect(
      await screen.findByText('Informe a credencial nova para o tipo Bearer Token.'),
    ).toBeInTheDocument();
    expect(updateMcpServer).not.toHaveBeenCalled();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('em erro 400, aplica os erros nos campos certos do formulário e não navega', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    vi.mocked(updateMcpServer).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: { name: ['O nome do servidor MCP é obrigatório.'] },
      }),
    );
    const user = userEvent.setup();

    renderPage(mcpServer.id);

    await screen.findByLabelText(/nome/i);
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    expect(await screen.findByText('O nome do servidor MCP é obrigatório.')).toBeInTheDocument();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('em falha de rede/servidor, notifica erro genérico, não navega e preserva os dados editados', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    vi.mocked(updateMcpServer).mockRejectedValue(new Error('network down'));
    const user = userEvent.setup();

    renderPage(mcpServer.id);

    await screen.findByLabelText(/nome/i);
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await waitFor(() =>
      expect(notifications.show).toHaveBeenCalledWith(expect.objectContaining({ color: 'red' })),
    );
    expect(navigateMock).not.toHaveBeenCalled();
    expect(screen.getByLabelText(/nome/i)).toHaveValue(mcpServer.name);
  });

  it('ao clicar em "Cancelar", navega para o detalhe do servidor em edição sem enviar requisição', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    const user = userEvent.setup();

    renderPage(mcpServer.id);

    await screen.findByLabelText(/nome/i);
    await user.click(screen.getByRole('button', { name: /cancelar/i }));

    expect(navigateMock).toHaveBeenCalledWith(`/mcp-servers/${mcpServer.id}`);
    expect(updateMcpServer).not.toHaveBeenCalled();
  });

  it('volta para o registro que está sendo editado, e não para a listagem', async () => {
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);

    renderPage(mcpServer.id);

    // De "editar X" quer-se voltar para X, que é de onde se veio — não para a
    // lista inteira.
    expect(await screen.findByRole('link', { name: 'Voltar ao servidor' })).toHaveAttribute(
      'href',
      `/mcp-servers/${mcpServer.id}`,
    );
  });

  describe('token em header customizado', () => {
    const customHeaderServer: McpServer = {
      ...mcpServer,
      authType: 'CustomHeader',
      authHeaderName: 'X-API-TOKEN',
    };

    it('pré-preenche o nome do header e deixa o token vazio', async () => {
      vi.mocked(getMcpServer).mockResolvedValue(customHeaderServer);

      renderPage(customHeaderServer.id);

      expect(await screen.findByLabelText(/nome do header/i)).toHaveValue('X-API-TOKEN');
      expect(screen.getByRole('radio', { name: /^Token em header customizado/ })).toHaveAttribute(
        'aria-checked',
        'true',
      );
      expect(screen.getByLabelText(/^token/i)).toHaveValue('');
      expect(
        screen.getByText('Deixe em branco para manter a credencial atual.'),
      ).toBeInTheDocument();
    });

    it('editar só o nome do header envia o nome novo, sem credencial', async () => {
      vi.mocked(getMcpServer).mockResolvedValue(customHeaderServer);
      vi.mocked(updateMcpServer).mockResolvedValue({
        ...customHeaderServer,
        authHeaderName: 'X-API-KEY',
      });
      const user = userEvent.setup();

      renderPage(customHeaderServer.id);

      const headerInput = await screen.findByLabelText(/nome do header/i);
      await user.clear(headerInput);
      await typeIn(user, headerInput, 'X-API-KEY');
      await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

      await waitFor(() =>
        expect(updateMcpServer).toHaveBeenCalledWith(customHeaderServer.id, {
          name: customHeaderServer.name,
          description: customHeaderServer.description,
          url: customHeaderServer.url,
          authType: 'CustomHeader',
          authHeaderName: 'X-API-KEY',
          credential: undefined,
        }),
      );
      expect(screen.queryByTestId('type-change-warning')).not.toBeInTheDocument();
    });

    // Caminho real da página: PUT rejeitado → fieldErrorsFrom → campo. Token com
    // espaço no início passa pela obrigatoriedade do cliente; o formato é da API
    // (McpAuthHeaderRules.ValidateTokenValue).
    it('400 da API em credential aparece no campo "Token" e não navega', async () => {
      vi.mocked(getMcpServer).mockResolvedValue(customHeaderServer);
      vi.mocked(updateMcpServer).mockRejectedValue(
        new ApiError(400, 'Validação falhou', {
          title: 'Validação falhou',
          status: 400,
          errors: { credential: ['A credencial não pode começar nem terminar com espaço.'] },
        }),
      );
      const user = userEvent.setup();

      renderPage(customHeaderServer.id);

      await typeIn(user, await screen.findByLabelText(/^token/i), ' segredo-123');
      await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

      await waitFor(() =>
        expect(updateMcpServer).toHaveBeenCalledWith(
          customHeaderServer.id,
          expect.objectContaining({ credential: ' segredo-123' }),
        ),
      );
      await screen.findByText('A credencial não pode começar nem terminar com espaço.');
      expectErrorOnField(
        screen.getByLabelText(/^token/i),
        'A credencial não pode começar nem terminar com espaço.',
      );
      expect(navigateMock).not.toHaveBeenCalled();
    });

    // #167 (change mcp-credencial-valor-validado, D5): o BearerToken passa pela mesma regra de
    // valor do CustomHeader, e o 400 chega ao campo da credencial pelo mesmo fieldErrorsFrom.
    it('400 da API em credential de um servidor BearerToken aparece no campo "Credencial" e não navega', async () => {
      vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
      vi.mocked(updateMcpServer).mockRejectedValue(
        new ApiError(400, 'Validação falhou', {
          title: 'Validação falhou',
          status: 400,
          errors: { credential: ['A credencial não pode começar nem terminar com espaço.'] },
        }),
      );
      const user = userEvent.setup();

      renderPage(mcpServer.id);

      await typeIn(user, await screen.findByLabelText(/^credencial/i), ' segredo-bearer');
      await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

      await waitFor(() =>
        expect(updateMcpServer).toHaveBeenCalledWith(
          mcpServer.id,
          expect.objectContaining({ authType: 'BearerToken', credential: ' segredo-bearer' }),
        ),
      );
      await screen.findByText('A credencial não pode começar nem terminar com espaço.');
      expectErrorOnField(
        screen.getByLabelText(/^credencial/i),
        'A credencial não pode começar nem terminar com espaço.',
      );
      expect(navigateMock).not.toHaveBeenCalled();
    });

    // O fluxo do quadro "Erros" do protótipo: nome que a API recusa, token
    // preenchido, o PUT sai e o 400 volta para o campo do nome.
    it('400 da API em authHeaderName aparece no campo "Nome do header" e não navega', async () => {
      vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
      vi.mocked(updateMcpServer).mockRejectedValue(
        new ApiError(400, 'Validação falhou', {
          title: 'Validação falhou',
          status: 400,
          errors: {
            authHeaderName: [
              'O header Content-Type não pode ser usado em uma requisição (é um header de conteúdo ou de controle do .NET).',
            ],
          },
        }),
      );
      const user = userEvent.setup();

      renderPage(mcpServer.id);

      await screen.findByLabelText(/nome/i);
      await user.click(screen.getByRole('radio', { name: /^Token em header customizado/ }));
      await typeIn(user, screen.getByLabelText(/nome do header/i), 'Content-Type');
      await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
      await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

      await waitFor(() =>
        expect(updateMcpServer).toHaveBeenCalledWith(
          mcpServer.id,
          expect.objectContaining({ authType: 'CustomHeader', authHeaderName: 'Content-Type' }),
        ),
      );
      await screen.findByText(
        'O header Content-Type não pode ser usado em uma requisição (é um header de conteúdo ou de controle do .NET).',
      );
      expectErrorOnField(
        screen.getByLabelText(/nome do header/i),
        'O header Content-Type não pode ser usado em uma requisição (é um header de conteúdo ou de controle do .NET).',
      );
      expect(navigateMock).not.toHaveBeenCalled();
    });
  });
});

// Change mcp-url-credencial-por-papel (D4 e D5): a página passa ao formulário o que o papel
// da sessão permite. A decisão é da API, pelo papel gravado; um 400 dela vai ao campo.
describe('McpServerEditPage — troca da Url por papel', () => {
  const OTHER_URL = 'https://outro.zendesk.example/sse';
  const API_URL_CHANGED =
    'A Url do servidor MCP mudou. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url.';

  beforeEach(() => {
    vi.mocked(getMcpServer).mockReset();
    vi.mocked(updateMcpServer).mockReset();
    navigateMock.mockReset();
  });

  async function changeUrl(user: ReturnType<typeof userEvent.setup>) {
    const input = await screen.findByLabelText(/url/i);
    await user.clear(input);
    await typeIn(user, input, OTHER_URL);
  }

  it('Admin troca a Url com a credencial em branco: o PUT sai sem credencial e a página vai ao detalhe', async () => {
    signInAsRole('admin');
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    vi.mocked(updateMcpServer).mockResolvedValue({ ...mcpServer, url: OTHER_URL });
    const user = userEvent.setup();

    renderPage(mcpServer.id);
    await changeUrl(user);
    expect(screen.getByTestId('url-change-kept-warning')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await waitFor(() =>
      expect(updateMcpServer).toHaveBeenCalledWith(
        mcpServer.id,
        expect.objectContaining({ url: OTHER_URL, credential: undefined }),
      ),
    );
    await waitFor(() => expect(navigateMock).toHaveBeenCalledWith(`/mcp-servers/${mcpServer.id}`));
  });

  it('quando a API recusa a troca de quem a tela tratou como Admin, a mensagem vai ao campo de credencial', async () => {
    signInAsRole('admin');
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    vi.mocked(updateMcpServer).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: { credential: [API_URL_CHANGED] },
      }),
    );
    const user = userEvent.setup();

    renderPage(mcpServer.id);
    await changeUrl(user);
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await screen.findByText(API_URL_CHANGED);
    expectErrorOnField(screen.getByLabelText(/credencial/i), API_URL_CHANGED);
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('Operador troca a Url com a credencial em branco: aviso do Operador e nenhum PUT', async () => {
    signInAsRole('operador');
    vi.mocked(getMcpServer).mockResolvedValue(mcpServer);
    const user = userEvent.setup();

    renderPage(mcpServer.id);
    await changeUrl(user);

    expect(screen.getByTestId('url-change-warning')).toHaveTextContent(
      'Sem a credencial, um Admin pode fazer esta troca mantendo a salva.',
    );
    expect(screen.queryByTestId('url-change-kept-warning')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));
    expect(updateMcpServer).not.toHaveBeenCalled();
  });
});

// Tipo OAuth client credentials, com o papel pelo mecanismo real da sessão (signInAsRole), Admin
// e Operador nos dois sentidos (change telas-mcp-oauth-client-credentials, 6.5 e G15).
describe('McpServerEditPage — OAuth client credentials por papel', () => {
  const oauthServer: McpServer = {
    ...mcpServer,
    url: 'https://mcp.exemplo.com/mcp',
    authType: 'OAuthClientCredentials',
    oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
    oauthClientId: 'buteco-agentes',
    oauthScope: 'mcp:tools',
    oauthClientAuthMethod: 'ClientSecretBasic',
    oauthAudience: null,
    oauthSendResource: true,
  };
  const OTHER_TOKEN_URL = 'https://auth2.exemplo.com/oauth/token';
  const API_SECRET_KEPT_ELSEWHERE =
    'Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente.';

  beforeEach(() => {
    vi.mocked(getMcpServer).mockReset();
    vi.mocked(updateMcpServer).mockReset();
    navigateMock.mockReset();
  });

  async function changeTokenUrl(user: ReturnType<typeof userEvent.setup>) {
    const input = await screen.findByLabelText(/URL de token/);
    await user.clear(input);
    await typeIn(user, input, OTHER_TOKEN_URL);
  }

  it('pré-preenche a configuração OAuth salva', async () => {
    signInAsRole('operador');
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);

    renderPage(oauthServer.id);

    expect(await screen.findByLabelText(/URL de token/)).toHaveValue(oauthServer.oauthTokenUrl);
    expect(screen.getByLabelText(/Client ID/)).toHaveValue('buteco-agentes');
    expect(screen.getByLabelText(/Escopo/)).toHaveValue('mcp:tools');
    expect(screen.getByLabelText(/Audiência/)).toHaveValue('');
  });

  it.each([['admin'], ['operador']] as const)(
    '%s sem mudar Url, URL de token nem client id: nenhum aviso, e o PUT sai sem credential',
    async (papel) => {
      signInAsRole(papel);
      vi.mocked(getMcpServer).mockResolvedValue(oauthServer);
      vi.mocked(updateMcpServer).mockResolvedValue(oauthServer);
      const user = userEvent.setup();

      renderPage(oauthServer.id);
      await screen.findByLabelText(/URL de token/);
      expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
      expect(screen.queryByTestId('url-change-kept-warning')).not.toBeInTheDocument();
      await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

      await waitFor(() =>
        expect(updateMcpServer).toHaveBeenCalledWith(
          oauthServer.id,
          expect.objectContaining({
            authType: 'OAuthClientCredentials',
            oauthTokenUrl: oauthServer.oauthTokenUrl,
            credential: undefined,
          }),
        ),
      );
    },
  );

  it('Admin muda a URL de token com o secret em branco: o PUT sai sem credential', async () => {
    signInAsRole('admin');
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);
    vi.mocked(updateMcpServer).mockResolvedValue({
      ...oauthServer,
      oauthTokenUrl: OTHER_TOKEN_URL,
    });
    const user = userEvent.setup();

    renderPage(oauthServer.id);
    await changeTokenUrl(user);
    expect(screen.getByTestId('url-change-kept-warning')).toHaveTextContent(
      'Mudou a URL de token.',
    );
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await waitFor(() =>
      expect(updateMcpServer).toHaveBeenCalledWith(
        oauthServer.id,
        expect.objectContaining({ oauthTokenUrl: OTHER_TOKEN_URL, credential: undefined }),
      ),
    );
    await waitFor(() =>
      expect(navigateMock).toHaveBeenCalledWith(`/mcp-servers/${oauthServer.id}`),
    );
  });

  it('Operador muda a URL de token com o secret em branco: aviso do Operador e nenhum PUT', async () => {
    signInAsRole('operador');
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);
    const user = userEvent.setup();

    renderPage(oauthServer.id);
    await changeTokenUrl(user);
    expect(screen.getByTestId('url-change-warning')).toHaveTextContent(
      'Sem o secret, um Admin pode fazer esta troca mantendo o salvo.',
    );
    expect(screen.queryByTestId('url-change-kept-warning')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    expect(updateMcpServer).not.toHaveBeenCalled();
    expect(
      screen.getByText('Informe o client secret de novo para salvar esta alteração.'),
    ).toBeInTheDocument();
  });

  it('Operador muda a URL de token e informa o secret: o PUT sai com o secret', async () => {
    signInAsRole('operador');
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);
    vi.mocked(updateMcpServer).mockResolvedValue({
      ...oauthServer,
      oauthTokenUrl: OTHER_TOKEN_URL,
    });
    const user = userEvent.setup();

    renderPage(oauthServer.id);
    await changeTokenUrl(user);
    await typeIn(user, screen.getByLabelText(/Client secret/), 's3cr3t');
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await waitFor(() =>
      expect(updateMcpServer).toHaveBeenCalledWith(
        oauthServer.id,
        expect.objectContaining({ oauthTokenUrl: OTHER_TOKEN_URL, credential: 's3cr3t' }),
      ),
    );
  });

  it('quando a API recusa a troca de quem a tela tratou como Admin, a mensagem vai ao campo do secret', async () => {
    signInAsRole('admin');
    vi.mocked(getMcpServer).mockResolvedValue(oauthServer);
    vi.mocked(updateMcpServer).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: { credential: [API_SECRET_KEPT_ELSEWHERE] },
      }),
    );
    const user = userEvent.setup();

    renderPage(oauthServer.id);
    await changeTokenUrl(user);
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    await screen.findByText(API_SECRET_KEPT_ELSEWHERE);
    expectErrorOnField(screen.getByLabelText(/Client secret/), API_SECRET_KEPT_ELSEWHERE);
    expect(navigateMock).not.toHaveBeenCalled();
  });
});

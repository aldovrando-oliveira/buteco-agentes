import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MantineProvider } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { theme } from '../../../theme';
import { McpServerForm } from './McpServerForm';
import {
  ApiError,
  testSavedMcpServerConnection,
  testUnsavedMcpServerConnection,
} from '../api/mcpServersApi';

vi.mock('../api/mcpServersApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/mcpServersApi')>();
  return {
    ...actual,
    testUnsavedMcpServerConnection: vi.fn(),
    testSavedMcpServerConnection: vi.fn(),
  };
});

vi.mock('@mantine/notifications', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@mantine/notifications')>();
  return { ...actual, notifications: { ...actual.notifications, show: vi.fn() } };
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

function renderForm(overrides?: {
  errors?: Record<string, string>;
  submitting?: boolean;
  initialValues?: Parameters<typeof McpServerForm>[0]['initialValues'];
  submitLabel?: string;
  mode?: 'create' | 'edit';
  mcpServerId?: string;
  keepsCredentialOnUrlChange?: boolean;
}) {
  const onSubmit = vi.fn();
  const onCancel = vi.fn();
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <MantineProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <McpServerForm onSubmit={onSubmit} onCancel={onCancel} {...overrides} />
      </QueryClientProvider>
    </MantineProvider>,
  );
  return { onSubmit, onCancel };
}

// O tipo de autenticação é escolhido em cartões com radio (design.md da change
// frontend-mcp-autenticacao-header-customizado, D1/D8), não mais num Select. O
// nome acessível do cartão começa pelo título e segue com a descrição.
function authTypeRadio(title: string) {
  return screen.getByRole('radio', { name: new RegExp(`^${title}`) });
}

async function selectAuthType(user: ReturnType<typeof userEvent.setup>, title: string) {
  await user.click(authTypeRadio(title));
}

describe('McpServerForm', () => {
  beforeEach(() => {
    vi.mocked(testUnsavedMcpServerConnection).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
    vi.mocked(notifications.show).mockReset();
  });

  it('chama onSubmit com os valores quando o formulário é válido e AuthType é None', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await typeIn(user, screen.getByLabelText(/nome/i), 'Zendesk MCP');
    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).toHaveBeenCalledWith({
      name: 'Zendesk MCP',
      description: '',
      url: 'https://mcp.zendesk.example/sse',
      authType: 'None',
      credential: undefined,
    });
  });

  it('chama onSubmit incluindo a credencial quando AuthType é BearerToken', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await typeIn(user, screen.getByLabelText(/nome/i), 'Zendesk MCP');
    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await selectAuthType(user, 'Bearer Token');
    await typeIn(user, screen.getByLabelText(/credencial/i), 'token-secreto');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).toHaveBeenCalledWith({
      name: 'Zendesk MCP',
      description: '',
      url: 'https://mcp.zendesk.example/sse',
      authType: 'BearerToken',
      credential: 'token-secreto',
    });
  });

  it('exibe erro de validação e não chama onSubmit quando nome e url estão vazios', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(await screen.findByText('O nome do servidor MCP é obrigatório.')).toBeInTheDocument();
    expect(screen.getByText('A URL do servidor MCP é obrigatória.')).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('campo Credencial não é exibido quando AuthType é None', () => {
    renderForm();

    expect(screen.queryByLabelText(/credencial/i)).not.toBeInTheDocument();
  });

  it('campo Credencial aparece e é obrigatório no cadastro quando AuthType é BearerToken', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await typeIn(user, screen.getByLabelText(/nome/i), 'Zendesk MCP');
    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await selectAuthType(user, 'Bearer Token');

    expect(screen.getByLabelText(/credencial/i)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(
      await screen.findByText('A credencial é obrigatória para o tipo de autenticação informado.'),
    ).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('em modo de edição, campo Credencial não é obrigatório e placeholder indica que vazio mantém a credencial atual', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm({
      mode: 'edit',
      submitLabel: 'Salvar alterações',
      initialValues: {
        name: 'Zendesk MCP',
        description: '',
        url: 'https://mcp.zendesk.example/sse',
        authType: 'BearerToken',
      },
    });

    const credentialInput = screen.getByLabelText(/credencial/i);
    expect(credentialInput).toHaveAttribute(
      'placeholder',
      'Deixe em branco para manter a credencial atual',
    );

    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    expect(onSubmit).toHaveBeenCalledWith({
      name: 'Zendesk MCP',
      description: '',
      url: 'https://mcp.zendesk.example/sse',
      authType: 'BearerToken',
      credential: undefined,
    });
  });

  it('chama onCancel e não chama onSubmit quando o usuário clica em Cancelar', async () => {
    const user = userEvent.setup();
    const { onSubmit, onCancel } = renderForm();

    await typeIn(user, screen.getByLabelText(/nome/i), 'Zendesk MCP');
    await user.click(screen.getByRole('button', { name: /cancelar/i }));

    expect(onCancel).toHaveBeenCalledTimes(1);
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('teste de conexão bem-sucedido exibe indicação inline de sucesso', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderForm();

    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Conexão bem-sucedida')).toBeInTheDocument();
  });

  it('teste de conexão com falha exibe o motivo retornado pela API', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: false,
      failureReason: 'HostUnreachable',
      message: 'Não foi possível conectar ao host informado.',
    });
    const user = userEvent.setup();
    renderForm();

    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Falha na conexão')).toBeInTheDocument();
    expect(screen.getByText('Não foi possível conectar ao host informado.')).toBeInTheDocument();
  });

  // Asserção editada por decisão (design.md, D5, aprovada pelo dono em
  // 18/10/2026): o 400 do teste não é mais normalizado para o alerta "Falha na
  // conexão", que afirmava uma tentativa de conexão que não aconteceu; vai para
  // o campo, com um aviso inline.
  it('erro de validação (400) no teste de conexão vai para o campo, sem o alerta de falha de conexão', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: { url: ['A URL do servidor MCP é obrigatória.'] },
      }),
    );
    const user = userEvent.setup();
    renderForm();

    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByTestId('connection-test-invalid')).toBeInTheDocument();
    expect(screen.getByText('A URL do servidor MCP é obrigatória.')).toBeInTheDocument();
    expect(screen.queryByText('Falha na conexão')).not.toBeInTheDocument();
  });

  // Formato da URL (#317; change mcp-destino-das-requisicoes, D1): o texto vem da API, e a
  // regra não é duplicada na tela.
  it('o 400 do formato da URL no salvar aparece no campo Url, com o texto da API', () => {
    renderForm({ errors: { url: 'Informe uma URL absoluta http ou https, sem usuário e senha.' } });

    expect(
      screen.getByText('Informe uma URL absoluta http ou https, sem usuário e senha.'),
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/url/i)).toHaveAttribute('aria-invalid', 'true');
  });

  it('o 400 do formato da URL no teste vai para o campo, sem "Falha na conexão"', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: { url: ['Informe uma URL absoluta http ou https, sem usuário e senha.'] },
      }),
    );
    const user = userEvent.setup();
    renderForm();

    await typeIn(user, screen.getByLabelText(/url/i), 'ftp://mcp.exemplo.com/mcp');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByTestId('connection-test-invalid')).toBeInTheDocument();
    expect(
      screen.getByText('Informe uma URL absoluta http ou https, sem usuário e senha.'),
    ).toBeInTheDocument();
    expect(screen.queryByText('Falha na conexão')).not.toBeInTheDocument();
  });

  it('alterar a URL depois de um teste limpa o resultado exibido', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderForm();

    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));
    expect(await screen.findByText('Conexão bem-sucedida')).toBeInTheDocument();

    await typeIn(user, screen.getByLabelText(/url/i), '/novo-caminho');

    expect(screen.queryByText('Conexão bem-sucedida')).not.toBeInTheDocument();
  });

  it('o resultado do teste de conexão nunca é exibido como notificação (toast) nem como diálogo modal', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: false,
      failureReason: 'CredentialRejected',
      message: 'A credencial informada foi rejeitada pelo servidor MCP.',
    });
    const user = userEvent.setup();
    renderForm();

    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Falha na conexão')).toBeInTheDocument();
    expect(notifications.show).not.toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('testar com a Url vazia é barrado antes de qualquer requisição', async () => {
    const user = userEvent.setup();
    renderForm();

    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Informe a Url antes de testar.')).toBeInTheDocument();
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('na edição sem credencial digitada, testa o servidor salvo e avisa que usa a credencial guardada', async () => {
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      initialValues: {
        name: 'Zendesk MCP',
        description: 'Servidor MCP do Zendesk',
        url: 'https://mcp.zendesk.example/sse',
        authType: 'BearerToken',
      },
    });

    expect(screen.getByTestId('saved-credential-test-note')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Conexão bem-sucedida')).toBeInTheDocument();
    expect(testSavedMcpServerConnection).toHaveBeenCalledWith('srv-1');
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('na edição com credencial digitada, testa a configuração informada', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      initialValues: {
        name: 'Zendesk MCP',
        description: 'Servidor MCP do Zendesk',
        url: 'https://mcp.zendesk.example/sse',
        authType: 'BearerToken',
      },
    });

    await typeIn(user, screen.getByLabelText(/credencial/i), 'novo-token');
    expect(screen.queryByTestId('saved-credential-test-note')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    await screen.findByText('Conexão bem-sucedida');
    expect(testUnsavedMcpServerConnection).toHaveBeenCalledWith({
      url: 'https://mcp.zendesk.example/sse',
      authType: 'BearerToken',
      credential: 'novo-token',
    });
    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('no cadastro, testa a configuração digitada mesmo com credencial em branco', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderForm();

    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.zendesk.example/sse');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    await screen.findByText('Conexão bem-sucedida');
    expect(testUnsavedMcpServerConnection).toHaveBeenCalled();
    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
    expect(screen.queryByTestId('saved-credential-test-note')).not.toBeInTheDocument();
  });

  it('exibe a dica de credencial adequada ao contexto', () => {
    renderForm();
    expect(screen.queryByText(/Enviada cifrada/)).not.toBeInTheDocument();

    renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      initialValues: {
        name: 'Zendesk MCP',
        description: '',
        url: 'https://mcp.zendesk.example/sse',
        authType: 'BearerToken',
      },
    });
    expect(screen.getByText('Deixe em branco para manter a credencial atual.')).toBeInTheDocument();
  });
});

// Casos da change frontend-mcp-autenticacao-header-customizado (#168), um `it()`
// por estado observável dos cenários da delta de mcp-server-catalog-ui.
describe('McpServerForm — token em header customizado e troca de tipo', () => {
  beforeEach(() => {
    vi.mocked(testUnsavedMcpServerConnection).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
  });

  const ok = { success: true, failureReason: null, message: null };

  function renderEdit(
    savedAuthType: 'None' | 'BearerToken' | 'CustomHeader',
    errors?: Record<string, string>,
  ) {
    return renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      submitLabel: 'Salvar alterações',
      errors,
      initialValues: {
        name: 'Ferramentas internas',
        description: '',
        url: 'https://mcp.exemplo.internal/mcp',
        authType: savedAuthType,
        authHeaderName: savedAuthType === 'CustomHeader' ? 'X-API-TOKEN' : '',
      },
    });
  }

  // Rótulo do campo com o asterisco de obrigatório, que o Mantine põe num span
  // dentro do <label>.
  function fieldLabel(text: string) {
    return Array.from(document.querySelectorAll('label')).find((label) =>
      label.textContent?.startsWith(text),
    );
  }

  async function fillCreate(user: ReturnType<typeof userEvent.setup>) {
    await typeIn(user, screen.getByRole('textbox', { name: 'Nome' }), 'Ferramentas internas');
    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.exemplo.internal/mcp');
  }

  it('oferece os três tipos como cartões com radio, sem lista suspensa', () => {
    renderForm();

    expect(authTypeRadio('Nenhuma')).toHaveAttribute('aria-checked', 'true');
    expect(authTypeRadio('Bearer Token')).toBeInTheDocument();
    expect(authTypeRadio('Token em header customizado')).toBeInTheDocument();
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument();
  });

  it('com Nenhuma, não mostra credencial nem nome do header', () => {
    renderForm();

    expect(screen.queryByLabelText(/credencial/i)).not.toBeInTheDocument();
    expect(screen.queryByLabelText(/token/i)).not.toBeInTheDocument();
    expect(screen.queryByLabelText(/nome do header/i)).not.toBeInTheDocument();
  });

  it('com Bearer Token, mostra "Credencial" e não o nome do header', async () => {
    const user = userEvent.setup();
    renderForm();

    await selectAuthType(user, 'Bearer Token');

    expect(screen.getByLabelText(/credencial/i)).toBeInTheDocument();
    expect(screen.queryByLabelText(/nome do header/i)).not.toBeInTheDocument();
  });

  it('com token em header customizado, mostra "Nome do header" e "Token" no lugar de "Credencial"', async () => {
    const user = userEvent.setup();
    renderForm();

    await selectAuthType(user, 'Token em header customizado');

    expect(screen.getByLabelText(/nome do header/i)).toHaveAttribute('placeholder', 'X-API-TOKEN');
    expect(screen.getByLabelText(/^token/i)).toBeInTheDocument();
    expect(screen.queryByLabelText(/credencial/i)).not.toBeInTheDocument();
    expect(fieldLabel('Nome do header')).toHaveTextContent('*');
    expect(fieldLabel('Token')).toHaveTextContent('*');
  });

  it('envia o nome do header e o token com token em header customizado', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).toHaveBeenCalledWith({
      name: 'Ferramentas internas',
      description: '',
      url: 'https://mcp.exemplo.internal/mcp',
      authType: 'CustomHeader',
      authHeaderName: 'X-API-TOKEN',
      credential: 'segredo-123',
    });
  });

  it('nome do header digitado e abandonado não é enviado com outro tipo', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await selectAuthType(user, 'Bearer Token');
    await typeIn(user, screen.getByLabelText(/credencial/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(onSubmit.mock.calls[0][0]).not.toHaveProperty('authHeaderName');
  });

  it('o nome do header digitado volta preenchido ao selecionar o tipo de novo', async () => {
    const user = userEvent.setup();
    renderForm();

    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await selectAuthType(user, 'Nenhuma');
    await selectAuthType(user, 'Token em header customizado');

    expect(screen.getByLabelText(/nome do header/i)).toHaveValue('X-API-TOKEN');
  });

  it('nome do header vazio é barrado no cliente', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(
      await screen.findByText('Informe o nome do header em que o serviço espera o token.'),
    ).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('nome do header só com espaços é barrado no cliente', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), '   ');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(
      await screen.findByText('Informe o nome do header em que o serviço espera o token.'),
    ).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('token vazio no cadastro é barrado no cliente', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(
      await screen.findByText('A credencial é obrigatória para o tipo de autenticação informado.'),
    ).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('na edição com o tipo trocado, a credencial nova é obrigatória no cliente', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit('BearerToken');

    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await user.click(screen.getByRole('button', { name: /salvar alterações/i }));

    expect(
      await screen.findByText('Informe a credencial nova para o tipo Token em header customizado.'),
    ).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('nome do header com formato que a API recusa é enviado: o formato não é validado no cliente', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'Content Type');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).toHaveBeenCalledWith(
      expect.objectContaining({ authType: 'CustomHeader', authHeaderName: 'Content Type' }),
    );
  });

  it('erros da página em authHeaderName e credential aparecem nos campos', () => {
    renderEdit('CustomHeader', {
      authHeaderName:
        'Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.',
      credential: 'A credencial não pode começar nem terminar com espaço.',
    });

    expect(
      screen.getByText(
        'Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.',
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText('A credencial não pode começar nem terminar com espaço.'),
    ).toBeInTheDocument();
  });

  it('a prévia acompanha o nome do header digitado, e sem nome mostra o marcador', async () => {
    const user = userEvent.setup();
    renderForm();

    await selectAuthType(user, 'Token em header customizado');
    const preview = screen.getByTestId('credential-preview');
    expect(
      within(preview).getByText('Como a credencial sai em cada requisição ao servidor'),
    ).toBeInTheDocument();
    expect(within(preview).getByText('<nome do header>: ••••••••')).toBeInTheDocument();

    await user.type(screen.getByLabelText(/nome do header/i), 'X-A');
    expect(within(preview).getByText('X-A: ••••••••')).toBeInTheDocument();

    await user.type(screen.getByLabelText(/nome do header/i), 'PI-TOKEN');
    expect(within(preview).getByText('X-API-TOKEN: ••••••••')).toBeInTheDocument();
    expect(
      within(preview).getByText(
        'O valor vai como foi digitado, sem prefixo. Authorization não é enviado.',
      ),
    ).toBeInTheDocument();
  });

  it('o valor do token nunca aparece na prévia', async () => {
    const user = userEvent.setup();
    renderForm();

    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');

    expect(screen.getByTestId('credential-preview')).not.toHaveTextContent('segredo-123');
  });

  it('sem prévia com Nenhuma', () => {
    renderForm();

    expect(screen.queryByTestId('credential-preview')).not.toBeInTheDocument();
  });

  it('sem prévia com Bearer Token', async () => {
    const user = userEvent.setup();
    renderForm();

    await selectAuthType(user, 'Bearer Token');

    expect(screen.queryByTestId('credential-preview')).not.toBeInTheDocument();
  });

  it('troca entre dois tipos com credencial avisa que a salva não é reaproveitada e a torna obrigatória', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken');

    expect(screen.queryByTestId('type-change-warning')).not.toBeInTheDocument();
    expect(fieldLabel('Credencial')).not.toHaveTextContent('*');

    await selectAuthType(user, 'Token em header customizado');

    expect(screen.getByTestId('type-change-warning')).toHaveTextContent(
      'O tipo mudou de Bearer Token para Token em header customizado. Informe a credencial nova: a credencial salva era do tipo anterior e não é reaproveitada.',
    );
    expect(fieldLabel('Token')).toHaveTextContent('*');
    expect(screen.getByLabelText(/^token/i)).toHaveAttribute('placeholder', 'Credencial de acesso');
  });

  it('troca para Nenhuma avisa que a credencial atual será apagada', async () => {
    const user = userEvent.setup();
    renderEdit('CustomHeader');

    await selectAuthType(user, 'Nenhuma');

    expect(screen.getByTestId('credential-removal-warning')).toHaveTextContent(
      'Ao salvar, a credencial atual (Token em header customizado) é apagada. Ela não fica guardada sem uso.',
    );
    expect(screen.queryByLabelText(/^token/i)).not.toBeInTheDocument();
  });

  it('saída de Nenhuma não avisa sobre credencial anterior, mas a exige', async () => {
    const user = userEvent.setup();
    renderEdit('None');

    await selectAuthType(user, 'Bearer Token');

    expect(screen.queryByTestId('type-change-warning')).not.toBeInTheDocument();
    expect(screen.queryByTestId('credential-removal-warning')).not.toBeInTheDocument();
    expect(fieldLabel('Credencial')).toHaveTextContent('*');
  });

  it('o teste de token em header customizado envia o nome do header', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue(ok);
    const user = userEvent.setup();
    renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    await screen.findByText('Conexão bem-sucedida');
    expect(testUnsavedMcpServerConnection).toHaveBeenCalledWith({
      url: 'https://mcp.exemplo.internal/mcp',
      authType: 'CustomHeader',
      authHeaderName: 'X-API-TOKEN',
      credential: 'segredo-123',
    });
  });

  it('o teste sem o nome do header é barrado antes da requisição', async () => {
    const user = userEvent.setup();
    renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(
      await screen.findByText('Informe o nome do header antes de testar.'),
    ).toBeInTheDocument();
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('o teste sem o token é barrado antes da requisição', async () => {
    const user = userEvent.setup();
    renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Informe o token antes de testar.')).toBeInTheDocument();
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('o 400 do teste vai para os campos do header e do token, com aviso e sem "Falha na conexão"', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: {
          authHeaderName: [
            'O header Content-Type não pode ser usado em uma requisição (é um header de conteúdo ou de controle do .NET).',
          ],
          credential: ['A credencial não pode começar nem terminar com espaço.'],
        },
      }),
    );
    const user = userEvent.setup();
    renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'Content-Type');
    await typeIn(user, screen.getByLabelText(/^token/i), ' segredo');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByTestId('connection-test-invalid')).toHaveTextContent(
      'Corrija os campos destacados antes de testar. Nenhuma conexão foi tentada.',
    );
    expect(
      screen.getByText(
        'O header Content-Type não pode ser usado em uma requisição (é um header de conteúdo ou de controle do .NET).',
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText('A credencial não pode começar nem terminar com espaço.'),
    ).toBeInTheDocument();
  });

  it('o 400 do teste não aparece como resultado de conexão', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: {
          authHeaderName: [
            'Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.',
          ],
        },
      }),
    );
    const user = userEvent.setup();
    renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'Mcp-Token');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    await screen.findByTestId('connection-test-invalid');
    expect(screen.queryByText('Falha na conexão')).not.toBeInTheDocument();
    expect(screen.queryByTestId('connection-test-result')).not.toBeInTheDocument();
    expect(screen.queryByTestId('connection-test-failure-reason')).not.toBeInTheDocument();
  });

  it('chave do 400 do teste sem campo na tela aparece no aviso', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: { outroCampo: ['Mensagem de um campo que a tela não tem.'] },
      }),
    );
    const user = userEvent.setup();
    renderForm();

    await fillCreate(user);
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByTestId('connection-test-invalid')).toHaveTextContent(
      'Mensagem de um campo que a tela não tem.',
    );
  });

  it('a nota do teste com a configuração salva cita o nome do header com token em header customizado', () => {
    renderEdit('CustomHeader');

    expect(screen.getByTestId('saved-credential-test-note')).toHaveTextContent(
      'Sem digitar a credencial, o teste usa a configuração salva deste servidor, inclusive o nome do header: uma alteração no nome só é testada depois de salvar.',
    );
  });

  it('com Nenhuma na edição, testa a configuração digitada', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue(ok);
    const user = userEvent.setup();
    renderEdit('None');

    await user.clear(screen.getByLabelText(/url/i));
    await typeIn(user, screen.getByLabelText(/url/i), 'https://mcp.exemplo.internal/novo');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    await screen.findByText('Conexão bem-sucedida');
    expect(testUnsavedMcpServerConnection).toHaveBeenCalledWith({
      url: 'https://mcp.exemplo.internal/novo',
      authType: 'None',
      credential: undefined,
    });
    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('com Nenhuma na edição, não mostra a nota de configuração salva', () => {
    renderEdit('None');

    expect(screen.queryByTestId('saved-credential-test-note')).not.toBeInTheDocument();
  });

  // Precedência entre o erro da página e o do formulário (design.md, D5).
  it('editar o campo esconde o erro do envio anterior', async () => {
    const user = userEvent.setup();
    renderEdit('CustomHeader', { authHeaderName: 'Mensagem do envio anterior.' });

    expect(screen.getByText('Mensagem do envio anterior.')).toBeInTheDocument();

    await typeIn(user, screen.getByLabelText(/nome do header/i), '-NOVO');

    expect(screen.queryByText('Mensagem do envio anterior.')).not.toBeInTheDocument();
  });

  it('depois de editar o campo, o 400 do teste substitui o erro do envio anterior', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: { authHeaderName: ['Mensagem do teste.'] },
      }),
    );
    const user = userEvent.setup();
    renderEdit('CustomHeader', { authHeaderName: 'Mensagem do envio anterior.' });

    await typeIn(user, screen.getByLabelText(/nome do header/i), '-NOVO');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByText('Mensagem do teste.')).toBeInTheDocument();
    expect(screen.queryByText('Mensagem do envio anterior.')).not.toBeInTheDocument();
  });

  // Guarda G1 (design.md, V4): sem o nome do header na comparação, o sucesso
  // continuaria na tela para um header que nunca foi testado.
  it('[guarda G1] editar o nome do header descarta o resultado do teste', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue(ok);
    const user = userEvent.setup();
    renderForm();

    await fillCreate(user);
    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');
    await typeIn(user, screen.getByLabelText(/^token/i), 'segredo-123');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));
    expect(await screen.findByText('Conexão bem-sucedida')).toBeInTheDocument();

    await typeIn(user, screen.getByLabelText(/nome do header/i), 'S');

    expect(screen.queryByText('Conexão bem-sucedida')).not.toBeInTheDocument();
  });

  // Guarda G2 (design.md, D4): a regra anterior testava o servidor salvo, com o
  // tipo ANTIGO, quando a credencial ficava em branco.
  it('[guarda G2] trocar o tipo com a credencial em branco desabilita o teste, com nota', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken');

    await selectAuthType(user, 'Token em header customizado');
    await typeIn(user, screen.getByLabelText(/nome do header/i), 'X-API-TOKEN');

    const testButton = screen.getByRole('button', { name: /testar conexão/i });
    expect(testButton).toBeDisabled();
    expect(screen.getByTestId('blocked-test-note')).toHaveTextContent(
      'Para testar o tipo novo, informe a credencial nova.',
    );
    expect(screen.queryByTestId('saved-credential-test-note')).not.toBeInTheDocument();

    fireEvent.click(testButton);

    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });
});

// Change mcp-edicao-servidor-url (D5, D6; protótipo aprovado 1795581103-b5ce): a
// credencial salva não é reaproveitada quando a Url muda. A tela avisa antes do
// envio; a recusa é da API.
describe('McpServerForm — mudança da Url na edição', () => {
  beforeEach(() => {
    vi.mocked(testUnsavedMcpServerConnection).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
  });

  const SAVED_URL = 'https://mcp.exemplo.com/mcp';
  const BEARER_WARNING =
    'Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url.';
  const TOKEN_WARNING =
    'Mudou a Url do servidor MCP. Informe o token de novo: o token salvo não é reaproveitado com outra Url.';

  function renderEdit(savedAuthType: 'None' | 'BearerToken' | 'CustomHeader') {
    return renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      submitLabel: 'Salvar alterações',
      initialValues: {
        name: 'Ferramentas internas',
        description: '',
        url: SAVED_URL,
        authType: savedAuthType,
        authHeaderName: savedAuthType === 'CustomHeader' ? 'X-API-TOKEN' : '',
      },
    });
  }

  async function changeUrl(user: ReturnType<typeof userEvent.setup>, url: string) {
    const input = screen.getByLabelText(/url/i);
    await user.clear(input);
    await typeIn(user, input, url);
  }

  function credentialLabel(text: string) {
    return Array.from(document.querySelectorAll('label')).find((label) =>
      label.textContent?.startsWith(text),
    );
  }

  it('mudar a Url avisa, exige a credencial e não envia em branco', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit('BearerToken');

    await changeUrl(user, 'https://mcp.exemplo.com/v2/mcp');

    expect(screen.getByTestId('url-change-warning')).toHaveTextContent(BEARER_WARNING);
    expect(credentialLabel('Credencial')).toHaveTextContent('*');

    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));

    expect(onSubmit).not.toHaveBeenCalled();
    expect(
      screen.getByText('Informe a credencial de novo para salvar esta alteração.'),
    ).toBeInTheDocument();
  });

  it('o aviso continua depois de digitar a credencial, e o teste fica habilitado', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken');

    await changeUrl(user, 'https://outro.exemplo.com/mcp');
    await typeIn(user, screen.getByLabelText(/credencial/i), 'segredo-novo');

    expect(screen.getByTestId('url-change-warning')).toHaveTextContent(BEARER_WARNING);
    expect(credentialLabel('Credencial')).toHaveTextContent('*');
    expect(screen.getByRole('button', { name: /testar conexão/i })).toBeEnabled();
  });

  it('com token em header customizado, usa o vocabulário do token', async () => {
    const user = userEvent.setup();
    renderEdit('CustomHeader');

    await changeUrl(user, 'https://mcp.exemplo.com:8443/mcp');

    expect(screen.getByTestId('url-change-warning')).toHaveTextContent(TOKEN_WARNING);
    expect(credentialLabel('Token')).toHaveTextContent('*');
  });

  // Asserção negativa: espaço nas pontas não é mudança, e a credencial em branco
  // continua mantendo a atual.
  it('espaço nas pontas da Url não avisa e mantém a credencial', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken');

    await typeIn(user, screen.getByLabelText(/url/i), ' ');

    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
    expect(screen.getByLabelText(/credencial/i)).toHaveAttribute(
      'placeholder',
      'Deixe em branco para manter a credencial atual',
    );
    expect(screen.getByTestId('saved-credential-test-note')).toBeInTheDocument();
  });

  it('tipo e Url mudando juntos mostram só o aviso de troca de tipo', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken');

    await selectAuthType(user, 'Token em header customizado');
    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    expect(screen.getByTestId('type-change-warning')).toBeInTheDocument();
    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
  });

  it('mudar a Url com a credencial em branco desabilita o teste, com nota, sem requisição', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken');

    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    const testButton = screen.getByRole('button', { name: /testar conexão/i });
    expect(testButton).toBeDisabled();
    expect(screen.getByTestId('blocked-test-note')).toHaveTextContent(
      'Para testar esta alteração, informe a credencial.',
    );
    expect(screen.queryByTestId('saved-credential-test-note')).not.toBeInTheDocument();

    fireEvent.click(testButton);

    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('com token em header customizado, a nota do teste bloqueado fala do token', async () => {
    const user = userEvent.setup();
    renderEdit('CustomHeader');

    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    expect(screen.getByTestId('blocked-test-note')).toHaveTextContent(
      'Para testar esta alteração, informe o token.',
    );
  });

  it('servidor sem autenticação muda a Url sem aviso', async () => {
    const user = userEvent.setup();
    renderEdit('None');

    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
  });
});

// Change mcp-url-credencial-por-papel (D4 e D5; protótipo aprovado 1796012808-76e5): o
// Admin troca a Url mantendo a credencial salva; o Operador continua obrigado a
// informá-la, e o aviso dele ganha a frase sobre o Admin. Os textos são os do protótipo,
// inteiros (os casos da #316 acima comparam por trecho).
describe('McpServerForm — troca da Url por papel', () => {
  beforeEach(() => {
    vi.mocked(testUnsavedMcpServerConnection).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
  });

  const SAVED_URL = 'https://mcp.exemplo.com/mcp';
  const ADMIN_BEARER =
    'Mudou a Url do servidor MCP. Ao salvar, a credencial salva passa a ser usada na Url nova. Para usar outra credencial, informe-a abaixo.';
  const ADMIN_TOKEN =
    'Mudou a Url do servidor MCP. Ao salvar, o token salvo passa a ser usado na Url nova. Para usar outro token, informe-o abaixo.';
  const OPERATOR_BEARER =
    'Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url. Sem a credencial, um Admin pode fazer esta troca mantendo a salva.';
  const OPERATOR_TOKEN =
    'Mudou a Url do servidor MCP. Informe o token de novo: o token salvo não é reaproveitado com outra Url. Sem o token, um Admin pode fazer esta troca mantendo o salvo.';
  const ADMIN_NOTE_BEARER =
    'Com a credencial salva, a Url nova só é testada depois de salvar. Para testar agora, informe a credencial.';
  const ADMIN_NOTE_TOKEN =
    'Com o token salvo, a Url nova só é testada depois de salvar. Para testar agora, informe o token.';

  function renderEdit(
    savedAuthType: 'BearerToken' | 'CustomHeader',
    keepsCredentialOnUrlChange: boolean,
  ) {
    return renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      submitLabel: 'Salvar alterações',
      keepsCredentialOnUrlChange,
      initialValues: {
        name: 'Ferramentas internas',
        description: '',
        url: SAVED_URL,
        authType: savedAuthType,
        authHeaderName: savedAuthType === 'CustomHeader' ? 'X-API-TOKEN' : '',
      },
    });
  }

  async function changeUrl(user: ReturnType<typeof userEvent.setup>, url: string) {
    const input = screen.getByLabelText(/url/i);
    await user.clear(input);
    await typeIn(user, input, url);
  }

  function credentialLabel(text: string) {
    return Array.from(document.querySelectorAll('label')).find((label) =>
      label.textContent?.startsWith(text),
    );
  }

  it('Admin: outra Url e credencial em branco avisam, não exigem a credencial e salvam sem ela', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit('BearerToken', true);

    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    expect(screen.getByTestId('url-change-kept-warning').textContent).toBe(ADMIN_BEARER);
    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
    expect(credentialLabel('Credencial')).not.toHaveTextContent('*');
    expect(screen.getByLabelText(/credencial/i)).toHaveAttribute(
      'placeholder',
      'Deixe em branco para manter a credencial atual',
    );

    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
    const sent = onSubmit.mock.calls[0][0];
    expect(sent.url).toBe('https://outro.exemplo.com/mcp');
    expect(sent.credential ?? '').toBe('');
  });

  it('Admin: o aviso some quando a credencial é digitada, e o teste fica habilitado', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken', true);

    await changeUrl(user, 'https://outro.exemplo.com/mcp');
    await typeIn(user, screen.getByLabelText(/credencial/i), 'segredo-novo');

    expect(screen.queryByTestId('url-change-kept-warning')).not.toBeInTheDocument();
    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /testar conexão/i })).toBeEnabled();
  });

  it('Admin: com a credencial em branco, o teste fica desabilitado com a nota do Admin, sem requisição', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken', true);

    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    const testButton = screen.getByRole('button', { name: /testar conexão/i });
    expect(testButton).toBeDisabled();
    expect(screen.getByTestId('blocked-test-note').textContent).toBe(ADMIN_NOTE_BEARER);
    fireEvent.click(testButton);
    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('Admin: com token em header customizado, usa o vocabulário do token', async () => {
    const user = userEvent.setup();
    renderEdit('CustomHeader', true);

    await changeUrl(user, 'https://mcp.exemplo.com:8443/mcp');

    expect(screen.getByTestId('url-change-kept-warning').textContent).toBe(ADMIN_TOKEN);
    expect(credentialLabel('Token')).not.toHaveTextContent('*');
    expect(screen.getByTestId('blocked-test-note').textContent).toBe(ADMIN_NOTE_TOKEN);
  });

  it('Admin: tipo e Url mudando juntos mostram só o aviso de tipo, e o token fica obrigatório', async () => {
    const user = userEvent.setup();
    renderEdit('BearerToken', true);

    await selectAuthType(user, 'Token em header customizado');
    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    expect(screen.getByTestId('type-change-warning')).toBeInTheDocument();
    expect(screen.queryByTestId('url-change-kept-warning')).not.toBeInTheDocument();
    expect(credentialLabel('Token')).toHaveTextContent('*');
    expect(screen.getByTestId('blocked-test-note')).toHaveTextContent(
      'Para testar o tipo novo, informe a credencial nova.',
    );
  });

  it('Operador: o aviso traz a frase sobre o Admin, continua depois de digitar, e salvar em branco é barrado', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit('BearerToken', false);

    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    expect(screen.getByTestId('url-change-warning').textContent).toBe(OPERATOR_BEARER);
    expect(credentialLabel('Credencial')).toHaveTextContent('*');
    expect(screen.getByTestId('blocked-test-note').textContent).toBe(
      'Para testar esta alteração, informe a credencial.',
    );

    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));
    expect(onSubmit).not.toHaveBeenCalled();
    expect(
      screen.getByText('Informe a credencial de novo para salvar esta alteração.'),
    ).toBeInTheDocument();

    await typeIn(user, screen.getByLabelText(/credencial/i), 'segredo-novo');
    expect(screen.getByTestId('url-change-warning').textContent).toBe(OPERATOR_BEARER);
  });

  it('Operador: com token em header customizado, a frase usa o vocabulário do token', async () => {
    const user = userEvent.setup();
    renderEdit('CustomHeader', false);

    await changeUrl(user, 'https://outro.exemplo.com/mcp');

    expect(screen.getByTestId('url-change-warning').textContent).toBe(OPERATOR_TOKEN);
    expect(credentialLabel('Token')).toHaveTextContent('*');
  });
});

// Tipo OAuth client credentials, criação (change telas-mcp-oauth-client-credentials, grupo 5).
// Textos do protótipo aprovado 1796015944-5763 e mensagens da API (McpOAuthRules.cs), escritos
// aqui. Nomes de fio escritos aqui, não derivados do código (G4).
describe('McpServerForm — OAuth client credentials, cadastro', () => {
  beforeEach(() => {
    vi.mocked(testUnsavedMcpServerConnection).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
  });

  const OAUTH = 'OAuth \\(client credentials\\)';

  function urlInput() {
    return screen.getByRole('textbox', { name: /^Url/ });
  }

  async function fillBasics(user: ReturnType<typeof userEvent.setup>) {
    await typeIn(user, screen.getByRole('textbox', { name: /^Nome/ }), 'Ferramentas internas');
    await typeIn(user, urlInput(), 'https://mcp.exemplo.com/mcp');
    await selectAuthType(user, OAUTH);
  }

  async function fillOAuth(user: ReturnType<typeof userEvent.setup>) {
    await typeIn(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth.exemplo.com/oauth/token',
    );
    await typeIn(user, screen.getByLabelText(/Client ID/), 'buteco-agentes');
    await typeIn(user, screen.getByLabelText(/Client secret/), 's3cr3t');
  }

  it('oferece os quatro tipos como cartões com radio, com a descrição do OAuth', () => {
    renderForm();

    expect(authTypeRadio('Nenhuma')).toBeInTheDocument();
    expect(authTypeRadio('Bearer Token')).toBeInTheDocument();
    expect(authTypeRadio('Token em header customizado')).toBeInTheDocument();
    expect(authTypeRadio(OAUTH)).toBeInTheDocument();
    expect(
      screen.getByText('Obtém o token com client id e secret e o envia em Authorization: Bearer.'),
    ).toBeInTheDocument();
  });

  it('os campos aparecem na ordem do protótipo, com os padrões e as descrições', async () => {
    const user = userEvent.setup();
    renderForm();
    await selectAuthType(user, OAUTH);

    const labels = Array.from(document.querySelectorAll('label'))
      .map((label) => label.textContent?.replace('*', '').trim())
      .filter((text) =>
        [
          'URL de token',
          'Client ID',
          'Client secret',
          'Escopo',
          'Audiência',
          'Enviar o parâmetro resource no pedido de token',
        ].includes(text ?? ''),
      );
    expect(labels).toEqual([
      'URL de token',
      'Client ID',
      'Client secret',
      'Escopo',
      'Audiência',
      'Enviar o parâmetro resource no pedido de token',
    ]);
    expect(
      screen.getByText('Como o cliente se autentica no endpoint de token'),
    ).toBeInTheDocument();
    expect(screen.getByRole('radio', { name: /^Header Authorization: Basic/ })).toBeChecked();
    expect(screen.getByRole('radio', { name: /^Corpo do pedido/ })).not.toBeChecked();
    expect(
      screen.getByRole('checkbox', { name: 'Enviar o parâmetro resource no pedido de token' }),
    ).toBeChecked();
    for (const text of [
      'O endpoint do servidor de autorização que emite o token, como está na documentação do serviço. Só https.',
      'O identificador do cliente emitido pelo serviço. Não é segredo: aparece no detalhe do servidor.',
      'Enviado cifrado (AES-GCM) e nunca retorna na API.',
      'Opcional. Um ou mais escopos separados por espaço. Em branco, o pedido de token vai sem escopo.',
      'Opcional. Vai no parâmetro audience do pedido de token. Preencha se o servidor de autorização exigir.',
      'Padrão. O client id e o secret vão no header do pedido de token.',
      'O client id e o secret vão como campos do formulário. Use se o serviço exigir.',
      'Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o parâmetro.',
    ]) {
      expect(screen.getByText(text)).toBeInTheDocument();
    }
    expect(screen.getByTestId('oauth-token-flow-preview')).toBeInTheDocument();
  });

  it('o cadastro envia os seis campos com os nomes de fio, sem audiência em branco', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();
    await fillBasics(user);
    await fillOAuth(user);
    await typeIn(user, screen.getByLabelText(/Escopo/), 'mcp:tools');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(onSubmit.mock.calls[0][0]).toEqual({
      name: 'Ferramentas internas',
      description: '',
      url: 'https://mcp.exemplo.com/mcp',
      authType: 'OAuthClientCredentials',
      credential: 's3cr3t',
      oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
      oauthClientId: 'buteco-agentes',
      oauthScope: 'mcp:tools',
      oauthClientAuthMethod: 'ClientSecretBasic',
      oauthSendResource: true,
    });
  });

  it('escopo e audiência em branco ou só com espaços não vão no corpo (G5)', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();
    await fillBasics(user);
    await fillOAuth(user);
    await typeIn(user, screen.getByLabelText(/Escopo/), '   ');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    const sent = onSubmit.mock.calls[0][0] as Record<string, unknown>;
    expect(sent).not.toHaveProperty('oauthScope');
    expect(sent).not.toHaveProperty('oauthAudience');
  });

  it('corpo do pedido e resource desligado', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();
    await fillBasics(user);
    await fillOAuth(user);
    await typeIn(user, screen.getByLabelText(/Audiência/), 'https://api.exemplo.com');
    await user.click(screen.getByRole('radio', { name: /^Corpo do pedido/ }));
    await user.click(
      screen.getByRole('checkbox', { name: 'Enviar o parâmetro resource no pedido de token' }),
    );
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit.mock.calls[0][0]).toMatchObject({
      oauthClientAuthMethod: 'ClientSecretPost',
      oauthSendResource: false,
      oauthAudience: 'https://api.exemplo.com',
    });
  });

  it('URL de token, client id e secret vazios são barrados com as mensagens da API', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();
    await fillBasics(user);
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).not.toHaveBeenCalled();
    expect(
      screen.getByText('Informe a URL de token do servidor de autorização.'),
    ).toBeInTheDocument();
    expect(screen.getByText('Informe o client id emitido pelo serviço.')).toBeInTheDocument();
    expect(
      screen.getByText('O client secret é obrigatório para o tipo de autenticação informado.'),
    ).toBeInTheDocument();
    // DP2: sem alerta de resumo; os erros ficam nos campos.
    expect(
      screen.queryByText('Corrija os campos destacados antes de salvar.'),
    ).not.toBeInTheDocument();
  });

  it('URL de token http é enviada: o formato não é validado no cliente', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();
    await fillBasics(user);
    await typeIn(
      user,
      screen.getByLabelText(/URL de token/),
      'http://auth.interno.exemplo/oauth/token',
    );
    await typeIn(user, screen.getByLabelText(/Client ID/), 'buteco-agentes');
    await typeIn(user, screen.getByLabelText(/Client secret/), 's3cr3t');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(screen.queryByText(/precisa começar com https/)).not.toBeInTheDocument();
  });

  it('os 400 da API nos campos OAuth aparecem nos campos correspondentes', async () => {
    const user = userEvent.setup();
    renderForm({
      errors: {
        oauthTokenUrl: 'A URL de token precisa começar com https://.',
        oauthScope:
          'O escopo só pode ter caracteres visíveis, sem aspas nem barra invertida, separados por um espaço.',
        oauthAudience:
          'A audience só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim.',
        oauthClientId:
          'O client id só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim.',
        credential: 'O client secret não pode começar nem terminar com espaço.',
      },
    });
    await selectAuthType(user, OAUTH);

    expect(screen.getByLabelText(/URL de token/)).toHaveAccessibleDescription(
      /A URL de token precisa começar com https:\/\//,
    );
    expect(screen.getByLabelText(/Escopo/)).toHaveAccessibleDescription(
      /O escopo só pode ter caracteres visíveis/,
    );
    expect(screen.getByLabelText(/Audiência/)).toHaveAccessibleDescription(/A audience só pode/);
    expect(screen.getByLabelText(/Client ID/)).toHaveAccessibleDescription(/O client id só pode/);
    expect(screen.getByLabelText(/Client secret/)).toHaveAttribute('aria-invalid', 'true');
  });

  it('campos OAuth não vão com outro tipo, e voltam preenchidos ao reselecionar o OAuth', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderForm();
    await fillBasics(user);
    await typeIn(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth.exemplo.com/oauth/token',
    );
    await typeIn(user, screen.getByLabelText(/Client ID/), 'buteco-agentes');
    await selectAuthType(user, 'Bearer Token');
    await typeIn(user, screen.getByLabelText(/credencial/i), 'token');
    await user.click(screen.getByRole('button', { name: /cadastrar servidor/i }));

    const sent = onSubmit.mock.calls[0][0] as Record<string, unknown>;
    expect(Object.keys(sent).filter((key) => key.startsWith('oauth'))).toEqual([]);

    await selectAuthType(user, OAUTH);
    expect(screen.getByLabelText(/URL de token/)).toHaveValue(
      'https://auth.exemplo.com/oauth/token',
    );
    expect(screen.getByLabelText(/Client ID/)).toHaveValue('buteco-agentes');
  });

  it('a caixa do token acompanha os campos e nunca mostra o secret', async () => {
    const user = userEvent.setup();
    renderForm();
    await fillBasics(user);
    await fillOAuth(user);

    expect(screen.getByTestId('oauth-preview-request')).toHaveTextContent(
      'POST https://auth.exemplo.com/oauth/token',
    );
    expect(screen.getByTestId('oauth-preview-body').textContent).toBe(
      'grant_type=client_credentials&resource=https://mcp.exemplo.com/mcp',
    );
    expect(screen.getByTestId('oauth-token-flow-preview').textContent).not.toContain('s3cr3t');
  });

  it('sem caixa do token nos outros tipos', async () => {
    const user = userEvent.setup();
    renderForm();
    expect(screen.queryByTestId('oauth-token-flow-preview')).not.toBeInTheDocument();
    await selectAuthType(user, 'Token em header customizado');
    expect(screen.queryByTestId('oauth-token-flow-preview')).not.toBeInTheDocument();
  });
});

// Tipo OAuth client credentials, edição por papel e troca de tipo (change
// telas-mcp-oauth-client-credentials, grupo 6). O papel chega aqui pela prop; os mesmos casos
// pelo mecanismo real da sessão (signInAsRole) estão em McpServerEditPage.test.tsx (6.5).
describe('McpServerForm — OAuth client credentials, edição por papel', () => {
  beforeEach(() => {
    vi.mocked(testUnsavedMcpServerConnection).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
  });

  const SAVED = {
    name: 'Ferramentas internas',
    description: '',
    url: 'https://mcp.exemplo.com/mcp',
    authType: 'OAuthClientCredentials' as const,
    oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
    oauthClientId: 'buteco-agentes',
    oauthScope: 'mcp:tools',
    oauthClientAuthMethod: 'ClientSecretBasic' as const,
    oauthAudience: undefined,
    oauthSendResource: true,
  };

  const ADMIN_TAIL =
    ' Ao salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo.';
  const OPERATOR_TAIL =
    ' Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.';

  function renderEdit(
    keepsCredentialOnUrlChange: boolean,
    initialValues: Parameters<typeof McpServerForm>[0]['initialValues'] = SAVED,
  ) {
    return renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      submitLabel: 'Salvar alterações',
      keepsCredentialOnUrlChange,
      initialValues,
    });
  }

  async function replace(
    user: ReturnType<typeof userEvent.setup>,
    input: HTMLElement,
    value: string,
  ) {
    await user.clear(input);
    await typeIn(user, input, value);
  }

  function secretLabel() {
    return Array.from(document.querySelectorAll('label')).find((label) =>
      label.textContent?.startsWith('Client secret'),
    );
  }

  it('pré-preenche a configuração salva e o secret vazio com a indicação de manter', () => {
    renderEdit(false, {
      ...SAVED,
      oauthAudience: 'https://api.exemplo.com',
      oauthClientAuthMethod: 'ClientSecretPost',
      oauthSendResource: false,
    });

    expect(screen.getByLabelText(/URL de token/)).toHaveValue(
      'https://auth.exemplo.com/oauth/token',
    );
    expect(screen.getByLabelText(/Client ID/)).toHaveValue('buteco-agentes');
    expect(screen.getByLabelText(/Escopo/)).toHaveValue('mcp:tools');
    expect(screen.getByLabelText(/Audiência/)).toHaveValue('https://api.exemplo.com');
    expect(screen.getByRole('radio', { name: /^Corpo do pedido/ })).toBeChecked();
    expect(
      screen.getByRole('checkbox', { name: 'Enviar o parâmetro resource no pedido de token' }),
    ).not.toBeChecked();
    expect(screen.getByLabelText(/Client secret/)).toHaveValue('');
    expect(screen.getByLabelText(/Client secret/)).toHaveAttribute(
      'placeholder',
      'Deixe em branco para manter o client secret atual',
    );
    expect(
      screen.getByText('Deixe em branco para manter o client secret atual.'),
    ).toBeInTheDocument();
  });

  it('mudar só o escopo mantém o secret, sem aviso, e salva sem credential', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit(false);
    await replace(user, screen.getByLabelText(/Escopo/), 'mcp:read');

    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
    expect(screen.queryByTestId('url-change-kept-warning')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(onSubmit.mock.calls[0][0]).toMatchObject({
      oauthScope: 'mcp:read',
      credential: undefined,
    });
  });

  it('Operador muda a URL de token e o client id: aviso composto, secret obrigatório, envio em branco barrado', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit(false);
    await replace(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth2.exemplo.com/oauth/token',
    );
    await replace(user, screen.getByLabelText(/Client ID/), 'outro-cliente');

    expect(screen.getByTestId('url-change-warning').textContent).toBe(
      'Mudou a URL de token e o client id.' + OPERATOR_TAIL,
    );
    expect(secretLabel()).toHaveTextContent('*');
    expect(screen.getByLabelText(/Client secret/)).toHaveAttribute('placeholder', 'Client secret');
    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));

    expect(onSubmit).not.toHaveBeenCalled();
    expect(
      screen.getByText('Informe o client secret de novo para salvar esta alteração.'),
    ).toBeInTheDocument();
  });

  it('Operador: o aviso e o obrigatório continuam depois de digitar o secret', async () => {
    const user = userEvent.setup();
    renderEdit(false);
    await replace(user, screen.getByLabelText(/Client ID/), 'outro-cliente');
    await typeIn(user, screen.getByLabelText(/Client secret/), 's3cr3t');

    expect(screen.getByTestId('url-change-warning').textContent).toBe(
      'Mudou o client id.' + OPERATOR_TAIL,
    );
    expect(secretLabel()).toHaveTextContent('*');
  });

  it('três itens na lista: vírgula e "e"', async () => {
    const user = userEvent.setup();
    renderEdit(false);
    await replace(
      user,
      screen.getByRole('textbox', { name: /^Url/ }),
      'https://mcp.exemplo.com/v2/mcp',
    );
    await replace(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth2.exemplo.com/oauth/token',
    );
    await replace(user, screen.getByLabelText(/Client ID/), 'outro-cliente');

    expect(screen.getByTestId('url-change-warning').textContent).toBe(
      'Mudou a Url do servidor MCP, a URL de token e o client id.' + OPERATOR_TAIL,
    );
  });

  it('Admin muda a URL de token e salva em branco: aviso do Admin, secret opcional, sem credential', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit(true);
    await replace(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth2.exemplo.com/oauth/token',
    );

    expect(screen.getByTestId('url-change-kept-warning').textContent).toBe(
      'Mudou a URL de token.' + ADMIN_TAIL,
    );
    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
    expect(secretLabel()).not.toHaveTextContent('*');
    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(onSubmit.mock.calls[0][0]).toMatchObject({
      oauthTokenUrl: 'https://auth2.exemplo.com/oauth/token',
      credential: undefined,
    });
  });

  it('Admin: o aviso some quando o secret é digitado (G6)', async () => {
    const user = userEvent.setup();
    renderEdit(true);
    await replace(user, screen.getByLabelText(/Client ID/), 'outro-cliente');
    expect(screen.getByTestId('url-change-kept-warning')).toBeInTheDocument();

    await typeIn(user, screen.getByLabelText(/Client secret/), 's3cr3t');

    expect(screen.queryByTestId('url-change-kept-warning')).not.toBeInTheDocument();
    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
  });

  it('espaço e U+00A0 no fim do client id salvo não avisam', async () => {
    const user = userEvent.setup();
    renderEdit(false);
    const clientId = screen.getByLabelText(/Client ID/);
    await typeIn(user, clientId, ' ');
    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
    fireEvent.change(clientId, { target: { value: 'buteco-agentes ' } });
    expect(screen.queryByTestId('url-change-warning')).not.toBeInTheDocument();
  });

  it('troca de Bearer para OAuth: aviso de tipo, padrões, secret obrigatório com a mensagem do tipo', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit(true, {
      name: 'Ferramentas internas',
      description: '',
      url: 'https://mcp.exemplo.com/mcp',
      authType: 'BearerToken',
    });
    await selectAuthType(user, 'OAuth \\(client credentials\\)');

    expect(screen.getByTestId('type-change-warning').textContent).toBe(
      'O tipo mudou de Bearer Token para OAuth (client credentials). Informe a credencial nova: a credencial salva era do tipo anterior e não é reaproveitada.',
    );
    expect(screen.getByRole('radio', { name: /^Header Authorization: Basic/ })).toBeChecked();
    expect(
      screen.getByRole('checkbox', { name: 'Enviar o parâmetro resource no pedido de token' }),
    ).toBeChecked();
    expect(secretLabel()).toHaveTextContent('*');
    await typeIn(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth.exemplo.com/oauth/token',
    );
    await typeIn(user, screen.getByLabelText(/Client ID/), 'buteco-agentes');
    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));

    expect(onSubmit).not.toHaveBeenCalled();
    expect(
      screen.getByText('Informe a credencial nova para o tipo OAuth (client credentials).'),
    ).toBeInTheDocument();
  });

  it('troca de OAuth para Bearer: campos e caixa somem, aviso de tipo, envio sem as chaves OAuth', async () => {
    const user = userEvent.setup();
    const { onSubmit } = renderEdit(false);
    await selectAuthType(user, 'Bearer Token');

    expect(screen.queryByLabelText(/URL de token/)).not.toBeInTheDocument();
    expect(screen.queryByTestId('oauth-token-flow-preview')).not.toBeInTheDocument();
    expect(screen.getByTestId('type-change-warning').textContent).toBe(
      'O tipo mudou de OAuth (client credentials) para Bearer Token. Informe a credencial nova: a credencial salva era do tipo anterior e não é reaproveitada.',
    );
    await typeIn(user, screen.getByLabelText(/credencial/i), 'token');
    await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));

    const sent = onSubmit.mock.calls[0][0] as Record<string, unknown>;
    expect(Object.keys(sent).filter((key) => key.startsWith('oauth'))).toEqual([]);
  });

  it('troca de OAuth para Nenhuma: aviso de que a credencial é apagada', async () => {
    const user = userEvent.setup();
    renderEdit(false);
    await selectAuthType(user, 'Nenhuma');

    expect(screen.getByTestId('credential-removal-warning').textContent).toBe(
      'Ao salvar, a credencial atual (OAuth (client credentials)) é apagada. Ela não fica guardada sem uso.',
    );
    expect(screen.queryByLabelText(/URL de token/)).not.toBeInTheDocument();
  });
});

// Tipo OAuth client credentials, teste de conexão no formulário (change
// telas-mcp-oauth-client-credentials, grupo 7; DP3 decidida em 30/11/2026).
describe('McpServerForm — OAuth client credentials, teste de conexão', () => {
  beforeEach(() => {
    vi.mocked(testUnsavedMcpServerConnection).mockReset();
    vi.mocked(testSavedMcpServerConnection).mockReset();
  });

  const OAUTH = 'OAuth \\(client credentials\\)';
  const SAVED = {
    name: 'Ferramentas internas',
    description: '',
    url: 'https://mcp.exemplo.com/mcp',
    authType: 'OAuthClientCredentials' as const,
    oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
    oauthClientId: 'buteco-agentes',
    oauthScope: 'mcp:tools',
    oauthClientAuthMethod: 'ClientSecretBasic' as const,
    oauthSendResource: true,
  };

  function renderEdit(keepsCredentialOnUrlChange: boolean) {
    return renderForm({
      mode: 'edit',
      mcpServerId: 'srv-1',
      submitLabel: 'Salvar alterações',
      keepsCredentialOnUrlChange,
      initialValues: SAVED,
    });
  }

  async function replace(
    user: ReturnType<typeof userEvent.setup>,
    input: HTMLElement,
    value: string,
  ) {
    await user.clear(input);
    await typeIn(user, input, value);
  }

  async function fillCreate(user: ReturnType<typeof userEvent.setup>) {
    await typeIn(
      user,
      screen.getByRole('textbox', { name: /^Url/ }),
      'https://mcp.exemplo.com/mcp',
    );
    await selectAuthType(user, OAUTH);
    await typeIn(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth.exemplo.com/oauth/token',
    );
    await typeIn(user, screen.getByLabelText(/Client ID/), 'buteco-agentes');
    await typeIn(user, screen.getByLabelText(/Client secret/), 's3cr3t');
  }

  it('edição sem mudança e secret em branco: testa a configuração salva, com a nota', async () => {
    vi.mocked(testSavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderEdit(false);

    expect(screen.getByTestId('saved-credential-test-note').textContent).toBe(
      'Sem digitar o client secret, o teste usa a configuração salva deste servidor, inclusive o escopo, a audiência, o envio do resource e a forma de autenticação do cliente: uma alteração neles só é testada depois de salvar.',
    );
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(
      await screen.findByText(
        'O token foi obtido e a conexão com o servidor MCP foi estabelecida.',
      ),
    ).toBeInTheDocument();
    expect(vi.mocked(testSavedMcpServerConnection).mock.calls[0][0]).toBe('srv-1');
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('Operador com a URL de token mudada e o secret em branco: teste desabilitado, com a nota, sem requisição', async () => {
    const user = userEvent.setup();
    renderEdit(false);
    await replace(
      user,
      screen.getByLabelText(/URL de token/),
      'https://auth2.exemplo.com/oauth/token',
    );

    const button = screen.getByRole('button', { name: /testar conexão/i });
    expect(button).toBeDisabled();
    expect(screen.getByTestId('blocked-test-note').textContent).toBe(
      'Para testar esta alteração, informe o client secret.',
    );
    fireEvent.click(button);
    expect(testSavedMcpServerConnection).not.toHaveBeenCalled();
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('Admin com o client id mudado e o secret em branco: teste desabilitado, com a nota do Admin', async () => {
    const user = userEvent.setup();
    renderEdit(true);
    await replace(user, screen.getByLabelText(/Client ID/), 'outro-cliente');

    expect(screen.getByRole('button', { name: /testar conexão/i })).toBeDisabled();
    expect(screen.getByTestId('blocked-test-note').textContent).toBe(
      'Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret.',
    );
  });

  it('cadastro: o teste não salvo leva os campos OAuth pelas regras de envio', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderForm();
    await fillCreate(user);
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(vi.mocked(testUnsavedMcpServerConnection).mock.calls[0][0]).toEqual({
      url: 'https://mcp.exemplo.com/mcp',
      authType: 'OAuthClientCredentials',
      credential: 's3cr3t',
      oauthTokenUrl: 'https://auth.exemplo.com/oauth/token',
      oauthClientId: 'buteco-agentes',
      oauthClientAuthMethod: 'ClientSecretBasic',
      oauthSendResource: true,
    });
  });

  it('testar sem URL de token é barrado: mensagem no campo e o aviso do protótipo, sem requisição', async () => {
    const user = userEvent.setup();
    renderForm();
    await typeIn(
      user,
      screen.getByRole('textbox', { name: /^Url/ }),
      'https://mcp.exemplo.com/mcp',
    );
    await selectAuthType(user, OAUTH);
    await typeIn(user, screen.getByLabelText(/Client ID/), 'buteco-agentes');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(
      screen.getByText('Informe a URL de token do servidor de autorização.'),
    ).toBeInTheDocument();
    expect(screen.getByTestId('connection-test-oauth-missing').textContent).toBe(
      'Corrija a URL de token e o client id antes de testar. Nenhuma requisição foi feita.',
    );
    expect(testUnsavedMcpServerConnection).not.toHaveBeenCalled();
  });

  it('URL de token malformada segue para a API, e o 400 volta ao campo com o aviso de hoje (G12)', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockRejectedValue(
      new ApiError(400, 'Validação falhou', {
        title: 'Validação falhou',
        status: 400,
        errors: {
          oauthTokenUrl: ['A URL de token precisa começar com https://.'],
          oauthScope: [
            'O escopo só pode ter caracteres visíveis, sem aspas nem barra invertida, separados por um espaço.',
          ],
        },
      }),
    );
    const user = userEvent.setup();
    renderForm();
    await typeIn(
      user,
      screen.getByRole('textbox', { name: /^Url/ }),
      'https://mcp.exemplo.com/mcp',
    );
    await selectAuthType(user, OAUTH);
    await typeIn(
      user,
      screen.getByLabelText(/URL de token/),
      'http://auth.interno.exemplo/oauth/token',
    );
    await typeIn(user, screen.getByLabelText(/Client ID/), 'buteco-agentes');
    await typeIn(user, screen.getByLabelText(/Client secret/), 's3cr3t');
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(await screen.findByTestId('connection-test-invalid')).toHaveTextContent(
      'Corrija os campos destacados antes de testar. Nenhuma conexão foi tentada.',
    );
    expect(screen.getByLabelText(/URL de token/)).toHaveAccessibleDescription(
      /A URL de token precisa começar com https:\/\//,
    );
    expect(screen.getByLabelText(/Escopo/)).toHaveAccessibleDescription(
      /O escopo só pode ter caracteres visíveis/,
    );
    expect(screen.getByTestId('connection-test-invalid')).not.toHaveTextContent('O escopo');
    expect(screen.queryByTestId('connection-test-oauth-missing')).not.toBeInTheDocument();
    expect(screen.queryByText('Falha na conexão')).not.toBeInTheDocument();
  });

  it('mudar o escopo depois de um teste limpa o resultado (G11)', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: true,
      failureReason: null,
      message: null,
    });
    const user = userEvent.setup();
    renderForm();
    await fillCreate(user);
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));
    expect(await screen.findByTestId('connection-test-result')).toBeInTheDocument();

    await typeIn(user, screen.getByLabelText(/Escopo/), 'mcp:read');

    expect(screen.queryByTestId('connection-test-result')).not.toBeInTheDocument();
  });

  it('falha OAuth no teste mostra a orientação e a mensagem da API', async () => {
    vi.mocked(testUnsavedMcpServerConnection).mockResolvedValue({
      success: false,
      failureReason: 'OAuthClientRejected',
      message:
        'O servidor de autorização auth.exemplo.com recusou o cliente (401, invalid_client). Nenhuma requisição foi feita ao servidor MCP.',
    });
    const user = userEvent.setup();
    renderForm();
    await fillCreate(user);
    await user.click(screen.getByRole('button', { name: /testar conexão/i }));

    expect(
      await screen.findByText(
        'Cliente recusado: o servidor de autorização não aceitou o client id e o secret. Confira os dois e a forma de autenticação do cliente.',
      ),
    ).toBeInTheDocument();
    expect(screen.getByTestId('connection-test-api-message')).toHaveTextContent(
      'recusou o cliente (401, invalid_client)',
    );
  });
});

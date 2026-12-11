import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { signInAsRole } from '../../../test/authFakes';
import { listAgents } from '../../agents/api/agentsApi';
import { ApiError, getHttpTool } from '../api/httpToolsApi';
import {
  createHttpToolOperation,
  operationRequestBody,
  previewHttpToolOperationDraft,
  testHttpToolOperation,
} from '../api/httpToolOperationsApi';
import { BEARER_TOOL, operationWith, renderAt } from '../test/fixtures';
import type { HttpToolOperationPreview, HttpToolOperationTestResult } from '../types/httpToolOperation';
import { keysOf, member, parseOrderedJson, stringifyOrderedJson } from '../utils/orderedJson';
import { HttpToolOperationCreatePage } from './HttpToolOperationCreatePage';

vi.mock('../api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolsApi')>();
  return { ...actual, getHttpTool: vi.fn() };
});

vi.mock('../api/httpToolOperationsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolOperationsApi')>();
  return {
    ...actual,
    createHttpToolOperation: vi.fn(),
    previewHttpToolOperationDraft: vi.fn(),
    testHttpToolOperation: vi.fn(),
  };
});

vi.mock('../../agents/api/agentsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../agents/api/agentsApi')>();
  return { ...actual, listAgents: vi.fn() };
});

const navigateMock = vi.fn();
vi.mock('react-router', async (importOriginal) => {
  const actual = await importOriginal<typeof import('react-router')>();
  return { ...actual, useNavigate: () => navigateMock };
});

vi.mock('@mantine/notifications', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@mantine/notifications')>();
  return { ...actual, notifications: { ...actual.notifications, show: vi.fn() } };
});

type User = ReturnType<typeof userEvent.setup>;

const FUNCTION_TEXT =
  '{"name":"criar_pedido","description":"Cria.","parameters":{"type":"object","properties":{"id":{"type":"string"},' +
  '"body":{"type":"object","properties":{"zeta":{"type":"string"},"10":{"type":"integer"},"alfa":{"type":"object",' +
  '"properties":{"b":{"type":"string"},"a":{"type":"string"}},"additionalProperties":false}},"additionalProperties":false}},' +
  '"required":["id","body"],"additionalProperties":false}}';

const previewOf = (functionText: string, method = 'POST'): HttpToolOperationPreview => ({
  function: parseOrderedJson(functionText),
  request: {
    method,
    url: 'https://pedidos.exemplo.test/api/pedidos/{id}',
    fixedValues: [],
    timeoutSeconds: 15,
    responseMaxCharacters: 8000,
  },
});

const GET_PREVIEW = previewOf(
  '{"name":"buscar_pedido","description":"Busca.","parameters":{"type":"object","properties":{"id":{"type":"string"}},"required":["id"],"additionalProperties":false}}',
  'GET',
);

const DELIVERED: HttpToolOperationTestResult = {
  outcome: 'Delivered',
  request: null,
  response: null,
  modelText: 'ok',
  problems: [],
  message: null,
};

function renderCreate(tool = BEARER_TOOL) {
  vi.mocked(getHttpTool).mockResolvedValue(tool);
  return renderAt('/http-tools/f1/operations/new', '/http-tools/:id/operations/new', <HttpToolOperationCreatePage />, {
    mantineEnv: 'test',
  });
}

async function selectOption(user: User, label: string | RegExp, option: string) {
  await user.click(screen.getByRole('combobox', { name: label }));
  await user.click(await screen.findByRole('option', { name: option }));
}

async function fillBasics(user: User, { method = 'GET', path = '/pedidos/{id}', name = 'buscar_pedido' } = {}) {
  await screen.findByRole('heading', { name: 'Novo endpoint' });
  if (method !== 'GET') await selectOption(user, 'Verbo', method);
  await typeIn(user, screen.getByLabelText('Path'), path);
  await typeIn(user, screen.getByLabelText(/Nome da função/), name);
  await typeIn(user, screen.getByLabelText(/Descrição para o modelo/), 'Busca um pedido.');
}

async function addPathParameter(user: User, name = 'id') {
  await user.click(screen.getByRole('button', { name: '+ parâmetro' }));
  const last = screen.getAllByLabelText(/^Nome do parâmetro/).length;
  await typeIn(user, screen.getByLabelText(`Nome do parâmetro ${last}`), name);
  await selectOption(user, `Onde vai o parâmetro ${last}`, 'Path');
}

async function addBodyField(user: User, name: string, parentLabel?: string) {
  if (parentLabel) {
    const parent = screen.getAllByTestId('body-field').find((field) => field.dataset.name === parentLabel)!;
    await user.click(within(parent).getAllByRole('button', { name: '+ campo dentro' })[0]);
  } else {
    await user.click(screen.getByRole('button', { name: '+ campo' }));
  }
  const empty = screen.getAllByLabelText(/^Nome do campo/).filter((input) => (input as HTMLInputElement).value === '');
  await typeIn(user, empty[0], name);
}

// Colar em vez de digitar: cada tecla renderiza o editor inteiro, e o teste fica caro com a CPU limitada.
async function typeIn(user: ReturnType<typeof userEvent.setup>, element: HTMLElement, text: string) {
  await user.click(element);
  await user.paste(text);
}

beforeEach(() => {
  signInAsRole('operador');
  vi.mocked(getHttpTool).mockReset();
  vi.mocked(createHttpToolOperation).mockReset();
  vi.mocked(createHttpToolOperation).mockResolvedValue(operationWith());
  vi.mocked(previewHttpToolOperationDraft).mockReset();
  vi.mocked(previewHttpToolOperationDraft).mockResolvedValue(GET_PREVIEW);
  vi.mocked(testHttpToolOperation).mockReset();
  vi.mocked(testHttpToolOperation).mockResolvedValue(DELIVERED);
  vi.mocked(listAgents).mockReset();
  vi.mocked(listAgents).mockResolvedValue([]);
  navigateMock.mockReset();
});

describe('HttpToolOperationCreatePage: formulário', () => {
  it('o cadastro sem Excluir, com o título "Novo endpoint"', async () => {
    renderCreate();

    expect(await screen.findByRole('heading', { name: 'Novo endpoint' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'O que o agente vê' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Testar' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Excluir' })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Cadastrar' })).toBeInTheDocument();
  });

  it('cadastro gravado: o POST com os campos, e a volta ao detalhe', async () => {
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user);
    await addPathParameter(user);

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    await waitFor(() => expect(createHttpToolOperation).toHaveBeenCalled());
    const [toolId, input] = vi.mocked(createHttpToolOperation).mock.calls[0];
    expect(toolId).toBe('f1');
    expect(JSON.parse(operationRequestBody(input))).toEqual({
      method: 'GET',
      path: '/pedidos/{id}',
      functionName: 'buscar_pedido',
      functionDescription: 'Busca um pedido.',
      askConfirmation: false,
      timeoutSeconds: null,
      responseMaxCharacters: null,
      parameters: [{ name: 'id', location: 'Path', type: 'String', source: 'Model', required: true }],
    });
    expect(navigateMock).toHaveBeenCalledWith('/http-tools/f1');
  });

  it('os verbos são GET, POST, PUT e PATCH, e nenhum texto fala em segurança', async () => {
    const user = userEvent.setup();
    renderCreate();
    await screen.findByRole('heading', { name: 'Novo endpoint' });

    await user.click(screen.getByRole('combobox', { name: 'Verbo' }));

    expect((await screen.findAllByRole('option')).map((option) => option.textContent)).toEqual([
      'GET',
      'POST',
      'PUT',
      'PATCH',
    ]);
    expect(document.body.textContent?.toLowerCase()).not.toMatch(/segur|seguro/);
  });

  it('as etiquetas das variáveis do path', async () => {
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user, { path: '/lojas/{lojaId}/pedidos/{id}' });
    await addPathParameter(user, 'lojaId');

    const labels = screen.getByTestId('path-variables');
    expect(labels).toHaveTextContent('{lojaId} declarado');
    expect(labels).toHaveTextContent('{id} sem parâmetro');
  });

  it('o path sempre obrigatório', async () => {
    const user = userEvent.setup();
    renderCreate();
    await screen.findByRole('heading', { name: 'Novo endpoint' });
    await addPathParameter(user);

    const required = screen.getByRole('checkbox', { name: 'Parâmetro 1 obrigatório' });
    expect(required).toBeChecked();
    expect(required).toBeDisabled();
  });

  it('a regra do nome é da API: o pedido sai, e a mensagem do campo é a do 400', async () => {
    const user = userEvent.setup();
    vi.mocked(createHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { functionName: ['O nome não pode ter "__".'] } }),
    );
    renderCreate();
    await fillBasics(user, { name: 'buscar__pedido' });

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    expect(await screen.findByText('O nome não pode ter "__".')).toBeInTheDocument();
    expect(vi.mocked(createHttpToolOperation).mock.calls[0][1].functionName).toBe('buscar__pedido');
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('o path recusado pela API no campo, sem navegar', async () => {
    const user = userEvent.setup();
    vi.mocked(createHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { path: ['O path não pode ter "..".'] } }),
    );
    renderCreate();
    await fillBasics(user, { path: '/a/../b' });

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    expect(await screen.findByText('O path não pode ter "..".')).toBeInTheDocument();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('o vazio do path, do nome e da descrição barrado antes de enviar', async () => {
    const user = userEvent.setup();
    renderCreate();
    await screen.findByRole('heading', { name: 'Novo endpoint' });

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    expect(await screen.findByText('Informe o path.')).toBeInTheDocument();
    expect(screen.getByText('Informe o nome da função.')).toBeInTheDocument();
    expect(createHttpToolOperation).not.toHaveBeenCalled();
  });

  it('os limites vazios herdam: nulos no corpo, e o padrão da Ferramenta no exemplo', async () => {
    const user = userEvent.setup();
    renderCreate({ ...BEARER_TOOL, defaultTimeoutSeconds: 20 });
    await fillBasics(user);

    expect(screen.getByLabelText('Timeout (segundos)')).toHaveAttribute('placeholder', 'Padrão da ferramenta: 20 s');
    expect(screen.getByLabelText('Limite da resposta (caracteres)')).toHaveAttribute(
      'placeholder',
      'Padrão da ferramenta: 8.000',
    );
    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    await waitFor(() => expect(createHttpToolOperation).toHaveBeenCalled());
    const input = vi.mocked(createHttpToolOperation).mock.calls[0][1];
    expect(input.timeoutSeconds).toBeNull();
    expect(input.responseMaxCharacters).toBeNull();
  });

  it('o limite fora da faixa: a mensagem da API no campo', async () => {
    const user = userEvent.setup();
    vi.mocked(createHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { timeoutSeconds: ['O timeout vai de 1 a 30 s.'] } }),
    );
    renderCreate();
    await fillBasics(user);
    await typeIn(user, screen.getByLabelText('Timeout (segundos)'), '31');

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    expect(await screen.findByText('O timeout vai de 1 a 30 s.')).toBeInTheDocument();
    expect(vi.mocked(createHttpToolOperation).mock.calls[0][1].timeoutSeconds).toBe(31);
  });

  it('a confirmação com o rótulo e a ajuda, sem dizer que trava', async () => {
    renderCreate();
    await screen.findByRole('heading', { name: 'Novo endpoint' });

    expect(
      screen.getByLabelText('Incluir na descrição: pedir confirmação ao contato antes de chamar'),
    ).toBeInTheDocument();
    expect(screen.getByText('O modelo pode ignorar; não é uma trava.')).toBeInTheDocument();
    expect(document.body.textContent).not.toMatch(/impede a chamada|bloqueia a chamada/);
  });
});

describe('HttpToolOperationCreatePage: body (D3, D4)', () => {
  // A ordem do body preservada da tela até a prévia, com uma chave numérica (#348).
  it('a ordem da árvore no corpo da prévia, e o JSON mostrado na ordem da resposta', async () => {
    const user = userEvent.setup();
    vi.mocked(previewHttpToolOperationDraft).mockResolvedValue(previewOf(FUNCTION_TEXT));
    renderCreate();
    await fillBasics(user, { method: 'POST' });
    await addBodyField(user, 'zeta');
    await addBodyField(user, '10');
    await addBodyField(user, 'alfa');
    await selectOption(user, 'Tipo do campo alfa', 'object');
    await addBodyField(user, 'b', 'alfa');
    await addBodyField(user, 'a', 'alfa');

    await user.click(screen.getByRole('button', { name: 'O que o agente vê' }));

    await waitFor(() => expect(previewHttpToolOperationDraft).toHaveBeenCalled());
    const body = vi.mocked(previewHttpToolOperationDraft).mock.calls[0][1].body;
    expect(keysOf(member(body, 'properties'))).toEqual(['zeta', '10', 'alfa']);
    expect(keysOf(member(member(member(body, 'properties'), 'alfa'), 'properties'))).toEqual(['b', 'a']);
    expect(await screen.findByTestId('agent-view-function')).toHaveTextContent(
      stringifyOrderedJson(parseOrderedJson(FUNCTION_TEXT), 2).replace(/\s+/g, ' '),
      { normalizeWhitespace: true },
    );
  });

  it('remover um object remove os campos dentro dele', async () => {
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user, { method: 'POST' });
    await addBodyField(user, 'pai');
    await selectOption(user, 'Tipo do campo pai', 'object');
    await addBodyField(user, 'a', 'pai');
    await addBodyField(user, 'b', 'pai');
    await addBodyField(user, 'outro');

    await user.click(screen.getByRole('button', { name: 'Remover o campo pai' }));
    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    await waitFor(() => expect(createHttpToolOperation).toHaveBeenCalled());
    expect(keysOf(member(vi.mocked(createHttpToolOperation).mock.calls[0][1].body, 'properties'))).toEqual(['outro']);
  });

  // GUARDA G121: reprova com o body enviado num GET.
  it('trocar para GET esconde o Body, e o corpo sai sem body', async () => {
    const user = userEvent.setup();
    renderCreate();
    await fillBasics(user, { method: 'POST' });
    await addBodyField(user, 'zeta');
    await selectOption(user, 'Verbo', 'GET');

    expect(screen.queryByTestId('section-body')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    await waitFor(() => expect(createHttpToolOperation).toHaveBeenCalled());
    expect(JSON.parse(operationRequestBody(vi.mocked(createHttpToolOperation).mock.calls[0][1]))).not.toHaveProperty('body');
  });

  it('o 400 em body no alto da seção', async () => {
    const user = userEvent.setup();
    vi.mocked(createHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { body: ['body.itens: o array precisa de items.'] } }),
    );
    renderCreate();
    await fillBasics(user, { method: 'POST' });
    await addBodyField(user, 'itens');

    await user.click(screen.getByRole('button', { name: 'Cadastrar' }));

    expect(await screen.findByTestId('body-error')).toHaveTextContent('body.itens: o array precisa de items.');
  });
});

describe('HttpToolOperationCreatePage: "O que o agente vê" (D7, D8)', () => {
  // GUARDA G118: reprova com a prévia montada no cliente, sem chamar a rota.
  it('o rascunho vai à rota da prévia, e o modal mostra a resposta, o resumo e a nota', async () => {
    const user = userEvent.setup();
    vi.mocked(previewHttpToolOperationDraft).mockResolvedValue({
      ...GET_PREVIEW,
      request: {
        ...GET_PREVIEW.request,
        fixedValues: [{ name: 'api_key', location: 'Query', value: '********', secret: true }],
      },
    });
    renderCreate();
    await fillBasics(user);
    await addPathParameter(user);

    await user.click(screen.getByRole('button', { name: 'O que o agente vê' }));

    await waitFor(() => expect(previewHttpToolOperationDraft).toHaveBeenCalled());
    expect(vi.mocked(previewHttpToolOperationDraft).mock.calls[0][1].functionName).toBe('buscar_pedido');
    expect(await screen.findByTestId('agent-view-function')).toHaveTextContent('"name": "buscar_pedido"');
    expect(screen.getByTestId('agent-view-function')).not.toHaveTextContent('api_key');
    expect(screen.getByTestId('agent-view-summary')).toHaveTextContent('Parâmetros do modelo1');
    expect(screen.getByTestId('agent-view-fixed-value')).toHaveTextContent('********');
    expect(screen.getByTestId('agent-view-stays')).toHaveTextContent('https://pedidos.exemplo.test/api/pedidos/{id}');
    expect(screen.getByTestId('agent-view-credential')).toHaveTextContent('Bearer Token');
    expect(screen.getByTestId('agent-view-note')).toHaveTextContent(
      'A função só chega ao agente com o endpoint vinculado, a Ferramenta ativa',
    );
    expect(document.body.textContent).not.toMatch(/está no agente/);
  });

  it('a prévia de rascunho inválido: o modal não abre, e o erro vai ao campo', async () => {
    const user = userEvent.setup();
    vi.mocked(previewHttpToolOperationDraft).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { path: ['O path é inválido.'] } }),
    );
    renderCreate();
    await fillBasics(user);

    await user.click(screen.getByRole('button', { name: 'O que o agente vê' }));

    expect(await screen.findByText('O path é inválido.')).toBeInTheDocument();
    expect(screen.getByTestId('operation-form-alert')).toHaveTextContent(
      'Corrija os campos destacados. A prévia não foi gerada.',
    );
    expect(screen.queryByTestId('agent-view-function')).not.toBeInTheDocument();
  });
});

describe('HttpToolOperationCreatePage: "Testar" (D7)', () => {
  async function openTest(user: User, method: string) {
    vi.mocked(previewHttpToolOperationDraft).mockResolvedValue(
      method === 'GET' ? GET_PREVIEW : previewOf(FUNCTION_TEXT),
    );
    renderCreate();
    await fillBasics(user, { method });
    await user.click(screen.getByRole('button', { name: 'Testar' }));
    return screen.findByRole('button', { name: 'Executar' });
  }

  // GUARDA G116: reprova com "Executar" habilitado num POST sem a caixa.
  it('POST sem a caixa: Executar desabilitado e nenhuma chamada ao teste', async () => {
    const user = userEvent.setup();
    const execute = await openTest(user, 'POST');
    await typeIn(user, screen.getByLabelText('Argumento id'), '42');

    expect(screen.getByTestId('side-effects-warning')).toHaveTextContent(
      'Este teste chama a API de verdade com o verbo POST. Ela pode criar, alterar ou apagar dados.',
    );
    expect(execute).toBeDisabled();
    await user.click(execute);
    expect(testHttpToolOperation).not.toHaveBeenCalled();
  });

  it('POST com a caixa: o teste com confirmSideEffects true, os argumentos na ordem e o rascunho', async () => {
    const user = userEvent.setup();
    const execute = await openTest(user, 'POST');
    await typeIn(user, screen.getByLabelText('Argumento id'), '42');
    await typeIn(user, screen.getByLabelText('Argumento body.zeta'), 'z');
    await typeIn(user, screen.getByLabelText('Argumento body.10'), '7');

    await user.click(screen.getByRole('checkbox', { name: 'Entendo que esta chamada cria ou altera dados de verdade' }));
    await user.click(execute);

    await waitFor(() => expect(testHttpToolOperation).toHaveBeenCalled());
    const [toolId, operationId, request] = vi.mocked(testHttpToolOperation).mock.calls[0];
    expect([toolId, operationId]).toEqual(['f1', undefined]);
    expect(request.confirmSideEffects).toBe(true);
    expect(Object.keys(request)).toEqual(['operation', 'arguments', 'confirmSideEffects']);
    expect(stringifyOrderedJson(request.arguments)).toBe('{"id":"42","body":{"zeta":"z","10":7}}');
    expect(request.operation.functionName).toBe('buscar_pedido');
  });

  // GUARDA G117: reprova com confirmSideEffects sempre true.
  it('GET: sem aviso nem caixa, Executar habilitado, e confirmSideEffects false', async () => {
    const user = userEvent.setup();
    const execute = await openTest(user, 'GET');

    expect(screen.queryByTestId('side-effects-warning')).not.toBeInTheDocument();
    expect(screen.queryByRole('checkbox', { name: /Entendo que esta chamada/ })).not.toBeInTheDocument();
    expect(execute).toBeEnabled();
    await user.click(execute);

    await waitFor(() => expect(testHttpToolOperation).toHaveBeenCalled());
    expect(vi.mocked(testHttpToolOperation).mock.calls[0][2].confirmSideEffects).toBe(false);
  });

  it('a caixa começa desmarcada a cada abertura', async () => {
    const user = userEvent.setup();
    await openTest(user, 'POST');
    await user.click(screen.getByRole('checkbox', { name: /Entendo que esta chamada/ }));
    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Executar' })).not.toBeInTheDocument());

    await user.click(screen.getByRole('button', { name: 'Testar' }));

    expect(await screen.findByRole('checkbox', { name: /Entendo que esta chamada/ })).not.toBeChecked();
    expect(screen.getByRole('button', { name: 'Executar' })).toBeDisabled();
  });

  it('argumentos em JSON', async () => {
    const user = userEvent.setup();
    const execute = await openTest(user, 'GET');
    await user.click(screen.getByText('JSON'));
    const textarea = screen.getByLabelText('Argumentos em JSON');
    await user.clear(textarea);
    await typeIn(user, textarea, '{"id": "42"}');

    await user.click(execute);

    await waitFor(() => expect(testHttpToolOperation).toHaveBeenCalled());
    expect(stringifyOrderedJson(vi.mocked(testHttpToolOperation).mock.calls[0][2].arguments)).toBe('{"id":"42"}');
  });

  it('argumento inválido aponta o campo do formulário', async () => {
    const user = userEvent.setup();
    vi.mocked(testHttpToolOperation).mockResolvedValue({
      ...DELIVERED,
      outcome: 'InvalidArguments',
      modelText: 'Argumentos inválidos.',
      problems: [{ path: 'body.zeta', rule: 'no máximo 10 caracteres' }],
    });
    const execute = await openTest(user, 'POST');
    await user.click(screen.getByRole('checkbox', { name: /Entendo que esta chamada/ }));

    await user.click(execute);

    expect(await screen.findByText('Nenhuma requisição enviada')).toBeInTheDocument();
    expect(screen.getByLabelText('Argumento body.zeta')).toHaveAccessibleDescription(
      expect.stringContaining('no máximo 10 caracteres'),
    );
  });

  it('o resultado some quando os argumentos mudam', async () => {
    const user = userEvent.setup();
    const execute = await openTest(user, 'GET');
    await user.click(execute);
    expect(await screen.findByTestId('operation-test-result')).toBeInTheDocument();

    await typeIn(user, screen.getByLabelText('Argumento id'), '1');

    expect(screen.queryByTestId('operation-test-result')).not.toBeInTheDocument();
  });

  it('o 400 em operation.* fecha o modal e leva o erro ao editor, sem o prefixo', async () => {
    const user = userEvent.setup();
    vi.mocked(testHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { 'operation.path': ['O path é inválido.'] } }),
    );
    const execute = await openTest(user, 'GET');

    await user.click(execute);

    expect(await screen.findByText('O path é inválido.')).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Executar' })).not.toBeInTheDocument());
    expect(screen.getByLabelText('Path')).toHaveAccessibleDescription(expect.stringContaining('O path é inválido.'));
  });

  it('a falha da chamada: a mensagem genérica no modal', async () => {
    const user = userEvent.setup();
    vi.mocked(testHttpToolOperation).mockRejectedValue(new ApiError(500, 'erro'));
    const execute = await openTest(user, 'GET');

    await user.click(execute);

    expect(await screen.findByTestId('operation-test-failure')).toHaveTextContent(
      'Não foi possível executar o teste. Tente novamente.',
    );
  });
});

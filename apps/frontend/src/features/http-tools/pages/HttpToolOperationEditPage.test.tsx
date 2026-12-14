import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { signInAsRole } from '../../../test/authFakes';
import { listAgents } from '../../agents/api/agentsApi';
import { ApiError, getHttpTool } from '../api/httpToolsApi';
import {
  deleteHttpToolOperation,
  getHttpToolOperation,
  operationRequestBody,
  previewHttpToolOperationDraft,
  testHttpToolOperation,
  updateHttpToolOperation,
} from '../api/httpToolOperationsApi';
import fixtureText from '../test/operationPutSecretKept.json?raw';
import { BEARER_TOOL, agentWith, operationWith, renderAt, secretParam, param } from '../test/fixtures';
import type { HttpToolOperation, HttpToolOperationInput } from '../types/httpToolOperation';
import { keysOf, member, parseOrderedJson } from '../utils/orderedJson';
import { HttpToolOperationEditPage } from './HttpToolOperationEditPage';

vi.mock('../api/httpToolsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolsApi')>();
  return { ...actual, getHttpTool: vi.fn() };
});

vi.mock('../api/httpToolOperationsApi', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/httpToolOperationsApi')>();
  return {
    ...actual,
    getHttpToolOperation: vi.fn(),
    updateHttpToolOperation: vi.fn(),
    deleteHttpToolOperation: vi.fn(),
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

const PREVIEW = {
  function: parseOrderedJson(
    '{"name":"buscar_pedido","description":"Busca.","parameters":{"type":"object","properties":{"id":{"type":"string"}},"required":["id"],"additionalProperties":false}}',
  ),
  request: {
    method: 'GET',
    url: 'https://pedidos.exemplo.test/api/pedidos/{id}',
    fixedValues: [{ name: 'api_key', location: 'Query' as const, value: '********', secret: true }],
    timeoutSeconds: 15,
    responseMaxCharacters: 8000,
  },
};

function renderEdit(operation: HttpToolOperation = operationWith()) {
  vi.mocked(getHttpTool).mockResolvedValue(BEARER_TOOL);
  vi.mocked(getHttpToolOperation).mockResolvedValue(operation);
  return renderAt(
    `/http-tools/f1/operations/${operation.id}/edit`,
    '/http-tools/:id/operations/:operationId/edit',
    <HttpToolOperationEditPage />,
  );
}

const sentInput = () => vi.mocked(updateHttpToolOperation).mock.calls[0][2];
const sentParameter = (input: HttpToolOperationInput, name: string) =>
  input.parameters.find((parameter) => parameter.name === name)!;

async function changeDescription(user: ReturnType<typeof userEvent.setup>, text: string) {
  const description = await screen.findByLabelText(/Descrição para o modelo/);
  await user.clear(description);
  await typeIn(user, description, text);
}

// Colar em vez de digitar: cada tecla renderiza o editor inteiro, e o teste fica caro com a CPU limitada.
async function typeIn(user: ReturnType<typeof userEvent.setup>, element: HTMLElement, text: string) {
  await user.click(element);
  await user.paste(text);
}

beforeEach(() => {
  signInAsRole('operador');
  vi.mocked(getHttpTool).mockReset();
  vi.mocked(getHttpToolOperation).mockReset();
  vi.mocked(updateHttpToolOperation).mockReset();
  vi.mocked(updateHttpToolOperation).mockImplementation(async (_, __, input) =>
    operationWith({ functionName: input.functionName }),
  );
  vi.mocked(deleteHttpToolOperation).mockReset();
  vi.mocked(previewHttpToolOperationDraft).mockReset();
  vi.mocked(previewHttpToolOperationDraft).mockResolvedValue(PREVIEW);
  vi.mocked(testHttpToolOperation).mockReset();
  vi.mocked(listAgents).mockReset();
  vi.mocked(listAgents).mockResolvedValue([
    agentWith('a', 'Atendimento', [{ id: 'f1', operationIds: ['o1'] }]),
    agentWith('b', 'Vendas', [{ id: 'f1', operationIds: ['o1', 'o2'] }]),
  ]);
  navigateMock.mockReset();
});

describe('HttpToolOperationEditPage: cabeçalho e formulário', () => {
  it('as ações do cabeçalho à direita e as do formulário no fim', async () => {
    renderEdit();

    expect(await screen.findByRole('heading', { name: 'buscar_pedido' })).toBeInTheDocument();
    const header = screen.getByRole('button', { name: 'O que o agente vê' }).parentElement!;
    expect([...header.querySelectorAll('button')].map((button) => button.textContent)).toEqual([
      'O que o agente vê',
      'Testar',
      'Excluir',
    ]);
    const submit = screen.getByRole('button', { name: 'Salvar' });
    expect([...submit.parentElement!.querySelectorAll('button')].map((button) => button.textContent)).toEqual([
      'Salvar',
      'Cancelar',
    ]);
    expect(screen.getByRole('link', { name: /Pedidos/ })).toHaveAttribute('href', '/http-tools/f1');
  });

  it('as seções na ordem, sem Body num GET', async () => {
    renderEdit();

    await screen.findByRole('heading', { name: 'buscar_pedido' });
    const sections = screen.getAllByTestId(/^section-/).map((section) => section.dataset.testid);
    expect(sections).toEqual(['section-request', 'section-function', 'section-parameters', 'section-limits']);
  });

  it('Cancelar volta ao detalhe sem requisição', async () => {
    const user = userEvent.setup();
    renderEdit();
    await changeDescription(user, 'Outra.');

    await user.click(screen.getByRole('button', { name: 'Cancelar' }));

    expect(navigateMock).toHaveBeenCalledWith('/http-tools/f1');
    expect(updateHttpToolOperation).not.toHaveBeenCalled();
  });

  it('a Ferramenta inativa continua editável', async () => {
    const user = userEvent.setup();
    vi.mocked(getHttpTool).mockResolvedValue({ ...BEARER_TOOL, isActive: false });
    vi.mocked(getHttpToolOperation).mockResolvedValue(operationWith());
    renderAt('/http-tools/f1/operations/o1/edit', '/http-tools/:id/operations/:operationId/edit', <HttpToolOperationEditPage />);
    await changeDescription(user, 'Outra.');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    expect(navigateMock).toHaveBeenCalledWith('/http-tools/f1');
  });

  it('a ordem do body lida da API, e o PUT sem mudança a envia igual', async () => {
    const user = userEvent.setup();
    const body = parseOrderedJson(
      '{"type":"object","properties":{"zeta":{"type":"string"},"10":{"type":"integer"},"alfa":{"type":"boolean"}}}',
    );
    renderEdit(operationWith({ method: 'POST', path: '/pedidos', parameters: [], body }));

    await screen.findByRole('heading', { name: 'buscar_pedido' });
    expect(screen.getAllByTestId('body-field').map((field) => field.dataset.name)).toEqual(['zeta', '10', 'alfa']);
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    expect(keysOf(member(sentInput().body, 'properties'))).toEqual(['zeta', '10', 'alfa']);
    expect(operationRequestBody(sentInput())).toContain('"properties":{"zeta":{"type":"string"},"10":');
  });

  it('o body que a árvore não representa: a nota, e o PUT envia como leu', async () => {
    const user = userEvent.setup();
    const body = parseOrderedJson('{"type":"object","properties":{"a":{"type":"string","format":"email"}}}');
    renderEdit(operationWith({ method: 'POST', path: '/pedidos', parameters: [], body }));

    expect(
      await screen.findByText('Este body tem uma forma que o editor não representa. Edite pela API.'),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    expect(sentInput().body).toEqual(body);
  });
});

describe('HttpToolOperationEditPage: segredo gravado (D5)', () => {
  // A01: o cenário do dono; a outra metade é o HttpToolOperationSecretKeptWireAgreementTests do apps/api, que envia
  // este mesmo fixture e confere pela rota de teste que o segredo continua valendo.
  it('editar só a descrição mantém o segredo: o PUT é o fixture do acordo A8, chave a chave', async () => {
    const user = userEvent.setup();
    renderEdit();
    await changeDescription(user, 'Busca um pedido pelo número, com o status.');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    expect(screen.queryByText('Descartar valor secreto?')).not.toBeInTheDocument();
    const wire = operationRequestBody(sentInput());
    expect(JSON.stringify(JSON.parse(wire))).toBe(JSON.stringify(JSON.parse(fixtureText)));
    expect(sentParameter(sentInput(), 'api_key')).not.toHaveProperty('fixedValue');
  });

  it('o campo do secreto vazio, em password, com a nota', async () => {
    renderEdit();

    const field = await screen.findByLabelText('Valor fixo do parâmetro 2');
    expect(field).toHaveValue('');
    expect(field).toHaveAttribute('type', 'password');
    expect(screen.getByText('Gravado · digite para trocar')).toBeInTheDocument();
  });

  // GUARDA G131 (no editor): reprova com o digitado e apagado enviado como fixedValue "".
  it('digitado e apagado volta a manter', async () => {
    const user = userEvent.setup();
    renderEdit();
    const field = await screen.findByLabelText('Valor fixo do parâmetro 2');
    await typeIn(user, field, 'abc');
    await user.clear(field);

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    expect(sentParameter(sentInput(), 'api_key')).not.toHaveProperty('fixedValue');
  });

  it('trocar envia o valor digitado, sem aviso', async () => {
    const user = userEvent.setup();
    renderEdit();
    await typeIn(user, await screen.findByLabelText('Valor fixo do parâmetro 2'), 'segredo-novo');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    expect(sentParameter(sentInput(), 'api_key')).toMatchObject({ secret: true, fixedValue: 'segredo-novo' });
  });

  // GUARDA G130: reprova com o descarte salvando direto, sem o aviso.
  it.each([
    ['desmarcar Secreto', async (user: ReturnType<typeof userEvent.setup>) =>
      user.click(screen.getByRole('checkbox', { name: 'Parâmetro 2 secreto' }))],
    ['trocar para Modelo', async (user: ReturnType<typeof userEvent.setup>) =>
      user.click(within(screen.getByTestId('parameter-row-1')).getByText('Modelo'))],
    ['remover a linha', async (user: ReturnType<typeof userEvent.setup>) =>
      user.click(screen.getByRole('button', { name: 'Remover o parâmetro 2' }))],
  ])('%s abre o aviso antes do PUT, e Voltar não envia', async (_, discard) => {
    const user = userEvent.setup();
    renderEdit();
    await screen.findByLabelText('Valor fixo do parâmetro 2');
    await discard(user);

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByText('Descartar valor secreto?')).toBeInTheDocument();
    expect(screen.getByTestId('discarded-secrets')).toHaveTextContent('api_key (Query)');
    expect(screen.getByText('O valor gravado será apagado ao salvar e não volta.')).toBeInTheDocument();
    expect(updateHttpToolOperation).not.toHaveBeenCalled();

    await user.click(screen.getByRole('button', { name: 'Voltar' }));

    await waitFor(() => expect(screen.queryByText('Descartar valor secreto?')).not.toBeInTheDocument());
    expect(updateHttpToolOperation).not.toHaveBeenCalled();
  });

  it('Descartar e salvar envia o parâmetro como Modelo', async () => {
    const user = userEvent.setup();
    renderEdit();
    await screen.findByLabelText('Valor fixo do parâmetro 2');
    await user.click(within(screen.getByTestId('parameter-row-1')).getByText('Modelo'));
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await user.click(await screen.findByRole('button', { name: 'Descartar e salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    const apiKey = sentParameter(sentInput(), 'api_key');
    expect(apiKey.source).toBe('Model');
    expect(apiKey).not.toHaveProperty('fixedValue');
    expect(apiKey).not.toHaveProperty('secret');
  });

  it('remarcar Secreto antes de salvar volta a manter, sem aviso', async () => {
    const user = userEvent.setup();
    renderEdit();
    const secret = await screen.findByRole('checkbox', { name: 'Parâmetro 2 secreto' });
    await user.click(secret);
    await user.click(screen.getByRole('checkbox', { name: 'Parâmetro 2 secreto' }));

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(updateHttpToolOperation).toHaveBeenCalled());
    expect(screen.queryByText('Descartar valor secreto?')).not.toBeInTheDocument();
    expect(sentParameter(sentInput(), 'api_key')).not.toHaveProperty('fixedValue');
  });

  it('o segredo nunca exibido: editor, "O que o agente vê" e "Testar"', async () => {
    const user = userEvent.setup();
    // A API nunca manda o valor; a sentinela prova que, se mandasse, nenhuma tela o mostraria.
    const leaked = operationWith({
      parameters: [param('id', { location: 'Path', required: true }), { ...secretParam('api_key'), fixedValue: 'SENTINELA-SEGREDO' }],
    });
    renderEdit(leaked);
    await screen.findByText('Gravado · digite para trocar');

    await user.click(screen.getByRole('button', { name: 'O que o agente vê' }));
    expect(await screen.findByTestId('agent-view-fixed-value')).toHaveTextContent('********');
    expect(document.body.innerHTML).not.toContain('SENTINELA-SEGREDO');
    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByTestId('agent-view-fixed-value')).not.toBeInTheDocument());
    await user.click(screen.getByRole('button', { name: 'Testar' }));
    await screen.findByRole('button', { name: 'Executar' });

    expect(document.body.innerHTML).not.toContain('SENTINELA-SEGREDO');
  });

  it('o secreto renomeado sem valor: a mensagem da API na célula', async () => {
    const user = userEvent.setup();
    vi.mocked(updateHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { 'parameters[1].fixedValue': ['Informe o valor secreto.'] } }),
    );
    renderEdit();
    const name = await screen.findByLabelText('Nome do parâmetro 2');
    await user.clear(name);
    await typeIn(user, name, 'key');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByText('Informe o valor secreto.')).toBeInTheDocument();
    expect(screen.getByLabelText('Valor fixo do parâmetro 2')).toHaveAccessibleDescription(
      expect.stringContaining('Informe o valor secreto.'),
    );
    expect(navigateMock).not.toHaveBeenCalled();
  });
});

describe('HttpToolOperationEditPage: erros da API', () => {
  // GUARDA G119: reprova com o 400 de functionName só como notificação genérica.
  it('renomear com colisão mostra os agentes no campo do nome, e a tela continua com os valores', async () => {
    const user = userEvent.setup();
    const message =
      'O nome criar_pedido já é de uma função de outra Ferramenta em agentes que usam esta operação: Atendimento (Pedidos), Vendas (Pedidos).';
    vi.mocked(updateHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { functionName: [message] } }),
    );
    renderEdit();
    const name = await screen.findByLabelText(/Nome da função/);
    await user.clear(name);
    await typeIn(user, name, 'criar_pedido');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByText(message)).toBeInTheDocument();
    expect(screen.getByLabelText(/Nome da função/)).toHaveValue('criar_pedido');
    expect(screen.getByTestId('operation-form-alert')).toHaveTextContent('Corrija os campos destacados.');
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('o 409 no aviso do formulário pelo title', async () => {
    const user = userEvent.setup();
    const title = 'Esta Ferramenta já tem uma função com este nome.';
    vi.mocked(updateHttpToolOperation).mockRejectedValue(new ApiError(409, title, { title, status: 409 }));
    renderEdit();
    await changeDescription(user, 'Outra.');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByTestId('operation-form-alert')).toHaveTextContent(title);
    expect(navigateMock).not.toHaveBeenCalled();
  });

  it('a chave sem campo no aviso, com a mensagem', async () => {
    const user = userEvent.setup();
    vi.mocked(updateHttpToolOperation).mockRejectedValue(
      new ApiError(400, 'x', { status: 400, errors: { parameters: ['No máximo 30 parâmetros.'] } }),
    );
    renderEdit();
    await changeDescription(user, 'Outra.');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByTestId('operation-form-alert')).toHaveTextContent('No máximo 30 parâmetros.');
  });

  it('o 403 como o aviso da ação', async () => {
    const user = userEvent.setup();
    vi.mocked(updateHttpToolOperation).mockRejectedValue(new ApiError(403, 'Forbidden'));
    renderEdit();
    await changeDescription(user, 'Outra.');

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByText('Você não tem permissão para esta ação.', { exact: false })).toBeInTheDocument();
    expect(navigateMock).not.toHaveBeenCalled();
  });
});

describe('HttpToolOperationEditPage: exclusão (D2)', () => {
  it('Excluir abre o modal com os agentes, sem requisição', async () => {
    const user = userEvent.setup();
    renderEdit();

    await user.click(await screen.findByRole('button', { name: 'Excluir' }));

    expect(await screen.findByTestId('delete-affected-agents')).toHaveTextContent('Afeta 2 agentes: Atendimento, Vendas');
    expect(screen.getByText(/deixa de existir e sai de todos os agentes que a usam/)).toBeInTheDocument();
    expect(deleteHttpToolOperation).not.toHaveBeenCalled();
  });

  it('Cancelar fecha sem DELETE', async () => {
    const user = userEvent.setup();
    renderEdit();
    await user.click(await screen.findByRole('button', { name: 'Excluir' }));
    const dialog = await screen.findByRole('dialog');

    await user.click(within(dialog).getByRole('button', { name: 'Cancelar' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(deleteHttpToolOperation).not.toHaveBeenCalled();
  });

  // GUARDA G129: reprova com o DELETE enviado sem o modal.
  it('Excluir no modal envia o DELETE, notifica e volta ao detalhe', async () => {
    const user = userEvent.setup();
    vi.mocked(deleteHttpToolOperation).mockResolvedValue(undefined);
    renderEdit();
    await user.click(await screen.findByRole('button', { name: 'Excluir' }));
    expect(deleteHttpToolOperation).not.toHaveBeenCalled();

    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Excluir' }));

    await waitFor(() => expect(deleteHttpToolOperation).toHaveBeenCalledWith('f1', 'o1'));
    expect(navigateMock).toHaveBeenCalledWith('/http-tools/f1');
  });

  it('com GET /agents em falha, o modal diz que não conferiu', async () => {
    const user = userEvent.setup();
    vi.mocked(listAgents).mockRejectedValue(new ApiError(500, 'erro'));
    renderEdit();

    await user.click(await screen.findByRole('button', { name: 'Excluir' }));

    expect(await screen.findByTestId('delete-agents-unknown')).toHaveTextContent(
      'Não foi possível conferir os agentes que usam este endpoint.',
    );
  });

  it('a falha do DELETE notifica e continua na edição', async () => {
    const user = userEvent.setup();
    vi.mocked(deleteHttpToolOperation).mockRejectedValue(new ApiError(500, 'erro'));
    renderEdit();
    await user.click(await screen.findByRole('button', { name: 'Excluir' }));

    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Excluir' }));

    await waitFor(() => expect(deleteHttpToolOperation).toHaveBeenCalled());
    expect(navigateMock).not.toHaveBeenCalled();
    expect(screen.getByRole('heading', { name: 'buscar_pedido' })).toBeInTheDocument();
  });
});

describe('HttpToolOperationEditPage: teste sobre a salva', () => {
  it('o teste da edição vai à rota da operação salva, com o secreto sem fixedValue', async () => {
    const user = userEvent.setup();
    vi.mocked(testHttpToolOperation).mockResolvedValue({
      outcome: 'Delivered',
      request: null,
      response: null,
      modelText: 'ok',
      problems: [],
      message: null,
    });
    renderEdit();
    await user.click(await screen.findByRole('button', { name: 'Testar' }));

    await user.click(await screen.findByRole('button', { name: 'Executar' }));

    await waitFor(() => expect(testHttpToolOperation).toHaveBeenCalled());
    const [toolId, operationId, request] = vi.mocked(testHttpToolOperation).mock.calls[0];
    expect([toolId, operationId]).toEqual(['f1', 'o1']);
    expect(sentParameter(request.operation, 'api_key')).not.toHaveProperty('fixedValue');
  });
});

import { describe, expect, it } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {
  ANTHROPIC,
  ANTHROPIC_VENDOR,
  CURATED,
  CURATED_LIST,
  GEMINI_SEM_CHAVE,
  OPENAI,
  OPENAI_VENDOR,
  curationProblem,
  enableRoute,
  fakeModelsApi,
  retireRoute,
  vendorError,
  vendorRoute,
  type FakeReply,
} from '../test/fixtures';
import { renderModels } from '../test/renderModels';
import type { CuratedProvider } from '../types';

// Spec `llm-model-curation-ui` (change telas-curadoria-modelos), contra o quadro
// `ModelosProvedores.dc.html` (versão `1795578020-1055`): um caso por estado dos tweaks `carga`,
// `painel`, `fornecedor`, `retirar`, `chaveGemini`, `anthropicSemModelos` e `geminiSemModelos`,
// e os fluxos decididos pelo dono sem quadro (409, 404 model-not-enabled, 403).

const card = (nome: string) => screen.getByRole('region', { name: nome });
const findCard = (nome: string) => screen.findByRole('region', { name: nome });
const painel = (provider: string) => screen.getByTestId(`vendor-panel-${provider}`);
const linha = (id: string) => screen.getByText(id, { selector: 'td p' }).closest('tr')!;
const ordemDosModelos = (nome: string) =>
  within(card(nome))
    .getAllByRole('row')
    .slice(1)
    .map((tr) => tr.querySelector('td p')?.textContent)
    .filter(Boolean);

function deferred() {
  let resolve!: (reply: FakeReply) => void;
  const promise = new Promise<FakeReply>((r) => {
    resolve = r;
  });
  return { promise, resolve };
}

async function abrirPainel(nome: string) {
  const user = userEvent.setup();
  await user.click(within(await findCard(nome)).getByRole('button', { name: 'Habilitar modelo' }));
  return user;
}

describe('ModelsPage — carga', () => {
  it('carga=ok: um cartão por provedor, na ordem do servidor, com selo, contagem e rodapé', async () => {
    fakeModelsApi({ [CURATED]: { status: 200, body: CURATED_LIST } });

    renderModels();

    expect(await screen.findByRole('heading', { name: 'Modelos', level: 2 })).toBeInTheDocument();
    expect(
      screen.getByText(
        'Os modelos que cada provedor oferece aos agentes desta instalação. Um agente só pode usar um modelo habilitado aqui.',
      ),
    ).toBeInTheDocument();
    const cartoes = await screen.findAllByRole('region');
    expect(cartoes.map((c) => c.getAttribute('aria-label'))).toEqual(['OpenAI', 'Anthropic', 'Gemini']);
    expect(within(card('OpenAI')).getByText('Chave configurada')).toBeInTheDocument();
    expect(within(card('Gemini')).getByText('Sem chave no ambiente')).toBeInTheDocument();

    expect(within(card('OpenAI')).getByText('Modelo habilitado')).toBeInTheDocument();
    expect(within(card('OpenAI')).getByText('Agentes que usam')).toBeInTheDocument();
    expect(within(linha('gpt-5.6-luna')).getByText('Nenhum')).toBeInTheDocument();
    expect(within(linha('gpt-5.6-sol')).getByText('6 agentes')).toBeInTheDocument();
    expect(within(linha('gemini-3.6-flash')).getByText('1 agente')).toBeInTheDocument();
    expect(
      screen.getByText(/^Retirar um modelo não altera os agentes que o usam/),
    ).toBeInTheDocument();
  });

  it('carga=carregando', async () => {
    fakeModelsApi({ [CURATED]: () => new Promise<FakeReply>(() => {}) });

    renderModels();

    expect(await screen.findByText('Carregando os modelos…')).toBeInTheDocument();
  });

  it('carga=erro: o aviso e "Tentar de novo", que relê', async () => {
    const api = fakeModelsApi({
      [CURATED]: [{ status: 500, problem: 'falhou' }, { status: 200, body: CURATED_LIST }],
    });
    const user = userEvent.setup();

    renderModels();

    expect(
      await screen.findByText(
        'Não foi possível carregar os modelos agora. Os agentes continuam funcionando com a lista que já estava habilitada.',
      ),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Tentar de novo' }));
    expect(await findCard('OpenAI')).toBeInTheDocument();
    expect(api.calls(CURATED)).toHaveLength(2);
  });

  it('403 na carga: acesso negado', async () => {
    fakeModelsApi({ [CURATED]: { status: 403 } });

    renderModels();

    expect(await screen.findByText('Você não tem acesso a esta página.')).toBeInTheDocument();
  });

  it('anthropicSemModelos (com chave) e geminiSemModelos (sem chave): o texto pela chave', async () => {
    fakeModelsApi({
      [CURATED]: {
        status: 200,
        body: [OPENAI, { ...ANTHROPIC, models: [] }, { ...GEMINI_SEM_CHAVE, models: [] }],
      },
    });

    renderModels();

    expect(
      await within(await findCard('Anthropic')).findByText(
        'Nenhum modelo habilitado para este provedor. Ele aparece no formulário de agente, mas sem modelo para escolher.',
      ),
    ).toBeInTheDocument();
    expect(within(card('Gemini')).getByText('Nenhum modelo habilitado para este provedor.')).toBeInTheDocument();
    expect(within(card('Gemini')).queryByText(/Ele aparece no formulário de agente/)).not.toBeInTheDocument();
  });

  it('chaveGemini=sem-chave: aviso, Habilitar desabilitado, Retirar disponível, nenhum fornecedor', async () => {
    const api = fakeModelsApi({ [CURATED]: { status: 200, body: CURATED_LIST } });

    renderModels();

    const gemini = await findCard('Gemini');
    expect(
      within(gemini).getByText(
        'A chave deste provedor não está no ambiente do servidor, e por isso os agentes dele já recusam tarefas. Você pode retirar modelos, mas não habilitar.',
      ),
    ).toBeInTheDocument();
    expect(within(gemini).getByRole('button', { name: 'Habilitar modelo' })).toBeDisabled();
    expect(within(gemini).getByRole('button', { name: 'Retirar gemini-3.6-flash' })).toBeEnabled();
    expect(api.calls(vendorRoute('gemini'))).toHaveLength(0);
  });

  // R5 (guarda 9.4): a ordem é a do servidor, e a tela não reordena.
  it('a ordem da resposta é mantida, mesmo fora da ordem alfabética', async () => {
    const fora: CuratedProvider = {
      ...OPENAI,
      models: [
        { id: 'gpt-5.6-terra', agentCount: 2 },
        { id: 'gpt-5.6-luna', agentCount: 0 },
        { id: 'Gpt-4o', agentCount: 0 },
      ],
    };
    fakeModelsApi({ [CURATED]: { status: 200, body: [fora, ANTHROPIC, GEMINI_SEM_CHAVE] } });

    renderModels();

    await findCard('OpenAI');
    expect(ordemDosModelos('OpenAI')).toEqual(['gpt-5.6-terra', 'gpt-5.6-luna', 'Gpt-4o']);
  });
});

describe('ModelsPage — opções do fornecedor', () => {
  it('fornecedor=carregando, e depois a lista com o critério, os itens e a nota', async () => {
    const resposta = deferred();
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: () => resposta.promise,
    });
    renderModels();

    await abrirPainel('OpenAI');

    const p = painel('openai');
    expect(within(p).getByRole('heading', { name: 'Modelos que a OpenAI lista para a chave deste ambiente' })).toBeInTheDocument();
    expect(within(p).getByText('Consultando o fornecedor… Pode levar até 30 segundos.')).toBeInTheDocument();
    // Com o painel aberto, o botão do cabeçalho sai.
    expect(within(card('OpenAI')).queryByRole('button', { name: 'Habilitar modelo' })).not.toBeInTheDocument();

    resposta.resolve({ status: 200, body: OPENAI_VENDOR });

    expect(await within(p).findByText(/^A OpenAI não informa o tipo de cada modelo/)).toBeInTheDocument();
    expect(within(p).getAllByTestId('vendor-model')).toHaveLength(7);
    expect(within(p).getByRole('button', { name: 'Habilitar gpt-4o' })).toBeInTheDocument();
    expect(within(p).getByRole('searchbox', { name: 'Buscar modelo' })).toHaveAttribute(
      'placeholder',
      'Parte do identificador ou do nome',
    );
    expect(
      within(p).getByText(
        'Um modelo habilitado que o fornecedor deixou de listar não aparece aqui. Ele continua na lista de habilitados até ser retirado.',
      ),
    ).toBeInTheDocument();
    // A tabela continua abaixo do painel.
    expect(within(card('OpenAI')).getByRole('button', { name: 'Retirar gpt-5.6-sol' })).toBeInTheDocument();
  });

  // M2: "Habilitado" sai da lista curada, e não do `enabled` da resposta do fornecedor.
  it('Habilitado vem da lista curada, mesmo com enabled: false na resposta', async () => {
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: {
        status: 200,
        body: { ...OPENAI_VENDOR, models: OPENAI_VENDOR.models.map((m) => ({ ...m, enabled: !m.enabled })) },
      },
    });
    renderModels();
    await abrirPainel('OpenAI');

    const p = painel('openai');
    const sol = (await within(p).findByText('gpt-5.6-sol')).closest('[data-testid="vendor-model"]')!;
    expect(within(sol as HTMLElement).getByText('Habilitado')).toBeInTheDocument();
    expect(within(sol as HTMLElement).queryByRole('button')).not.toBeInTheDocument();
    expect(within(p).getByRole('button', { name: 'Habilitar gpt-4o' })).toBeInTheDocument();
  });

  it('a busca filtra por id e por nome, sem caixa, e diz quando nada combina', async () => {
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('anthropic')]: { status: 200, body: ANTHROPIC_VENDOR },
    });
    renderModels();
    const user = await abrirPainel('Anthropic');

    const p = painel('anthropic');
    const busca = await within(p).findByRole('searchbox', { name: 'Buscar modelo' });
    await user.type(busca, 'OPUS');
    expect(within(p).getAllByTestId('vendor-model').map((e) => e.querySelector('p')?.textContent)).toEqual([
      'claude-opus-5',
      'claude-opus-5-5',
    ]);
    await user.clear(busca);
    await user.type(busca, 'Sonnet 5.5');
    expect(within(p).getAllByTestId('vendor-model')).toHaveLength(1);
    expect(within(p).getByText('Claude Sonnet 5.5')).toBeInTheDocument();
    await user.clear(busca);
    await user.type(busca, 'zzz');
    expect(within(p).getByText('Nenhum modelo da lista do fornecedor combina com a busca.')).toBeInTheDocument();
  });

  it('o critério é o do valor de filter, e o desconhecido não tem texto (R9)', async () => {
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      // O texto do Gemini na OpenAI: pelo valor, e não pelo provedor.
      [vendorRoute('openai')]: [
        { status: 200, body: { ...OPENAI_VENDOR, filter: 'supports-generate-content' } },
        { status: 200, body: { ...OPENAI_VENDOR, filter: 'family-chat' } },
      ],
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    expect(await within(painel('openai')).findByText(/^Só os modelos que o Gemini declara/)).toBeInTheDocument();
    expect(within(painel('openai')).queryByText(/^A OpenAI não informa/)).not.toBeInTheDocument();

    await user.click(within(painel('openai')).getByRole('button', { name: 'Fechar' }));
    await user.click(within(card('OpenAI')).getByRole('button', { name: 'Habilitar modelo' }));

    await within(painel('openai')).findAllByTestId('vendor-model');
    const p = painel('openai');
    expect(within(p).queryByText(/^A OpenAI não informa/)).not.toBeInTheDocument();
    expect(within(p).queryByText(/^Só os modelos que a Anthropic/)).not.toBeInTheDocument();
    expect(within(p).queryByText(/^Só os modelos que o Gemini/)).not.toBeInTheDocument();
    expect(within(p).queryByText('family-chat')).not.toBeInTheDocument();
  });

  // R3: `200` com `[]` não é erro, não é "não há modelos", não é busca sem resultado.
  it('fornecedor=vazio: o texto do quadro, sem alerta e sem "Tentar de novo"', async () => {
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: { status: 200, body: { provider: 'openai', filter: 'none', models: [] } },
    });
    renderModels();
    await abrirPainel('OpenAI');

    const p = painel('openai');
    expect(
      await within(p).findByText(
        'O fornecedor respondeu e não listou nenhum modelo para a chave deste ambiente. Isso acontece com gateways compatíveis que não publicam a lista de modelos. Sem a lista, não há modelo novo para habilitar; os já habilitados continuam valendo.',
      ),
    ).toBeInTheDocument();
    expect(within(p).queryByRole('alert')).not.toBeInTheDocument();
    expect(within(p).queryByRole('button', { name: 'Tentar de novo' })).not.toBeInTheDocument();
    expect(within(p).queryByText('Nenhum modelo da lista do fornecedor combina com a busca.')).not.toBeInTheDocument();
  });

  const AINDA = 'Os modelos já habilitados continuam valendo e podem ser retirados.';

  // Os cinco estados de falha do tweak `fornecedor`, cada um com a tabela ainda montada e
  // "Retirar" chegando ao DELETE (R4, guarda 9.3).
  it.each([
    ['indisponivel', curationProblem(503, 'vendor-unavailable'), 'O fornecedor não respondeu. Não é possível habilitar modelo novo agora.'],
    ['erro-chave (401)', vendorError(401), 'O fornecedor recusou a consulta. Confira a chave deste provedor no ambiente do servidor.'],
    ['erro-chave (403)', vendorError(403), 'O fornecedor recusou a consulta. Confira a chave deste provedor no ambiente do servidor.'],
    ['erro-sem-lista', vendorError(404), 'O fornecedor não publica a lista de modelos neste endereço. Sem a lista, não há modelo novo para habilitar.'],
    ['erro-outro', vendorError(500), 'O fornecedor respondeu com erro (resposta 500). Não é possível habilitar modelo novo agora.'],
    ['erro-sem-status', vendorError(null), 'O fornecedor respondeu de um jeito que o painel não reconhece. Não é possível habilitar modelo novo agora.'],
  ])('fornecedor=%s: o texto, "Tentar de novo", e a lista habilitada retirável', async (_n, reply, texto) => {
    const api = fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: [reply, { status: 200, body: OPENAI_VENDOR }],
      [retireRoute('openai')]: { status: 204 },
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    const p = painel('openai');
    const alerta = await within(p).findByRole('alert');
    expect(alerta).toHaveTextContent(`${texto} ${AINDA}`);

    // A lista habilitada continua, e retirar funciona com o fornecedor em falha.
    await user.click(within(card('OpenAI')).getByRole('button', { name: 'Retirar gpt-5.6-luna' }));
    await user.click(within(linha('gpt-5.6-luna')).getByRole('button', { name: 'Retirar modelo' }));
    await waitFor(() => expect(api.calls(retireRoute('openai'))).toHaveLength(1));

    await user.click(within(p).getByRole('button', { name: 'Tentar de novo' }));
    expect(await within(painel('openai')).findAllByTestId('vendor-model')).toHaveLength(7);
    expect(api.calls(vendorRoute('openai'))).toHaveLength(2);
  });

  // R2 (guarda 9.2): o `detail` não escolhe nem complementa o texto.
  it('NEGATIVO: o detail do servidor nunca aparece', async () => {
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: vendorError(401, 'Incorrect API key provided: sk-proj-xyz'),
    });
    renderModels();
    await abrirPainel('OpenAI');

    await within(painel('openai')).findByRole('alert');
    expect(screen.queryByText(/Incorrect API key/)).not.toBeInTheDocument();
    expect(screen.queryByText(/título do servidor/)).not.toBeInTheDocument();
  });

  it('reabrir o painel consulta o fornecedor de novo, e um painel fica aberto por vez', async () => {
    const api = fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [vendorRoute('anthropic')]: { status: 200, body: ANTHROPIC_VENDOR },
    });
    renderModels();
    const user = await abrirPainel('OpenAI');
    await within(painel('openai')).findAllByTestId('vendor-model');

    await user.click(within(card('Anthropic')).getByRole('button', { name: 'Habilitar modelo' }));
    await within(painel('anthropic')).findAllByTestId('vendor-model');
    expect(screen.queryByTestId('vendor-panel-openai')).not.toBeInTheDocument();

    await user.click(within(card('OpenAI')).getByRole('button', { name: 'Habilitar modelo' }));
    await within(painel('openai')).findAllByTestId('vendor-model');
    expect(api.calls(vendorRoute('openai'))).toHaveLength(2);
  });

  // O `409` da consulta com a página aberta (decisão do dono da #296).
  it('409 na consulta de opções: relê a lista, o cartão passa a sem chave e o painel fecha', async () => {
    const api = fakeModelsApi({
      [CURATED]: [
        { status: 200, body: CURATED_LIST },
        { status: 200, body: [{ ...OPENAI, configured: false }, ANTHROPIC, GEMINI_SEM_CHAVE] },
      ],
      [vendorRoute('openai')]: curationProblem(409, 'provider-not-configured'),
    });
    renderModels();
    await abrirPainel('OpenAI');

    expect(await within(card('OpenAI')).findByText('Sem chave no ambiente')).toBeInTheDocument();
    expect(screen.queryByTestId('vendor-panel-openai')).not.toBeInTheDocument();
    expect(within(card('OpenAI')).getByRole('button', { name: 'Habilitar modelo' })).toBeDisabled();
    expect(api.calls(CURATED)).toHaveLength(2);
  });
});

describe('ModelsPage — habilitar', () => {
  it('201: relê, mostra a faixa, a ordem do servidor e o item como Habilitado', async () => {
    const releitura: CuratedProvider = {
      ...OPENAI,
      // Fora da ordem alfabética: a tela mostra a do servidor (R5).
      models: [{ id: 'gpt-5.6-sol', agentCount: 6 }, { id: 'gpt-4o', agentCount: 0 }, ...OPENAI.models.filter((m) => m.id !== 'gpt-5.6-sol')],
    };
    const api = fakeModelsApi({
      [CURATED]: [{ status: 200, body: CURATED_LIST }, { status: 200, body: [releitura, ANTHROPIC, GEMINI_SEM_CHAVE] }],
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [enableRoute('openai')]: { status: 201, body: { provider: 'openai', model: 'gpt-4o' } },
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    await user.click(await within(painel('openai')).findByRole('button', { name: 'Habilitar gpt-4o' }));

    expect(
      await within(card('OpenAI')).findByText('gpt-4o habilitado. Já pode ser escolhido no formulário de agente.'),
    ).toBeInTheDocument();
    expect(api.calls(enableRoute('openai'))[0].body).toEqual({ model: 'gpt-4o' });
    await waitFor(() =>
      expect(ordemDosModelos('OpenAI')).toEqual(['gpt-5.6-sol', 'gpt-4o', 'gpt-5.6-luna', 'gpt-5.6-terra']),
    );
    const item = within(painel('openai')).getByText('gpt-4o').closest('[data-testid="vendor-model"]') as HTMLElement;
    expect(within(item).getByText('Habilitado')).toBeInTheDocument();
    // A releitura é da lista curada; o fornecedor não foi consultado de novo.
    expect(api.calls(vendorRoute('openai'))).toHaveLength(1);
  });

  it('os outros "Habilitar" ficam desabilitados com um pedido em voo', async () => {
    const post = deferred();
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [enableRoute('openai')]: () => post.promise,
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    await user.click(await within(painel('openai')).findByRole('button', { name: 'Habilitar gpt-4o' }));

    await waitFor(() =>
      expect(within(painel('openai')).getByRole('button', { name: 'Habilitar whisper-1' })).toBeDisabled(),
    );
    post.resolve({ status: 200, body: { provider: 'openai', model: 'gpt-4o' } });
    await within(card('OpenAI')).findByText(/gpt-4o habilitado/);
  });

  it('nao-listado (422): relê as opções e mostra o alerta, sem reler a lista curada', async () => {
    const api = fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: [
        { status: 200, body: OPENAI_VENDOR },
        { status: 200, body: { ...OPENAI_VENDOR, models: OPENAI_VENDOR.models.filter((m) => m.id !== 'gpt-4o') } },
      ],
      [enableRoute('openai')]: curationProblem(422, 'model-not-listed'),
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    await user.click(await within(painel('openai')).findByRole('button', { name: 'Habilitar gpt-4o' }));

    expect(
      await within(painel('openai')).findByText(
        'O fornecedor deixou de listar o modelo escolhido. Nada foi habilitado, e a lista abaixo foi atualizada.',
      ),
    ).toBeInTheDocument();
    await waitFor(() => expect(within(painel('openai')).getAllByTestId('vendor-model')).toHaveLength(6));
    expect(api.calls(vendorRoute('openai'))).toHaveLength(2);
    expect(api.calls(CURATED)).toHaveLength(1);
    expect(within(card('OpenAI')).queryByText(/habilitado\. Já pode/)).not.toBeInTheDocument();
  });

  it('409 no habilitar: relê, o cartão passa a sem chave e o painel fecha', async () => {
    fakeModelsApi({
      [CURATED]: [
        { status: 200, body: CURATED_LIST },
        { status: 200, body: [{ ...OPENAI, configured: false }, ANTHROPIC, GEMINI_SEM_CHAVE] },
      ],
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [enableRoute('openai')]: curationProblem(409, 'provider-not-configured'),
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    await user.click(await within(painel('openai')).findByRole('button', { name: 'Habilitar gpt-4o' }));

    expect(await within(card('OpenAI')).findByText('Sem chave no ambiente')).toBeInTheDocument();
    expect(within(card('OpenAI')).getByText(/^A chave deste provedor não está no ambiente/)).toBeInTheDocument();
    expect(screen.queryByTestId('vendor-panel-openai')).not.toBeInTheDocument();
    expect(within(card('OpenAI')).getByRole('button', { name: 'Habilitar modelo' })).toBeDisabled();
  });

  it('403 no habilitar: o aviso de ação recusada no painel, e nada é relido', async () => {
    const api = fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [enableRoute('openai')]: { status: 403 },
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    await user.click(await within(painel('openai')).findByRole('button', { name: 'Habilitar gpt-4o' }));

    expect(await within(painel('openai')).findByText('Você não tem permissão para esta ação.')).toBeInTheDocument();
    expect(api.calls(CURATED)).toHaveLength(1);
  });

  it('a falha do fornecedor no habilitar (503) mostra o texto dela no painel', async () => {
    fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [enableRoute('openai')]: curationProblem(503, 'vendor-unavailable'),
    });
    renderModels();
    const user = await abrirPainel('OpenAI');

    await user.click(await within(painel('openai')).findByRole('button', { name: 'Habilitar gpt-4o' }));

    expect(await within(painel('openai')).findByRole('alert')).toHaveTextContent(/^O fornecedor não respondeu/);
    expect(within(card('OpenAI')).getByRole('button', { name: 'Retirar gpt-5.6-sol' })).toBeInTheDocument();
  });
});

describe('ModelsPage — retirar', () => {
  it('retirar=com-agentes: a confirmação na linha, sem DELETE até confirmar', async () => {
    const api = fakeModelsApi({ [CURATED]: { status: 200, body: CURATED_LIST } });
    const user = userEvent.setup();
    renderModels();

    await user.click(await within(await findCard('Anthropic')).findByRole('button', { name: 'Retirar claude-opus-5' }));

    const tr = linha('claude-opus-5');
    expect(tr).toHaveAttribute('data-confirming', 'true');
    expect(
      within(tr).getByText(
        '4 agentes usam este modelo e passam a recusar novas tarefas até serem editados para um modelo habilitado.',
      ),
    ).toBeInTheDocument();
    expect(within(tr).getByRole('button', { name: 'Retirar modelo' })).toBeInTheDocument();
    expect(within(tr).getByRole('button', { name: 'Cancelar' })).toBeInTheDocument();
    expect(api.calls(retireRoute('anthropic'))).toHaveLength(0);
  });

  it('retirar=sem-agentes, e Cancelar volta ao normal sem DELETE', async () => {
    const api = fakeModelsApi({ [CURATED]: { status: 200, body: CURATED_LIST } });
    const user = userEvent.setup();
    renderModels();

    await user.click(await within(await findCard('OpenAI')).findByRole('button', { name: 'Retirar gpt-5.6-luna' }));
    expect(
      within(linha('gpt-5.6-luna')).getByText(
        'Nenhum agente usa este modelo. Ele deixa de aparecer no formulário de agente.',
      ),
    ).toBeInTheDocument();

    await user.click(within(linha('gpt-5.6-luna')).getByRole('button', { name: 'Cancelar' }));
    expect(within(linha('gpt-5.6-luna')).getByRole('button', { name: 'Retirar gpt-5.6-luna' })).toBeInTheDocument();
    expect(api.calls(retireRoute('openai'))).toHaveLength(0);
  });

  it('uma linha em confirmação por vez', async () => {
    fakeModelsApi({ [CURATED]: { status: 200, body: CURATED_LIST } });
    const user = userEvent.setup();
    renderModels();

    await user.click(await within(await findCard('OpenAI')).findByRole('button', { name: 'Retirar gpt-5.6-luna' }));
    await user.click(within(card('Anthropic')).getByRole('button', { name: 'Retirar claude-opus-5' }));

    expect(linha('gpt-5.6-luna')).not.toHaveAttribute('data-confirming');
    expect(linha('claude-opus-5')).toHaveAttribute('data-confirming', 'true');
  });

  // M1 (Q1, decidida pelo dono em 25/11/2026) e R13.
  it('sem a chave: a confirmação e a faixa não afirmam o que a retirada não causa', async () => {
    fakeModelsApi({
      [CURATED]: [{ status: 200, body: CURATED_LIST }, { status: 200, body: [OPENAI, ANTHROPIC, { ...GEMINI_SEM_CHAVE, models: [] }] }],
      [retireRoute('gemini')]: { status: 204 },
    });
    const user = userEvent.setup();
    renderModels();

    await user.click(await within(await findCard('Gemini')).findByRole('button', { name: 'Retirar gemini-3.6-flash' }));
    const texto = within(linha('gemini-3.6-flash')).getByTestId('retire-confirm-text');
    expect(texto).toHaveTextContent(
      '1 agente usa este modelo. Ele já recusa tarefas pela falta da chave e, sem o modelo habilitado, continuará recusando quando a chave voltar, até ser editado.',
    );
    expect(texto).not.toHaveTextContent(/passa a recusar|deixa de aparecer/);

    await user.click(within(linha('gemini-3.6-flash')).getByRole('button', { name: 'Retirar modelo' }));
    expect(await within(card('Gemini')).findByText('gemini-3.6-flash retirado.')).toBeInTheDocument();
  });

  it('confirmado (204): DELETE com o id, relê e mostra a faixa com a contagem', async () => {
    const api = fakeModelsApi({
      [CURATED]: [
        { status: 200, body: CURATED_LIST },
        { status: 200, body: [OPENAI, { ...ANTHROPIC, models: ANTHROPIC.models.filter((m) => m.id !== 'claude-opus-5') }, GEMINI_SEM_CHAVE] },
      ],
      [retireRoute('anthropic')]: { status: 204 },
    });
    const user = userEvent.setup();
    renderModels();

    await user.click(await within(await findCard('Anthropic')).findByRole('button', { name: 'Retirar claude-opus-5' }));
    await user.click(within(linha('claude-opus-5')).getByRole('button', { name: 'Retirar modelo' }));

    expect(
      await within(card('Anthropic')).findByText('claude-opus-5 retirado. 4 agentes passam a recusar novas tarefas.'),
    ).toBeInTheDocument();
    const url = new URL(
      api.fetch.mock.calls.map(([u]) => u as string).find((u) => u.includes('/providers/anthropic/models'))!,
      'http://localhost',
    );
    expect(url.searchParams.get('model')).toBe('claude-opus-5');
    await waitFor(() => expect(ordemDosModelos('Anthropic')).toEqual(['claude-haiku-4-5', 'claude-sonnet-5']));
    expect(api.calls(CURATED)).toHaveLength(2);
  });

  it('404 model-not-enabled: concluído, relê, e a faixa sem contagem (M9)', async () => {
    const api = fakeModelsApi({
      [CURATED]: [
        { status: 200, body: CURATED_LIST },
        { status: 200, body: [OPENAI, { ...ANTHROPIC, models: ANTHROPIC.models.filter((m) => m.id !== 'claude-opus-5') }, GEMINI_SEM_CHAVE] },
      ],
      [retireRoute('anthropic')]: curationProblem(404, 'model-not-enabled'),
    });
    const user = userEvent.setup();
    renderModels();

    await user.click(await within(await findCard('Anthropic')).findByRole('button', { name: 'Retirar claude-opus-5' }));
    await user.click(within(linha('claude-opus-5')).getByRole('button', { name: 'Retirar modelo' }));

    expect(await within(card('Anthropic')).findByText('claude-opus-5 retirado.')).toBeInTheDocument();
    expect(within(card('Anthropic')).queryByText(/agentes passam a recusar/)).not.toBeInTheDocument();
    await waitFor(() => expect(api.calls(CURATED)).toHaveLength(2));
  });

  it('403 ao retirar: o aviso na linha, o modelo fica, e nada é relido', async () => {
    const api = fakeModelsApi({
      [CURATED]: { status: 200, body: CURATED_LIST },
      [retireRoute('anthropic')]: { status: 403 },
    });
    const user = userEvent.setup();
    renderModels();

    await user.click(await within(await findCard('Anthropic')).findByRole('button', { name: 'Retirar claude-opus-5' }));
    await user.click(within(linha('claude-opus-5')).getByRole('button', { name: 'Retirar modelo' }));

    expect(await within(card('Anthropic')).findByText('Você não tem permissão para esta ação.')).toBeInTheDocument();
    expect(linha('claude-opus-5')).toBeInTheDocument();
    expect(api.calls(CURATED)).toHaveLength(1);
  });

  // R12 (guarda 9.7): o "Habilitado" do painel segue a lista curada relida.
  it('retirar com o painel aberto devolve o "Habilitar" sem consultar o fornecedor de novo', async () => {
    const api = fakeModelsApi({
      [CURATED]: [
        { status: 200, body: CURATED_LIST },
        { status: 200, body: [{ ...OPENAI, models: OPENAI.models.filter((m) => m.id !== 'gpt-5.6-luna') }, ANTHROPIC, GEMINI_SEM_CHAVE] },
      ],
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [retireRoute('openai')]: { status: 204 },
    });
    renderModels();
    const user = await abrirPainel('OpenAI');
    const luna = () =>
      within(painel('openai')).getByText('gpt-5.6-luna', { selector: 'p' }).closest('[data-testid="vendor-model"]') as HTMLElement;
    await within(painel('openai')).findAllByTestId('vendor-model');
    expect(within(luna()).getByText('Habilitado')).toBeInTheDocument();

    await user.click(within(card('OpenAI')).getByRole('button', { name: 'Retirar gpt-5.6-luna' }));
    await user.click(within(linha('gpt-5.6-luna')).getByRole('button', { name: 'Retirar modelo' }));

    expect(await within(luna()).findByRole('button', { name: 'Habilitar gpt-5.6-luna' })).toBeInTheDocument();
    expect(api.calls(vendorRoute('openai'))).toHaveLength(1);
  });
});

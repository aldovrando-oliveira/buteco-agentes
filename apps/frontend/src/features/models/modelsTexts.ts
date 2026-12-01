import type { VendorFailure } from './vendorState';

// OS TEXTOS DA CURADORIA, do quadro `ModelosProvedores.dc.html` (canvas `H7dPBZafiSkdKd1hqesPZ6`,
// versão `1795578020-1055`, sha256 `60d08bd8…de03d`), com as divergências decididas no design.md
// da change telas-curadoria-modelos (tabela M/A). Texto que muda aqui sem estar lá é divergência
// silenciosa do quadro (convenção 17).

export const PAGE_TITLE = 'Modelos';
export const PAGE_INTRO =
  'Os modelos que cada provedor oferece aos agentes desta instalação. Um agente só pode usar um modelo habilitado aqui.';
export const LOADING = 'Carregando os modelos…';
export const LOAD_ERROR =
  'Não foi possível carregar os modelos agora. Os agentes continuam funcionando com a lista que já estava habilitada.';
export const RETRY = 'Tentar de novo';
export const FOOTER =
  'Retirar um modelo não altera os agentes que o usam: eles continuam cadastrados e passam a recusar novas tarefas até serem editados para um modelo habilitado. Tarefas já em execução terminam normalmente.';

export const KEY_CONFIGURED = 'Chave configurada';
export const KEY_MISSING = 'Sem chave no ambiente';
export const KEY_MISSING_NOTICE =
  'A chave deste provedor não está no ambiente do servidor, e por isso os agentes dele já recusam tarefas. Você pode retirar modelos, mas não habilitar.';
export const OPEN_PANEL = 'Habilitar modelo';
export const CLOSE_PANEL = 'Fechar';

/** O cartão sem modelo: o texto do formulário só é verdade com a chave (V3 da #296). */
export function emptyProviderText(configured: boolean): string {
  return configured
    ? 'Nenhum modelo habilitado para este provedor. Ele aparece no formulário de agente, mas sem modelo para escolher.'
    : 'Nenhum modelo habilitado para este provedor.';
}

// O nome e o artigo por id (M4). Um id desconhecido aparece cru, com o título neutro.
const PROVIDER_NAMES: Record<string, { name: string; article: string }> = {
  openai: { name: 'OpenAI', article: 'a' },
  anthropic: { name: 'Anthropic', article: 'a' },
  gemini: { name: 'Gemini', article: 'o' },
};

export function providerName(provider: string): string {
  return PROVIDER_NAMES[provider]?.name ?? provider;
}

export function panelTitle(provider: string): string {
  const known = PROVIDER_NAMES[provider];
  return known
    ? `Modelos que ${known.article} ${known.name} lista para a chave deste ambiente`
    : 'Modelos que o fornecedor lista para a chave deste ambiente';
}

// O critério PELO VALOR DE `filter`, e não pelo provedor (V1 da #296). O valor desconhecido não tem
// texto: nem o de outro valor, nem o valor cru (R9).
const FILTER_TEXTS: Record<string, string> = {
  none: 'A OpenAI não informa o tipo de cada modelo. A lista traz tudo o que a chave alcança, inclusive modelos de embedding, imagem e áudio, que não servem para agentes.',
  'lifecycle-active':
    'Só os modelos que a Anthropic mantém ativos. Os descontinuados não são oferecidos para habilitar.',
  'supports-generate-content':
    'Só os modelos que o Gemini declara aceitar geração de conteúdo. Isso não garante que o modelo converse: alguns geram imagem ou áudio.',
};

export function filterText(filter: string): string | null {
  return Object.prototype.hasOwnProperty.call(FILTER_TEXTS, filter) ? FILTER_TEXTS[filter] : null;
}

/** Exportado para o teste afirmar que os três valores, e só eles, têm texto. */
export const KNOWN_FILTERS = Object.keys(FILTER_TEXTS);

export const VENDOR_LOADING = 'Consultando o fornecedor… Pode levar até 30 segundos.';
export const VENDOR_EMPTY =
  'O fornecedor respondeu e não listou nenhum modelo para a chave deste ambiente. Isso acontece com gateways compatíveis que não publicam a lista de modelos. Sem a lista, não há modelo novo para habilitar; os já habilitados continuam valendo.';
export const VENDOR_NOT_LISTED =
  'O fornecedor deixou de listar o modelo escolhido. Nada foi habilitado, e a lista abaixo foi atualizada.';
export const SEARCH_LABEL = 'Buscar modelo';
export const SEARCH_PLACEHOLDER = 'Parte do identificador ou do nome';
export const SEARCH_NO_MATCH = 'Nenhum modelo da lista do fornecedor combina com a busca.';
export const VENDOR_FOOTNOTE =
  'Um modelo habilitado que o fornecedor deixou de listar não aparece aqui. Ele continua na lista de habilitados até ser retirado.';
export const ENABLED_BADGE = 'Habilitado';
export const ENABLE = 'Habilitar';

const STILL_VALID = 'Os modelos já habilitados continuam valendo e podem ser retirados.';

/** O texto da falha, pelo estado (D4); o número do `erro-outro` vem de `vendorStatus` (M3). */
export function vendorFailureText(failure: VendorFailure): string {
  switch (failure.kind) {
    case 'indisponivel':
      return `O fornecedor não respondeu. Não é possível habilitar modelo novo agora. ${STILL_VALID}`;
    case 'erro-chave':
      return `O fornecedor recusou a consulta. Confira a chave deste provedor no ambiente do servidor. ${STILL_VALID}`;
    case 'erro-sem-lista':
      return `O fornecedor não publica a lista de modelos neste endereço. Sem a lista, não há modelo novo para habilitar. ${STILL_VALID}`;
    case 'erro-outro':
      return `O fornecedor respondeu com erro (resposta ${failure.status}). Não é possível habilitar modelo novo agora. ${STILL_VALID}`;
    case 'erro-sem-status':
      return `O fornecedor respondeu de um jeito que o painel não reconhece. Não é possível habilitar modelo novo agora. ${STILL_VALID}`;
  }
}

export const TABLE_MODEL = 'Modelo habilitado';
export const TABLE_AGENTS = 'Agentes que usam';
export const TABLE_ACTIONS = 'Ações';
export const RETIRE = 'Retirar';
export const RETIRE_CONFIRM = 'Retirar modelo';
export const CANCEL = 'Cancelar';

/** A contagem MEDIDA: o zero é "Nenhum", e pode ser exibido (convenção 13). */
export function agentCountText(n: number): string {
  if (n === 0) return 'Nenhum';
  return n === 1 ? '1 agente' : `${n} agentes`;
}

/**
 * O aviso da confirmação na linha. Com a chave, os textos do quadro; sem a chave, os da Q1
 * (decidida pelo dono em 25/11/2026, M1): os agentes já recusam pela chave, e o provedor não
 * aparece no formulário, então "passam a recusar" e "deixa de aparecer" seriam falsos.
 */
export function retireConfirmText(agentCount: number, configured: boolean): string {
  if (configured) {
    if (agentCount === 0) return 'Nenhum agente usa este modelo. Ele deixa de aparecer no formulário de agente.';
    return agentCount === 1
      ? '1 agente usa este modelo e passa a recusar novas tarefas até ser editado para um modelo habilitado.'
      : `${agentCount} agentes usam este modelo e passam a recusar novas tarefas até serem editados para um modelo habilitado.`;
  }
  if (agentCount === 0) return 'Nenhum agente usa este modelo.';
  return agentCount === 1
    ? '1 agente usa este modelo. Ele já recusa tarefas pela falta da chave e, sem o modelo habilitado, continuará recusando quando a chave voltar, até ser editado.'
    : `${agentCount} agentes usam este modelo. Eles já recusam tarefas pela falta da chave e, sem o modelo habilitado, continuarão recusando quando a chave voltar, até serem editados.`;
}

/**
 * A faixa depois de retirar. Com a chave e agentes, a contagem lida antes; sem a chave (M1), e no
 * `404 model-not-enabled` de outra pessoa (`countKnown: false`, M9), só "<id> retirado.".
 */
export function retiredText(
  model: string,
  agentCount: number,
  configured: boolean,
  countKnown: boolean,
): string {
  if (!configured || !countKnown || agentCount === 0) return `${model} retirado.`;
  return agentCount === 1
    ? `${model} retirado. 1 agente passa a recusar novas tarefas.`
    : `${model} retirado. ${agentCount} agentes passam a recusar novas tarefas.`;
}

export function enabledText(model: string): string {
  return `${model} habilitado. Já pode ser escolhido no formulário de agente.`;
}

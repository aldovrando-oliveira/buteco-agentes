import { ApiError, problemCode, vendorStatusOf } from './api/modelsApi';
import type { VendorModels } from './types';

// A RESPOSTA (OU A FALHA) DA LISTAGEM DO FORNECEDOR → O ESTADO DO PAINEL (design.md da change
// telas-curadoria-modelos, D4). A tabela é a do design, linha a linha. Nenhum ramo lê `detail` nem
// `title`: o texto sai de `code` e de `vendorStatus` (decisão do dono da #296, achado A1).

/** As falhas que o painel mostra com texto próprio (os `erro-*`, `indisponivel` do quadro). */
export type VendorFailure =
  | { kind: 'indisponivel' }
  | { kind: 'erro-chave' }
  | { kind: 'erro-sem-lista' }
  | { kind: 'erro-outro'; status: number }
  | { kind: 'erro-sem-status' };

/** O que a página faz com a falha: mostrar no painel, reler a lista (a chave saiu) ou negar. */
export type VendorOutcome =
  | VendorFailure
  | { kind: 'sem-chave' }
  | { kind: 'negado' };

export type VendorPanelState =
  | { kind: 'carregando' }
  | { kind: 'lista'; data: VendorModels }
  | { kind: 'vazio'; data: VendorModels }
  | VendorOutcome;

/** A falha de `GET …/vendor-models` ou de `POST …/models`, pela tabela da D4. */
export function vendorOutcome(error: unknown): VendorOutcome {
  if (error instanceof ApiError) {
    if (error.status === 403) return { kind: 'negado' };
    const code = problemCode(error);
    if (error.status === 409 && code === 'provider-not-configured') return { kind: 'sem-chave' };
    if (error.status === 503 && code === 'vendor-unavailable') return { kind: 'indisponivel' };
    if (error.status === 502 && code === 'vendor-error') {
      const vendorStatus = vendorStatusOf(error);
      if (vendorStatus === 401 || vendorStatus === 403) return { kind: 'erro-chave' };
      if (vendorStatus === 404) return { kind: 'erro-sem-lista' };
      if (typeof vendorStatus === 'number') return { kind: 'erro-outro', status: vendorStatus };
    }
  }
  // `502` com `vendorStatus: null`, `502` sem o campo, `404 provider-not-found`, `400`, rede: o
  // texto que não nomeia causa.
  return { kind: 'erro-sem-status' };
}

/** A resposta que chegou: `models: []` é "sei que não existe", não erro (convenção 13). */
export function vendorPanelState(
  data: VendorModels | undefined,
  error: unknown,
  isPending: boolean,
): VendorPanelState {
  if (isPending) return { kind: 'carregando' };
  if (error) return vendorOutcome(error);
  if (!data) return { kind: 'erro-sem-status' };
  return data.models.length === 0 ? { kind: 'vazio', data } : { kind: 'lista', data };
}

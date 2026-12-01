// O formato do fio das rotas de curadoria da #296, lido de
// `apps/api/src/Buteco.Api/Providers/Responses/ProviderCurationResponses.cs` (`00e5afc`): os nomes
// são fixados por `JsonPropertyName` lá, e por isso batem um a um com estes.

/** Um modelo habilitado, com a contagem MEDIDA dos agentes (ativos ou não) gravados com o par. */
export interface CuratedModel {
  id: string;
  /** Contagem medida: o zero é resultado da contagem e pode ser exibido (convenção 13). */
  agentCount: number;
}

/** Um provedor de `GET /providers/models`: os três sempre, inclusive sem chave e sem modelo. */
export interface CuratedProvider {
  provider: string;
  configured: boolean;
  models: CuratedModel[];
}

/** Um item da listagem do fornecedor. */
export interface VendorModel {
  id: string;
  displayName: string | null;
  /**
   * Se o par estava na lista curada NO INSTANTE da consulta ao fornecedor. A tela não o lê: o selo
   * "Habilitado" sai da lista curada relida (design.md, D4 e M2).
   */
  enabled: boolean;
}

/** `GET /providers/{provider}/vendor-models`. */
export interface VendorModels {
  provider: string;
  /** O critério aplicado: `none`, `lifecycle-active` ou `supports-generate-content`, ou outro. */
  filter: string;
  models: VendorModel[];
}

/** O item que o `POST /providers/{provider}/models` devolve (`201` ou `200`). */
export interface EnabledModel {
  provider: string;
  model: string;
}

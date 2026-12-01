// As chaves das consultas da curadoria (design.md da change telas-curadoria-modelos, D3).

export const MODELS_KEY = ['models'] as const;

/** `GET /providers/models`: a lista curada dos três provedores. */
export const curatedModelsKey = [...MODELS_KEY, 'curated'] as const;

/** `GET /providers/{provider}/vendor-models`: as opções do fornecedor, só com o painel aberto. */
export const vendorModelsKey = (provider: string) => [...MODELS_KEY, 'vendor', provider] as const;

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { PROVIDERS_KEY } from '../../agents/api/useProviders';
import { curatedModelsKey, vendorModelsKey } from '../queryKeys';
import {
  enableModel,
  listCuratedModels,
  listVendorModels,
  problemCode,
  retireModel,
} from './modelsApi';

/** O `404 model-not-enabled` do `DELETE`: o par já não estava na lista curada. */
export function isModelNotEnabled(error: unknown): boolean {
  return problemCode(error) === 'model-not-enabled';
}

// As consultas e mutações da curadoria (design.md da change telas-curadoria-modelos, D3 e D5).
// A página as chama; os componentes recebem o resultado por prop (convenção 7).

export function useCuratedModelsQuery() {
  return useQuery({ queryKey: curatedModelsKey, queryFn: listCuratedModels });
}

/**
 * As opções do fornecedor, só com o painel aberto. Sem cache (`staleTime: 0`, `gcTime: 0`):
 * reabrir o painel consulta de novo, como o servidor, que também não guarda. Sem `retry`: a
 * consulta já tem 30 s de orçamento no servidor, e repetir em silêncio multiplicaria a espera.
 */
export function useVendorModelsQuery(provider: string | null) {
  return useQuery({
    queryKey: vendorModelsKey(provider ?? ''),
    queryFn: () => listVendorModels(provider!),
    enabled: provider !== null,
    staleTime: 0,
    gcTime: 0,
    retry: false,
  });
}

/**
 * Depois de habilitar ou retirar: relê a lista curada (a ordem é do servidor, V2 da #296) e
 * invalida `GET /providers`, que alimenta o formulário e o selo do agente (D5, R1).
 */
function useInvalidateCuration() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: curatedModelsKey }),
      queryClient.invalidateQueries({ queryKey: PROVIDERS_KEY }),
    ]);
}

export function useEnableModelMutation() {
  const invalidate = useInvalidateCuration();
  return useMutation({
    mutationFn: ({ provider, model }: { provider: string; model: string }) =>
      enableModel(provider, model),
    onSuccess: () => invalidate(),
  });
}

export function useRetireModelMutation() {
  const invalidate = useInvalidateCuration();
  return useMutation({
    mutationFn: ({ provider, model }: { provider: string; model: string }) =>
      retireModel(provider, model),
    onSuccess: () => invalidate(),
    // O `404 model-not-enabled` (outra pessoa retirou antes) também relê: a página o trata como
    // concluído (M9). O `403` e as outras falhas não relêem nada (D8).
    onError: (error) => (isModelNotEnabled(error) ? invalidate() : undefined),
  });
}

/** Releitura da lista curada pela página (o `409` da chave que saiu, D4). */
export function useRefreshCuration() {
  return useInvalidateCuration();
}

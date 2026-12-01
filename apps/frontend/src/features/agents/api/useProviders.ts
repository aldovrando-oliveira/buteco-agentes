import { useQuery } from '@tanstack/react-query';
import { listProviders } from './providersApi';

/** A chave de `GET /providers`, invalidada também pela curadoria de modelos (`features/models`). */
export const PROVIDERS_KEY = ['providers'] as const;

// SEM `staleTime: Infinity`. A `Infinity` nasceu na change frontend-selecao-provider-modelo (D1)
// com a premissa de que a lista "só muda quando alguém reconfigura variáveis de ambiente e
// reinicia apps/api". A #296 tornou a premissa falsa: os modelos de cada provedor saem da lista
// curada no banco, que muda a cada habilitar e retirar, sem reinício. Com a `Infinity`, o
// formulário ofereceria um modelo retirado e o selo "Modelo não habilitado" afirmaria um estado
// antigo como atual (convenção 13, a forma "do momento"). A consulta segue o padrão do
// `queryClient` — relida ao montar e ao voltar o foco depois de obsoleta — e a curadoria a
// invalida a cada habilitar e retirar (design.md da change telas-curadoria-modelos, D5).
export function useProvidersQuery() {
  return useQuery({
    queryKey: PROVIDERS_KEY,
    queryFn: listProviders,
  });
}

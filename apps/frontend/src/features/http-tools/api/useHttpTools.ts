import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  activateHttpTool,
  createHttpTool,
  deactivateHttpTool,
  getHttpTool,
  listHttpToolOperations,
  listHttpTools,
  testSavedHttpToolToken,
  testUnsavedHttpToolToken,
  updateHttpTool,
} from './httpToolsApi';
import type { HttpTool, HttpToolInput, HttpToolTokenTestInput } from '../types/httpTool';

export function useHttpToolsQuery() {
  return useQuery({ queryKey: ['http-tools'], queryFn: listHttpTools });
}

export function useHttpToolQuery(id: string) {
  return useQuery({ queryKey: ['http-tools', id], queryFn: () => getHttpTool(id) });
}

// Só o Admin consulta as operações na edição (D3): o Operador não vê o aviso dos segredos e não paga a chamada.
export function useHttpToolOperationsQuery(id: string, options: { enabled: boolean }) {
  return useQuery({
    queryKey: ['http-tools', id, 'operations'],
    queryFn: () => listHttpToolOperations(id),
    enabled: options.enabled,
  });
}

function useWriteMutation<V>(mutationFn: (variables: V) => Promise<HttpTool>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: (tool: HttpTool) => {
      queryClient.setQueryData(['http-tools', tool.id], tool);
      void queryClient.invalidateQueries({ queryKey: ['http-tools'], exact: true });
    },
  });
}

export function useCreateHttpToolMutation() {
  return useWriteMutation((input: HttpToolInput) => createHttpTool(input));
}

export function useUpdateHttpToolMutation() {
  return useWriteMutation(({ id, input }: { id: string; input: HttpToolInput }) =>
    updateHttpTool(id, input),
  );
}

export function useActivateHttpToolMutation() {
  return useWriteMutation((id: string) => activateHttpTool(id));
}

export function useDeactivateHttpToolMutation() {
  return useWriteMutation((id: string) => deactivateHttpTool(id));
}

export function useTestUnsavedHttpToolTokenMutation() {
  return useMutation({
    mutationFn: (input: HttpToolTokenTestInput) => testUnsavedHttpToolToken(input),
  });
}

export function useTestSavedHttpToolTokenMutation() {
  return useMutation({ mutationFn: (id: string) => testSavedHttpToolToken(id) });
}

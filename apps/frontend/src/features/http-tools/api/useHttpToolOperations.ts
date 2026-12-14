import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { HttpToolOperationInput, HttpToolOperationTestRequest } from '../types/httpToolOperation';
import {
  createHttpToolOperation,
  deleteHttpToolOperation,
  getHttpToolOperation,
  listHttpToolOperations,
  previewHttpToolOperationDraft,
  testHttpToolOperation,
  updateHttpToolOperation,
} from './httpToolOperationsApi';

export const operationsKey = (id: string) => ['http-tools', id, 'operations'];

// A lista das operações: a mesma `queryKey` no detalhe (a tabela de endpoints) e na edição da Ferramenta (o aviso
// dos segredos, só para o Admin, que liga `enabled`).
export function useHttpToolOperationsQuery(id: string, options: { enabled: boolean } = { enabled: true }) {
  return useQuery({
    queryKey: operationsKey(id),
    queryFn: () => listHttpToolOperations(id),
    enabled: options.enabled,
  });
}

export function useHttpToolOperationQuery(id: string, operationId: string | undefined) {
  return useQuery({
    queryKey: [...operationsKey(id), operationId],
    queryFn: () => getHttpToolOperation(id, operationId!),
    enabled: operationId !== undefined,
  });
}

// Toda escrita de operação muda a lista e o `operationCount` da Ferramenta (no detalhe e na lista). A edição
// grava a operação no cache; a exclusão a tira, para a página que sai não buscar de novo e ver um 404.
function useOperationWrite<V, R>(
  id: string,
  mutationFn: (variables: V) => Promise<R>,
  onWritten?: (queryClient: ReturnType<typeof useQueryClient>, result: R) => void,
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: (result: R) => {
      onWritten?.(queryClient, result);
      void queryClient.invalidateQueries({ queryKey: operationsKey(id), exact: true });
      void queryClient.invalidateQueries({ queryKey: ['http-tools', id], exact: true });
      void queryClient.invalidateQueries({ queryKey: ['http-tools'], exact: true });
    },
  });
}

export function useCreateHttpToolOperationMutation(id: string) {
  return useOperationWrite(id, (input: HttpToolOperationInput) => createHttpToolOperation(id, input));
}

export function useUpdateHttpToolOperationMutation(id: string, operationId: string) {
  return useOperationWrite(
    id,
    (input: HttpToolOperationInput) => updateHttpToolOperation(id, operationId, input),
    (queryClient, operation) => queryClient.setQueryData([...operationsKey(id), operationId], operation),
  );
}

export function useDeleteHttpToolOperationMutation(id: string, operationId: string) {
  return useOperationWrite(
    id,
    () => deleteHttpToolOperation(id, operationId),
    (queryClient) => queryClient.removeQueries({ queryKey: [...operationsKey(id), operationId] }),
  );
}

export function usePreviewHttpToolOperationMutation(id: string) {
  return useMutation({
    mutationFn: (input: HttpToolOperationInput) => previewHttpToolOperationDraft(id, input),
  });
}

export function useTestHttpToolOperationMutation(id: string, operationId: string | undefined) {
  return useMutation({
    mutationFn: (request: HttpToolOperationTestRequest) => testHttpToolOperation(id, operationId, request),
  });
}

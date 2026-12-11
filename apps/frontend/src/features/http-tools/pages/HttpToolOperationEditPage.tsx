import { Alert, Group, Loader, Text } from '@mantine/core';
import { useParams } from 'react-router';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { is403 } from '../../../utils/failureNotice';
import { ApiError } from '../api/httpToolsApi';
import { useHttpToolQuery } from '../api/useHttpTools';
import { useHttpToolOperationQuery } from '../api/useHttpToolOperations';
import { OperationEditor } from './OperationEditor';

// A edição de endpoint (change telas-da-operacao, D1 e D2): /http-tools/:id/operations/:operationId/edit, para
// Admin e Operador, pré-preenchida de GET /http-tools/{id}/operations/{operationId}. Uma Ferramenta inativa continua
// editável, como na API.
export function HttpToolOperationEditPage() {
  const { id, operationId } = useParams<{ id: string; operationId: string }>();
  const toolQuery = useHttpToolQuery(id!);
  const operationQuery = useHttpToolOperationQuery(id!, operationId!);

  if (toolQuery.isLoading || operationQuery.isLoading) {
    return (
      <Group>
        <Loader size="sm" />
        <Text>Carregando endpoint...</Text>
      </Group>
    );
  }
  const error = toolQuery.error ?? operationQuery.error;
  if (error instanceof ApiError && error.status === 404) return <Alert color="red">Endpoint não encontrado.</Alert>;
  if (is403(error)) return <AccessDenied />;
  if (error || !toolQuery.data || !operationQuery.data) {
    return <Alert color="red">Não foi possível carregar o endpoint.</Alert>;
  }

  return <OperationEditor key={operationQuery.data.id} tool={toolQuery.data} operation={operationQuery.data} />;
}

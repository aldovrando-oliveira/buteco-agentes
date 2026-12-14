import { Alert, Group, Loader, Text } from '@mantine/core';
import { useParams } from 'react-router';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { is403 } from '../../../utils/failureNotice';
import { ApiError } from '../api/httpToolsApi';
import { useHttpToolQuery } from '../api/useHttpTools';
import { OperationEditor } from './OperationEditor';

// O cadastro de endpoint (change telas-da-operacao, D1): /http-tools/:id/operations/new, para Admin e Operador.
export function HttpToolOperationCreatePage() {
  const { id } = useParams<{ id: string }>();
  const { data, isLoading, error } = useHttpToolQuery(id!);

  if (isLoading) {
    return (
      <Group>
        <Loader size="sm" />
        <Text>Carregando ferramenta...</Text>
      </Group>
    );
  }
  if (error instanceof ApiError && error.status === 404) return <Alert color="red">Ferramenta não encontrada.</Alert>;
  if (is403(error)) return <AccessDenied />;
  if (error || !data) return <Alert color="red">Não foi possível carregar a ferramenta.</Alert>;

  return <OperationEditor tool={data} />;
}

import { useState } from 'react';
import { Alert, Group, Loader, Stack, Text, Title } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useNavigate, useParams } from 'react-router';
import { usePermissoes } from '../../../auth/session';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { BackLink } from '../../../components/layout/BackLink';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';
import { ApiError } from '../api/httpToolsApi';
import { useHttpToolQuery, useUpdateHttpToolMutation } from '../api/useHttpTools';
import { useHttpToolOperationsQuery } from '../api/useHttpToolOperations';
import { HttpToolForm } from '../components/HttpToolForm';
import type { HttpToolInput } from '../types/httpTool';
import { operationsWithSecrets } from '../utils/secretOperations';
import { HttpToolActionError } from './HttpToolActionError';
import { fieldErrorsFrom } from './fieldErrors';

// A edição da Ferramenta, para Admin e Operador (change telas-catalogo-de-ferramentas, D2 e D3). O Operador
// edita o que não é destino; o Admin vê o aviso dos segredos ao trocar a URL base, e só ele consulta as
// operações para isso.
export function HttpToolEditPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const pode = usePermissoes();
  const { data, isLoading, error } = useHttpToolQuery(id!);
  const operationsQuery = useHttpToolOperationsQuery(id!, {
    enabled: pode.alterarDestinoFerramenta,
  });
  const mutation = useUpdateHttpToolMutation();
  const [fieldErrors, setFieldErrors] = useState<Record<string, string> | undefined>();
  const [actionError, setActionError] = useState<unknown>();

  const handleSubmit = (input: HttpToolInput) => {
    setFieldErrors(undefined);
    setActionError(undefined);
    mutation.mutate(
      { id: id!, input },
      {
        onSuccess: (httpTool) => {
          notifications.show({
            color: 'green',
            title: 'Ferramenta atualizada',
            message: `"${httpTool.name}" foi atualizada.`,
          });
          navigate(`/http-tools/${httpTool.id}`);
        },
        onError: (mutationError) => {
          const errors = fieldErrorsFrom(mutationError);
          if (errors) {
            setFieldErrors(errors);
            return;
          }
          if (is403(mutationError)) {
            setActionError(mutationError);
            return;
          }
          notifyFailure(mutationError, {
            title: 'Erro ao atualizar a ferramenta',
            message: 'Não foi possível atualizar a ferramenta. Tente novamente.',
          });
        },
      },
    );
  };

  if (isLoading) {
    return (
      <Group>
        <Loader size="sm" />
        <Text>Carregando ferramenta...</Text>
      </Group>
    );
  }

  if (error instanceof ApiError && error.status === 404) {
    return <Alert color="red">Ferramenta não encontrada.</Alert>;
  }

  if (is403(error)) return <AccessDenied />;

  if (error || !data) {
    return <Alert color="red">Não foi possível carregar a ferramenta.</Alert>;
  }

  // Ausente: o aviso não se aplica (Operador). Nulo: a contagem é desconhecida (D3).
  const secretOperationsCount = !pode.alterarDestinoFerramenta
    ? undefined
    : operationsQuery.data
      ? operationsWithSecrets(operationsQuery.data)
      : null;

  return (
    <Stack>
      <BackLink to={`/http-tools/${id}`} label="Voltar à ferramenta" />
      <Title order={2}>Editar ferramenta</Title>
      <HttpToolActionError error={actionError} />
      <HttpToolForm
        onSubmit={handleSubmit}
        onCancel={() => navigate(`/http-tools/${id}`)}
        errors={fieldErrors}
        submitting={mutation.isPending}
        saved={data}
        canChangeDestination={pode.alterarDestinoFerramenta}
        secretOperationsCount={secretOperationsCount}
      />
    </Stack>
  );
}

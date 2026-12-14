import { useState } from 'react';
import { Stack, Title } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useNavigate } from 'react-router';
import { BackLink } from '../../../components/layout/BackLink';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';
import { useCreateHttpToolMutation } from '../api/useHttpTools';
import { HttpToolForm } from '../components/HttpToolForm';
import type { HttpToolInput } from '../types/httpTool';
import { HttpToolActionError } from './HttpToolActionError';
import { fieldErrorsFrom } from './fieldErrors';

// O cadastro da Ferramenta, só do Admin (rota na guarda SO_ADMIN; change telas-catalogo-de-ferramentas, D10).
export function HttpToolCreatePage() {
  const navigate = useNavigate();
  const mutation = useCreateHttpToolMutation();
  const [fieldErrors, setFieldErrors] = useState<Record<string, string> | undefined>();
  const [actionError, setActionError] = useState<unknown>();

  const handleSubmit = (input: HttpToolInput) => {
    setFieldErrors(undefined);
    setActionError(undefined);
    mutation.mutate(input, {
      onSuccess: (httpTool) => {
        notifications.show({
          color: 'green',
          title: 'Ferramenta cadastrada',
          message: `"${httpTool.name}" foi cadastrada.`,
        });
        navigate(`/http-tools/${httpTool.id}`);
      },
      onError: (error) => {
        const errors = fieldErrorsFrom(error);
        if (errors) {
          setFieldErrors(errors);
          return;
        }
        if (is403(error)) {
          setActionError(error);
          return;
        }
        notifyFailure(error, {
          title: 'Erro ao cadastrar a ferramenta',
          message: 'Não foi possível cadastrar a ferramenta. Tente novamente.',
        });
      },
    });
  };

  return (
    <Stack>
      <BackLink to="/http-tools" label="Ferramentas" />
      <Title order={2}>Nova ferramenta</Title>
      <HttpToolActionError error={actionError} />
      <HttpToolForm
        onSubmit={handleSubmit}
        onCancel={() => navigate('/http-tools')}
        errors={fieldErrors}
        submitting={mutation.isPending}
        canChangeDestination
      />
    </Stack>
  );
}

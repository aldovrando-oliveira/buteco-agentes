import { useState } from 'react';
import { Alert, Group, Loader, Stack, Text, Title } from '@mantine/core';
import { BackLink } from '../../../components/layout/BackLink';
import { notifications } from '@mantine/notifications';
import { useNavigate, useParams } from 'react-router';
import { useAgentQuery, useUpdateAgentMutation } from '../api/useAgents';
import { useProvidersQuery } from '../api/useProviders';
import { AgentForm } from '../components/AgentForm';
import { ApiError } from '../api/agentsApi';
import type { CreateAgentInput } from '../types/agent';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';
import { modelNotEnabled } from '../utils/modelAvailability';
import { MODEL_NOT_ENABLED_FORM } from '../utils/modelAvailabilityTexts';

function fieldErrorsFrom(error: unknown): Record<string, string> | undefined {
  if (error instanceof ApiError && error.status === 400 && error.problem?.errors) {
    return Object.fromEntries(
      Object.entries(error.problem.errors).map(([field, messages]) => [field, messages[0]]),
    );
  }
  return undefined;
}

export function AgentEditPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { data, isLoading, error } = useAgentQuery(id!);
  const providersQuery = useProvidersQuery();
  const mutation = useUpdateAgentMutation();
  const [fieldErrors, setFieldErrors] = useState<Record<string, string> | undefined>();

  const handleSubmit = (values: CreateAgentInput) => {
    setFieldErrors(undefined);
    mutation.mutate(
      { id: id!, input: values },
      {
        onSuccess: (agent) => {
          notifications.show({
            color: 'green',
            title: 'Agente atualizado',
            message: `"${agent.name}" foi atualizado com sucesso.`,
          });
          navigate(`/agents/${agent.id}`);
        },
        onError: (mutationError) => {
          const errors = fieldErrorsFrom(mutationError);
          if (errors) {
            setFieldErrors(errors);
            return;
          }
          notifyFailure(mutationError, {
            title: 'Erro ao atualizar agente',
            message: 'Não foi possível atualizar o agente. Tente novamente.',
          });
        },
      },
    );
  };

  if (isLoading || providersQuery.isLoading) {
    return (
      <Group>
        <Loader size="sm" />
        <Text>Carregando agente...</Text>
      </Group>
    );
  }

  if (error instanceof ApiError && error.status === 404) {
    return <Alert color="red">Agente não encontrado.</Alert>;
  }

  // O `403` da consulta principal é o papel (spec `panel-roles`, "O 403 na carga e na ação").
  if (is403(error)) return <AccessDenied />;

  if (error || !data) {
    return <Alert color="red">Não foi possível carregar o agente.</Alert>;
  }

  if (providersQuery.isError) {
    return <Alert color="red">Não foi possível carregar os provedores de LLM.</Alert>;
  }

  if (providersQuery.data?.length === 0) {
    return (
      <Alert color="yellow">
        Nenhum provedor de LLM configurado. Configure ao menos uma variável de ambiente antes de
        cadastrar agentes.
      </Alert>
    );
  }

  return (
    <Stack>
      <BackLink to={`/agents/${id}`} label="Voltar ao agente" />
      <Title order={2}>Editar agente</Title>
      <AgentForm
        onSubmit={handleSubmit}
        onCancel={() => navigate(`/agents/${id}`)}
        errors={fieldErrors}
        submitting={mutation.isPending}
        initialValues={{
          name: data.name,
          instructions: data.instructions,
          provider: data.provider ?? '',
          model: data.model ?? '',
          description: data.description,
          skills: data.skills,
        }}
        submitLabel="Salvar alterações"
        providers={providersQuery.data ?? []}
        // Sobre o agente GRAVADO, e não sobre o valor em edição: o aviso diz o estado do agente
        // até ele ser salvo com um modelo habilitado (D6).
        notice={modelNotEnabled(data, providersQuery.data) ? MODEL_NOT_ENABLED_FORM : undefined}
      />
    </Stack>
  );
}

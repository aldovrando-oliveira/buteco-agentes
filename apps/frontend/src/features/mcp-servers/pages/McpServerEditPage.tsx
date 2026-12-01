import { useState } from 'react';
import { Alert, Group, Loader, Stack, Text, Title } from '@mantine/core';
import { BackLink } from '../../../components/layout/BackLink';
import { notifications } from '@mantine/notifications';
import { useNavigate, useParams } from 'react-router';
import { useMcpServerQuery, useUpdateMcpServerMutation } from '../api/useMcpServers';
import { McpServerForm } from '../components/McpServerForm';
import { usePermissoes } from '../../../auth/session';
import { ApiError } from '../api/mcpServersApi';
import type { CreateMcpServerInput } from '../types/mcpServer';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';

function fieldErrorsFrom(error: unknown): Record<string, string> | undefined {
  if (error instanceof ApiError && error.status === 400 && error.problem?.errors) {
    return Object.fromEntries(
      Object.entries(error.problem.errors).map(([field, messages]) => [field, messages[0]]),
    );
  }
  return undefined;
}

export function McpServerEditPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  // Só o Admin troca a Url mantendo a credencial (change mcp-url-credencial-por-papel, D4).
  const pode = usePermissoes();
  const { data, isLoading, error } = useMcpServerQuery(id!);
  const mutation = useUpdateMcpServerMutation();
  const [fieldErrors, setFieldErrors] = useState<Record<string, string> | undefined>();

  const handleSubmit = (values: CreateMcpServerInput) => {
    setFieldErrors(undefined);
    mutation.mutate(
      { id: id!, input: values },
      {
        onSuccess: (mcpServer) => {
          notifications.show({
            color: 'green',
            title: 'Servidor MCP atualizado',
            message: `"${mcpServer.name}" foi atualizado com sucesso.`,
          });
          navigate(`/mcp-servers/${mcpServer.id}`);
        },
        onError: (mutationError) => {
          const errors = fieldErrorsFrom(mutationError);
          if (errors) {
            setFieldErrors(errors);
            return;
          }
          notifyFailure(mutationError, {
            title: 'Erro ao atualizar servidor MCP',
            message: 'Não foi possível atualizar o servidor MCP. Tente novamente.',
          });
        },
      },
    );
  };

  if (isLoading) {
    return (
      <Group>
        <Loader size="sm" />
        <Text>Carregando servidor MCP...</Text>
      </Group>
    );
  }

  if (error instanceof ApiError && error.status === 404) {
    return <Alert color="red">Servidor MCP não encontrado.</Alert>;
  }

  // O `403` da consulta principal é o papel (spec `panel-roles`, "O 403 na carga e na ação").
  if (is403(error)) return <AccessDenied />;

  if (error || !data) {
    return <Alert color="red">Não foi possível carregar o servidor MCP.</Alert>;
  }

  return (
    <Stack>
      <BackLink to={`/mcp-servers/${id}`} label="Voltar ao servidor" />
      <Title order={2}>Editar servidor MCP</Title>
      <McpServerForm
        onSubmit={handleSubmit}
        onCancel={() => navigate(`/mcp-servers/${id}`)}
        errors={fieldErrors}
        submitting={mutation.isPending}
        mode="edit"
        mcpServerId={data.id}
        keepsCredentialOnUrlChange={pode.manterCredencialAoMudarUrl}
        submitLabel="Salvar alterações"
        initialValues={{
          name: data.name,
          description: data.description,
          url: data.url,
          authType: data.authType,
          authHeaderName: data.authHeaderName ?? '',
          // A configuração OAuth salva (change telas-mcp-oauth-client-credentials, D6): nula nos
          // outros tipos, e o formulário usa os defaults (Basic, resource ligado) quando ausente.
          oauthTokenUrl: data.oauthTokenUrl ?? undefined,
          oauthClientId: data.oauthClientId ?? undefined,
          oauthScope: data.oauthScope ?? undefined,
          oauthClientAuthMethod: data.oauthClientAuthMethod ?? undefined,
          oauthAudience: data.oauthAudience ?? undefined,
          oauthSendResource: data.oauthSendResource ?? undefined,
        }}
      />
    </Stack>
  );
}

import { useState } from 'react';
import { Alert, Badge, Button, Grid, Group, Loader, Modal, Stack, Text } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { Link, useParams } from 'react-router';
import { usePermissoes } from '../../../auth/session';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { DetailHeader } from '../../../components/layout/DetailHeader';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';
import { useAgentsQuery } from '../../agents/api/useAgents';
import { ApiError } from '../api/httpToolsApi';
import {
  useActivateHttpToolMutation,
  useDeactivateHttpToolMutation,
  useHttpToolQuery,
  useTestSavedHttpToolTokenMutation,
} from '../api/useHttpTools';
import { useHttpToolOperationsQuery } from '../api/useHttpToolOperations';
import { HttpToolAgentsCard } from '../components/HttpToolAgentsCard';
import { HttpToolConfigCard } from '../components/HttpToolConfigCard';
import { HttpToolOperationsCard } from '../components/HttpToolOperationsCard';
import { TokenTestResultAlert, type TokenTestResult } from '../components/TokenTestResultAlert';
import { agentsUsingHttpTool } from '../utils/agentUsage';
import { deactivationText } from '../utils/deactivationText';
import { HttpToolActionError } from './HttpToolActionError';

// O detalhe da Ferramenta (change telas-catalogo-de-ferramentas, D7 e D9): as ações no cabeçalho, à direita,
// só para Admin e Operador (Editar, Testar conexão só com OAuth, Desativar com contorno vermelho, ou Ativar);
// sem card de desativação no corpo e sem exclusão (a API responde 405, e nada aqui sugere que a falta de
// exclusão torna a Ferramenta segura: convenção 13, D4 da #340). A tabela de endpoints (change telas-da-operacao, D11)
// vem abaixo, para os três papéis; a exclusão de um endpoint mora no cabeçalho da edição dele (D2).
export function HttpToolDetailPage() {
  const pode = usePermissoes();
  const { id } = useParams<{ id: string }>();
  const { data, isLoading, error } = useHttpToolQuery(id!);
  // Só para o card de agentes e o modal; uma falha aqui não impede o detalhe.
  const agentsQuery = useAgentsQuery();
  // A tabela de endpoints; uma falha aqui também não impede o detalhe.
  const operationsQuery = useHttpToolOperationsQuery(id!);
  const activateMutation = useActivateHttpToolMutation();
  const deactivateMutation = useDeactivateHttpToolMutation();
  const testMutation = useTestSavedHttpToolTokenMutation();
  const [testResult, setTestResult] = useState<TokenTestResult | undefined>();
  const [actionError, setActionError] = useState<unknown>();
  const [confirmOpened, { open: openConfirm, close: closeConfirm }] = useDisclosure(false);

  const onActionError = (failure: unknown, fallback: { title: string; message: string }) => {
    if (is403(failure)) {
      setActionError(failure);
      return;
    }
    notifyFailure(failure, fallback);
  };

  const handleActivate = () => {
    setActionError(undefined);
    activateMutation.mutate(id!, {
      onSuccess: (httpTool) =>
        notifications.show({
          color: 'green',
          title: 'Ferramenta ativada',
          message: `"${httpTool.name}" foi ativada.`,
        }),
      onError: (failure) =>
        onActionError(failure, {
          title: 'Erro ao ativar a ferramenta',
          message: 'Não foi possível ativar a ferramenta. Tente novamente.',
        }),
    });
  };

  const handleConfirmDeactivate = () => {
    setActionError(undefined);
    deactivateMutation.mutate(id!, {
      onSuccess: (httpTool) => {
        closeConfirm();
        notifications.show({
          color: 'green',
          title: 'Ferramenta desativada',
          message: `"${httpTool.name}" foi desativada.`,
        });
      },
      onError: (failure) => {
        closeConfirm();
        onActionError(failure, {
          title: 'Erro ao desativar a ferramenta',
          message: 'Não foi possível desativar a ferramenta. Tente novamente.',
        });
      },
    });
  };

  const handleTestToken = () => {
    testMutation.mutate(id!, {
      onSuccess: (result) => setTestResult({ ...result, testedAt: new Date() }),
      onError: () =>
        setTestResult({
          success: false,
          failureReason: null,
          message: 'Não foi possível testar a conexão. Tente novamente.',
          testedAt: new Date(),
        }),
    });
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

  const isOAuth = data.authType === 'OAuthClientCredentials';
  const affectedAgents = agentsQuery.data ? agentsUsingHttpTool(agentsQuery.data, data.id) : [];

  return (
    <Stack gap="md">
      <DetailHeader
        backTo="/http-tools"
        backLabel="Ferramentas"
        title={data.name}
        status={
          <Badge color={data.isActive ? 'green' : 'gray'}>
            {data.isActive ? 'Ativa' : 'Inativa'}
          </Badge>
        }
        description={data.description || undefined}
        actions={
          pode.escrever && (
            <>
              <Button component={Link} to={`/http-tools/${data.id}/edit`} variant="default">
                Editar
              </Button>
              {isOAuth && (
                <Button
                  variant="outline"
                  onClick={handleTestToken}
                  loading={testMutation.isPending}
                >
                  Testar conexão
                </Button>
              )}
              {data.isActive ? (
                <Button color="red" variant="outline" onClick={openConfirm}>
                  Desativar
                </Button>
              ) : (
                <Button
                  color="green"
                  variant="outline"
                  onClick={handleActivate}
                  loading={activateMutation.isPending}
                >
                  Ativar
                </Button>
              )}
            </>
          )
        }
      />

      <HttpToolActionError error={actionError} />
      {isOAuth && <TokenTestResultAlert result={testResult} />}

      <Grid gap="md" align="start">
        <Grid.Col span={{ base: 12, md: 5 }}>
          <HttpToolConfigCard httpTool={data} />
        </Grid.Col>
        <Grid.Col span={{ base: 12, md: 7 }}>
          <HttpToolAgentsCard httpToolId={data.id} agents={agentsQuery.data} />
        </Grid.Col>
      </Grid>

      <HttpToolOperationsCard
        httpToolId={data.id}
        operations={operationsQuery.data}
        failed={operationsQuery.isError}
        agents={agentsQuery.data}
        canEdit={pode.escrever}
      />

      <Modal opened={confirmOpened} onClose={closeConfirm} title="Desativar ferramenta">
        <Stack gap="sm">
          <Text size="sm" data-testid="deactivate-text">
            {deactivationText(data.operationCount)}
          </Text>
          {affectedAgents.length > 0 ? (
            <Alert color="yellow" data-testid="deactivate-affected-agents">
              Afeta {affectedAgents.length} {affectedAgents.length === 1 ? 'agente' : 'agentes'}:{' '}
              {affectedAgents.map((usage) => usage.agent.name).join(', ')}
            </Alert>
          ) : (
            <Text size="sm" c="dimmed" data-testid="deactivate-no-agents">
              Nenhum agente usa esta ferramenta no momento.
            </Text>
          )}
        </Stack>

        <Group justify="flex-end" mt="md">
          <Button variant="default" onClick={closeConfirm}>
            Cancelar
          </Button>
          <Button
            color="red"
            onClick={handleConfirmDeactivate}
            loading={deactivateMutation.isPending}
          >
            Desativar
          </Button>
        </Group>
      </Modal>
    </Stack>
  );
}

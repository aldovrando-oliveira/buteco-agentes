import { useEffect } from 'react';
import {
  Alert,
  Anchor,
  Badge,
  Button,
  Checkbox,
  Collapse,
  Group,
  Loader,
  Stack,
  Text,
} from '@mantine/core';
import { Link } from 'react-router';
import { useHttpToolOperationsQuery } from '../../http-tools/api/useHttpToolOperations';
import type { HttpTool } from '../../http-tools/types/httpTool';
import type { HttpToolOperation } from '../../http-tools/types/httpToolOperation';
import { boxState, totalOperations } from '../utils/httpToolBindingDraft';

interface AgentHttpToolRowProps {
  httpTool: HttpTool;
  /** Os ids das operações desta Ferramenta marcadas no rascunho. */
  markedOperationIds: string[];
  expanded: boolean;
  /** "Marcar todas" pedido antes de a lista chegar (D4): busca e marca quando ela responder. */
  markAllPending: boolean;
  /**
   * Vinculada no estado salvo do agente (D4): a lista é buscada ao abrir a aba, para a colisão antecipada ver a
   * Ferramenta nova marcada contra a já vinculada sem ninguém expandir esta.
   */
  boundOnOpen: boolean;
  /** O Leitor, ou a seção travada pela edição da outra (V5): caixas desabilitadas, "Ver funções" continua. */
  readOnly: boolean;
  /** As operações desta Ferramenta numa colisão vista (D6). */
  collidingOperationIds: string[];
  onToggleTool: () => void;
  onToggleOperation: (operationId: string, checked: boolean) => void;
  onToggleExpanded: () => void;
  onOperationsLoaded: (operations: HttpToolOperation[]) => void;
  onOperationsFailed: () => void;
}

// Uma Ferramenta na seção Ferramentas da aba do agente (change aba-ferramentas-do-agente), no padrão de linha do
// AgentMcpServerRow. A linha é dona da consulta das funções (D4): ao abrir a aba, só a da Ferramenta já vinculada
// ao agente; as outras ao expandir ou com "marcar todas" pendente. O `M` vem do `operationCount` até a lista chegar.
export function AgentHttpToolRow({
  httpTool,
  markedOperationIds,
  expanded,
  markAllPending,
  boundOnOpen,
  readOnly,
  collidingOperationIds,
  onToggleTool,
  onToggleOperation,
  onToggleExpanded,
  onOperationsLoaded,
  onOperationsFailed,
}: AgentHttpToolRowProps) {
  const operationsQuery = useHttpToolOperationsQuery(httpTool.id, {
    enabled: boundOnOpen || expanded || markAllPending,
  });
  const operations = operationsQuery.data;

  useEffect(() => {
    if (operations) {
      onOperationsLoaded(operations);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [operations]);

  useEffect(() => {
    if (operationsQuery.isError) {
      onOperationsFailed();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [operationsQuery.isError]);

  const total = totalOperations(httpTool, operations);
  const marked = markedOperationIds.length;
  const state = boxState(marked, total);
  const withoutEndpoints = total === 0 && marked === 0;
  const waiting = markAllPending && operationsQuery.isFetching;

  const summary = withoutEndpoints
    ? 'Sem endpoints'
    : marked === 0
      ? 'Não vinculado'
      : `${marked} de ${total} selecionadas`;

  return (
    <Stack gap="xs" data-testid={`agent-http-tool-row-${httpTool.id}`}>
      <Group justify="space-between" wrap="nowrap" align="flex-start">
        <Group gap="xs" wrap="nowrap" align="flex-start" style={{ minWidth: 0 }}>
          <Checkbox
            checked={state === 'checked'}
            indeterminate={state === 'indeterminate'}
            disabled={readOnly || withoutEndpoints || waiting}
            onChange={onToggleTool}
            aria-label={httpTool.name}
          />
          <Stack gap={2} style={{ minWidth: 0 }}>
            <Group gap="xs" wrap="nowrap">
              <Anchor component={Link} to={`/http-tools/${httpTool.id}`} size="sm" fw={600}>
                {httpTool.name}
              </Anchor>
              {!httpTool.isActive && <Badge color="gray">Inativa</Badge>}
            </Group>
            <Text size="xs" ff="monospace" c="dimmed" truncate>
              {httpTool.baseUrl}
            </Text>
          </Stack>
        </Group>
        <Group gap="sm" wrap="nowrap">
          {waiting && <Loader size="xs" />}
          <Text size="sm" c="dimmed">
            {summary}
          </Text>
          <Button variant="subtle" size="xs" onClick={onToggleExpanded}>
            {expanded ? 'Ocultar funções' : 'Ver funções'}
          </Button>
        </Group>
      </Group>

      {/* D8: o vínculo da inativa fica gravado, e a execução não oferece as funções dela (#344, #345). Para a ativa,
          nenhum texto diz que as funções "estão sendo oferecidas": a execução tem outros motivos para tirar uma. */}
      {marked > 0 && !httpTool.isActive && (
        <Alert color="yellow" ml={40} data-testid={`inactive-bound-http-tool-${httpTool.id}`}>
          Ferramenta inativa: o vínculo continua gravado, mas as funções marcadas aqui não são oferecidas ao agente
          enquanto ela estiver inativa.
        </Alert>
      )}

      <Collapse expanded={expanded}>
        <Stack gap="xs" pl={40} pr="md" pb="xs">
          {operationsQuery.isLoading && (
            <Group gap="xs">
              <Loader size="xs" />
              <Text size="sm">Buscando funções...</Text>
            </Group>
          )}

          {operationsQuery.isError && (
            <Alert color="red">
              <Stack gap="xs" align="flex-start">
                <Text size="sm">Não foi possível carregar as funções desta Ferramenta.</Text>
                <Button size="xs" variant="outline" onClick={() => operationsQuery.refetch()}>
                  Tentar novamente
                </Button>
              </Stack>
            </Alert>
          )}

          {operations?.length === 0 && (
            <Text size="sm" c="dimmed">
              Esta Ferramenta não tem endpoints.
            </Text>
          )}

          {operations?.map((operation) => (
            <Group
              key={operation.id}
              gap="xs"
              wrap="nowrap"
              align="flex-start"
              data-testid={`agent-http-tool-operation-${operation.id}`}
            >
              <Checkbox
                checked={markedOperationIds.includes(operation.id)}
                disabled={readOnly}
                onChange={(event) => onToggleOperation(operation.id, event.currentTarget.checked)}
                aria-label={operation.functionName}
                mt={2}
              />
              <Stack gap={2} style={{ minWidth: 0 }}>
                <Group gap="xs" wrap="nowrap">
                  <Badge variant="light" color="gray" radius="sm">
                    {operation.method}
                  </Badge>
                  <Text size="sm" ff="monospace">
                    {operation.functionName}
                  </Text>
                  {collidingOperationIds.includes(operation.id) && (
                    <Badge color="yellow">Nome repetido</Badge>
                  )}
                </Group>
                <Text size="xs" c="dimmed">
                  {operation.functionDescription}
                </Text>
              </Stack>
            </Group>
          ))}
        </Stack>
      </Collapse>
    </Stack>
  );
}

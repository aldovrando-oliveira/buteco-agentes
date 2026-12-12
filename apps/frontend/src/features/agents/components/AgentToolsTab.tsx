import { useMemo, useState } from 'react';
import { Alert, Button, Card, Stack, Text, Title } from '@mantine/core';
import { SectionedCard } from '../../../components/data/SectionedCard';
import { notifications } from '@mantine/notifications';
import { Link } from 'react-router';
import { UnsavedChangesBar } from '../../../components/feedback/UnsavedChangesBar';
import { UnsavedChangesModal } from '../../../components/feedback/UnsavedChangesModal';
import { useUnsavedChangesGuard } from '../../../hooks/useUnsavedChangesGuard';
import { ApiError } from '../api/agentsApi';
import {
  useReplaceAgentHttpToolsMutation,
  useReplaceAgentMcpServersMutation,
} from '../api/useAgents';
import { AgentMcpServerRow } from './AgentMcpServerRow';
import { AgentHttpToolsSection, type HttpToolsSubmitError } from './AgentHttpToolsSection';
import type { Agent } from '../types/agent';
import type { McpServer } from '../../mcp-servers/types/mcpServer';
import type { HttpTool } from '../../http-tools/types/httpTool';
import type { HttpToolOperation } from '../../http-tools/types/httpToolOperation';
import { useHttpToolsQuery } from '../../http-tools/api/useHttpTools';
import {
  boxState,
  draftFromAgent,
  isDraftDirty,
  markAll,
  operationIdsToSend,
  pruneToOperations,
  seenCollisions,
  toggleOperation,
  totalOperations,
  unmarkAll,
  type HttpToolDraft,
  type OperationsByTool,
} from '../utils/httpToolBindingDraft';
import { notifyFailure } from '../../../utils/notifyFailure';
import { usePermissoes } from '../../../auth/session';

interface AgentToolsTabProps {
  agent: Agent;
  mcpServers: McpServer[];
}

type Links = Record<string, string[]>;

// A seção em edição (V5 da #340; change aba-ferramentas-do-agente, D5): mexer numa trava a outra até salvar ou
// descartar, e cada uma mantém o seu PUT.
type Section = 'mcp' | 'http';

function linksFromAgent(agent: Agent): Links {
  return Object.fromEntries(
    agent.mcpServers.map((mcpServer) => [mcpServer.id, [...mcpServer.allowedTools]]),
  );
}

// Forma canônica do vínculo: a ordem em que servidores e tools foram
// marcados não é diferença, então o diff compara conjuntos ordenados.
function normalize(links: Links): string {
  return JSON.stringify(
    Object.keys(links)
      .sort()
      .map((mcpServerId) => [mcpServerId, [...links[mcpServerId]].sort()]),
  );
}

// Os textos da barra e do aviso ao sair, por seção (D5). Os do MCP são os de antes da seção Ferramentas existir, e
// "Salvar vínculo" vale para as duas (decisão do dono, 11/12/2026; a troca para "Salvar" é a #376).
const BAR_TEXTS: Record<Section, { message: string; savingMessage: string; leaveMessage: string }> = {
  mcp: {
    message: 'Alterações não salvas neste vínculo',
    savingMessage: 'Validando as tools nos servidores MCP…',
    leaveMessage: 'As alterações neste vínculo com servidores MCP serão descartadas.',
  },
  http: {
    message: 'Alterações não salvas nas Ferramentas deste agente',
    savingMessage: 'Salvando as Ferramentas…',
    leaveMessage: 'As alterações nas Ferramentas deste agente serão descartadas.',
  },
};

export function AgentToolsTab({ agent, mcpServers }: AgentToolsTabProps) {
  // O que o papel da sessão pode (spec `panel-roles`; change papeis-no-painel, D2).
  const pode = usePermissoes();

  // --- Servidores MCP (o comportamento de antes da seção Ferramentas) ---
  const mutation = useReplaceAgentMcpServersMutation(agent.id);
  const savedLinks = useMemo(() => linksFromAgent(agent), [agent]);
  const [draft, setDraft] = useState<Links>(() => linksFromAgent(agent));
  const [expanded, setExpanded] = useState<Record<string, boolean>>({});
  const [submitError, setSubmitError] = useState<{ title: string; detail?: string } | undefined>();

  // --- Ferramentas (spec agent-http-tool-binding-ui) ---
  const httpToolsQuery = useHttpToolsQuery();
  const httpMutation = useReplaceAgentHttpToolsMutation(agent.id);
  // O vínculo salvo vem do `agent`; o salvamento o adianta com o agente devolvido até o `agent` mudar (o cache do
  // detalhe recebe o mesmo agente pela mutação), sem efeito que sincronize estado.
  const [savedByMutation, setSavedByMutation] = useState<{ for: Agent; saved: HttpToolDraft }>();
  const savedHttp = useMemo(
    () => (savedByMutation?.for === agent ? savedByMutation.saved : draftFromAgent(agent)),
    [agent, savedByMutation],
  );
  const [httpDraft, setHttpDraft] = useState<HttpToolDraft>(() => draftFromAgent(agent));
  const [httpExpanded, setHttpExpanded] = useState<Record<string, boolean>>({});
  const [markAllPending, setMarkAllPending] = useState<Record<string, boolean>>({});
  const [operationsByTool, setOperationsByTool] = useState<OperationsByTool>({});
  const [httpSubmitError, setHttpSubmitError] = useState<HttpToolsSubmitError | undefined>();

  const isDirty = normalize(draft) !== normalize(savedLinks);
  // A operação vinculada que a lista lida não tem mais (excluída entre as leituras) sai do rascunho e também da base
  // da comparação: o servidor já não a tem, e ela não é alteração do operador (D3).
  const savedHttpComparable = Object.entries(operationsByTool).reduce(
    (saved, [httpToolId, operations]) => pruneToOperations(saved, httpToolId, operations),
    savedHttp,
  );
  const isHttpDirty = isDraftDirty(httpDraft, savedHttpComparable);

  const editing: Section | null =
    mutation.isPending || isDirty ? 'mcp' : httpMutation.isPending || isHttpDirty ? 'http' : null;
  const guard = useUnsavedChangesGuard(isDirty || isHttpDirty);

  const catalog = httpToolsQuery.data ?? [];
  const collisions = seenCollisions(httpDraft, catalog, operationsByTool);

  const boundServerIds = Object.keys(draft);
  const allowedToolCount = boundServerIds.reduce(
    (total, mcpServerId) => total + draft[mcpServerId].length,
    0,
  );
  const boundWithoutTools = mcpServers.filter(
    (mcpServer) => mcpServer.id in draft && draft[mcpServer.id].length === 0,
  );

  const handleToggleSelected = (mcpServerId: string, selected: boolean) => {
    setDraft((previous) => {
      if (selected) {
        return { ...previous, [mcpServerId]: previous[mcpServerId] ?? [] };
      }
      return Object.fromEntries(Object.entries(previous).filter(([id]) => id !== mcpServerId));
    });
    // Marcar vincula, expande e dispara a descoberta no mesmo gesto
    // (Decision 9 do design.md).
    if (selected) {
      setExpanded((previous) => ({ ...previous, [mcpServerId]: true }));
    }
  };

  const handleToggleTool = (mcpServerId: string, toolName: string, checked: boolean) => {
    setDraft((previous) => {
      if (!(mcpServerId in previous)) {
        return previous;
      }
      const current = previous[mcpServerId];
      const next = checked ? [...current, toolName] : current.filter((tool) => tool !== toolName);
      return { ...previous, [mcpServerId]: next };
    });
  };

  // Tool salva que o servidor não oferece mais sai da seleção em silêncio:
  // não é erro do usuário nem tem ação possível.
  const handleToolsDiscovered = (mcpServerId: string, toolNames: string[]) => {
    setDraft((previous) => {
      if (!(mcpServerId in previous)) {
        return previous;
      }
      const filtered = previous[mcpServerId].filter((tool) => toolNames.includes(tool));
      if (filtered.length === previous[mcpServerId].length) {
        return previous;
      }
      return { ...previous, [mcpServerId]: filtered };
    });
  };

  const handleSave = () => {
    setSubmitError(undefined);
    const bindings = Object.entries(draft).map(([mcpServerId, allowedTools]) => ({
      mcpServerId,
      allowedTools,
    }));

    mutation.mutate(bindings, {
      onSuccess: (updated) => {
        setDraft(linksFromAgent(updated));
        notifications.show({
          color: 'green',
          title: 'Vínculo salvo',
          message: `Os servidores MCP de "${agent.name}" foram atualizados com sucesso.`,
        });
      },
      onError: (error) => {
        // 502 é falha de handshake com um servidor específico durante a
        // validação atômica: nada foi salvo, e o rascunho continua intacto
        // para o operador corrigir e tentar de novo.
        if (error instanceof ApiError && error.status === 502) {
          setSubmitError({
            title: error.problem?.title ?? error.message,
            detail: error.problem?.detail,
          });
          return;
        }
        notifyFailure(error, {
          title: 'Erro ao salvar vínculo',
          message: 'Não foi possível atualizar os servidores MCP do agente. Tente novamente.',
        });
      },
    });
  };

  // A caixa da Ferramenta (D4): marcada desmarca todas, sem precisar da lista; desmarcada ou intermediária marca
  // todas, e, sem a lista, expande e pede "marcar todas" para quando ela chegar.
  const handleToggleHttpTool = (httpTool: HttpTool) => {
    const operations = operationsByTool[httpTool.id];
    const marked = httpDraft[httpTool.id]?.length ?? 0;
    if (boxState(marked, totalOperations(httpTool, operations)) === 'checked') {
      setHttpDraft((previous) => unmarkAll(previous, httpTool.id));
      return;
    }
    if (operations) {
      setHttpDraft((previous) => markAll(previous, httpTool.id, operations));
      return;
    }
    setMarkAllPending((previous) => ({ ...previous, [httpTool.id]: true }));
    setHttpExpanded((previous) => ({ ...previous, [httpTool.id]: true }));
  };

  const handleOperationsLoaded = (httpToolId: string, operations: HttpToolOperation[]) => {
    setOperationsByTool((previous) =>
      previous[httpToolId] === operations ? previous : { ...previous, [httpToolId]: operations },
    );
    const pending = markAllPending[httpToolId] ?? false;
    setHttpDraft((previous) =>
      pending ? markAll(previous, httpToolId, operations) : pruneToOperations(previous, httpToolId, operations),
    );
    if (pending) {
      setMarkAllPending((previous) => ({ ...previous, [httpToolId]: false }));
    }
  };

  // Falha ao buscar a lista: o "marcar todas" pendente é descartado sem marcar nada; a falha aparece na linha.
  const handleOperationsFailed = (httpToolId: string) => {
    setMarkAllPending((previous) =>
      previous[httpToolId] ? { ...previous, [httpToolId]: false } : previous,
    );
  };

  const handleSaveHttp = () => {
    setHttpSubmitError(undefined);
    httpMutation.mutate(operationIdsToSend(httpDraft, catalog, operationsByTool), {
      onSuccess: (updated) => {
        const saved = draftFromAgent(updated);
        setSavedByMutation({ for: agent, saved });
        setHttpDraft(saved);
        notifications.show({
          color: 'green',
          title: 'Ferramentas salvas',
          message: `As Ferramentas de "${agent.name}" foram atualizadas.`,
        });
      },
      onError: (error) => {
        // O 400 é a recusa da API (colisão que a tela não viu, operação excluída no meio, conjunto ausente): as
        // mensagens vão para o aviso como vieram, sem interpretação, e o rascunho e a trava ficam (D6).
        if (error instanceof ApiError && error.status === 400) {
          const messages = error.problem?.errors?.operationIds ?? [];
          setHttpSubmitError({
            title: 'Nenhuma alteração foi salva',
            messages:
              messages.length > 0
                ? messages
                : [error.problem?.detail ?? error.problem?.title ?? error.message],
          });
          return;
        }
        notifyFailure(error, {
          title: 'Erro ao salvar as Ferramentas',
          message: 'Não foi possível atualizar as Ferramentas do agente. Tente novamente.',
        });
      },
    });
  };

  const mcpLocked = editing === 'http';
  const httpLocked = editing === 'mcp';

  return (
    <Stack gap="xl">
      <Stack gap="sm">
        <Title order={3} size="h4">
          Servidores MCP
        </Title>

        {mcpServers.length === 0 ? (
          <Card withBorder style={{ borderStyle: 'dashed' }}>
            <Stack align="center" gap="sm" py="md">
              <Text size="sm" c="dimmed">
                Nenhum servidor MCP cadastrado ainda.
              </Text>
              {pode.escrever && (
                <Button component={Link} to="/mcp-servers/new">
                  Cadastrar servidor MCP
                </Button>
              )}
            </Stack>
          </Card>
        ) : (
          <>
            <Text size="sm" c="dimmed">
              {boundServerIds.length}{' '}
              {boundServerIds.length === 1 ? 'servidor vinculado' : 'servidores vinculados'} ·{' '}
              {allowedToolCount} {allowedToolCount === 1 ? 'tool permitida' : 'tools permitidas'} ·
              as tools são descobertas ao vivo em cada servidor
            </Text>

            {mcpLocked && (
              <Alert color="blue" data-testid="mcp-servers-locked-note">
                Salve ou descarte as alterações em Ferramentas para editar os servidores MCP.
              </Alert>
            )}

            {submitError && (
              <Alert color="red" title={submitError.title} data-testid="binding-submit-error">
                {submitError.detail ?? 'Nenhum vínculo foi salvo. Corrija e tente novamente.'}
              </Alert>
            )}

            {boundWithoutTools.length > 0 && (
              <Alert color="yellow" title="Vinculado sem tools" data-testid="bound-without-tools-callout">
                {boundWithoutTools.map((mcpServer) => mcpServer.name).join(', ')}{' '}
                {boundWithoutTools.length === 1 ? 'está vinculado' : 'estão vinculados'} sem nenhuma
                tool marcada. Nenhuma ferramenta desses servidores será oferecida ao modelo em runtime.
              </Alert>
            )}

            <SectionedCard>
              {mcpServers.map((mcpServer) => (
                <SectionedCard.Row key={mcpServer.id}>
                  <AgentMcpServerRow
                    mcpServer={mcpServer}
                    selected={mcpServer.id in draft}
                    readOnly={!pode.escrever || mcpLocked}
                    allowedTools={draft[mcpServer.id] ?? []}
                    expanded={expanded[mcpServer.id] ?? false}
                    onToggleSelected={(selected) => handleToggleSelected(mcpServer.id, selected)}
                    onToggleExpanded={() =>
                      setExpanded((previous) => ({
                        ...previous,
                        [mcpServer.id]: !(previous[mcpServer.id] ?? false),
                      }))
                    }
                    onToggleTool={(toolName, checked) =>
                      handleToggleTool(mcpServer.id, toolName, checked)
                    }
                    onToolsDiscovered={(toolNames) =>
                      handleToolsDiscovered(mcpServer.id, toolNames)
                    }
                  />
                </SectionedCard.Row>
              ))}
            </SectionedCard>
          </>
        )}
      </Stack>

      <Stack gap="sm">
        <Title order={3} size="h4">
          Ferramentas
        </Title>
        <AgentHttpToolsSection
          httpTools={httpToolsQuery.data}
          isLoading={httpToolsQuery.isLoading}
          isError={httpToolsQuery.isError}
          draft={httpDraft}
          expanded={httpExpanded}
          markAllPending={markAllPending}
          boundOnOpen={savedHttp}
          readOnly={!pode.escrever}
          locked={httpLocked}
          collisions={collisions}
          submitError={httpSubmitError}
          canCreate={pode.alterarDestinoFerramenta}
          onToggleTool={handleToggleHttpTool}
          onToggleOperation={(httpToolId, operationId, checked) =>
            setHttpDraft((previous) => toggleOperation(previous, httpToolId, operationId, checked))
          }
          onToggleExpanded={(httpToolId) =>
            setHttpExpanded((previous) => ({
              ...previous,
              [httpToolId]: !(previous[httpToolId] ?? false),
            }))
          }
          onOperationsLoaded={handleOperationsLoaded}
          onOperationsFailed={handleOperationsFailed}
        />
      </Stack>

      {pode.escrever && editing === 'mcp' && (
        <UnsavedChangesBar
          message={BAR_TEXTS.mcp.message}
          saveLabel="Salvar vínculo"
          savingMessage={BAR_TEXTS.mcp.savingMessage}
          saving={mutation.isPending}
          onDiscard={() => {
            setSubmitError(undefined);
            setDraft(linksFromAgent(agent));
          }}
          onSave={handleSave}
        />
      )}

      {pode.escrever && editing === 'http' && (
        <UnsavedChangesBar
          message={BAR_TEXTS.http.message}
          saveLabel="Salvar vínculo"
          savingMessage={BAR_TEXTS.http.savingMessage}
          saving={httpMutation.isPending}
          saveDisabled={collisions.length > 0}
          onDiscard={() => {
            setHttpSubmitError(undefined);
            setHttpDraft(savedHttpComparable);
          }}
          onSave={handleSaveHttp}
        />
      )}

      <UnsavedChangesModal
        opened={guard.isBlocked}
        message={BAR_TEXTS[isHttpDirty && !isDirty ? 'http' : 'mcp'].leaveMessage}
        onConfirm={guard.confirmNavigation}
        onCancel={guard.cancelNavigation}
      />
    </Stack>
  );
}

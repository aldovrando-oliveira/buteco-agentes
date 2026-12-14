import { Alert, Button, Card, Group, List, Loader, Stack, Text } from '@mantine/core';
import { Link } from 'react-router';
import { SectionedCard } from '../../../components/data/SectionedCard';
import type { HttpTool } from '../../http-tools/types/httpTool';
import type { HttpToolOperation } from '../../http-tools/types/httpToolOperation';
import type { HttpToolDraft, SeenCollision } from '../utils/httpToolBindingDraft';
import { AgentHttpToolRow } from './AgentHttpToolRow';

export interface HttpToolsSubmitError {
  title: string;
  messages: string[];
}

interface AgentHttpToolsSectionProps {
  httpTools: HttpTool[] | undefined;
  isLoading: boolean;
  isError: boolean;
  draft: HttpToolDraft;
  expanded: Record<string, boolean>;
  markAllPending: Record<string, boolean>;
  /** As Ferramentas vinculadas no estado salvo: as funções delas são buscadas ao abrir a aba (D4). */
  boundOnOpen: HttpToolDraft;
  /** O Leitor (spec `panel-roles`): vê as caixas como o vínculo lido, sem editar. */
  readOnly: boolean;
  /** Os Servidores MCP com alteração não salva travam esta seção (V5). */
  locked: boolean;
  collisions: SeenCollision[];
  submitError: HttpToolsSubmitError | undefined;
  /** "Nova ferramenta" no vazio: só o Admin cadastra Ferramenta (V2). */
  canCreate: boolean;
  onToggleTool: (httpTool: HttpTool) => void;
  onToggleOperation: (httpToolId: string, operationId: string, checked: boolean) => void;
  onToggleExpanded: (httpToolId: string) => void;
  onOperationsLoaded: (httpToolId: string, operations: HttpToolOperation[]) => void;
  onOperationsFailed: (httpToolId: string) => void;
}

function toolNames(names: string[]): string {
  return names.length <= 1
    ? names.join('')
    : `${names.slice(0, -1).join(', ')} e em ${names[names.length - 1]}`;
}

// A seção Ferramentas da aba Ferramentas do agente (spec `agent-http-tool-binding-ui`; change
// aba-ferramentas-do-agente). O estado é do AgentToolsTab, dono das duas seções, da barra e da guarda (D1).
export function AgentHttpToolsSection({
  httpTools,
  isLoading,
  isError,
  draft,
  expanded,
  markAllPending,
  boundOnOpen,
  readOnly,
  locked,
  collisions,
  submitError,
  canCreate,
  onToggleTool,
  onToggleOperation,
  onToggleExpanded,
  onOperationsLoaded,
  onOperationsFailed,
}: AgentHttpToolsSectionProps) {
  if (isLoading) {
    return (
      <Group>
        <Loader size="sm" />
        <Text>Carregando Ferramentas…</Text>
      </Group>
    );
  }

  if (isError || !httpTools) {
    return <Alert color="red">Não foi possível carregar as Ferramentas.</Alert>;
  }

  if (httpTools.length === 0) {
    return (
      <Card withBorder style={{ borderStyle: 'dashed' }}>
        <Stack align="center" gap="sm" py="md">
          <Text size="sm" c="dimmed">
            Nenhuma Ferramenta cadastrada ainda.
          </Text>
          {canCreate && (
            <Button component={Link} to="/http-tools/new">
              Nova ferramenta
            </Button>
          )}
        </Stack>
      </Card>
    );
  }

  const collidingIds = collisions.flatMap((collision) => collision.operationIds);

  return (
    <Stack gap="sm">
      <Text size="sm" c="dimmed">
        Marque as funções que este agente pode chamar. Um endpoint cadastrado depois numa Ferramenta não entra sozinho
        no agente: ele aparece aqui desmarcado.
      </Text>
      {/* D7: a colisão com MCP, conhecimento ou delegação não é recusa, e a tela não a calcula nem afirma o nome
          final, que a API não expõe (spec agent-tool-namespace, precedência). */}
      <Text size="xs" c="dimmed" data-testid="http-tools-dedupe-note">
        Se o nome de uma função coincidir com o de uma tool de servidor MCP, de conhecimento ou de delegação deste
        agente, a função chega ao modelo com outro nome; as outras tools mantêm o seu.
      </Text>

      {locked && (
        <Alert color="blue" data-testid="http-tools-locked-note">
          Salve ou descarte as alterações em Servidores MCP para editar as Ferramentas.
        </Alert>
      )}

      {submitError && (
        <Alert color="red" title={submitError.title} data-testid="http-tools-submit-error">
          {submitError.messages.length > 0 && (
            <List size="sm">
              {submitError.messages.map((message) => (
                <List.Item key={message}>{message}</List.Item>
              ))}
            </List>
          )}
        </Alert>
      )}

      {collisions.map((collision) => (
        <Alert
          key={collision.functionName}
          color="yellow"
          title="Nome de função repetido"
          data-testid={`http-tools-collision-${collision.functionName}`}
        >
          A função {collision.functionName} está marcada em{' '}
          {toolNames(collision.httpTools.map((tool) => tool.name))}. Um agente não recebe duas funções com o mesmo
          nome: desmarque uma delas para salvar.
        </Alert>
      ))}

      <SectionedCard>
        {httpTools.map((httpTool) => (
          <SectionedCard.Row key={httpTool.id}>
            <AgentHttpToolRow
              httpTool={httpTool}
              markedOperationIds={draft[httpTool.id] ?? []}
              expanded={expanded[httpTool.id] ?? false}
              markAllPending={markAllPending[httpTool.id] ?? false}
              boundOnOpen={httpTool.id in boundOnOpen}
              readOnly={readOnly || locked}
              collidingOperationIds={collidingIds}
              onToggleTool={() => onToggleTool(httpTool)}
              onToggleOperation={(operationId, checked) =>
                onToggleOperation(httpTool.id, operationId, checked)
              }
              onToggleExpanded={() => onToggleExpanded(httpTool.id)}
              onOperationsLoaded={(operations) => onOperationsLoaded(httpTool.id, operations)}
              onOperationsFailed={() => onOperationsFailed(httpTool.id)}
            />
          </SectionedCard.Row>
        ))}
      </SectionedCard>
    </Stack>
  );
}

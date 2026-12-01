import { Anchor, Badge, Group, Stack, Table, Text } from '@mantine/core';
import { SectionedCard } from '../../../components/data/SectionedCard';
import { SectionLabel } from '../../../components/data/SectionLabel';
import { Link } from 'react-router';
import type { Agent } from '../types/agent';
import { MODEL_NOT_ENABLED_BADGE } from '../utils/modelAvailabilityTexts';

interface AgentTableProps {
  agents: Agent[];
  /**
   * Os ids dos agentes com modelo não habilitado, calculados pela página com a regra de
   * `utils/modelAvailability.ts` (design.md da change telas-curadoria-modelos, D5 e D6). Vazio
   * enquanto `GET /providers` não respondeu: o selo só aparece quando se sabe.
   */
  modelNotEnabledIds?: ReadonlySet<string>;
}

// Resumo do vínculo com servidores MCP daquele agente. Sai de
// `agent.mcpServers`, que a listagem já recebe — soma simples com um único
// consumidor, por isso vive aqui e não em módulo próprio (Decision 4 do
// design.md da change frontend-listas-busca-e-colunas).
function toolsSummary(agent: Agent) {
  const serverCount = agent.mcpServers.length;
  const toolCount = agent.mcpServers.reduce(
    (total, mcpServer) => total + mcpServer.allowedTools.length,
    0,
  );
  const serversWithoutTools = agent.mcpServers.filter(
    (mcpServer) => mcpServer.allowedTools.length === 0,
  ).length;

  return { serverCount, toolCount, serversWithoutTools };
}

function ToolsCell({ agent }: { agent: Agent }) {
  const { serverCount, toolCount, serversWithoutTools } = toolsSummary(agent);

  if (serverCount === 0) {
    return (
      <Text size="sm" c="dimmed">
        Nenhum servidor
      </Text>
    );
  }

  return (
    <Stack gap={2}>
      <Text size="sm">
        {serverCount} {serverCount === 1 ? 'servidor' : 'servidores'} · {toolCount}{' '}
        {toolCount === 1 ? 'tool' : 'tools'}
      </Text>
      {serversWithoutTools > 0 && (
        <Text size="xs" c="yellow" data-testid={`agent-servers-without-tools-${agent.id}`}>
          {serversWithoutTools} {serversWithoutTools === 1 ? 'servidor' : 'servidores'} sem tools
        </Text>
      )}
    </Stack>
  );
}

// Os selos da coluna Estado nunca cortam o texto (change telas-curadoria-modelos, CV-1). O Badge
// do Mantine tem altura fixa e corta o rótulo com reticências; aqui a altura acompanha o texto, o
// rótulo quebra quando a célula é mais estreita que ele, e dois selos já vão um por linha pelo
// `Group`. Na largura comum (1280 px) cada selo cabe numa linha e nada muda de aspecto.
const STATUS_BADGE_STYLES = {
  root: {
    height: 'auto',
    minHeight: 'var(--badge-height)',
    maxWidth: '100%',
    paddingBlock: 2,
    lineHeight: 1.3,
  },
  label: { whiteSpace: 'normal', overflow: 'visible', textOverflow: 'clip' },
} as const;

// Faixa no cabeçalho e rótulos de coluna em maiúsculas com espaçamento entre
// letras. O divisor entre as linhas já vinha de graça: o Mantine liga
// withRowBorders por padrão e usa a mesma cor de borda da identidade visual
// (design.md da change frontend-acabamento-telas, D1).
export function AgentTable({ agents, modelNotEnabledIds }: AgentTableProps) {
  return (
    <SectionedCard>
      {/* Layout fixo, com largura em cada coluna (#287). No layout automático, o
          piso de largura de uma coluna é o conteúdo sem quebra; o `nowrap` do
          truncate da descrição fazia a coluna crescer até a linha inteira em vez
          de cortar, e o `overflow: hidden` do SectionedCard escondia as outras
          quatro colunas, sem rolagem. Com a largura fixa, o conteúdo não mexe na
          grade e o truncate corta. Mesmo mecanismo do KnowledgeBaseTable.
          Agente 38% → 32% e Estado 14% → 20% na change telas-curadoria-modelos (CV-1): em
          14%, a 1280 px, o "Precisa de reconfiguração" já saía cortado, e o selo
          "Modelo não habilitado" também cortaria. A grade continua fixa. */}
      <Table layout="fixed">
        <Table.Thead bg="var(--buteco-surface-subtle)">
          <Table.Tr>
            <Table.Th w="32%">
              <SectionLabel>Agente</SectionLabel>
            </Table.Th>
            <Table.Th w="18%">
              <SectionLabel>Provedor / modelo</SectionLabel>
            </Table.Th>
            <Table.Th w="13%">
              <SectionLabel>Ferramentas</SectionLabel>
            </Table.Th>
            <Table.Th w="17%">
              <SectionLabel>Delega para</SectionLabel>
            </Table.Th>
            <Table.Th w="20%">
              <SectionLabel>Estado</SectionLabel>
            </Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {agents.map((agent) => {
            const needsReconfiguration = agent.provider === null || agent.model === null;

            return (
              <Table.Tr key={agent.id}>
                <Table.Td>
                  <Stack gap={2}>
                    <Anchor component={Link} to={`/agents/${agent.id}`}>
                      {agent.name}
                    </Anchor>
                    {agent.description && (
                      <Text size="xs" c="dimmed" truncate title={agent.description}>
                        {agent.description}
                      </Text>
                    )}
                  </Stack>
                </Table.Td>

                <Table.Td>
                  <Text size="sm" ff="monospace" c="dimmed">
                    {agent.provider ?? '—'} / {agent.model ?? 'não configurado'}
                  </Text>
                </Table.Td>

                <Table.Td>
                  <ToolsCell agent={agent} />
                </Table.Td>

                <Table.Td>
                  {agent.delegatesTo.length === 0 ? (
                    <Text size="sm" c="dimmed">
                      —
                    </Text>
                  ) : (
                    <Text size="sm">
                      {agent.delegatesTo.map((delegate) => delegate.name).join(', ')}
                    </Text>
                  )}
                </Table.Td>

                <Table.Td>
                  <Group gap="xs">
                    {needsReconfiguration && (
                      <Badge color="yellow" styles={STATUS_BADGE_STYLES}>
                        Precisa de reconfiguração
                      </Badge>
                    )}
                    {/* No padrão do "Precisa de reconfiguração", antes do estado (quadro
                        `AgenteModeloRetirado`, `tela=lista`). Os dois nunca convivem: a regra
                        exige provedor e modelo. */}
                    {modelNotEnabledIds?.has(agent.id) && (
                      <Badge color="yellow" styles={STATUS_BADGE_STYLES}>
                        {MODEL_NOT_ENABLED_BADGE}
                      </Badge>
                    )}
                    <Badge color={agent.isActive ? 'green' : 'gray'} styles={STATUS_BADGE_STYLES}>
                      {agent.isActive ? 'Ativo' : 'Inativo'}
                    </Badge>
                  </Group>
                </Table.Td>
              </Table.Tr>
            );
          })}
        </Table.Tbody>
      </Table>
    </SectionedCard>
  );
}

import { Anchor, Badge, Stack, Table, Text } from '@mantine/core';
import { Link } from 'react-router';
import { SectionedCard } from '../../../components/data/SectionedCard';
import { SectionLabel } from '../../../components/data/SectionLabel';
import { authTypeLabels } from '../../../components/outbound-auth/authTypeLabels';
import type { Agent } from '../../agents/types/agent';
import type { HttpTool } from '../types/httpTool';
import { agentsUsingHttpTool } from '../utils/agentUsage';

interface HttpToolTableProps {
  httpTools: HttpTool[];
  // Só para a coluna "Agentes", derivada de GET /agents. Indefinido quando a consulta falha: a coluna mostra
  // `—`, e o resto da tabela continua (change telas-catalogo-de-ferramentas, D7).
  agents?: Agent[];
}

function AgentsCell({ httpTool, agents }: { httpTool: HttpTool; agents?: Agent[] }) {
  if (!agents) {
    return (
      <Text size="sm" c="dimmed">
        —
      </Text>
    );
  }
  const count = agentsUsingHttpTool(agents, httpTool.id).length;
  return <Text size="sm">{count === 0 ? 'Nenhum' : count}</Text>;
}

// A lista do catálogo, no padrão das outras listas (SectionedCard, rótulos em SectionLabel). Sem quadros de
// contagem (convenção do dono, D9). "Endpoints" vem do `operationCount` da própria resposta: nenhuma chamada
// por linha (D4).
export function HttpToolTable({ httpTools, agents }: HttpToolTableProps) {
  return (
    <SectionedCard>
      <Table>
        <Table.Thead bg="var(--buteco-surface-subtle)">
          <Table.Tr>
            <Table.Th>
              <SectionLabel>Nome</SectionLabel>
            </Table.Th>
            <Table.Th>
              <SectionLabel>URL base</SectionLabel>
            </Table.Th>
            <Table.Th>
              <SectionLabel>Autenticação</SectionLabel>
            </Table.Th>
            <Table.Th>
              <SectionLabel>Endpoints</SectionLabel>
            </Table.Th>
            <Table.Th>
              <SectionLabel>Agentes</SectionLabel>
            </Table.Th>
            <Table.Th>
              <SectionLabel>Status</SectionLabel>
            </Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {httpTools.map((httpTool) => (
            <Table.Tr key={httpTool.id} data-testid={`http-tool-row-${httpTool.id}`}>
              <Table.Td>
                <Stack gap={2}>
                  <Anchor component={Link} to={`/http-tools/${httpTool.id}`}>
                    {httpTool.name}
                  </Anchor>
                  {httpTool.description && (
                    <Text size="xs" c="dimmed" lineClamp={2}>
                      {httpTool.description}
                    </Text>
                  )}
                </Stack>
              </Table.Td>
              <Table.Td>
                <Text size="sm" ff="monospace" style={{ wordBreak: 'break-all' }}>
                  {httpTool.baseUrl}
                </Text>
              </Table.Td>
              <Table.Td>{authTypeLabels[httpTool.authType]}</Table.Td>
              <Table.Td>{httpTool.operationCount}</Table.Td>
              <Table.Td>
                <AgentsCell httpTool={httpTool} agents={agents} />
              </Table.Td>
              <Table.Td>
                <Badge color={httpTool.isActive ? 'green' : 'gray'}>
                  {httpTool.isActive ? 'Ativa' : 'Inativa'}
                </Badge>
              </Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </SectionedCard>
  );
}

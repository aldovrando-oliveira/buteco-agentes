import { Anchor, Badge, Group, Text } from '@mantine/core';
import { Link } from 'react-router';
import { SectionedCard } from '../../../components/data/SectionedCard';
import type { Agent } from '../../agents/types/agent';
import { agentsUsingHttpTool } from '../utils/agentUsage';

interface HttpToolAgentsCardProps {
  httpToolId: string;
  // GET /agents; indefinido quando a consulta falha, e o resto do detalhe continua.
  agents?: Agent[];
}

// "Agentes que usam esta ferramenta" (change telas-catalogo-de-ferramentas, D7), derivado de GET /agents.
// Mostra quantos endpoints de cada agente estão vinculados; os nomes das funções ficam para a aba do agente
// (#349), que já lê as operações.
export function HttpToolAgentsCard({ httpToolId, agents }: HttpToolAgentsCardProps) {
  if (!agents) {
    return (
      <SectionedCard data-testid="http-tool-agents-card" title="Agentes que usam esta ferramenta">
        <SectionedCard.Row>
          <Text size="sm" c="dimmed">
            Não foi possível carregar os agentes.
          </Text>
        </SectionedCard.Row>
      </SectionedCard>
    );
  }

  const usages = agentsUsingHttpTool(agents, httpToolId);

  return (
    <SectionedCard data-testid="http-tool-agents-card" title="Agentes que usam esta ferramenta">
      {usages.length === 0 ? (
        <SectionedCard.Row>
          <Text size="sm" c="dimmed">
            Nenhum agente usa esta ferramenta.
          </Text>
        </SectionedCard.Row>
      ) : (
        usages.map(({ agent, operationCount }) => (
          <SectionedCard.Row key={agent.id}>
            <Group
              justify="space-between"
              align="center"
              wrap="nowrap"
              gap="md"
              data-testid={`http-tool-agent-row-${agent.id}`}
            >
              <Anchor component={Link} to={`/agents/${agent.id}`} size="sm" fw={600}>
                {agent.name}
              </Anchor>
              <Text size="sm" c="dimmed" style={{ flex: 1, minWidth: 0 }}>
                {operationCount === 1
                  ? '1 endpoint vinculado'
                  : `${operationCount} endpoints vinculados`}
              </Text>
              <Badge color={agent.isActive ? 'green' : 'gray'} style={{ flexShrink: 0 }}>
                {agent.isActive ? 'Ativo' : 'Inativo'}
              </Badge>
            </Group>
          </SectionedCard.Row>
        ))
      )}
    </SectionedCard>
  );
}

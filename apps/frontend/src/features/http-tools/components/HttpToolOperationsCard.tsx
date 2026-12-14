import { Anchor, Badge, Button, Code, Group, Stack, Table, Text } from '@mantine/core';
import { Link } from 'react-router';
import { SectionedCard } from '../../../components/data/SectionedCard';
import { SectionLabel } from '../../../components/data/SectionLabel';
import type { Agent } from '../../agents/types/agent';
import type { HttpToolOperation } from '../types/httpToolOperation';
import { agentsUsingOperation } from '../utils/agentUsage';

interface HttpToolOperationsCardProps {
  httpToolId: string;
  // GET /http-tools/{id}/operations; indefinido carregando ou em falha (`failed`).
  operations?: HttpToolOperation[];
  failed: boolean;
  // GET /agents; indefinido quando a consulta falha: a coluna mostra "—".
  agents?: Agent[];
  // Admin e Operador: "Novo endpoint" e o link da função para o editor. O Leitor só lê (D9).
  canEdit: boolean;
}

// A tabela de endpoints do detalhe da Ferramenta (change telas-da-operacao, D11). Uma linha por operação, na ordem
// da API, tudo da mesma resposta: nenhuma chamada por operação. O valor fixo secreto nunca vem da API e aparece
// como `••••`. Sem importação de OpenAPI e sem exclusão aqui: "Excluir" mora no cabeçalho da edição (D2).
export function HttpToolOperationsCard({
  httpToolId,
  operations,
  failed,
  agents,
  canEdit,
}: HttpToolOperationsCardProps) {
  const action = canEdit ? (
    <Button component={Link} to={`/http-tools/${httpToolId}/operations/new`} size="xs" variant="light">
      Novo endpoint
    </Button>
  ) : undefined;

  const message = (text: string) => (
    <SectionedCard.Row>
      <Text size="sm" c="dimmed">
        {text}
      </Text>
    </SectionedCard.Row>
  );

  return (
    <SectionedCard data-testid="http-tool-operations-card" title="Endpoints" action={action}>
      {failed ? (
        message('Não foi possível carregar os endpoints.')
      ) : !operations ? (
        message('Carregando endpoints...')
      ) : operations.length === 0 ? (
        message('Nenhum endpoint cadastrado.')
      ) : (
        <Table.ScrollContainer minWidth={760}>
          <Table>
            <Table.Thead>
              <Table.Tr>
                {['Verbo', 'Função', 'Path', 'Modelo preenche', 'Valores fixos', 'Efeito', 'Agentes'].map(
                  (label) => (
                    <Table.Th key={label}>
                      <SectionLabel>{label}</SectionLabel>
                    </Table.Th>
                  ),
                )}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {operations.map((operation) => (
                <OperationRow
                  key={operation.id}
                  httpToolId={httpToolId}
                  operation={operation}
                  agents={agents}
                  canEdit={canEdit}
                />
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}
    </SectionedCard>
  );
}

function OperationRow({
  httpToolId,
  operation,
  agents,
  canEdit,
}: {
  httpToolId: string;
  operation: HttpToolOperation;
  agents?: Agent[];
  canEdit: boolean;
}) {
  const modelParameters = operation.parameters.filter((parameter) => parameter.source === 'Model');
  const fixedParameters = operation.parameters.filter((parameter) => parameter.source === 'Fixed');
  const usedBy = agents ? agentsUsingOperation(agents, httpToolId, operation.id) : undefined;

  return (
    <Table.Tr data-testid={`operation-row-${operation.id}`}>
      <Table.Td>
        <Badge variant="light" color="gray" radius="sm">
          {operation.method}
        </Badge>
      </Table.Td>
      <Table.Td>
        {canEdit ? (
          <Anchor
            component={Link}
            to={`/http-tools/${httpToolId}/operations/${operation.id}/edit`}
            size="sm"
            ff="monospace"
          >
            {operation.functionName}
          </Anchor>
        ) : (
          <Text size="sm" ff="monospace">
            {operation.functionName}
          </Text>
        )}
      </Table.Td>
      <Table.Td>
        <Text size="sm" ff="monospace" style={{ wordBreak: 'break-all' }}>
          {operation.path}
        </Text>
      </Table.Td>
      <Table.Td>
        <Text size="sm" ff="monospace">
          {modelParameters.map((parameter) => parameter.name).join(', ') || '—'}
        </Text>
      </Table.Td>
      <Table.Td>
        <Stack gap={2}>
          {fixedParameters.length === 0 ? (
            <Text size="sm">—</Text>
          ) : (
            fixedParameters.map((parameter) => (
              <Code key={`${parameter.location}-${parameter.name}`} data-testid="fixed-value">
                {parameter.name}={parameter.secret ? '••••' : parameter.fixedValue}
              </Code>
            ))
          )}
        </Stack>
      </Table.Td>
      <Table.Td>
        {operation.askConfirmation && (
          <Text size="sm" c="orange">
            Confirmar com o contato
          </Text>
        )}
      </Table.Td>
      <Table.Td>
        <Group gap={4}>
          <Text size="sm" data-testid="operation-agents">
            {usedBy === undefined
              ? '—'
              : usedBy.length === 0
                ? 'Nenhum'
                : usedBy.map((agent) => agent.name).join(', ')}
          </Text>
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}

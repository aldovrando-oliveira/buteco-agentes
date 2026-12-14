import { Alert, Button, Code, Group, Modal, Stack, Text } from '@mantine/core';
import type { Agent } from '../../agents/types/agent';

interface DeleteOperationModalProps {
  opened: boolean;
  functionName: string;
  // Os agentes com o endpoint vinculado, de GET /agents; indefinido carregando (`agentsLoading`) ou em falha.
  agents?: Agent[];
  agentsLoading: boolean;
  deleting: boolean;
  onCancel: () => void;
  onConfirm: () => void;
}

// "Excluir endpoint" (change telas-da-operacao, D2): só o "Excluir" deste modal envia o DELETE. O vínculo com os
// agentes some junto. Nada aqui apresenta a exclusão como o que torna a Ferramenta segura.
export function DeleteOperationModal({
  opened,
  functionName,
  agents,
  agentsLoading,
  deleting,
  onCancel,
  onConfirm,
}: DeleteOperationModalProps) {
  return (
    <Modal opened={opened} onClose={onCancel} title="Excluir endpoint">
      <Stack gap="sm">
        <Text size="sm">
          A função <Code>{functionName}</Code> deixa de existir e sai de todos os agentes que a usam, junto com o
          vínculo. Não dá para desfazer.
        </Text>
        {agentsLoading ? (
          <Text size="sm" c="dimmed">
            Conferindo os agentes que usam este endpoint...
          </Text>
        ) : agents === undefined ? (
          <Alert color="yellow" data-testid="delete-agents-unknown">
            Não foi possível conferir os agentes que usam este endpoint.
          </Alert>
        ) : agents.length > 0 ? (
          <Alert color="yellow" data-testid="delete-affected-agents">
            Afeta {agents.length} {agents.length === 1 ? 'agente' : 'agentes'}:{' '}
            {agents.map((agent) => agent.name).join(', ')}
          </Alert>
        ) : (
          <Text size="sm" c="dimmed" data-testid="delete-no-agents">
            Nenhum agente usa este endpoint.
          </Text>
        )}
      </Stack>
      <Group justify="flex-end" mt="md">
        <Button variant="default" onClick={onCancel}>
          Cancelar
        </Button>
        <Button color="red" onClick={onConfirm} loading={deleting}>
          Excluir
        </Button>
      </Group>
    </Modal>
  );
}

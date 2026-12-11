import { Button, Code, Group, List, Modal, Stack, Text } from '@mantine/core';
import type { DiscardedSecret } from '../utils/operationParameters';

interface DiscardSecretModalProps {
  // Os secretos gravados que o salvar descarta; vazio = fechado.
  secrets: DiscardedSecret[];
  onBack: () => void;
  onConfirm: () => void;
}

// O aviso antes do PUT quando o salvar descarta um valor secreto gravado (change telas-da-operacao, D5): a linha
// removida, trocada para Modelo ou com "Secreto" desmarcado. A API não tem "secreto sem valor", e o valor
// descartado não volta. "Voltar" fecha sem enviar nada.
export function DiscardSecretModal({ secrets, onBack, onConfirm }: DiscardSecretModalProps) {
  return (
    <Modal opened={secrets.length > 0} onClose={onBack} title="Descartar valor secreto?">
      <Stack gap="sm">
        <List size="sm" data-testid="discarded-secrets">
          {secrets.map((secret) => (
            <List.Item key={`${secret.location}-${secret.name}`}>
              <Code>{secret.name}</Code> ({secret.location})
            </List.Item>
          ))}
        </List>
        <Text size="sm">O valor gravado será apagado ao salvar e não volta.</Text>
      </Stack>
      <Group justify="flex-end" mt="md">
        <Button variant="default" onClick={onBack}>
          Voltar
        </Button>
        <Button color="red" onClick={onConfirm}>
          Descartar e salvar
        </Button>
      </Group>
    </Modal>
  );
}

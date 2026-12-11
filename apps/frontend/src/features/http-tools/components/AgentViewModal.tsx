import { Code, Group, Modal, ScrollArea, SimpleGrid, Stack, Table, Text } from '@mantine/core';
import { SectionLabel } from '../../../components/data/SectionLabel';
import { authTypeLabels } from '../../../components/outbound-auth/authTypeLabels';
import type { HttpTool } from '../types/httpTool';
import type { HttpToolOperationPreview } from '../types/httpToolOperation';
import { stringifyOrderedJson } from '../utils/orderedJson';
import { previewSummary } from '../utils/previewSummary';

interface AgentViewModalProps {
  tool: HttpTool;
  // A resposta da prévia do rascunho; nulo = fechado.
  preview: HttpToolOperationPreview | null;
  onClose: () => void;
}

export const AGENT_VIEW_NOTE =
  'O nome pode mudar no agente se colidir com uma tool de conhecimento ou de delegação. A função só chega ao agente com o endpoint vinculado, a Ferramenta ativa e o cadastro salvo aceito pela conferência da execução; se a conferência recusar, a função sai do agente e o motivo fica no log do worker.';

const thousands = (value: number) => value.toLocaleString('pt-BR');

// "O que o agente vê" (change telas-da-operacao, D7 e D8): tudo da resposta de POST …/operations/preview, sobre o
// rascunho. A tela não monta a função nem a URL; o JSON é o `function` da resposta, na ordem dela, só indentado.
// A prévia não traz nada da credencial: o tipo vem da Ferramenta, sem valor.
export function AgentViewModal({ tool, preview, onClose }: AgentViewModalProps) {
  const summary = preview ? previewSummary(preview) : null;

  return (
    <Modal opened={preview !== null} onClose={onClose} title="O que o agente vê" size="xl">
      {preview && summary && (
        <Stack gap="md">
          <Stack gap={4}>
            <SectionLabel>Função para o modelo</SectionLabel>
            <ScrollArea.Autosize mah={360}>
              <Code block data-testid="agent-view-function">
                {stringifyOrderedJson(preview.function, 2)}
              </Code>
            </ScrollArea.Autosize>
          </Stack>

          <SimpleGrid cols={{ base: 2, sm: 4 }} data-testid="agent-view-summary">
            <Summary label="Parâmetros do modelo" value={summary.modelParameters} />
            <Summary label="Valores fixos" value={summary.fixedValues} />
            <Summary label="Campos no body" value={summary.bodyFields} />
            <Summary label="Tamanho da função" value={`${thousands(summary.functionCharacters)} caracteres`} />
          </SimpleGrid>

          <Stack gap={4} data-testid="agent-view-stays">
            <SectionLabel>Fica na ferramenta</SectionLabel>
            <Group gap="xs">
              <Code>{preview.request.method}</Code>
              <Text size="sm" ff="monospace" style={{ wordBreak: 'break-all' }}>
                {preview.request.url}
              </Text>
            </Group>
            {preview.request.fixedValues.length > 0 && (
              <Table withRowBorders={false} verticalSpacing={2}>
                <Table.Tbody>
                  {preview.request.fixedValues.map((fixed) => (
                    <Table.Tr key={`${fixed.location}-${fixed.name}`}>
                      <Table.Td>
                        <Text size="sm" ff="monospace">
                          {fixed.name}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="sm">{fixed.location}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="sm" ff="monospace" data-testid="agent-view-fixed-value">
                          {fixed.value}
                        </Text>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            )}
            <Text size="sm">
              Timeout: {preview.request.timeoutSeconds} s · Limite da resposta:{' '}
              {thousands(preview.request.responseMaxCharacters)} caracteres
            </Text>
            <Text size="sm" data-testid="agent-view-credential">
              {tool.authType === 'None'
                ? 'Autenticação: Nenhuma'
                : `Autenticação: ${authTypeLabels[tool.authType]}, com a credencial salva (o valor não é exibido)`}
            </Text>
          </Stack>

          <Text size="xs" c="dimmed" data-testid="agent-view-note">
            {AGENT_VIEW_NOTE}
          </Text>
        </Stack>
      )}
    </Modal>
  );
}

function Summary({ label, value }: { label: string; value: number | string }) {
  return (
    <Stack gap={0}>
      <Text size="xs" c="dimmed">
        {label}
      </Text>
      <Text fw={600}>{value}</Text>
    </Stack>
  );
}

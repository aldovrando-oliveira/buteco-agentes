import { Fragment } from 'react';
import { Box, Button, Group, Stack, Table, Text } from '@mantine/core';
import { SectionLabel } from '../../../components/data/SectionLabel';
import { ActionDenied } from '../../../components/feedback/ActionDenied';
import type { CuratedModel } from '../types';
import {
  CANCEL,
  RETIRE,
  RETIRE_CONFIRM,
  TABLE_ACTIONS,
  TABLE_AGENTS,
  TABLE_MODEL,
  agentCountText,
  retireConfirmText,
} from '../modelsTexts';

// A tabela "Modelo habilitado / Agentes que usam / Ações" do quadro `ModelosProvedores`, com a
// confirmação de retirar NA PRÓPRIA LINHA, sem senha (decisão do dono da #296). Só apresentação:
// a página guarda qual linha está em confirmação e faz o `DELETE` (convenção 7).

export interface EnabledModelsTableProps {
  models: CuratedModel[];
  configured: boolean;
  /** O id em confirmação neste cartão, ou `null`. */
  confirming: string | null;
  /** O id cujo `DELETE` está em voo. */
  retiring: string | null;
  /** O id cuja retirada o papel recusou (`403`), para o aviso na linha. */
  denied: string | null;
  onAsk: (model: string) => void;
  onCancel: () => void;
  onConfirm: (model: CuratedModel) => void;
}

export function EnabledModelsTable({
  models,
  configured,
  confirming,
  retiring,
  denied,
  onAsk,
  onCancel,
  onConfirm,
}: EnabledModelsTableProps) {
  return (
    <Box style={{ overflowX: 'auto' }}>
      <Table>
        <Table.Thead bg="var(--buteco-surface-subtle)">
          <Table.Tr>
            <Table.Th>
              <SectionLabel>{TABLE_MODEL}</SectionLabel>
            </Table.Th>
            <Table.Th w={180}>
              <SectionLabel>{TABLE_AGENTS}</SectionLabel>
            </Table.Th>
            <Table.Th w={220}>
              <SectionLabel>{TABLE_ACTIONS}</SectionLabel>
            </Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {/* A ordem é a da resposta: a tela não reordena (V2 da #296, R5). */}
          {models.map((model) => {
            const isConfirming = confirming === model.id;
            return (
              <Fragment key={model.id}>
                <Table.Tr
                  // A linha em confirmação ganha o fundo de perigo claro do quadro (`tr.editing`),
                  // pelo token do Mantine que troca com o esquema (convenção 16).
                  bg={isConfirming ? 'var(--mantine-color-red-light)' : undefined}
                  data-confirming={isConfirming || undefined}
                >
                  <Table.Td>
                    <Stack gap={4}>
                      <Text size="sm" ff="monospace" style={{ overflowWrap: 'anywhere' }}>
                        {model.id}
                      </Text>
                      {isConfirming && (
                        <Text
                          size="xs"
                          // O tom do `ConfirmBar` (Usuários) sobre o mesmo fundo: o `red-text` dava 4,28:1
                          // no tema claro, abaixo dos 4,5:1 (conferência visual da 10.1).
                          c={configured && model.agentCount > 0 ? 'var(--mantine-color-red-light-color)' : 'dimmed'}
                          data-testid="retire-confirm-text"
                        >
                          {retireConfirmText(model.agentCount, configured)}
                        </Text>
                      )}
                    </Stack>
                  </Table.Td>
                  <Table.Td>
                    <Text size="sm" c="dimmed" style={{ whiteSpace: 'nowrap' }}>
                      {agentCountText(model.agentCount)}
                    </Text>
                  </Table.Td>
                  <Table.Td style={{ whiteSpace: 'nowrap' }}>
                    {isConfirming ? (
                      <Group gap="sm" wrap="nowrap">
                        <Button
                          size="compact-sm"
                          color="red"
                          loading={retiring === model.id}
                          onClick={() => onConfirm(model)}
                        >
                          {RETIRE_CONFIRM}
                        </Button>
                        <Button
                          size="compact-sm"
                          variant="subtle"
                          color="gray"
                          disabled={retiring === model.id}
                          onClick={onCancel}
                        >
                          {CANCEL}
                        </Button>
                      </Group>
                    ) : (
                      <Button
                        size="compact-sm"
                        variant="subtle"
                        color="red"
                        disabled={retiring !== null}
                        aria-label={`${RETIRE} ${model.id}`}
                        onClick={() => onAsk(model.id)}
                      >
                        {RETIRE}
                      </Button>
                    )}
                  </Table.Td>
                </Table.Tr>
                {denied === model.id && (
                  <Table.Tr>
                    <Table.Td colSpan={3}>
                      <ActionDenied />
                    </Table.Td>
                  </Table.Tr>
                )}
              </Fragment>
            );
          })}
        </Table.Tbody>
      </Table>
    </Box>
  );
}

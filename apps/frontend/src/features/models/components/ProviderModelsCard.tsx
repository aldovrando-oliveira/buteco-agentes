import type { ReactNode } from 'react';
import { Alert, Badge, Box, Button, Group, Paper, Text } from '@mantine/core';
import { SectionLabel } from '../../../components/data/SectionLabel';
import type { CuratedProvider } from '../types';
import {
  KEY_CONFIGURED,
  KEY_MISSING,
  KEY_MISSING_NOTICE,
  OPEN_PANEL,
  emptyProviderText,
  providerName,
} from '../modelsTexts';

// Um cartão por provedor (quadro `ModelosProvedores`): o cabeçalho com o nome, o selo da chave e
// "Habilitar modelo"; o aviso sem chave; a faixa de sucesso; o painel do fornecedor e a tabela,
// que a página monta e passa prontos. Só apresentação (convenção 7).

export interface ProviderModelsCardProps {
  provider: CuratedProvider;
  panelOpen: boolean;
  /** A faixa verde depois de habilitar ou retirar, ou `null`. */
  notice: string | null;
  onOpenPanel: () => void;
  /** O painel do fornecedor, montado pela página quando `panelOpen`. */
  panel?: ReactNode;
  /** A tabela de modelos habilitados, montada pela página quando há modelos. */
  table?: ReactNode;
}

export function ProviderModelsCard({
  provider,
  panelOpen,
  notice,
  onOpenPanel,
  panel,
  table,
}: ProviderModelsCardProps) {
  const name = providerName(provider.provider);
  return (
    <Paper withBorder radius="md" style={{ overflow: 'hidden' }} component="section" aria-label={name}>
      {/* A faixa do cabeçalho do `SectionedCard`, com a ação à direita; aqui ela leva o selo junto
          do rótulo, e por isso é montada no mesmo molde, e não pelo `title` dele. */}
      <Box
        px="md"
        py={8}
        mih={50}
        bg="var(--buteco-surface-subtle)"
        style={{ borderBottom: '1px solid var(--mantine-color-default-border)', display: 'flex', alignItems: 'center' }}
      >
        <Group justify="space-between" wrap="wrap" gap="sm" w="100%">
          <Group gap="sm" wrap="wrap">
            <SectionLabel>{name}</SectionLabel>
            <Badge color={provider.configured ? 'green' : 'yellow'}>
              {provider.configured ? KEY_CONFIGURED : KEY_MISSING}
            </Badge>
          </Group>
          {/* Sem chave, o botão fica, desabilitado, como no quadro; com o painel aberto, some. */}
          {!panelOpen && (
            <Button size="xs" disabled={!provider.configured} onClick={onOpenPanel}>
              {OPEN_PANEL}
            </Button>
          )}
        </Group>
      </Box>

      {!provider.configured && (
        // `role="note"`: o aviso é estado do cartão, não um evento; o `role="alert"` que o `Alert`
        // do Mantine põe por padrão o anunciaria a cada carga da página.
        <Alert color="yellow" radius={0} p="xs" px="md" role="note">
          <Text size="xs">{KEY_MISSING_NOTICE}</Text>
        </Alert>
      )}

      {notice && (
        <Alert color="green" radius={0} p="xs" px="md" role="status">
          <Text size="xs">{notice}</Text>
        </Alert>
      )}

      {panel}

      {provider.models.length > 0 ? (
        table
      ) : (
        <Box px="md" py="md">
          <Text size="sm" c="dimmed">
            {emptyProviderText(provider.configured)}
          </Text>
        </Box>
      )}
    </Paper>
  );
}

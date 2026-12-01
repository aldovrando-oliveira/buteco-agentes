import { useState } from 'react';
import {
  Alert,
  Badge,
  Box,
  Button,
  Group,
  Loader,
  Paper,
  Stack,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { ActionDenied } from '../../../components/feedback/ActionDenied';
import { matchesSearch } from '../../../utils/searchText';
import type { VendorPanelState } from '../vendorState';
import {
  CLOSE_PANEL,
  ENABLE,
  ENABLED_BADGE,
  RETRY,
  SEARCH_LABEL,
  SEARCH_NO_MATCH,
  SEARCH_PLACEHOLDER,
  VENDOR_EMPTY,
  VENDOR_FOOTNOTE,
  VENDOR_LOADING,
  VENDOR_NOT_LISTED,
  filterText,
  panelTitle,
  vendorFailureText,
} from '../modelsTexts';

// O painel das opções do fornecedor DENTRO do cartão do provedor, com busca (quadro
// `ModelosProvedores`, tweaks `painel` e `fornecedor`; decisão do dono da #296). Só apresentação:
// a página consulta o fornecedor, traduz o resultado em `state` (vendorState.ts) e faz o `POST`.

export interface VendorModelsPanelProps {
  provider: string;
  state: VendorPanelState;
  /** Os ids habilitados do provedor na lista curada lida por último: a fonte do "Habilitado" (M2). */
  enabledIds: ReadonlySet<string>;
  /** O id cujo `POST` está em voo; os outros "Habilitar" ficam desabilitados. */
  enabling: string | null;
  /** O `422 model-not-listed` do último habilitar (M5). */
  notListed: boolean;
  /** O `403` do último habilitar. */
  denied: boolean;
  onEnable: (model: string) => void;
  onRetry: () => void;
  onClose: () => void;
}

export function VendorModelsPanel({
  provider,
  state,
  enabledIds,
  enabling,
  notListed,
  denied,
  onEnable,
  onRetry,
  onClose,
}: VendorModelsPanelProps) {
  // A busca é do painel e morre com ele: fechar e reabrir começa sem termo, como no quadro.
  const [search, setSearch] = useState('');

  return (
    <Box
      px="md"
      py="md"
      // O azul claro do quadro (`#f5f8fe`) pelo tom claro da cor primária, que troca com o esquema
      // (convenção 16); nada de tom fixo.
      bg="var(--mantine-primary-color-light)"
      style={{ borderBottom: '1px solid var(--mantine-color-default-border)' }}
      data-testid={`vendor-panel-${provider}`}
    >
      <Stack gap="sm">
        <Group justify="space-between" align="baseline" wrap="wrap" gap="sm">
          <Title order={3} fz={14} fw={600}>
            {panelTitle(provider)}
          </Title>
          <Button size="compact-sm" variant="subtle" color="gray" onClick={onClose}>
            {CLOSE_PANEL}
          </Button>
        </Group>

        {/* O `403` de quem foi rebaixado, na consulta ou no habilitar (D8). O `409` da chave que
            saiu não chega aqui: a página relê a lista e o painel fecha (D4). */}
        {(denied || state.kind === 'negado') && <ActionDenied />}

        {state.kind === 'carregando' && (
          <Group gap="xs" role="status">
            <Loader size="xs" />
            <Text size="sm" c="dimmed">
              {VENDOR_LOADING}
            </Text>
          </Group>
        )}

        {(state.kind === 'indisponivel' ||
          state.kind === 'erro-chave' ||
          state.kind === 'erro-sem-lista' ||
          state.kind === 'erro-outro' ||
          state.kind === 'erro-sem-status') && (
          <>
            {notListed && <NotListedAlert />}
            <Alert color="gray" variant="default" role="alert" p="sm">
              <Group justify="space-between" wrap="wrap" gap="sm">
                <Text size="sm" style={{ flex: '1 1 320px' }}>
                  {vendorFailureText(state)}
                </Text>
                <Button size="compact-sm" variant="default" onClick={onRetry}>
                  {RETRY}
                </Button>
              </Group>
            </Alert>
          </>
        )}

        {state.kind === 'vazio' && (
          <>
            {notListed && <NotListedAlert />}
            {/* "Sei que não existe" (convenção 13): a resposta chegou e não listou nada. Não é erro,
                não tem "Tentar de novo" nem `role="alert"`, e não é a busca sem resultado (R3). */}
            {/* Caixa neutra, e não `Alert`: o `Alert` do Mantine põe `role="alert"` sozinho, e a
                resposta que chegou viraria anúncio de falha (pego pelo teste do estado vazio). */}
            <Paper withBorder radius="sm" p="sm">
              <Text size="sm">{VENDOR_EMPTY}</Text>
            </Paper>
          </>
        )}

        {state.kind === 'lista' && (
          <>
            {filterText(state.data.filter) !== null && (
              <Text size="xs" c="dimmed">
                {filterText(state.data.filter)}
              </Text>
            )}
            {notListed && <NotListedAlert />}
            <TextInput
              label={SEARCH_LABEL}
              placeholder={SEARCH_PLACEHOLDER}
              type="search"
              value={search}
              onChange={(event) => setSearch(event.currentTarget.value)}
              maw={420}
            />
            <VendorList
              items={state.data.models.filter((item) =>
                matchesSearch(search, item.id, item.displayName),
              )}
              enabledIds={enabledIds}
              enabling={enabling}
              onEnable={onEnable}
            />
            <Text size="xs" c="dimmed">
              {VENDOR_FOOTNOTE}
            </Text>
          </>
        )}
      </Stack>
    </Box>
  );
}

function NotListedAlert() {
  return (
    <Alert color="red" role="alert" p="xs">
      {/* O vermelho escuro do quadro (`#8f2219`), pelo tom que troca com o esquema. */}
      <Text size="xs" c="var(--mantine-color-red-light-color)">
        {VENDOR_NOT_LISTED}
      </Text>
    </Alert>
  );
}

function VendorList({
  items,
  enabledIds,
  enabling,
  onEnable,
}: {
  items: { id: string; displayName: string | null }[];
  enabledIds: ReadonlySet<string>;
  enabling: string | null;
  onEnable: (model: string) => void;
}) {
  if (items.length === 0) {
    return <Text size="sm">{SEARCH_NO_MATCH}</Text>;
  }
  return (
    <Box
      bg="var(--mantine-color-body)"
      style={{ border: '1px solid var(--mantine-color-default-border)', borderRadius: 6, overflow: 'hidden' }}
    >
      {items.map((item, index) => {
        // "Habilitado" sai da lista curada relida, e não do `enabled` da resposta do fornecedor,
        // que valia no instante da consulta (D4, M2, R12).
        const enabled = enabledIds.has(item.id);
        return (
          <Group
            key={item.id}
            justify="space-between"
            wrap="nowrap"
            gap="sm"
            px="sm"
            py={8}
            style={index > 0 ? { borderTop: '1px solid var(--mantine-color-default-border)' } : undefined}
            data-testid="vendor-model"
          >
            <Stack gap={0} style={{ minWidth: 0 }}>
              <Text size="sm" ff="monospace" style={{ overflowWrap: 'anywhere' }}>
                {item.id}
              </Text>
              {item.displayName && (
                <Text size="xs" c="dimmed">
                  {item.displayName}
                </Text>
              )}
            </Stack>
            {enabled ? (
              <Badge color="green">{ENABLED_BADGE}</Badge>
            ) : (
              <Button
                size="compact-sm"
                variant="default"
                aria-label={`${ENABLE} ${item.id}`}
                loading={enabling === item.id}
                disabled={enabling !== null && enabling !== item.id}
                onClick={() => onEnable(item.id)}
              >
                {ENABLE}
              </Button>
            )}
          </Group>
        );
      })}
    </Box>
  );
}

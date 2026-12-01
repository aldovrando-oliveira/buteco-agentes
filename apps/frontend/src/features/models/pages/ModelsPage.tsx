import { useEffect, useState } from 'react';
import { Alert, Button, Group, Loader, Paper, Stack, Text, Title } from '@mantine/core';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';
import { problemCode } from '../api/modelsApi';
import {
  isModelNotEnabled,
  useCuratedModelsQuery,
  useEnableModelMutation,
  useRefreshCuration,
  useRetireModelMutation,
  useVendorModelsQuery,
} from '../api/useModels';
import { EnabledModelsTable } from '../components/EnabledModelsTable';
import { ProviderModelsCard } from '../components/ProviderModelsCard';
import { VendorModelsPanel } from '../components/VendorModelsPanel';
import type { CuratedModel, CuratedProvider } from '../types';
import {
  vendorOutcome,
  vendorPanelState,
  type VendorFailure,
  type VendorPanelState,
} from '../vendorState';
import {
  FOOTER,
  LOAD_ERROR,
  LOADING,
  PAGE_INTRO,
  PAGE_TITLE,
  RETRY,
  enabledText,
  retiredText,
} from '../modelsTexts';

// A PÁGINA "MODELOS" (`/models`, só Admin): a curadoria por provedor do quadro
// `ModelosProvedores` (design.md da change telas-curadoria-modelos, D3 e D4; spec
// `llm-model-curation-ui`). A página consulta e muta; os componentes só apresentam (convenção 7).
//
// Estado de tela, todo aqui: o painel aberto (um por vez), a linha em confirmação (uma por vez), a
// faixa de aviso por provedor, e as marcas do último habilitar e do último retirar.

interface Pair {
  provider: string;
  model: string;
}

export function ModelsPage() {
  const curated = useCuratedModelsQuery();
  const [openPanel, setOpenPanel] = useState<string | null>(null);
  const providers = curated.data;
  // O painel só fica aberto com `configured: true` (D4): se a lista relida trouxer o provedor sem
  // chave (o `409` com a página aberta), ele deixa de estar aberto, e a consulta ao fornecedor
  // para. Derivado, e não um efeito que fecha: o estado de tela não precisa de segunda escrita.
  const panelProvider =
    openPanel !== null && providers?.some((p) => p.provider === openPanel && p.configured)
      ? openPanel
      : null;
  const vendor = useVendorModelsQuery(panelProvider);
  const enable = useEnableModelMutation();
  const retire = useRetireModelMutation();
  const refreshCuration = useRefreshCuration();

  const [confirming, setConfirming] = useState<Pair | null>(null);
  const [notices, setNotices] = useState<Record<string, string>>({});
  const [notListed, setNotListed] = useState(false);
  const [enableDenied, setEnableDenied] = useState(false);
  /** A falha do fornecedor no `POST` (`503`, `502`): o painel a mostra no lugar da lista. */
  const [enableFailure, setEnableFailure] = useState<VendorFailure | null>(null);
  const [retireDenied, setRetireDenied] = useState<Pair | null>(null);

  // O `409` da consulta de opções: relê a lista curada, e o painel deixa de estar aberto.
  const vendorError = vendor.error;
  useEffect(() => {
    if (vendorError && vendorOutcome(vendorError).kind === 'sem-chave') void refreshCuration();
    // `refreshCuration` é recriado a cada render; a releitura depende só do erro novo.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [vendorError]);

  const clearPanelMarks = () => {
    setNotListed(false);
    setEnableDenied(false);
    setEnableFailure(null);
  };

  const openFor = (provider: string) => {
    clearPanelMarks();
    setConfirming(null);
    setOpenPanel(provider);
  };

  const closePanel = () => {
    clearPanelMarks();
    setOpenPanel(null);
  };

  const retryVendor = () => {
    clearPanelMarks();
    void vendor.refetch();
  };

  const setNotice = (provider: string, text: string | null) =>
    setNotices((current) => {
      const next = { ...current };
      if (text === null) delete next[provider];
      else next[provider] = text;
      return next;
    });

  const onEnable = (provider: string, model: string) => {
    clearPanelMarks();
    enable.mutate(
      { provider, model },
      {
        onSuccess: () => setNotice(provider, enabledText(model)),
        onError: (error) => {
          if (problemCode(error) === 'model-not-listed') {
            // Nada foi gravado: relê as opções, e o alerta acompanha o estado que a releitura der (M5).
            setNotListed(true);
            void vendor.refetch();
            return;
          }
          const outcome = vendorOutcome(error);
          if (outcome.kind === 'sem-chave') {
            setOpenPanel(null);
            void refreshCuration();
            return;
          }
          if (outcome.kind === 'negado') {
            setEnableDenied(true);
            return;
          }
          setEnableFailure(outcome);
        },
      },
    );
  };

  const onAsk = (provider: string, model: string) => {
    setRetireDenied(null);
    setNotice(provider, null);
    setConfirming({ provider, model });
  };

  const onRetire = (provider: CuratedProvider, model: CuratedModel) => {
    retire.mutate(
      { provider: provider.provider, model: model.id },
      {
        onSuccess: () => {
          setConfirming(null);
          setNotice(
            provider.provider,
            retiredText(model.id, model.agentCount, provider.configured, true),
          );
        },
        onError: (error) => {
          if (isModelNotEnabled(error)) {
            // Outra pessoa retirou antes: concluído, sem a contagem lida antes da retirada dela (M9).
            setConfirming(null);
            setNotice(provider.provider, retiredText(model.id, 0, provider.configured, false));
            return;
          }
          if (is403(error)) {
            setRetireDenied({ provider: provider.provider, model: model.id });
            return;
          }
          notifyFailure(error, {
            title: 'Erro ao retirar o modelo',
            message: 'Não foi possível retirar o modelo. Tente novamente.',
          });
        },
      },
    );
  };

  if (curated.isPending) {
    return (
      <Stack>
        <Header />
        {/* Dentro de um cartão, como o `carga=carregando` do quadro (conferência visual da 10.1). */}
        <Paper withBorder radius="md" px="md" py="sm">
          <Group gap="xs" role="status">
            <Loader size="sm" />
            <Text c="dimmed">{LOADING}</Text>
          </Group>
        </Paper>
      </Stack>
    );
  }

  if (curated.isError) {
    if (is403(curated.error)) return <AccessDenied />;
    return (
      <Stack>
        <Header />
        <Alert color="gray" variant="default" role="alert">
          <Group justify="space-between" wrap="wrap" gap="sm">
            <Text size="sm">{LOAD_ERROR}</Text>
            <Button size="compact-sm" variant="default" onClick={() => void curated.refetch()}>
              {RETRY}
            </Button>
          </Group>
        </Alert>
      </Stack>
    );
  }

  const enablingPair = enable.isPending ? enable.variables : undefined;
  const retiringPair = retire.isPending ? retire.variables : undefined;

  return (
    <Stack>
      <Header />
      {/* A ordem dos provedores e dos modelos é a do servidor; nada é reordenado aqui (R5). */}
      {curated.data.map((provider) => {
        const panelOpen = panelProvider === provider.provider;
        const enabledIds = new Set(provider.models.map((m) => m.id));
        const panelState = enableFailure
          ? enableFailure
          : vendorPanelState(vendor.data, vendor.error, vendor.isFetching);
        return (
          <ProviderModelsCard
            key={provider.provider}
            provider={provider}
            panelOpen={panelOpen}
            notice={notices[provider.provider] ?? null}
            onOpenPanel={() => openFor(provider.provider)}
            panel={
              panelOpen ? (
                <VendorModelsPanel
                  provider={provider.provider}
                  state={forPanel(panelState)}
                  enabledIds={enabledIds}
                  enabling={enablingPair?.provider === provider.provider ? enablingPair.model : null}
                  notListed={notListed}
                  denied={enableDenied}
                  onEnable={(model) => onEnable(provider.provider, model)}
                  onRetry={retryVendor}
                  onClose={closePanel}
                />
              ) : undefined
            }
            table={
              <EnabledModelsTable
                models={provider.models}
                configured={provider.configured}
                confirming={confirming?.provider === provider.provider ? confirming.model : null}
                retiring={retiringPair?.provider === provider.provider ? retiringPair.model : null}
                denied={retireDenied?.provider === provider.provider ? retireDenied.model : null}
                onAsk={(model) => onAsk(provider.provider, model)}
                onCancel={() => setConfirming(null)}
                onConfirm={(model) => onRetire(provider, model)}
              />
            }
          />
        );
      })}
      <Text size="xs" c="dimmed">
        {FOOTER}
      </Text>
    </Stack>
  );
}

/**
 * O `409` da chave que saiu não tem texto no painel: a página relê a lista e o painel fecha
 * (D4). Até a releitura chegar, o painel mostra a carga.
 */
function forPanel(state: VendorPanelState): VendorPanelState {
  return state.kind === 'sem-chave' ? { kind: 'carregando' } : state;
}

function Header() {
  return (
    <Stack gap={4}>
      <Title order={2}>{PAGE_TITLE}</Title>
      <Text size="sm" c="dimmed">
        {PAGE_INTRO}
      </Text>
    </Stack>
  );
}

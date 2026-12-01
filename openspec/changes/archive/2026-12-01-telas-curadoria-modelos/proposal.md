**Issue:** #297

## Why

A #296 (PR #319) pôs a lista de modelos habilitados por provedor no banco do `apps/api`, com as
rotas de curadoria e a recusa `ModelNotEnabled`, mas sem tela: hoje o Admin só habilita e retira
modelo por `curl`, o painel não diz que um agente ficou com modelo retirado, e o Insights mostra o
motivo novo como o texto cru `ModelNotEnabled`. Sem a tela, a funcionalidade não se homologa de ponta
a ponta pelo painel, que é o objetivo do dono para esta change.

## What Changes

Só `apps/frontend`, mais o roteiro de homologação em `docs/`. Nenhuma rota nova, nenhum backend.

- **Tela nova "Modelos"** (`/models`, só Admin), pelo quadro `ModelosProvedores.dc.html`: um cartão
  por provedor de `GET /providers/models`, com o selo da chave, a tabela "Modelo habilitado / Agentes
  que usam / Ações", o painel das opções do fornecedor (`GET /providers/{provider}/vendor-models`) com
  busca, habilitar (`POST /providers/{provider}/models`) e retirar (`DELETE …?model=`) com a
  confirmação na própria linha e a contagem medida de agentes. Todos os estados do quadro, inclusive
  os cinco de falha do fornecedor, escolhidos por `code` e `vendorStatus`, nunca pelo `detail`.
- **Item "Modelos" no menu**, logo abaixo de "Agentes", só para o Admin; a rota entra na guarda
  de papel do painel como só do Admin.
- **Agente com modelo retirado**, pelo quadro `AgenteModeloRetirado.dc.html`: selo "Modelo não
  habilitado" na lista e no cabeçalho do detalhe, aviso no cartão Modelo do detalhe e no topo do
  formulário de edição. A regra: o provedor do agente está em `GET /providers` e o modelo dele não
  está na lista desse provedor. A lista e o detalhe passam a ler `GET /providers`.
- **`GET /providers` deixa de ser cache eterno no painel.** O `staleTime: Infinity` de
  `useProvidersQuery` tinha como premissa "a lista só muda reiniciando o `apps/api`"
  (`frontend-selecao-provider-modelo`, D1), que a #296 tornou falsa. A consulta volta ao padrão e é
  invalidada pela curadoria; sem isso o formulário e o selo mentiriam depois de habilitar ou retirar.
- **Insights:** rótulo "Modelo não habilitado para o provedor" para `ModelNotEnabled`; o módulo e o
  teste passam de quatro para cinco motivos, na ordem de `RejectionMetricsValues.Reason.All`.
- **Roteiro de homologação** em `docs/deployment.md`, para o dono executar depois do deploy:
  habilitar e retirar pela tela, o efeito no formulário, o agente com modelo retirado até a recusa
  e o rótulo no Insights, a conferência real da Anthropic e do Gemini pela tela (#301), e o gateway
  compatível com OpenAI que lista vazio.

## Capabilities

### New Capabilities
- `llm-model-curation-ui`: a página "Modelos" do painel: leitura da lista curada, opções do
  fornecedor com busca, habilitar, retirar com confirmação na linha, e os estados de carga, de falha
  do fornecedor e de provedor sem chave.

### Modified Capabilities
- `frontend-app-shell`: item "Modelos" na navegação principal, abaixo de "Agentes", só para o Admin.
- `panel-roles`: `/models` entra na linha "Admin" da guarda de rota por papel.
- `agent-catalog-ui`: selo "Modelo não habilitado" na lista e no detalhe, aviso no cartão Modelo e
  no topo da edição, e as opções de provedor e modelo do formulário lidas sem cache eterno.
- `system-insights-ui`: o motivo de recusa `ModelNotEnabled` com rótulo de operador.

## Impact

- **`apps/frontend`:** feature nova `src/features/models/` (API, consultas, textos, componentes,
  página e testes); `app/routes.tsx`, `app/routeRoles.ts` (comentário),
  `components/layout/AppShell.tsx`; em `features/agents/`, `api/useProviders.ts`,
  `pages/AgentListPage.tsx`, `pages/AgentDetailPage.tsx`, `pages/AgentEditPage.tsx`,
  `components/AgentTable.tsx`, `components/AgentOverviewTab.tsx`, `components/AgentForm.tsx` e um
  utilitário novo da regra do selo; `features/insights/utils/rejectionReasonLabels.ts` e o teste.
- **Rotas consumidas, todas da #296 e sem mudança:** `GET /providers` (três papéis),
  `GET /providers/models`, `GET /providers/{provider}/vendor-models`,
  `POST /providers/{provider}/models`, `DELETE /providers/{provider}/models?model=` (só Admin).
- **Custo novo:** a lista e o detalhe de agente fazem um `GET /providers` (sem fornecedor, uma
  consulta ao banco), compartilhado pela chave `['providers']` com o formulário.
- **Docs:** `docs/deployment.md` (roteiro de homologação), `CHANGELOG.md`, `02-HISTORICO_E_STATUS.md`.
- **Fora:** `apps/api`, `apps/workers`, `apps/inbox`, `apps/connectors`. Achado que pedir dado novo
  do backend vira issue e para a change (convenções 1 e 9).

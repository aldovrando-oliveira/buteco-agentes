Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Há tela: a validação visual é homologação
pós-merge (convenção 14), e ajuste visual depois do merge vira change nova por issue.

**Toda rodada de build, de teste e de migração passa por roteiro que toma o lock das suítes**
(`~/.cache/buteco-agents/suites.lock`, `zsystem flock` sem `-t`, espera a vez), **inclusive o build "só para
compilar"** e o `tsc`/`lint`/Vitest do frontend. Nunca `dotnet build`, `dotnet test`, `npm test` nem `npx vitest`
direto. Os roteiros desta change são cópias dos da #348 com o caminho do worktree e a pasta de saída trocados
(`~/.cache/buteco-agents/aba-ferramentas-do-agente/`): `suite-349.sh`, `extras-349.sh`, `build-349.sh`,
`lock-349.sh`, `baseline-349.sh`, `trabalho-349.sh`, `fechamento-349.sh`, `fe-349.sh` e `guardas-349.py`.

**Limpeza da VM do Podman (regra do dono de 11/12/2026, só para a linha das Ferramentas: #347, #348 e #349; não
vale para o resto do repositório):**
- Todo e qualquer contêiner da VM pode ser excluído, inclusive os de outras sessões e os do compose.
- Quando a memória da VM estiver baixa, ou houver contêineres órfãos atrapalhando uma rodada, limpar com
  `podman rm -af` com o lock das suítes tomado, para não derrubar uma rodada no meio.
- Se o modo automático recusar o comando, pedir ao dono, que roda.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo, e `npm ci` no `apps/frontend` do worktree;
- uma suíte de cada vez, nunca build junto; carga e relógio da VM conferidos antes (a suíte do frontend reprova por
  timeout de worker com a VM carregada); regra assimétrica de validade da rodada; reprovação por caso que a change
  mudou é "reprovada pelo X, corrigida";
- no zsh, caminhos explícitos para o Vitest (uma variável com vários caminhos vira um argumento só);
- no jsdom, as armadilhas do Mantine já registradas (Select, Textarea, digitação).

Regras de parada desta change:
- precisar de qualquer mudança no `apps/api`, no `apps/workers` ou em `libs/`: **parar e avisar o dono**;
- a API não se comportar como a tabela do Context do `design.md` (rotas, papéis, formato de `httpTools`, o `400` em
  `operationIds`, `operationCount`): parada, corrige o design antes;
- a tela precisar recalcular uma regra da API ou da execução para funcionar (o nome final do dedupe, a sanitização
  do nome MCP): parada, volta ao design;
- **um teste existente do `AgentToolsTab`, do `AgentMcpServerRow` ou do `AgentDetailPage` precisar de asserção
  alterada**: parada. Só o setup (mocks) pode mudar. As duas asserções do contador também não mudam (D10); se
  mudarem, parada e lista para o dono.

## 1. Antes de codificar

- [x] 1.1 [apps/api, apps/frontend] Reconferir na árvore do início (`1be6b2b`) a tabela do Context do `design.md`:
  as rotas e os papéis em `RoleRoutes`; o formato e a ordem de `httpTools`; os três `400` de `PUT
  /agents/{id}/http-tools` e o texto da `BindingMessage`; `operationCount` e `isActive` em `GET /http-tools`; o
  `useHttpToolOperationsQuery` com `enabled`. Diferença corrige o design e a spec antes.
- [x] 1.2 [scripts] Criar os roteiros da change em `~/.cache/buteco-agents/bin/` a partir dos da #348, com o
  worktree `aba-ferramentas-do-agente` e a saída em `~/.cache/buteco-agents/aba-ferramentas-do-agente/`; conferir
  que todos tomam o lock antes de chamar o `dotnet` ou o `npm`.
- [x] 1.3 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Baseline (convenção 19)
  num worktree limpo `baseline-349` em `1be6b2b`, uma suíte de cada vez pelo lock: as oito suítes, as três libs, o
  `tsc -b`, o `lint` e o Vitest inteiro do frontend, `check-docs.py`, os testes de `scripts/` e
  `openspec validate --specs --strict`. Saídas e `.trx` em `~/.cache/buteco-agents/aba-ferramentas-do-agente/baseline/`.
- [x] 1.4 [scripts] Copiar `guardas-348.py` para `guardas-349.py` e rodar os G1–G133 na árvore do início: todos
  reprovam por teste que falha (nenhum por erro de build) e voltam com o sha256 original; build limpo depois. Saída
  em `~/.cache/buteco-agents/aba-ferramentas-do-agente/guardas-inicio/`.
- [x] 1.5 [apps/frontend] Guardar a lista das asserções de hoje (`expect(` com o nome do caso) de
  `AgentToolsTab.test.tsx`, `AgentMcpServerRow.test.tsx` e `AgentDetailPage.test.tsx` na árvore do início, para a
  conferência da 5.2.

## 2. Rascunho, cliente e barra (D3, D5, D6, D11)

- [x] 2.1 [apps/frontend] `features/agents/utils/httpToolBindingDraft.ts`: rascunho por Ferramenta a partir de
  `httpTools` (ausente = vazio), estado da caixa (marcada, desmarcada, intermediária, com o `M` de D4), marcar e desmarcar todas, diferença sem
  ordem, ordem do envio e a colisão vista (sensível a caixa, inativa conta, só listas lidas), com testes.
- [x] 2.2 [apps/frontend] `replaceAgentHttpTools` em `agentsApi.ts` e `useReplaceAgentHttpToolsMutation` em
  `useAgents.ts`, no molde das outras três, com testes (rota, método, corpo `{ operationIds }`, a lista vazia, o
  agente gravado no cache).
- [x] 2.3 [apps/frontend] `UnsavedChangesBar` com a prop opcional `saveDisabled`, com teste; os testes dos
  consumidores atuais passam sem alteração.

## 3. Seção Ferramentas (D4, D6, D7, D8, D9)

- [x] 3.1 [apps/frontend] `AgentHttpToolRow`: caixa em três estados, nome como link, URL base, "Inativa", resumo
  ("N de M" com o `M` do `operationCount` até a lista ser lida e da lista depois, sem erro se divergirem, "Não
  vinculado", "Sem endpoints"), "Ver funções"/"Ocultar funções", funções com verbo, nome e
  descrição, busca com `enabled` ao abrir a aba para a vinculada no estado salvo, e para as outras só ao expandir ou com
  pedido pendente de "marcar todas",
  desmarcar todas sem a lista, o id excluído entre as leituras saindo em silêncio, "marcar todas" pendente até a
  lista chegar, falha com "Tentar novamente", aviso de inativa só com função marcada (e a negativa da ativa), selo
  "Nome repetido", trava, com testes.
- [x] 3.2 [apps/frontend] `AgentHttpToolsSection`: título, subtítulo do endpoint novo, nota do dedupe, avisos de
  colisão vista e de recusa da API, nota da trava, vazio com "Nova ferramenta" só para o Admin, carregando e falha do
  catálogo, com testes (os cenários de `agent-http-tool-binding-ui`).

## 4. Aba e contador (D1, D2, D5, D10)

- [x] 4.1 [apps/frontend] `AgentToolsTab` com as duas seções: o conteúdo MCP de hoje sob o título "Servidores MCP",
  sem mudar texto; o estado vazio do MCP no corpo da seção; o catálogo de Ferramentas por `useHttpToolsQuery`;
  edição exclusiva (`readOnly` do `AgentMcpServerRow` para a trava, sem prop nova); a barra única com os textos da
  seção em edição e `saveDisabled` na colisão vista; um `PUT` por salvamento; a recusa `400` no aviso; a guarda com a
  mensagem da seção.
- [x] 4.2 [apps/frontend] `AgentToolsTab.test.tsx`: mock do catálogo de Ferramentas no setup (lista vazia por padrão)
  e testes novos (exclusiva nos dois sentidos, só o `PUT` da seção, falha mantém a trava, colisão desabilita
  "Salvar vínculo", `400` com as mensagens, guarda com a mensagem das Ferramentas, falha do catálogo de Ferramentas sem
  esconder o MCP, MCP vazio com Ferramentas). Nenhuma asserção existente alterada.
- [x] 4.3 [apps/frontend] Contador da aba no `AgentDetailPage` (`mcpServers.length + (httpTools ?? []).length`);
  `AgentDetailPage.test.tsx` com o mock do catálogo no setup e testes novos (MCP + Ferramentas = `3`, só Ferramentas,
  `httpTools` ausente, Leitor e Operador na seção). Nenhuma asserção existente alterada.
- [x] 4.4 [apps/frontend] Rodada do `tsc -b`, do `lint` e do Vitest de `features/agents`, `features/http-tools` e
  `components/feedback` pelo lock (`fe-349.sh`).

## 5. Guardas e fechamento

- [x] 5.1 [apps/frontend] Guardas G134–G150 do `design.md` no `guardas-349.py`, cada um reintroduzindo só o defeito
  nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois de cada restauração. Todos reprovam
  por teste que falha e passam restaurados.
- [x] 5.2 [apps/frontend] Conferir, contra a lista da 1.5, que nenhuma asserção de `AgentToolsTab.test.tsx`,
  `AgentMcpServerRow.test.tsx` e `AgentDetailPage.test.tsx` mudou: o diff desses arquivos contra o início tem só setup
  e casos acrescentados. Registrar o resultado, com a lista das asserções do contador (as duas de D10) e o estado
  delas.
- [x] 5.3 [apps/api, apps/workers, apps/frontend, libs] Os G1–G133 rodam de novo na árvore da change e continuam
  reprovando, com build limpo depois. Os que miram arquivo mudado aqui são reapontados e registrados.
- [x] 5.4 [scripts] Plano do `scripts/selecionar-testes.py` sobre o diff; registrar o que ele pede. O fechamento roda
  as suítes completas, uma de cada vez, independentemente do plano.
- [x] 5.5 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Fechamento no formato da
  baseline, uma suíte de cada vez pelo lock (`fechamento-349.sh`); comparação por nome de caso (`compare-trx.py` no
  .NET, o relatório JSON no Vitest): nenhum caso da baseline ausente ou com outro resultado, e os novos todos da
  change.

## 6. Documentação, archive e PR

- [x] 6.1 [docs] Divergências da implementação no `design.md` (convenção 9).
- [x] 6.2 [docs] `01-ARQUITETURA_E_CONVENCOES.md` e `docs/conventions.md`, se a implementação deixar regra nova (a
  edição exclusiva entre seções de uma aba; a nota fixa no lugar de recalcular o dedupe); `docs/inventario-testes.md`
  se o inventário pedir.
- [x] 6.3 [docs] Entrada `aba-ferramentas-do-agente` no `02-HISTORICO_E_STATUS.md` (baseline, fechamento, guardas com
  os números, a conferência da 5.2, as decisões D2, D6, D7 e D10) e no `CHANGELOG.md` (Added), antes do archive.
- [x] 6.4 [docs] Rascunhos dos comentários de pós-merge em `openspec/changes/aba-ferramentas-do-agente/rascunhos/`,
  para publicar só depois do merge:
  - #340: a aba Ferramentas do agente no ar, e a linha das Ferramentas completa no painel;
  - lista de homologação da #349: vincular e desvincular funções de duas Ferramentas; marcar todas, desmarcar todas
    e o intermediário; a edição exclusiva nos dois sentidos; a colisão vista e a recusa; a Ferramenta inativa; o
    contador; Admin, Operador e Leitor; os dois temas.
- [x] 6.5 [docs] Archive com sync das specs (`agent-http-tool-binding-ui` nasce; `agent-mcp-binding-ui`,
  `agent-catalog-ui` e `panel-roles` mudam; o propósito de `agent-http-tool-binding` deixa de dizer que a tela é da
  #349), antes do push e do PR (convenção 24).
- [ ] 6.6 [git] Commit, push e PR com `Closes #349` **só com a autorização explícita do dono**; com o PR aberto, a
  #349 vai para In review.

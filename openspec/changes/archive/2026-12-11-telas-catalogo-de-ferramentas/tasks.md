Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Há tela: a validação visual é homologação
pós-merge (convenção 14), e ajuste visual depois do merge vira change nova por issue.

**Toda rodada de build e de teste passa por roteiro que toma o lock das suítes**
(`~/.cache/buteco-agents/suites.lock`, `zsystem flock` sem `-t`, espera a vez), **inclusive o build "só para
compilar"** e o `tsc`/`lint`/Vitest do frontend. Nunca `dotnet build`, `dotnet test`, `npm test` nem `npx vitest`
direto. Os roteiros desta change são cópias dos da #346 com o caminho do worktree e a pasta de saída trocados
(`~/.cache/buteco-agents/telas-catalogo-de-ferramentas/`): `suite-347.sh`, `extras-347.sh`, `build-347.sh`,
`lock-347.sh`, `baseline-347.sh`, `trabalho-347.sh`, `fechamento-347.sh` e `guardas-347.py`.

**Limpeza da VM do Podman (regra do dono de 11/12/2026, só para a linha das Ferramentas: #347, #348 e #349; não
vale para o resto do repositório):**
- Todo e qualquer contêiner da VM pode ser excluído, inclusive os de outras sessões e os do compose.
- Quando a memória da VM estiver baixa, ou houver contêineres órfãos atrapalhando uma rodada, limpar com
  `podman rm -af` com o lock das suítes tomado, para não derrubar uma rodada no meio.
- Se o modo automático recusar o comando, pedir ao dono, que roda.
- Registrada também na #340.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo, e `npm ci` no `apps/frontend` do worktree;
- uma suíte de cada vez, nunca build junto; carga e relógio da VM conferidos antes (a suíte do frontend reprova por
  timeout de worker com a VM carregada); regra assimétrica de validade da rodada; reprovação por caso que a change
  mudou é "reprovada pelo X, corrigida";
- no zsh, caminhos explícitos para o Vitest (uma variável com vários caminhos vira um argumento só).

Regras de parada desta change:
- um teste existente de `features/mcp-servers` precisar de asserção acrescentada, removida ou alterada por causa da
  extração (D1): **parar e avisar o dono**; mudar só o caminho de import de um teste de utilitário movido não para;
- qualquer mudança visível nas telas do MCP (texto, ordem, padrão, corpo enviado): parada;
- precisar de mudança no `apps/api` além do `operationCount` (D4) e do teste de acordo (D6): parada;
- o bloco extraído precisar saber qual é o consumidor (um `if` por MCP ou Ferramenta dentro dele): parada, volta ao
  design (D1);
- a API não se comportar como a tabela do Context do `design.md` (papel, `resource`, teste de token, `httpTools`):
  parada.

## 1. Antes de codificar

- [x] 1.1 [apps/api, apps/frontend, apps/workers] Reconferir na árvore do início (`57b8fb4`) a tabela do Context do
  `design.md`: as rotas e o `403` de destino de `/http-tools`; o `oauthSendResource` padrão `false`; as duas rotas de
  token-test e quem as chama; os sete membros de `HttpToolTokenTestFailureReason`; o `secret` dos parâmetros em
  `GET /http-tools/{id}/operations`; o `httpTools` em `AgentResponse`; o 401 no `HttpToolInvoker` com o
  `OAuthBearerHandler`; o cálculo do `resource` da Ferramenta (o mesmo do MCP, para o `resourceLikeApi`); como o
  `HttpToolResponse` é montado nas consultas e nos comandos; se o `Buteco.Api.Tests` já tem um jeito de contar os
  comandos SQL de um pedido. Diferença corrige o design antes.
  Feita: tudo como no Context, com três diferenças que corrigem o design (convenção 9): o `httpTools` do agente fica opcional no tipo (59 fixtures anteriores à #344 não têm a chave); `oauthRebind` e `OAuthTokenFlowPreview` do MCP ficam como adaptadores dos compartilhados, para os testes do MCP não mudarem nenhuma linha; e as linhas de autenticação do quadro de configuração também viram componente compartilhado (`OutboundAuthConfigRows`). A classe nova do `apps/api` usa a `ApiFactoryFixture`, que tem o `SqlCapture`; a `HttpToolTestFixture` não tem.
- [x] 1.2 [scripts] Criar os roteiros da change em `~/.cache/buteco-agents/bin/` a partir dos da #346, com o worktree
  `telas-catalogo-de-ferramentas` e a saída em `~/.cache/buteco-agents/telas-catalogo-de-ferramentas/`; conferir que
  todos tomam o lock antes de chamar o `dotnet` ou o `npm`.
  Feita: `suite-347.sh`, `extras-347.sh`, `build-347.sh`, `lock-347.sh`, `baseline-347.sh`, `trabalho-347.sh`, `fechamento-347.sh`, `guardas-347.sh`, `guardas-inicio-347.sh`, `guardas-change-347.sh` e o `fe-347.sh` novo (rodada de trabalho do frontend pelo `lock-347.sh`), todos tomando o lock antes do `dotnet` ou do `npm`.
- [x] 1.3 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Baseline (convenção 19)
  num worktree limpo `baseline-347` em `57b8fb4`, uma suíte de cada vez pelo lock: as oito suítes, as três libs, o
  `tsc -b`, o `lint` e o Vitest inteiro do frontend, `check-docs.py`, os testes de `scripts/` e
  `openspec validate --specs --strict`. Saídas e `.trx` em `~/.cache/buteco-agents/telas-catalogo-de-ferramentas/baseline/`.
- [x] 1.4 [scripts] Copiar `guardas-346.py` para `guardas-347.py` e rodar os G1–G93 na árvore do início: todos
  reprovam por teste que falha (nenhum por erro de build) e voltam com o sha256 original; build limpo depois. Saída em
  `~/.cache/buteco-agents/telas-catalogo-de-ferramentas/guardas-inicio/`.

## 2. A extração do bloco de autenticação (D1)

- [x] 2.1 [apps/frontend] `git mv` de `authTypeLabels.ts`, `urlChanged.ts`, `oauthRebind.ts`, `oauthResource.ts` e
  `OAuthTokenFlowPreview.tsx` (com os testes) para `components/outbound-auth/`; `types.ts` com os tipos do bloco e os
  aliases em `types/mcpServer.ts`; imports do MCP atualizados. Testes dos utilitários movidos sem asserção alterada.
  Feita: `urlChanged`, `oauthResource` e `authTypeLabels` movidos com `git mv`; os dois testes movidos têm o conteúdo idêntico ao original (mesmo hash de blob). `oauthRebind` e `OAuthTokenFlowPreview` ficaram no MCP como adaptadores (1.1), com os testes deles sem nenhuma linha mudada.
- [x] 2.2 [libs, scripts, docs] O `EdgeSpaceListAgreementTests` lê `urlChanged.ts` no caminho novo; o acréscimo A3 do
  `scripts/selecionar-testes.py` e o `LEITURAS_CRUZADAS` apontam para ele; tabela esperada dos testes do seletor e
  `docs/development.md`. Rodada filtrada da lib pelo `trabalho-347.sh`.
  Feita: lib 126/126; o seletor, para o `urlChanged.ts` novo, pede o `EdgeSpaceListAgreementTests`. O comentário de `McpUrlRules.cs` aponta o caminho novo.
- [x] 2.3 [apps/frontend] `OutboundAuthTexts` e `mcpAuthTexts` com as frases de hoje do `McpServerForm`, letra por
  letra; `OAuthTokenFlowPreview` passa a receber os textos do passo 2, da nota e do marcador.
- [x] 2.4 [apps/frontend] `outboundAuthRules.ts` (o que hoje está em closures do `McpServerForm`: tipo mudado, destino
  mudado, credencial mantida, mensagem de credencial obrigatória, `oauthPayload`, obrigatórios OAuth), com testes
  próprios.
- [x] 2.5 [apps/frontend] `OutboundAuthFields.tsx`: cartões, campos, avisos e prévias, com props para o destino
  travado, o cartão OAuth desabilitado com nota e os textos; testes próprios dos dois conjuntos de textos e das duas
  props novas.
  Feita, com as linhas do quadro de configuração também extraídas (`OutboundAuthConfigRows`). O `setFieldValue` genérico da primeira versão não passou no `tsc` e virou duas funções (`onAuthTypeChange`, `onClientAuthMethodChange`).
- [x] 2.6 [apps/frontend] `McpServerForm` consome o bloco; o teste de conexão continua nele. Rodar pelo lock os testes
  de `features/mcp-servers` e de `components/outbound-auth`: todos passam, e `git diff` dos testes do MCP não tem
  linha de asserção (regra de parada).
  Feita: `features/mcp-servers` e `components/outbound-auth` 417/417 (com a Ferramenta); nenhum teste do MCP mudou de conteúdo.

## 3. `operationCount` no `apps/api` (D4)

- [x] 3.1 [apps/api] `OperationCount` em `HttpToolResponse`, contado por subconsulta na lista e pela mesma contagem
  no detalhe e nas respostas de escrita.
- [x] 3.2 [apps/api] Testes (`ApiFactoryFixture`, banco do template): lista com zero e com duas operações; detalhe
  depois de criar e de excluir uma operação; `PUT` e `deactivate` com a contagem; a lista numa consulta só às tabelas
  de Ferramenta e de operação. Rodada filtrada pelo `trabalho-347.sh`.
  Feita: 6/6 com o acordo. A primeira rodada reprovou 4/4 pelo corpo da operação do próprio teste (`description` no lugar de `functionDescription`), corrigido; o catálogo existente, 90/90.

## 4. As telas da Ferramenta (`apps/frontend`)

- [x] 4.1 [apps/frontend] Tipos (`HttpTool`, entradas, `HttpToolTokenTestFailureReason`), `httpToolsApi.ts` e
  `useHttpTools.ts` (lista, detalhe, criar, editar, ativar, desativar, operações, os dois token-test), com testes; o
  `Agent` ganha `httpTools`.
  Feita, com o `httpTools` opcional no tipo (1.1).
- [x] 4.2 [apps/frontend] `utils/agentUsage.ts`, `utils/secretOperations.ts` e `utils/tokenTestMode.ts`, com testes
  (os quatro casos do aviso dos segredos da #347 na função, e a tabela de D5 inteira no modo de teste).
- [x] 4.3 [apps/frontend] `httpToolAuthTexts.ts` e `HttpToolForm` (Identificação, Destino, Autenticação, ações na
  ordem de D9, teste de token, aviso dos segredos), com testes.
- [x] 4.4 [apps/frontend] `TokenTestResultAlert` com o `Record` dos sete motivos e o texto neutro, com testes.
- [x] 4.5 [apps/frontend] `HttpToolTable` e `HttpToolListPage`, com testes (Admin, Operador, Leitor; lista vazia;
  falha de `/agents`; sem chamada por linha).
- [x] 4.6 [apps/frontend] `HttpToolCreatePage` e `HttpToolEditPage`, com testes por papel: Operador com destino
  travado e OAuth desabilitado; Operador saindo do OAuth; Admin com o aviso dos segredos (N, sem segredo, URL igual,
  operações em falha) e o Operador sem ele; `403` do `PUT`.
- [x] 4.7 [apps/frontend] `HttpToolConfigCard`, `HttpToolAgentsCard` e `HttpToolDetailPage` (cabeçalho, teste de
  token, modal de desativação, ativar), com testes, inclusive a asserção negativa de exclusão.
- [x] 4.8 [apps/frontend] `auth/roles.ts` (`alterarDestinoFerramenta`), rotas e guardas, item "Ferramentas" no
  `AppShell`, com testes (os cenários de `panel-roles` e `frontend-app-shell` da change).
  Feita: os testes do `AppShell` que fixam a ordem da navegação e a contagem de ícones mudaram com o requisito (spec `frontend-app-shell`), e o `roles.test.ts` ganhou a permissão nova.
- [x] 4.9 [apps/frontend] Rodada do `tsc -b`, do `lint` e do Vitest de `features/http-tools`, `features/mcp-servers`,
  `components/outbound-auth`, `components/layout` e `app/` pelo lock.
  Feita: `tsc -b` e lint limpos; Vitest dos arquivos tocados 577/577 (a primeira rodada reprovou 1 caso por seletor ambíguo do próprio teste, corrigido).

## 5. O acordo dos motivos (D6)

- [x] 5.1 [apps/api] `HttpToolFailureReasonWireAgreementTests`, lendo `types/httpTool.ts` e `TokenTestResultAlert.tsx`
  da Ferramenta, no molde do `McpFailureReasonWireAgreementTests`. Rodada filtrada pelo `trabalho-347.sh`.
- [x] 5.2 [scripts, docs] Acréscimo A6 no `scripts/selecionar-testes.py` e em `LEITURAS_CRUZADAS`; testes do seletor
  (G4 e a tabela esperada); `docs/development.md`. Conferir pelo próprio seletor que mudar um dos dois arquivos
  seleciona o filtro do acordo.
  Feita: testes do seletor 17/17; o plano para `types/httpTool.ts` e `TokenTestResultAlert.tsx` pede o filtro do acordo.

## 6. Guardas e fechamento

- [x] 6.1 [apps/frontend, apps/api, libs, scripts] Guardas G94–G111 do `design.md` no `guardas-347.py`, cada um
  reintroduzindo só o defeito nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois de cada
  restauração. Todos reprovam por teste que falha e passam restaurados.
- [x] 6.2 [apps/api, apps/workers, apps/frontend, libs] Os G1–G93 rodam de novo na árvore da change e continuam
  reprovando, com build limpo depois. Os que miram arquivo movido pela extração são reapontados e registrados.
- [x] 6.3 [scripts] Plano do `scripts/selecionar-testes.py` sobre o diff; registrar o que ele pede. O fechamento roda
  as suítes completas, uma de cada vez, independentemente do plano.
- [x] 6.4 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Fechamento no formato da
  baseline, uma suíte de cada vez pelo lock (`fechamento-347.sh`); comparação por nome de caso (`compare-trx.py` no
  .NET, o relatório JSON no Vitest): nenhum caso da baseline ausente ou com outro resultado (os testes movidos com o
  mesmo nome no caminho novo), e os novos todos da change.

## 7. Documentação, archive e PR

- [x] 7.1 [docs] Divergências da implementação no `design.md` (convenção 9).
- [x] 7.2 [docs] `docs/conventions.md`: as convenções de tela do dono (D9), para a #348 e a #349.
- [x] 7.3 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: o bloco de autenticação compartilhado do frontend (onde mora, os
  textos por consumidor, o teste de conexão fora dele) e o `operationCount`.
- [x] 7.4 [docs] `docs/inventario-testes.md`: as classes novas do `apps/api`, com as contagens.
- [x] 7.5 [docs] Entrada `telas-catalogo-de-ferramentas` no `02-HISTORICO_E_STATUS.md` (baseline, fechamento, guardas
  com os números, as decisões D1, D3, D4 e D5) e no `CHANGELOG.md` (Added), antes do archive.
- [x] 7.6 [docs] Rascunhos dos comentários de pós-merge em `openspec/changes/telas-catalogo-de-ferramentas/rascunhos/`,
  para publicar só depois do merge:
  - #348: o espaço da tabela de endpoints no detalhe, o bloco compartilhado, as convenções de tela, o
    `operationCount`, o `secretOperations` e o `TokenTestResultAlert` como molde do resultado do "Testar";
  - #349: o `httpTools` no tipo `Agent` e o `agentUsage` das Ferramentas;
  - #340: as telas do catálogo no ar;
  - lista de homologação da #347: cadastrar, ver, editar e desativar com as quatro autenticações; as telas do MCP
    sem mudança visível (formulário, edição e detalhe, nos dois temas); Operador e Leitor.
- [x] 7.7 [docs] Archive com sync das specs (`http-tool-catalog-ui` nasce; `http-tool-catalog`,
  `mcp-server-catalog-ui`, `panel-roles` e `frontend-app-shell` mudam), antes do push e do PR (convenção 24).
- [ ] 7.8 [git] Commit, push e PR com `Closes #347` **só com a autorização explícita do dono**; com o PR aberto, a
  #347 vai para In review.

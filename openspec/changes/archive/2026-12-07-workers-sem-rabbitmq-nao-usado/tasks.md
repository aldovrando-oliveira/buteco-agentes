**Só testes do `apps/workers` e docs.** Nenhum arquivo de `apps/workers/src/` fica alterado (os defeitos da D4 são
temporários e voltam pela cópia com `sha256`). Nenhuma classe `[MCP]` muda. **Nada de commit** até o dono pedir.

**Parada** (convenção 9, critério da #219): parar e voltar ao dono se uma correção mudar comportamento ou contrato, ou
**reduzir cobertura** (caso removido, asserção afrouxada, tolerância maior, cenário retirado). Seguir e registrar se só
acrescentar teste ou cenário para pôr um guarda no lugar certo, ou tocar comentário ou documentação.

Scripts locais (fora do repo): `~/.cache/buteco-agents/bin/suite-leves.sh` (lock, CPU 100 e load < 8, `--no-build`,
`podman events`, veredito assimétrico). Saídas em `~/.cache/buteco-agents/353-baseline/` (baseline) e
`~/.cache/buteco-agents/workers-sem-rabbitmq-nao-usado/` (guardas e fechamento).

## 0. Baseline e conferências (feitos na proposta)

- [x] 0.1 (repo) Worktree da baseline `.claude/worktrees/353-baseline`, destacado em `0807ce8` (`main` do dia, com o
  PR #359), árvore limpa.
- [x] 0.2 (apps/workers) Baseline completa pelo `suite-leves.sh` (`build-workers workers`), saída completa em
  `~/.cache/buteco-agents/353-baseline/`, sem `grep`/`head` no cano: casos, duração, contêineres por imagem, CPU mín. e
  mediana, veredito; janela da `WorkerHostCollection` e as quatro classes da #358 lidas do `.trx`. Na tabela do design.
  **Feito:** 493/493 APROVADA, 318,5 s, 50 contêineres (25 + 25), CPU 100 / 100, janela da coleção 272,7 s.
  Os `tests/` que referenciam o `apps/workers` (`InboxOrchestratorRoundTrip`, por projeto) não mudam de código nesta
  fatia; o `selecionar-testes.py` do fechamento decide se entram.
- [x] 0.3 (apps/workers) Lista de casos por nome, por classe, da baseline em `353-baseline/nomes.txt`. **Feito:** 493
  linhas; 197 casos nas 17 classes.
- [x] 0.4 (repo) Conferência da frente das Ferramentas (#340–#349) em 06/12/2026: nenhum PR aberto; só a branch local
  `feat/342-catalogo-de-ferramentas`, sem commit próprio e sem arquivo do `apps/workers`. Nenhuma `[MCP]` deriva de
  fixture que a fatia muda. Repetir no fechamento (5.5).
- [x] 0.5 (docs) Acordo do `TaskJobMessage` api ↔ workers conferido: o `tests/InboxOrchestratorRoundTrip.Tests` passa
  pela forma real, sem teste de acordo. Registrado nos itens em aberto do `02` (revisão do dono, item 5).

## 1. Suporte (apps/workers, testes)

- [x] 1.1 (apps/workers) `Support/WorkerPostgresFixture.cs`: só Postgres, mesma imagem, credenciais e `MigrateAsync` da
  `WorkerInfrastructureFixture`, propriedade `Postgres` (design, D2). A `WorkerInfrastructureFixture` sem mudança de
  superfície pública.
  **Feito:** `Support/WorkerPostgresFixture.cs`. Sem extração do trecho comum (D2): são o builder e a migração, oito linhas; a `WorkerInfrastructureFixture` ficou intocada.
- [x] 1.2 (apps/workers) Auxiliar de gatilho: resolve o `AgentExecutionService` do host e chama `ExecuteAsync` com o
  `TaskJobMessage` depois da ida e volta JSON das mesmas chamadas do publisher e do consumidor (design, D5), com
  comentário apontando `TaskJobConsumer.cs:79` e `RabbitMqTaskJobPublisher.cs:30`.
  **Feito:** `Support/TaskJobEntry.cs` (`ThroughTheWire` e `ExecuteAsync`).
- [x] 1.3 (apps/workers) `Support/InMemoryTaskJobPublisher.cs` atrás do `ITaskJobPublisher`, modos "despachar para o
  host dado" e "reter", tarefas despachadas aguardadas no fim do caso; no modo reter usado pela `AgentToolNamespace`, um
  job recebido reprova o caso (design, D3 linha 11, e D6).
  **Feito:** `Support/InMemoryTaskJobPublisher.cs`, com `WaitForDispatchedAsync`: a C aguarda as execuções despachadas antes de parar os hosts, como a parada do consumidor esperaria a execução em voo (acréscimo do apply; sem ele o Target podia terminar com o host já descartado).

## 2. Broker não usado sai (apps/workers, testes)

- [x] 2.1 (apps/workers) As 10 classes trocam `IClassFixture<WorkerInfrastructureFixture>` por
  `IClassFixture<WorkerPostgresFixture>`: `KnowledgeIndexing`, `KnowledgeIndexingConcurrency`, `KnowledgeToolSetResolver`,
  `KnowledgeSchemaMirror`, `EmbeddingMetricsSchemaMirror`, `ExecutionMetricsSchemaMirror`,
  `KnowledgeIndexingZeroFragmentGuard`, `EmbeddingIndexConsistency`, `NonTerminalTaskDetector`,
  `DelegationToolNameSlugifier`. Compilar é a primeira prova das 9 que não são `[conc]` (design, D4.1).
  **Feito:** só o tipo da fixture mudou; compila.
- [x] 2.1a (apps/workers) Conferência das 9 (design, D4.1), uma rodada filtrada por classe: registros do DI montado
  (teste descartável que enumera o `IServiceCollection`, rodado e apagado, saída guardada) sem nada de RabbitMQ; log
  detalhado sem `RabbitMQ.Client`, `BrokerUnreachableException` nem `5672`; `rabbitmqctl list_connections` do compose
  antes e depois, sem conexão nova (ou o compose parado, registrado). Saídas em `guardas/nao-usado-<classe>.*`.
  **Feito, com método trocado no apply** (design, "O que o apply mudou"): DI montado lido no código, mais um listener
  em 5672 na rodada filtrada; 0 conexões e 0 linhas de RabbitMQ no log nas 9, compose parado. A sonda de carga de
  assembly foi descartada por não discriminar. Saídas em `guardas/nao-usado-escuta/`.
- [x] 2.2 (apps/workers) Guarda `[conc]` da `KnowledgeIndexingConcurrencyTests` com a fixture nova (design, D4.2): cada
  defeito sozinho, em pelo menos 3 rodadas filtradas, com o caso nomeado reprovando em todas; revertido pela cópia com
  `sha256`, 3 rodadas verdes. Saída completa de cada rodada em `guardas/conc-defeito-<n>-rodada-<k>.*`. Uma rodada
  verde com o defeito: a classe volta à `WorkerInfrastructureFixture` e o caso vai para "O que o apply mudou".
  **Feito:** defeito 1 (sem o filtro de `ContentRevision` no `CommitAsync`) reprovou 3/3, sempre `DocumentUpdatedDuringIndexing_DiscardsTheStaleResultEntirely` e `DocumentUpdatedDuringIndexing_StillWritesTheAttemptAndTheCalls`; defeito 2 (`affected == 0` → `affected < 0`) reprovou 3/3 com `DocumentDeletedDuringIndexing_DiscardsByZeroRowsAffected` e as duas de cima; revertidos com `sha256` conferido, 3/3 verdes cada. CPU 100 em todas. Saídas em `guardas/conc-1/` e `guardas/conc-2/`.

## 3. Gatilho → `ExecuteAsync` (apps/workers, testes)

Para cada classe: o `PublishJobAsync` vira a chamada da 1.2; sai o `TaskJobConsumer` e o `RabbitMqOptions` do host; a
fixture passa a ser a `WorkerPostgresFixture`; comentários que citam o RabbitMQ descrevem o estado novo. Depois, o guarda
da D4.3 da classe (defeito, reprova, reverte com `sha256`, passa).

- [x] 3.1 (apps/workers) `Agents/AgentToolNamespaceTests` (o `RabbitMqTaskJobPublisher` vira o publisher em memória em
  modo reter).
  **Feito**, guarda na tabela de "O que o apply mudou" do design.
- [x] 3.2 (apps/workers) `HistorySummarizationTests`.
  **Feito**, guarda na tabela de "O que o apply mudou" do design.
- [x] 3.3 (apps/workers) `Notifications/PushNotificationEndToEndTests`, com os **dois** guardas da D4.3: o do envio e o
  do fio (`[JsonIgnore]` no `PushNotificationConfig` do `TaskJobMessage`), cada um sozinho.
  **Feito**, guarda na tabela de "O que o apply mudou" do design.
- [x] 3.4 (apps/workers) `ChannelContextMessageTests`.
  **Feito**, guarda na tabela de "O que o apply mudou" do design.
- [x] 3.5 (apps/workers) `ConversationHistoryTests` (cada host chama o próprio `AgentExecutionService`).
  **Feito**, guarda na tabela de "O que o apply mudou" do design.
- [x] 3.6 (apps/workers) `TemporalContextMessageInstantTests`.
  **Feito**, guarda na tabela de "O que o apply mudou" do design.

## 4. A C com publisher em memória (apps/workers, testes)

- [x] 4.1 (apps/workers) `AgentDelegationExecutionTests`: o job do Source por `ExecuteAsync`; o
  `RabbitMqTaskJobPublisher` vira o `InMemoryTaskJobPublisher`, despachando para a outra instância nos casos de duas e
  retendo nos de uma (design, D6); a doc da classe atualizada.
  **Feito.** Sai também a `TaskConsumerOptions` (N = 1), que só o consumidor lia.
- [x] 4.2 (apps/workers) Guarda da D4.3 da classe.
  **Feito:** reprovou `RoundTrip_ToolCallDecidedByLlm_DelegatesToTarget_AndResultReachesSource`.
- [x] 4.3 (apps/workers) Guarda do caminho consumidor → serviço (design, D4.4): o defeito no `TaskJobConsumer`; a
  `TaskJobConsumerTests` reprova; as 7 classes de gatilho e a C passam com o defeito (registrado); reverte com `sha256`;
  a `TaskJobConsumerTests` passa.
  **Feito:** a `TaskJobConsumerTests` reprovou 26/26; as 7 de gatilho e a C passaram 62/62 com o defeito; revertido, 88/88.

## 5. Fechamento

- [x] 5.1 (apps/workers) Nenhum `fixture.RabbitMq`, `RabbitMqOptions`, `TaskJobConsumer` registrado ou `ConnectionFactory`
  nas 17 classes (grep guardado); `git diff --stat` sem `apps/workers/src/` nem outro app.
  **Feito:** nenhum resto nas 17 (`guardas/conferencias-estaticas.txt`); `apps/workers/src` limpo.
- [x] 5.1a (apps/workers) O `RabbitMqTaskJobPublisher` (`:30`) e o `TaskJobConsumer` (`:79`) continuam sem
  `JsonSerializerOptions` próprias (grep guardado), e o comentário do auxiliar da D5 e do publisher em memória aponta
  as duas linhas (design, Risks, deriva das opções JSON).
  **Feito:** só `JsonSerializer.SerializeToUtf8Bytes(message)` e `JsonSerializer.Deserialize<TaskJobMessage>(…Span)`, sem opções.
- [x] 5.2 (apps/workers) Suíte completa do `apps/workers` em **pelo menos 2 rodadas**, alternadas com a baseline, pelo
  `suite-leves.sh`, saída completa em arquivo. Tabela por rodada: duração, contêineres por imagem, CPU mín. e mediana,
  veredito, janela da `WorkerHostCollection`, as quatro classes da #358. Reprovação com CPU abaixo de 100 é
  inconclusiva e se repete; série cuja diferença o regime de CPU explica é inconclusiva.
  **Feito:** 2 rodadas de cada lado, alternadas, todas APROVADAS com CPU 100 / 100: change 180,8 e 177,5 s, baseline 297,2 e 302,7 s (tabela no design).
- [x] 5.3 (apps/workers) Nomes de caso da baseline iguais aos do fechamento (diff de `nomes.txt`); os pares "com
  item"/"sem item" das 17 classes com os dois lados.
  **Feito:** `diff` vazio contra `nomes.txt` nas 5 rodadas da change (verificação e série); pares intactos, porque nenhum nome mudou.
- [x] 5.4 (apps/workers) Ganho comparado com a D4 da #352 ([M] −35,4 s teto + [E] −30,3 s), com o desvio explicado.
  **Ganho só é declarado se a duração de todas as rodadas de fechamento ficar fora da faixa das baselines, 314,4–318,5 s**
  (a da #352 em `49d3d66` e a desta fatia em `0807ce8`); dentro da faixa, a série é registrada como sem ganho
  demonstrado, com os números ao lado.
  **Feito:** as baselines da série (297,2 e 302,7 s) ficaram abaixo da faixa declarada; a faixa medida passa a 297,2–318,5 s, e as rodadas da change (177,5–181,9 s) ficam fora dela: ganho de −121,9 s na mediana, contra −65,7 s da D4. A diferença vem dos corpos (−51,7 s, quase toda a `HistorySummarizationTests`), que a D4 não projetava; os intervalos entre classes (−55,1 s) batem com ela.
- [x] 5.5 (repo) Frente das Ferramentas conferida de novo; interseção nova registrada aqui e na #353.
  **Feito:** de novo nenhum PR da frente aberto; nenhuma interseção nova.
- [x] 5.6 (docs) `docs/inventario-testes.md`: as 17 linhas com o que a F1 fez; o eixo do RabbitMQ com o medido.
  **Feito.**
- [x] 5.7 (docs) `02-HISTORICO_E_STATUS.md`: a entrada da fatia (baseline, guardas, série, comparação). O item em aberto
  do `TaskJobMessage` api ↔ workers ("coberto só implicitamente pelo round-trip, sem teste de acordo (convenção 11)")
  entrou na proposta (0.5).
  **Feito.**
- [x] 5.8 (repo) Comentário na #358, texto aprovado pelo dono (rascunho em `rascunhos/`): as quatro classes na baseline
  e no fechamento, no mesmo arranjo, e se `ChannelContextMessage`, `ConversationHistory` e
  `TemporalContextMessageInstant` ainda sobem `IHost` completo chamando `ExecuteAsync` direto, por arquivo e linha. A
  coleção delas não muda nesta fatia.
  **Feito** (o dono autorizou o comentário na revisão do apply).
- [x] 5.8a (apps/workers) Revisão do apply (07/12/2026): a doc da `WorkerHostCollection` ficou falsa com a F1 (convenção 22):
  as duas fixtures nomeadas (5 classes com a `WorkerInfrastructureFixture`, 9 com a `WorkerPostgresFixture`), a referência
  de duração recalibrada pela série (177,5–181,9 s, janela 152–155 s) e o limite de contenção em ~4,5 min (1,5 vez a
  referência, abaixo dos 297–318 s de antes da F1); a F5 recalibra de novo; a lista da coleção não mudou (#358).
  **Feito:** só comentário; o plano do seletor rodou de novo: workers 493/493 (181,9 s), `rt-crossapp` 10/10, `rt-inbox`
  16/16, CPU 100, saídas em `doc-colecao/`.
- [x] 5.8b (repo) Merge da `origin/main` (`587c785`, a #342) por merge, não rebase, em 07/12/2026. O `02` conflitou: a
  entrada da #342 ficou idêntica à da `main` e a da F1 por último; o inventário fundiu sem conflito, com os totais da
  `main` (251) e as 17 linhas da F1. **Feito:** seletor contra a `main` nova (mesmo plano), `validate --all --strict`
  109/109, docs OK, scripts 12/12; workers 493/493 (191,0 s), `rt-crossapp` 10/10, `rt-inbox` 16/16, CPU 100, saídas em
  `pos-merge/`.
- [x] 5.9 (repo) `python3 scripts/check-docs.py`; `python3 scripts/selecionar-testes.py --passos` guardado junto da
  change; `openspec validate workers-sem-rabbitmq-nao-usado --strict`.
  **Feito:** docs OK; validate OK; o seletor (`selecao-de-testes.txt`) pediu também `rt-crossapp` e `rt-inbox`, que rodaram
  uma vez no worktree da change: 10/10 e 16/16, CPU 100, saídas em `tests-dependentes/`; testes dos scripts 12/12.
- [x] 5.10 (repo) Archive com sync antes do PR (o requisito novo de `test-infrastructure`);
  worktree `353-baseline` removido depois de a série estar no `02`.
  **Feito em 07/12/2026:** sync do requisito "Entrada direta no lugar do broker preserva a mensagem do fio" em
  `openspec/specs/test-infrastructure/spec.md`, e a change movida para
  `openspec/changes/archive/2026-12-07-workers-sem-rabbitmq-nao-usado/`; worktree `353-baseline` removido.

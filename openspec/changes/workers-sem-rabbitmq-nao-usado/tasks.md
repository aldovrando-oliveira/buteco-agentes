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

- [ ] 1.1 (apps/workers) `Support/WorkerPostgresFixture.cs`: só Postgres, mesma imagem, credenciais e `MigrateAsync` da
  `WorkerInfrastructureFixture`, propriedade `Postgres` (design, D2). A `WorkerInfrastructureFixture` sem mudança de
  superfície pública.
- [ ] 1.2 (apps/workers) Auxiliar de gatilho: resolve o `AgentExecutionService` do host e chama `ExecuteAsync` com o
  `TaskJobMessage` depois da ida e volta JSON das mesmas chamadas do publisher e do consumidor (design, D5), com
  comentário apontando `TaskJobConsumer.cs:79` e `RabbitMqTaskJobPublisher.cs:30`.
- [ ] 1.3 (apps/workers) `Support/InMemoryTaskJobPublisher.cs` atrás do `ITaskJobPublisher`, modos "despachar para o
  host dado" e "reter", tarefas despachadas aguardadas no fim do caso; no modo reter usado pela `AgentToolNamespace`, um
  job recebido reprova o caso (design, D3 linha 11, e D6).

## 2. Broker não usado sai (apps/workers, testes)

- [ ] 2.1 (apps/workers) As 10 classes trocam `IClassFixture<WorkerInfrastructureFixture>` por
  `IClassFixture<WorkerPostgresFixture>`: `KnowledgeIndexing`, `KnowledgeIndexingConcurrency`, `KnowledgeToolSetResolver`,
  `KnowledgeSchemaMirror`, `EmbeddingMetricsSchemaMirror`, `ExecutionMetricsSchemaMirror`,
  `KnowledgeIndexingZeroFragmentGuard`, `EmbeddingIndexConsistency`, `NonTerminalTaskDetector`,
  `DelegationToolNameSlugifier`. Compilar é a primeira prova das 9 que não são `[conc]` (design, D4.1).
- [ ] 2.1a (apps/workers) Conferência das 9 (design, D4.1), uma rodada filtrada por classe: registros do DI montado
  (teste descartável que enumera o `IServiceCollection`, rodado e apagado, saída guardada) sem nada de RabbitMQ; log
  detalhado sem `RabbitMQ.Client`, `BrokerUnreachableException` nem `5672`; `rabbitmqctl list_connections` do compose
  antes e depois, sem conexão nova (ou o compose parado, registrado). Saídas em `guardas/nao-usado-<classe>.*`.
- [ ] 2.2 (apps/workers) Guarda `[conc]` da `KnowledgeIndexingConcurrencyTests` com a fixture nova (design, D4.2): cada
  defeito sozinho, em pelo menos 3 rodadas filtradas, com o caso nomeado reprovando em todas; revertido pela cópia com
  `sha256`, 3 rodadas verdes. Saída completa de cada rodada em `guardas/conc-defeito-<n>-rodada-<k>.*`. Uma rodada
  verde com o defeito: a classe volta à `WorkerInfrastructureFixture` e o caso vai para "O que o apply mudou".

## 3. Gatilho → `ExecuteAsync` (apps/workers, testes)

Para cada classe: o `PublishJobAsync` vira a chamada da 1.2; sai o `TaskJobConsumer` e o `RabbitMqOptions` do host; a
fixture passa a ser a `WorkerPostgresFixture`; comentários que citam o RabbitMQ descrevem o estado novo. Depois, o guarda
da D4.3 da classe (defeito, reprova, reverte com `sha256`, passa).

- [ ] 3.1 (apps/workers) `Agents/AgentToolNamespaceTests` (o `RabbitMqTaskJobPublisher` vira o publisher em memória em
  modo reter).
- [ ] 3.2 (apps/workers) `HistorySummarizationTests`.
- [ ] 3.3 (apps/workers) `Notifications/PushNotificationEndToEndTests`, com os **dois** guardas da D4.3: o do envio e o
  do fio (`[JsonIgnore]` no `PushNotificationConfig` do `TaskJobMessage`), cada um sozinho.
- [ ] 3.4 (apps/workers) `ChannelContextMessageTests`.
- [ ] 3.5 (apps/workers) `ConversationHistoryTests` (cada host chama o próprio `AgentExecutionService`).
- [ ] 3.6 (apps/workers) `TemporalContextMessageInstantTests`.

## 4. A C com publisher em memória (apps/workers, testes)

- [ ] 4.1 (apps/workers) `AgentDelegationExecutionTests`: o job do Source por `ExecuteAsync`; o
  `RabbitMqTaskJobPublisher` vira o `InMemoryTaskJobPublisher`, despachando para a outra instância nos casos de duas e
  retendo nos de uma (design, D6); a doc da classe atualizada.
- [ ] 4.2 (apps/workers) Guarda da D4.3 da classe.
- [ ] 4.3 (apps/workers) Guarda do caminho consumidor → serviço (design, D4.4): o defeito no `TaskJobConsumer`; a
  `TaskJobConsumerTests` reprova; as 7 classes de gatilho e a C passam com o defeito (registrado); reverte com `sha256`;
  a `TaskJobConsumerTests` passa.

## 5. Fechamento

- [ ] 5.1 (apps/workers) Nenhum `fixture.RabbitMq`, `RabbitMqOptions`, `TaskJobConsumer` registrado ou `ConnectionFactory`
  nas 17 classes (grep guardado); `git diff --stat` sem `apps/workers/src/` nem outro app.
- [ ] 5.1a (apps/workers) O `RabbitMqTaskJobPublisher` (`:30`) e o `TaskJobConsumer` (`:79`) continuam sem
  `JsonSerializerOptions` próprias (grep guardado), e o comentário do auxiliar da D5 e do publisher em memória aponta
  as duas linhas (design, Risks, deriva das opções JSON).
- [ ] 5.2 (apps/workers) Suíte completa do `apps/workers` em **pelo menos 2 rodadas**, alternadas com a baseline, pelo
  `suite-leves.sh`, saída completa em arquivo. Tabela por rodada: duração, contêineres por imagem, CPU mín. e mediana,
  veredito, janela da `WorkerHostCollection`, as quatro classes da #358. Reprovação com CPU abaixo de 100 é
  inconclusiva e se repete; série cuja diferença o regime de CPU explica é inconclusiva.
- [ ] 5.3 (apps/workers) Nomes de caso da baseline iguais aos do fechamento (diff de `nomes.txt`); os pares "com
  item"/"sem item" das 17 classes com os dois lados.
- [ ] 5.4 (apps/workers) Ganho comparado com a D4 da #352 ([M] −35,4 s teto + [E] −30,3 s), com o desvio explicado.
  **Ganho só é declarado se a duração de todas as rodadas de fechamento ficar fora da faixa das baselines, 314,4–318,5 s**
  (a da #352 em `49d3d66` e a desta fatia em `0807ce8`); dentro da faixa, a série é registrada como sem ganho
  demonstrado, com os números ao lado.
- [ ] 5.5 (repo) Frente das Ferramentas conferida de novo; interseção nova registrada aqui e na #353.
- [ ] 5.6 (docs) `docs/inventario-testes.md`: as 17 linhas com o que a F1 fez; o eixo do RabbitMQ com o medido.
- [ ] 5.7 (docs) `02-HISTORICO_E_STATUS.md`: a entrada da fatia (baseline, guardas, série, comparação). O item em aberto
  do `TaskJobMessage` api ↔ workers ("coberto só implicitamente pelo round-trip, sem teste de acordo (convenção 11)")
  entrou na proposta (0.5).
- [ ] 5.8 (repo) Comentário na #358, texto aprovado pelo dono (rascunho em `rascunhos/`): as quatro classes na baseline
  e no fechamento, no mesmo arranjo, e se `ChannelContextMessage`, `ConversationHistory` e
  `TemporalContextMessageInstant` ainda sobem `IHost` completo chamando `ExecuteAsync` direto, por arquivo e linha. A
  coleção delas não muda nesta fatia.
- [ ] 5.9 (repo) `python3 scripts/check-docs.py`; `python3 scripts/selecionar-testes.py --passos` guardado junto da
  change; `openspec validate workers-sem-rabbitmq-nao-usado --strict`.
- [ ] 5.10 (repo) Archive com sync antes do PR (o requisito novo de `test-infrastructure`);
  worktree `353-baseline` removido depois de a série estar no `02`.

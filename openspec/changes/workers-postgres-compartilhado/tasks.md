Saídas em `~/.cache/buteco-agents/workers-postgres-compartilhado/` (rodadas filtradas, diagnóstico, guardas, série) e
`~/.cache/buteco-agents/355-baseline-07e2792/` (baseline de orientação). Roteiro: `~/.cache/buteco-agents/bin/suite-workers.sh`.
Máquina: `srvlnxllm` (design, Context e D10). Toda rodada completa ou filtrada guarda a saída inteira em arquivo.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F2: o PR #364 está mesclado (`e28abb9`); o worktree da change e a branch local
  `test/354-api-postgres-compartilhado` já não existiam (nada a remover).
- [x] 0.2 (repo) `main` em `07e2792` (= `origin/main`); branch `test/355-workers-postgres-compartilhado` e worktree
  `.claude/worktrees/workers-postgres-compartilhado`; worktree de baseline `.claude/worktrees/baseline-workers-pg-compartilhado`,
  destacado em `07e2792` e limpo. `.claude/worktrees/` no `.git/info/exclude` (local).
- [x] 0.3 (apps/workers) Baseline de orientação no worktree de baseline: b1–b3 aprovadas, 144,7–147,5 s, janela da
  coleção 122,9–126,2 s, 29 Postgres + 9 RabbitMQ + Ryuk (design, Context). Fora da comparação.
- [ ] 0.4 (repo) Frente das Ferramentas imediatamente antes do apply: branches locais e remotas da #346–#349, PRs
  abertos (com o `gh` ou pelo dono) e trabalho não commitado em worktrees; nenhuma toca `Support/` do workers, as 4
  classes `[MCP]` da #345 nem as 3 anteriores. Se a `main` avançou: merge (não rebase) e reconferência de D1, D4, D6 e
  da varredura.
- [ ] 0.5 (repo) Decisão do dono sobre a `HttpToolEndToEndTests` (design, Open Questions) registrada em D1/D6.

## 1. Vínculo e instância do workers (apps/workers, só testes)

- [ ] 1.1 `Buteco.Workers.Tests.csproj`: `<Compile Include="..\..\..\..\tests\Shared\SharedPostgresServer.cs"
  Link="Support\SharedPostgresServer.cs" />`. Compila sem mudar o arquivo vinculado (`git diff tests/Shared` vazio).
- [ ] 1.2 `Support/WorkerSharedPostgres.cs`: imagem, delegado com o `AppDbContext` do workers (D2), `MaxConnections` e a
  variável de diagnóstico (D8).
- [ ] 1.3 `Support/ClassDatabase.cs`: `GetConnectionString()` sobre `SharedDatabase` ou `PostgreSqlContainer` (D3).

## 2. Fixtures (apps/workers, só testes)

- [ ] 2.1 `WorkerPostgresFixture`: banco do template; `MigrateAsync` mantido; descarte do banco.
- [ ] 2.2 `WorkerInfrastructureFixture`: banco do template + `RabbitMqContainer` próprio em `Task.WhenAll`;
  `UsesOwnContainer`; deixa de ser `sealed`.
- [ ] 2.3 `OwnContainerWorkerInfrastructureFixture` e as 3 `[MCP]` (`McpToolExecutionEndToEnd`, `McpToolSetResolver`,
  `McpToolSetResolverOAuth`) trocando só o tipo da fixture (D6).
- [ ] 2.4 `Support/ContextAdvisoryLocks.cs` com as duas consultas filtradas; `TaskJobConsumerTests.CountContextAdvisoryLocksAsync`
  e `ConversationContextLockFailureTests.TerminateLockBackendAsync` passam a usá-la, sem mudar caso, nome ou asserção (D5).
- [ ] 2.5 `WorkerSharedPostgresTests`: bancos distintos, template com a última migration espelho, banco descartado sem
  sessão, sufixos `Command Timeout=3` e `Pooling=false`, e os 3 cenários da D5.
- [ ] 2.6 `OwnContainerWorkerInfrastructureFixtureTests`: nenhum banco novo no servidor compartilhado.
- [ ] 2.7 Rodada completa da suíte do workers no worktree da change, uma vez, antes dos guardas: aprovada, com o
  `docker events` conferindo os contêineres da D1 (5 Postgres + 9 RabbitMQ + Ryuk esperados).

## 3. Varredura (apps/workers)

- [ ] 3.1 Varredura da D5/Context repetida sobre o código da change, saída guardada; nenhuma consulta ao servidor sem
  filtro pelo próprio banco.

## 4. Guardas pela convenção 15 (apps/workers; defeitos temporários em `apps/workers/src/`)

Protocolo da D4: defeito sozinho, cópia com `sha256` antes, classe filtrada em ≥3 rodadas válidas (sem throttle fora da
rajada da largada, os primeiros 30 s; descartadas registradas), caso nomeado reprova 3/3, reversão conferida pelo `sha256`, 3 rodadas
válidas verdes. Discriminação no worktree da baseline quando não reprovar 3/3.

- [ ] 4.1 Defeito 1 (`ConversationContextLock.cs:135-136`, sem unlock) → `TaskJobConsumerTests` (os dois casos).
- [ ] 4.2 Defeito 2 (`TaskJobConsumer.cs:72`, prefetch 1) → `AgentDelegationConcurrencyTests`.
- [ ] 4.3 Defeito 3 (`AgentExecutionService.cs:283-302`, aquisição fora do `try`) → `ConversationContextLockFailureTests`.
- [ ] 4.4 Defeito 4 (`ConversationContextLock.cs:119-123`, sem `scope.Dispose()`) → `ConversationContextLockFailureTests`.
- [ ] 4.5 Defeito 5 (`KnowledgeIndexingService.cs:321`, sem `ContentRevision`) → `KnowledgeIndexingConcurrencyTests`.
- [ ] 4.6 Defeito 6 (`KnowledgeIndexingService.cs:330`, `affected < 0`) → `KnowledgeIndexingConcurrencyTests`.
- [ ] 4.7 Defeito do template (D2: `stored: false` em `20260907150345_AddKnowledgeBaseCatalog.cs`) →
  `KnowledgeSchemaMirrorTests.ContentLengthBytes_IsAStoredGeneratedColumnOverOctetLength`.
- [ ] 4.8 Tabela dos guardas em "O que o apply mudou" (ou "nada mudou"), com rodadas válidas e descartadas.

## 5. Seletor (scripts)

- [ ] 5.1 `test_selecionar_testes.py`: conjunto literal `{"Buteco.Api.Tests", "Buteco.Workers.Tests"}` e
  `assertNotIn` do `InboxOrchestratorRoundTrip.Tests` (D7).
- [ ] 5.2 `selecao-esperada.md` com o workers na linha do `SharedPostgresServer.cs`.
- [ ] 5.3 Prova: com o vínculo do workers removido do `.csproj`, o teste reprova; restaurado, passa.
  `python3 -B -m unittest discover -s scripts/tests` e `check-docs.py` verdes.

## 6. `max_connections` (apps/workers)

- [ ] 6.1 Rodada de diagnóstico com `BUTECO_TESTES_PG_MAX_CONNECTIONS=1000` e o amostrador por rótulo (D8); pico,
  p95 e mediana registrados na D8; valor final constante no `WorkerSharedPostgres` (nulo se pico ≤ 50).

## 7. Fechamento (apps/workers, scripts, docs)

- [ ] 7.1 Commit do apply; worktree de baseline no mesmo commit da `main`, limpo; `git diff --name-only` contra a
  `origin/main` antes de cada rodada (D10).
- [ ] 7.2 Varredura final guardada.
- [ ] 7.3 Série alternada (c1 b1), (b2 c2), (c3 b3), mais pares até 3 comparáveis por lado, pela D10 como registrada
  antes da série; tabela por rodada no design.
- [ ] 7.4 Nomes (lista da baseline contra cada rodada da change) e pares "com item"/"sem item".
- [ ] 7.5 Classes de prazo, dos dois lados (D10).
- [ ] 7.6 `docker events`: contagem por imagem dos dois lados conferida com a D1.
- [ ] 7.7 Recalibração do comentário da `WorkerHostCollection` (D9) e o que vai à #358 (comentário na issue).
- [ ] 7.8 Docs: `docs/inventario-testes.md` (destino das 29, guardas), `docs/development.md` (fixture do workers, regra 9,
  máquina e critério de CPU em Linux, o `suite-workers.sh`), `02-HISTORICO_E_STATUS.md` (entrada da fatia, série contra
  a D4 da #352, calibração do Mac como histórico, gatilho da #358).
- [ ] 7.9 Suíte do workers e seletor verdes antes do PR (CONTRIBUTING); archive com sync da `test-infrastructure` antes
  do push do PR (convenção 24).

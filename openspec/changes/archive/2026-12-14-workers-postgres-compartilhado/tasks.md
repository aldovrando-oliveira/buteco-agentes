Saídas em `~/.cache/buteco-agents/workers-postgres-compartilhado/` (rodadas filtradas, diagnóstico, guardas, série) e
`~/.cache/buteco-agents/355-baseline-f98f0d1/` (baseline de orientação). Roteiro: `~/.cache/buteco-agents/bin/suite-leves.sh`
(passos `build-workers`, `workers`, `filt-workers`), sempre pelo lock das suítes. Máquina: o Mac, com a VM do Podman
(design, Context e D10; decisão do dono de 13/12/2026, que revoga a do `srvlnxllm`). Toda rodada completa ou filtrada
guarda a saída inteira em arquivo.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F2 (13/12/2026): o PR #364 está mesclado; worktree
  `.claude/worktrees/api-postgres-compartilhado` removido (o rascunho `comentario-340.md` já estava publicado na #340),
  branch local apagada com `git branch -d` e a remota apagada.
- [x] 0.2 (repo) `main` em `f98f0d1` (= `origin/main`). A branch `test/355-workers-postgres-compartilhado` da proposta
  de 09/12 (`664fef6`, sobre `07e2792`) foi reaproveitada, por decisão do dono, com merge da `main` (`566ac8d`);
  worktree `.claude/worktrees/workers-postgres-compartilhado`. Worktree de baseline `.claude/worktrees/355-baseline`,
  destacado em `f98f0d1` e limpo.
- [x] 0.3 (apps/workers) Baseline de orientação no Mac, sobre `f98f0d1` (design, Context). Fora da comparação.
- [x] 0.4 (repo) Frente das Ferramentas imediatamente antes do apply. Em 13/12/2026 a frente estava fechada (#346–#349
  mescladas), sem PR aberto e sem trabalho tocando `Support/` do workers (design, D6). Repetir: PRs abertos, branches e
  worktrees. Se a `main` avançou: merge (não rebase) e reconferência de D1, D4, D6 e da varredura.
- [x] 0.5 (repo) Decisões do dono de 13/12/2026, registradas em D1/D6: as 3 `[MCP]` anteriores ao aviso e a
  `HttpToolEndToEndTests` seguem o padrão; o inventário das 3 atualizado na proposta; comentário na #378 (a parte do
  workers resolvida pela F5).

## 1. Vínculo e instância do workers (apps/workers, só testes)

- [x] 1.1 `Buteco.Workers.Tests.csproj`: `<Compile Include="..\..\..\..\tests\Shared\SharedPostgresServer.cs"
  Link="Support\SharedPostgresServer.cs" />`. Compila sem mudar o arquivo vinculado (`git diff tests/Shared` vazio).
- [x] 1.2 `Support/WorkerSharedPostgres.cs`: imagem, delegado com o `AppDbContext` do workers (D2), `MaxConnections` e a
  variável de diagnóstico (D8).
- [x] 1.3 `Support/ClassDatabase.cs`: `GetConnectionString()` sobre o `SharedDatabase` (D3).

## 2. Fixtures (apps/workers, só testes)

- [x] 2.1 `WorkerPostgresFixture`: banco do template; `MigrateAsync` mantido; descarte pela spec viva (host antes do
  banco, `DROP DATABASE … WITH (FORCE)`; a garantia é o pico da D8).
- [x] 2.2 `WorkerInfrastructureFixture`: banco do template + `RabbitMqContainer` próprio em `Task.WhenAll`;
  continua `sealed`.
- [x] 2.3 As 3 `[MCP]` anteriores ao aviso (`McpToolExecutionEndToEnd`, `McpToolSetResolver`,
  `McpToolSetResolverOAuth`) no padrão sem mudar uma linha delas: conferir `git diff --stat` vazio em `Mcp/` (D6).
- [x] 2.4 `Support/ContextAdvisoryLocks.cs` com as duas consultas filtradas; `TaskJobConsumerTests.CountContextAdvisoryLocksAsync`
  e `ConversationContextLockFailureTests.TerminateLockBackendAsync` passam a usá-la, sem mudar caso, nome ou asserção (D5).
- [x] 2.5 `WorkerSharedPostgresTests`: bancos distintos, template com a última migration espelho, banco descartado sem
  sessão, sufixos `Command Timeout=3` e `Pooling=false`, e os 3 cenários da D5.
- [x] 2.6 Nenhuma fixture de contêiner próprio no workers: `grep` por `PostgreSqlBuilder` em `Support/` e nos testes
  só acha o servidor vinculado (D1, D3).
- [x] 2.7 Rodada completa da suíte do workers no worktree da change, uma vez, antes dos guardas: aprovada, com o
  `podman events` conferindo os contêineres da D1 (1 Postgres + 9 RabbitMQ esperados) e o `podman ps -a` do fim sem
  sobra.

## 3. Varredura (apps/workers)

- [x] 3.1 Varredura da D5/Context repetida sobre o código da change, saída guardada; nenhuma consulta ao servidor sem
  filtro pelo próprio banco.

## 4. Guardas pela convenção 15 (apps/workers; defeitos temporários em `apps/workers/src/`)

Protocolo da D4: defeito sozinho, cópia com `sha256` antes, classe filtrada (`filt-workers`) em ≥3 rodadas válidas
(`CPU_Speed_Limit` 100 do início ao fim; descartadas registradas com a CPU mínima), caso nomeado reprova 3/3, reversão
conferida pelo `sha256`, 3 rodadas válidas verdes. Discriminação no worktree da baseline quando não reprovar 3/3.

- [x] 4.1 Defeito 1 (`ConversationContextLock.cs:135-136`, sem unlock) → `TaskJobConsumerTests` (os dois casos).
- [x] 4.2 Defeito 2 (`TaskJobConsumer.cs:72`, prefetch 1) → `AgentDelegationConcurrencyTests`.
- [x] 4.3 Defeito 3 (`AgentExecutionService.cs:283-302`, aquisição fora do `try`) → `ConversationContextLockFailureTests`.
- [x] 4.4 Defeito 4 (`ConversationContextLock.cs:119-123`, sem `scope.Dispose()`) → `ConversationContextLockFailureTests`.
- [x] 4.5 Defeito 5 (`KnowledgeIndexingService.cs:321`, sem `ContentRevision`) → `KnowledgeIndexingConcurrencyTests`.
- [x] 4.6 Defeito 6 (`KnowledgeIndexingService.cs:330`, `affected < 0`) → `KnowledgeIndexingConcurrencyTests`.
- [x] 4.7 Defeito do template (D2: `octet_length` → `char_length` em `20260907150345_AddKnowledgeBaseCatalog.cs:39`; o
  `stored: false` da proposta reprovou pelo motivo errado, D2) →
  `KnowledgeSchemaMirrorTests.ContentLengthBytes_IsAStoredGeneratedColumnOverOctetLength`.
- [x] 4.8 Tabela dos guardas em "O que o apply mudou" (ou "nada mudou"), com rodadas válidas e descartadas.

## 5. Seletor (scripts)

- [x] 5.1 `test_selecionar_testes.py`: conjunto literal `{"Buteco.Api.Tests", "Buteco.Workers.Tests"}` e
  `assertNotIn` do `CrossAppTaskStoreCompatibility.Tests` (vincula só o `RawHttpServer.cs`) e do
  `InboxOrchestratorRoundTrip.Tests` (D7). O teste do `RawHttpServer.cs` não muda.
- [x] 5.2 `selecao-esperada.md` com o workers na linha do `SharedPostgresServer.cs`.
- [x] 5.3 Prova: com o vínculo do workers removido do `.csproj`, o teste reprova; restaurado, passa.
  `python3 -B -m unittest discover -s scripts/tests` e `check-docs.py` verdes.

## 6. `max_connections` (apps/workers)

- [x] 6.1 Rodada de diagnóstico com `BUTECO_TESTES_PG_MAX_CONNECTIONS=1000` e o amostrador por rótulo (D8); pico,
  p95 e mediana registrados na D8; valor final constante no `WorkerSharedPostgres` (nulo se pico ≤ 50).

## 7. Fechamento (apps/workers, scripts, docs)

- [x] 7.1 Commit do apply; worktree de baseline no mesmo commit da `main`, limpo; `git diff --name-only` contra a
  `origin/main` antes de cada rodada (D10).
- [x] 7.2 Varredura final guardada.
- [x] 7.3 Série alternada (c1 b1), (b2 c2), (c3 b3), mais pares até 3 comparáveis por lado, pela D10 como registrada
  antes da série; tabela por rodada no design.
- [x] 7.4 Nomes (lista da baseline contra cada rodada da change) e pares "com item"/"sem item".
- [x] 7.5 Classes de prazo, dos dois lados (D10).
- [x] 7.6 `podman events`: contagem por imagem dos dois lados conferida com a D1; `podman ps -a` de largada e fim.
- [x] 7.7 Recalibração do comentário da `WorkerHostCollection` (D9) e o que vai à #358 (comentário na issue).
- [x] 7.8 Docs: `docs/inventario-testes.md` (destino das 29, guardas), `docs/development.md` (fixture do workers, regra 9
  com o api e o workers), `02-HISTORICO_E_STATUS.md` (entrada da fatia, série contra a D4 da #352, a calibração da F1
  como histórico, a decisão do Mac sobre o `srvlnxllm`, gatilho da #358).
- [x] 7.9 Suíte do workers e seletor verdes antes do PR (CONTRIBUTING); archive com sync da `test-infrastructure` antes
  do push do PR (convenção 24).

**Onde fica cada coisa:**

- **Saídas:** em `~/.cache/buteco-agents/inbox-tests-postgres-compartilhado/` (rodadas filtradas, diagnóstico, guardas e série) e em `~/.cache/buteco-agents/356-baseline-89cf527/` (a baseline de orientação).
- **Roteiro:** o `~/.cache/buteco-agents/bin/suite-leves.sh`, com os passos `build-<s>`, `<s>` e `filt-<s>`, sendo `s` um de `inbox`, `rt-crossapp`, `rt-connectors`, `rt-inbox`, `api` e `workers`. Roda sempre pelo lock das suítes, e com `AMOSTRA=2` nas suítes da fatia (design, D8).
- **Máquina:** o Mac, com a VM do Podman.
- **Antes de toda rodada:** `podman ps -a` vazio, sem contêiner nem compose, e `free -m` da VM registrado no início e no fim (design, D8).
- **Saída:** toda rodada guarda a saída inteira em arquivo.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F5 (14/12/2026):
  - o PR #380 está mesclado em `89cf527`;
  - o worktree `.claude/worktrees/workers-postgres-compartilhado` foi removido, limpo e sem arquivo ignorado relevante;
  - a branch local foi apagada com `git branch -d`;
  - **a branch remota `test/355-workers-postgres-compartilhado` continua.** O modo automático recusou o `git push --delete`, e ela espera a autorização do dono.
- [x] 0.2 (repo) Critério de fim da trilha registrado:
  - a #381 foi criada;
  - os comentários estão na #356 e na #357;
  - a subseção do `02` é o primeiro commit desta branch (`e664d83`).
- [x] 0.3 (repo) A `main` está em `89cf527` (= `origin/main`). A branch é `test/356-inbox-tests-postgres-compartilhado`, no worktree `.claude/worktrees/inbox-tests-postgres-compartilhado`. O worktree de baseline é `.claude/worktrees/356-baseline`, destacado em `89cf527` e limpo.
- [x] 0.4 (inbox, tests/) Baseline de orientação das quatro suítes, sobre `89cf527` (design, Context). Fora da comparação.
- [x] 0.5 (repo) Decisões do dono sobre a proposta (revisão de 14/12/2026, `c65d22b`):
  - a limpeza de órfãos no `SharedPostgresServer.cs`, pelo motivo da D13 da #352 (D3);
  - o `rt-inbox` fora, por ser a suíte da #176; registrado no `02` como candidato a fatia própria se a rodada final da F4 (#357) mostrar pressão de memória nele (#370);
  - o `ApiConnectorsRoundTrip` em `[vazio]`, pela spec (D1);
  - na D3: a tolerância de ±1 s no instante de início, com o cenário do dono vivo relido; e o cliente Docker por dependência explícita ou só pela API pública do Testcontainers, decidido no apply.
- [x] 0.6 (repo) Imediatamente antes do apply: PRs abertos, branches e worktrees. Se a `main` avançou: merge (não rebase) e reconferência de D1, D4 e da varredura.
  - 14/12/2026: nenhum PR aberto; a `origin/main` continua em `89cf527`; worktrees: o da fatia, o de baseline, o principal e o do estudo.

## 1. Servidor compartilhado: dono e órfãos (tests/Shared; afeta api, workers, inbox, CrossApp, ApiConnectors)

- [x] 1.1 `SharedPostgresServer.cs`: os três rótulos do dono no `StartAsync` (D3).
- [x] 1.2 `SharedPostgresServer.cs`: a limpeza de órfãos antes de subir o servidor, dentro do `_gate`, com a tolerância de ±1 s no instante de início. O cliente Docker é decidido aqui (D3): dependência explícita no `Directory.Packages.props` e nos cinco `.csproj`, ou só a API pública do Testcontainers. A escolha, o motivo e a conferência contra a 4.13.0 ficam registrados. O 404 da remoção é ignorado, e o log diz quantos achou e quantos removeu.
- [x] 1.3 Conferir que o arquivo continua sem tipo de app e compila sem outra mudança no api e no workers (`dotnet build` dos dois projetos de teste).

## 2. Fixtures (só testes)

- [x] 2.1 (inbox) `Buteco.Inbox.Tests.csproj`: o vínculo do `SharedPostgresServer.cs`. Entram também o `Support/InboxSharedPostgres.cs` (imagem `postgres:18`, delegado com o `AppDbContext` do inbox, `MaxConnections` e a variável de diagnóstico) e o `Support/ClassDatabase.cs` (D9).
- [x] 2.2 (inbox) As 4 fixtures no banco do template, com descarte host → banco e `DROP … WITH (FORCE)`. O `PostgresOnlyFixture.Postgres` vira `ClassDatabase`, e a `ConnectionString` da `ReconciliationFactoryFixture` continua. Os arquivos de classe ficam sem diff (`git diff --stat` só em `Support/`, no `.csproj` e nos testes novos).
- [x] 2.3 (inbox) `InboxSharedPostgresTests`:
  - bancos distintos;
  - o template com a última migration do inbox;
  - o banco descartado sem sessão apontando para ele;
  - os 6 cenários da D3.
- [x] 2.4 (tests/CrossApp) O vínculo, o `Support/CrossAppSharedPostgres.cs` (delegado que lança) e as 6 classes com banco vazio por teste, só na fixture de cada uma. Entra o `CrossAppSharedPostgresTests`: banco vazio e descarte.
- [x] 2.5 (tests/ApiConnectors) O vínculo, o `Support/ApiConnectorsSharedPostgres.cs` (delegado que lança) e a `RoundTripFixture` com banco vazio por classe, descartado depois dos hosts. Entra o `ApiConnectorsSharedPostgresTests`: banco vazio e descarte.
- [x] 2.6 (inbox, tests/) Nenhum `PostgreSqlBuilder` sobra no inbox, no CrossApp nem no ApiConnectors: o `grep` só acha o arquivo vinculado.
- [x] 2.7 (inbox, tests/) Uma rodada completa de cada suíte trocada, antes dos guardas: aprovadas, com zero ignorados. O `podman events` confere 1 Postgres por suíte, e o `podman ps -a` do fim não tem sobra, ou tem só o servidor que a limpeza remove na rodada seguinte, registrado.

## 3. Varredura (inbox, tests/)

- [x] 3.1 A varredura da D5 repetida sobre o código da change, com a saída guardada: nenhuma consulta ao servidor sem filtro pelo próprio banco.

## 4. Guardas pela convenção 15 (inbox; defeitos temporários em `apps/inbox/src/` e em `tests/`)

O protocolo é o da D4: o defeito sozinho, a cópia com `sha256` antes, e a classe filtrada (`filt-inbox`) em ≥3 rodadas válidas, com o `CPU_Speed_Limit` em 100 do início ao fim.
- **Com o defeito:** o caso nomeado reprova 3/3.
- **Revertido:** a reversão é conferida pelo `sha256`, e há 3 rodadas válidas verdes.
- **Quando não reprovar 3/3:** discriminação no worktree da baseline.

- [x] 4.1 Defeito 1 (`ContactSessionResolver.cs:24-41`, sem o `catch` da Session) → `ContactSessionResolverTests`.
- [x] 4.2 Defeito 2 (`ContactSessionResolver.cs:121`, sem o detach do Contact) → `ContactSessionResolverTests`.
- [x] 4.3 Defeito 3 (`InboundMessageOrchestrator.cs:78`, sem `DetachAddedEntities()`) → `InboundMessageOrchestratorTests`.
- [x] 4.4 Defeito 4 (`InboundMessageOrchestrator.cs:131-142`, conflito de `xmin` como sucesso) → `InboundMessageOrchestratorTests`.
- [x] 4.5 Defeito 5 (`DebounceSweepService.cs:173-179`, o perdedor do claim segue) → `DebounceRestartAndConcurrencyTests`.
- [x] 4.6 Defeito 6 (`DispatchReconciliationService.cs:272-278`, o perdedor da reivindicação segue) → `DispatchReconciliationTests`.
- [x] 4.7 Defeito do template (D2: sem o filtro de `20260810165646_AddPendingDispatch.cs:44`) → `DebounceSessionSerializationTests.SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst`.
- [x] 4.8 Defeito da regra `[vazio]` (D2: `CreateFromTemplateAsync` no lugar do `CreateEmptyAsync`), no CrossApp e no ApiConnectors → o teste de apoio de cada um e as classes reprovam.
- [x] 4.9 Defeitos da limpeza (D3): sem a chamada → cenário 1; sem a comparação do instante de início → cenário 4 (PID reaproveitado); comparação exata, sem a tolerância → cenário 3 (dono vivo relido). Todos no `InboxSharedPostgresTests`.
- [x] 4.10 A tabela dos guardas em "O que o apply mudou" (ou "nada mudou"), com as rodadas válidas e as descartadas.
  - Registrada no design. Achados: o d1 é visto pelo `SamePair` e pelo `AfterTimeout`, e não pelo `NewPair` (igual na baseline); o d2 não reprova nem na baseline (guarda fraco anterior, no `02`); no template o caso nomeado trava em vez de reprovar (no `02`); o guarda "sem a chamada" da limpeza mudou para o cenário 6, com um defeito a mais (premissa falsa, registrada).

## 5. Seletor (scripts)

- [x] 5.1 `test_selecionar_testes.py`: o conjunto literal dos cinco projetos; o `assertNotIn` do `Buteco.Connectors.Tests` e do `InboxOrchestratorRoundTrip.Tests`; o inbox e o CrossApp saem do teste de "outro arquivo de `tests/Shared/`" (D6). O teste do `RawHttpServer.cs` não muda.
- [x] 5.2 `selecao-esperada.md:67`, com os cinco projetos.
- [x] 5.3 Prova: com o vínculo de cada um dos três novos tirado do `.csproj`, um de cada vez, o teste reprova; restaurado, passa. `python3 -B -m unittest discover -s scripts/tests` e `check-docs.py` verdes.

## 6. `max_connections` (inbox, tests/)

- [x] 6.1 Rodada de diagnóstico por projeto, com `BUTECO_TESTES_PG_MAX_CONNECTIONS=1000` e o amostrador por rótulo (D7). Pico, p95 e mediana registrados na D7. O valor final é constante em cada instância, nulo se o pico for ≤ 50.
- [x] 6.2 Na mesma rodada, o diagnóstico do `ProcessExit` (D3), com o resultado comentado na #370.
  - O handler começa e não termina (design, "O que o apply mudou"); comentado na #370 em 15/12/2026, junto com a prova da limpeza entre processos.

## 7. Fechamento (inbox, tests/, api, workers, scripts, docs)

- [x] 7.1 Commit do apply. O worktree de baseline fica no mesmo commit da `main`, limpo. Antes de cada rodada, `git diff --name-only` contra a `origin/main` (D8).
  - O apply é o `167d382`; o worktree de baseline ficou em `89cf527`, limpo; a `main` não mudou durante a série.
- [x] 7.2 A varredura final guardada.
- [x] 7.3 A série conjunta alternada (c1 b1), (b2 c2), (c3 b3), com as quatro suítes por rodada, mais pares por suíte até 3 comparáveis por lado, pela D8 como registrada antes da série. A tabela por suíte e por rodada vai ao design.
- [x] 7.4 Os nomes (a lista da baseline contra cada rodada da change) e os pares "com item"/"sem item".
- [x] 7.5 As classes de prazo, dos dois lados (D8).
- [x] 7.6 O `podman events`: contagem por imagem dos dois lados, conferida com a D1. O `podman ps -a` e o `free -m` de largada e fim.
- [x] 7.7 Fora da série: as suítes completas do `apps/api` e do `apps/workers` aprovadas (D3, D8), com o único ignorado sendo o da #381 no api.
- [x] 7.8 Docs e issues:
  - `docs/inventario-testes.md`: o destino das classes, os guardas e a linha da F3 na tabela de fatias;
  - `docs/development.md`: o inbox e os `tests/` no servidor compartilhado, a limpeza de órfãos e a regra 9 com os cinco projetos;
  - `02-HISTORICO_E_STATUS.md`: a entrada da fatia e a série contra a D4 da #352;
  - comentário na #370, com a parte do servidor compartilhado resolvida e o diagnóstico do `ProcessExit`.
  - Feito em 15/12/2026; e o comentário na #381 com o caso que trava e o d2 (pedido do dono).
- [x] 7.9 Antes do PR, verdes e com zero ignorados: as quatro suítes da fatia, o seletor e o `check-docs`. O archive se faz com sync da `test-infrastructure` antes do push do PR (convenção 24).
  - 15/12/2026: as quatro suítes 100% verdes e com zero ignorados nas 26 janelas da série; o seletor (18 OK) e o `check-docs` verdes. Archive com sync da `test-infrastructure` em 15/12/2026, depois da aprovação do dono (`11516fd`).

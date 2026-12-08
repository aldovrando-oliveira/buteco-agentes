**Só testes do `apps/api`, `tests/Shared/`, `scripts/` e docs.** Nenhum arquivo de `apps/api/src/` fica alterado (os
defeitos da D5 são temporários e voltam pela cópia com `sha256`). Nenhuma classe `[MCP]` muda de caso, nome ou
asserção; as 3 da `ApiFactoryFixture` só trocam o tipo da fixture (design, D6). **Nada de commit** até o dono pedir.

**Parada** (convenção 9, critério da #219): parar e voltar ao dono se uma correção mudar comportamento ou contrato, ou
**reduzir cobertura** (caso removido, asserção afrouxada, tolerância maior, cenário retirado). Seguir e registrar se só
acrescentar teste ou cenário para pôr um guarda no lugar certo, ou tocar comentário ou documentação.

Scripts locais (fora do repo): `~/.cache/buteco-agents/bin/suite-leves.sh` (lock, CPU 100 e load < 8, `--no-build`,
`podman events`, veredito assimétrico) e `354-baseline.sh` (a série). Saídas em `~/.cache/buteco-agents/354-baseline/`
(baseline e série) e `~/.cache/buteco-agents/api-postgres-compartilhado/` (guardas, diagnóstico e fechamento).

**Critérios de aceite da F2** (seção 4 do `tasks.md` da #352, copiados): a F2 só fecha com os quatro.

- **Pool e banco desfeitos por classe:** no fim de cada classe, `NpgsqlConnection.ClearPool` da connection string dela e
  `DROP DATABASE … WITH (FORCE)`; um teste da própria fixture afirma que, terminada a classe, o banco não existe mais e
  nenhuma conexão aponta para ele.
- **Pico de conexões medido de novo, `max_connections` fixado por ele:** rodada à parte com o amostrador; padrão da
  imagem (100) se o pico couber em 50; senão o menor valor que deixe o pico em no máximo metade, no `design.md` com o
  pico e a folga; 1000 não é aceito sem essa medida.
- **`IdentityTokenPruneQueryPlanTests` em contêiner próprio**, com fixture só dela e banco vazio; conferida por rodada
  com `BUTECO_MEDICAO=1` da classe sozinha, aprovada, saída guardada.
- **A série alternada de fechamento** com `max_connections` no valor final.
- **O seletor conhece o arquivo vinculado:** mapeia o arquivo de `tests/Shared/` para toda suíte que o vincula por
  `<Compile Include … Link>`, com teste em `scripts/tests/test_selecionar_testes.py` (mudar só o arquivo seleciona cada
  suíte que o vincula, e nenhuma outra).
- **O arquivo vinculado não conhece app nenhum:** nenhum tipo de app; a migração do template e a imagem por parâmetro;
  compila sem alteração nos projetos que o vinculam.

## 0. Baseline e conferências (feitos na proposta)

- [x] 0.1 (repo) Worktree da baseline `.claude/worktrees/baseline-api-pg-compartilhado`, destacado em `02077dc` (`main`
  do dia, com o PR #361), árvore limpa. **Fica até o fim da série de fechamento** (o lado da baseline da série do fechamento roda nele, destacado no commit da série; D10).
- [x] 0.2 (apps/api) Baseline b1, b2 e b3 pelo `354-baseline.sh` (`build-api` e três rodadas `api`), saída completa em
  `~/.cache/buteco-agents/354-baseline/`, sem `grep`/`head` no cano. Por rodada: duração, casos, contêineres por imagem,
  CPU mín. e mediana, threads do `.trx`, veredito. Tabela no design.
  **Feito:** b1 e b3 INCONCLUSIVAS (reprovaram com CPU abaixo de 100), repetidas como b1r e b3r; APROVADAS b2, b1r e
  b3r: 491,9 / 407,7 / 526,5 s, 189 Postgres + 2 RabbitMQ, 6 threads; a b3r com 29 Postgres de fora da suíte na janela,
  fora da faixa comparável.
- [x] 0.3 (apps/api) Lista de casos por nome, por classe, do `.trx` da b2 (a primeira aprovada) em `354-baseline/nomes.txt`; duração por caso
  das classes de prazo (design, D10) em `354-baseline/prazo.txt`.
  **Feito:** 2313 casos em 258 classes, iguais nas cinco rodadas; 32 casos de prazo.
- [x] 0.3a (repo) Merge da `origin/main` (`bbd40f4`, #343) nesta branch, sem rebase e sem conflito. Conferências contra
  a `main` nova no design: D1 (contagens iguais; a #343 não criou classe com contêiner), D5 (só o item 3 moveu), D6 (a
  frente agora é #344–#349, sem branch que altere as 3 `[MCP]`). As 0.1–0.3 acima são histórico de `02077dc`.
- [x] 0.3c (repo) Merge da `origin/main` (`a272713`, #344), sem rebase e sem conflito. Reconferências contra a `main`
  nova no design:
  - D1 recontada: 186; 145 / 16 / 1 / 24; 11 `[conc]`;
  - D5: o item 3 moveu de novo (`:452` / `:865`); os itens 12 e 13 entraram;
  - D6: as `[MCP]` novas seguem o padrão;
  - D7 e a varredura: o `pg_stat_activity`;
  - D10 revista: comparação só na série do fechamento; sem baseline nova.
- [x] 0.3b (apps/api) Baseline nova sobre `bbd40f4` (hoje histórico e orientação, fora da comparação; D10), no mesmo worktree (agora destacado em `bbd40f4`, limpo) e no
  mesmo regime, em `~/.cache/buteco-agents/354-baseline-bbd40f4/`.
  **Feito:** b1, b2 e b3 APROVADAS e comparáveis: 638,4 / 484,1 / 468,8 s, 189 Postgres + 2 RabbitMQ, 6 threads.
  `nomes.txt` (da b1) com 2529 casos em 260 classes, iguais nas três; `prazo.txt` com 32 casos. As duas falhas da
  baseline de `02077dc` não reapareceram.
- [x] 0.4 (repo) Conferência da frente das Ferramentas (#340–#349) em 07/12/2026: nenhum PR aberto; #341 e #342
  fechadas; a branch `feat/343-operacoes-de-ferramenta` sem commit próprio, com a change não commitada no worktree dela
  (migration nova, testes no molde da `HttpToolTestFixture`). As `[MCP]` que derivam de fixture que a fatia muda: 3 da
  `ApiFactoryFixture` (vão para a `OwnContainerApiFactoryFixture`) e 2 da `MigrationPostgresCollection` (ficam nela).
  Escolha no design, D6. Repetir no fechamento (7.6).
- [x] 0.5 (repo) A POC contra a `main` de hoje (design, "A POC contra a `main` de hoje") e a varredura do servidor em
  `02077dc` (design, "Varredura"): só o `pg_locks` da `UserRoleChangeTests` vaza.
- [x] 0.5a (docs) Revisão do dono (07/12/2026), registrada no design: as 3 `[MCP]` para a
  `OwnContainerApiFactoryFixture` (D6); regra do seletor só para o arquivo novo (D8); regra de decisão da série
  pré-registrada e baseline comparável (D10); discriminação na fixture antiga e CPU 100 nas rodadas filtradas (D5).
  No `02`, o item em aberto de `tests/Shared/**` atualizado e as duas falhas da baseline como itens em aberto.
- [x] 0.5b (repo) Comentário no épico #340 (classe nova com `ApiFactoryFixture` vai para o servidor compartilhado; quem
  precisar de contêiner próprio usa a `OwnContainerApiFactoryFixture`), publicado em 07/12/2026.
- [x] 0.7 (repo) Imediatamente antes da 1.1: conferir de novo que nenhuma branch aberta da #345–#349 altera:
  - `AgentMcpBindingEndpointsTests`, `McpServerEndpointsTests` ou `HttpClientHeaderRedactionTests` (as 3 da
    `OwnContainerApiFactoryFixture`);
  - nem a `AgentHttpToolBindingTests`.

  A conferência cobre branch remota, branch local e trabalho não commitado nos worktrees; a #343 e a #344 estão
  mescladas desde `a272713`. Na conferência da proposta (08/12/2026) não havia branch nenhuma da #345–#349. Se alguma alterar, parar e voltar ao dono.
  **Feito (08/12/2026, início do apply):** `main` em `a272713`, sem avanço. Nenhuma branch remota da #345–#349. A única
  local é a `feat/345-execucao-de-ferramentas`, em `a272713`, sem commit próprio, e o trabalho não commitado dela é só
  `openspec/changes/execucao-de-ferramentas/`, que não cita nenhuma das quatro classes. Nenhum worktree tem alteração
  nelas.
- [x] 0.6 (repo) Worktree `poc-pg-compartilhado` removido antes da tarefa 1.1 (é referência da F2 e está registrado no
  design da #352 e aqui), conferido um a um: nada fora dos 3 arquivos da POC do api e dos 3 do workers já descritos.
  **Feito:** exatamente os 6 arquivos, nada não rastreado. O diff contra `49d3d66` e o `SharedPostgres.cs` foram guardados
  em `~/.cache/buteco-agents/api-postgres-compartilhado/poc/` antes do `git worktree remove --force` (o índice tinha o
  `UU` do `stash apply`).

## 1. O arquivo vinculado (tests/Shared, apps/api)

- [x] 1.1 (tests/Shared) `tests/Shared/SharedPostgresServer.cs` (design, D2): servidor por instância, template migrado
  por delegado uma vez e só no primeiro pedido de template, `CreateFromTemplateAsync`/`CreateEmptyAsync` com nome único e
  `CREATE DATABASE` serializado, `SharedDatabase.DisposeAsync` com `ClearPool` e `DROP DATABASE … WITH (FORCE)`, rótulo
  `buteco.tests.shared-postgres`, descarte no `ProcessExit`. Só `Npgsql` e `Testcontainers.PostgreSql`.
- [x] 1.2 (apps/api) `Buteco.Api.Tests.csproj` com o `<Compile Include … Link>` do arquivo; `Support/ApiSharedPostgres.cs`
  com a instância do api (imagem `pgvector/pgvector:pg18`, delegado com `AppDbContext.MigrateAsync`) e o
  `max_connections` da D9 (constante; a variável de ambiente só para a rodada de diagnóstico).
- [x] 1.3 (apps/api) `SharedPostgresServerTests` (teste da fixture): o banco de uma classe não existe mais depois do
  descarte e nenhuma sessão de `pg_stat_activity` aponta para ele; dois pedidos dão dois nomes; o banco vazio não tem
  `__EFMigrationsHistory` nem tabela do schema; o do template tem a última migration do assembly.

## 2. As fixtures do api no servidor compartilhado (apps/api, testes)

- [x] 2.1 (apps/api) `ApiFactoryFixture`: banco do template com `MigratesOnInitialize`, vazio sem ele;
  `PostgresConnectionString` do banco da classe; descarte dos hosts derivados e depois do banco; `UsesOwnContainer`
  (design, D3). `NoProviderSameDatabaseHost` sem mudança de comportamento.
- [x] 2.2 (apps/api) `Support/OwnContainerApiFactoryFixture.cs`; as 3 `[MCP]` (`AgentMcpBindingEndpointsTests`,
  `McpServerEndpointsTests`, `HttpClientHeaderRedactionTests`) passam a ela, só o tipo.
- [x] 2.3 (apps/api) `AgentDeactivationFixture`, `AgentProviderRejectionFixture`, `NoProvidersConfiguredFixture` e o
  Postgres da `A2ATaskLifecycleFixture` no banco do template; o RabbitMQ da A2A fica.
- [x] 2.4 (apps/api) `Support/LockWaits.cs`: `AdvisoryWaitersAsync` (o `pg_locks`, filtrado pelo próprio banco) e
  `BlockedBackendsAsync` (o `pg_stat_activity` da #344, com o mesmo texto). A `UserRoleChangeTests` e a
  `AgentHttpToolBindingTests.Concurrency.cs` esperam por ele (design, D7).
- [x] 2.5 (apps/api) Cenários de servidor na `SharedPostgresServerTests` (design, D7): a espera vista no banco A não
  aparece na consulta do guarda rodada no banco B; o lock da chave do anel preso no banco A não impede um host com o
  banco B de carregar o anel; a espera em `pg_stat_activity` (linha em `FOR UPDATE` no banco A, outra sessão do A
  esperando) não aparece no `BlockedBackendsAsync` rodado no banco B e aparece no A.
- [x] 2.6 (apps/api) Teste de apoio: uma `OwnContainerApiFactoryFixture` iniciada não cria banco no servidor
  compartilhado (a lista de bancos do servidor antes e depois) e tem connection string de outro host/porta.
- [x] 2.7 (apps/api) Rodada da suíte completa de api no worktree da change, uma vez, antes dos guardas: aprovada,
  saída guardada; falha de infraestrutura (banco em uso, conexões) é corrigida aqui, sem tocar caso.
  **Feito:**
  - **1ª rodada** (`api-postgres-compartilhado/suite-2.7-r1-53300/`): reprovou 15 casos das classes de migration com
    `53300` a 100. A causa foi a conexão ociosa de cada banco da coleção de migration, e a correção, a
    `SharedMigrationDatabases` sem pool (design, D9). Nenhum caso foi tocado.
  - **Rodada válida** (`suite-2.7/`, a 100): APROVADA, 2587 casos verdes e 1 ignorado, 423,7 s, CPU 60 / 67, 6 threads.
    Subiram 25 Postgres + 2 RabbitMQ: o servidor compartilhado, as 23 `[MCP]` de contêiner próprio (3 da
    `OwnContainerApiFactoryFixture`, 19 das fixtures MCP e 1 da coleção de migration antiga) e o contêiner do teste de
    apoio da 2.6.

## 3. Migration e o teste de tempo (apps/api, testes)

- [x] 3.1 (apps/api) `Support/SharedMigrationCollection.cs` e `SharedMigrationDatabases.cs` (design, D4), com o mesmo
  contrato da `MigrationPostgresFixture` e os bancos apagados no fim da coleção.
- [x] 3.2 (apps/api) As 9 classes não `[MCP]` da `MigrationPostgresCollection`, fora a `QueryPlan`, trocam só o nome da
  coleção: `KnowledgeBaseContentMode`, `KnowledgeDocumentEvents`, `KnowledgeIndexingRequests`, `RejectionMetrics`,
  `ExtendIdentityKeyRetention`, `IdentityIssuerMigration`, `UserRoleMigration`, `IdentityTokenPruneConcurrency`,
  `IdentityKeyRingConcurrency`.
- [x] 3.3 (apps/api) As 5 de `IAsyncLifetime` na classe (`AgentDescriptionAndSkills`, `AgentMcpServerAllowedTools`,
  `EmbeddingMetrics`, `ExecutionMetrics`, `LlmEnabledModels`) entram na coleção nova, com `CreateDatabaseAsync()` no
  lugar do contêiner.
- [x] 3.4 (apps/api) `IdentityTokenPruneQueryPlanTests` com `QueryPlanPostgresFixture` (contêiner próprio, banco vazio,
  sem contêiner quando `BUTECO_MEDICAO` não é `1`); rodada da classe sozinha com `BUTECO_MEDICAO=1`, aprovada, saída em
  `api-postgres-compartilhado/query-plan/`.
  **Feito:** aprovada, 1 Postgres na janela (o da classe; o servidor compartilhado não subiu), CPU 100; lote de tokens
  50,7 ms e revogação por subject 58,6 ms, abaixo dos 100 ms.
- [x] 3.5 (apps/api) `MigrationPostgresFixture`/`MigrationPostgresCollection`: o comentário diz que ficam só com as 2
  `[MCP]` até a frente fechar.

## 4. Prova das `[conc]` (apps/api, testes; defeitos temporários em apps/api/src)

Para cada linha da D5:

1. Cópia do arquivo de produção, com `sha256`.
2. O defeito sozinho, listado no log.
3. A classe filtrada em **3 rodadas válidas**, o caso nomeado reprovando em **todas**.
4. Revertido pela cópia, `sha256` conferido, **3 rodadas válidas verdes**.

**Toda rodada filtrada só conta com `CPU_Speed_Limit` 100 do início ao fim**, verde ou reprovada; sem isso é descartada
e repetida, e as descartadas ficam no log com a CPU mínima. Saída completa de cada rodada em
`api-postgres-compartilhado/guardas/conc-<n>/`.

**Se o defeito não reprovar 3/3 com a fixture nova** (design, D5, discriminação): as mesmas 3 rodadas válidas com o
mesmo defeito no worktree da baseline (fixture antiga), revertido lá pela cópia com `sha256`, saídas em
`guardas/conc-<n>/antiga/`.

- Reprova 3/3 lá: a classe volta à fixture antiga e o caso vai para "O que o apply mudou".
- Também falha só às vezes lá: guarda fraco pré-existente, registrado em "O que o apply mudou" e como item em aberto
  no `02`; a classe não volta.

- [x] 4.1 (apps/api) Defeito 1, `KnowledgeBaseCatalogTests` (índice da pasta não único na migration).
- [x] 4.2 (apps/api) Defeito 2, `KnowledgeDocumentCatalogTests` (varredura sem `FOR UPDATE SKIP LOCKED`).
- [x] 4.3 (apps/api) Defeito 3, `KnowledgeDocumentCatalogTests` (sem token de concorrência, modelo e snapshot juntos).
- [x] 4.4 (apps/api) Defeito 4, `UserEditTests` (sem o `catch` do 23505).
- [x] 4.5 (apps/api) Defeito 5, `InvitationCreateTests` (sem o `catch` do 23505).
- [x] 4.6 (apps/api) Defeito 6, `FederatedInvitationConcurrencyTests` (commit no lugar do rollback).
- [x] 4.7 (apps/api) Defeito 7, `UserBootstrapWithoutEmailTests` (sem o lock do bootstrap).
- [x] 4.8 (apps/api) Defeito 8, `UserRoleChangeTests` (troca de papel sem o lock; prova também o filtro do `pg_locks`).
- [x] 4.9 (apps/api) Defeito 9, `UserDeactivationRoutesTests` (desativação sem o lock).
- [x] 4.10 (apps/api) Defeito 10, `IdentityTokenPruneConcurrencyTests` (chave da rotação na limpeza).
- [x] 4.11 (apps/api) Defeito 11, `IdentityKeyRingConcurrencyTests` (carga do anel sem o lock).
- [x] 4.12 (apps/api) Defeito 12, `AgentHttpToolBindingTests` (o `PUT` sem o `FOR UPDATE` do agente; reprova a
  `Race3_TwoPutsOnTheSameAgent_TheLastWins_WithoutCollision`; prova também a espera filtrada do `pg_stat_activity`).
- [x] 4.13 (apps/api) Defeito 13, `AgentHttpToolBindingTests` (índice `(AgentId, FunctionName)` não único na
  migration; reprova a `TheIndexRejectsACollisionWrittenStraightIntoTheDatabase`).
- [x] 4.14 (apps/api) Defeito 14, `AgentHttpToolBindingTests` (as operações lidas sem o `FOR SHARE`; reprovam a
  `Race2_PutDuringARename_CopiesTheNewName` e a `Race4_OperationDeletedDuringThePut_Is400_NotA500`, as duas 3/3).
- [x] 4.15 (apps/api) `git diff --stat apps/api/src` vazio depois da 4.14.

**Resultado da seção 4 (08/12/2026).**

- **Onde está:** `~/.cache/buteco-agents/bin/354-guarda.py`, saídas em `api-postgres-compartilhado/guardas/conc-<n>/`.
  Em cada uma: `guarda.log`, `defeito.diff`, as cópias com `sha256` e as rodadas.
- **Rodadas:** cada defeito teve 6 rodadas válidas (3 com o defeito e 3 revertidas), todas com CPU 100 do início ao fim.
  **Nenhuma foi descartada.**
- **Reversão:** em todos, o diff dos arquivos do defeito ficou vazio depois de revertido, com o `sha256` conferido; o
  build foi refeito.
- **Fixture das rodadas** (conferido na revisão do apply): os 14 defeitos rodaram de 01:21 a 02:14 de 08/12, todos
  depois da correção da coleção de migration sem pool (`SharedMigrationDatabases.cs`, 01:04) e com o código final das
  fixtures. Depois das rodadas mudou só o resumo XML do `CreateEmptyAsync` em `tests/Shared/SharedPostgresServer.cs`
  (02:15, comentário, tarefa 7.7). Nenhuma rodada foi refeita.

| # | Classe | Caso nomeado com o defeito | Também reprovaram (3/3) | Revertido |
|---|---|---|---|---|
| 1 | `KnowledgeBaseCatalogTests` | `FolderIndex_ConcurrentInsertsOfTheSameFolder_ExactlyOneWins` 3/3 | `FolderIndex_RefusesSecondBaseWithTheSameFolder`, `FolderIndex_InactiveBaseStillHoldsTheFolder`, `CreateSynced_TwoConcurrentCreatesOfTheSameFolder_OneCreatesTheOtherGets409` | 3/3 verdes |
| 2 | `KnowledgeDocumentCatalogTests` | `DispatchQueries_AreEmittedWithForUpdateSkipLocked` 3/3; **`TwoConcurrentSweeps_PublishEachRequestExactlyOnce` 0/3** | `SweepQueryFailure_Throws_AndDoesNotOpenTheWindow`, `SweepService_SurvivesAFailedCycle_AndPublishesInALaterOne_WithoutAnyCall` | 3/3 verdes |
| 3 | `KnowledgeDocumentCatalogTests` | `DocumentUpdateAndDelete_CarryTheReadRevisionInTheWhereClause` 3/3 | `ConcurrentOperatorUpdates_WithDifferentTexts_GetDistinctRevisions`, `ConcurrentUpserts_WithDifferentTexts_OnAnExistingDocument_GetDistinctRevisions` | 3/3 verdes |
| 4 | `UserEditTests` | `AWriteBetweenTheCheckAndTheUpdate_Is409_NotA500` 3/3 | `TwoConcurrentEdits_ToTheSameEmail_AreOneOkAndOne409_NeverA500` | 3/3 verdes |
| 5 | `InvitationCreateTests` | `AnInsertBetweenTheCheckAndTheWrite_Is409_NotA500` 3/3 | `TwoConcurrentInvitations_ForTheSameEmail_AreOne201AndOne409_NeverA500` | 3/3 verdes |
| 6 | `FederatedInvitationConcurrencyTests` | `TheLinkThatFails_UndoesTheConsumption` 3/3 | — | 3/3 verdes |
| 7 | `UserBootstrapWithoutEmailTests` | `WithoutTheEmail_OnlyWarns_ThenTwoConcurrentBootstrapsCreateOneUser` 3/3 | — | 3/3 verdes |
| 8 | `UserRoleChangeTests` | `AWriteWaitingOnTheLock_RereadsTheCallerAsAdmin` 3/3 | `AChange_TakesTheLock_ThenRereadsTheCaller_ThenWrites`, `TheTwoLastAdmins_DemotingThemselvesAtOnce_LeaveOneAdmin`, `TwoAdminsDeactivatingAndDemotingEachOther_LeaveOneActiveAdmin`, `TwoAdminsDemotingEachOther_OneWins_OneIs403_AndOneStaysAdmin` | 3/3 verdes |
| 9 | `UserDeactivationRoutesTests` | `ADeactivation_TakesTheLock_ThenRereadsTheCaller_ThenWrites` 3/3 | `TwoUsersDeactivatingEachOther_OneWins_OneIs403_AndOneStaysActive` | 3/3 verdes |
| 10 | `IdentityTokenPruneConcurrencyTests` | `WithThePruneLockHeld_TheCycleSkips_AndRemovesOnceItIsReleased` 3/3 | `WithTheRotationLockHeld_TheCycleStillRuns` | 3/3 verdes |
| 11 | `IdentityKeyRingConcurrencyTests` | `TwoConcurrentChecks_AgainstAnEmptyTable_CreateOneKeyOfEachUsage` 3/3 | — | 3/3 verdes |
| 12 | `AgentHttpToolBindingTests` | `Race3_TwoPutsOnTheSameAgent_TheLastWins_WithoutCollision` 3/3 | — | 3/3 verdes |
| 13 | `AgentHttpToolBindingTests` | `TheIndexRejectsACollisionWrittenStraightIntoTheDatabase` 3/3 | `Put_SameFunctionInTwoTools_…`, `Put_InactiveToolCountsInTheCollision`, `Rename_ToTheFunctionOfAnotherToolOfTheAgent_…`, `Rename_ListsEveryAffectedAgent`, `Race1_…`, `Race2_…` | 3/3 verdes |
| 14 | `AgentHttpToolBindingTests` | `Race2_PutDuringARename_CopiesTheNewName` 3/3 **e** `Race4_OperationDeletedDuringThePut_Is400_NotA500` 3/3 | — | 3/3 verdes |

**Discriminação do defeito 2** (`guardas/conc-2/antiga/`, worktree da baseline movido para `a272713`, a mesma `main`).

- **Fixture antiga, com o mesmo defeito:** a corrida passou 3/3 e o par determinístico reprovou 3/3, o mesmo resultado
  da fixture nova. Revertido, 3/3 verdes.
- **O que isso diz:** a fatia não enfraqueceu esse guarda. A metade de corrida não pegava o defeito nem antes, e a
  própria classe o documenta ("a corrida pode não acontecer numa execução… por isso o par determinístico vem no teste
  seguinte").
- **O que fica:** pela regra da D5, é guarda fraco pré-existente, registrado no design ("O que o apply mudou") e no
  `02` como item em aberto. A classe não volta à fixture antiga.

## 5. O seletor (scripts)

- [x] 5.1 (scripts) `selecionar-testes.py`: `SERVIDOR_PG_COMPARTILHADO`, classificação própria antes de "tudo",
  `_exigir` e suíte completa de cada `_dono` (design, D8). O `NginxRouting.cs` continua em "tudo".
- [x] 5.2 (scripts) `test_selecionar_testes.py`: só o arquivo novo seleciona `Buteco.Api.Tests` completo e não
  `Buteco.Inbox.Tests` nem `Buteco.Connectors.Tests`; arquivo ausente falha. Linha nova em `selecao-esperada.md`,
  **partindo da versão da `main` (`bbd40f4`, igual em `a272713`)**, em que o "tudo" já inclui o `Buteco.HttpToolContract.Tests` (#343). A
  linha nova e as conferências do teste do seletor contam com esse projeto; nenhuma linha da `main` é desfeita.
- [x] 5.3 (scripts) `python3 -B -m unittest discover -s scripts/tests` aprovado.
  **Feito:** 16 testes aprovados, entre eles a G5 nova. Prova contra o defeito, com uma cópia do script sem a regra 9
  (`SELECIONAR_TESTES_SCRIPT`), saídas em `api-postgres-compartilhado/seletor/`:
  - reprovaram a linha nova da G1 e três casos da G5 (seleção, só quem vincula e o arquivo ausente);
  - o `Determinismo` deu erro só porque a cópia roda de fora do repo;
  - com o script versionado, 16/16.

## 6. `max_connections` (apps/api)

- [x] 6.1 (apps/api) Amostrador adaptado (`~/.cache/buteco-agents/bin/354-diag.sh`, pelo rótulo do contêiner); rodada
  de diagnóstico da suíte completa, fora da série, com o servidor a 1000; pico, p95 e mediana de conexões de cliente,
  ativas e bancos abertos, e a CPU do contêiner, em `api-postgres-compartilhado/diag/`.
  **Feito:** pico de 9 conexões de cliente (p95 8, mediana 5), 4 ativas e 6 bancos com conexão (design, D9). A 1ª medida
  (`diag-1-com-pool/`, pico de 72) foi antes da correção da 2.7.
- [x] 6.2 (apps/api) `max_connections` final pela regra (100 se o pico ≤ 50), escrito no design com o pico e a folga; a
  constante da 1.2 ajustada; sem 1000.
  **Feito:** 100, o padrão da imagem (`MaxConnections = null`, sem `-c`), com folga de 91 sobre o pico.

## 7. Fechamento

- [x] 7.1 (apps/api) Série alternada no regime da baseline, `max_connections` final, change e baseline no mesmo commit
  da `main` (worktree de baseline destacado nele e limpo): (c1 b1), (b2 c2), (c3 b3), pelo `suite-leves.sh`, saída
  completa. Tabela por rodada (duração, casos, contêineres por imagem, CPU mín. e mediana,
  threads do `.trx`, veredito, comparável ou não e por quê).
  - A regra de decisão é a da D10, pré-registrada: 3 rodadas comparáveis por lado no mínimo, e a série continua
    alternando até haver. Só a série entra na comparação; as baselines de `02077dc` e `bbd40f4` são histórico.
  - `main` com mudança em `apps/api/`, `libs/`, `tests/` ou `scripts/` durante a série: a série recomeça sobre a `main`
    nova (D10).
  - Inconclusiva se repete.
  - As falhas da baseline, se reaparecerem, são comparadas com a baseline antes de concluir.
  **Feito (08/12/2026):** c1 b1 b2 c2 c3 b3, mais a b4 pela regra 2, porque a b1 ficou fora da faixa (o compose de
  outro projeto, `buteco-portal_web_1`, subiu na janela). Todas as rodadas foram aprovadas com 6 threads, e a `main`
  ficou em `a272713` do começo ao fim. A tabela está no design, em "Série do fechamento".
- [x] 7.2 (repo) Varredura do estado do servidor de novo (a mesma da proposta), saída guardada; todo achado filtrado
  pelo banco ou fora do servidor compartilhado.
  **Feito (08/12/2026), saída em `api-postgres-compartilhado/varredura/varredura.txt`:** nenhum achado vaza entre bancos.
  - **Filtrados pelo próprio banco:** o `pg_locks` e o `pg_stat_activity` dos guardas, agora no `LockWaits`; o
    `pg_stat_activity` da `SharedPostgresServerTests`, pelo nome do banco do teste.
  - **Fora do servidor compartilhado:** os `CREATE DATABASE` da `MigrationPostgresFixture` (as 2 `[MCP]`) e da
    `QueryPlanPostgresFixture`, cada uma no próprio contêiner. Os `Command Timeout` são do `RejectionMetricsWriterTests`,
    em `127.0.0.1:1`, e do `tests/InboxOrchestratorRoundTrip.Tests`, outra suíte.
  - **O próprio servidor:** `template1`, `CREATE`/`DROP DATABASE`, `ClearPool` e `max_connections`, no
    `tests/Shared/SharedPostgresServer.cs`.
- [x] 7.3 (apps/api) Nomes de caso iguais entre os dois lados da série (`diff` dos `.trx`); pares "com item"/"sem item" do
  inventário com os dois lados; classes de prazo lado a lado com a baseline (D10).
  **Feito:** os 2580 nomes da b1 estão todos nas três rodadas da change, que têm só os 8 casos de apoio a mais. Nenhum
  caso mudou de resultado, e as classes de prazo estão lado a lado no design.
- [x] 7.4 (apps/api) A lista das classes que recebem banco vazio (lida do código) igual às 16 da D1 e às `[vazio]` não
  `[MCP]` do inventário; o `podman events` do fechamento sem Postgres de classe fora das `[MCP]`, da `QueryPlan` (só com
  `BUTECO_MEDICAO`) e do servidor.
  **Feito:** cada rodada da change subiu 25 Postgres, e a baseline, 190.
- [x] 7.5 (apps/api) Decisão pela regra da D10, que não muda depois de ver os números:
  - ganho afirmado só se as faixas comparáveis não se sobrepõem;
  - o número declarado é a diferença das medianas, com as duas faixas;
  - faixas sobrepostas: série inconclusiva, ganho não afirmado.

  Depois, a comparação com a D4 da #352 ([M] −91,7 s, faixa −76 a −92, + [E] −10 a −15 s), com o desvio explicado.
  **Feito: série inconclusiva, ganho não demonstrado pela D10 (84,0 s nas medianas, faixas sobrepostas pela c1 com CPU mín. 30); nas rodadas com CPU mín. 60–62, −87,6 s, só como leitura, coerente com a POC da #352.** As faixas se sobrepõem (change 322,1 a 432,8 s; baseline 413,2 a
  701,7 s). A diferença das medianas é 84,0 s, dentro da faixa [M] da D4 (−76 a −92 s), sem a parte [E] por cima.
- [x] 7.6 (repo) Frente das Ferramentas conferida de novo; interseção nova registrada no design e na #354.
  **Feito (08/12/2026, depois da série):** a `main` está em `a272713`, e a `feat/345-execucao-de-ferramentas` tem 0
  commits sobre ela. O worktree da #345 tem só a proposta, em `openspec/`, sem fixture do api: **nenhuma interseção
  nova**.
- [x] 7.7 (tests/Shared, apps/workers) O arquivo vinculado sem tipo de app (grep guardado); compilado sem alteração num
  vínculo de prova no projeto do workers, desfeito depois (a F5 faz o vínculo de verdade).
  **Feito:** o grep por tipo, namespace, `DbContext`, migration ou opção de app não acha nada no arquivo
  (`vinculo-workers/grep-tipos-de-app.txt`). Antes disso, um comentário citava a tabela de histórico do EF; foi
  reescrito, para não deixar dúvida diante do cenário da spec.

  O vínculo de prova no `Buteco.Workers.Tests.csproj` compilou sem erro. O `.csproj` voltou pela cópia, com o `sha256`
  conferido, e os dois projetos foram recompilados.
- [x] 7.8 (docs) `docs/inventario-testes.md`: destino das 161 classes do api que a fatia mudou (template, vazio,
  contêiner próprio) e as `[MCP]` com a fixture em que ficaram.
  **Feito:** a seção F2 do inventário ganhou o resultado dos guardas, a exceção do defeito 2 e os contêineres da série.
- [x] 7.9 (docs) `docs/development.md`: a fixture do servidor compartilhado do api ("Rodar os testes") e a exceção do
  arquivo vinculado na tabela do seletor.
- [x] 7.10 (docs) `02-HISTORICO_E_STATUS.md`, antes do archive:
  - a entrada da fatia (baseline, guardas, `max_connections`, série pela regra da D10, comparação com a D4);
  - os itens em aberto das falhas da baseline atualizados com o que o fechamento viu, sem contar como corrigidas sem
    prova;
  - os guardas fracos pré-existentes, se a discriminação da D5 achar algum.
  **Feito:** entrada `api-postgres-compartilhado` no fim do `02`; o item das falhas da baseline ganhou o que a série
  viu; o guarda fraco do defeito 2 já estava registrado.
- [x] 7.11 (repo) `python3 scripts/check-docs.py`; `python3 scripts/selecionar-testes.py --passos` guardado em
  `selecao-de-testes.txt`, e os passos que ele pedir além do api rodados uma vez; `openspec validate
  api-postgres-compartilhado --strict`.
  **Feito (08/12/2026):** o seletor, contra `a272713`, pede `check-docs`, os testes de `scripts/`, o api e os três
  round-trips. O api é a série do fechamento. Os round-trips rodaram uma vez, pelo lock, e passaram:
  `CrossAppTaskStoreCompatibility` 10/10, `InboxOrchestratorRoundTrip` 16/16 e `ApiConnectorsRoundTrip` 12/12
  (`api-postgres-compartilhado/rt/`). `check-docs`, os testes de `scripts/` e o `validate --strict` passaram.
- [x] 7.12 (repo) Archive com sync antes do PR (o requisito novo de `test-infrastructure`); worktree
  `baseline-api-pg-compartilhado` removido depois de a série estar no `02`.
  **Feito (08/12/2026):** sync do delta em `openspec/specs/test-infrastructure/spec.md` (1 requisito ADDED e 2
  MODIFIED), archive em `openspec/changes/archive/2026-12-08-api-postgres-compartilhado/`. O worktree
  `baseline-api-pg-compartilhado` estava limpo e foi removido; o `poc-pg-compartilhado` já tinha saído na 0.6.

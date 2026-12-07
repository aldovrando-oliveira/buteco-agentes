## Context

F2 da #352 (`suites-dotnet-mais-leves`, arquivada em `openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/`),
issue #354. As decisões que esta change aplica estão lá: D4 (ganho), D5 (prova da convenção 15), D6 (condições do
reuso), D7 (escopo da F2), D10 (frente das Ferramentas), D13 (arquivo vinculado) e as seções 3 e 4 do `tasks.md`
(modelo e critérios de aceite da F2, copiados para o `tasks.md` desta change). A régua é a convenção 5 do `01` e o
inventário vivo é o `docs/inventario-testes.md`.

O que é diferente de 06/12/2026, quando a POC foi medida sobre `49d3d66`, está na seção "A POC contra a `main` de hoje".

### Baseline (07/12/2026, `02077dc`)

Worktree destacado e limpo `.claude/worktrees/baseline-api-pg-compartilhado`, na `main` do dia (com o PR #361 da F1),
`suite-leves.sh` (lock, CPU 100 e load < 8 na largada, `--no-build`, `podman events`, veredito assimétrico), compose
parado, 6 threads (padrão da #302). Saída completa em `~/.cache/buteco-agents/354-baseline/<rodada>/`, sem
`grep`/`head` no cano. **A série alternada começa aqui** (pedido do dono: a #352 mostrou a baseline do api variando de
410 a 520 s): b1, b2 e b3 rodam agora, e o fechamento intercala as rodadas da change com b4 em diante, no mesmo
worktree e no mesmo regime (D10).

| Rodada | Início | Duração | Casos | Contêineres (`podman events`) | CPU mín. / mediana | Threads (`.trx`) | Veredito |
|---|---|---|---|---|---|---|---|
| b1 | 00:36 | 574,3 s | 2311 + 1 reprovado + 1 ignorado | 189 Postgres + 2 RabbitMQ | 41 / 52 | 6 | **INCONCLUSIVA** (reprovou com CPU abaixo de 100) |
| b2 | 00:49 | 491,9 s | 2312 + 1 ignorado | 189 + 2 | 62 / 67 | 6 | APROVADA |
| b3 | 01:02 | 454,0 s | 2310 + 2 reprovados + 1 ignorado | 189 + 2 | 58 / 67 | 6 | **INCONCLUSIVA** |
| b1r | 01:12 | 407,7 s | 2312 + 1 ignorado | 189 + 2 | 62 / 67 | 6 | APROVADA (repete a b1) |
| b3r | 01:44 | 526,5 s | 2312 + 1 ignorado | **218** + 2 | 62 / 67 | 6 | APROVADA (repete a b3); **duração fora da comparação** |

**Leitura, como dado:**

- **Três APROVADAS: 407,7 / 491,9 / 526,5 s**, mediana 491,9 s. A faixa (119 s) é tão larga quanto a da #352
  (410–520 s), e nenhuma rodada ficou em CPU 100 do início ao fim.
- **As duas reprovações, inconclusivas pela regra assimétrica e repetidas:**
  - b1: `KnowledgeBaseIndexingSummaryTests.SummaryQuery_CostDoesNotGrowWithNumberOfBases`, `Expected: 2, Actual: 3`
    (`:152`), com CPU 41 / 52, a mais baixa da série;
  - b3: os dois casos da `TwoFactorRequiredRenewalTests` (fixture derivada da `LocalUsersFixture`) com
    `Npgsql.NpgsqlException: Received unknown response H for SSLRequest (expecting S or N)`. A conexão chegou a algo que
    responde HTTP na porta que deveria ser a do Postgres da classe. Registrado sem conclusão de causa; é o tipo de
    falha que contêineres por classe expõem e que o fechamento pode ou não repetir.
- **A b3r esperou o lock por ~24 min**, porque uma rodada de outra sessão (worktree `operacoes-de-ferramenta`, #343)
  estava com ele. Durante a b3r, o `podman events` contou 29 Postgres a mais que nas outras: ele conta toda a VM, e não
  há como atribuí-los. Pela regra o verde conta, mas **a duração da b3r não entra na faixa comparável** (D10).
- **189 Postgres**, contra 186 em `49d3d66`: os 3 a mais são as fixtures de 3 classes `[MCP]` novas da #167 e da
  #342.
- **Nomes:** 2313 casos em 258 classes, iguais nas cinco rodadas (`354-baseline/nomes.txt`, da b2). Classes de prazo
  em `354-baseline/prazo.txt`.
- O `RODADAS` da primeira repetição não dividiu no zsh e rodou uma só rodada (a b1r). Isso está registrado no
  `runner.log`, e a b3r rodou à parte.

### A POC contra a `main` de hoje

A POC (`.claude/worktrees/poc-pg-compartilhado`, destacada em `49d3d66`, nunca commitada) mudou três arquivos do api:
`Support/SharedPostgres.cs` (novo), `Support/ApiFactoryFixture.cs` (pede banco ao servidor quando
`BUTECO_TESTES_PG_COMPARTILHADO=1`) e o `pg_locks` da `UserRoleChangeTests` filtrado pelo banco. O índice do worktree
mostra o `ApiFactoryFixture.cs` como `UU` (resto de um `stash apply`), mas o conteúdo não tem marca de conflito: o
diff contra `HEAD` é o da POC.

Entre `49d3d66` e `02077dc`, a #167, a #341 e a #342 mudaram nos testes do api (`git diff --stat`: 38 arquivos, +2368
−92):

- **`ApiFactoryFixture`, `MigrationPostgresFixture`, `LocalUsersFixture` e as quatro fixtures de Postgres próprio
  (`A2ATaskLifecycle`, `AgentDeactivation`, `AgentProviderRejection`, `NoProvidersConfigured`): sem mudança.** A POC
  aplica sem conflito de conteúdo.
- **`McpConnectionTestFixture` e `McpDestinationFixture` (#341):** só o `using Buteco.Api.McpServers.OAuth` virou
  `Buteco.Api.OutboundAuth` e `McpOAuthTokenClient.HttpClientName` virou `McpOAuthTokenCaller.HttpClientName`. O
  Postgres próprio de cada uma não mudou.
- **`HttpToolTestFixture` (#342, nova):** `WebApplicationFactory` com Postgres próprio (`pgvector/pgvector:pg18`), dois
  endpoints de token falsos e captura de log; usada só pela `HttpToolCatalogTests` `[MCP]`.
- **`RecordedRoleClients` (#342, novo):** auxiliar que grava um usuário e emite o token pelo anel de uma
  `WebApplicationFactory<Program>` qualquer. Não sobe contêiner e não depende da fixture.
- **Classes novas com contêiner:** `McpServerSavedCredentialRecheckTests` (MCT) e `HttpToolCatalogTests` (HTF), A, e
  `HttpToolTokenDestinationTests` (MD), todas `[MCP]`. **Nenhuma classe nova não `[MCP]` com contêiner.**
- **Classes sem contêiner (U):** 10 novas, todas `[MCP]`.
- **Fora do api:** a migration nova da #342 entra no template sem mudança aqui (o template é migrado pelo
  `MigrateAsync` do assembly, no início do processo).

**O que isso muda no plano:** nada no desenho da POC. Muda o que a POC não precisava decidir: as `[MCP]` que derivam
das fixtures que a fatia muda (D6). A POC as levava ao servidor compartilhado junto com as outras; esta change não.

### Varredura do estado do servidor (`02077dc`)

`grep` em `apps/api`, `libs/` e `tests/` (código e testes) por roles, `ALTER SYSTEM`, `ALTER DATABASE`,
`CREATE EXTENSION`, `pg_locks`, `pg_stat_*`, `pg_terminate_backend`, `pg_cancel_backend`, `set_config`, `WithCommand`,
`max_connections`, `template1`, `CREATE/DROP DATABASE`, `Command Timeout`, `ClearPool`. No `apps/api`:

| Ocorrência | Vaza entre bancos? |
|---|---|
| `UserRoleChangeTests.cs:226`: `SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted` | **Sim**: conta o servidor inteiro. Filtrado pelo banco (D7) |
| `AppDbContext.cs:103`: `HasPostgresExtension("vector")` | Não: vai no template, por banco |
| `MigrationPostgresFixture.cs:50`: `CREATE DATABASE` sem `TEMPLATE` | Não: parte do `template1`, como deve (D4) |
| `RejectionMetricsWriterTests.cs:83`: `Command Timeout=1` para `127.0.0.1:1` | Não: não usa servidor nenhum |

O resto da tabela da #352 (locks consultivos por banco, `xmin`, collation) continua valendo. A varredura se repete no
fechamento (tarefa 7.2), com a saída guardada.

## Goals / Non-Goals

**Goals:**

- Toda classe do `apps/api` com contêiner, salvo as `[MCP]` e a `IdentityTokenPruneQueryPlanTests`, num servidor
  Postgres por processo, com banco próprio por classe (template ou vazio), nunca dividido.
- O arquivo do servidor em `tests/Shared/`, sem tipo de app, pronto para a F5 e a F3 vincularem sem alteração.
- Os quatro critérios da seção 4 da #352 cumpridos e registrados; as 10 `[conc]` do api provadas contra o defeito.
- A série alternada de fechamento comparada com a D4 da #352.

**Non-Goals:**

- Classes `[MCP]` (D6), workers (F5), inbox e `tests/` (F3), extração das D (F4, inclusive a `AgentCardEndpointTests`
  sair da `A2ATaskLifecycleFixture`).
- Mudar o número de threads (#302) ou qualquer arquivo de produção.
- Compartilhar o RabbitMQ da `A2ATaskLifecycleFixture` (exigiria `VirtualHost`, D9 da #352).

## Decisions

### D1. Escopo por classe, a partir do inventário

O inventário conta 185 classes com contêiner no api (79 na tabela raiz, 106 em Identity/Users). Delas:

| Destino | Classes | Quantas |
|---|---|---|
| **Banco do template**, servidor compartilhado | todas as que usam `ApiFactoryFixture` ou derivada (`LocalUsers`, `UserBootstrap`, `FederatedLogin` e derivadas, `ExternalApplications`, `ModelCuration`, as `Fixture` aninhadas, a `ApiHostCompositionCollection`), mais `AgentDeactivationFixture` (2), `AgentProviderRejectionFixture` (1), `NoProvidersConfiguredFixture` (1) e o Postgres da `A2ATaskLifecycleFixture` (2), salvo as linhas abaixo | **144** |
| **Banco vazio**, servidor compartilhado | as `[vazio]` não `[MCP]`: `IdentityKeyRingGateTests` e `AgentBeforeCurationMigrationTests` (`MigratesOnInitialize = false`); `AgentDescriptionAndSkills`, `AgentMcpServerAllowedTools`, `EmbeddingMetrics`, `ExecutionMetrics`, `LlmEnabledModels` (`*MigrationTests` com `IAsyncLifetime` na classe); `KnowledgeBaseContentMode`, `KnowledgeDocumentEvents`, `KnowledgeIndexingRequests`, `RejectionMetrics`, `ExtendIdentityKeyRetention`, `IdentityIssuer`, `UserRole` (`*MigrationTests` da coleção), `IdentityTokenPruneConcurrencyTests` e `IdentityKeyRingConcurrencyTests` | **16** |
| **Contêiner próprio, banco vazio** (D4) | `IdentityTokenPruneQueryPlanTests` | **1** |
| **Fica como está** (`[MCP]`, D6) | 3 na `ApiFactoryFixture`, 2 na `MigrationPostgresCollection`, 14 na `McpConnectionTestFixture`, 4 na `McpDestinationFixture` e derivada, 1 na `HttpToolTestFixture` | **24** |

As 17 `[vazio]` do api fora as `[MCP]` batem com a lista do inventário (19, menos `McpServerAuthHeaderName` e
`McpServerOAuth`). A lista das que recebem banco vazio é comparada com a do inventário no fechamento (tarefa 7.4).

Contêineres esperados numa rodada (a baseline de 06/12 subiu 186 Postgres + 2 RabbitMQ): 1 Postgres compartilhado +
os Postgres das `[MCP]` (3 da subclasse de contêiner próprio, 19 das fixtures MCP, 1 da coleção de migration que
sobra) = **~24 Postgres**, mais os **2 RabbitMQ** da `A2ATaskLifecycleFixture`; +1 Postgres com `BUTECO_MEDICAO=1`. O número exato sai do
`podman events` do fechamento.

### D2. O arquivo vinculado: `tests/Shared/SharedPostgresServer.cs`

Namespace `Buteco.Tests.Shared`, como o `NginxRouting.cs`. Referencia só `Npgsql` e `Testcontainers.PostgreSql`, que
os projetos de teste do api e do workers já têm. Superfície:

- `SharedPostgresServer(string image, Func<string, Task> migrateTemplate)`: uma instância por app, guardada num campo
  estático da fixture do app. A imagem e o delegado vêm do app: no api, `pgvector/pgvector:pg18` e um delegado que
  monta um `AppDbContext` com a connection string recebida e chama `MigrateAsync`. **Nenhum tipo de app entra no
  arquivo** (critério da seção 4).
- `Task<SharedDatabase> CreateFromTemplateAsync()` e `Task<SharedDatabase> CreateEmptyAsync()`.
  - Na primeira chamada, sobe o contêiner (mesma imagem, mesmas credenciais das fixtures de hoje, `max_connections` da
    D9 e um rótulo `buteco.tests.shared-postgres` para o amostrador e a contagem).
  - O template é migrado uma vez, só quando o primeiro banco do template é pedido, por uma conexão sem pool, e as
    conexões dele são fechadas antes da primeira cópia (`CREATE DATABASE … TEMPLATE` recusa template com sessão aberta).
  - Os `CREATE DATABASE` passam por um semáforo, como na POC.
  - O banco vazio parte do `template1` (o `CREATE DATABASE` sem `TEMPLATE`): **o template só é alcançável pelo
    `CreateFromTemplateAsync`** (D6.3 da #352, risco 16).
- `SharedDatabase : IAsyncDisposable`, com `ConnectionString` e `Name`. Nome único (`t_<guid>` ou `e_<guid>`). O
  `DisposeAsync` faz `NpgsqlConnection.ClearPool` da connection string dele e `DROP DATABASE … WITH (FORCE)` por uma
  conexão sem pool ao banco `postgres`.
- O contêiner é descartado no `ProcessExit`. Com o Ryuk desligado nesta máquina, um processo morto à força deixa o
  contêiner; o rótulo serve para achá-lo (risco).

Por que uma instância por app e não um estático global no arquivo: o mesmo processo de teste nunca tem dois apps, mas o
arquivo vinculado em dois projetos não pode guardar estado que dependa da imagem do outro. A fixture do app é dona da
instância.

### D3. As fixtures do api

- **`ApiFactoryFixture`:** no `InitializeAsync`, sem `SharedDatabaseConnectionString`, pede ao servidor o banco do
  template quando `MigratesOnInitialize` é verdadeiro e o vazio quando é falso (é o que a POC fazia, mas agora
  estrutural, não por variável de ambiente). O `MigrateAsync` continua sendo chamado: com o template ele não aplica
  nada, e a fixture continua dizendo o que garante. `PostgresConnectionString` passa a ser a do banco da classe. O
  `DisposeAsync` descarta os hosts derivados, depois o banco (pool e `DROP`), como hoje descarta o contêiner. O host
  "depois do reinício" (`NoProviderSameDatabaseHost`) continua sem banco próprio.
- **Contêiner próprio por opção, só para quem a D6 deixa fora:** a fixture ganha `protected virtual bool
  UsesOwnContainer => false`. Uma subclasse nova, `OwnContainerApiFactoryFixture`, devolve `true` e mantém o caminho
  de hoje (`_postgres.StartAsync`, `DisposeAsync` do contêiner). **Sem variável de ambiente:** o reuso é o padrão, e a
  exceção é por tipo.
- **`AgentDeactivationFixture`, `AgentProviderRejectionFixture`, `NoProvidersConfiguredFixture`,
  `A2ATaskLifecycleFixture`:** trocam o `PostgreSqlContainer` pelo banco do template; o resto (DI, publishers,
  RabbitMQ da A2A) não muda.
- **O servidor do api** é um estático numa classe de apoio nova (`Support/ApiSharedPostgres.cs`), com a imagem e o
  delegado de migração do `AppDbContext`. É o único lugar do api que conhece o arquivo de `tests/Shared/`.

### D4. Migration e o teste de tempo

- **Coleção nova `SharedMigrationCollection`** (fixture `SharedMigrationDatabases`), com o mesmo contrato da
  `MigrationPostgresFixture` (`CreateDatabaseAsync()` devolve a connection string de um banco vazio), mas pedindo ao
  servidor compartilhado e apagando, no fim da coleção, os bancos que criou. As 9 classes não `[MCP]` (fora a
  `QueryPlan`) trocam o nome da coleção; nenhuma outra linha delas muda.
  - Por que coleção nova e não mudar a `MigrationPostgresFixture`: as 2 `[MCP]` (`McpServerAuthHeaderNameMigrationTests`
    e `McpServerOAuthMigrationTests`) estão nela e ficam de fora (D6); mudar a fixture as levaria junto.
  - A coleção continua serial entre as classes dela, como hoje. O ganho é o contêiner, não o paralelismo.
- **As 5 classes de migration com `IAsyncLifetime` na classe** entram na `SharedMigrationCollection` (o "mover para
  MPC" do inventário, agora para a coleção nova) e trocam o `PostgreSqlContainer` por `CreateDatabaseAsync()`: 1 banco
  vazio por teste, onde hoje sobe 1 contêiner por teste (~19).
- **`IdentityTokenPruneQueryPlanTests`:** sai da `MigrationPostgresCollection` para uma fixture só dela
  (`QueryPlanPostgresFixture`, `IClassFixture`), com contêiner próprio e banco vazio, como hoje. Conferência: rodada
  com `BUTECO_MEDICAO=1` da classe sozinha, aprovada, saída guardada (tarefa 3.4). Sem `BUTECO_MEDICAO`, a fixture não
  sobe contêiner (o caso é pulado antes; o `InitializeAsync` da fixture confere a mesma variável), para não somar um
  contêiner à suíte padrão.
- **A `MigrationPostgresCollection` fica** com as 2 `[MCP]` e o contêiner próprio. Sai quando a frente das Ferramentas
  fechar e as duas forem reclassificadas.
- **Teste da fixture (risco 16):** o banco vazio não tem `__EFMigrationsHistory` nem tabela do schema; o banco do
  template tem `__EFMigrationsHistory` com a última migration do assembly.

### D5. As 10 `[conc]` do api: o defeito de cada uma

**O pedido citava "as 18 `[conc]` do api"; 18 é o total do inventário** (api 10, workers 4, inbox 4, D5 da #352).
Todas as 10 do api mudam de fixture nesta fatia. Protocolo (convenção 15, D5 da #352): com a fixture nova, cada
defeito **sozinho**, como mudança mínima no código de produção listada no log; a classe filtrada em **pelo menos 3
rodadas**, o caso nomeado reprovando em **todas**; revertido pela cópia com `sha256` conferido, 3 rodadas verdes.
Rodada reprovada só conta com CPU 100 do início ao fim; rodada verde com o defeito devolve a classe à fixture antiga
(`OwnContainerApiFactoryFixture` ou `MigrationPostgresCollection`) e o caso vai para "O que o apply mudou".

| # | Classe | Defeito (produção) | Caso que tem de reprovar |
|---|---|---|---|
| 1 | `KnowledgeBaseCatalogTests` | índice da pasta deixa de ser único: `unique: true` → `false` em `Migrations/20261003045343_AddKnowledgeBaseSync.cs:135` (chega ao template, que é migrado no processo; o snapshot não muda e não há mudança pendente de modelo) | `FolderIndex_ConcurrentInsertsOfTheSameFolder_ExactlyOneWins` |
| 2 | `KnowledgeDocumentCatalogTests` | a varredura sem lock: some o `FOR UPDATE SKIP LOCKED` da consulta sem ids, `KnowledgeIndexingRequestDispatcher.cs:159` | `TwoConcurrentSweeps_PublishEachRequestExactlyOnce` (e o determinístico `DispatchQueries_AreEmittedWithForUpdateSkipLocked`) |
| 3 | `KnowledgeDocumentCatalogTests` | sem token de concorrência: `.IsConcurrencyToken()` sai de `AppDbContext.cs:381` **e** do snapshot (`AppDbContextModelSnapshot.cs:780`), juntos, para não haver mudança pendente de modelo; o token não gera operação de schema | `DocumentUpdateAndDelete_CarryTheReadRevisionInTheWhereClause` |
| 4 | `UserEditTests` | o 23505 do e-mail não vira 409: sai o `catch` de `Users/Management/UserEndpoints.cs:116` | `AWriteBetweenTheCheckAndTheUpdate_Is409_NotA500` |
| 5 | `InvitationCreateTests` | idem no convite: sai o `catch` de `Users/AccessLinks/InvitationEndpoints.cs:113` | `AnInsertBetweenTheCheckAndTheWrite_Is409_NotA500` |
| 6 | `FederatedInvitationConcurrencyTests` | o 23505 do vínculo confirma o consumo: `RollbackAsync` → `CommitAsync` no `catch` de `Identity/Federated/FederatedInvitationEndpoints.cs:162-168` | `TheLinkThatFails_UndoesTheConsumption` |
| 7 | `UserBootstrapWithoutEmailTests` | sem o `pg_advisory_xact_lock` do bootstrap, `Users/Bootstrap/UserBootstrapper.cs:65` | `WithoutTheEmail_OnlyWarns_ThenTwoConcurrentBootstrapsCreateOneUser` (corrida: se passar em alguma das 3, a classe volta à fixture antiga) |
| 8 | `UserRoleChangeTests` | a troca de papel sem o lock: sai o `LockAsync` de `Users/Management/UserRoleEndpoint.cs:90` | `AWriteWaitingOnTheLock_RereadsTheCallerAsAdmin(role)`: com o `pg_locks` filtrado pelo banco (D7), ninguém espera e o caso estoura a espera; sem o filtro, o lock de outra classe poderia satisfazê-lo |
| 9 | `UserDeactivationRoutesTests` | a desativação sem o lock: sai o `LockAsync` de `Users/Management/UserEndpoints.cs:145` | `ADeactivation_TakesTheLock_ThenRereadsTheCaller_ThenWrites` (e a corrida `TwoUsersDeactivatingEachOther_…`) |
| 10 | `IdentityTokenPruneConcurrencyTests` | a chave da limpeza trocada pela da rotação em `Identity/Storage/IdentityTokenPruner.cs:46` (o defeito que a própria classe documenta) | `WithThePruneLockHeld_TheCycleSkips_AndRemovesOnceItIsReleased` |
| 11 | `IdentityKeyRingConcurrencyTests` | sem o `pg_advisory_xact_lock` da carga do anel, `Identity/Keys/IdentityKeyRing.cs:130` | `TwoConcurrentChecks_AgainstAnEmptyTable_CreateOneKeyOfEachUsage` |

São 11 defeitos para 10 classes (a `KnowledgeDocumentCatalogTests` tem dois itens na D5 da #352). As rodadas filtram
a classe com o servidor compartilhado do jeito que a suíte o usa; o que se prova é a fixture nova, não a carga.

### D6. As `[MCP]`: quem fica onde, e a frente das Ferramentas

Conferido em 07/12/2026: nenhum PR aberto da #340–#349; #341 e #342 fechadas; #343 a #349 abertas. A única branch é
`feat/343-operacoes-de-ferramenta`, sem commit próprio, com a change `operacoes-de-ferramenta` **não commitada** no
worktree dela (outra sessão; não tocado aqui). Pelo `design.md` e `tasks.md` dela: uma migration nova
(`AddHttpToolOperations`), testes novos `HttpTools/HttpToolOperationTests.*` no molde da `HttpToolTestFixture`, e
linhas novas em `RoleMatrixTests` e `FederatedClientWithoutProviderTests`. Nenhum arquivo dela é desta fatia; a
`RoleMatrixTests` e a `FederatedClientWithoutProviderTests` mudam de servidor aqui só pela fixture (sem tocar o
arquivo), e a migration entra no template sozinha.

As 24 `[MCP]` do api com contêiner e as fixtures delas:

| Fixture | Classes `[MCP]` | O que a fatia faz com a fixture |
|---|---|---|
| `McpConnectionTestFixture` (Postgres próprio) | 14: `AgentMcpBindingToolValidation`, `McpAuthHeaderValidation`, `McpConnectionTestEndpoints`, `McpServerSavedCredentialRecheck`, `McpOAuthValidation`, `McpServerCustomHeaderConnection`, `McpServerOAuthConnection`, `McpServerOAuthEndpoints`, `McpServerResultMessage`, `McpServerToolsEndpoint`, `McpServerUrlChangeByRole`, `McpServerUrlChange`, `McpServerUrlFormat`, `McpConnectionTesterListTools` | nada |
| `McpDestinationFixture` e `McpRestrictedDestinationFixture` | 4: `McpServerDestination`, `McpServerRestrictedDestination`, `McpServerOAuthDestination`, `HttpToolTokenDestination` | nada |
| `HttpToolTestFixture` | 1: `HttpToolCatalog` | nada |
| `ApiFactoryFixture` | 3: `AgentMcpBindingEndpoints`, `McpServerEndpoints`, `HttpClientHeaderRedaction` | **muda**; as 3 passam a `OwnContainerApiFactoryFixture` |
| `MigrationPostgresCollection` | 2: `McpServerAuthHeaderNameMigration`, `McpServerOAuthMigration` | **não muda**; as 9 não `[MCP]` saem dela (D4) |

Nenhuma dessas fixtures deriva da `ApiFactoryFixture` (são `WebApplicationFactory<Program>` próprias), e nenhuma chama
o servidor compartilhado: **a fixture compartilhada não alcança nenhuma `[MCP]`**. O custo é tocar as 3 classes
`[MCP]` da `ApiFactoryFixture` numa linha cada (o tipo no `IClassFixture<…>` e no construtor primário), sem caso,
nome ou asserção mudando. É a escolha "manter na fixture antiga" da D10 da #352. A alternativa sem tocar nenhum
arquivo `[MCP]` seria o reuso ser opt-in, tocando as ~140 classes do outro lado, e foi recusada. Conferência: o
`podman events` do fechamento mostra os contêineres das `[MCP]` (D1), e um teste de apoio afirma que a
`OwnContainerApiFactoryFixture` não usa o servidor compartilhado (tarefa 2.6).

### D7. O guarda que lê o servidor e os cenários de outro banco

- **`UserRoleChangeTests.WaitForAnotherSessionOnTheLockAsync`** passa a contar só o próprio banco:
  `… AND NOT granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())`, como na POC.
  A consulta vai para um método estático da classe de apoio do api (`AdvisoryLockWaits`), para o teste de cenário
  exercitar a mesma linha.
- **Cenário "lock de outra classe não satisfaz o guarda"** (spec, requisito "Teste não altera nem lê o servidor fora
  do próprio banco"): no teste da fixture, uma sessão do banco A segura `pg_advisory_xact_lock(k)` e outra sessão do
  banco A espera por ele; a consulta do guarda, rodada no banco B, devolve 0, e no banco A devolve 1.
- **Cenário "a mesma chave em dois bancos não se bloqueia":** o banco A segura o lock da chave do anel
  (`IdentityKeyRotationPolicy.AdvisoryLockKey`); um `ApiFactoryFixture` com o banco B sobe e carrega o anel dentro de
  um prazo curto.
- A prova da convenção 15 do guarda filtrado é o defeito 8 da D5.

### D8. O seletor conhece o arquivo vinculado

- **Hoje** `tests/Shared/**` cai em "tudo" (não reconhecido), por decisão do dono registrada em
  `scripts/tests/selecao-esperada.md` para o `NginxRouting.cs`. O arquivo novo cairia lá também, e "mudar só esse
  arquivo seleciona cada suíte que o vincula, e nenhuma outra" não valeria.
- **Regra nova, só para o arquivo novo:** constante `SERVIDOR_PG_COMPARTILHADO = "tests/Shared/SharedPostgresServer.cs"`,
  no molde do `LEITOR_NGINX_DOTNET`. Na classificação, antes de "tudo", o caminho exato vira a regra `9-shared-vinculado`;
  no plano, `_exigir` o arquivo e `_dotnet_completo` de cada projeto de `_dono(projetos, …)`, que já lê os
  `<Compile Include … Link>` dos `.csproj`. Quando a F5 vincular no workers, ele entra sem mudar o script.
- **O `NginxRouting.cs` continua em "tudo".** Generalizar a regra para todo `tests/Shared/` mudaria uma decisão do
  dono; fica como pergunta (Open Questions).
- **Testes do seletor** (`scripts/tests/test_selecionar_testes.py`): só o arquivo novo seleciona `Buteco.Api.Tests`
  completo (mais os dois passos de todo plano) e não seleciona `Buteco.Inbox.Tests` nem `Buteco.Connectors.Tests`,
  que vinculam outro arquivo de `tests/Shared/`; com o arquivo ausente, o plano falha (`_exigir`). A linha vai para a
  `selecao-esperada.md`. A tabela de `docs/development.md` ("qualquer outro … `tests/Shared/` → tudo") ganha a exceção.

### D9. `max_connections`

- Uma rodada à parte, fora da série, com o amostrador (`leves-diag.sh` adaptado: acha o contêiner pelo rótulo
  `buteco.tests.shared-postgres`, não pelo `max_connections=1000`), conta a cada 3 s as conexões de cliente, as ativas
  e os bancos com conexão aberta.
- **Para essa rodada, o servidor sobe com 1000**, só para a medida não ser cortada pelo próprio limite (o valor vem
  de uma variável de ambiente lida pela classe de apoio do api, ausente em toda outra rodada). O valor final fica
  constante no código.
- **Pico ≤ 50 → padrão da imagem (100), sem `-c` nenhum.** Senão, o menor valor que deixe o pico em no máximo metade,
  escrito aqui com o pico e a folga ao lado. 1000 não fica.
- Estimativa, que a medida substitui: com o pool e o banco desfeitos por classe, ficam abertas só as classes em
  execução (6 vagas), cada uma com poucas conexões ociosas no pool e os hosts derivados no mesmo pool; a POC, sem
  desfazer nada, chegou a 263 em 145 bancos com no máximo 3 ativas.

### D10. Medição: série, nomes e classes de prazo

- **Série alternada:** b1, b2, b3 na proposta (baseline); no fechamento, pares (c1 b4), (b5 c2), (c3 b6), no mesmo
  worktree de baseline, com `max_connections` no valor final. Mínimo 3 de cada lado no fechamento; as b1–b3 entram na
  tabela como faixa da baseline do dia. Por rodada: duração, casos, contêineres por imagem, CPU mín. e mediana, threads
  do `.trx`, veredito assimétrico. Série cuja diferença o regime de CPU explica é registrada como inconclusiva.
- **Nomes:** lista de casos por nome e por classe do `.trx` da b2 (`354-baseline/nomes.txt`), comparada com a do
  fechamento; os pares "com item"/"sem item" do inventário presentes com os dois lados.
- **Classes de prazo** (as que afirmam tempo ou espera): `FederatedProviderHangingTests` (503 em ~10 s),
  `IdentityTokenPruneConcurrencyTests` (`< 30 s`), `KnowledgeDocumentCatalogTests.WriteWithBlockingPublication_…`,
  `RefreshRotationTests`, `ServiceTokenDelegatingHandlerTests` e `VendorModelsEndpointTests`: duração por caso da
  baseline e do fechamento lado a lado.
- **Comparação com a D4 da #352:** [M] −91,7 s (faixa −76 a −92) + [E] −10 a −15 s, com o desvio explicado.

### Árvore do que muda

```
tests/Shared/
  SharedPostgresServer.cs                              (novo: servidor, template, banco por pedido, desfazer)
apps/api/tests/Buteco.Api.Tests/
  Buteco.Api.Tests.csproj                              (<Compile Include …SharedPostgresServer.cs Link=…>)
  Support/
    ApiSharedPostgres.cs                               (novo: a instância do api, imagem e migração do AppDbContext)
    AdvisoryLockWaits.cs                               (novo: a consulta do pg_locks filtrada pelo banco)
    ApiFactoryFixture.cs                               (banco do template ou vazio; UsesOwnContainer)
    OwnContainerApiFactoryFixture.cs                   (novo: contêiner próprio, para as 3 [MCP])
    AgentDeactivationFixture.cs, AgentProviderRejectionFixture.cs,
    NoProvidersConfiguredFixture.cs, A2ATaskLifecycleFixture.cs   (banco do template no lugar do contêiner)
    SharedMigrationCollection.cs, SharedMigrationDatabases.cs     (novos: coleção de migration no servidor)
    QueryPlanPostgresFixture.cs                        (novo: contêiner próprio da QueryPlan)
    MigrationPostgresFixture.cs, MigrationPostgresCollection.cs   (só o comentário: ficam com as 2 [MCP])
  SharedPostgresServerTests.cs                         (novo: banco desfeito, vazio × template, dois bancos, os locks)
  AgentDescriptionAndSkillsMigrationTests.cs, AgentMcpServerAllowedToolsMigrationTests.cs,
  EmbeddingMetricsMigrationTests.cs, ExecutionMetricsMigrationTests.cs,
  Providers/LlmEnabledModelsMigrationTests.cs          (coleção nova no lugar do contêiner na classe)
  KnowledgeBaseContentMode…, KnowledgeDocumentEvents…, KnowledgeIndexingRequests…, RejectionMetrics…,
  Identity/ExtendIdentityKeyRetention…, Identity/IdentityIssuerMigration…, Users/UserRoleMigration…,
  Identity/IdentityTokenPruneConcurrencyTests.cs, Identity/IdentityKeyRingConcurrencyTests.cs   (nome da coleção)
  Identity/IdentityTokenPruneQueryPlanTests.cs         (fixture própria)
  Users/Management/UserRoleChangeTests.cs              (a espera pelo AdvisoryLockWaits)
  AgentMcpBindingEndpointsTests.cs, McpServerEndpointsTests.cs,
  HttpClientHeaderRedactionTests.cs                    ([MCP]: só o tipo da fixture)
scripts/
  selecionar-testes.py                                 (regra do arquivo vinculado)
  tests/test_selecionar_testes.py, tests/selecao-esperada.md
docs/inventario-testes.md, docs/development.md, 02-HISTORICO_E_STATUS.md
```

Nada vai para `libs/` (D13 da #352: `libs/` é de produção). Nenhum `ProjectReference` novo entre apps.

## Risks / Trade-offs

- **[Uma `[conc]` fica verde por acaso no servidor compartilhado]** → os 11 defeitos da D5, cada um sozinho em 3
  rodadas; verde com o defeito devolve a classe à fixture antiga.
- **[Classe de migration recebe o template e fica verde testando outro caminho]** → o template só sai do
  `CreateFromTemplateAsync`; a coleção de migration e o `MigratesOnInitialize = false` só chegam ao vazio; o teste da
  fixture afirma o vazio sem `__EFMigrationsHistory`; a lista das que recebem vazio é comparada com o inventário.
- **[Conexões penduradas estouram `max_connections`]** → pool e banco desfeitos por classe, com teste; pico medido; o
  valor final é o da medida.
- **[Host derivado ou processo à parte ainda conectado no `DROP`]** → `WITH (FORCE)` encerra as sessões do banco da
  classe, e só dele; os hosts derivados são descartados antes.
- **[`CREATE DATABASE … TEMPLATE` recusa template com sessão aberta]** → o template é migrado por conexão sem pool,
  e as cópias são serializadas.
- **[Contêiner do servidor sobra depois de um processo morto]** (Ryuk desligado) → rótulo próprio; a limpeza remove
  pelo rótulo da sessão, como hoje com `org.testcontainers.session-id`.
- **[Três arquivos `[MCP]` tocados]** → uma linha cada, só o tipo da fixture; o comportamento delas é o de hoje
  (contêiner próprio). Registrado na issue da frente se o dono quiser.
- **[Cache e CPU de um servidor só]** → a POC mediu a CPU do contêiner (mediana 19%, pico 55%); a rodada de
  diagnóstico repete a medida; as classes de prazo são comparadas por caso.
- **[A #343 é mesclada antes desta]** → rebase; a migration nova entra no template sozinha; testes novos no molde da
  `HttpToolTestFixture` ficam fora; se algum derivar da `ApiFactoryFixture`, a escolha da D6 é registrada na hora.

## Migration Plan

Só testes. O merge troca o padrão das fixtures; reverter é reverter o PR. A `POC` sai quando a fatia começar a
implementar (tarefa 0.6), já registrada no design da #352.

## Open Questions

- **Generalizar a regra do seletor para todo `tests/Shared/**`?** Mudaria o `NginxRouting.cs` de "tudo" para as três
  suítes que o vinculam. Esta change não muda, por ser decisão anterior do dono.
- **As 3 `[MCP]` da `ApiFactoryFixture` na subclasse de contêiner próprio (D6)** são o caminho recomendado; a outra
  saída da D10 da #352 é esperar a frente fechar antes de mesclar a F2.

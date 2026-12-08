## Context

F2 da #352 (`suites-dotnet-mais-leves`, arquivada em `openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/`),
issue #354. As decisões que esta change aplica estão lá: D4 (ganho), D5 (prova da convenção 15), D6 (condições do
reuso), D7 (escopo da F2), D10 (frente das Ferramentas), D13 (arquivo vinculado) e as seções 3 e 4 do `tasks.md`
(modelo e critérios de aceite da F2, copiados para o `tasks.md` desta change). A régua é a convenção 5 do `01` e o
inventário vivo é o `docs/inventario-testes.md`.

O que é diferente de 06/12/2026, quando a POC foi medida sobre `49d3d66`, está na seção "A POC contra a `main` de hoje".

### Merge da `main` em `a272713` (#344)

A `main` avançou de novo, para `a272713` (#344, PR #363), e entrou nesta branch por merge (não rebase), sem conflito.
O `02` ficou com a entrada da #344 como está na `main` e com os itens da F2 nos mesmos lugares. A #344 mudou o
`apps/api`:

- migration `AddAgentHttpToolOperations`, `AppDbContext.cs` +22 linhas e snapshot +38;
- o handler de substituição `ReplaceAgentHttpToolsCommandHandler`;
- uma classe `[MCP]` nova com contêiner, a `AgentHttpToolBindingTests`, na `ApiFactoryFixture` padrão, seguindo o aviso
  da F2 na #340;
- uma `[MCP]` nova sem contêiner, a `HttpToolFunctionNameCollisionsTests`;
- linhas novas em `RoleMatrixTests`, `FederatedClientWithoutProviderTests` e `AgentResponseWireFormatTests`.

Não mudou `Support/` nem `tests/Shared/`. Conferências contra `a272713`: D1 (recontada), D5 (referências de linha e a
`[conc]` nova), D6 (a regra das `[MCP]` novas e a frente #345–#349), D7 e a varredura (o `pg_stat_activity`). **Sem
baseline nova** (D10, regra revista).

### Merge da `main` em `bbd40f4` (#343)

Depois da proposta, a `main` avançou de `02077dc` para `bbd40f4` (#343, PR #362), e a `origin/main` entrou nesta
branch por merge (não rebase), sem conflito. O `02` ficou com a entrada da #343 como está na `main` e com os itens da
F2 nos mesmos lugares.

A #343 mudou o `apps/api`:

- migration `AddHttpToolOperations`, `AppDbContext.cs` +49 linhas e snapshot +71;
- linhas novas em `RoleMatrixTests` e `FederatedClientWithoutProviderTests`;
- três parciais novos da `HttpToolCatalogTests` `[MCP]`, e duas classes `[MCP]` sem contêiner.

Ela também mudou o `scripts/tests/selecao-esperada.md` (o "tudo" inclui o `Buteco.HttpToolContract.Tests`). Não criou
classe com contêiner e não mudou fixture de `Support/` nem `tests/Shared/` (D1).

**Consequências para a fatia:**

- as referências da D5 foram conferidas de novo;
- a frente das Ferramentas agora é #344–#349 (D6);
- o seletor parte da versão da `main` (tarefa 5.2);
- a baseline recomeça sobre `bbd40f4`. A de `02077dc` fica abaixo como histórico, e a regra para o resto da fatia está
  na D10.

### Baseline de `bbd40f4` (07/12/2026): histórico e orientação, fora da comparação

**Histórico e orientação.** Pela regra revista da D10, a comparação usa só a série alternada do fechamento, no mesmo
commit; esta baseline não entra nela. Ela dá ordem de grandeza e mostra a largura da faixa.

Mesmo regime da baseline de `02077dc`:

- o mesmo worktree, `.claude/worktrees/baseline-api-pg-compartilhado`, agora destacado em `bbd40f4` e com a árvore
  limpa;
- `354-baseline.sh` com `SAIDA` apontando para `~/.cache/buteco-agents/354-baseline-bbd40f4/`;
- `build-api` e três rodadas `api` pelo `suite-leves.sh`;
- compose parado, 6 threads, saída completa sem `grep`/`head` no cano.

A b2 e a b3 esperaram ~2 h pelo lock, que estava com a série de outra sessão (#344, `suite-344.sh`). O lock garante uma
suíte por vez, e o `podman events` de cada janela contou só os contêineres desta suíte.

| Rodada | Início | Duração | Casos | Contêineres (`podman events`) | CPU mín. / mediana | Threads (`.trx`) | Veredito |
|---|---|---|---|---|---|---|---|
| b1 | 21:21 | 638,4 s | 2528 + 1 ignorado | 189 Postgres + 2 RabbitMQ | 44 / 55 | 6 | APROVADA |
| b2 | 23:37 | 484,1 s | 2528 + 1 ignorado | 189 + 2 | 60 / 67 | 6 | APROVADA |
| b3 | 23:47 | 468,8 s | 2528 + 1 ignorado | 189 + 2 | 62 / 67 | 6 | APROVADA |

**Leitura, como dado:**

- **Três APROVADAS e comparáveis pela D10: 638,4 / 484,1 / 468,8 s.** A mediana é 484,1 s, e a faixa vai de 468,8 a
  638,4 s (170 s).
  - A b1 é a mais longa e a de CPU mais baixa (44 / 55).
  - Ela largou com load 7,2, logo abaixo do limite de 8 da largada, e terminou com load de 5 min em 15,6.
  - Pela regra pré-registrada ela conta, porque aprovou, rodou com 6 threads e só com os contêineres da suíte. A
    largura da faixa é registrada como dado, e a D10 decide com ela.
- **189 Postgres + 2 RabbitMQ**, iguais aos de `02077dc`: a #343 não acrescentou contêiner (D1).
- **Nomes:** 2529 casos em 260 classes, iguais nas três rodadas. A lista está em `354-baseline-bbd40f4/nomes.txt`,
  gerada da b1, a primeira aprovada, e os 32 casos de prazo estão em `354-baseline-bbd40f4/prazo.txt`.
  - **Contra `02077dc`:** +216 casos e nenhum a menos, todos de classes da #343:
    - `HttpToolOperationUnitTests` +86;
    - `HttpToolPathRulesTests` +82;
    - `HttpToolCatalogTests` +27;
    - `RoleMatrixTests` +21.
  - +2 classes: as duas U da #343.
- **As duas falhas registradas da baseline de `02077dc` não reapareceram**, nas três rodadas. Passaram:
  - `KnowledgeBaseIndexingSummaryTests.SummaryQuery_CostDoesNotGrowWithNumberOfBases`;
  - `TwoFactorRequiredRenewalTests.Renewal_WithTwoFactor_Renews`;
  - `TwoFactorRequiredRenewalTests.Renewal_WithoutTwoFactor_IsInvalidGrant_ThePanelEndsTheSession`.

  Isso não conclui causa; os itens em aberto no `02` continuam.

### Baseline histórica (07/12/2026, `02077dc`), fora da comparação

**Histórico.** Estas rodadas e o `354-baseline/nomes.txt` são de `02077dc` e deixaram de ser comparáveis com o merge da
#343 (D10, regra de recomeço). A baseline comparável é a de `bbd40f4`, na seção seguinte.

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

### Varredura do estado do servidor (`02077dc`, refeita em `a272713`)

`grep` em `apps/api`, `libs/` e `tests/` (código e testes) por roles, `ALTER SYSTEM`, `ALTER DATABASE`,
`CREATE EXTENSION`, `pg_locks`, `pg_stat_*`, `pg_terminate_backend`, `pg_cancel_backend`, `set_config`, `WithCommand`,
`max_connections`, `template1`, `CREATE/DROP DATABASE`, `Command Timeout`, `ClearPool`. No `apps/api`:

| Ocorrência | Vaza entre bancos? |
|---|---|
| `UserRoleChangeTests.cs:226`: `SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted` | **Sim**: conta o servidor inteiro. Filtrado pelo banco (D7) |
| `AgentHttpToolBindingTests.Concurrency.cs:40` (#344, refeita em `a272713`): `SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND pid <> pg_backend_pid()` | Não: já filtrada pelo próprio banco. Vai para o `LockWaits`, com o cenário de outro banco (D7) |
| `AppDbContext.cs:110` (`:103` em `02077dc`): `HasPostgresExtension("vector")` | Não: vai no template, por banco |
| `MigrationPostgresFixture.cs:50`: `CREATE DATABASE` sem `TEMPLATE` | Não: parte do `template1`, como deve (D4) |
| `RejectionMetricsWriterTests.cs:83`: `Command Timeout=1` para `127.0.0.1:1` | Não: não usa servidor nenhum |

O resto da tabela da #352 (locks consultivos por banco, `xmin`, collation) continua valendo. A varredura se repete no
fechamento (tarefa 7.2), com a saída guardada.

## Goals / Non-Goals

**Goals:**

- Toda classe do `apps/api` com contêiner, salvo as `[MCP]` e a `IdentityTokenPruneQueryPlanTests`, num servidor
  Postgres por processo, com banco próprio por classe (template ou vazio), nunca dividido.
- O arquivo do servidor em `tests/Shared/`, sem tipo de app, pronto para a F5 e a F3 vincularem sem alteração.
- Os quatro critérios da seção 4 da #352 cumpridos e registrados; as 11 `[conc]` do api provadas contra o defeito.
- A série alternada de fechamento comparada com a D4 da #352.

**Non-Goals:**

- Classes `[MCP]` (D6), workers (F5), inbox e `tests/` (F3), extração das D (F4, inclusive a `AgentCardEndpointTests`
  sair da `A2ATaskLifecycleFixture`).
- Mudar o número de threads (#302) ou qualquer arquivo de produção.
- Compartilhar o RabbitMQ da `A2ATaskLifecycleFixture` (exigiria `VirtualHost`, D9 da #352).

## Decisions

### D1. Escopo por classe, a partir do inventário

O inventário conta 186 classes com contêiner no api em `a272713` (80 na tabela raiz, 106 em Identity/Users). Delas:

| Destino | Classes | Quantas |
|---|---|---|
| **Banco do template**, servidor compartilhado | todas as que usam `ApiFactoryFixture` ou derivada (`LocalUsers`, `UserBootstrap`, `FederatedLogin` e derivadas, `ExternalApplications`, `ModelCuration`, as `Fixture` aninhadas, a `ApiHostCompositionCollection`), mais `AgentDeactivationFixture` (2), `AgentProviderRejectionFixture` (1), `NoProvidersConfiguredFixture` (1) e o Postgres da `A2ATaskLifecycleFixture` (2), salvo as linhas abaixo. Inclui a `AgentHttpToolBindingTests`, `[MCP]` nova da #344 (D6) | **145** |
| **Banco vazio**, servidor compartilhado | as `[vazio]` não `[MCP]`: `IdentityKeyRingGateTests` e `AgentBeforeCurationMigrationTests` (`MigratesOnInitialize = false`); `AgentDescriptionAndSkills`, `AgentMcpServerAllowedTools`, `EmbeddingMetrics`, `ExecutionMetrics`, `LlmEnabledModels` (`*MigrationTests` com `IAsyncLifetime` na classe); `KnowledgeBaseContentMode`, `KnowledgeDocumentEvents`, `KnowledgeIndexingRequests`, `RejectionMetrics`, `ExtendIdentityKeyRetention`, `IdentityIssuer`, `UserRole` (`*MigrationTests` da coleção), `IdentityTokenPruneConcurrencyTests` e `IdentityKeyRingConcurrencyTests` | **16** |
| **Contêiner próprio, banco vazio** (D4) | `IdentityTokenPruneQueryPlanTests` | **1** |
| **Fica como está** (`[MCP]` anteriores ao aviso da #340, D6) | 3 na `ApiFactoryFixture` (passam à `OwnContainerApiFactoryFixture`), 2 na `MigrationPostgresCollection`, 14 na `McpConnectionTestFixture`, 4 na `McpDestinationFixture` e derivada, 1 na `HttpToolTestFixture` | **24** |

As 17 `[vazio]` do api fora as `[MCP]` batem com a lista do inventário (19, menos `McpServerAuthHeaderName` e
`McpServerOAuth`). A lista das que recebem banco vazio é comparada com a do inventário no fechamento (tarefa 7.4).

**Conferência contra `bbd40f4`** (depois do merge da #343). As contagens não mudam: **185** classes com contêiner,
**144 / 16 / 1 / 24**.

- **Arquivos de teste com fixture:** os arquivos de `apps/api/tests` com `IClassFixture<`, `ICollectionFixture<` ou
  `[Collection(` são os mesmos 167 em `02077dc` e em `bbd40f4`, sem nenhum a mais ou a menos.
- **O que a #343 acrescentou:**
  - três parciais da `HttpToolCatalogTests`, que não declaram fixture: a classe continua uma só, na
    `HttpToolTestFixture`, entre as 24 `[MCP]`;
  - duas classes sem contêiner (`HttpToolOperationUnitTests` e `HttpToolPathRulesTests`, U no inventário).
- **O que a #343 não tocou:** nenhum `PostgreSqlBuilder`/`ContainerBuilder` novo, nenhuma mudança em `Support/` ou
  `tests/Shared/`. Nas classes `RoleMatrixTests` e `FederatedClientWithoutProviderTests` entraram só linhas de rota.
- **O inventário da `main`:** a seção "Conferência da #343" diz o mesmo, e os totais de lá ficam em 79 com contêiner e
  24 `[MCP]` com contêiner.

**Conferência contra `a272713`** (depois do merge da #344): **186** classes com contêiner, **145 / 16 / 1 / 24**.

- **Arquivos de teste com fixture:** 168, contra 167 em `bbd40f4`. O único novo é
  `AgentHttpToolBindings/AgentHttpToolBindingTests.cs`, com `IClassFixture<ApiFactoryFixture>`. Os quatro parciais
  dela não declaram fixture.
- **A `AgentHttpToolBindingTests` vai para o banco do template** (+1 nos 145), pela regra das `[MCP]` novas (D6). As
  24 `[MCP]` que ficam como estão são as anteriores ao aviso.
- **A #344 não tocou** em nenhum `PostgreSqlBuilder`/`ContainerBuilder` novo, nem em `Support/` ou `tests/Shared/`.
- **A `HttpToolFunctionNameCollisionsTests` é U**, sem contêiner.
- **`[conc]`:** 11 classes, as 10 de antes mais a `AgentHttpToolBindingTests` (D5).
- **O inventário da `main`** (seção "Conferência da #344") diz o mesmo: 80 com contêiner, 25 `[MCP]` com contêiner.
  Uma delas, a nova, segue o padrão.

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
  conexão sem pool ao banco `postgres`. O `ClearPool` só alcança o pool global do Npgsql (o das conexões que o próprio
  teste abre); as conexões do pool que o EF monta com o `UseVector()` sobrevivem ao descarte do host, e quem as encerra
  é o `FORCE` (D9, sonda de pool).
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

### D5. As 11 `[conc]` do api: o defeito de cada uma

**O pedido citava "as 18 `[conc]` do api"; 18 é o total do inventário** (api 10, workers 4, inbox 4, D5 da #352).
Eram 10 no api; com a `AgentHttpToolBindingTests` da #344 (D6) são **11**, e todas mudam de fixture nesta fatia. Protocolo (convenção 15, D5 da #352):

1. **Cada defeito sozinho**, com a fixture nova, como mudança mínima no código de produção, listada no log.
2. **A classe filtrada em 3 rodadas válidas, e o caso nomeado reprova em todas (3/3).**
3. **Revertido** pela cópia com `sha256` conferido, **3 rodadas válidas verdes**.

**Validade das rodadas filtradas (revisão do dono).** Aqui a regra é mais estrita que a assimétrica da suíte: **toda
rodada filtrada, verde ou reprovada, só conta com `CPU_Speed_Limit` 100 do início ao fim**. Rodada com queda é
descartada e repetida até haver 3 válidas. As descartadas ficam registradas no log do guarda, com a CPU mínima de cada
uma.

**Discriminação, quando o defeito não reprova 3/3 com a fixture nova (revisão do dono).** As mesmas 3 rodadas, com o
mesmo defeito, rodam com a **fixture antiga**: no worktree da baseline (`02077dc`), com o defeito aplicado lá pela
mesma mudança mínima e revertido pela cópia com `sha256`. A fixture antiga é o contêiner próprio de hoje.

- **Lá reprova 3/3:** a fixture nova enfraqueceu o guarda. A classe volta à fixture antiga
  (`OwnContainerApiFactoryFixture` para as da `ApiFactoryFixture`, `MigrationPostgresCollection` para as de
  migration), e o caso vai para "O que o apply mudou".
- **Lá também falha só às vezes:** é guarda fraco que já existia, não efeito da fatia. Fica registrado em "O que o
  apply mudou" e como item em aberto no `02`, e a classe **não** volta por isso.

| # | Classe | Defeito (produção) | Caso que tem de reprovar |
|---|---|---|---|
| 1 | `KnowledgeBaseCatalogTests` | índice da pasta deixa de ser único: `unique: true` → `false` em `Migrations/20261003045343_AddKnowledgeBaseSync.cs:135` (chega ao template, que é migrado no processo; o snapshot não muda e não há mudança pendente de modelo) | `FolderIndex_ConcurrentInsertsOfTheSameFolder_ExactlyOneWins` |
| 2 | `KnowledgeDocumentCatalogTests` | a varredura sem lock: some o `FOR UPDATE SKIP LOCKED` da consulta sem ids, `KnowledgeIndexingRequestDispatcher.cs:159` | `TwoConcurrentSweeps_PublishEachRequestExactlyOnce` (e o determinístico `DispatchQueries_AreEmittedWithForUpdateSkipLocked`) |
| 3 | `KnowledgeDocumentCatalogTests` | sem token de concorrência: `.IsConcurrencyToken()` sai de `AppDbContext.cs:452` **e** do snapshot (`AppDbContextModelSnapshot.cs:865`), juntos, para não haver mudança pendente de modelo; o token não gera operação de schema | `DocumentUpdateAndDelete_CarryTheReadRevisionInTheWhereClause` |
| 4 | `UserEditTests` | o 23505 do e-mail não vira 409: sai o `catch` de `Users/Management/UserEndpoints.cs:116` | `AWriteBetweenTheCheckAndTheUpdate_Is409_NotA500` |
| 5 | `InvitationCreateTests` | idem no convite: sai o `catch` de `Users/AccessLinks/InvitationEndpoints.cs:113` | `AnInsertBetweenTheCheckAndTheWrite_Is409_NotA500` |
| 6 | `FederatedInvitationConcurrencyTests` | o 23505 do vínculo confirma o consumo: `RollbackAsync` → `CommitAsync` no `catch` de `Identity/Federated/FederatedInvitationEndpoints.cs:162-168` | `TheLinkThatFails_UndoesTheConsumption` |
| 7 | `UserBootstrapWithoutEmailTests` | sem o `pg_advisory_xact_lock` do bootstrap, `Users/Bootstrap/UserBootstrapper.cs:65` | `WithoutTheEmail_OnlyWarns_ThenTwoConcurrentBootstrapsCreateOneUser` (corrida: se não reprovar 3/3, vale a discriminação acima) |
| 8 | `UserRoleChangeTests` | a troca de papel sem o lock: sai o `LockAsync` de `Users/Management/UserRoleEndpoint.cs:90` | `AWriteWaitingOnTheLock_RereadsTheCallerAsAdmin(role)`: com o `pg_locks` filtrado pelo banco (D7), ninguém espera e o caso estoura a espera; sem o filtro, o lock de outra classe poderia satisfazê-lo |
| 9 | `UserDeactivationRoutesTests` | a desativação sem o lock: sai o `LockAsync` de `Users/Management/UserEndpoints.cs:145` | `ADeactivation_TakesTheLock_ThenRereadsTheCaller_ThenWrites` (e a corrida `TwoUsersDeactivatingEachOther_…`) |
| 10 | `IdentityTokenPruneConcurrencyTests` | a chave da limpeza trocada pela da rotação em `Identity/Storage/IdentityTokenPruner.cs:46` (o defeito que a própria classe documenta) | `WithThePruneLockHeld_TheCycleSkips_AndRemovesOnceItIsReleased` |
| 11 | `IdentityKeyRingConcurrencyTests` | sem o `pg_advisory_xact_lock` da carga do anel, `Identity/Keys/IdentityKeyRing.cs:130` | `TwoConcurrentChecks_AgainstAnEmptyTable_CreateOneKeyOfEachUsage` |
| 12 | `AgentHttpToolBindingTests` (corrida) | o `PUT` sem o bloqueio de linha do agente: sai o `FOR UPDATE` da leitura do agente em `AgentHttpToolBindings/Commands/ReplaceAgentHttpTools/ReplaceAgentHttpToolsCommandHandler.cs:45` (o `SELECT * FROM agents … FOR UPDATE` vira `SELECT * FROM agents …`) | `Race3_TwoPutsOnTheSameAgent_TheLastWins_WithoutCollision` |
| 13 | `AgentHttpToolBindingTests` (colisão) | o índice `(AgentId, FunctionName)` deixa de ser único: `unique: true` → `false` em `Migrations/20261208003249_AddAgentHttpToolOperations.cs:43` (chega ao template; o snapshot não muda e não há mudança pendente de modelo, como no defeito 1) | `TheIndexRejectsACollisionWrittenStraightIntoTheDatabase` (e, pela mesma causa, `Put_SameFunctionInTwoTools_Is400_NamingFunctionAndTools_AndKeepsThePreviousSet`) |
| 14 | `AgentHttpToolBindingTests` (corridas 2 e 4) | as operações lidas sem bloqueio: sai o `FOR SHARE` de `AgentHttpToolBindings/Commands/ReplaceAgentHttpTools/ReplaceAgentHttpToolsCommandHandler.cs:56` | `Race2_PutDuringARename_CopiesTheNewName` **e** `Race4_OperationDeletedDuringThePut_Is400_NotA500` (as duas; o porquê está abaixo da tabela) |

**Por que o defeito 12 reprova sempre, e não "com alta probabilidade".** O caso segura numa conexão própria o
`FOR UPDATE` do agente e um vínculo `corrida3_z` ainda sem commit. Depois espera o `PUT` aparecer bloqueado em
`pg_stat_activity`, filtrado pelo próprio banco, e só então faz o commit.

- **Com o bloqueio:** o `PUT` espera no agente. Quando é solto, apaga o vínculo já com commit e grava só o da outra
  Ferramenta, e o caso passa.
- **Sem o bloqueio:** o `PUT` não espera no agente. O `INSERT` da cópia `corrida3_z` espera a linha sem commit no
  índice único, e o commit do teste a transforma em violação. O resultado é `400` de colisão no lugar do `200`.

**Defeito 14 (revisão do dono): o `FOR SHARE` das operações vira leitura sem bloqueio.** Em
`ReplaceAgentHttpToolsCommandHandler.cs:56`, o `SELECT * FROM http_tool_operations WHERE "Id" = ANY(…) FOR SHARE` passa
a `SELECT * FROM http_tool_operations WHERE "Id" = ANY(…)`. Ele é o único guarda da corrida 2 e da corrida 4, e **as
duas têm de reprovar, sempre**. Nas duas, o teste segura a operação numa transação sua e só a solta depois de ver o
`PUT` esperando em `pg_stat_activity`.

- **`Race2_PutDuringARename_CopiesTheNewName`.** O teste segura a operação `x` em `FOR UPDATE`.
  - **Com o `FOR SHARE`:** o `PUT` espera nessa leitura, relê `x` depois do commit do renomeio e copia `corrida2_w`.
  - **Sem o bloqueio:** a leitura não espera e devolve o nome antigo, `corrida2_x`.
    - Quem espera é o `INSERT` do vínculo: a checagem da FK pede `FOR KEY SHARE` em `x`, que conflita com o
      `FOR UPDATE` do teste.
    - O `UPDATE` da cópia que o teste faz não vê a linha do `PUT`, ainda sem commit, e atualiza zero linhas.
    - Depois do commit, a FK passa, porque a chave de `x` não mudou, e o `PUT` grava `corrida2_x`.
  - **Onde reprova:** o `PUT` volta `200` e o nome da operação é `corrida2_w`; quem reprova é o
    `AssertCopiesInSyncAsync`, com a cópia `corrida2_x` contra a operação `corrida2_w`.
  - Se a FK não esperasse, o `PUT` terminaria antes de ser visto bloqueado, e o `Assert.False(pending.IsCompleted, …)`
    reprovaria do mesmo jeito.
- **`Race4_OperationDeletedDuringThePut_Is400_NotA500`.** O teste apaga a operação `deleted` sem commit.
  - **Com o `FOR SHARE`:** o `PUT` espera nessa leitura. Depois do commit, a linha não volta, e o resultado é o `400` de
    id inexistente.
  - **Sem o bloqueio:** a leitura ainda vê a linha, porque o `DELETE` está sem commit, e a conferência de existência
    passa.
    - O `INSERT` do vínculo espera na FK. No commit do `DELETE`, a FK falha com `23503`.
    - O `catch` do handler só traduz a violação do índice único (`HttpToolFunctionNameCollisions.IsViolation`), então o
      erro sobe como `500`.
  - **Onde reprova:** o `ErrorsAsync(…, "operationIds")` do caso, porque a resposta não é o `400` com o campo.

O protocolo é o dos outros: o defeito sozinho, a classe filtrada em ≥3 rodadas válidas com CPU 100 do início ao fim, as
duas reprovando 3/3, a discriminação na baseline se não reprovarem 3/3, e a reversão pela cópia com `sha256`.

**Referências conferidas contra `a272713`** (depois do merge da #344). De novo, só o item 3 moveu: a `ContentRevision`
da `KnowledgeDocument` está em `AppDbContext.cs:452` (era `:381` em `02077dc` e `:430` em `bbd40f4`) e, no snapshot, em
`:865`, dentro da entidade `KnowledgeDocument` que começa em `:850` (era `:780` e depois `:842`). Os outros 10 itens
estão nas mesmas linhas, conferidas uma a uma (o 6 continua em `:162-168`). Os itens 12 e 13 foram lidos em
`a272713`.

São 14 defeitos para 11 classes: a `KnowledgeDocumentCatalogTests` tem dois itens (D5 da #352), e a `AgentHttpToolBindingTests` tem três (os dois bloqueios do handler e o índice). As rodadas filtram
a classe com o servidor compartilhado do jeito que a suíte o usa; o que se prova é a fixture nova, não a carga.

### D6. As `[MCP]`: quem fica onde, e a frente das Ferramentas

**A regra (revisão do dono, depois do merge da #344):**

- **As `[MCP]` que já existiam antes do aviso da #340 ficam na fixture de hoje.** São as 24 da tabela abaixo; as 3 da
  `ApiFactoryFixture` vão para a `OwnContainerApiFactoryFixture`, que mantém o contêiner próprio.
- **As `[MCP]` novas, escritas depois sob a convenção 5 e o aviso da #340, seguem o padrão, como qualquer classe
  nova.** Hoje é uma, a `AgentHttpToolBindingTests` (#344): ela usa a `ApiFactoryFixture` padrão e vai para o banco do
  template no servidor compartilhado (D1).
  - Ela é `[conc]` e entra na D5 com dois defeitos.
  - A espera dela em `pg_stat_activity` entra na D7 e na varredura.

**A #343 e a #344 estão mescladas** (PRs #362 e #363, `a272713`, nesta branch pelo merge). A frente agora é
**#345–#349**. O que as duas trouxeram, esta fatia absorve sem tocar o arquivo:

- as migrations `AddHttpToolOperations` e `AddAgentHttpToolOperations` entram no template sozinhas;
- `RoleMatrixTests`, `FederatedClientWithoutProviderTests` e `AgentResponseWireFormatTests` mudam de servidor só pela
  fixture, ou não têm contêiner;
- os parciais novos da `HttpToolCatalogTests` ficam na `HttpToolTestFixture`.

A exceção é a `AgentHttpToolBindingTests`, que tem uma linha tocada pela D7.

As 24 `[MCP]` do api com contêiner anteriores ao aviso, e as fixtures delas:

| Fixture | Classes `[MCP]` | O que a fatia faz com a fixture |
|---|---|---|
| `McpConnectionTestFixture` (Postgres próprio) | 14: `AgentMcpBindingToolValidation`, `McpAuthHeaderValidation`, `McpConnectionTestEndpoints`, `McpServerSavedCredentialRecheck`, `McpOAuthValidation`, `McpServerCustomHeaderConnection`, `McpServerOAuthConnection`, `McpServerOAuthEndpoints`, `McpServerResultMessage`, `McpServerToolsEndpoint`, `McpServerUrlChangeByRole`, `McpServerUrlChange`, `McpServerUrlFormat`, `McpConnectionTesterListTools` | nada |
| `McpDestinationFixture` e `McpRestrictedDestinationFixture` | 4: `McpServerDestination`, `McpServerRestrictedDestination`, `McpServerOAuthDestination`, `HttpToolTokenDestination` | nada |
| `HttpToolTestFixture` | 1: `HttpToolCatalog` | nada |
| `ApiFactoryFixture` | 3: `AgentMcpBindingEndpoints`, `McpServerEndpoints`, `HttpClientHeaderRedaction` | **muda**; as 3 passam a `OwnContainerApiFactoryFixture` |
| `MigrationPostgresCollection` | 2: `McpServerAuthHeaderNameMigration`, `McpServerOAuthMigration` | **não muda**; as 9 não `[MCP]` saem dela (D4) |

**Decisão do dono (revisão da proposta):** as 3 da `ApiFactoryFixture` vão para a `OwnContainerApiFactoryFixture`, uma
linha cada.

- **Branches da frente (#345–#349), conferidas de novo em 08/12/2026, depois do merge de `a272713`:**
  - **remotas:** nenhuma da #345–#349 (`git fetch --prune`). Só resta a `origin/feat/344-vinculo-agente-operacao`, já
    mesclada;
  - **locais:** nenhuma da #345–#349. Só resta a `feat/344-vinculo-agente-operacao`, mesclada;
  - **trabalho não commitado:** nenhum nos worktrees fora desta fatia (checkout principal, `vinculo-agente-operacao`,
    `baseline-344`, `buteco-agentes-estudo-testes`).

  **Nenhuma altera `AgentMcpBindingEndpointsTests`, `McpServerEndpointsTests`, `HttpClientHeaderRedactionTests` (as 3
  da `OwnContainerApiFactoryFixture`) nem a `AgentHttpToolBindingTests`.** A conferência se repete imediatamente antes
  do apply (tarefa 0.7).

  Se uma branch da frente for mesclada antes do fechamento: merge, e reconferência de D1, D5 e D6, sem baseline nova.
  Se for mesclada durante o fechamento, a série do fechamento recomeça (D10).
- **Aviso no épico:** comentário na #340, publicado em 07/12/2026 ([#340, comentário](https://github.com/aldovrando-oliveira/buteco-agentes/issues/340#issuecomment-7472381123)). A partir
  da F2, classe nova com `ApiFactoryFixture` vai para o servidor compartilhado, que é o padrão da convenção 5; quem
  precisar de contêiner próprio usa a `OwnContainerApiFactoryFixture`.

Nenhuma das fixtures das 24 deriva da `ApiFactoryFixture` (são `WebApplicationFactory<Program>` próprias), e nenhuma chama
o servidor compartilhado: **a fixture compartilhada não alcança nenhuma das 24 `[MCP]` anteriores ao aviso**; a única `[MCP]` que ela alcança é a nova, por decisão. O custo é tocar as 3 classes
`[MCP]` da `ApiFactoryFixture` numa linha cada (o tipo no `IClassFixture<…>` e no construtor primário), sem caso,
nome ou asserção mudando. É a escolha "manter na fixture antiga" da D10 da #352. A alternativa sem tocar nenhum
arquivo `[MCP]` seria o reuso ser opt-in, tocando as ~140 classes do outro lado, e foi recusada. Conferência: o
`podman events` do fechamento mostra os contêineres das `[MCP]` (D1), e um teste de apoio afirma que a
`OwnContainerApiFactoryFixture` não usa o servidor compartilhado (tarefa 2.6).

### D7. O guarda que lê o servidor e os cenários de outro banco

- **`UserRoleChangeTests.WaitForAnotherSessionOnTheLockAsync`** passa a contar só o próprio banco:
  `… AND NOT granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())`, como na POC.
  A consulta vai para um método estático da classe de apoio do api (`LockWaits.AdvisoryWaitersAsync`), para o teste de cenário
  exercitar a mesma linha.
- **Cenário "lock de outra classe não satisfaz o guarda"** (spec, requisito "Teste não altera nem lê o servidor fora
  do próprio banco"): no teste da fixture, uma sessão do banco A segura `pg_advisory_xact_lock(k)` e outra sessão do
  banco A espera por ele; a consulta do guarda, rodada no banco B, devolve 0, e no banco A devolve 1.
- **Cenário "a mesma chave em dois bancos não se bloqueia":** o banco A segura o lock da chave do anel
  (`IdentityKeyRotationPolicy.AdvisoryLockKey`); um `ApiFactoryFixture` com o banco B sobe e carrega o anel dentro de
  um prazo curto.
- A prova da convenção 15 do guarda filtrado é o defeito 8 da D5.
- **A espera da `AgentHttpToolBindingTests` em `pg_stat_activity`** (`AgentHttpToolBindingTests.Concurrency.cs:40`,
  `WaitUntilSomeoneIsBlockedAsync`): `SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND
  wait_event_type = 'Lock' AND pid <> pg_backend_pid()`.
  - Ela já vem filtrada pelo próprio banco, da #344.
  - **A mudança é de lugar, não de texto:** a consulta vai para a mesma classe de apoio do `pg_locks`, para o cenário
    exercitar a mesma linha que o guarda usa.
  - A classe de apoio passa a se chamar `Support/LockWaits.cs`, com `AdvisoryWaitersAsync` (o `pg_locks`) e
    `BlockedBackendsAsync` (o `pg_stat_activity`).
  - A `AgentHttpToolBindingTests` muda numa linha, a chamada. Nenhum caso, nome ou asserção muda, como em qualquer
    classe nova (D6).
- **Cenário "espera de outra classe em outro banco não satisfaz a espera"**, igual ao do `pg_locks`, na
  `SharedPostgresServerTests`:
  - no banco A, uma sessão segura `FOR UPDATE` numa linha e outra sessão do banco A fica esperando por ela;
  - o `BlockedBackendsAsync` rodado no banco B devolve 0, e no banco A devolve 1.
- A prova da convenção 15 dessa espera é o defeito 12 da D5. A espera é o que torna a corrida 3 determinística: sem o
  filtro, o bloqueio de outra classe em outro banco soltaria o commit antes de o `PUT` chegar ao bloqueio.

### D8. O seletor conhece o arquivo vinculado

- **Hoje** `tests/Shared/**` cai em "tudo" (não reconhecido), por decisão do dono registrada em
  `scripts/tests/selecao-esperada.md` para o `NginxRouting.cs`. O arquivo novo cairia lá também, e "mudar só esse
  arquivo seleciona cada suíte que o vincula, e nenhuma outra" não valeria.
- **Regra nova, só para o arquivo novo:** constante `SERVIDOR_PG_COMPARTILHADO = "tests/Shared/SharedPostgresServer.cs"`,
  no molde do `LEITOR_NGINX_DOTNET`. Na classificação, antes de "tudo", o caminho exato vira a regra `9-shared-vinculado`;
  no plano, `_exigir` o arquivo e `_dotnet_completo` de cada projeto de `_dono(projetos, …)`, que já lê os
  `<Compile Include … Link>` dos `.csproj`. Quando a F5 vincular no workers, ele entra sem mudar o script.
- **O `NginxRouting.cs` continua em "tudo"** (decisão do dono na revisão desta proposta). Generalizar para todo
  `tests/Shared/` fica para quando houver gatilho, registrado no item em aberto do `02` sobre os limites da seleção:
  o mecanismo (`_dono` lendo os `Link`) passa a existir para isso.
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

**Medida (08/12/2026, tarefa 6.1; saída em `~/.cache/buteco-agents/api-postgres-compartilhado/diag/`).**
`354-diag.sh`, servidor a 1000, amostra a cada 3 s, 93 amostras, suíte aprovada, com 2587 casos verdes e 1
ignorado.

| Medida | Pico | p95 | Mediana |
|---|---|---|---|
| Conexões de cliente | **9** | 8 | 5 |
| Ativas | 4 | 2 | 1 |
| Bancos com conexão aberta | 6 | 6 | 4 |
| Bancos `t_`/`e_` existentes | 63 | 47 | 5 |
| CPU do contêiner | 43,6 % | 39,9 % | 30,6 % |

**Valor final: o padrão da imagem (100), sem `-c` nenhum** (`ApiSharedPostgres.MaxConnections = null`). O pico de 9
cabe em 50, e a folga é de 91 conexões.

Os 63 bancos existentes no pico são os da coleção de migration, apagados no fim dela. Depois da correção abaixo, eles
não têm conexão aberta.

**A primeira medida não valeu, e a correção mudou a fixture.**

- **O que reprovou:** a primeira rodada completa da tarefa 2.7, a 100, reprovou 15 casos das classes de migration com
  `53300: too many clients already` (`suite-2.7-r1-53300/`).
- **O que o primeiro diagnóstico mostrou** (`diag-1-com-pool/`), a 1000: pico de 72 conexões em 59 bancos, um banco
  novo a cada ~4 s no fim da coleção de migration, cada um com uma conexão ociosa.
- **A causa:** cada teste das classes de migration com `IAsyncLifetime` pede um banco, que só é apagado no fim da
  coleção, e o pool dele guarda a conexão até lá. O `NpgsqlConnection.ClearPool` não alcança essa conexão, porque, com
  o `UseVector()`, o EF monta um `NpgsqlDataSource` próprio, com pool separado do global.
- **A correção:** a `SharedMigrationDatabases` entrega a connection string **sem pool** (`Pooling=false`). Nenhum
  caso mudou, e o banco de cada classe da `ApiFactoryFixture` continua com pool.
- **O efeito sobre o descarte:** o `DROP DATABASE … WITH (FORCE)` do `SharedDatabase` encerra as sessões que o
  `ClearPool` não alcança. O teste `ADisposedDatabase_NoLongerExists_AndNoSessionPointsToIt` prova o estado final.
- **Sonda de pool** (08/12/2026, `api-postgres-compartilhado/sonda-pool/`, 2 rodadas, sonda temporária apagada depois):
  uma `ApiFactoryFixture` abre 4 consultas concorrentes pelo `AppDbContext` do host e conta as sessões do banco dela.

  | Momento | Sessões no banco (r1, r2) |
  |---|---|
  | Host vivo | 5, 5 |
  | Depois do descarte do host | 5, 5 |
  | Depois do `NpgsqlConnection.ClearPool` | 5, 5 |
  | Depois do `DROP … WITH (FORCE)` | 0, 0 |

  - **O que isso diz:** nem o descarte do host nem o `ClearPool` fecham as conexões do pool do EF. O
    `NpgsqlDataSource` que o `UseVector()` monta mora no provedor de serviços interno do EF, que é do processo e não
    do host.
  - **Quem fecha:** o `FORCE` encerra as sessões, e o banco tem nome único, então o pool nunca reusa a conexão morta.
  - **O cenário "Host descartado e banco apagado com FORCE no fim da classe" (antes "Banco e pool desfeitos no fim
    da classe")** passa a dizer isso: delta MODIFIED do requisito "Reuso de
    servidor com banco próprio por classe".

### D10. Medição: série, nomes e classes de prazo

- **Série alternada, só no fechamento:** pares (c1 b1), (b2 c2), (c3 b3), com a change e a baseline no **mesmo
  commit** da `main`. O worktree de baseline fica destacado nesse commit e limpo, e o `max_connections` está no valor
  final. Mínimo 3 de cada lado.
  - As baselines de `02077dc` (`354-baseline/`) e de `bbd40f4` (`354-baseline-bbd40f4/`) são histórico e orientação,
    fora da comparação. Por rodada: duração, casos, contêineres por imagem, CPU mín. e mediana, threads
  do `.trx`, veredito assimétrico. Série cuja diferença o regime de CPU explica é registrada como inconclusiva.
- **Nomes:** lista de casos por nome e por classe do `.trx` da primeira rodada aprovada do lado da baseline da série
  do fechamento, comparada com a do lado da change; os pares "com item"/"sem item" do inventário presentes com os dois lados.
- **Classes de prazo** (as que afirmam tempo ou espera): `FederatedProviderHangingTests` (503 em ~10 s),
  `IdentityTokenPruneConcurrencyTests` (`< 30 s`), `KnowledgeDocumentCatalogTests.WriteWithBlockingPublication_…`,
  `RefreshRotationTests`, `ServiceTokenDelegatingHandlerTests` e `VendorModelsEndpointTests`: duração por caso da
  baseline e do fechamento lado a lado.
- **Comparação com a D4 da #352:** [M] −91,7 s (faixa −76 a −92) + [E] −10 a −15 s, com o desvio explicado. A
  comparação informa, mas **não decide** se há ganho. Quem decide é a regra abaixo.

**Regra de decisão, pré-registrada antes do fechamento (revisão do dono, revista depois do merge da #344).** Vale só
para a série alternada do fechamento, com os dois lados no mesmo commit.

1. **Rodada comparável:** APROVADA pela `suite-leves.sh`, com threads 6 no `.trx`, e com o `podman events` da janela
   contando só os contêineres da própria suíte. Do lado da baseline, o número da primeira rodada dela na série (189 Postgres
   + 2 RabbitMQ em `02077dc` e em `bbd40f4`; em `a272713` espera-se 190, com a `AgentHttpToolBindingTests`); do lado da change, o número da D1, conferido na primeira rodada e fixo depois. Rodada inconclusiva (reprovou com CPU
   abaixo de 100) não é comparável e se repete. Rodada com contêiner de fora na janela fica registrada, mas fora da
   faixa.
2. **Mínimo de 3 rodadas comparáveis por lado.** Se faltar, a série continua alternando até haver 3. A CPU de cada
   rodada vai na tabela; nenhuma rodada é descartada por CPU baixa se aprovou (regra assimétrica).
3. **Ganho afirmado só se as faixas não se sobrepõem:** a duração mais longa da change abaixo da mais curta da
   baseline.
4. **Número declarado:** a diferença entre as medianas das rodadas comparáveis (mediana da baseline − mediana da
   change), com as duas faixas ao lado. É esse número que vai para o `02` e para a comparação com a D4.
5. **Faixas que se sobrepõem:** a série é **inconclusiva** e o ganho não é afirmado. O `02` registra os números, sem
   ganho declarado. Não se acrescentam rodadas depois de ver o resultado para desfazer a sobreposição; o mínimo do
   item 2 é decidido antes.

**Histórico e orientação, fora da comparação:**

- `02077dc`: b1r 407,7 s e b2 491,9 s aprovadas; b1 e b3 inconclusivas; a b3r fora pelos 29 Postgres de outra sessão;
- `bbd40f4`: b1 638,4 s, b2 484,1 s e b3 468,8 s, mediana 484,1 s.

As duas mostram a largura da faixa do api (até 170 s entre rodadas aprovadas), e nenhuma entra na comparação.

**Mudança na `main` (revisão do dono, depois do merge da #344; substitui a regra de recomeço anterior):**

- **Antes do fechamento:** basta o merge da `origin/main` nesta branch (não rebase) e a reconferência de D1, D5 e D6.
  Não há baseline nova.
- **Durante o fechamento, mudança em `apps/api/`, `libs/`, `tests/` ou `scripts/`:** a série do fechamento recomeça
  sobre a `main` nova.
  - As rodadas já feitas ficam registradas, fora da comparação.
  - O worktree de baseline vai para o commit novo, destacado e limpo.
- **Durante o fechamento, mudança só em docs ou `openspec/`:** basta o merge, e a série continua.

A conferência é `git diff --name-only <commit da série> origin/main`, feita antes de cada rodada da série.

**As falhas da baseline, se reaparecerem** (itens em aberto no `02`):

- `KnowledgeBaseIndexingSummaryTests.SummaryQuery_CostDoesNotGrowWithNumberOfBases` (2 contra 3 consultas, CPU 41);
- os dois casos da `TwoFactorRequiredRenewalTests` (`unknown response H for SSLRequest`; hipótese de porta mapeada
  reaproveitada, sem conclusão).

Se reaparecerem do lado da change, a rodada é julgada pela regra assimétrica como qualquer outra. Antes de atribuir a
falha à fatia, compara-se com o lado da baseline da série e com as baselines históricas: mesmo caso, mesma mensagem,
CPU da rodada. **Se não reaparecerem do lado da
change, a F2 não conta como correção delas sem prova**: o item em aberto continua, e o fechamento diz só que não
reapareceram em N rodadas.

### Árvore do que muda

```
tests/Shared/
  SharedPostgresServer.cs                              (novo: servidor, template, banco por pedido, desfazer)
apps/api/tests/Buteco.Api.Tests/
  Buteco.Api.Tests.csproj                              (<Compile Include …SharedPostgresServer.cs Link=…>)
  Support/
    ApiSharedPostgres.cs                               (novo: a instância do api, imagem e migração do AppDbContext)
    LockWaits.cs                                       (novo: o pg_locks e o pg_stat_activity filtrados pelo banco)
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
  Users/Management/UserRoleChangeTests.cs              (a espera pelo LockWaits)
  AgentHttpToolBindings/AgentHttpToolBindingTests.Concurrency.cs   (a espera pelo LockWaits; [MCP] nova, D6)
  AgentMcpBindingEndpointsTests.cs, McpServerEndpointsTests.cs,
  HttpClientHeaderRedactionTests.cs                    ([MCP]: só o tipo da fixture)
scripts/
  selecionar-testes.py                                 (regra do arquivo vinculado)
  tests/test_selecionar_testes.py, tests/selecao-esperada.md
docs/inventario-testes.md, docs/development.md, 02-HISTORICO_E_STATUS.md
```

Nada vai para `libs/` (D13 da #352: `libs/` é de produção). Nenhum `ProjectReference` novo entre apps.

## O que o apply mudou

- **A coleção de migration entrega banco sem pool** (D9 e tarefa 2.7).
  - **O que aconteceu:** a primeira rodada completa reprovou por `53300` a 100.
  - **A causa:** cada banco da coleção guardava uma conexão ociosa até o fim dela, num pool que o `ClearPool` não
    alcança (o `NpgsqlDataSource` que o EF monta com o `UseVector()`).
  - **A correção:** a `SharedMigrationDatabases` devolve `Pooling=false`. Nenhum caso mudou. O pico medido depois é de
    9 conexões.
- **A suíte sobe 25 Postgres, e não ~24** (D1): o servidor compartilhado, as 23 `[MCP]` de contêiner próprio e o
  contêiner do teste de apoio `OwnContainerApiFactoryFixtureTests` (tarefa 2.6), que sobe uma
  `OwnContainerApiFactoryFixture` para provar que ela não toca o servidor.
- **Guarda fraco pré-existente, defeito 2 da D5.**
  - **Com a fixture nova:** com a varredura sem `FOR UPDATE SKIP LOCKED`, a corrida
    `KnowledgeDocumentCatalogTests.TwoConcurrentSweeps_PublishEachRequestExactlyOnce` passou 3/3. O par determinístico
    `DispatchQueries_AreEmittedWithForUpdateSkipLocked` reprovou 3/3.
  - **Na fixture antiga** (worktree da baseline em `a272713`, mesmo defeito, 3 rodadas válidas): o mesmo resultado.
  - **Conclusão:** a fatia não enfraqueceu o guarda, e a classe fica no servidor compartilhado. A metade de corrida
    nunca pegou o defeito nesta máquina, e o guarda efetivo é o par determinístico, como a própria classe documenta.
    Item em aberto no `02`.
- **`LockWaits`** no lugar do `AdvisoryLockWaits` planejado, com as duas consultas (decisão do dono na revisão de
  `194f325`).
- **Comentário do arquivo vinculado:** o resumo do `CreateEmptyAsync` citava a tabela de histórico do EF e passou a
  dizer "sem tabela nenhuma" (tarefa 7.7).

## Série do fechamento (08/12/2026)

- **Os dois lados:** change em `8090349` (o commit do apply), baseline em `a272713`; nos dois, o worktree estava limpo
  e no mesmo commit da `main`.
  - A `main` foi conferida antes de cada rodada, e continuou em `a272713` do começo ao fim.
- **Ordem:** (c1 b1), (b2 c2), (c3 b3) e depois a b4.
- **Onde está:** a saída fica em `~/.cache/buteco-agents/api-postgres-compartilhado/fechamento/`, e os roteiros são o
  `354-fechamento.sh` e o `354-fechamento-b4.sh`.
- **Em todas as rodadas:** 6 threads no `.trx`, 1 caso ignorado e veredito APROVADA.

| Rodada | Lado | Duração | Casos | Contêineres iniciados | CPU mín. / mediana | Comparável |
|---|---|---|---|---|---|---|
| c1 | change | 432,8 s | 2587 + 1 ignorado | 25 Postgres + 2 RabbitMQ | 30 / 53 | sim |
| b1 | baseline | 708,4 s | 2579 + 1 ignorado | 190 Postgres + 2 RabbitMQ + 6 `buteco-portal_web_1` | 34 / 46 | **não**: o compose de outro projeto subiu e caiu 6 vezes na janela (regra 1) |
| b2 | baseline | 701,7 s | 2579 + 1 ignorado | 190 Postgres + 2 RabbitMQ | 30 / 46 | sim |
| c2 | change | 333,5 s | 2587 + 1 ignorado | 25 Postgres + 2 RabbitMQ | 62 / 79 | sim |
| c3 | change | 322,1 s | 2587 + 1 ignorado | 25 Postgres + 2 RabbitMQ | 60 / 69 | sim |
| b3 | baseline | 417,5 s | 2579 + 1 ignorado | 190 Postgres + 2 RabbitMQ | 62 / 67 | sim |
| b4 | baseline | 413,2 s | 2579 + 1 ignorado | 190 Postgres + 2 RabbitMQ | 62 / 67 | sim; rodada pela regra 2, porque a b1 saiu da faixa |

**Decisão pela D10: série inconclusiva, ganho não demonstrado pela D10 (84,0 s nas medianas, faixas sobrepostas pela c1 com CPU mín. 30); nas rodadas com CPU mín. 60–62, −87,6 s, só como leitura, coerente com a POC da #352.** Sem nova medição (decisão do dono).

- **As faixas se sobrepõem:**
  - change: 322,1 a 432,8 s;
  - baseline: 413,2 a 701,7 s.

  A rodada mais longa da change (c1) passa da mais curta da baseline (b4).
- **Diferença das medianas, sem ganho declarado** (regra 5): 417,5 − 333,5 = **84,0 s**.
- **O regime de CPU explica a sobreposição:**
  - a c1 e a b2 rodaram com CPU mínima 30 e mediana 53 e 46;
  - as outras quatro comparáveis, com mínima 60 a 62 e mediana 67 a 79.
  - Isso só descreve a série: nenhuma rodada foi acrescentada nem retirada depois do resultado.
- **Contra a D4 da #352** ([M] −91,7 s, faixa −76 a −92, mais [E] −10 a −15 s): a diferença das medianas, −84,0 s,
  cai dentro da faixa [M] e fica 7,7 s abaixo da mediana dela.
  - **A parte [E] não apareceu por cima:** o total ficou abaixo da soma (−102 a −107 s).
  - **O desvio que a série permite explicar:** as medianas misturam os dois regimes de CPU.
  - **Só no regime alto** (c2 e c3 contra b3 e b4) as medianas dão 327,8 contra 415,4 s, ou −87,6 s. Esse número é
    só leitura e não substitui o declarado.
- **Nomes (7.3):** a lista da b1, a primeira aprovada da baseline, tem 2580 casos.
  - Nas três rodadas da change, nenhum caso dela falta, e há 8 a mais: os 7 da `SharedPostgresServerTests` e o
    `OwnContainerApiFactoryFixtureTests`.
  - Nenhum caso muda de resultado entre os lados: o único não executado é o mesmo ignorado.
  - Os pares "com item"/"sem item" continuam com os dois lados, porque nenhum nome da baseline falta.
- **Classes de prazo:** soma das durações por rodada, em segundos, e o caso mais longo de cada lado.

  | Classe | b1 b2 b3 | c1 c2 c3 | Caso mais longo (baseline / change) |
  |---|---|---|---|
  | `FederatedProviderHangingTests` | 12,9 11,7 10,8 | 11,5 10,8 10,6 | 12,9 / 11,5 |
  | `IdentityTokenPruneConcurrencyTests` | 9,3 3,7 3,0 | 9,1 3,6 3,9 | 3,3 / 3,7 |
  | `KnowledgeDocumentCatalogTests.WriteWithBlockingPublication_…` | 9,4 12,3 6,4 | 8,0 7,5 9,4 | 12,3 / 9,4 |
  | `RefreshRotationTests` | 4,3 4,9 3,7 | 4,1 2,6 2,6 | 2,4 / 2,2 |
  | `ServiceTokenDelegatingHandlerTests` | 0,1 0,1 0,1 | 0,2 0,1 0,1 | 0,1 / 0,1 |
  | `VendorModelsEndpointTests` | 15,2 15,2 15,2 | 15,2 15,2 15,2 | 15,0 / 15,0 |

  Nenhum caso de prazo reprovou, e os dois lados ficaram no mesmo patamar.
- **Falhas registradas da baseline:** o `SummaryQuery_CostDoesNotGrowWithNumberOfBases` e os dois da
  `TwoFactorRequiredRenewalTests` passaram nas 7 rodadas, dos dois lados.
  - Não reapareceram, mas isso não conta como correção: o item em aberto do `02` continua (D10).
- **`podman events` (7.4):**
  - **change:** 25 Postgres em cada rodada (o servidor, as 23 `[MCP]` de contêiner próprio e o teste de apoio), sem a
    `QueryPlanPostgresFixture`, porque a série roda sem `BUTECO_MEDICAO`;
  - **baseline:** 190 Postgres, o número esperado em `a272713`.
- **Contêineres de sonda:** duas rodadas de um caso só, da sonda de pool, deixaram o contêiner do servidor de pé. O
  descarte no `ProcessExit` não terminou antes de o processo sair.
  - Os dois foram removidos antes da série.
  - Nas rodadas completas, todo contêiner criado foi removido (é o risco "Contêiner do servidor sobra depois de um
    processo morto").

## Risks / Trade-offs

- **[Uma `[conc]` fica verde por acaso no servidor compartilhado]** → os 14 defeitos da D5, cada um sozinho em 3
  rodadas; verde com o defeito devolve a classe à fixture antiga.
- **[Classe de migration recebe o template e fica verde testando outro caminho]** → o template só sai do
  `CreateFromTemplateAsync`; a coleção de migration e o `MigratesOnInitialize = false` só chegam ao vazio; o teste da
  fixture afirma o vazio sem `__EFMigrationsHistory`; a lista das que recebem vazio é comparada com o inventário.
- **[Conexões penduradas estouram `max_connections`]** → banco desfeito por classe, com teste; pico medido; o valor
  final é o da medida.
- **[O `FORCE` esconde um vazamento novo]** → como o `DROP … WITH (FORCE)` encerra qualquer sessão que sobre, um
  vazamento novo de conexão não reprova nenhum caso no fim da classe: só aparece como `53300` quando as conexões vivas
  ao mesmo tempo passam do limite. A garantia é a medida de pico: **9 conexões de cliente com `max_connections` 100**
  (D9, rodada de diagnóstico). Ela deve ser refeita quando a fixture mudar (`SharedPostgresServer`,
  `ApiFactoryFixture`, `SharedMigrationDatabases` ou as fixtures derivadas), e o valor muda se o pico passar da metade
  do limite (requisito "Reuso de servidor com banco próprio por classe").
- **[Host derivado ou processo à parte ainda conectado no `DROP`]** → `WITH (FORCE)` encerra as sessões do banco da
  classe, e só dele; os hosts derivados são descartados antes.
- **[`CREATE DATABASE … TEMPLATE` recusa template com sessão aberta]** → o template é migrado por conexão sem pool,
  e as cópias são serializadas.
- **[Contêiner do servidor sobra depois de um processo morto]** (Ryuk desligado) → rótulo próprio; a limpeza remove
  pelo rótulo da sessão, como hoje com `org.testcontainers.session-id`.
- **[Três arquivos `[MCP]` tocados]** → uma linha cada, só o tipo da fixture; o comportamento delas é o de hoje
  (contêiner próprio). Decisão do dono, com o aviso no épico #340 (D6).
- **[Cache e CPU de um servidor só]** → a POC mediu a CPU do contêiner (mediana 19%, pico 55%); a rodada de
  diagnóstico repete a medida; as classes de prazo são comparadas por caso.
- **[A #343 é mesclada antes desta]** → rebase; a migration nova entra no template sozinha; testes novos no molde da
  `HttpToolTestFixture` ficam fora; se algum derivar da `ApiFactoryFixture`, a escolha da D6 é registrada na hora.

## Migration Plan

Só testes. O merge troca o padrão das fixtures; reverter é reverter o PR. A `POC` sai quando a fatia começar a
implementar (tarefa 0.6), já registrada no design da #352.

## Open Questions

Nenhuma. As duas da proposta foram decididas na revisão do dono: as 3 `[MCP]` vão para a
`OwnContainerApiFactoryFixture` (D6), e a regra do seletor vale só para o arquivo novo (D8).

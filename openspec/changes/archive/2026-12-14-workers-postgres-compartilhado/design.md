## Context

F5 da #352 (`suites-dotnet-mais-leves`, arquivada em `openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/`),
issue #355. A F2 (`api-postgres-compartilhado`, #354, arquivada em
`openspec/changes/archive/2026-12-08-api-postgres-compartilhado/`) criou o arquivo vinculado
`tests/Shared/SharedPostgresServer.cs` e o molde que esta fatia repete. As decisões de origem: D4 (ganho, [M] −31,6 s
para a F5), D5 (prova da convenção 15), D6 (condições do reuso), D13 (arquivo vinculado) e a descrição da F5 na seção
"Fatias" do design da #352 ("superfície pública da fixture igual", "nenhuma classe sai da `WorkerHostCollection`"). A
régua é a convenção 5 do `01`, a spec é a `test-infrastructure`, e o inventário vivo é o `docs/inventario-testes.md`.

**Base:** `f98f0d1` (`main` de 13/12/2026, merge do PR #379, v1.2.0). Branch `test/355-workers-postgres-compartilhado`,
reaproveitada da proposta de 09/12/2026 (`664fef6`, escrita sobre `07e2792`), com merge da `main` em `566ac8d`; worktree
`.claude/worktrees/workers-postgres-compartilhado`. Worktree de baseline `.claude/worktrees/355-baseline`, destacado em
`f98f0d1` e limpo.

**Entre `07e2792` e `f98f0d1`**, o que toca esta fatia:

- `apps/workers/src` não mudou (`git diff --stat 07e2792 f98f0d1 -- apps/workers/src` vazio). As referências de linha
  da D4 e da varredura valem nos dois commits;
- `apps/workers/tests` mudou só pela #346: o `RawHttpServer.cs` saiu de `HttpTools/Support/` para `tests/Shared/`,
  vinculado no `.csproj` do workers (e no do api e no do `CrossAppTaskStoreCompatibility.Tests`), com um `using` a mais
  em 3 classes de `HttpTools/`. Nenhuma fixture e nenhuma classe da `WorkerHostCollection` mudou (D6, D7);
- `libs/HttpToolContract` mudou (o leitor de resposta da #346). Isso entra no binário da suíte, e é por isso que a
  baseline de orientação se refaz sobre `f98f0d1`.

### A máquina de medição: o Mac (decisão do dono, 13/12/2026)

A proposta de 09/12/2026 decidiu medir no `srvlnxllm` (Linux, Docker, critério de CPU pelo throttle térmico). **O dono
revogou essa decisão em 13/12/2026: a F5 mede no Mac, como a F2.**

- **Máquina:** Mac (12 núcleos, 16 GiB), VM do Podman `applehv` com 6 CPUs e 6 GiB; `CPU_Speed_Limit` do `pmset`.
- **Testcontainers com o Ryuk desligado** (`TESTCONTAINERS_RYUK_DISABLED=true`, obrigatório no Podman do macOS). O
  servidor compartilhado é apagado no `ProcessExit` (`SharedPostgresServer.cs:114-116`). Um processo morto à força deixa
  o contêiner de pé, e a F2 viu isso nas rodadas de sonda. Contêiner que sobrar depois de uma rodada é removido antes da
  seguinte e fica registrado (D10).
- **Roteiro:** o `~/.cache/buteco-agents/bin/suite-leves.sh` da F2, com o passo `workers`. Ele faz:
  - o lock das suítes;
  - a largada só com `CPU_Speed_Limit` 100 e load < 8, e o relógio da VM acertado;
  - o `podman events` da janela e o amostrador de CPU a cada 5 s;
  - o `dotnet test --no-build` com `.trx`, com a saída inteira em arquivo e o veredito assimétrico.

  A janela da `WorkerHostCollection` sai do `.trx`: do primeiro início ao último fim dos casos das 18 classes dela.
- **VM sem compose nenhum** durante a baseline e a série, inclusive o de desenvolvimento (`buteco-agents_*`): é a regra
  de contêineres do `docs/development.md` ("A VM não pode ter outro compose de pé, nem de outro projeto"). O
  `podman ps -a` do início e do fim de cada rodada fica guardado.
- **Consequências:**
  - os números voltam a ser da mesma máquina que a F2, a POC da #352 e a referência do comentário da
    `WorkerHostCollection` (177,5–181,9 s). Mesmo assim, a comparação que decide o ganho é só a série desta fatia
    (D10); as outras servem como ordem de grandeza;
  - a baseline de `07e2792` no `srvlnxllm` (144,7–147,5 s, saída em `~/.cache/buteco-agents/355-baseline-07e2792/`
    naquela máquina) fica só como histórico da proposta de 09/12. Ela não se compara com nada daqui.

### Baseline de orientação (13/12/2026, `f98f0d1`, Mac), fora da comparação

**Orientação, não comparação** (D10). Worktree de baseline destacado em `f98f0d1`, limpo; `dotnet build` uma vez e
três rodadas `--no-build` seguidas pelo `suite-leves.sh`, pelo `~/.cache/buteco-agents/bin/355-baseline.sh`. VM sem
compose nem contêiner nenhum no início. Saída em `~/.cache/buteco-agents/355-baseline-f98f0d1/<rodada>/`.

| Rodada | Largada | Load (1 min) na largada | Duração | Janela `WorkerHostCollection` | Casos | Contêineres (`podman events`) | `CPU_Speed_Limit` mín. / mediana | Veredito |
|---|---|---|---|---|---|---|---|---|
| b1 | 22:49:39 | 3,38 | 300,5 s | 262,4 s | 577 | 29 `pgvector` + 9 `rabbitmq` | **25** / 67 | APROVADA |
| b2 | 22:54:45 | 2,94 | 233,8 s | 204,2 s | 577 | 29 + 9 | 95 / 100 | APROVADA |
| b3 | 22:58:43 | 1,99 | 226,0 s | 201,0 s | 577 | 29 + 9 | 100 / 100 | APROVADA |

Build (`dotnet build` do projeto de teste) em 17 s, fora das rodadas. Leitor do `.trx`:
`~/.cache/buteco-agents/bin/355-trx.py` (janela, classes de fora, nomes e classes de prazo, por rodada).

**Leitura, como dado:**

- **Com a CPU em 95–100 (b2, b3): 226,0 a 233,8 s; janela da coleção de 201,0 a 204,2 s**, 87–89% da suíte. O caminho
  crítico continua sendo a coleção serial.
- **A b1 mostra por que a D10 tem critério de CPU.** O `CPU_Speed_Limit` caiu a 25 no meio da rodada, que levou
  300,5 s, 67–74 s a mais que as outras duas, com os mesmos casos e os mesmos contêineres. Pela D10, ela seria
  aprovada mas não comparável.
- **A referência do comentário da `WorkerHostCollection` está vencida.** São 177,5–181,9 s com 25 Postgres + 8
  RabbitMQ (F1, 06/12/2026). Hoje são 226–234 s com CPU 100, com os 4 Postgres e o RabbitMQ a mais das classes `[MCP]`
  da #345 e os casos novos da frente. Ainda fica abaixo do limite de contenção (270 s), e a b1 só passou dele com a
  CPU a 25. A recalibração da D9 substitui os dois números.
- **Nomes:** 577 casos em 54 classes, iguais nas três rodadas (`nomes.txt` de cada rodada). Nenhum ignorado e nenhum
  reprovado.
- **Contêineres:** 29 Postgres, um por classe com contêiner (D1), e 9 RabbitMQ, os das 9 usuárias da
  `WorkerInfrastructureFixture`. Nenhum contêiner de fora: a VM estava sem compose, e o `podman ps -a` estava vazio na
  largada e no fim das três rodadas (nenhum órfão).
- **As 4 classes fora da coleção** (#358) começam junto com a coleção, de 10 a 21 s depois do primeiro caso, e
  terminam bem antes dela:
  - `ConversationHistory`: 10,9–12,3 s de parede (30,7 s na b1);
  - `ChannelContextMessage`: 2,0–3,8 s;
  - `TemporalContextMessageInstant`: 1,5–1,8 s;
  - `WorkerTests`: < 0,5 s.

  Elas pesam na largada, e não na parede.

### Varredura do estado do servidor (`07e2792`, repetida em `f98f0d1` sem diferença)

`grep` em `apps/workers/src`, `apps/workers/tests` e `libs/` (fora `Migrations/`) por `pg_locks`, `pg_stat_*`,
`pg_terminate_backend`, `pg_cancel_backend`, `pg_advisory*`, roles, `ALTER SYSTEM`/`DATABASE`/`ROLE`,
`CREATE EXTENSION`, `set_config`, `max_connections`, `template1`, `CREATE/DROP DATABASE`, `ClearPool`,
`Command Timeout`, `WithCommand`, `ALTER/DROP TABLE`, `pg_database`, `current_database`:

| Ocorrência | Vaza entre bancos? |
|---|---|
| `TaskJobConsumerTests.cs:990` (`CountContextAdvisoryLocksAsync`, usado também pela `TaskJobConsumerConcurrencyTests.cs:329`): `SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND objsubid = 2 AND granted AND classid … AND objid …` | **Sim**: conta o servidor inteiro. Hoje a chave é de um `agentId`/`contextId` aleatório, e colisão com outra classe é improvável, mas a condição (a) da convenção 5 pede o filtro. Filtrado pelo banco (D5) |
| `ConversationContextLockFailureTests.cs:391` (`TerminateLockBackendAsync`): `SELECT pg_terminate_backend(l.pid) FROM pg_locks l WHERE l.locktype = 'advisory' AND …` | **Sim, e age**: derruba o backend de qualquer banco que segure um lock com o mesmo par de hashes. Filtrado pelo banco (D5) |
| `ConversationContextLock.cs:114` e `:136`: `pg_advisory_lock`/`pg_advisory_unlock(hashtext(agentId), hashtext(contextId))` (produção) | Não: o lock consultivo é por banco (a chave inclui o OID do banco). Cenário "a mesma chave em dois bancos não se bloqueia" (D5) |
| `ConversationContextLockFailureTests.cs:357-362` (`HoldLockAsync`): o mesmo `pg_advisory_lock`, numa conexão sem pool | Não: abre no banco da classe (a connection string da fixture) |
| `TaskJobConsumerTests.cs:520`/`:545` e `KnowledgeIndexingTests.cs:832`/`:850`: `ALTER TABLE … RENAME` e a volta | Não: objeto do banco da classe, não estado do servidor |
| `ConversationContextLockFailureTests.cs:64`: `Command Timeout=3` acrescentado à connection string | Não: opção do cliente. Com a connection string do banco da classe, o sufixo continua vencendo (a última ocorrência da chave vale; conferido no teste da fixture, D3) |
| `NonTerminalTaskDetectorTests.cs:230`: `Command Timeout=1` para `127.0.0.1:1` | Não: não usa servidor nenhum |
| `ConversationContextLockFailureTests.cs:282`: `pg_stat_activity` só em comentário | Não: nenhuma consulta |
| `TaskConsumerOptions.cs:31`: `max_connections` só em comentário (produção) | Não |

Nenhum teste do workers cria role, altera configuração do servidor, cria extensão fora da migration ou toca o
`template1`. A varredura se repete no fechamento (tarefa 7.2), com a saída guardada.

## Goals / Non-Goals

**Goals:**

- As 29 classes do `apps/workers` com contêiner num servidor Postgres por processo, com banco próprio por classe copiado do template migrado pelo `AppDbContext` do workers, nunca dividido.
- O `SharedPostgresServer.cs` vinculado sem alteração (segundo consumidor, convenção 2), e o seletor provando que ele
  seleciona as duas suítes.
- As 4 `[conc]` do workers provadas contra o defeito com a fixture nova (6 defeitos).
- A série alternada do fechamento decidida pela D10, registrada antes dela, e a `WorkerHostCollection` recalibrada.

**Non-Goals:**

- As `[MCP]` do api (#378), inbox e `tests/` (F3), extração das D (F4).
- RabbitMQ compartilhado (exigiria `RabbitMqOptions.VirtualHost`, mudança de produção, D9 da #352).
- Tirar ou pôr classe na `WorkerHostCollection` (#358, depois da F5), mudar paralelismo do xUnit no workers, ou
  qualquer arquivo de produção.
- Mudar o `tests/Shared/SharedPostgresServer.cs`: se a F5 precisar, para e volta ao dono (o pedido é o vínculo sem
  alteração).

## Decisions

### D1. Escopo por classe, a partir do inventário

O inventário conta **29** classes com contêiner no workers em `07e2792` (14 A, 14 B, 1 C), as mesmas em `f98f0d1`
(20 `WorkerPostgresFixture` + 9 `WorkerInfrastructureFixture`), conferidas pelo `grep` de `IClassFixture<` (nenhuma usa `ICollectionFixture`; a `TaskJobConsumerTests` é parcial em 2 arquivos e conta uma vez):

| Destino | Classes | Quantas |
|---|---|---|
| **Banco do template**, só Postgres (`WorkerPostgresFixture`) | `AgentDelegationExecution`, `AgentToolNamespace`, `ChannelContextMessage`, `ConversationHistory`, `DelegationToolNameSlugifier`, `NonTerminalTaskDetector`, `EmbeddingMetricsSchemaMirror`, `ExecutionMetricsSchemaMirror`, `HistorySummarization`, `EmbeddingIndexConsistency`, `KnowledgeIndexing`, `KnowledgeIndexingConcurrency` `[conc]`, `KnowledgeIndexingZeroFragmentGuard`, `KnowledgeSchemaMirror`, `KnowledgeToolSetResolver`, `PushNotificationEndToEnd`, `TemporalContextMessageInstant`, e as 3 `[MCP]` novas da #345 `HttpToolInvocation`, `HttpToolResponse`, `HttpToolSetResolver` | **20** |
| **Banco do template + RabbitMQ próprio** (`WorkerInfrastructureFixture`) | `TaskJobConsumer` `[conc]`, `AgentDelegationConcurrency` `[conc]`, `ConversationContextLockFailure` `[conc]`, `KnowledgeToolExecutionEndToEnd`, `WorkerTests`, a `HttpToolEndToEnd` (`[MCP]` da #345) e as 3 `[MCP]` anteriores ao aviso da #340, `McpToolExecutionEndToEnd`, `McpToolSetResolver` e `McpToolSetResolverOAuth` (D6) | **9** |
| **Banco vazio** (`[vazio]`) | nenhuma (D2) | **0** |
| **Fica como está** (contêiner próprio) | nenhuma (D6, decisão do dono de 13/12/2026) | **0** |

**As 29 no padrão: 20 só com Postgres e 9 com RabbitMQ próprio.** As "5 classes da `WorkerInfrastructureFixture`" do
pedido são as 5 não `[MCP]` da segunda linha; as outras 4 usuárias dela, todas `[MCP]`, seguem o padrão por decisão do
dono (13/12/2026, D6). Nenhuma fixture de contêiner próprio existe no workers depois da F5.

**Contêineres esperados numa rodada da change:** **1 Postgres** (o servidor compartilhado) e **9 RabbitMQ**, iguais aos
de hoje (as 9 usuárias da `WorkerInfrastructureFixture`). Sem Ryuk no Mac. Na baseline são 29 Postgres e 9 RabbitMQ. O número exato da change sai do
`podman events` da primeira rodada do fechamento e fica fixo depois (D10).

### D2. O delegado de migração e as exceções `[vazio]`

- **O template é migrado pelo `AppDbContext` do workers** (`Buteco.Workers.Infrastructure.AppDbContext`), com
  `UseButecoAgentsNpgsql` (o `UseVector()`) e `MigrateAsync`, exatamente o que as duas fixtures fazem hoje
  (`WorkerPostgresFixture.cs:34-36`, `WorkerInfrastructureFixture.cs:26-31`). Ficam no template as 13 migrations espelho de
  `apps/workers/src/Buteco.Workers/Infrastructure/Migrations/`, de `InitialCreate` (`20260726043018`) a
  `AddHttpToolsMirror` (`20261208234252`), com o `__EFMigrationsHistory` e a extensão `vector` que elas criam.
- **Não depende das migrations do api.** O projeto de teste do workers referencia só o próprio app e as libs dele
  (`ProviderCatalog`, `OutboundDestinations`, `HttpToolContract`), e nenhuma classe do workers migra com o contexto do
  api. Quem confere o espelho contra as migrations reais do api é o `tests/CrossAppTaskStoreCompatibility.Tests`
  (convenção 11), que é da F3 e não muda aqui.
- **Nenhuma `[vazio]` no workers.** O inventário não marca nenhuma, e a leitura confirma:
  - **Os espelhos de schema** (`KnowledgeSchemaMirrorTests`, `EmbeddingMetricsSchemaMirrorTests`,
    `ExecutionMetricsSchemaMirrorTests`) afirmam o **estado migrado**: colunas, tipos, coluna gerada, FK, índice e
    `GetPendingMigrationsAsync` vazio (`KnowledgeSchemaMirrorTests.cs:197`).
    - O template é esse estado: as mesmas migrations, aplicadas do zero, no mesmo processo, antes da primeira cópia.
    - O `CREATE DATABASE … TEMPLATE` copia o catálogo, inclusive o `__EFMigrationsHistory`.
    - Nenhum caso afirma a cadeia passo a passo, o estado antes de migrar ou um passo intermediário.
  - **Nenhuma classe desliga a migração** nem lê o banco antes dela.
  - **Prova de que o template carrega as migrations do build** (convenção 15, o mesmo argumento do defeito 1 da F2):
    - o defeito é `octet_length` → `char_length` na expressão da coluna gerada `ContentLengthBytes`, na migration
      espelho `20260907150345_AddKnowledgeBaseCatalog.cs:39`. O snapshot não muda, e não há mudança pendente de modelo;
    - a `KnowledgeSchemaMirrorTests.ContentLengthBytes_IsAStoredGeneratedColumnOverOctetLength` tem de reprovar com o
      banco do template, na classe filtrada, em 3 rodadas.

    O defeito é determinístico, mas o protocolo é o mesmo das `[conc]`, para não abrir regra nova (tarefa 4.7).
  - **O defeito mudou no apply (premissa falsa, registrada):** o da proposta era `stored: true` → `stored: false`.
    No apply ele reprovou 3/3 pelo motivo errado. O Npgsql recusa gerar a migração ("Virtual (non-stored) generated
    columns are only supported on PostgreSQL 18 and up"), porque o provedor não está configurado com a versão 18. O
    template não é criado, e as 21 da classe reprovam na fixture, não na asserção do espelho. Isso não muda contrato nem
    reduz cobertura: o defeito trocou por um que migra e só o espelho vê (guarda d7; d0 fica registrado no log).
- O banco vazio (`CreateEmptyAsync`) não é usado pelo workers. O arquivo vinculado o oferece, e nenhuma fixture do
  workers o chama.

### D3. As fixtures do workers e a superfície igual

- **`Support/WorkerSharedPostgres.cs` (nova):** o estático `Server` do processo, com `Image = "pgvector/pgvector:pg18"`,
  o delegado da D2, `MaxConnections` da D8 e a variável `BUTECO_TESTES_PG_MAX_CONNECTIONS`, só para a rodada de
  diagnóstico, no molde do `ApiSharedPostgres`. É o único lugar do workers que conhece o arquivo de `tests/Shared/`.
- **Superfície igual: `fixture.Postgres.GetConnectionString()` continua compilando.**
  - São 152 usos em 29 arquivos de classe, todos nessa forma (154 contando as duas fixtures; nenhum outro membro de
    `PostgreSqlContainer` é usado fora delas). A proposta de 09/12 dizia 165, e o número já estava errado em `07e2792`:
    o `git grep -c 'GetConnectionString()'` dá 154 em 31 arquivos nos dois commits.
  - A propriedade `Postgres` passa a ser de um tipo pequeno do projeto de teste, `Support/ClassDatabase.cs`, com um
    só método, `GetConnectionString()`, que embrulha o `SharedDatabase` (banco do template).
  - Nenhum arquivo de classe muda por isso, e é o "superfície pública da fixture igual" da #352.
  - Alternativa recusada: trocar os 152 usos por `fixture.ConnectionString`. Isso tocaria os 29 arquivos sem mudar nenhuma
    asserção.
- **`WorkerPostgresFixture`:** o `InitializeAsync` pede `CreateFromTemplateAsync()`. O `MigrateAsync` continua sendo
  chamado sobre o banco da classe: no template ele não aplica nada, e a fixture continua dizendo o que garante.
- **Descarte, nas duas fixtures, pela redação da spec viva (`test-infrastructure`):** o host é descartado antes do
  banco, e o banco é apagado com `DROP DATABASE … WITH (FORCE)`, que encerra as sessões do pool que o `UseVector()`
  mantém no processo. A garantia contra conexão acumulada é o pico medido da D8.
- **`WorkerInfrastructureFixture`, que separa os dois motores:**
  - o **Postgres** vem do servidor compartilhado, com banco do template por classe;
  - o **RabbitMQ** continua um `RabbitMqContainer` próprio por classe, com o mesmo builder;
  - o `InitializeAsync` faz `Task.WhenAll(RabbitMq.StartAsync(), CriarBanco())`, a mesma paralelização de hoje;
  - o `DisposeAsync` descarta o banco (como acima) e depois o contêiner do broker.

  A classe continua `sealed`, sem variável de ambiente nem exceção por tipo: no workers não fica classe fora do reuso,
  e o cenário "Classe deixada fora do reuso não alcança o servidor compartilhado" da spec não tem caso aqui (o do api
  continua valendo lá).
- **Teste da fixture, `WorkerSharedPostgresTests.cs` (novo):**
  - dois bancos de classe têm nomes distintos;
  - o banco do template tem `__EFMigrationsHistory` com a última migration espelho do assembly;
  - o banco descartado não existe e nenhuma sessão aponta para ele;
  - `ClassDatabase.GetConnectionString()` + `;Command Timeout=3` e + `;Pooling=false` produzem as opções do sufixo (as
    duas formas que a `ConversationContextLockFailureTests` usa);
  - os cenários da D5.

### D4. As 4 `[conc]` do workers: o defeito de cada uma

Protocolo da D5 da F2, sem mudança:

1. **Cada defeito sozinho**, com a fixture nova, como mudança mínima no código de produção, listada no log do guarda.
2. **A classe filtrada (`--filter FullyQualifiedName~<Classe>`) em ≥3 rodadas válidas, e o caso nomeado reprova em
   todas (3/3).**
3. **Revertido** pela cópia com `sha256` conferido, **3 rodadas válidas verdes**.

**Validade das rodadas filtradas:** a regra da F2, sem mudança: a rodada filtrada **só conta com `CPU_Speed_Limit`
100 do início ao fim**, pelo amostrador do `suite-leves.sh` (passo `filt-workers`, com `FILTRO`). É mais estrita que o
critério da série (D10), porque aqui o que se lê é reprovar ou não, e uma reprovação com CPU estrangulada é
inconclusiva. Rodada com a CPU abaixo de 100 é descartada e repetida até haver 3 válidas, e as descartadas ficam no
log com a CPU mínima de cada uma.

**Discriminação na baseline**, quando o defeito não reprova 3/3 com a fixture nova: as mesmas 3 rodadas, com o mesmo
defeito, no worktree da baseline (o commit da `main` da fatia, fixture antiga: contêiner próprio por classe), revertido lá pela cópia com
`sha256`.

- **Lá reprova 3/3:** a fixture nova enfraqueceu o guarda. A classe volta ao contêiner próprio, por uma fixture
  de contêiner próprio criada só para isso, e o caso vai para "O que o apply mudou".
- **Lá também falha só às vezes:** é guarda fraco que já existia. Fica registrado como item em aberto no `02`, e a
  classe não volta.

| # | Classe | Defeito (produção) | Caso que tem de reprovar |
|---|---|---|---|
| 1 | `TaskJobConsumerTests` (as duas partes) | o lock de contexto não é solto: sai o `pg_advisory_unlock` de `ConversationContextLock.DisposeAsync`, `Agents/ConversationContextLock.cs:135-136` (o `CloseConnectionAsync` fica). A conexão volta ao pool com o lock de sessão em posse | `JobRequeuedByStop_IsExecutedOnRedelivery_AndTheContextLockWasReleased` (`ContextLocksAfterStop` 1 contra 0) **e** `TaskJobConsumerConcurrencyTests.StopAsync_WithTwoExecutionsInFlight_ReturnsPromptly_RequeuesBothJobs_AndReleasesBothLocks` (`LocksAfterStop` 2 contra 0). As duas contam pelo `pg_locks` filtrado da D5: é a prova do filtro, porque o lock tem de ser achado **no próprio banco** |
| 2 | `AgentDelegationConcurrencyTests` | um slot de entrega só: `prefetchCount: maxConcurrentExecutions` → `prefetchCount: 1` em `Messaging/TaskJobConsumer.cs:72` | `SingleInstanceWithTwoSlots_ProcessesSourceAndTarget_DelegationSucceeds` (o Target não é invocado em 10 s, e o Source termina com o texto da expiração) |
| 3 | `ConversationContextLockFailureTests` | a aquisição fora do `try`, o defeito que a classe documenta: o `try`/`catch` de `Agents/AgentExecutionService.cs:283-302` em volta do `ConversationContextLock.AcquireAsync` sai, e a exceção escapa do `ExecuteAsync` (o `try` externo de `:213` só tem `finally`, o das métricas) | `AcquisitionTimingOut_EndsTaskAsFailed_NeverLeavesItWorking` (a task fica `working`). Depende de o `HoldLockAsync` e o host estarem **no mesmo banco**; se o lock do teste ficasse em outro banco, o host não esperaria e o caso reprovaria pelo motivo errado, o que o caso 3 da D5 descarta |
| 4 | `ConversationContextLockFailureTests` | o escopo não é descartado na falha de aquisição: `scope.Dispose()` sai do `catch` de `Agents/ConversationContextLock.cs:119-123` | `RepeatedAcquisitionFailures_DoNotExhaustTheConnectionPool` |
| 5 | `KnowledgeIndexingConcurrencyTests` | o `UPDATE` condicionado sem a revisão: sai `&& d.ContentRevision == message.ContentRevision` de `Knowledge/Indexing/KnowledgeIndexingService.cs:321` (o `conc-1` da F1) | `DocumentUpdatedDuringIndexing_DiscardsTheStaleResultEntirely` e `DocumentUpdatedDuringIndexing_StillWritesTheAttemptAndTheCalls` |
| 6 | `KnowledgeIndexingConcurrencyTests` | `affected == 0` → `affected < 0` em `Knowledge/Indexing/KnowledgeIndexingService.cs:330` (o `conc-2` da F1) | `DocumentDeletedDuringIndexing_DiscardsByZeroRowsAffected` (na F1 reprovaram também as duas de cima) |

- **Referências conferidas em `07e2792` e de novo em `f98f0d1`**, linha a linha, contra o arquivo (o `apps/workers/src`
  é o mesmo nos dois).
  - Os itens 5 e 6 estão nas mesmas linhas da F1 (`:321` e `:330`).
  - **Item 3:** o bloco começa em `:283`, no `try`. O que sai é o `try`/`catch` com o corpo do `catch`, e fica a
    chamada `acquiredLock = await ConversationContextLock.AcquireAsync(…)`. A linha final do `catch` é conferida no
    apply e registrada no log do guarda.
- **Por que o item 2 é de broker e conta aqui.** A `[conc]` dessa classe é a semântica de slots e prefetch, que fica no
  RabbitMQ próprio. O que a fatia muda é o Postgres em que o Source espera o Target (o `a2a_tasks` que a delegação lê
  por polling). O defeito prova que a classe ainda discrimina o que afirma com o banco novo embaixo. Um defeito só de
  Postgres nela não existe: a classe não afirma nada do motor além de ler o estado gravado.
- **O `UnlockFailingAfterCompletion_LeavesTaskCompleted_WithArtifactPreserved`** passa em `HEAD` de propósito (a
  própria classe diz que é guarda de regressão contra a correção errada). O que a fatia muda nele é o
  `TerminateLockBackendAsync`, e a prova do filtro é o `Assert.Equal(1, terminated)` dele junto com o cenário 2 da D5.
- **`HttpToolResponseTests` não é `[conc]`.** O R8 afirma prazo (a segunda execução adquire o lock de contexto dentro da
  margem), e não concorrência do motor. Entra nas classes de prazo da D10 e não na prova.
- **São 6 defeitos para 4 classes.** As rodadas filtram a classe com o servidor compartilhado do jeito que a suíte o
  usa: o que se prova é a fixture nova, não a carga.

### D5. Os guardas que leem o servidor e os cenários de outro banco

- **Classe de apoio `Support/ContextAdvisoryLocks.cs` (nova)**, com as duas consultas filtradas pelo próprio banco:
  - `CountAsync(connectionString, agentId, contextId)`: a consulta da `TaskJobConsumerTests.cs:990`, com
    `AND database = (SELECT oid FROM pg_database WHERE datname = current_database())`;
  - `TerminateHolderAsync(connectionString, agentId, contextId)`: o `pg_terminate_backend` da
    `ConversationContextLockFailureTests.cs:391`, com o mesmo filtro.

  As duas classes passam a chamar a classe de apoio: cada uma muda só o corpo do método privado, e nenhum caso, nome
  ou asserção muda. A máscara `& 4294967295` e o `objsubid = 2` ficam como estão (o comentário de `:983-985` e o de
  `:374-379` explicam).
- **Cenários na `WorkerSharedPostgresTests`** (spec, "Teste não altera nem lê o servidor fora do próprio banco"):
  1. **Lock de outra classe não satisfaz o guarda:** no banco A, uma sessão segura `pg_advisory_lock(hashtext(a),
     hashtext(c))`. O `CountAsync` rodado no banco B devolve 0, e no banco A devolve 1.
  2. **O término não alcança outra classe:**
     - os bancos A e B seguram, cada um numa sessão, o lock com o **mesmo** par (a, c);
     - o `TerminateHolderAsync` rodado no banco B derruba exatamente 1 backend, o de B;
     - a sessão de A continua viva e com o lock.
  3. **A mesma chave em dois bancos não se bloqueia:** o banco A segura o lock do par (a, c), e o
     `ConversationContextLock.AcquireAsync` real, com um provedor de serviços apontado para o banco B e o mesmo par,
     adquire dentro de um prazo curto (`Command Timeout=3`).
- A prova pela convenção 15 do `CountAsync` filtrado é o defeito 1 da D4. A do `TerminateHolderAsync` é o cenário 2 com
  o `Assert.Equal(1, terminated)` que a própria classe já tem.

### D6. A frente das Ferramentas e as `[MCP]`

- **A #345 está mesclada** (PR #367, `07e2792`). No `apps/workers/tests` ela:
  - criou as 4 classes `[MCP]` com contêiner `HttpToolSetResolver`, `HttpToolResponse`, `HttpToolInvocation`
    (`WorkerPostgresFixture`) e `HttpToolEndToEnd` (`WorkerInfrastructureFixture`), todas na `WorkerHostCollection`;
  - criou a `HttpToolRegistrationTests`, sem contêiner, e o `Support/NullHttpToolSetResolver.cs`;
  - acrescentou o registro do resolvedor nulo em 12 classes e casos novos na `AgentToolNamespaceTests`.

  **Não tocou `WorkerInfrastructureFixture`, `WorkerPostgresFixture`, `WorkerHostCollection`** nem nada de
  `tests/Shared/` (`git diff --stat e28abb9 07e2792 -- apps/workers/tests tests/`). **Interseção com a F5: só as 4
  classes novas, que mudam de servidor pela fixture, sem nenhuma linha delas tocada** (nenhuma lê o servidor).
- **As 7 `[MCP]` do workers vão ao padrão (decisão do dono, 13/12/2026):**
  - as 4 da #345 (`HttpToolSetResolver`, `HttpToolResponse`, `HttpToolInvocation`, `HttpToolEndToEnd`), como a regra da
    F2 já previa para as `[MCP]` escritas depois do aviso;
  - **e as 3 anteriores ao aviso** (`McpToolExecutionEndToEnd`, `McpToolSetResolver`, `McpToolSetResolverOAuth`). A
    regra da F2 que as deixava no contêiner próprio tinha um motivo só, "fora das fatias até a frente fechar", e a
    frente fechou com a #349;
  - nenhuma das 7 é `[conc]` (D4), e nenhuma lê o servidor (a varredura não acha nada em `Mcp/` nem em `HttpTools/`).
    A prova pela convenção 15 vale para classe com dublê novo e para `[conc]`, e não pede defeito para elas;
  - nenhum arquivo `[MCP]` muda: elas trocam de servidor pela fixture.
- **A frente fechou (conferido em 13/12/2026, no Mac, com o `gh`):**
  - a #346, a #347, a #348 e a #349 estão fechadas, pelos PRs #372, #373, #375 e #377, todos na `main` antes de
    `f98f0d1`;
  - nenhum PR aberto no repositório, nenhuma branch remota da frente, e nenhum worktree além dos desta fatia e o do
    estudo (`estudo/testes-rapidos`, sem relação);
  - **no `apps/workers/tests`, depois de `07e2792`**, a frente só moveu o `RawHttpServer.cs` para `tests/Shared/` (#346),
    com um `using Buteco.Tests.Shared;` em `HttpToolEndToEndTests`, `HttpToolInvocationTests` e `HttpToolResponseTests`
    e o vínculo no `.csproj` (D7). **Nenhuma linha de `Support/` das fixtures, da `WorkerHostCollection` ou das 3
    `[MCP]` anteriores mudou.** Interseção com a F5: o `.csproj`, que ganha uma segunda linha de vínculo ao lado da do
    `RawHttpServer.cs`, e o seletor (D7).
- **A #378, aberta** (débito: reclassificar as classes `[MCP]` do inventário com a frente fechada): **a parte do
  workers fica resolvida pela F5.**
  - As 3 já tinham classificação pela asserção no inventário: `McpToolSetResolver` A (por um teste),
    `McpToolSetResolverOAuth` B e `McpToolExecutionEndToEnd` B. A F5 atualiza essas 3 linhas com o destino (servidor
    compartilhado), na proposta e não no fechamento.
  - As `[MCP]` do api continuam com a #378. Isso está registrado num comentário na issue, de 13/12/2026.
- **Se a `main` mudar antes do apply:** merge (não rebase) e reconferência de D1, D4, D6 e da varredura (tarefa 0.4).
  Durante o fechamento, vale a regra da D10.

### D7. O vínculo e o seletor

- **`Buteco.Workers.Tests.csproj`:** `<Compile Include="..\..\..\..\tests\Shared\SharedPostgresServer.cs"
  Link="Support\SharedPostgresServer.cs" />`, a mesma linha do api. O projeto já tem `Testcontainers.PostgreSql` e
  `Npgsql` (pelo `Npgsql.EntityFrameworkCore.PostgreSQL`), e nenhum pacote entra.
- **O script não muda.** A regra 9 (`9-shared-vinculado`, `selecionar-testes.py:271-272` e `:440-445`) chama o
  `_dono`, que lê os `<Compile Include … Link>` dos `.csproj` na hora. Com o vínculo, o workers entra sozinho.
- **O que a #346 mudou aqui:** o `tests/Shared/` tem agora dois arquivos vinculados com donos diferentes.
  - `SharedPostgresServer.cs`: hoje só o api; com a F5, o api e o workers.
  - `RawHttpServer.cs`: o api, o workers e o `CrossAppTaskStoreCompatibility.Tests`, com o teste próprio
    `test_o_servidor_http_bruto_seleciona_cada_projeto_que_o_vincula_e_nenhum_outro`, que não muda.

  A proposta de 09/12 dizia que "só o `SharedPostgresServer.cs`" seleciona o api e o workers juntos. Desde a #346 isso
  não é verdade, e o que vale é o mais estreito: **uma mudança só no `SharedPostgresServer.cs` seleciona exatamente o
  api e o workers**, e nenhum outro projeto.
- **O teste do seletor** (`scripts/tests/test_selecionar_testes.py`, classe `G5ServidorCompartilhado`):
  - o `test_seleciona_cada_projeto_que_o_vincula_e_nenhum_outro` ganha `assertIn("Buteco.Workers.Tests", quem_vincula)`
    e passa a afirmar o conjunto exato `{"Buteco.Api.Tests", "Buteco.Workers.Tests"}`, além do que já compara com a
    leitura direta dos `.csproj`. A leitura direta continua sendo a fonte, e o conjunto literal é o que pega um vínculo
    perdido dos dois lados;
  - o `test_nao_seleciona_quem_vincula_so_outro_arquivo_de_tests_shared` continua (inbox e connectors fora, pelo
    `NginxRouting.cs`) e ganha dois `assertNotIn`:
    - o `CrossAppTaskStoreCompatibility.Tests`, que vincula o `RawHttpServer.cs` e não o servidor Postgres. Desde a
      #346 é o caso que mais se confundiria;
    - o `InboxOrchestratorRoundTrip.Tests`, que depende do workers por `ProjectReference` sem vincular nada.
- **Prova pela convenção 15:** com o vínculo do workers removido do `.csproj`, o teste do seletor reprova no conjunto
  literal (tarefa 5.3).
- **`scripts/tests/selecao-esperada.md`:** a linha do `tests/Shared/SharedPostgresServer.cs` (`:67`) passa a
  "`Buteco.Api.Tests`, `Buteco.Workers.Tests`", sem o "hoje só o api". **`docs/development.md`:** a linha da tabela
  (`:866`) troca "(hoje o api)" por "(o api e o workers)".

### D8. `max_connections`

Mesmo procedimento da D9 da F2:

- **A rodada de diagnóstico** fica fora da série. Um amostrador acha o contêiner pelo rótulo
  `buteco.tests.shared-postgres` e conta a cada 3 s, pelo `podman exec … psql`:
  - as conexões de cliente;
  - as ativas;
  - os bancos com conexão aberta;
  - os bancos `t_`.
- **Para essa rodada, o servidor sobe com 1000**, pela `BUTECO_TESTES_PG_MAX_CONNECTIONS`, ausente em toda outra rodada.
- **A regra:** pico ≤ 50 → o padrão da imagem (100), sem `-c`. Senão, o menor valor que deixe o pico em no máximo
  metade, escrito aqui com o pico e a folga. 1000 não fica.
- **Estimativa, que a medida substitui:**
  - o workers não roda coleções em paralelo além da `WorkerHostCollection` (serial) e das 11 classes fora dela;
  - cada host abre o pool do `AppDbContext`, mais as conexões sem pool dos guardas;
  - a `TaskJobConsumerConcurrencyTests` e a `AgentDelegationConcurrencyTests` sobem duas instâncias com N = 2;
  - a `RepeatedAcquisitionFailures_DoNotExhaustTheConnectionPool` baixa o teto do próprio pool para 3.

  A ordem de grandeza esperada era a do api (pico de 9).
- **Medida (13/12/2026, change sem commit sobre `33bb427`, código final das fixtures, Mac):** rodada de diagnóstico
  aprovada, 584/584, 1 Postgres e 9 RabbitMQ, `CPU_Speed_Limit` mín. 93. Nenhum 53300. 54 amostras a cada 3 s, em
  `~/.cache/buteco-agents/workers-postgres-compartilhado/diag/conexoes.txt`:

  | Medida | Pico | p95 | Mediana |
  |---|---|---|---|
  | Conexões de cliente | 18 | 7 | 4 |
  | Ativas | 2 | 2 | 1 |
  | Bancos com conexão | 9 | 5 | 2 |
  | Bancos `t_` existentes | 10 | 4 | 1 |

  **O pico (18) passou do esperado (9), e a causa é a largada, não acúmulo.**
  - O pico é uma amostra só, a segunda da rodada (23:24:11). Nela existem 10 bancos ao mesmo tempo: as classes fora
    da coleção e a primeira dela sobem em paralelo, com cerca de 2 conexões por banco (a migração da fixture e o pool
    do primeiro caso).
  - Na amostra seguinte são 8 conexões; daí até o fim, 2 a 6.
  - No fim, a única conexão é a do próprio amostrador, e não sobra banco de classe.
  - O api ficou em 9 porque a largada dele é outra.

  **Valor final: o padrão da imagem (100), sem `-c` nenhum** (`WorkerSharedPostgres.MaxConnections = null`). O pico de
  18 fica abaixo de 50, e a folga é de mais de 5 vezes.
- **O risco que a medida cobre:** o `DROP … WITH (FORCE)` esconde um vazamento novo até ele somar 53300. A medida se
  refaz quando a fixture mudar.

### D9. A `WorkerHostCollection` e o que a F5 entrega à #358

- **A coleção não muda de composição**: as 18 classes de `f98f0d1` (as mesmas de `07e2792`) continuam nela, e as 4 de
  fora continuam fora (`ChannelContextMessage`, `ConversationHistory`, `TemporalContextMessageInstant` e `WorkerTests`;
  #358, gatilho "o fim da F5"). A ordem da #352 é "nenhuma classe sai da `WorkerHostCollection` nesta fatia".
- **Recalibração (convenção 22: é tarefa de quem muda a fixture).** O comentário de `WorkerHostCollection.cs:26-56`
  passa a registrar:
  - a data, a máquina (o Mac, com a VM de 6 CPUs e 6 GiB, a mesma das calibrações anteriores) e a composição de
    contêineres da change (D1);
  - a **referência de duração**: a faixa da suíte e a da janela da coleção nas rodadas comparáveis da change, na série
    do fechamento;
  - o **limite de contenção**: 1,5 vez a mediana da suíte, a mesma razão das duas calibrações anteriores;
  - o critério na ordem "contagem de contêineres e duração", como está, com o `podman ps` sem contêiner de teste e sem
    compose antes de rodar (D10);
  - o parágrafo do paliativo (`:26-29`): a F5 dividiu o Postgres. O RabbitMQ continua um por classe nas 9 usuárias da
    `WorkerInfrastructureFixture`, e a saída da coleção é a #358.

  A referência de hoje (06/12/2026, F1: 177,5–181,9 s, janela 152–155 s, 25 Postgres + 8 RabbitMQ) sai do comentário e
  fica no `02`, como histórico, ao lado da baseline de orientação desta fatia.
- **O paliativo continua necessário? Não se decide aqui**: a coleção existe porque subir contêineres em paralelo
  derrubava a VM do Podman. O que muda com a F5:
  - são 1 Postgres e 9 RabbitMQ na suíte, contra 29 e 9;
  - os 6 hosts com broker ainda sobem um RabbitMQ cada.

  Tirar a serialização é decisão da #358, com medida própria.
- **O que a F5 entrega à #358**, no `02` e num comentário na issue:
  - a janela da coleção e a duração da suíte, por rodada, dos dois lados da série;
  - o início e o fim de cada uma das 4 classes de fora, pelo `.trx` de cada rodada, para mostrar se elas sobrepõem a
    coleção e quanto;
  - os contêineres por imagem dos dois lados.

  A F5 não propõe o destino das 4.

### D10. Medição: rodada comparável, série e regra de merge (registrada antes da série)

**Por que não há baseline comparável fora da série.** A baseline de orientação acima (b1–b3, `f98f0d1`) mostra a ordem
de grandeza e a largura da faixa nesta máquina. Pela regra da F2, a comparação é só a série alternada do fechamento,
com os dois lados no mesmo commit.

**Roteiro da série:** o `suite-leves.sh`, passo `workers`, nos dois lados. Ele toma o lock das suítes (nenhuma outra
suíte nem build roda junto). A largada espera `CPU_Speed_Limit` 100 e load < 8, acerta o relógio da VM, grava o
`podman events` e amostra a CPU a cada 5 s.

**Rodada comparável** (as duas condições valem do início ao fim da rodada; a definição do `docs/development.md`, com o
limiar fixado aqui):

1. **CPU: `CPU_Speed_Limit` mínimo ≥ 60 na janela da rodada**, pelo amostrador. É o exemplo do `docs/development.md` e
   o patamar que separou os regimes na série da F2: as quatro rodadas comparáveis de lá com mínima 60–62 ficaram
   coerentes, e a c1, com mínima 30, foi a que sobrepôs as faixas. Abaixo de 60 a rodada não conta para a faixa e se
   repete. O limiar é o mesmo nos dois lados.
2. **Contêineres:**
   - na janela, o `podman events` só tem os contêineres iniciados pela própria suíte: os `pgvector/pgvector:pg18` e os
     `rabbitmq:4.3-management` da rodada;
   - o número de cada lado é fixo, o da primeira rodada do lado na série. Na baseline são 29 + 9, como na orientação;
     na change é o da D1 (5 + 9), conferido na primeira rodada. Número diferente tira a rodada da faixa, e a causa vai
     ao registro;
   - **a VM não tem compose nenhum de pé**, nem o de desenvolvimento (`buteco-agents_*`) nem o de outro projeto. O
     `podman ps -a` da largada está vazio, e o do fim só pode ter o que a rodada deixou;
   - **contêiner que a rodada deixar** (o servidor compartilhado, se o `ProcessExit` não terminar; ou um órfão da
     baseline) é registrado com o nome e removido antes da rodada seguinte. A rodada que o deixou continua valendo,
     se as outras condições valeram.
3. **Veredito:** APROVADA com todos os casos verdes. A regra assimétrica continua valendo: uma reprovação com CPU
   abaixo de 100 em algum momento é **inconclusiva** e se repete; uma reprovação com CPU 100 do início ao fim é
   **reprovação válida**, que para a série e vai ao dono. Uma aprovada com CPU mínima abaixo de 60 vale como
   resultado, mas não como duração.

**A série:**

- **Pares alternados:** (c1 b1), (b2 c2), (c3 b3), com a change no commit do apply e a baseline no worktree destacado
  no mesmo commit da `main`, limpo. O `max_connections` fica no valor final da D8.
- **Mínimo de 3 rodadas comparáveis por lado.** Se faltar, a série continua alternando (b4, c4…) até haver 3 de cada,
  e só por isso. Não se acrescentam rodadas depois de ver o resultado para desfazer uma sobreposição.
- **Ganho afirmado só se as faixas não se sobrepõem:** a rodada comparável mais longa da change fica abaixo da mais
  curta da baseline.
- **Número declarado:** mediana da baseline − mediana da change, com as duas faixas ao lado. Ele vai para o `02`, para
  a comparação com a D4 da #352 ([M] −31,6 s, medido neste Mac sobre o RabbitMQ preguiçoso) e para a recalibração da
  D9.
- **Faixas sobrepostas:** a série é inconclusiva e o ganho não é afirmado.
- **Registro por rodada:**
  - duração, janela da `WorkerHostCollection`, casos e veredito;
  - contêineres por imagem;
  - `CPU_Speed_Limit` mín./mediana;
  - load na largada;
  - o `podman ps -a` da largada e do fim;
  - a comparabilidade, com o motivo quando não for.
- **Nomes:** a lista por classe e caso do `.trx` da primeira rodada aprovada da baseline na série, comparada com cada
  rodada da change. Nenhum nome some; os a mais são só os da `WorkerSharedPostgresTests`; os pares "com item"/"sem item" continuam com os dois lados.
- **Classes de prazo** (as que afirmam tempo ou espera), com a duração por caso dos dois lados lado a lado:
  - `ConversationContextLockFailureTests` (`Command Timeout=3`);
  - `TaskJobConsumerTests` (as paradas `< 10 s`);
  - `AgentDelegationConcurrencyTests` (Target em 10 s, delegação com prazo);
  - `HttpToolResponseTests` (R8, prazo de 2 s mais 6 s de margem);
  - `HttpToolInvocationTests` (o caso de `HttpToolInvocationTests.cs:346-351`, `< 20 s`);
  - `NonTerminalTaskDetectorTests` (`Command Timeout=1`).

**Mudança na `main` durante a fatia (regra da F2, revista):**

- **Antes do fechamento:** merge da `origin/main` nesta branch (não rebase) e reconferência de D1, D4, D6 e da
  varredura, sem baseline nova.
- **Durante a série, mudança em `apps/workers/`, `libs/`, `tests/`, `scripts/`, `Directory.*.props` ou `global.json`:**
  - a série recomeça sobre a `main` nova;
  - as rodadas já feitas ficam registradas, fora da comparação;
  - o worktree de baseline vai para o commit novo, destacado e limpo.
- **Durante a série, mudança só em docs, `openspec/` ou `apps/{api,inbox,connectors,frontend}/`:** basta o merge, e a
  série continua. Esses arquivos não entram no binário da suíte do workers.
- **A conferência:** `git fetch` e `git diff --name-only <commit da série> origin/main` antes de cada rodada da série,
  guardado no diretório da rodada.

### Árvore do que muda

```
tests/Shared/
  SharedPostgresServer.cs                              (sem alteração; vinculado também no workers)
apps/workers/tests/Buteco.Workers.Tests/
  Buteco.Workers.Tests.csproj                          (<Compile Include …SharedPostgresServer.cs Link=…>, ao lado do RawHttpServer.cs)
  Support/
    WorkerSharedPostgres.cs                            (novo: a instância do workers, imagem e migração do AppDbContext)
    ClassDatabase.cs                                   (novo: GetConnectionString() do banco da classe)
    ContextAdvisoryLocks.cs                            (novo: o pg_locks e o pg_terminate_backend filtrados pelo banco)
    WorkerPostgresFixture.cs                           (banco do template)
    WorkerInfrastructureFixture.cs                     (banco do template + RabbitMQ próprio)
    WorkerHostCollection.cs                            (só o comentário: recalibração, D9)
  WorkerSharedPostgresTests.cs                         (novo: bancos distintos, template, descarte, sufixos, cenários D5)
  TaskJobConsumerTests.cs                              (CountContextAdvisoryLocksAsync pelo ContextAdvisoryLocks)
  ConversationContextLockFailureTests.cs               (TerminateLockBackendAsync pelo ContextAdvisoryLocks)
scripts/
  tests/test_selecionar_testes.py, tests/selecao-esperada.md
docs/inventario-testes.md                            (já na proposta: as 3 [MCP] do workers; no fechamento: o resto)
docs/development.md, 02-HISTORICO_E_STATUS.md
```

Nada vai para `libs/` (D13 da #352: `libs/` é de produção). Nenhum `ProjectReference` novo entre apps, e nenhum arquivo
de `apps/workers/src/` muda (os defeitos da D2 e da D4 são temporários e voltam pela cópia com `sha256`).

## Risks / Trade-offs

- **[Uma `[conc]` fica verde por acaso no servidor compartilhado]** → os 6 defeitos da D4, cada um sozinho em 3
  rodadas com `CPU_Speed_Limit` 100 do início ao fim. Se a classe passar com o defeito, ela volta ao contêiner próprio, salvo guarda fraco provado na
  baseline.
- **[O lock de contexto de outra classe satisfaz ou é derrubado por um guarda]** → `ContextAdvisoryLocks` filtrado,
  com os cenários 1 e 2 da D5; o defeito 1 da D4 prova que o filtro ainda acha o lock do próprio banco.
- **[Espelho de schema verde testando o template e não a migration]** → o template é migrado no mesmo processo pelo
  mesmo `MigrateAsync`, e o defeito da D2 na migration espelho tem de chegar a ele e reprovar o espelho.
- **[Conexões penduradas estouram `max_connections`]** → banco desfeito por classe, o `FORCE`, o pico medido (D8).
- **[O `FORCE` esconde um vazamento novo]** → só a medida de pico o vê; refeita quando a fixture mudar.
- **[Sufixo de connection string deixa de valer]** (`Command Timeout=3`, `Pooling=false` acrescentados a uma string que
  já tem `Pooling=true`) → teste da fixture (D3); a `ConversationContextLockFailureTests` reprovaria pelo prazo se o
  sufixo não vencesse.
- **[`CPU_Speed_Limit` oscilando no Mac]** (na F2, de 100 a 30 numa rodada) → o critério de CPU da D10, a regra de
  descarte das rodadas filtradas (D4) e a série com mínimo por lado. Se a máquina não produzir 3 rodadas comparáveis
  por lado em tempo razoável, a série fica inconclusiva e isso vai ao dono, sem afrouxar o critério depois de começar.
- **[Um compose sobe na VM durante uma rodada]** (na F2, o `buteco-portal_web_1` na b1) → `podman events` e
  `podman ps -a` de largada e fim; rodada fora da faixa, nunca descartada em silêncio.
- **[O servidor compartilhado sobra depois da rodada]** (Ryuk desligado; a F2 viu isso nas sondas) → `podman ps -a` do
  fim, remoção antes da rodada seguinte, registro (D10).
- **[VM do Podman sem memória]** (6 GiB; a #347 viu o RabbitMQ morrer com 137 com 80 órfãos) → largada com o
  `podman ps -a` vazio, e uma suíte de cada vez pelo lock.
- **[Uma `[MCP]` anterior ao aviso depende do contêiner próprio sem dizer]** → nenhuma das 3 lê o servidor nem é
  `[conc]` (varredura e D4); a rodada 2.7 e a série mostram qualquer diferença de resultado pelos nomes (D10).

## Migration Plan

Só testes. O merge troca o padrão das duas fixtures do workers; reverter é reverter o PR.

## Open Questions

Nenhuma. As duas da revisão (as 3 `[MCP]` anteriores ao aviso e a `HttpToolEndToEndTests`) foram decididas pelo
dono em 13/12/2026 e estão em D1 e D6.

## O que o apply mudou (13–14/12/2026)

Apply sobre `33bb427`, sem merge (a `main` continuou em `f98f0d1`, tarefa 0.4). Saídas em
`~/.cache/buteco-agents/workers-postgres-compartilhado/`. Roteiros: `355-guarda.py` e `355-guardas.sh` (derivados do
`354-guarda.py`), `355-diag.sh`, `trabalho-355.sh`, todos pelo lock das suítes.

### Guardas da D2 e da D4 (tarefas 4.1–4.8)

Os guardas rodaram depois do código final das fixtures, que não mudou depois deles. Para cada defeito:
- o defeito sozinho, numa faixa de linhas conferida antes, com a cópia e o sha256;
- a classe filtrada (`FullyQualifiedName~.<Classe>.`) em 3 rodadas válidas com `CPU_Speed_Limit` 100 do início ao
  fim, e nenhuma rodada descartada;
- a reversão pela cópia, com o sha256 conferido e `git diff -- apps/workers/src` vazio, e 3 rodadas válidas verdes.

| # | Defeito | Caso que reprovou | Com o defeito | Revertido |
|---|---|---|---|---|
| d7 (D2) | `octet_length` → `char_length`, `20260907150345_AddKnowledgeBaseCatalog.cs:39` | `KnowledgeSchemaMirrorTests.ContentLengthBytes_IsAStoredGeneratedColumnOverOctetLength` (só ele, 1 de 21: `Assert.Contains("octet_length")`) | 3/3 válidas reprovando | 3/3 verdes |
| d0 (D2, descartado) | `stored: true` → `stored: false`, mesma linha | as 21 da classe, na fixture: o Npgsql recusa gerar a migração da coluna virtual sem a versão 18 configurada | 3/3, **pelo motivo errado** | 3/3 verdes |
| d1 | sem o `pg_advisory_unlock`, `ConversationContextLock.cs:135-136` | `TaskJobConsumerTests.JobRequeuedByStop_IsExecutedOnRedelivery_AndTheContextLockWasReleased` (`ContextLocksAfterStop` 1 contra 0, pelo `pg_locks` filtrado: a prova do filtro) e `StopAsync_WithToolCallInFlight_ReturnsPromptly_AndDoesNotContinueTheRun`. **O `TaskJobConsumerConcurrencyTests.StopAsync_WithTwoExecutionsInFlight_…` passou 3/3** | 3/3 reprovando o primeiro; 0/3 o segundo | 3/3 verdes |
| d2 | `prefetchCount: 1`, `TaskJobConsumer.cs:72` | `AgentDelegationConcurrencyTests.SingleInstanceWithTwoSlots_ProcessesSourceAndTarget_DelegationSucceeds` | 3/3 | 3/3 verdes |
| d3 | aquisição fora do `try`, `AgentExecutionService.cs:283-303` | `ConversationContextLockFailureTests.AcquisitionTimingOut_EndsTaskAsFailed_NeverLeavesItWorking` ("presa em `working`"), e mais 3 da classe | 3/3 | 3/3 verdes |
| d4 | sem `scope.Dispose()`, `ConversationContextLock.cs:121` | `ConversationContextLockFailureTests.RepeatedAcquisitionFailures_DoNotExhaustTheConnectionPool` (só ele) | 3/3 | 3/3 verdes |
| d5 | sem `&& d.ContentRevision == …`, `KnowledgeIndexingService.cs:321` | `KnowledgeIndexingConcurrencyTests.DocumentUpdatedDuringIndexing_DiscardsTheStaleResultEntirely` e `…_StillWritesTheAttemptAndTheCalls` | 3/3 | 3/3 verdes |
| d6 | `affected < 0`, `KnowledgeIndexingService.cs:330` | `KnowledgeIndexingConcurrencyTests.DocumentDeletedDuringIndexing_DiscardsByZeroRowsAffected`, e as duas do d5, como na F1 | 3/3 | 3/3 verdes |

- **D2, premissa falsa:** o defeito trocou para o d7, como registrado na D2. Não muda contrato nem reduz cobertura.
- **d1, discriminação na baseline** (`355-baseline`, `f98f0d1`, fixture antiga): o resultado foi o mesmo.
  - O `JobRequeuedByStop_…` reprovou 3/3; o caso de concorrência passou 3/3; os revertidos ficaram 3/3 verdes.
  - O worktree da baseline continuou limpo.
  - **A fixture nova não enfraqueceu o guarda: ele já não via esse defeito.**
  - **A causa, medida pela sonda de pool (14/12/2026, depois da série).** A explicação registrada no apply estava
    errada: dizia que o descarte do host fecha a conexão do pool e leva o lock junto. A sonda desmente isso (tabela
    abaixo). O que solta o lock é o **reset de sessão do Npgsql** (`DISCARD ALL`, que inclui o
    `pg_advisory_unlock_all`). O Npgsql o manda quando uma conexão devolvida ao pool é **reusada pelo mesmo pool**.
  - **Por que o caso de concorrência passa com o defeito.** Com o defeito, o `ConversationContextLock` abre pelo
    `AppDbContext` do escopo (`ConversationContextLock.cs:112`) e devolve a conexão ao pool do host com o lock em
    posse.
    - Na `TaskJobConsumerConcurrencyTests` há duas execuções em voo e a parada de duas mensagens. O próprio host
      ainda reusa o pool depois do primeiro descarte, e o reset solta o lock antes do `LocksAfterStop`.
    - No `JobRequeuedByStop_…` há uma execução só. Depois do descarte do lock, o host não reusa o pool, e o lock fica
      até o `FORCE`.
    - **O que foi medido e o que é inferência.** As duas contagens acontecem depois do `using` do host, que não solta
      nada (A2). A leitura de estado do teste (`ReadTaskStateAsync`) abre outra sessão e também não solta (A4). Então o
      único caminho que sobra é o reuso pelo host (B2), confirmado pelo controle com `No Reset On Close=true` (D2).
      Qual operação do host reusa a conexão não foi isolado.
  - **Sonda** (`~/.cache/buteco-agents/workers-postgres-compartilhado/sonda-pool/`, 2 rodadas iguais, sonda temporária
    apagada depois). O lock é o do defeito d1 (abrir, `pg_advisory_lock`, `CloseConnectionAsync` sem unlock), num
    host montado como a produção monta (`AddInfrastructure`). A medida é feita pela conexão de administração, no
    banco da classe:

    | Momento | Sessões | Lock |
    |---|---|---|
    | A1 host vivo, conexão devolvida ao pool | 1 | 1 |
    | A2 depois do descarte do host | 1 | 1 |
    | A3 depois do `ClearPool` | 1 | 1 |
    | A4 depois de uma consulta pelo `AppDbContext` do teste (`UseButecoAgentsNpgsql`) | 2 | 1 |
    | A5 depois do `DROP … WITH (FORCE)` | 0 | 0 |
    | B2 host vivo, depois de uma consulta por outro escopo do mesmo host | 1 | **0** |
    | C2 host vivo, depois de uma consulta pelo `AppDbContext` do teste | 2 | 1 |
    | D2 `No Reset On Close=true`, depois de reusar pelo host | 1 | **1** |

  - **O workers não difere do api.** O descarte do host e o `ClearPool` não fecham as sessões do pool que o
    `UseVector()` mantém no processo (A2, A3, como os 5/5/5 da sonda da F2), e só o `FORCE` as encerra (A5). A redação
    da D3 e a da spec valem para o workers como estão, e nenhum delta muda.
  - **Achado lateral:** o `AppDbContext` montado pelo teste com a mesma connection string não divide o pool com o do
    host (A4 e C2 abrem sessão nova). São dois pools no processo para o mesmo banco.
  - Pela D4, a classe não volta: é guarda fraco que já existia, e vai como item em aberto no `02`, com a causa.
  - O defeito continua coberto pelo `JobRequeuedByStop_…`.
  - **Contêineres da sonda:** as duas rodadas curtas deixaram o servidor compartilhado de pé, como as sondas da F2 (o
    `ProcessExit` não terminou). Os dois foram removidos pelo rótulo `buteco.tests.shared-postgres` antes de seguir.

### `max_connections` (6.1)

Rodada de diagnóstico a 1000, fora da série: pico de 18 conexões de cliente, explicado pela largada (D8). Nenhum
53300. Fica o padrão da imagem (100), com `MaxConnections = null`.

### Varredura (3.1)

Repetida sobre a árvore final, depois dos guardas: `varredura-3.1.txt`, 49 ocorrências. As consultas a `pg_locks`
estão só na `ContextAdvisoryLocks`, as duas filtradas por `l.database = (… current_database())`. A
`WorkerSharedPostgresTests` lê `pg_database` e `pg_stat_activity` pelo nome do banco que ela mesma descartou. O resto é
o da tabela do Context. A primeira tentativa da varredura caiu no meio do d1, com o defeito aplicado, e foi descartada.

### Fixture e seletor

- **Os cenários da D5 discriminam o filtro.** Sem a linha `l.database = …` na `ContextAdvisoryLocks`, os 3 reprovam:
  `AContextLockInAnotherDatabase_…`, `TerminatingTheHolder_…` e `TheSameContextKeyHeldInOneDatabase_…`. Com o
  arquivo restaurado (sha256 conferido), a classe fica 7/7.
- **Seletor (5.3), duas provas, as duas com o arquivo restaurado e o sha256 conferido, e 18/18 depois:**
  - uma cópia do `selecionar-testes.py` sem a regra 9 reprova o caso novo, o `test_nao_seleciona_quem_vincula_…`, os
    outros da G5 e a G1;
  - o `.csproj` sem o vínculo do workers reprova o caso novo e a linha da G1. O caso antigo, que compara com a leitura
    direta dos `.csproj`, passa sem o vínculo: é o que o conjunto literal pega.

## Série do fechamento (14/12/2026)

- **Os dois lados:** a change em `b3e6b51`, o commit do apply, e a baseline em `f98f0d1`, no worktree `355-baseline`
  destacado e limpo.
  - Antes de cada rodada, a `origin/main` foi conferida, e continuou em `f98f0d1` do começo ao fim.
  - O worktree de cada lado estava no commit do lado, sem alteração (`main.txt` de cada rodada).
- **Ordem:** (c1 b1), (b2 c2), (c3 b3). As seis foram comparáveis, e nenhuma rodada foi acrescentada.
- **Roteiro e saída:** o `~/.cache/buteco-agents/bin/355-fechamento.py`, pelo `suite-leves.sh`, com a saída em
  `~/.cache/buteco-agents/workers-postgres-compartilhado/fechamento/`. O roteiro aplica a D10 como registrada antes
  da série.
- **A VM** estava sem compose e sem contêiner nenhum na largada de cada rodada (`podman ps -a` vazio), e nenhum
  contêiner sobrou no fim.

| Rodada | Lado | Largada | Load (1 min) | Duração | Janela `WorkerHostCollection` | Casos | Contêineres (`podman events`) | `CPU_Speed_Limit` mín. / mediana | Veredito | Comparável |
|---|---|---|---|---|---|---|---|---|---|---|
| c1 | change | 00:16:55 | 3,53 | 225,0 s | 200,2 s | 584 | 1 `pgvector` + 9 `rabbitmq` | 100 / 100 | APROVADA | sim |
| b1 | baseline | 00:20:47 | 4,73 | 256,3 s | 225,1 s | 577 | 29 `pgvector` + 9 `rabbitmq` | 100 / 100 | APROVADA | sim |
| b2 | baseline | 00:25:11 | 3,71 | 249,0 s | 221,7 s | 577 | 29 + 9 | 100 / 100 | APROVADA | sim |
| c2 | change | 00:29:27 | 3,20 | 225,0 s | 196,6 s | 584 | 1 + 9 | 100 / 100 | APROVADA | sim |
| c3 | change | 00:33:19 | 4,70 | 214,0 s | 190,9 s | 584 | 1 + 9 | 100 / 100 | APROVADA | sim |
| b3 | baseline | 00:37:00 | 2,58 | 261,1 s | 231,5 s | 577 | 29 + 9 | 100 / 100 | APROVADA | sim |

**Decisão pela D10: ganho afirmado, de 31,3 s nas medianas.** As faixas não se sobrepõem.
- **Faixas:**
  - change: 214,0 a 225,0 s, mediana 225,0 s;
  - baseline: 249,0 a 261,1 s, mediana 256,3 s.

  A rodada mais longa da change (225,0 s) fica 24,0 s abaixo da mais curta da baseline (249,0 s).
- **Número declarado:** 256,3 − 225,0 = **31,3 s** (−12,2%).
- **Janela da coleção:** 190,9–200,2 s contra 221,7–231,5 s, medianas 196,6 e 225,1 s, −28,5 s. O ganho vem quase
  todo do caminho crítico serial.

**Contra a D4 da #352 ([M] −31,6 s, medido neste Mac sobre o RabbitMQ preguiçoso, 279,0 → 247,4 s):**
- os −31,3 s ficam 0,3 s do [M], dentro de 1%;
- os números absolutos não se comparam com os da POC: a suíte de hoje tem 84 casos e 4 classes com contêiner a mais
  (#345) e já está sem o RabbitMQ que a F1 tirou;
- o que se compara é a diferença, e ela confirma a projeção.

**Os casos:**
- **Nomes:** a lista da b1, a primeira aprovada da baseline, tem 577 casos em 54 classes.
  - Nas três rodadas da change, nenhum deles falta, e há 7 a mais, todos da `WorkerSharedPostgresTests`.
  - As seis rodadas são 100% `Passed`, e nenhum caso mudou de resultado.
  - Os pares "com item"/"sem item" continuam com os dois lados, porque nenhum nome da baseline falta.
- **Classes de prazo:** a soma das durações por rodada, em segundos, e o caso mais longo de cada lado.

  | Classe | b1 b2 b3 | c1 c2 c3 | Caso mais longo (baseline / change) |
  |---|---|---|---|
  | `AgentDelegationConcurrencyTests` | 12,2 12,2 12,3 | 12,2 12,2 12,2 | 3,6 / 3,5 (`DelegationTimeout_WithTargetConsumedAndSlow_…`) |
  | `ConversationContextLockFailureTests` | 30,7 30,6 30,7 | 30,9 31,0 30,9 | 15,6 / 15,5 (`RepeatedAcquisitionFailures_…`) |
  | `HttpToolInvocationTests` | 9,9 9,8 9,8 | 10,8 10,2 10,0 | 5,2 / 5,2 (`TlsThatNeverCompletes_…`) |
  | `HttpToolResponseTests` | 6,1 6,1 6,1 | 6,4 6,4 6,3 | 2,2 / 2,2 (`ServerThatNeverResponds_ReleasesTheContextLock…`) |
  | `NonTerminalTaskDetectorTests` | 1,6 1,7 1,5 | 1,8 1,5 1,6 | 0,7 / 0,7 (`Sweep_WithFailingQuery_…`) |
  | `TaskJobConsumerTests` (as duas partes) | 12,6 12,4 12,9 | 12,6 12,4 12,4 | 2,7 / 2,7 (`TwoSlots_ThreeSlowTasks_…`) |

  Nenhum caso de prazo reprovou, e os dois lados ficaram no mesmo patamar. A `HttpToolInvocationTests` e a
  `HttpToolResponseTests` ficaram de 0,2 a 1,0 s mais longas na change. A diferença é a mesma nas três rodadas, mas
  fica muito longe dos prazos que elas afirmam (20 s e 2 s + 6 s).
- **`podman events`:** cada rodada da change sobe 1 `pgvector` e 9 `rabbitmq`, o número da D1; cada rodada da baseline,
  29 e 9.

### Para a #358 (D9)

| Rodada | Suíte | Janela da coleção (início → fim, a partir do primeiro caso) | `ChannelContextMessage` | `ConversationHistory` | `TemporalContextMessageInstant` | `WorkerTests` |
|---|---|---|---|---|---|---|
| b1 | 256,3 s | 225,1 s (+14,7 → +239,8) | +14,7 → +19,3 | +14,7 → +28,0 | +14,7 → +19,0 | +25,1 → +25,2 |
| b2 | 249,0 s | 221,7 s (+11,1 → +232,8) | +11,1 → +15,0 | +11,1 → +23,3 | +11,1 → +15,3 | +27,5 → +27,7 |
| b3 | 261,1 s | 231,5 s (+13,4 → +244,9) | +13,4 → +17,0 | +13,4 → +25,5 | +18,5 → +20,6 | +21,1 → +21,3 |
| c1 | 225,0 s | 200,2 s (+8,5 → +208,7) | +8,6 → +14,1 | +8,6 → +24,3 | +8,5 → +14,1 | +17,3 → +17,4 |
| c2 | 225,0 s | 196,6 s (+8,9 → +205,6) | +8,4 → +13,8 | +8,8 → +22,4 | +8,1 → +14,1 | +16,7 → +16,8 |
| c3 | 214,0 s | 190,9 s (+7,1 → +198,0) | +7,1 → +13,0 | +7,6 → +22,0 | +7,2 → +12,9 | +15,2 → +15,4 |

- **As 4 classes de fora começam junto com a coleção e terminam nos primeiros ~28 s dela.** Elas sobrepõem só o
  começo da coleção e não alongam a parede.
- **Contêineres por rodada:** 1 Postgres + 9 RabbitMQ na change, contra 29 + 9 na baseline.
- **Na change, o que sobe em paralelo na largada** é o RabbitMQ das usuárias da `WorkerInfrastructureFixture` fora da
  coleção. O Postgres é um só.
- A F5 não propõe o destino das 4.

### Recalibração da `WorkerHostCollection` (D9, tarefa 7.7)

O comentário de `WorkerHostCollection.cs` passa a registrar:
- a calibração de 14/12/2026 (F5, 18 classes);
- a referência de duração: 214,0–225,0 s, mediana 225,0 s;
- a janela da coleção: 190,9–200,2 s;
- 10 contêineres por rodada;
- o limite de contenção de ~5,6 min (337 s): 1,5 × 225,0 s;
- o arranjo de antes da F5 na mesma série: 249,0–261,1 s.

O cabeçalho foi atualizado: as 6 usuárias da `WorkerInfrastructureFixture` e as 12 da `WorkerPostgresFixture`, e o
paliativo agora aponta para a #358. A referência da F1 (177,5–181,9 s, janela 152–155 s, 25 + 8 contêineres) foi
para o `02`.

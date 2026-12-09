## Context

F5 da #352 (`suites-dotnet-mais-leves`, arquivada em `openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/`),
issue #355. A F2 (`api-postgres-compartilhado`, #354, arquivada em
`openspec/changes/archive/2026-12-08-api-postgres-compartilhado/`) criou o arquivo vinculado
`tests/Shared/SharedPostgresServer.cs` e o molde que esta fatia repete. As decisões de origem: D4 (ganho, [M] −31,6 s
para a F5), D5 (prova da convenção 15), D6 (condições do reuso), D13 (arquivo vinculado) e a descrição da F5 na seção
"Fatias" do design da #352 ("superfície pública da fixture igual", "nenhuma classe sai da `WorkerHostCollection`"). A
régua é a convenção 5 do `01`, a spec é a `test-infrastructure`, e o inventário vivo é o `docs/inventario-testes.md`.

**Base:** `07e2792` (`main` de 09/12/2026, merge do PR #367 da #345). Branch `test/355-workers-postgres-compartilhado`,
worktree `.claude/worktrees/workers-postgres-compartilhado`; worktree de baseline
`.claude/worktrees/baseline-workers-pg-compartilhado`, destacado em `07e2792` e limpo.

### A máquina de medição mudou (decisão do dono, 09/12/2026)

A F2 mediu num Mac (12 núcleos, 16 GiB, VM do Podman `applehv` com 6 CPUs e 6 GiB) com o `CPU_Speed_Limit` do
`pmset`. A F5 mede no **`srvlnxllm`**:

- **Hardware e sistema:** Dell G15 5520, Intel i5-12500H (16 threads, máx. 4,5 GHz), 7 GiB, Ubuntu, governor `powersave`;
- **Contêineres e SDK:** Docker 29.9.3 nativo, sem VM e sem Podman; .NET SDK 10.0.301 em `~/.dotnet`, instalado para
  esta fatia;
- **Testcontainers com o Ryuk ligado** (o padrão no Docker): o servidor compartilhado é removido mesmo se o processo
  morrer à força, e um contêiner `testcontainers/ryuk` aparece em cada rodada.

**Consequências:**

- Os números da F5 não se comparam com os da F2, com a POC da #352 nem com a referência do comentário da
  `WorkerHostCollection` (177,5–181,9 s no Mac). Comparam-se só dentro da série desta fatia, que roda inteira aqui.
- **Não há `CPU_Speed_Limit`.** A medida de CPU desta máquina é a da D10, registrada antes da série.
- **Compose de produção de pé (decisão do dono: não parar).** O projeto `buteco-agentes`
  (`~/buteco-agentes/docker-compose.prod.yml`: api, workers, inbox, connectors, frontend, postgres, rabbitmq) está de pé
  há dias nesta máquina. Ele fica de pé durante a baseline e a série.
  - Isso é condição **fixa** das duas pontas, e não contêiner iniciado na janela.
  - O que a regra de contêineres da D10 recusa é contêiner de fora **iniciado ou morto** na janela, por exemplo um
    restart desse compose ou um deploy.
  - O `docker ps` do início e do fim de cada rodada fica guardado.
- **Roteiro:** `~/.cache/buteco-agents/bin/suite-workers.sh` (novo, equivalente ao `suite-leves.sh` do Mac), com
  `resumo-rodada.py`. Ele faz o lock (`flock`, uma suíte por vez), a largada com load1 < 4 e nenhum contêiner
  `org.testcontainers`, o `docker events` (start/die, com a imagem) e o amostrador de CPU a cada 5 s. Roda
  `dotnet test --no-build` com `.trx` e console `normal`, e guarda a saída completa em arquivo, sem `grep`/`head` no
  cano. O resumo dá a janela da `WorkerHostCollection` pelo `.trx`: do primeiro início ao último fim dos casos das 18
  classes dela.

### Baseline de orientação (09/12/2026, `07e2792`), fora da comparação

**Orientação, não comparação** (D10). Worktree de baseline destacado em `07e2792`, limpo, `dotnet build` uma vez e
três rodadas `--no-build` pelo `suite-workers.sh`, seguidas. O compose de produção estava de pé nas três (condição fixa),
e nenhum outro contêiner foi iniciado ou morreu na janela: o `docker events` só tem as imagens da suíte. A única
diferença entre o `docker ps` do início e do fim é o Ryuk, que sai sozinho segundos depois. Saída em
`~/.cache/buteco-agents/355-baseline-07e2792/<rodada>/`.

| Rodada | Largada (UTC) | Load na largada | Duração | Janela `WorkerHostCollection` | Casos | Contêineres (`docker events`) | Nível de CPU mín. / mediana | Throttle (ms) | Veredito |
|---|---|---|---|---|---|---|---|---|---|
| b1 | 03:51:36 | 1,16 | 144,8 s | 122,9 s | 577 | 29 `pgvector` + 9 `rabbitmq` + 1 Ryuk | 31 / 71 | 2847 | APROVADA |
| b2 | 03:54:22 | 0,90 | 144,7 s | 123,5 s | 577 | 29 + 9 + 1 | 31 / 73 | 5613 | APROVADA |
| b3 | 03:57:08 | 1,12 | 147,5 s | 126,2 s | 577 | 29 + 9 + 1 | 33 / 71 | 4286 | APROVADA |

**Leitura, como dado:**

- **Faixa de 144,7 a 147,5 s, mediana 144,8 s; janela da coleção de 122,9 a 126,2 s.**
  - A faixa é estreita (2,8 s), bem mais que a do api no Mac (até 170 s).
  - A janela da coleção é 85% da suíte: o caminho crítico continua sendo a coleção serial.
- **Nomes:** 577 casos em 54 classes, iguais nas três rodadas (`nomes.txt` da b1). Nenhum ignorado e nenhum
  reprovado.
- **Contêineres:** 29 Postgres, um por classe com contêiner (D1), e 9 RabbitMQ, os das 9 usuárias da
  `WorkerInfrastructureFixture`. Contra os 25 + 8 da calibração da F1, os 4 Postgres e o RabbitMQ a mais são das 4
  classes `[MCP]` da #345.
- **Throttle térmico:** aparece **só na rajada da largada**. Nas três rodadas, todo o throttle cai nas amostras 2 a 6,
  os primeiros ~30 s, quando sobem os contêineres das classes fora da coleção e o primeiro da coleção. Depois disso é
  zero até o fim. É a forma de um limite de potência de notebook (PL2 → PL1), e não de superaquecimento contínuo. Foi
  isso que fixou o critério de CPU da D10.
- **Nível de CPU:** os mínimos (31–33) caem em amostras em que a suíte espera contêiner, com os núcleos ociosos. Não
  são estrangulamento: o throttle dessas amostras é zero. Por isso o nível registra e não decide (D10).
- **As 4 classes fora da coleção** (#358) começam juntas, ~11 s depois da largada, em paralelo com o começo da coleção:
  `ConversationHistory` 2,7–3,0 s, `ChannelContextMessage` 0,7–0,9 s, `TemporalContextMessageInstant` 0,4–0,7 s,
  `WorkerTests` < 0,1 s de corpo. Pesam na rajada da largada, e não na parede.

### Varredura do estado do servidor (`07e2792`)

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

- As 26 classes do `apps/workers` com contêiner, fora as 3 `[MCP]` anteriores ao aviso, num servidor Postgres por
  processo, com banco próprio por classe copiado do template migrado pelo `AppDbContext` do workers, nunca dividido.
- O `SharedPostgresServer.cs` vinculado sem alteração (segundo consumidor, convenção 2), e o seletor provando que ele
  seleciona as duas suítes.
- As 4 `[conc]` do workers provadas contra o defeito com a fixture nova (6 defeitos).
- A série alternada do fechamento decidida pela D10, registrada antes dela, e a `WorkerHostCollection` recalibrada.

**Non-Goals:**

- As 3 `[MCP]` anteriores ao aviso da #340 (D6), inbox e `tests/` (F3), extração das D (F4).
- RabbitMQ compartilhado (exigiria `RabbitMqOptions.VirtualHost`, mudança de produção, D9 da #352).
- Tirar ou pôr classe na `WorkerHostCollection` (#358, depois da F5), mudar paralelismo do xUnit no workers, ou
  qualquer arquivo de produção.
- Mudar o `tests/Shared/SharedPostgresServer.cs`: se a F5 precisar, para e volta ao dono (o pedido é o vínculo sem
  alteração).

## Decisions

### D1. Escopo por classe, a partir do inventário

O inventário conta **29** classes com contêiner no workers em `07e2792` (14 A, 14 B, 1 C), conferidas pelo `grep` de
`IClassFixture<` (nenhuma usa `ICollectionFixture`; a `TaskJobConsumerTests` é parcial em 2 arquivos e conta uma vez):

| Destino | Classes | Quantas |
|---|---|---|
| **Banco do template**, só Postgres (`WorkerPostgresFixture`) | `AgentDelegationExecution`, `AgentToolNamespace`, `ChannelContextMessage`, `ConversationHistory`, `DelegationToolNameSlugifier`, `NonTerminalTaskDetector`, `EmbeddingMetricsSchemaMirror`, `ExecutionMetricsSchemaMirror`, `HistorySummarization`, `EmbeddingIndexConsistency`, `KnowledgeIndexing`, `KnowledgeIndexingConcurrency` `[conc]`, `KnowledgeIndexingZeroFragmentGuard`, `KnowledgeSchemaMirror`, `KnowledgeToolSetResolver`, `PushNotificationEndToEnd`, `TemporalContextMessageInstant`, e as 3 `[MCP]` novas da #345 `HttpToolInvocation`, `HttpToolResponse`, `HttpToolSetResolver` | **20** |
| **Banco do template + RabbitMQ próprio** (`WorkerInfrastructureFixture`) | `TaskJobConsumer` `[conc]`, `AgentDelegationConcurrency` `[conc]`, `ConversationContextLockFailure` `[conc]`, `KnowledgeToolExecutionEndToEnd`, `WorkerTests`, e a `HttpToolEndToEnd`, `[MCP]` nova da #345 (D6) | **6** |
| **Banco vazio** (`[vazio]`) | nenhuma (D2) | **0** |
| **Fica como está** (`[MCP]` anteriores ao aviso da #340, D6) | `McpToolExecutionEndToEnd`, `McpToolSetResolver`, `McpToolSetResolverOAuth`, que passam à `OwnContainerWorkerInfrastructureFixture` (Postgres e RabbitMQ próprios, como hoje) | **3** |

**As "5 classes da `WorkerInfrastructureFixture`" do pedido são as 5 não `[MCP]` da segunda linha.** A
`WorkerInfrastructureFixture` tem 9 usuárias em `07e2792`; a sexta que entra no padrão é a `HttpToolEndToEndTests`, pela
regra que o dono fixou na F2 para as `[MCP]` escritas depois do aviso (D6). Se o dono preferir as 5 só, ela vai para a
`OwnContainerWorkerInfrastructureFixture` com as outras 3, numa linha, e as contagens viram 25 / 4.

**Contêineres esperados numa rodada da change:** 1 Postgres compartilhado + 3 das `[MCP]` + 1 do teste de apoio
`OwnContainerWorkerInfrastructureFixtureTests` (D3) = **5 Postgres**; RabbitMQ **9**, iguais aos de hoje (as 6 do padrão e
as 3 `[MCP]`); mais o Ryuk. Na baseline são 29 Postgres e 9 RabbitMQ. O número exato da change sai do `docker events`
da primeira rodada do fechamento e fica fixo depois (D10).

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
    - o defeito é `stored: true` → `stored: false` na coluna gerada `ContentLengthBytes`, na migration espelho
      `20260907150345_AddKnowledgeBaseCatalog.cs`. O snapshot não muda, e não há mudança pendente de modelo;
    - a `KnowledgeSchemaMirrorTests.ContentLengthBytes_IsAStoredGeneratedColumnOverOctetLength` tem de reprovar com o
      banco do template, na classe filtrada, em 3 rodadas.

    O defeito é determinístico, mas o protocolo é o mesmo das `[conc]`, para não abrir regra nova (tarefa 4.7).
- O banco vazio (`CreateEmptyAsync`) não é usado pelo workers. O arquivo vinculado o oferece, e nenhuma fixture do
  workers o chama.

### D3. As fixtures do workers e a superfície igual

- **`Support/WorkerSharedPostgres.cs` (nova):** o estático `Server` do processo, com `Image = "pgvector/pgvector:pg18"`,
  o delegado da D2, `MaxConnections` da D8 e a variável `BUTECO_TESTES_PG_MAX_CONNECTIONS`, só para a rodada de
  diagnóstico, no molde do `ApiSharedPostgres`. É o único lugar do workers que conhece o arquivo de `tests/Shared/`.
- **Superfície igual: `fixture.Postgres.GetConnectionString()` continua compilando.**
  - São 165 usos em 29 arquivos, todos nessa forma (nenhum outro membro de `PostgreSqlContainer` é usado fora das
    fixtures).
  - A propriedade `Postgres` passa a ser de um tipo pequeno do projeto de teste, `Support/ClassDatabase.cs`, com um
    só método, `GetConnectionString()`. Ele embrulha o `SharedDatabase` (banco do template) ou, na fixture de contêiner
    próprio, o `PostgreSqlContainer`.
  - Nenhum arquivo de classe muda por isso, e é o "superfície pública da fixture igual" da #352.
  - Alternativa recusada: trocar os 165 usos por `fixture.ConnectionString`. Isso tocaria os 29 arquivos, inclusive as 3
    `[MCP]` que ficam como estão, sem mudar nenhuma asserção.
- **`WorkerPostgresFixture`:** o `InitializeAsync` pede `CreateFromTemplateAsync()`. O `MigrateAsync` continua sendo
  chamado sobre o banco da classe: no template ele não aplica nada, e a fixture continua dizendo o que garante. O
  `DisposeAsync` descarta o banco (`ClearPool` e `DROP … WITH (FORCE)`).
- **`WorkerInfrastructureFixture`, que separa os dois motores:**
  - o **Postgres** vem do servidor compartilhado, com banco do template por classe;
  - o **RabbitMQ** continua um `RabbitMqContainer` próprio por classe, com o mesmo builder;
  - o `InitializeAsync` faz `Task.WhenAll(RabbitMq.StartAsync(), CriarBanco())`, a mesma paralelização de hoje;
  - o `DisposeAsync` descarta o banco e depois o contêiner do broker.

  A classe deixa de ser `sealed` e ganha `protected virtual bool UsesOwnContainer => false`. Sem variável de ambiente:
  o reuso é o padrão, e a exceção é por tipo, como na F2.
- **`Support/OwnContainerWorkerInfrastructureFixture.cs` (nova):** devolve `true` e mantém o caminho de hoje: um
  `PostgreSqlContainer` próprio, com banco `buteco_workers_test` e migração, e o RabbitMQ próprio. As 3 `[MCP]` trocam
  só o tipo no `IClassFixture<…>` e no construtor primário.
- **Teste da fixture, `WorkerSharedPostgresTests.cs` (novo):**
  - dois bancos de classe têm nomes distintos;
  - o banco do template tem `__EFMigrationsHistory` com a última migration espelho do assembly;
  - o banco descartado não existe e nenhuma sessão aponta para ele;
  - `ClassDatabase.GetConnectionString()` + `;Command Timeout=3` e + `;Pooling=false` produzem as opções do sufixo (as
    duas formas que a `ConversationContextLockFailureTests` usa);
  - os cenários da D5;
  - `OwnContainerWorkerInfrastructureFixtureTests`: sobe a fixture de contêiner próprio e afirma que nenhum banco novo
    apareceu no servidor compartilhado (cenário "Classe deixada fora do reuso não alcança o servidor compartilhado").

### D4. As 4 `[conc]` do workers: o defeito de cada uma

Protocolo da D5 da F2, sem mudança:

1. **Cada defeito sozinho**, com a fixture nova, como mudança mínima no código de produção, listada no log do guarda.
2. **A classe filtrada (`--filter FullyQualifiedName~<Classe>`) em ≥3 rodadas válidas, e o caso nomeado reprova em
   todas (3/3).**
3. **Revertido** pela cópia com `sha256` conferido, **3 rodadas válidas verdes**.

**Validade das rodadas filtradas:** a regra mais estrita da F2 ("só conta com CPU 100 do início ao fim") vira, nesta
máquina, **nenhum throttle térmico fora da rajada da largada** (os primeiros 30 s), pelo amostrador da D10. A rajada
aparece em toda rodada completa da baseline e não é estrangulamento sustentado. Rodada com throttle depois dos 30 s é
descartada e repetida até haver 3 válidas, e as descartadas ficam no log com o throttle de cada uma.

**Discriminação na baseline**, quando o defeito não reprova 3/3 com a fixture nova: as mesmas 3 rodadas, com o mesmo
defeito, no worktree da baseline (`07e2792`, fixture antiga: contêiner próprio por classe), revertido lá pela cópia com
`sha256`.

- **Lá reprova 3/3:** a fixture nova enfraqueceu o guarda. A classe volta ao contêiner próprio (a
  `OwnContainerWorkerInfrastructureFixture`, ou uma `OwnContainerWorkerPostgresFixture` criada para isso), e o caso vai
  para "O que o apply mudou".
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

- **Referências conferidas em `07e2792`**, linha a linha, contra o arquivo.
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

- **A #345 está mesclada** (PR #367, `07e2792`, base desta branch). No `apps/workers/tests` ela:
  - criou as 4 classes `[MCP]` com contêiner `HttpToolSetResolver`, `HttpToolResponse`, `HttpToolInvocation`
    (`WorkerPostgresFixture`) e `HttpToolEndToEnd` (`WorkerInfrastructureFixture`), todas na `WorkerHostCollection`;
  - criou a `HttpToolRegistrationTests`, sem contêiner, e o `Support/NullHttpToolSetResolver.cs`;
  - acrescentou o registro do resolvedor nulo em 12 classes e casos novos na `AgentToolNamespaceTests`.

  **Não tocou `WorkerInfrastructureFixture`, `WorkerPostgresFixture`, `WorkerHostCollection`** nem nada de
  `tests/Shared/` (`git diff --stat e28abb9 07e2792 -- apps/workers/tests tests/`). **Interseção com a F5: só as 4
  classes novas, que mudam de servidor pela fixture, sem nenhuma linha delas tocada** (nenhuma lê o servidor).
- **A regra da F2 (D6 de lá), aplicada aqui:**
  - as `[MCP]` anteriores ao aviso da #340 ficam na fixture de hoje. No workers são 3, todas na
    `WorkerInfrastructureFixture`, que passam à `OwnContainerWorkerInfrastructureFixture`;
  - as `[MCP]` escritas depois do aviso seguem o padrão: as 4 da #345 vão ao servidor compartilhado. Nenhuma é
    `[conc]` (D4), e nenhuma lê o servidor (a varredura não acha nada em `HttpTools/`).
- **Branches da frente (#346–#349), conferidas em 09/12/2026:**
  - nenhuma branch local nem remota (`git fetch --prune`; as remotas são de changes já mescladas ou antigas);
  - nenhum worktree além dos desta fatia;
  - o `gh` não está instalado nesta máquina e o servidor MCP do GitHub não conectou, então **o estado dos PRs não foi
    lido**. A conferência se repete antes do apply (tarefa 0.4), com o `gh` ou pelo dono.
- **Se uma branch da frente for mesclada:**
  - antes do fechamento, basta o merge e a reconferência de D1, D4 e D6;
  - durante o fechamento, vale a regra da D10.

### D7. O vínculo e o seletor

- **`Buteco.Workers.Tests.csproj`:** `<Compile Include="..\..\..\..\tests\Shared\SharedPostgresServer.cs"
  Link="Support\SharedPostgresServer.cs" />`, a mesma linha do api. O projeto já tem `Testcontainers.PostgreSql` e
  `Npgsql` (pelo `Npgsql.EntityFrameworkCore.PostgreSQL`), e nenhum pacote entra.
- **O script não muda.** A regra 9 (`9-shared-vinculado`, `selecionar-testes.py:239` e `:397-400`) chama o `_dono`, que
  lê os `<Compile Include … Link>` dos `.csproj` na hora. Com o vínculo, o workers entra sozinho.
- **O teste do seletor** (`scripts/tests/test_selecionar_testes.py`, classe `G5ServidorCompartilhado`):
  - o `test_seleciona_cada_projeto_que_o_vincula_e_nenhum_outro` ganha `assertIn("Buteco.Workers.Tests", quem_vincula)`
    e passa a afirmar o conjunto exato `{"Buteco.Api.Tests", "Buteco.Workers.Tests"}`, além do que já compara com a
    leitura direta dos `.csproj`. A leitura direta continua sendo a fonte, e o conjunto literal é o que pega um vínculo
    perdido dos dois lados;
  - o `test_nao_seleciona_quem_vincula_so_outro_arquivo_de_tests_shared` continua (inbox e connectors fora). Os
    projetos de `tests/` que dependem do workers por `ProjectReference` também ficam fora, e isso ganha um
    `assertNotIn` para o `InboxOrchestratorRoundTrip.Tests`, que é o que mais se confundiria.
- **Prova pela convenção 15:** com o vínculo do workers removido do `.csproj`, o teste do seletor reprova no conjunto
  literal (tarefa 5.3).
- **`scripts/tests/selecao-esperada.md`:** a linha do `tests/Shared/SharedPostgresServer.cs` passa a "`Buteco.Api.Tests`,
  `Buteco.Workers.Tests`". **`docs/development.md`:** a regra 9 da tabela troca "(hoje o api)" por "(o api e o
  workers)".

### D8. `max_connections`

Mesmo procedimento da D9 da F2:

- **A rodada de diagnóstico** fica fora da série. Um amostrador acha o contêiner pelo rótulo
  `buteco.tests.shared-postgres` e conta a cada 3 s, pelo `docker exec … psql`:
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

  A ordem de grandeza esperada é a do api (pico de 9).
- **O risco que a medida cobre:** o `DROP … WITH (FORCE)` esconde um vazamento novo até ele somar 53300. A medida se
  refaz quando a fixture mudar.

### D9. A `WorkerHostCollection` e o que a F5 entrega à #358

- **A coleção não muda de composição**: as 18 classes de `07e2792` continuam nela, e as 4 de fora continuam fora
  (`ChannelContextMessage`, `ConversationHistory`, `TemporalContextMessageInstant` e `WorkerTests`; #358, gatilho "o fim
  da F5"). A ordem da #352 é "nenhuma classe sai da `WorkerHostCollection` nesta fatia".
- **Recalibração (convenção 22: é tarefa de quem muda a fixture):** o comentário de `WorkerHostCollection.cs:110-132`
  passa a registrar:
  - a data, a máquina (`srvlnxllm`, D10) e a composição de contêineres da change (D1);
  - a **referência de duração**: a faixa da suíte e a da janela da coleção nas rodadas comparáveis da change, na série
    do fechamento;
  - o **limite de contenção**: 1,5 vez a mediana da suíte, a mesma razão das duas calibrações anteriores;
  - o critério na ordem "contagem de contêineres e duração", e a troca de `podman ps` por `docker ps` sem contêiner de
    teste (o da máquina de agora).

  A referência do Mac (177,5–181,9 s, janela 152–155 s, 33 contêineres) sai do comentário e fica no `02`, como
  histórico da calibração anterior.
- **O paliativo continua necessário? Não se decide aqui**: a coleção existe porque subir contêineres em paralelo
  derrubava a VM do Podman. O que muda com a F5:
  - são 5 Postgres e 9 RabbitMQ na suíte, contra 29 e 9;
  - os 6 hosts com broker ainda sobem um RabbitMQ cada.

  Tirar a serialização é decisão da #358, com medida própria.
- **O que a F5 entrega à #358**, no `02` e num comentário na issue:
  - a janela da coleção e a duração da suíte, por rodada, dos dois lados da série;
  - o início e o fim de cada uma das 4 classes de fora, pelo `classes.txt` de cada rodada, para mostrar se elas
    sobrepõem a coleção e quanto;
  - os contêineres por imagem dos dois lados.

  A F5 não propõe o destino das 4.

### D10. Medição: rodada comparável, série e regra de merge (registrada antes da série)

**Por que não há baseline comparável fora da série.** A baseline de orientação acima (b1–b3, `07e2792`) mostra a ordem
de grandeza e a largura da faixa nesta máquina. Pela regra da F2, a comparação é só a série alternada do fechamento,
com os dois lados no mesmo commit.

**A medida de CPU desta máquina** (substitui o `CPU_Speed_Limit`, que é do macOS), amostrada a cada 5 s pelo
`suite-workers.sh`:

- **throttle térmico:** a soma do delta de `core_throttle_total_time_ms` e `package_throttle_total_time_ms` de todas as
  CPUs (`/sys/devices/system/cpu/cpu*/thermal_throttle/`) na janela da rodada, em ms. É o análogo direto do
  `CPU_Speed_Limit`: diz se o processador foi estrangulado por temperatura ou energia;
- **nível:** o maior `cpuinfo_avg_freq` entre as CPUs, sobre `cpuinfo_max_freq` (4,5 GHz), × 100, com o mínimo e a
  mediana da rodada. Ele acompanha a carga (com o governor `powersave`, núcleo ocioso baixa a frequência), e por isso
  **registra e não decide**.

**Rodada comparável** (as duas condições do início ao fim da rodada):

1. **CPU:** **throttle térmico total na janela ≤ 10 000 ms, e nenhum throttle em amostra posterior aos primeiros 30 s da
   rodada.** É o que a baseline de orientação mostra como regime normal desta máquina: 2,8 a 5,6 s, todos na rajada da
   largada. Fora disso, a rodada não conta para a faixa e se repete. O limiar é o mesmo nos dois lados, embora a change
   suba menos contêineres na largada e deva ficar com menos throttle: o critério diz se a máquina estava no regime
   normal, e não premia nenhum lado.
2. **Contêineres:** no `docker events` da janela, só os iniciados pela própria suíte: os `pgvector/pgvector:pg18`,
   `rabbitmq:4.3-management` e `testcontainers/ryuk` da rodada.
   - O número de cada lado é fixo: o da primeira rodada do lado na série (baseline: 29 + 9 + 1; change: o da D1,
     conferido na primeira rodada).
   - O compose de produção de pé é condição fixa (Context). Um start ou die de contêiner dele, ou de qualquer outro, na
     janela tira a rodada da faixa.
3. **APROVADA:** todos os casos verdes. A regra assimétrica continua valendo para o veredito. Uma reprovação com CPU
   fora do critério é **inconclusiva** e se repete; uma reprovação dentro do critério é **reprovação válida**, que para
   a série e vai ao dono.

**A série:**

- **Pares alternados:** (c1 b1), (b2 c2), (c3 b3), com a change no commit do apply e a baseline no worktree destacado
  no mesmo commit da `main`, limpo. O `max_connections` fica no valor final da D8.
- **Mínimo de 3 rodadas comparáveis por lado.** Se faltar, a série continua alternando (b4, c4…) até haver 3 de cada,
  e só por isso. Não se acrescentam rodadas depois de ver o resultado para desfazer uma sobreposição.
- **Ganho afirmado só se as faixas não se sobrepõem:** a rodada comparável mais longa da change fica abaixo da mais
  curta da baseline.
- **Número declarado:** mediana da baseline − mediana da change, com as duas faixas ao lado. Ele vai para o `02`, para
  a comparação com a D4 da #352 ([M] −31,6 s, medido no Mac e só como referência de ordem de grandeza) e para a
  recalibração da D9.
- **Faixas sobrepostas:** a série é inconclusiva e o ganho não é afirmado.
- **Registro por rodada:**
  - duração, janela da `WorkerHostCollection`, casos e veredito;
  - contêineres por imagem;
  - nível de CPU mín./mediana e throttle em ms;
  - load na largada;
  - a comparabilidade, com o motivo quando não for.
- **Nomes:** a lista por classe e caso do `.trx` da primeira rodada aprovada da baseline na série, comparada com cada
  rodada da change. Nenhum nome some; os a mais são só os da `WorkerSharedPostgresTests` e da
  `OwnContainerWorkerInfrastructureFixtureTests`; os pares "com item"/"sem item" continuam com os dois lados.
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
  Buteco.Workers.Tests.csproj                          (<Compile Include …SharedPostgresServer.cs Link=…>)
  Support/
    WorkerSharedPostgres.cs                            (novo: a instância do workers, imagem e migração do AppDbContext)
    ClassDatabase.cs                                   (novo: GetConnectionString() do banco da classe ou do contêiner)
    ContextAdvisoryLocks.cs                            (novo: o pg_locks e o pg_terminate_backend filtrados pelo banco)
    WorkerPostgresFixture.cs                           (banco do template)
    WorkerInfrastructureFixture.cs                     (banco do template + RabbitMQ próprio; UsesOwnContainer)
    OwnContainerWorkerInfrastructureFixture.cs         (novo: contêineres próprios, para as 3 [MCP])
    WorkerHostCollection.cs                            (só o comentário: recalibração, D9)
  WorkerSharedPostgresTests.cs                         (novo: bancos distintos, template, descarte, sufixos, cenários D5)
  OwnContainerWorkerInfrastructureFixtureTests.cs      (novo: a fixture de contêiner próprio não toca o servidor)
  TaskJobConsumerTests.cs                              (CountContextAdvisoryLocksAsync pelo ContextAdvisoryLocks)
  ConversationContextLockFailureTests.cs               (TerminateLockBackendAsync pelo ContextAdvisoryLocks)
  Mcp/McpToolExecutionEndToEndTests.cs, Mcp/McpToolSetResolverTests.cs,
  Mcp/McpToolSetResolverOAuthTests.cs                  ([MCP]: só o tipo da fixture)
scripts/
  tests/test_selecionar_testes.py, tests/selecao-esperada.md
docs/inventario-testes.md, docs/development.md, 02-HISTORICO_E_STATUS.md
```

Nada vai para `libs/` (D13 da #352: `libs/` é de produção). Nenhum `ProjectReference` novo entre apps, e nenhum arquivo
de `apps/workers/src/` muda (os defeitos da D2 e da D4 são temporários e voltam pela cópia com `sha256`).

## Risks / Trade-offs

- **[Uma `[conc]` fica verde por acaso no servidor compartilhado]** → os 6 defeitos da D4, cada um sozinho em 3
  rodadas sem throttle fora da largada. Se a classe passar com o defeito, ela volta ao contêiner próprio, salvo guarda fraco provado na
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
- **[Máquina com throttle térmico frequente]** (notebook) → o critério de CPU da D10, a regra de descarte das rodadas
  filtradas (D4) e a série com mínimo por lado; se a máquina não produzir 3 rodadas comparáveis por lado em tempo
  razoável, a série fica inconclusiva e isso vai ao dono, sem afrouxar o critério depois de começar.
- **[Compose de produção muda de estado durante uma rodada]** → `docker events` e `docker ps` de início e fim; rodada
  fora da faixa, nunca descartada em silêncio.
- **[Três arquivos `[MCP]` tocados]** → uma linha cada, só o tipo da fixture, comportamento igual (contêiner próprio);
  regra da F2.
- **[A `HttpToolEndToEndTests` entra no padrão e o dono contava 5]** → é uma linha de diferença nos dois sentidos (D1);
  aberto na revisão.

## Migration Plan

Só testes. O merge troca o padrão das duas fixtures do workers; reverter é reverter o PR.

## Open Questions

- A `HttpToolEndToEndTests` (`[MCP]` nova da #345, `WorkerInfrastructureFixture`) segue o padrão como a F2 fez com a
  `AgentHttpToolBindingTests` (D1, D6), ou fica com as 3 `[MCP]` anteriores no contêiner próprio? A proposta segue a regra
  da F2.

## Context

**Convenção de leitura.** **[M]** é medido nesta sessão, com o estado ao lado (convenção 22). **[E]** é estimado, com a
conta exposta. Saídas completas, `.trx`, eventos do Podman e amostras de CPU em `~/.cache/buteco-agents/`:
`suites-leves-baseline/` (Etapa 1), `suites-leves-fixo/` (custo fixo isolado), `suites-leves-poc/` (POC, 1ª rodada),
`suites-leves-rodadas/` (série baseline × POC da revisão). Scripts em `~/.cache/buteco-agents/bin/`: `suite-leves.sh`
(cópia do `suite-167.sh`: lock, espera de CPU 100 e load < 8, amostra a cada 5 s, regra assimétrica; acrescenta build
separado e `podman events`), `leves-tempo.py` (corpo × custo fixo), `leves-etapa3.sh` (a cadeia da POC),
`leves-rodadas.sh` (a série alternada) e `leves-diag.sh` (conexões e CPU do servidor compartilhado).

**Estado da máquina.** macOS 12 núcleos / 16 GiB; VM do Podman `applehv` 6 CPUs / 6 GiB; `postgres`, `rabbitmq` e `waha`
do compose **parados** (a suíte não usa). Cada rodada partiu com `CPU_Speed_Limit` = 100 e load de 1 e 5 min < 8, uma
suíte por vez sob o lock, com build antes e `--no-build` na rodada. Quando outra sessão segurava o lock (a baseline da
#341, em 06/12 à tarde), a cadeia esperou.

### O que a medição mudou no objetivo

A pergunta de partida era **trocar contêiner por dublê** onde não tirasse o valor da asserção. A medição desmentiu a
premissa: **no `apps/api`, o contêiner é ~30% do custo fixo de uma classe; os outros ~70% são migração e subida do host
com o anel de chaves**, e os testes B continuam precisando do host, porque afirmam status HTTP, autorização e fio. Um
dublê tiraria o contêiner e a migração, que o **reuso** (banco copiado de um template migrado num servidor compartilhado)
também tira, sem trocar o motor; e só chegaria lá criando portas de produção que a D1 proíbe. **O objetivo passa a ser:
reuso de contêiner primeiro; dublê só onde a infraestrutura não é usada pela asserção** (o RabbitMQ que a classe sobe e
não afirma, a lógica pura presa a um host).

### Baseline (Etapa 1) [M]

`git worktree` destacado em `49d3d66` (a `main` do início, árvore limpa), 06/12/2026 15:49–16:13 -03. Durante a sessão a
`main` foi a `8d20ca1` (#167 mesclada, só código `[MCP]`); cada fatia tira a própria baseline.

| Suíte | Casos | Duração | Contêineres iniciados | CPU mín. / mediana | Veredito |
|---|---|---|---|---|---|
| `apps/api` | 2133 (2132 + 1 ignorado) | **443,2 s** | 186 Postgres + 2 RabbitMQ | 48 / 62 | APROVADA, **`[6 threads]`** (lido do `.trx`) |
| `apps/workers` | 484 | **314,4 s** | 25 Postgres + 25 RabbitMQ | 88 / 100 | APROVADA |
| `apps/inbox` | 362 | 43,6 s | 27 Postgres | 100 / 100 | APROVADA |
| `tests/CrossAppTaskStoreCompatibility` | 10 | 21,5 s | 10 Postgres | 100 / 100 | APROVADA |
| `tests/InboxOrchestratorRoundTrip` | 16 | 53,2 s | 12 Postgres + 6 RabbitMQ | 100 / 100 | APROVADA |
| `tests/ApiConnectorsRoundTrip` | 12 | 36,3 s | 5 Postgres | 100 / 100 | APROVADA |
| **Total** | **3017** | **912 s** | **298** | | |

Build antes, fora da duração: 22 s (api), 6–7 s (cada um dos outros).

### Série baseline × POC do `apps/api` [M]

Três rodadas de cada lado, **alternadas** (b1 p1, p2 b2, b3 p3), em 06/12/2026 das 18:29 às 19:19. Todas sobre o commit
`49d3d66`; a POC é a mesma árvore com os 6 arquivos dela. Regime igual nas seis: build antes e fora da duração
(`--no-build`), compose parado, uma suíte por vez sob o lock, CPU 100 e load < 8 na largada, **6 threads lidas do `.trx`
em todas**. Saída completa (sem `grep`/`head` no cano) em `~/.cache/buteco-agents/suites-leves-rodadas/<rodada>/`.

| Rodada | Lado | Duração | Contêineres (`podman events`) | CPU mín. / mediana | Threads (`.trx`) | Veredito |
|---|---|---|---|---|---|---|
| b1 | baseline | 520,5 s | 186 Postgres + 2 RabbitMQ | 53 / 65 | 6 | APROVADA 2132 + 1 ignorado |
| p1 | POC | 328,7 s | 43 Postgres + 2 RabbitMQ | 65 / 72 | 6 | APROVADA 2132 + 1 ignorado |
| p2 | POC | 326,5 s | 43 Postgres + 2 RabbitMQ | 62 / 91,5 | 6 | APROVADA 2132 + 1 ignorado |
| b2 | baseline | 420,4 s | 186 Postgres + 2 RabbitMQ | 62 / 67 | 6 | APROVADA 2132 + 1 ignorado |
| b3 | baseline | 410,0 s | 186 Postgres + 2 RabbitMQ | 62 / 67 | 6 | APROVADA 2132 + 1 ignorado |
| p3 | POC | 333,7 s | 43 Postgres + 2 RabbitMQ | 62 / 74 | 6 | APROVADA 2132 + 1 ignorado |

**Leitura.**

- **As faixas não se sobrepõem**: POC 326,5–333,7 s; baseline 410,0–520,5 s.
- **Nenhuma rodada ficou em CPU 100 do início ao fim**, e as seis aprovaram. Pela regra assimétrica o verde conta; não
  houve reprovação a julgar.
- **Com CPU comparável, a diferença fica de −76 a −92 s.** São os quatro pares entre b2 e b3 (62 / 67) e p1 e p3
  (62–65 / 72–74): b3 − p3 = 76,3 s, b3 − p1 = 81,3 s, b2 − p3 = 86,7 s, b2 − p1 = 91,7 s. A p2, com a mediana mais alta
  da série (91,5), durou o mesmo que p1 e p3. **Série conclusiva** para a faixa de CPU em que as rodadas ficaram.
- **O que a série não mostra: a POC com CPU baixa.** Nenhuma rodada da POC teve CPU mínima abaixo de 62. A única rodada
  com CPU mínima abaixo disso é a b1 (53 / 65), que também foi a **primeira** da série. Ela largou depois de ~18 min de
  espera do lock, e cache frio é explicação possível (imagem, page cache da VM, JIT), ao lado da CPU mais baixa. Com uma
  rodada só, as duas causas não se separam. Por isso a b1 fica fora da faixa conservadora, e a série não diz nada sobre
  qual dos dois lados sofre mais com CPU baixa.
- **Ganho medido do reuso no `apps/api`: mediana 420,4 → 328,7 s, −91,7 s (−22%)**, faixa conservadora −76 a −92 s;
  contêineres 188 → 45. A rodada isolada de antes (443,2 × 335,1) cai dentro da faixa.
- **O que a série não mede:** a POC sobe o servidor com `max_connections=1000` (risco 13) e não leva ao servidor
  compartilhado as fixtures que montam o próprio Postgres (os 43 que sobram). A F2 completa tira estes também; a parte
  deles é estimada na D4.

**Rodada de diagnóstico da POC [M]** (fora da série, porque o amostrador mexe no regime): `pg_stat_activity` e
`podman stats` do servidor compartilhado a cada 3 s, 82 amostras, em `~/.cache/buteco-agents/suites-leves-rodadas/`
(`pdiag/` e `pdiag-conexoes.txt`). Suíte APROVADA 2132 + 1 ignorado, 315,1 s, CPU 65 / 69, 6 threads, 43 + 2
contêineres. A primeira tentativa não gravou nenhuma amostra, porque o `podman ps` truncava o comando do contêiner. Ficou
guardada em `pdiag-sem-amostra/` e não conta.

| Medida | Pico | p95 | Mediana |
|---|---|---|---|
| Conexões de cliente abertas | **263** | 263 | 186,5 |
| Conexões ativas | 3 | 2 | 1 |
| Bancos com conexão aberta | **145** | 145 | 85,5 |
| CPU do contêiner (`podman stats`) | 55% | 28% | 19% |

**Leitura:**

- **O pico passa do padrão da imagem (100)**: a POC só aprovou porque sobe o servidor com `max_connections=1000`.
- **As conexões ficam ociosas.** Quase nenhuma está ativa, e o número de bancos com conexão só cresce. A POC não fecha
  o pool nem apaga o banco no fim da classe, então cada classe que já terminou deixa conexões penduradas no servidor.
- **A CPU do servidor compartilhado não satura**: um contêiner só fica abaixo de um núcleo na mediana.

Consequências para a F2 (riscos 13 e 14):

- o banco e o pool da classe são desfeitos no fim dela (`ClearPool`, `DROP DATABASE … WITH (FORCE)`);
- o pico é medido de novo nessas condições;
- `max_connections` volta ao padrão se o pico couber em 50, ou o valor escolhido é registrado ao lado do pico.

### Onde o tempo vai [M]

**Custo fixo por classe, isolado** (duas rodadas de uma classe só, CPU 100; "antes do 1º teste" menos o de uma classe
unitária do mesmo projeto, que é o vstest):

| Projeto | Classe medida | Fixo por classe | Postgres pronto | O resto |
|---|---|---|---|---|
| api | `HealthCheckTests` (1 caso, 0,5 s de corpo) | **8,5–9,2 s** | 2,6–2,7 s | **~6 s**: migração, host, anel de chaves |
| workers | `DelegationToolNameSlugifierTests` | **10,0–12,4 s** | 2,7–2,8 s | ~8 s: RabbitMQ subindo em paralelo e migração |
| inbox | `ChannelEndpointsTests` | **4,9–5,7 s** | 2,5–2,8 s | ~2,5 s: migração e host |

**Na suíte inteira** (`leves-tempo.py` sobre o `.trx` e os eventos):

- **`apps/api`**: 6 vagas × 440 s = 2638 vaga-s; os corpos ocupam 811 (**31%**), e **1827 vaga-s passam sem corpo**.
  ~180 fixtures × ~9 s ≈ 1600 vaga-s explicam quase tudo. Do custo fixo, o contêiner é ~30%; migração, host e anel ~70%.
- **`apps/workers`**: 36% da parede sem nenhum corpo rodando. A `WorkerHostCollection` (14 classes em série) é o caminho
  crítico: 271 s de janela, **140 s de corpos e 130 s de intervalo entre uma classe e a próxima** (mediana 10,2 s), que é
  descida e subida de Postgres + RabbitMQ e migração.
- **`apps/inbox`**: 20% da parede sem corpo; a suíte inteira é 42 s.
- **`tests/`**: `rt-crossapp` 19,7 s de parede para **3,8 s de corpos** (um contêiner e uma migração por **método**);
  `rt-inbox` 60% sem corpo; `rt-connectors` 33%.

### Inventário (Etapa 2)

Em `docs/inventario-testes.md` (fora da change, ver abaixo), por classe, com a asserção que decide citada por arquivo e linha. Totais das classes que sobem
contêiner (eixo do **Postgres**, a categoria da classe):

| | A (mantém) | B (armazenamento) | C (transporte) | D (lógica pura) | Total |
|---|---|---|---|---|---|
| `apps/api` | 61 | 104 | 0 | 17 | 182 |
| `apps/workers` | 12 | 12 | 1 | 0 | 25 |
| `apps/inbox` | 8 | 13 | 0 | 5 | 26 |
| `tests/` | 15 | 0 | 0 | 0 | 15 |
| **Total** | **96** | **129** | **1** | **22** | **248** |

**O eixo do RabbitMQ é outro, e é ele que decide o ganho do workers.** A categoria C conta classe cujo motor inteiro é
transporte (só uma, `AgentDelegationExecutionTests`); a maioria das classes do workers que sobem RabbitMQ é A ou B pelo
**Postgres**, e usa o broker só como gatilho de entrada. Por isso o inventário ganhou a tabela "uso do RabbitMQ" do
workers (13 usam, 12 não), e a D4 conta o ganho classe a classe por esse eixo, e não pela coluna C.

Três fatos de produção decidem o destino dos B, mais do que a categoria:

1. **Todo host do `apps/api` precisa de Postgres real antes de qualquer asserção.** O `IdentityKeyRingGate` responde 503
   a toda rota até o anel carregar, e o anel carrega de `identity_keys` sob `pg_advisory_xact_lock` em SQL cru
   (`IdentityKeyRing.cs:129`). Os fluxos de usuário e de aplicação passam pelos stores EF Core do OpenIddict. **Nenhum B
   do api migra sem mudar produção**, e mesmo com as portas o host continua.
2. **No `apps/workers`, toda execução de task passa por `pg_advisory_lock` em SQL cru** (`ConversationContextLock.cs`) e
   por um `PostgresTaskStore` criado dentro do `AgentExecutionService` (`:108`), não injetável. **Mas o RabbitMQ é outra
   história:** 12 das 25 classes nunca usam o broker que a fixture sobe, e em 8 ele é só o gatilho de entrada, enquanto
   `AgentExecutionService.ExecuteAsync` é público.
3. **No `apps/inbox`, `Channel` não tem nenhum item A**, e há precedente de EF Core InMemory
   (`CreateChannelCommandHandlerTests`); mas a migração dos B do inbox saiu do escopo (D8).

### POC do reuso [M]

Descartável, num worktree destacado (`.claude/worktrees/poc-pg-compartilhado`, **nunca commitada**, mantida só como
referência até a F2 começar), ligada por variável de ambiente:

- **api**: a POC do estudo de 19/11/2026 (`933d5ce`, `f2cca8f`), reaplicada sobre `49d3d66`: um Postgres por processo,
  migrações uma vez num banco-template, cada `ApiFactoryFixture` com banco próprio por `CREATE DATABASE … TEMPLATE`; banco
  vazio para quem não migra (`MigratesOnInitialize = false`); o guarda de `pg_locks` da `UserRoleChangeTests` filtrado
  pelo próprio banco. **O servidor da POC sobe com `max_connections=1000`** (o padrão da imagem é 100): é divergência de
  configuração de servidor que a F2 precisa justificar ou desfazer (risco 13).
- **workers**: escrita nesta sessão, no `WorkerInfrastructureFixture`: o mesmo Postgres por processo com template
  (`BUTECO_TESTES_PG_COMPARTILHADO=1`) e o RabbitMQ subindo só no primeiro acesso a `Hostname` ou à porta
  (`BUTECO_TESTES_RABBIT_PREGUICOSO=1`). Os guardas de `pg_locks` da `TaskJobConsumerTests` e o `pg_terminate_backend` da
  `ConversationContextLockFailureTests` filtrados pelo próprio banco. Superfície pública da fixture igual.

| Rodada (1ª, 06/12 tarde) | Duração | Contêineres | CPU mín. / med. | Veredito | Contra a baseline |
|---|---|---|---|---|---|
| api, Postgres compartilhado, 6 threads | 335,1 s | 43 + 2 | 60 / 68 | APROVADA 2132+1 | −108 s numa rodada; a série acima é a que vale |
| api, Postgres compartilhado, 12 threads | 281,0 s | 43 + 2 | 58 / 67 | APROVADA, **1 rodada** | **não decide nada**: o limite da #302 não muda nesta change |
| workers, só RabbitMQ preguiçoso | **279,0 s** | 25 PG + 13 RabbitMQ | 100 / 100 | APROVADA 484 | **−35,4 s**; intervalos da coleção 130 → 46 s |
| workers, Postgres compartilhado + RabbitMQ preguiçoso | **247,4 s** | 1 PG + 13 RabbitMQ | 100 / 100 | APROVADA 484 | **−67,0 s** |

**O −31,6 s do reuso no workers (279,0 → 247,4) é só Postgres.** As duas rodadas sobem os mesmos **13 RabbitMQ, um por
classe que acessa o broker**; o que muda entre elas é 25 Postgres → 1. Nenhuma rodada compartilha RabbitMQ, que exigiria
`RabbitMqOptions.VirtualHost` (mudança de produção, D9) e não é proposto.

Os 43 Postgres que sobram no api são das fixtures que não derivam do contêiner próprio da `ApiFactoryFixture` (as de
migração com `IAsyncLifetime` na classe, a `MigrationPostgresCollection`, as fixtures de MCP, A2A, desativação).

**Achado da POC do workers, por classe** (corpo da classe na rodada preguiçosa menos o da baseline, `.trx` das duas): a
subida do RabbitMQ não some nas classes que usam o broker, ela entra no corpo do primeiro teste. Na
`WorkerHostCollection` (serial, caminho crítico) são 9 classes, **+65,0 s**: `TaskJobConsumer` 6,2,
`AgentDelegationConcurrency` 7,3, `ConversationContextLockFailure` 6,3, `KnowledgeToolExecutionEndToEnd` 7,4,
`AgentDelegationExecution` 7,1, `AgentToolNamespace` 9,2, `HistorySummarization` 7,6, `McpToolExecutionEndToEnd` 7,4,
`PushNotificationEndToEnd` 6,4. Fora dela (em paralelo, fora do caminho crítico): `ChannelContextMessage` 12,0,
`ConversationHistory` 10,0, `TemporalContextMessageInstant` 12,0, `WorkerTests` 10,7. É a base da conta da F1 na D4.

### Estado no nível do servidor (conferido no código, `49d3d66`)

Num servidor compartilhado, o isolamento por banco só vale para o que é **do banco**. Varredura de `apps/`, `libs/` e
`tests/` (código e testes) pelo que é **do servidor**:

| Item do servidor | O que o código faz | Vaza entre bancos? |
|---|---|---|
| Roles (`CREATE/ALTER/DROP ROLE`, `GRANT`, `REVOKE`, `ALTER ROLE … SET`) | Nenhuma ocorrência. Todas as fixtures usam o superusuário de bootstrap `buteco` | Não |
| `ALTER SYSTEM`, `pg_reload_conf`, `ALTER DATABASE … SET` | Nenhuma ocorrência | Não |
| `CREATE EXTENSION` | Só `vector`, pela anotação `HasPostgresExtension` nas migrations `AddKnowledgeFragmentIndex` do api e do workers: é **por banco**, vai no template, e exige superusuário (`AppDbContext.cs:95`), que o servidor compartilhado mantém. O inbox não usa extensão | Não, desde que ninguém toque o `template1` (os bancos vazios das exceções partem dele) |
| Configuração de servidor (`-c`, `postgresql.conf`) | Nenhuma fixture de hoje muda; **a POC muda `max_connections` para 1000** | É do servidor: decisão da F2 (risco 13) |
| Configuração de sessão (`SET`, `set_config`, timeouts) | Só na connection string (`Command Timeout=3` em `ConversationContextLockFailureTests.cs:64` e `RoundTripFixture.cs:346`): é por conexão, e o pool do Npgsql é por connection string, que difere por banco | Não |
| `pg_stat_activity`, `pg_stat_*` | Nenhum teste lê (só o comentário `ConversationContextLockFailureTests.cs:282`, que explica por que não serve) | Não |
| `pg_locks` | Lido por `TaskJobConsumerTests.cs:990` e `UserRoleChangeTests.cs:226`, que contam o servidor inteiro | **Sim**: filtrar por `database` (feito na POC) |
| `pg_terminate_backend` | `ConversationContextLockFailureTests.cs:391`, por chave de lock no servidor inteiro | **Sim**: filtrar por `database`; sem filtro derruba conexão de outra classe (feito na POC) |
| Locks consultivos | `pg_advisory_xact_lock(bigint)` no anel de chaves (`IdentityKeyRing.cs:129`), no catálogo de clientes (`IdentityClientCatalog.cs:59`), na desativação (`UserAdministration.cs:43`) e no bootstrap (`UserBootstrapper.cs:65`); `pg_advisory_lock(int, int)` no contexto do workers (`ConversationContextLock.cs:114`) | Não: a chave do lock consultivo inclui o OID do banco (`pg_locks.database`); dois bancos com a mesma chave não se bloqueiam |
| Contador de transação (`xmin`) | Global no servidor. Os testes usam `xmin` só como token de compare-and-swap (`DebounceRestartAndConcurrencyTests.cs:83`, `DispatchReconciliationTests.cs:186`); nenhum afirma valor numérico | Não |
| Collation e locale | Do banco, copiado do template, que parte do `template1` do mesmo servidor e da mesma imagem: igual ao banco que o `POSTGRES_DB` cria hoje | Não |
| `shared_buffers`, WAL, checkpoint, autovacuum, CPU | Recursos do servidor: acoplamento de **desempenho**, não de estado | Não vaza estado; vira contenção (riscos 14 e 15) |

**O anel de chaves** não depende de nada além do próprio banco: abre transação, toma `pg_advisory_xact_lock(chave)` (por
banco), lê e grava `identity_keys` do mesmo banco, com o "agora" do `TimeProvider` e a cifra da configuração do host.
O template sai **sem** linha em `identity_keys` (só `MigrateAsync`, nenhum host sobe nele), então cada classe cria as
próprias chaves, como hoje.

## Goals / Non-Goals

**Goals:**

- A convenção 5 reescrita com o critério que decide (a asserção depende do motor ou não) e com a regra do reuso
  (servidor compartilhado, banco por classe), sem contornar a regra.
- O inventário completo, com o destino de cada classe, as exceções ao template marcadas, e a lista do que exigiria mudar
  produção, à parte.
- O fatiamento em changes pequenas, **reuso primeiro**, com a prova da convenção 15 onde a infraestrutura de um guarda
  muda.
- A comparação honesta entre "tirar o que a asserção não usa" e reuso, com [M] e [E] separados.

**Non-Goals:**

- Mudar código de produção ou de teste nesta change (as fatias fazem isso).
- Mover qualquer classe A para dublê. **Reuso não é dublê**: classe A vai para servidor compartilhado com as condições da
  D6.
- Migrar B para dublê no `apps/api` e no `apps/inbox` (D8, recusado).
- Criar porta de produção para viabilizar dublê (D9): fica listado, não proposto.
- RabbitMQ compartilhado (exige `RabbitMqOptions.VirtualHost`, D9).
- Mudar o limite de paralelismo do `apps/api` (#302): a série desta change roda com 6 threads.
- O frontend, o `apps/connectors` (já sem contêiner), a camada rápida por `Trait` do estudo de 19/11.

## Decisions

### D1. A nova redação da convenção 5

Texto proposto para o `01` (substitui o item 5 inteiro):

> 5. **Testes contra infraestrutura real; reuso de contêiner antes de dublê; dublê só onde a asserção não usa a
>    infraestrutura.** Rodam contra Postgres e RabbitMQ reais (Testcontainers) **todos os testes cuja asserção depende
>    de comportamento que só o motor tem**: concorrência otimista (`xmin`, token de concorrência) e o que se faz com o
>    conflito; índice único, inclusive parcial, e a recuperação do 23505 (detach e nova busca); `CHECK`, FK (inclusive
>    composta) e cascata; coluna gerada; `jsonb`, owned/JSON e conversões de tipo do Npgsql; `pgvector` e `<=>`; SQL cru
>    e o SQL emitido (ordenação e desempate, `FOR UPDATE`, `SKIP LOCKED`); transação; locks consultivos e o que se lê de
>    `pg_locks`; collation; migrations e espelho de schema; acordo entre apps (convenção 11); e a semântica do broker
>    (ack, nack, redelivery, prefetch, consumidores concorrentes, publisher confirm). Se **um** caso da classe depende
>    disso, a classe inteira fica com o motor de que essa asserção depende; infraestrutura que **nenhum** caso da classe
>    usa (por exemplo, o broker que a fixture sobe e nenhum caso acessa) pode sair pela forma (a) abaixo, e a que algum
>    caso usa, mesmo só como gatilho, fica.
>
>    **Para baratear a suíte, o primeiro recurso é o reuso de contêiner, que não é dublê**: um servidor Postgres por
>    assembly de teste, com **banco próprio por classe**, copiado de um template migrado, nunca dividido com outra
>    classe. Vale também para as classes da lista acima, com cinco condições: (a) nenhum teste altera estado do
>    servidor (roles, configuração, extensão fora do template), e todo teste que lê ou age sobre o servidor
>    (`pg_locks`, `pg_stat_activity`, `pg_terminate_backend`) se restringe ao próprio banco; (b) teste de migration e
>    teste de acordo entre apps que migra do zero **partem do schema vazio** (ou do passo intermediário que escolhem),
>    nunca do template; (c) a classe que afirma concorrência (`xmin`, índice único parcial com detach e nova busca,
>    owned/JSON com token) é provada contra o defeito (convenção 15) na change que muda a fixture dela; (d) o servidor
>    compartilhado mantém a configuração do contêiner que substitui, salvo o que a change justificar com medida; (e) teste
>    que afirma tempo de execução no Postgres (por exemplo `EXPLAIN ANALYZE` abaixo de um limite, como a
>    `IdentityTokenPruneQueryPlanTests`) não divide servidor, porque o cache e o I/O de outros bancos mudam o tempo.
>
>    **Dublê só onde a asserção não usa a infraestrutura**, em três formas e só nelas: (a) a classe que não usa o broker
>    deixa de subi-lo, e a que só o usa como gatilho de entrada chama a entrada pública que o consumidor chamaria (ou um
>    publisher em memória atrás de uma porta **que já existe em produção**), enquanto o caminho do consumidor continua
>    guardado por uma classe com broker real; (b) EF Core InMemory, **só** para entidade sem nenhum item da lista acima
>    e para fluxo sem `ExecuteUpdate`, `ExecuteDelete`, SQL cru ou transação explícita, e a change que acrescentar a uma
>    entidade qualquer item da lista acima move os testes InMemory dessa entidade para o motor real na mesma change; (c)
>    nenhuma infraestrutura, quando a lógica é pura e estava num host por conveniência. **Porta de produção criada só
>    para o teste não é forma aceita** (convenção 2): se o teste precisa dela, fica com o motor real.
>
>    **Todo teste que troca infraestrutura real por dublê é um guarda novo pela convenção 15**: o defeito que a asserção
>    protege é reintroduzido de propósito, o teste com o dublê reprova, e só então a troca fica. Teste que passa com o
>    dublê e com o defeito é regressão de cobertura, e volta ao motor real. Os casos saem com os mesmos nomes, e todo
>    par "com item"/"sem item" continua par.
>
>    Fakes de dependência HTTP externa continuam como estão. Toda mudança de comportamento pede asserção explícita (nunca
>    "processado corretamente" genérico), e todo caso "com item" ganha o par "sem item"/vazio testado.

**Por quê.** "Caminhos principais" não discrimina: o inventário achou classes do caminho principal que só guardam
validação de entrada (B) e classes periféricas que só existem por causa de um índice parcial (A). O que decide se o
dublê tira o valor é **a asserção**. A ordem "reuso antes de dublê" vem da medição: o contêiner é ~30% do custo fixo, e o
reuso tira contêiner e migração mantendo o motor. As condições do reuso vêm da varredura do servidor (Context) e da POC
de 19/11, que achou um guarda (`UserRoleChangeTests`) que contava locks do servidor inteiro.

**Alternativa recusada:** manter o texto e decidir caso a caso nas fatias. É exatamente "contornar em silêncio".

### D2. EF Core InMemory: só sem nenhum item de A

O InMemory não impõe índice único, `CHECK`, FK nem cascata; não tem `xmin`; não executa `ExecuteUpdate`,
`ExecuteDelete`, `FromSql`, `FOR UPDATE` nem transação; compara texto em ordinal, e não pela collation; e não passa
`jsonb` pela normalização do Postgres. **Um teste de B cuja entidade tem um desses itens passa com o defeito** que o item
existe para pegar. A regra fica na convenção para quem escreve teste novo; **nenhuma fatia desta change usa InMemory**
(os candidatos do inbox saíram, D8; os dois do workers ficam com o Postgres, porque com o reuso o banco deles custa a
cópia de um template).

**Alternativa recusada:** SQLite em memória. Impõe FK e único, mas não `xmin`, `jsonb`, `pgvector`, locks consultivos
nem a collation.

### D3. Formas de "tirar o que não é usado"

- **RabbitMQ não usado:** fixture só de Postgres. Nenhuma asserção depende do que não é usado; o compilador acusa a classe
  que usar a propriedade que a fixture não tem.
- **RabbitMQ só como gatilho de entrada:** chamar `AgentExecutionService.ExecuteAsync` direto (público, `:93`).
  **Condição:** o caminho consumidor → serviço continua guardado pela `TaskJobConsumerTests` (A, broker real), e a fatia
  prova isso reintroduzindo um defeito nesse caminho.
- **C (transporte entre serviços):** o publisher em memória atrás do `ITaskJobPublisher`, que despacha para
  `ExecuteAsync` (ou retém, para o "Target nunca consumido").
- **D:** sem fixture, ou no host compartilhado que já existe (`ApiHostCompositionCollection`, `InboxHostCompositionCollection`).
- **Classe A fica com o motor de que a asserção depende e com a infraestrutura que algum caso dela usa**, mesmo só como
  gatilho. A que nenhum caso usa pode sair pela primeira forma acima (é o que a F1 faz com 6 A do workers, D7).
  - **Fica com o broker:** `KnowledgeToolExecutionEndToEndTests`, A por `pgvector`, que usa o RabbitMQ como gatilho.
  - **`IssuerTokenRoundTripTests` e `RoleRoundTripTests`**, do `rt-inbox`, sobem um RabbitMQ que nenhum caso usa e
    poderiam perdê-lo por esta regra. Ficam como estão porque o `rt-inbox` está fora desta trilha (controles mutáveis da
    fixture, D7).
  - É a leitura de "nada de A muda de lugar": A não vai para dublê; só muda de servidor ou deixa de subir o que nenhum
    caso usa.

### D4. Quanto vem de cada lado, com [M] e [E] separados

Conta por classe no workers (D3 e "Achado da POC do workers"): a F1 tira o RabbitMQ de **12 classes que não o usam**
(medido em bloco, com a forma preguiçosa: −35,4 s) e de **4 classes da `WorkerHostCollection` que o usam só como gatilho
ou transporte**: `AgentDelegationExecution` (C) 7,1 s, `AgentToolNamespace` 9,2, `HistorySummarization` 7,6,
`PushNotificationEndToEnd` 6,4 = **30,3 s** de subida no caminho crítico. **Não entram** na conta: as 3 A com
semântica de broker (`TaskJobConsumer`, `AgentDelegationConcurrency`, `ConversationContextLockFailure`), a
`KnowledgeToolExecutionEndToEnd` (A, D3), a `McpToolExecutionEndToEnd` (`[MCP]`), e as 3 de gatilho fora da coleção
(`ChannelContextMessage`, `ConversationHistory`, `TemporalContextMessageInstant`: rodam em paralelo, fora do caminho
crítico, ganho de parede ~0) e a `WorkerTests` (A). **O "até −60 s" da versão anterior somava as 9 classes da coleção,
inclusive as A que ficam; estava errado, e a conta classe a classe dá −30 s [E].**

**Tabela de ganho por fatia, [M] e [E] em colunas separadas.** A parede de cada suíte é independente das outras. Dentro
do workers, F1 e F5 somam, porque a POC mediu uma sobre a outra (314,4 → 279,0 → 247,4).

| Fatia | Suíte | [M] medido | Base do [M] | [E] estimado | Base do [E] |
|---|---|---|---|---|---|
| F1 | `apps/workers` | **−35,4 s, [M] teto** | 1 rodada, CPU 100 / 100: 314,4 → 279,0 s, RabbitMQ preguiçoso | **−30,3 s, somado ao [M]** | subida do broker medida por classe (`.trx`) nas 4 classes de gatilho/transporte da coleção serial |
| F2 | `apps/api` | **−91,7 s** (faixa −76 a −92) | série acima: 3 × 3 alternadas, 6 threads, conclusiva | **−10 a −15 s** | subida dos contêineres que a POC deixou (43 Postgres) |
| F5 | `apps/workers` | **−31,6 s** | 1 rodada, CPU 100 / 100: 279,0 → 247,4 s; só Postgres | — | |
| F3 | `apps/inbox` | — | | −5 a −10 s | 27 Postgres → 1, e sem migração por classe |
| F3 | `tests/` | — | | −5 a −10 s | só a subida de contêiner; as migrations continuam |
| F4 | `apps/api` | — | | −5 a −10 s | 7 classes D sem host ou no host compartilhado |
| F4 | `apps/inbox` | — | | −2 a −5 s | 3 classes D sem contêiner |
| **Total** | | **−158,7 s** | | **−57,3 a −80,3 s** | −216 a −239 s sobre os 912 s da baseline (24–26%) |
| Recusado (D8) | api B → dublê | — | | (−10 a −20 s) | não entra |
| Recusado (D8) | inbox B → dublê | — | | (−5 a −10 s) | não entra |

**De onde vem cada [E]:**

- **F1, −30,3 s: soma ao [M], não é outra estimativa da mesma coisa.**
  - **O que o −35,4 s mede:** a rodada com o RabbitMQ preguiçoso, em que o broker só sobe quando a classe o acessa.
    Nessa rodada, as 4 classes da `WorkerHostCollection` que usam o broker só como gatilho ou transporte ainda o sobem.
    A subida delas saiu do intervalo entre classes e entrou no corpo do primeiro teste; os +7 a +9 s por classe são
    essa subida.
  - **O que a F1 tira a mais:** o broker dessas 4 classes de vez. São `AgentDelegationExecution` (C, publisher em
    memória) 7,1 s, `AgentToolNamespace` 9,2 s, `HistorySummarization` 7,6 s e `PushNotificationEndToEnd` 6,4 s, todas
    chamando `ExecuteAsync` direto. Como a coleção é serial, a subida delas está no caminho crítico. O [E] é supor que
    sai da parede inteira.
  - **Por que o [M] é teto:** a rodada preguiçosa também tirou o broker das 2 classes `[MCP]` que não o usam, e a F1 não
    toca essas duas. A parte delas não foi isolada, então o ganho real da F1 fica abaixo de 35,4 s.
- **F2, −10 a −15 s: a subida dos contêineres que a POC deixou.** Não vem da migração de B para dublê, que saiu do
  escopo (D8). Também não vem de migração poupada: as exceções `[vazio]` continuam migrando, só que num banco vazio do
  servidor compartilhado.
  - **Por que existe:** a POC só levou ao servidor compartilhado as classes da `ApiFactoryFixture`. Sobraram 43
    Postgres: as 5 classes de migration com um contêiner por teste, a `MigrationPostgresCollection`, as fixtures de
    A2A, desativação, `NoProvidersConfigured` e as `[MCP]`.
  - **A conta:** 43 × 2,6–2,7 s de Postgres pronto = 112–116 vaga-s; dividido por 6 vagas, o teto é ~19 s.
  - **Por que fica abaixo do teto:** as `[MCP]` ficam fora da fatia, a `IdentityTokenPruneQueryPlanTests` fica em
    contêiner próprio (D6.6) e nem toda vaga-s vira parede.
- **F3, −10 a −20 s (a versão anterior dizia −20 a −35 s): a queda é toda em `tests/`.**
  - **Por que a estimativa antiga era maior:** era anterior às exceções e supunha os três `tests/` partindo do template,
    sem migração por classe ou por teste.
  - **O que a revisão mudou:**
    - `rt-crossapp` e `rt-connectors` afirmam o acordo entre apps com as migrations reais e são `[vazio]`: as migrations
      continuam, e só sai a subida do contêiner.
    - O `rt-inbox` fica como está: os controles mutáveis da fixture serializariam as 6 classes.
  - **A conta nova:**
    - `rt-crossapp`: 10 → 1 contêiner. Os testes de uma classe rodam em série, e a classe mais longa tem 4 testes: ~3
      subidas, ~8 s, no caminho dela.
    - `rt-connectors`: 5 → 1, classes em paralelo: ~2,6 s.
    - O inbox não mudou de conta: 27 classes com fixo de 4,9–5,7 s cada, das quais ~4 s são contêiner e migração, que o
      template tira.

**A proporção entre os dois eixos.** "Reuso" são F2, F3 e F5; "tirar o não usado e extrair" são F1 e F4. Com a F5 no
escopo:

| Conta | Reuso | Tirar o não usado e extrair | Proporção |
|---|---|---|---|
| Só [M] | 123,3 s | 35,4 s | **78 / 22** |
| [M] + [E] | 143,3–158,3 s | 72,7–80,7 s | **66 / 34** |

As proporções usam os 35,4 s cheios. Como esse número é teto, a parte real de "tirar o não usado" é um pouco menor, e
as duas contas se deslocam a favor do reuso; não foram refeitas. O "~60/40" da versão anterior era [M] + [E] sem a F5 e
com a estimativa antiga do F3. Nas duas contas, o reuso pesa
mais. O eixo do dublê só passa de um quinto quando entram as estimativas.

### D5. A prova por teste migrado e por fixture trocada (convenção 15)

**Por classe que troca infraestrutura por dublê** (F1, F4), na fatia, **antes** de a troca ficar:

1. o defeito é o que a asserção que decide (coluna do inventário) protege, escrito como mudança mínima no código de
   produção, e listado no log do guarda (só ele, nunca um diretório restaurado);
2. com o dublê, a classe **reprova** com o defeito; revertido pela cópia com `sha256` conferido, **passa**;
3. se passar com o defeito, a classe **volta ao motor real** e o caso vai para "O que o apply mudou";
4. os nomes dos casos antes e depois são iguais, e cada par "com item"/"sem item" continua com os dois lados.

Para a F1, um defeito a mais: no caminho consumidor → serviço (`TaskJobConsumer`), que a `TaskJobConsumerTests` tem de
pegar, provando que o caminho que as classes de gatilho deixam de exercitar continua guardado.

**Por classe A de concorrência que muda de fixture** (F1, F2, F3, F5): o mesmo protocolo, com a fixture nova no lugar
do dublê. Mudar o pool de conexões, a ordem de subida ou a carga do servidor pode deixar uma corrida verde por acaso. A
lista, marcada no inventário com **[conc]**, com o defeito que cada uma reintroduz:

| App | Classe | O que a corrida afirma | Fatia |
|---|---|---|---|
| api | `KnowledgeBaseCatalogTests` | índice único parcial da pasta: inserções concorrentes, exatamente uma vence (`Synced.cs:246`) | F2 |
| api | `KnowledgeDocumentCatalogTests` | token de concorrência no `WHERE` (`Concurrency.cs:33`); `FOR UPDATE SKIP LOCKED` | F2 |
| api | `UserEditTests` | 23505 entre a checagem e o update vira 409 (`:131-150`); duas edições concorrentes (`:106-130`) | F2 |
| api | `InvitationCreateTests` | 23505 do índice único de e-mail vira 409 (`:168-190`) | F2 |
| api | `FederatedInvitationConcurrencyTests` | 23505 no vínculo e rollback devolve o convite (`:105-121`) | F2 |
| api | `UserBootstrapWithoutEmailTests` | dois bootstraps concorrentes criam um usuário (`:117-153`), sob lock consultivo | F2 |
| api | `UserRoleChangeTests`, `UserDeactivationRoutesTests` | lock consultivo da desativação; espera vista em `pg_locks` (`UserRoleChangeTests.cs:197-230`) | F2 |
| api | `IdentityTokenPruneConcurrencyTests`, `IdentityKeyRingConcurrencyTests` | lock consultivo preso → ciclo pulado; 4 anéis concorrentes → uma chave de cada uso | F2 |
| workers | `KnowledgeIndexingConcurrencyTests` | concorrência otimista por linhas afetadas (`:112-115`, `:163-167`) | F1 (a fixture muda) e F5 |
| workers | `AgentDelegationConcurrencyTests`, `TaskJobConsumerTests`, `ConversationContextLockFailureTests` | prefetch e slots; `pg_locks` = 0 depois do stop; `pg_terminate_backend` | F5 |
| inbox | `ContactSessionResolverTests`, `InboundMessageOrchestratorTests` | índice parcial + 23505 com detach e nova busca; `xmin` no claim | F3 |
| inbox | `DebounceRestartAndConcurrencyTests`, `DispatchReconciliationTests` | claim por `xmin`: duas instâncias, uma entrega | F3 |

### D6. O reuso para classes A: as condições

1. **Banco próprio por classe, do template, nunca dividido.** A unidade de isolamento continua a classe (a instância da
   fixture); uma fixture compartilhada por coleção (`ApiHostCompositionCollection`) só junta classes D.
2. **Nada vaza pelo servidor.** A varredura do Context é a lista; os dois pontos que vazam (`pg_locks` e
   `pg_terminate_backend`) são filtrados pelo próprio banco e refeitos pela convenção 15 com o cenário do lock de outro
   banco. A fatia repete a varredura sobre a `main` do dia (classe nova pode ter entrado).
3. **Exceções ao template partem do schema vazio**, por regra estrutural e não por lista de memória: o template só é
   alcançável pelo caminho da fixture que migra (`MigratesOnInitialize = true`); o `CreateDatabaseAsync` da
   `MigrationPostgresFixture` e os bancos das classes de acordo entre apps criam banco vazio (`template1`). **Uma classe
   de migration que recebesse o template e chamasse `MigrateAsync(PreviousMigrationId)` faria _down_ e depois _up_, e
   poderia ficar verde testando outro caminho**: por isso a regra é estrutural e tem teste (risco 16). As exceções, no
   inventário:
   - **`apps/api`, schema vazio ou passo intermediário:** as 15 `*MigrationTests` (`AgentBeforeCuration`,
     `AgentDescriptionAndSkills`, `AgentMcpServerAllowedTools`, `EmbeddingMetrics`, `ExecutionMetrics`,
     `ExtendIdentityKeyRetention`, `IdentityIssuer`, `KnowledgeBaseContentMode`, `KnowledgeDocumentEvents`,
     `KnowledgeIndexingRequests`, `LlmEnabledModels`, `McpServerAuthHeaderName` [MCP], `McpServerOAuth` [MCP],
     `RejectionMetrics`, `UserRole`), a `IdentityKeyRingGateTests` (afirma o 503 **antes** de migrar) e as três que
     migram do zero dentro da `MigrationPostgresCollection` (`IdentityTokenPruneConcurrency`, `IdentityKeyRingConcurrency`,
     `IdentityTokenPruneQueryPlan`, que além disso fica em contêiner próprio, D6.6). `EmbeddingMetrics` e `ExecutionMetrics` migram até o fim e poderiam usar o
     template, mas afirmam o resultado da cadeia a partir do zero: ficam fora, para a regra não ter exceção da exceção.
   - **`apps/api`, com template e um cuidado:** `TwoFactorEmergencyResetTests` e `PasswordResetLinkCommandTests`
     apagam a última linha de `__EFMigrationsHistory` no **próprio** banco para afirmar que o comando não migra
     (`TheCommand_DoesNotApplyMigrations`): com banco próprio, isso não toca o template.
   - **`tests/CrossAppTaskStoreCompatibility`:** as 4 classes migram com as migrations **reais** do `apps/api` a partir
     do vazio e leem com o modelo do workers ("fixture montada com o mesmo modelo dos dois lados não provaria nada",
     `EnabledLlmModelsCrossAppCompatibilityTests.cs` doc). **Fora do template**; o reuso aqui é só o servidor (um por
     assembly, banco vazio por teste), e a migração continua por teste.
   - **`tests/ApiConnectorsRoundTrip`:** a fixture migra o api do vazio (`RoundTripFixture.cs:102`). **Fora do
     template**; servidor por assembly, banco vazio por classe.
   - **`tests/InboxOrchestratorRoundTrip`:** migra api e inbox do vazio (`RoundTripFixture.cs:142, 262`) e tem
     controles mutáveis; **fica como está** (sem reuso nesta rodada).
   - **`apps/workers`:** nenhuma classe migra para passo intermediário. Os três espelhos de schema
     (`KnowledgeSchemaMirror`, `EmbeddingMetricsSchemaMirror`, `ExecutionMetricsSchemaMirror`) afirmam o schema **final**,
     que é o conteúdo do template, produzido pelo mesmo `MigrateAsync` do mesmo assembly: **com template**, justificado.
   - **`apps/inbox`:** nenhuma classe migra para passo intermediário; todas com template (imagem `postgres:18`, servidor
     próprio do assembly). A corrida "host antes de migrar" da `InboxFactoryFixture` (inventário, obs. 3) desaparece
     com o banco já migrado; a fatia registra.
4. **Concorrência provada contra o defeito** (D5, segunda parte).
5. **Configuração do servidor igual à do contêiner que ele substitui**, salvo o medido.
   - Cada classe fecha o próprio pool (`NpgsqlConnection.ClearPool` da connection string dela) e apaga o próprio banco
     (`DROP DATABASE … WITH (FORCE)`) no fim. A POC não faz isso: chegou a 263 conexões abertas em 145 bancos, com no
     máximo 3 ativas (risco 13).
   - Depois disso o pico é medido de novo, numa rodada à parte com o amostrador. `max_connections` é fixado por esse
     pico com folga declarada (o pico e a folga escritos ao lado do valor), **preferindo o padrão da imagem (100)**,
     que vale quando o pico couber em 50.
   - **1000 não é aceito como valor final sem a medida que o justifique.**
6. **Teste que afirma tempo de execução no Postgres não divide servidor.** A `IdentityTokenPruneQueryPlanTests` afirma
   `EXPLAIN (ANALYZE, BUFFERS)` < 100 ms com 150 mil tokens (`:93`), e o tempo depende do cache e do I/O do servidor,
   que outros bancos disputam.
   - **Decisão: fica em contêiner próprio.** Sai da `MigrationPostgresCollection` quando a F2 levar a coleção ao
     servidor compartilhado, e ganha uma fixture só dela, com banco vazio, como hoje.
   - **Por que não provar a estabilidade no servidor compartilhado:** o teste só roda com `BUTECO_MEDICAO=1`. Na suíte
     padrão ele é pulado, então o reuso não ganharia nada; a prova pediria rodadas repetidas sob carga, sem retorno.
   - Registrado no inventário.

### D7. Fatias, reuso primeiro

Cada fatia é change própria, com issue própria (convenção 23), baseline e fechamento completos do que toca, sobre a
`main` do dia, e o modelo da seção 3 do `tasks.md`. **Nenhuma move classe A para dublê. Nenhuma toca classe `[MCP]`**
(D10).

- **F1 — `apps/workers`: tirar o RabbitMQ que a asserção não usa.** Menor risco: a maior parte é tirar o que não é usado,
  que o compilador guarda. Sem mudança de produção.
  - Fixture só de Postgres, **explícita por classe** (não preguiçosa: a POC mostrou que a subida preguiçosa entra no
    corpo do primeiro teste, e há classes com prazo), para as 10 classes não `[MCP]` que não usam o broker:
    `KnowledgeIndexing`, `KnowledgeIndexingConcurrency`, `KnowledgeIndexingZeroFragmentGuard`, `KnowledgeToolSetResolver`,
    `KnowledgeSchemaMirror`, `EmbeddingMetricsSchemaMirror`, `ExecutionMetricsSchemaMirror`, `EmbeddingIndexConsistency`,
    `NonTerminalTaskDetector`, `DelegationToolNameSlugifier`.
  - Gatilho → `ExecuteAsync` direto, nas 3 B da coleção (`AgentToolNamespace`, `HistorySummarization`,
    `PushNotificationEndToEnd`) e, fora dela, `ChannelContextMessage`, `ConversationHistory`,
    `TemporalContextMessageInstant` (sem ganho de parede; entram pela coerência e porque cada uma deixa de subir um
    broker em paralelo).
  - C: `AgentDelegationExecutionTests` com publisher em memória.
  - **As 12 A do workers:**
    - 6 não usam o broker e perdem só ele, ficando com o Postgres real: `KnowledgeIndexing`,
      `KnowledgeIndexingConcurrency`, `KnowledgeToolSetResolver` e os três espelhos de schema.
    - 5 usam o broker e ficam com tudo: `TaskJobConsumer`, `AgentDelegationConcurrency`,
      `ConversationContextLockFailure`, `WorkerTests` e `KnowledgeToolExecutionEndToEnd` (gatilho, D3).
    - 1 é `[MCP]` e fica fora: `McpToolSetResolver`.
  - **Ficam com tudo também** as demais `[MCP]`.
  - Ganho: [M] −35 s + [E] −30 s.
- **F2 — `apps/api`: Postgres compartilhado com template.** Maior ganho. Condições da D6.
  - A `ApiFactoryFixture` e as fixtures que montam o próprio Postgres (`AgentDeactivation`, `AgentProviderRejection`,
    `A2ATaskLifecycle` no Postgres, `NoProvidersConfigured`) passam a pedir banco ao servidor do processo; banco vazio
    para `MigratesOnInitialize = false`.
  - As 5 classes de migration com `IAsyncLifetime` na classe (um contêiner por **teste**, ~19) e a
    `MigrationPostgresCollection` usam o mesmo servidor, com **banco vazio** por teste (D6.3).
  - Os guardas que leem o servidor (`UserRoleChangeTests`, e os que a varredura da `main` do dia achar) filtrados pelo
    banco e refeitos pela convenção 15; as A de concorrência provadas contra o defeito.
  - Pool fechado e banco apagado no fim de cada classe; o pico medido de novo e `max_connections` fixado por ele,
    preferindo o padrão (D6.5; a POC não fecha nada e chegou a 263 conexões em 145 bancos).
  - `IdentityTokenPruneQueryPlanTests` em contêiner próprio (D6.6).
  - A fixture do servidor compartilhado nasce em `tests/Shared/` e entra no projeto de teste do api por arquivo
    vinculado (D13).
  - **6 threads.** A recalibração da #302 fica para o gatilho do `02`, fora desta trilha.
  - Ganho: a série medida (D4) + [E] −10 a −15 s da subida dos 43 contêineres que a POC deixou (D4).
- **F3 — `apps/inbox` e `tests/`: reuso, com as exceções de migração e de acordo.**
  - inbox: servidor `postgres:18` por assembly, banco do template por classe (27 → 1 contêiner + 0 migrações por classe).
  - `rt-crossapp`: servidor por assembly, **banco vazio por teste** (10 contêineres → 1; as 10 migrações continuam). O
    `TheMirrorMigration_HasTheSameSeedAsTheApiOne` (D embutido) sai para classe sem fixture (F4).
  - `rt-connectors`: servidor por assembly, **banco vazio por classe** (5 → 1; a migração por classe continua).
    `IssuerTokenRoundTripTests.cs:63` não enfraquece, porque o host e o banco continuam por classe.
  - `rt-inbox`: fica (controles mutáveis da fixture serializariam as 6 classes).
  - Mesmo arquivo de `tests/Shared/` (D13), com a imagem `postgres:18` no inbox.
  - Ganho: [E] inbox −5 a −10 s; `tests/` −5 a −10 s (D4 explica a queda em relação à versão anterior).
- **F4 — extração das classes D**, onde a F2/F3 não as tiver absorvido. Sem mudança de produção.
  - `apps/api`, sem host: `IdentityTokenLifetimesTests` (compor as opções, como `TokenEntryStorageHandlerTests`),
    `UserStatusConversionTests` (o conversor pelo modelo), `AgentCardSecuritySchemeTests` (o montador do card).
  - `apps/api`, no host compartilhado (`ApiHostCompositionCollection`): `CorsTests`, `HealthCheckTests`,
    `NginxNavigationEndpointsWithoutProviderTests`, `ServiceTokenDelegatingHandlerTests` (o unitário pediria interface
    no emissor, D9).
  - `apps/api`, não usado: `AgentCardEndpointTests` troca a `A2ATaskLifecycleFixture` (Postgres + RabbitMQ) pela
    `ApiFactoryFixture`; o broker não é usado (é B; não é dublê, é tirar o não usado).
  - `apps/inbox`, sem contêiner: `IssuerTokenSchemeSelectionTests`, `IssuerTokenStartupValidationTests`,
    `FixtureIssuerKeysWaitTests` (3 Postgres só para a espera das chaves).
  - `tests/`: `EnabledLlmModelsCrossAppCompatibilityTests.TheMirrorMigration_HasTheSameSeedAsTheApiOne`.
  - **Ficam, com motivo:** `FederatedClientWithoutProvider`, `FederatedProviderHanging`, `FederatedNoProvider` (o gate
    exige o anel do Postgres: só com porta, D9); `NginxNavigationEndpointsTests` (host com provedor federado; não há
    coleção compartilhada desse host, e criar uma por uma classe não vale); `NginxRouteCoverageTests` e
    `RouteDeclarationValidationTests` no api, `NginxRouteCoverageTests` no inbox (já no host compartilhado);
    `DebounceMessageInstantTests` (o método é privado, D9); as 4 D `[MCP]`.
  - Ganho: [E] −5 a −10 s no api, −2 a −5 s no inbox. **Vale além da velocidade**: tira lógica pura de um host que
    esconde o que o teste afirma.
- **F5 — `apps/workers`: Postgres compartilhado com template.** **No escopo, logo depois da F2** (decisão do dono), porque
  usa a fixture que a F2 cria. A POC mediu −31,6 s sobre o RabbitMQ preguiçoso.
  - O `WorkerInfrastructureFixture` passa a pedir banco ao servidor do processo, pelo arquivo de `tests/Shared/` (D13).
    O template é migrado pelo `MigrateAsync` do próprio workers. Superfície pública da fixture igual.
  - Revalidação pela convenção 15 dos guardas que leem o servidor: `ConversationContextLockFailureTests`
    (`pg_terminate_backend`) e `TaskJobConsumerTests` (`pg_locks`), filtrados pelo próprio banco.
  - As A de concorrência do workers provadas contra o defeito (D5).
  - Pool fechado, banco apagado e `max_connections` pelo pico medido (D6.5).
  - Nenhuma classe sai da `WorkerHostCollection` nesta fatia.
  - Ganho: [M] −31,6 s.

**Ordem de execução: F1 → F2 → F5 → F3 → F4.** Os rótulos não mudam; F5 só roda depois da F2.

- **F1** é a de menor risco por construção e mede o eixo RabbitMQ isolado.
- **F2** é a de maior ganho e cria o molde do reuso e o arquivo de `tests/Shared/`.
- **F5** é o segundo consumidor desse arquivo e o maior [M] depois da F2.
- **F3** repete o molde onde a suíte é curta e as exceções de acordo pesam mais.
- **F4** é coerência, e pode reaproveitar o host compartilhado que a F2 tiver barateado.

### D13. A fixture do servidor compartilhado entre `apps/api` e `apps/workers` (e depois inbox e `tests/`)

A F2 e a F5 precisam do mesmo código: o servidor por processo, o template migrado uma vez, o banco por classe com nome
único, o banco vazio das exceções, o fechamento do pool e do banco no fim, e o `max_connections` medido. O `01` proíbe
`ProjectReference` cruzado entre apps (Visão geral) e pede 2–3 consumidores reais antes de extrair código compartilhado
(convenção 2).

**Decisão: arquivo vinculado em `tests/Shared/`**, por `<Compile Include … Link>`.

- **É o precedente do repositório:** o `tests/Shared/NginxRouting.cs` já entra nos testes do api, do inbox e do
  connectors assim (#268), e o `tests/ApiConnectorsRoundTrip.Tests` vincula arquivos de teste do connectors.
- **Não referencia nenhum app.** Recebe a imagem (`pgvector/pgvector:pg18` no api e no workers, `postgres:18` no inbox),
  o delegado que migra o template com o `DbContext` do próprio app, e as opções de servidor. Cada app continua dono do
  próprio schema, das próprias exceções `[vazio]` e dos próprios guardas.
- **Tem consumidores reais em sequência:** api (F2), workers (F5), inbox e dois `tests/` (F3). O segundo chega na fatia
  seguinte à que cria o arquivo, o que satisfaz a convenção 2.

**Alternativas recusadas:**

- **Duplicação consciente (uma cópia por app):** as garantias que o arquivo carrega são exatamente as que não podem
  derivar: o banco nunca dividido, o template alcançável só pelo caminho que migra, e o pool e o banco desfeitos no fim.
  Uma correção numa cópia deixaria a outra vazando entre bancos. É o mesmo argumento do `NginxRouting.cs`: três cópias
  derivariam.
- **Lib de teste** (em `libs/`, ou um projeto de teste novo referenciado pelos dois):
  - `libs/` é para código de produção. As duas que existem, `ProviderCatalog` e `OutboundDestinations`, nasceram de
    consumidores de produção.
  - Um projeto de suporte de teste referenciado por api e workers seria um `ProjectReference` comum a dois apps por
    causa de um arquivo só.
  - O arquivo vinculado dá o mesmo resultado sem projeto novo e sem referência.

### D8. Recusado: migrar B para dublê no `apps/api` e no `apps/inbox` (as antigas F2 e F3)

**Fora do escopo**, por duas razões medidas e uma de regra:

1. **O ganho estimado é pequeno**: [E] −10 a −20 s no api e −5 a −10 s no inbox, na suíte de hoje; com o reuso (F2,
   F3) o que um B economizaria é a cópia de um banco template.
2. **Quase sempre exigiria porta de produção** (os 104 B do api passam pelo anel do Postgres e pelos stores EF do
   OpenIddict; 7 dos 13 B do inbox pedem porta), que a D1 proíbe.
3. **Os 6 B do inbox que aceitariam EF InMemory** (`Channel`) estão atrás de rotas HTTP, e o risco de o fluxo alcançar
   `Contact` ou `PendingDispatch` (índice único, `xmin`, owned/JSON) é exatamente o que a D2 existe para evitar, por
   ganho de segundos.

As **22 classes D continuam** (F4): extraí-las tem valor além da velocidade.

### D9. O que exigiria mudar produção (mudança de arquitetura, não de teste)

Nenhuma é proposta; ficam como item em aberto no `02`, com gatilho (convenção 2: consumidor real que não seja o teste).

| App | Mudança | Quem destravaria |
|---|---|---|
| api | porta do armazenamento do anel de chaves (hoje `IdentityKeyRing` lê `identity_keys` sob lock consultivo) | todo B e D com host (≈110 classes) |
| api | stores do OpenIddict em memória (applications, authorizations, tokens, scopes) | B de `Users/`, `Identity/`, `ExternalApplications/` |
| api | portas por agregado: `Agent`, `McpServer`, `KnowledgeBase`/`KnowledgeDocument`, `User`/links/2 etapas, `LoginThrottleStore`, `ExternalApplication`, modelos habilitados, `TaskRejection`, task store | os 104 B, cada um com a sua |
| api | interface para o `ServiceAccessTokenIssuer` (`sealed`) | `ServiceTokenDelegatingHandlerTests` como unitário |
| workers | `ITaskStore` injetável no `AgentExecutionService` (hoje `new PostgresTaskStore`) e porta para o `ConversationContextLock` | os B de execução |
| workers | porta de leitura de catálogo para os resolvedores (hoje recebem `AppDbContext`); porta da indexação | `AgentToolNamespace`, `EmbeddingIndexConsistency`, `ZeroFragmentGuard`, resolvedores |
| workers | `ExtractChannelContext` e `ExtractMessageInstant` (privados) promovidos | casos D de `ChannelContextMessage` e `TemporalContextMessageInstant` |
| inbox | portas para os handlers de consulta (contatos, sessões, mensagens), o sweep e o `DispatchOutcomeProcessor` | os 7 B com porta |
| inbox | `BuildSendMessageRequest` (privado) extraído | `DebounceMessageInstantTests` |
| workers, api | `RabbitMqOptions.VirtualHost` | RabbitMQ compartilhado por vhost |

### D10. Interseção com a frente das Ferramentas (#340–#349)

Nenhum arquivo desta change é dessa frente. As fatias:

- **excluem** as classes `[MCP]` do inventário (21 no api, 3 no workers, `McpServerCrossAppCompatibilityTests` em
  `tests/`) e as que a #167 acrescentou depois da baseline (`McpFailureReasonWireAgreementTests`,
  `McpSavedCredentialRawSocketTests`, `McpServerSavedCredentialRecheckTests`), até a frente fechar. **Exceção
  estrutural:** a F2 e a F3 mudam fixtures de que classes `[MCP]` também derivam (`ApiFactoryFixture`, e no `rt-crossapp`
  o servidor da `McpServerCrossAppCompatibilityTests`). A fatia escolhe, na hora, entre manter a classe `[MCP]` na
  fixture antiga (opt-in do reuso por classe) ou esperar a frente; nunca a migra sem registrar;
- **F1 toca o `WorkerInfrastructureFixture`**, que a #345 vai usar em classes novas. A superfície pública não muda; a
  fixture só de Postgres é aditiva;
- **F2 toca o `ApiFactoryFixture`**, que as classes novas da #342–#344 herdam. A mudança é interna à fixture.

Regra para as fatias: baseline sobre a `main` do dia, e conferir na hora as branches abertas da frente (hoje
`refactor/341-autenticacao-de-saida-compartilhada`, que só tem a change em `openspec/`).

### D11. O que entra no `02` e no `docs/development.md`

- **`02`, entrada da change:** o novo objetivo (reuso primeiro) e por que mudou; a baseline (com o estado); a série
  baseline × POC do api; a decomposição da D4 com [M] e [E] separados; a recusa da D8; a decisão de não criar portas; e
  a linha "`apps/api`: N rodadas, M inconclusivas, 6 threads" da série.
- **`02`, itens em aberto:** "portas para dublê de B" (aguardando gatilho: um consumidor de produção real); "#61 antes
  de mexer na `DebounceSweepServiceTests`"; "classes de host do workers fora da `WorkerHostCollection`"
  (`ChannelContextMessage`, `ConversationHistory`, `TemporalContextMessageInstant`, `WorkerTests`: contradizem a doc da
  coleção, achado do inventário, vira issue).
- **`docs/development.md`, "Rodar os testes":** a régua da convenção 5 na forma de quem escreve um teste novo (reuso
  primeiro, banco próprio, exceções ao template, as três formas de "tirar o não usado", a proibição da porta) e onde está
  o inventário.

### D12. O nome da change

`suites-dotnet-mais-leves` **continua servindo**: nomeia o resultado (suítes mais leves), não o meio, e o meio é o que
mudou. O que dizia "dublê" era o **título** (do proposal e da issue), e ele muda para "reuso de contêiner primeiro; dublê
só onde a asserção não usa a infraestrutura". Se o dono preferir o meio no nome, a sugestão é
`reuso-de-conteiner-nas-suites-dotnet`. **Decidido na revisão: o nome fica.**

### D14. O inventário sai da change e vira `docs/inventario-testes.md`

O inventário nasceu como artefato da change, mas não é registro congelado da decisão. As fatias (#353–#357) vão
atualizar o destino das classes que mudam, e cada classe nova com contêiner entra nele pela asserção dela (convenção
5). Dentro da change, ele iria para `openspec/changes/archive/` no archive, que é registro histórico congelado (o
`check-docs.py` nem o varre), e cada atualização de fatia teria de editar um arquivo arquivado ou abrir uma cópia nova.

Em `docs/`, ele é documentação viva: o `docs/development.md` aponta para ele, o `docs/README.md` o lista, e o
`check-docs.py` confere os links. Foi movido com `git mv` (histórico preservado). As decisões D1 a D13 continuam no
design, que vai para o archive. O inventário cita "design, Dn" como origem, e o cabeçalho dele diz onde o design fica.

**Alternativa recusada:** deixar o inventário na change e copiar para `docs/` só no archive. Daria duas cópias durante
a revisão, e a primeira fatia já editaria a de `docs/`.

### Árvore do que muda

Nesta change (só texto):

```
01-ARQUITETURA_E_CONVENCOES.md          convenção 5 (D1); remissão na 15
02-HISTORICO_E_STATUS.md                entrada e itens em aberto (D11)
docs/development.md                     "Rodar os testes"
docs/inventario-testes.md               o inventário, movido da change (D14)
docs/README.md                          a entrada do inventário
openspec/specs/test-infrastructure/     nova (sync do archive)
```

Nas fatias (cada uma em change própria):

```
tests/Shared/                                      F2: fixture do servidor compartilhado, vinculada (D13); F5 e F3 a vinculam
apps/workers/tests/Buteco.Workers.Tests/Support/   F1: fixture só de Postgres; publisher em memória. F5: servidor compartilhado
apps/workers/tests/Buteco.Workers.Tests/**         F1: fixture e gatilho de 17 classes
apps/api/tests/Buteco.Api.Tests/Support/           F2: servidor compartilhado, template, banco vazio das exceções
apps/api/tests/Buteco.Api.Tests/**                 F2: guardas filtrados; 5 classes de migration; F4: 8 classes
apps/inbox/tests/Buteco.Inbox.Tests/Support/       F3: servidor compartilhado
apps/inbox/tests/Buteco.Inbox.Tests/**             F4: 3 classes
tests/CrossAppTaskStoreCompatibility.Tests/        F3: servidor por assembly, banco vazio; F4: 1 caso
tests/ApiConnectorsRoundTrip.Tests/                F3: servidor por assembly, banco vazio
```

Nada em `libs/`, nada em `apps/*/src`.

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10).

1. **[Teste migrado para dublê passa com o defeito]** → requisito "Teste migrado para dublê prova que pega o defeito" e a
   tarefa da D5 por classe, com o log do defeito, da reprovação e da reversão.
2. **[EF InMemory diverge do Postgres numa entidade com item A]** → requisito "Dublê só nas formas aceitas", cenário da
   entidade com item A. Nesta rodada nenhuma fatia usa InMemory (D2); fica para teste novo.
3. **[O caminho consumidor → serviço deixa de ser exercitado pelas classes de gatilho e pela C]** → a
   `TaskJobConsumerTests` fica A, e a F1 reintroduz um defeito na entrega do consumidor ao serviço e a vê reprovar
   (cenário "Transporte trocado só com o caminho do consumidor guardado").
4. **[Servidor compartilhado faz um guarda de `pg_locks` ou `pg_terminate_backend` olhar outra classe]** → requisito
   "Reuso de servidor isola por banco", cenários do lock de outro banco e do término de conexão.
5. **[Uma classe da fixture só de Postgres passa a precisar do broker]** → não é testável por cenário: a fixture não
   tem a propriedade `RabbitMq`, e o compilador recusa. Justificado aqui.
6. **[Template desatualizado em relação às migrations]** → o template é migrado no início do processo pelo mesmo
   assembly; não há versão a desatualizar entre execuções. Justificado; a suíte completa no fechamento confirma.
7. **[Par "com item"/"sem item" perdido]** → requisito do par e comparação por nome na fatia.
8. **[O ganho não aparece, ou é ruído de CPU]** → o fechamento de cada fatia compara duração com a baseline da fatia, com
   CPU mínima e mediana e o veredito assimétrico, em rodadas alternadas; a mediana abaixo de 55 é registrada como
   estrangulada (#307), e série inconclusiva é dita como tal.
9. **[Conflito com a frente das Ferramentas]** → D10; baseline sobre a `main` do dia e exclusão `[MCP]` em toda fatia.
10. **[Classificação errada do inventário, por leitura estática]** → o inventário é hipótese até a fatia; a D5 decide, e
    o erro vira registro, não troca.
11. **[Estado do servidor vaza entre bancos]** (role, configuração, extensão fora do template, `pg_stat`) → hoje a
    varredura do Context não acha nenhum (só os dois guardas do risco 4). Cenário "Estado do servidor não é alterado por
    teste": a fatia de reuso repete a varredura na `main` do dia e no fechamento, e todo achado novo ganha filtro ou sai
    do servidor compartilhado. Um teste automático que varresse o código por `ALTER SYSTEM` afirmaria a própria lista
    (convenção 15, sexta forma); a varredura fica como passo da fatia, com a saída guardada.
12. **[Lock consultivo do anel de chaves depender de algo além do banco]** → conferido no código (Context): lock por
    banco, `identity_keys` do mesmo banco, relógio e cifra do host. Cenário "Lock de outra classe não satisfaz o
    guarda": dois bancos com a mesma chave não se bloqueiam (o guarda da F2 segura a chave do anel num banco e sobe o host
    no outro, que carrega sem esperar).
13. **[Esgotamento de `max_connections` com várias classes num servidor só]** → falha alto e nunca verde (erro 53300 no
    `Open`), então não há risco de cobertura, só de suíte vermelha. A POC escondeu o risco subindo o servidor com
    `max_connections=1000`. **A rodada de diagnóstico mediu pico de 263 conexões em 145 bancos, até 3 ativas** (Context,
    "Rodada de diagnóstico"): o padrão da imagem (100) não comportaria a POC como está. A causa são pools e bancos de
    classes já terminadas, que ficam abertos. A F2 desfaz banco e pool no fim de cada classe e mede de novo. Cenário "O
    servidor compartilhado mantém a configuração": a F2 usa o padrão quando o pico medido couber com folga (metade), ou
    registra o valor escolhido com o pico medido ao lado.
14. **[Contenção de CPU num contêiner único]** → todos os bancos dividem os processos de fundo de um servidor
    (checkpointer, WAL, autovacuum). Os casos sensíveis a tempo são os de prazo (`DelegationTimeout_*`, os de `Command
    Timeout=3`, o `IdentityTokenPruneQueryPlanTests`, que afirma < 100 ms e só roda com `BUTECO_MEDICAO=1`). Cenário: o
    fechamento da fatia roda a suíte em rodadas alternadas com a baseline (como esta change fez) e compara a duração das
    classes de prazo; reprovação por tempo com CPU 100 é reprovação válida e trava a fatia. A CPU do contêiner
    compartilhado, medida na rodada de diagnóstico: mediana 19%, p95 28%, pico 55% de um núcleo; não satura.
15. **[Corrida verde por acaso depois da troca de fixture]** → D5, segunda parte: as A de concorrência provadas contra o
    defeito na fatia que muda a fixture delas (cenário "Concorrência provada na troca de fixture").
16. **[Exceção esquecida fora do template]** → regra estrutural da D6.3, com dois cenários: "Banco de migration parte
    vazio" (um teste da própria fixture afirma que o banco entregue para migration não tem `__EFMigrationsHistory`) e a
    `IdentityKeyRingGateTests`, que reprova se receber banco migrado (a POC achou isso na 1ª rodada). O inventário marca
    as exceções, e o fechamento compara a lista de classes que recebem banco vazio com a do inventário.

**Trade-off assumido:** os B do api ficam com o motor real para sempre nesta régua, ou até haver porta de produção por
outro motivo. O custo é o host por classe, que nenhum dos dois caminhos tira.

## Migration Plan

Só texto nesta change; nada a reverter em produção. As fatias saem uma por vez, na ordem F1 → F2 → F5 → F3 → F4, cada
uma revertível por si; uma fatia que deixar a suíte vermelha (de forma válida) volta inteira.

## Open Questions

1. **Issues** (`rascunhos/issue.md` e as das fatias F1, F2, F5, F3, F4): crio quando você aprovar o texto.

Resolvidas na revisão: a F5 entra no escopo, depois da F2; o nome `suites-dotnet-mais-leves` fica.

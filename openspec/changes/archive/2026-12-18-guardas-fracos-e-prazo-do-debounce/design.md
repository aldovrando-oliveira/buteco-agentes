## Context

A #381 (seção 3) e o comentário de 15/12/2026 nela listam quatro casos fracos achados pelos guardas da F2 (#354), da F5
(#355) e da F3 (#356). Os três primeiros passam com o defeito que deveriam pegar. O quarto, com o defeito, entra em laço
e só termina pelo `--blame-hang-timeout`. O `02-HISTORICO_E_STATUS.md` tem um item em aberto para cada um.

A change roda na branch `test/387-guardas-fracos-e-prazo-do-debounce`, no worktree
`.claude/worktrees/guardas-fracos-e-prazo-do-debounce`. A baseline e a reprovação de hoje rodaram em
`.claude/worktrees/387-baseline`, destacado em `19bde81` (= `origin/main`, merge do PR #394).

**Baseline** (`scripts/medicao/suite.sh --ignorado-reprova <387-baseline> <saida>/baseline build-api api build-workers
workers build-inbox inbox`, saída em `~/.cache/buteco-agents/guardas-fracos-e-prazo-do-debounce/baseline/`, 18/12/2026):
código 0.

| Suíte | Contagem | Duração | Contêineres | CPU mín. / mediana |
|---|---|---|---|---|
| `api` | 2644/2644, 0 ignorados | 392,4 s | 25 `pgvector:pg18`, 1 `rabbitmq` | 32 / 67 |
| `workers` | 584/584, 0 ignorados | 194,3 s | 1 `pgvector:pg18`, 9 `rabbitmq` | 97 / 100 |
| `inbox` | 371/371, 0 ignorados | 35,6 s | 1 `postgres:18` | 100 / 100 |

A CPU baixa do `api` não invalida uma rodada verde (regra assimétrica). O `nomes.txt` tem 3599 resultados, 17 deles das
quatro classes desta change.

**Reprodução na `main` de hoje** (`guarda.py`, tabela em `rascunhos/reproducao.json`, saída em
`…/reproducao/r-a` a `r-d`, no `387-baseline`, 18/12/2026):

| | Caso | Com o defeito | Revertido |
|---|---|---|---|
| r-a | `TwoConcurrentSweeps_PublishEachRequestExactlyOnce` | passou 3/3 válidas | 3/3 verde |
| r-b | `StopAsync_WithTwoExecutionsInFlight_…` | passou 3/3 válidas | 3/3 verde |
| r-c | `FindOrCreateSessionAsync_ConcurrentCallsSamePair_…` | passou 3/3 válidas | 3/3 verde |
| r-d | `SecondAndThirdMessages_WhileFirstIsDispatching_…` | **travou** em 4 de 4 rodadas (1 descartada por CPU 88). O testhost foi morto no prazo de 240 s, e o caso ficou sem resultado (rodada `VAZIA`, caso ausente) | 3/3 verde, 18 a 20 s |

O prazo do r-d veio de um invólucro do `rodada.sh` fora do git (`rascunhos/rodada-com-prazo.py`, pelo `MEDICAO_RODADA`).
Ele mata só o `testhost`, e o `suite.sh` termina e grava o estado. Não é `--blame-hang-timeout`: não muda o comando do
teste. O tempo limite versionado em toda chamada à VM é a #393.

## Goals / Non-Goals

**Goals:**

- Cada um dos três guardas fracos passa a reprovar com o próprio defeito, 3/3, CPU 100.
- O caso do debounce reprova, com o próprio nome, dentro da rodada.
- Nenhum nome de caso muda. A única diferença de nomes contra a baseline é o caso novo do inbox.

**Non-Goals:**

- Código de produção. Nenhuma linha de `apps/*/src` muda.
- Fixtures. Nenhuma muda, e o número de contêineres por suíte também não.
- Outras variantes dos defeitos (por exemplo `FOR UPDATE` sem o `SKIP LOCKED`). Ficam de fora, salvo o que a D1 cobre
  de graça pelo prazo do portão.
- O tempo limite das chamadas à VM nos roteiros (#393).

## Decisions

### Árvore dos arquivos tocados

```
apps/
├── api/tests/Buteco.Api.Tests/
│   ├── Knowledge/KnowledgeDocumentCatalogTests.IndexingDispatch.cs   (D1: o caso a)
│   └── Support/FakeKnowledgeIndexingJobPublisher.cs                  (D1: o gancho BeforePublish)
├── workers/tests/Buteco.Workers.Tests/
│   ├── Messaging/TaskJobConsumerConcurrencyTests.cs                  (D2: o caso b)
│   └── TaskJobConsumerTests.cs                                       (D2: BuildHost com connection string opcional)
└── inbox/tests/Buteco.Inbox.Tests/
    ├── ContactSessionResolverTests.cs                                (D3: o caso novo e o interceptor)
    └── DebounceSessionSerializationTests.cs                          (D4: o prazo do ReceiveAsync)
docs/inventario-testes.md                                             (D6)
02-HISTORICO_E_STATUS.md, CHANGELOG.md                                (antes do archive)
```

Nada vai para `libs/`.

### D1 — a: forçar a sobreposição das duas varreduras

**Por que passa hoje.** O `secondInstance.Services` sobe o host da segunda instância **dentro** dos argumentos do
`Task.WhenAll`, depois de a primeira varredura começar. Com 6 pedidos e 150 ms por publicação, a primeira faz commit em
cerca de 1 s, e o boot do host derivado demora mais. Quando a segunda consulta, a tabela já está vazia. Com ou sem lock,
não há corrida.

**Como fica:**

1. O `FakeKnowledgeIndexingJobPublisher` ganha um gancho de teste, `BeforePublish`
   (`Func<KnowledgeIndexingJobMessage, CancellationToken, Task>?`), chamado no início do `PublishAsync`. Nulo, nada muda
   para os outros casos.
2. O host da segunda instância sobe **antes** (acesso a `Services` fora do `WhenAll`).
3. O gancho segura **só a primeira** chamada: sinaliza "primeira presa" e espera "solta".
4. O caso inicia a varredura da fixture e espera a "primeira presa", com prazo (D8). Nesse ponto, ela está dentro da
   transação, depois do `SELECT … FOR UPDATE SKIP LOCKED`, com os pedidos tomados.
5. Roda a varredura da segunda instância até o fim, com prazo (`WaitAsync`, D8), e guarda o retorno (pedidos publicados).
6. Solta a primeira (num `finally`, para não deixá-la presa se o passo 5 falhar) e espera o fim dela.
7. Afirma: a segunda publicou **0**; cada documento tem **uma** publicação; nenhum pedido sobrou.

**Com o defeito:** sem a cláusula, a segunda lê os 6 pedidos, publica (o portão só segura a primeira chamada) e apaga.
Solta, a primeira publica os 6 que já tinha lido. Cada documento fica com 2 publicações, e a segunda devolve 6. O caso
reprova, e de forma determinística. Com `FOR UPDATE` sem o `SKIP LOCKED`, a segunda ficaria bloqueada no lock e
reprovaria pelo prazo do passo 5, com o nome do caso.

**O lote:** a fixture usa `BatchSize` 100 e `SweepInterval` de 1 h (`ApiFactoryFixture.cs:117`). A primeira toma todos
os pedidos da tabela, e a varredura de fundo não interfere.

**Alternativas:**

- *Reescrever sem pretensão de concorrência.* Perderia a única prova de comportamento de duas instâncias, que é o
  gatilho do item no `02`.
- *Remover.* O `DispatchQueries_AreEmittedWithForUpdateSkipLocked` pega o defeito (F2, 3/3), mas afirma o texto do SQL.
  Uma troca que mantivesse o texto e perdesse o efeito (outra transação, outro nível de isolamento) passaria nele.

### D2 — b: `No Reset On Close=true` na conexão do host do caso

**Por que passa hoje.** A sonda de pool da F5 está registrada no `02` ("Guarda fraco pré-existente: a
`TaskJobConsumerConcurrencyTests`…"). O que solta o lock é o `DISCARD ALL` do Npgsql quando **o pool do host** reusa a
conexão, e o host reusa antes da contagem. Com `No Reset On Close=true`, o lock ficava 1. Não soltam o lock o descarte
do host, o `ClearPool` nem a leitura do teste por outra connection string.

**Como fica:**

- O `BuildHost` de `TaskJobConsumerTests` ganha um parâmetro opcional `connectionString`. Nulo, usa o de hoje.
- O caso passa `new NpgsqlConnectionStringBuilder(ConnectionString) { NoResetOnClose = true }`. Com a string diferente,
  o pool do host também é outro.
- A contagem continua onde está, pelo `ContextAdvisoryLocks.CountAsync(ConnectionString, …)`, com a string da fixture e
  por outro pool. Ela não toca a conexão do host.
- No fim do caso, o `NpgsqlConnection.ClearPool` da string do host, por higiene. Não muda a contagem, que já foi feita.

**Com o defeito:** as duas conexões voltam ao pool do host com o lock de sessão, sem reset. `LocksAfterStop` dá 2, e o
retrato `(2, 2, 2, 2u, 0)` reprova.

**Alternativas:**

- *Contar antes do reuso do pool.* O reuso acontece dentro do `StopAsync`, no caminho de parada do host. Qual operação
  faz isso é inferência da F5, não isolada. Não há ponto no teste entre o fim das execuções e esse reuso sem mudar
  produção.
- *Remover.* O `JobRequeuedByStop_IsExecutedOnRedelivery_AndTheContextLockWasReleased` pega o d1 (F5, 3/3), mas com
  uma execução só. O caso b é o único que afirma a liberação com duas em voo.

### D3 — c: caso novo para o detach do Contact

**Por que nenhum caso vê hoje.** Sem o detach, o Contact perdedor continua Added. O `SaveChanges` da Session tenta
inseri-lo de novo e cai no 23505 do índice de Contact. O `catch` externo de `FindOrCreateSessionAsync`
(`ContactSessionResolver.cs:24`) desanexa Added **e Modified** e tenta a Session uma vez mais, que passa. O contato fica
único e a Session também, que é o que os casos de hoje afirmam. O que se perde: o Contact vencedor, lido no 23505 e com
`UpdateDisplayName` (Modified), é desanexado junto. O nome exibido desta chamada não é gravado.

**O caso:** `FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName`, na
`ContactSessionResolverTests`.

1. Um interceptor de teste (`SaveChangesInterceptor`), no próprio arquivo de teste, dispara **uma vez**. No primeiro
   `SavingChangesAsync` com um Contact Added, grava por outro escopo da fixture o Contact rival do mesmo canal e
   `ExternalId`, com nome exibido "Rival".
2. O `AppDbContext` do caso é montado com as opções do Npgsql sobre a connection string da fixture (lida do
   `AppDbContext` de um escopo, `Database.GetConnectionString()`) e com o interceptor. O resolver é o de produção,
   `new ContactSessionResolver(dbContext, Options.Create(new SessionOptions()))`.
3. A chamada passa o nome exibido "Desta chamada".
4. Afirma: um Contact só para o par, com o nome "Desta chamada"; a Session devolvida aponta para ele; o interceptor
   disparou uma vez. A última afirmação prova que o caminho do 23505 rodou.

**Com o defeito:** o nome fica "Rival", e o caso reprova.

**Por que caso novo, e não mudar o `ConcurrentCallsSamePair`:** a corrida real tem vencedor incerto, e o nome de cada
chamada também. O interleaving forçado torna o perdedor determinístico. O caso de hoje continua guardando o índice único
de Contact (c1 da F3).

**Alternativa recusada:** *remover*. Não há outro guarda do detach, nem na fixture antiga (F3 e F4a2, 0/3 nos dois
lados).

### D4 — d: prazo na espera do `ReceiveAsync`

**Por que trava.** Com o índice sem o filtro, a Pending da msg2 colide com a linha Dispatching da msg1, no 23505.
`ReceiveForSessionAsync` desanexa e chama a si mesmo, que colide de novo, sem fim. O caso chama com
`CancellationToken.None`, e cada volta passa esse token adiante (`IsDuplicateAsync`, `FindPendingAsync`,
`SaveChangesAsync`).

**Como fica:**

- O `ReceiveAsync` da classe cria um `CancellationTokenSource` com `ReceiveDeadline` (10 s de partida, valor final pela
  D8) e passa o token.
- Num `OperationCanceledException` com esse token cancelado, lança
  `TimeoutException($"ReceiveMessageAsync(\"{text}\") não terminou em {ReceiveDeadline.TotalSeconds:F0} s.")`.
- Vale para os quatro casos da classe, que usam o mesmo `ReceiveAsync`.

**Com o defeito:** a primeira volta depois do prazo lança no `IsDuplicateAsync`. O caso reprova com o próprio nome, em
cerca de 10 s, e não trava.

**O prazo:** o valor sai da medida da D8. Não é "aumento de prazo sem causa": hoje o prazo não existe.

**Alternativa recusada:** *`WaitAsync` sem token.* O caso reprovaria, mas o laço continuaria no testhost (~75% de CPU),
contaminando os casos seguintes da suíte.

### D5 — Guardas

Pelo `scripts/medicao/guarda.py`, no worktree da change, com as seções 1 a 4 na árvore. A tabela fica em
`rascunhos/guardas.json`, fora do git, e são os mesmos defeitos da reprodução, com as linhas conferidas contra
`19bde81`:

| id | Suíte | Defeito (arquivo:linha) | Caso nomeado | Filtro |
|---|---|---|---|---|
| g-a | `api` | `KnowledgeIndexingRequestDispatcher.cs:159`, sai `FOR UPDATE SKIP LOCKED` | `TwoConcurrentSweeps_PublishEachRequestExactlyOnce` | o caso |
| g-b | `workers` | `ConversationContextLock.cs:135-136`, sai o `pg_advisory_unlock` | `StopAsync_WithTwoExecutionsInFlight_ReturnsPromptly_RequeuesBothJobs_AndReleasesBothLocks` | o caso |
| g-c | `inbox` | `ContactSessionResolver.cs:121`, sai o `Detached` | `FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName` | a classe |
| g-d | `inbox` | `20260810165646_AddPendingDispatch.cs:43-44`, índice sem o filtro | `SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst` | o caso |

- **Provado:** 3/3 válidas com o caso nomeado reprovando e 3/3 válidas revertidas verdes, CPU 100 do início ao fim.
  Sem `--blame-hang-timeout`.
- **O g-d roda também pelo invólucro com prazo** (240 s), só como rede de proteção da VM. Uma rodada em que o invólucro
  matou o testhost não conta como "pegou": o caso fica sem resultado e o `guarda.py` registra caso ausente. O
  `prazo.log` de cada rodada tem de mostrar "terminou dentro do prazo".
- **No g-c, todo caso da classe** é registrado. Um caso de hoje que passe a reprovar com o defeito é informação, não
  mudança de critério.
- **Se um guarda não provar**, o caso volta à prancheta. Não há discriminação na baseline: lá o resultado já é
  conhecido (a reprodução).

### D8 — Os prazos vêm de medida (ajuste do dono na aprovação, 18/12/2026)

Na F4d toda reprovação conta, com qualquer CPU. Um prazo apertado viraria intermitente nova. Por isso, cada prazo novo
desta change tem regra própria:

- **Quais são:** o `ReceiveDeadline` da D4 e as esperas dos passos 4 e 5 da D1. São duas: a primeira varredura chegar
  ao portão e a segunda terminar.
- **A medida:** cada trecho imprime a própria duração numa linha `[prazo] <trecho>: <ms> ms`, que vai para o `.trx`.
  Medem-se todas as rodadas do apply em que o caso roda: os guardas revertidos, o fechamento e o que mais rodar. As de
  CPU abaixo de 100 entram, com a CPU anotada.
- **A baseline** não tem a linha. Dela vale a duração do caso inteiro, que é limite superior de cada trecho:

  | Rodada | CPU mín. / mediana | `TwoConcurrentSweeps_…` | `SecondAndThirdMessages_…` |
  |---|---|---|---|
  | baseline `api` | 32 / 67 | 4,75 s | — |
  | baseline `inbox` | 100 / 100 | — | 3,42 s |
  | r-a revertido r1 a r3 | 100 / 100 | 2,03 a 2,06 s | — |
  | r-d revertido r1 a r3 | 100 / 100 | — | 3,66 a 3,77 s |

  No `SecondAndThirdMessages_…`, 2,7 s do caso são as três esperas fixas de 900 ms. As três recepções somam no máximo
  1,07 s.
- **O valor:** pelo menos **5 vezes o máximo medido do trecho**, tomado na pior CPU observada para ele. Os 10 s da D4
  são o ponto de partida e mudam se não tiverem essa folga. O máximo medido, o valor escolhido e a folga ficam em "O que
  o apply mudou".
- **Com o defeito,** o g-d e o g-a continuam reprovando dentro do prazo, pelo `guarda.py`. No g-d, a falha é a
  `TimeoutException` do `ReceiveDeadline`. No g-a, é a asserção de publicação única, porque a segunda varredura termina
  sem esperar.

### D6 — Inventário e nomes

- **`docs/inventario-testes.md`:**
  - na `KnowledgeDocumentCatalogTests`, a corrida passa a ser guarda (o portão da D1);
  - na `TaskJobConsumerTests`, o caso b com a conexão sem reset;
  - na `ContactSessionResolverTests`, o caso novo e o detach;
  - na `DebounceSessionSerializationTests`, o prazo;
  - a contagem do inbox (+1).

  A exceção registrada na linha 183 (a corrida do defeito 2) é atualizada.
- **Nomes:** `compare-trx.py` da baseline contra o fechamento, por suíte. A única diferença aceita é
  `+ inbox Passed Buteco.Inbox.Tests.ContactSessionResolverTests.FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName`.
  Não há troca de nome. Se a implementação precisar de uma, o motivo vai para este design antes, e o `compare-trx`
  tem de mostrar exatamente a troca.

### D7 — Fechamento

- `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento build-api api build-workers workers
  build-inbox inbox`, mais os passos que o `scripts/selecionar-testes.py --passos` escolher sobre o diff.
- A simulação de hoje escolhe também `rt-connectors`, `rt-crossapp`, `rt-inbox`, `scripts` e `check-docs`. Esses
  rodam sem baseline: a change não toca o código deles, que só entram pela regra de dependência do seletor.
- **Uma reprovação do `rt-inbox`** pela intermitente conhecida (#176) vai para a #176 e para o `02`. A repetição só
  vale porque a change não toca o `apps/inbox` de produção nem o `tests/InboxOrchestratorRoundTrip.Tests`.
- **A duração não é ganho medido** nem meta: a change não mexe em infraestrutura.

## Risks / Trade-offs

- **[O portão da D1 deixa a primeira varredura presa se o caso falhar no meio]** → o "solta" fica num `finally`, e
  cada espera do caso tem prazo. A primeira varredura termina, e a transação fecha.
- **[O gancho `BeforePublish` ser usado por engano em outro caso]** → nulo por padrão. O caso o desliga no `finally`,
  como já faz com o `Delay`.
- **[Conexões sem reset no pool do caso b vazarem estado para outros casos]** → a string é exclusiva do caso, e o
  `ClearPool` no fim fecha as conexões ociosas dela.
- **[O interceptor da D3 disparar em outro `SaveChanges`]** → dispara uma vez só, e só com Contact Added. O
  `AppDbContext` é do caso, fora do contêiner de DI.
- **[Um prazo novo reprovar por contenção sem defeito]** → os prazos saem da medida da D8, com folga de pelo menos 5
  vezes o máximo medido na pior CPU observada. Uma reprovação assim, na série, vai para o `02` pela regra da F4d, e não leva a
  aumentar o prazo sem causa medida.
- **[O caso a passar a depender da ordem dos lotes]** → com `BatchSize` 100, a primeira varredura toma tudo. Se a
  tabela da classe tiver mais de 100 pedidos pendentes quando o caso roda, a afirmação "a segunda publicou 0" deixa de
  valer. O apply confere quantos pedidos os outros casos da classe deixam na tabela, e o caso registra a contagem antes
  da corrida.

## Migration Plan

Só testes. Não há deploy nem rollback além do revert do commit.

## Open Questions

Nenhuma de produto. As quatro saídas estão decididas acima e passam pela revisão do dono antes do apply.

## O que o apply mudou

O apply rodou em 18/12/2026, no worktree da change, sobre `4b2e413` com as seções 1 a 4 na árvore. As saídas estão em
`~/.cache/buteco-agents/guardas-fracos-e-prazo-do-debounce/`: `apply-verde/`, `guardas/` e `fechamento/`.

**Desvios do desenho:** nenhum. Dois detalhes de implementação:

- No caso c, o `Options.Create` vai qualificado (`Microsoft.Extensions.Options.Options`), porque o inbox tem o namespace
  `Buteco.Inbox.Options`.
- O caso a afirma antes da corrida que a tabela tem no máximo 100 pedidos (o risco do lote).

### Guardas

Pelo `guarda.py`, tabela em `rascunhos/guardas.json`. Os quatro estão provados: 3/3 válidas com o defeito, 3/3 válidas
revertidas, CPU 100 em todas, sha256 conferido e árvore igual depois. Nenhuma rodada foi descartada, e nenhuma usou
`--blame-hang-timeout`.

| id | Caso nomeado | Com o defeito (r1 a r3) | Falha |
|---|---|---|---|
| g-a | `TwoConcurrentSweeps_PublishEachRequestExactlyOnce` | Failed 3/3, 2,5 a 2,8 s | `Assert.Equal`: esperado 0, real 6. A segunda varredura publicou os 6 pedidos |
| g-b | `StopAsync_WithTwoExecutionsInFlight_…` | Failed 3/3, 1,7 a 1,8 s | o retrato esperado `(2, 2, 2, 2, 0)`, real `(2, 2, 2, 2, 2)`: os dois locks ficaram |
| g-c | `FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName` | Failed 3/3, 0,14 a 0,15 s | nome esperado "Desta chamada", real "Rival". Os outros 14 casos da classe passaram |
| g-d | `SecondAndThirdMessages_WhileFirstIsDispatching_…` | Failed 3/3, 10,8 s | `TimeoutException`: `ReceiveMessageAsync("msg2") não terminou em 10 s.` |

O g-d rodou pelo invólucro com prazo de 240 s, só como rede. O `prazo.log` das 6 rodadas diz "dentro do prazo"
(com o defeito: 86, 26 e 26 s; revertido: 18, 20 e 18 s). O invólucro não matou nenhum processo.

### Medida dos prazos (D8)

As linhas `[prazo]` saíram de todas as rodadas com o código correto: a verde filtrada, as 6 revertidas de g-a e g-d e o
fechamento. O roteiro de leitura é `rascunhos/prazos.py`, fora do git.

| Trecho | Medidas | Máximo medido | CPU das rodadas (mín. / mediana) | Prazo | Folga sobre o máximo |
|---|---|---|---|---|---|
| a, passo 4: a primeira varredura chega ao portão | 5 | 13 ms (CPU 100); 4 ms na de CPU 60 | 100/100 (4), 60/80 (1, o `api` inteiro) | `SweepWait` 30 s | ~2300× |
| a, passo 5: a segunda varredura termina | 5 | 6 ms (CPU 100); 3 ms na de CPU 60 | idem | `SweepWait` 30 s | ~5000× |
| d, cada `ReceiveAsync` | 19 | 446 ms, a primeira recepção da classe na rodada filtrada | 100/100 em todas | `ReceiveDeadline` 10 s | ~22× |

**A leitura conservadora, pela baseline sem a linha `[prazo]`:**

- No a, o caso inteiro levou no máximo 4,75 s na baseline (`api` com CPU 32/67, a pior CPU observada nesta change) e
  7,26 s no fechamento (CPU 60/80). Cada trecho é uma parte disso, e 30 s ficam acima de 4× o caso inteiro mais lento.
- No d, as três recepções do caso somam no máximo 1,07 s na baseline. 10 s são 9,3× isso.
- **Extrapolação, não medida:** nenhuma rodada do `inbox` teve CPU abaixo de 100 nesta change. Escalar a maior recepção
  (446 ms) pela pior CPU observada no Mac (32) dá ~1,4 s, e 10 s ainda seriam ~7×.

**Valores:** ficam os de partida, `SweepWait` 30 s e `ReceiveDeadline` 10 s. Os dois têm a folga de 5× sobre o máximo
medido de cada trecho, também na rodada de CPU 60 do a. O g-a e o g-d reprovam dentro do prazo: o g-a pela asserção,
em 2,5 a 2,8 s, sem esperar; o g-d pela `TimeoutException`, em 10,8 s.

### Fechamento

`scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento build-api api build-workers workers
build-inbox inbox build-rt-connectors rt-connectors build-rt-crossapp rt-crossapp build-rt-inbox rt-inbox scripts`:
código 0. O seletor (`--base origin/main --passos`) escolheu exatamente esses passos e o `check-docs`, que passou.

| Suíte | Baseline (`19bde81`) | Fechamento | Contêineres | CPU mín. / mediana |
|---|---|---|---|---|
| `api` | 2644/2644, 392,4 s | **2644/2644, 0 ignorados**, 364,8 s | 25 `pgvector`, 1 `rabbitmq` (igual) | 60 / 80 |
| `workers` | 584/584, 194,3 s | **584/584, 0 ignorados**, 183,5 s | 1 `pgvector`, 9 `rabbitmq` (igual) | 100 / 100 |
| `inbox` | 371/371, 35,6 s | **372/372, 0 ignorados**, 37,2 s | 1 `postgres` (igual) | 100 / 100 |
| `rt-connectors` | — | **15/15, 0 ignorados**, 36,2 s | 1 | 100 / 100 |
| `rt-crossapp` | — | **27/27, 0 ignorados**, 20,5 s | 1 | 100 / 100 |
| `rt-inbox` | — | **16/16, 0 ignorados**, 54,1 s | 18 | 100 / 100 |
| `scripts` | — | **60/60, 0 ignorados**, 10,2 s | 0 | 100 / 100 |

- **O `rt-inbox` não reprovou** (#176).
- **A duração não é ganho medido** nem meta: a change não mexe em infraestrutura.

### Nomes

- `compare-trx.py` da baseline contra o fechamento:
  - `api`: 2644 contra 2644, nenhum sem par, nenhum novo;
  - `workers`: 584 contra 584, idem;
  - `inbox`: 371 contra 372, nenhum sem par, **1 novo**.
- O `diff` do `nomes.txt` da baseline contra o do fechamento (as mesmas três suítes) tem uma linha só:
  `> inbox Passed Buteco.Inbox.Tests.ContactSessionResolverTests.FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName`.
- Nenhuma troca de nome.

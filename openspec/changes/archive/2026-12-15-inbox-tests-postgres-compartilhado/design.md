## Context

Esta é a F3 da #352 (`suites-dotnet-mais-leves`, arquivada em `openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/`), issue #356.

- **O molde que esta fatia repete:**
  - a F2 (`api-postgres-compartilhado`, #354, arquivada em `openspec/changes/archive/2026-12-08-api-postgres-compartilhado/`) criou o `tests/Shared/SharedPostgresServer.cs`;
  - a F5 (`workers-postgres-compartilhado`, #355, arquivada em `openspec/changes/archive/2026-12-14-workers-postgres-compartilhado/`) o vinculou ao workers.
- **As decisões de origem, no design da #352:**
  - D4: o ganho, [E] inbox −5 a −10 s e `tests/` −5 a −10 s;
  - D5: a prova pela convenção 15;
  - D6.3: as exceções `[vazio]`;
  - D7: o escopo da F3;
  - D13: o arquivo vinculado.
- **A régua e os documentos vivos:** a régua é a convenção 5 do `01`. A spec é a `test-infrastructure`. O inventário vivo é o `docs/inventario-testes.md`.

**Base:** `89cf527`, a `main` de 14/12/2026 (merge do PR #380, a F5).
- **Branch:** `test/356-inbox-tests-postgres-compartilhado`. O primeiro commit (`e664d83`) é o critério de fim da trilha, no `02`. Ele foi registrado a pedido do dono antes da fatia, e a #381 cita a decisão.
- **Worktrees:** o da fatia é `.claude/worktrees/inbox-tests-postgres-compartilhado`. O de baseline é `.claude/worktrees/356-baseline`, destacado em `89cf527` e limpo.

**Critério do dono para a trilha (14/12/2026, `02`, e a #381):** ao final, todos os testes do repositório passam, sem nenhum com erro e sem nenhum ignorado. Para esta fatia, o "Pronto quando" pede as suítes dela 100% verdes e com zero ignorados. A baseline registra as falhas e os ignorados de cada suíte.

### A máquina e o roteiro

A medição usa o Mac, com a VM do Podman (`applehv`, 6 CPUs e 6 GiB), como na F2 e na F5.

- **Testcontainers** roda com o Ryuk desligado, e o `CPU_Speed_Limit` vem do `pmset`.
- **O roteiro** é o `~/.cache/buteco-agents/bin/suite-leves.sh`, com os passos `inbox`, `rt-crossapp`, `rt-inbox` e `rt-connectors`. Ele:
  - toma o lock das suítes;
  - só larga com o `CPU_Speed_Limit` em 100 e o load abaixo de 8;
  - acerta o relógio da VM;
  - grava o `podman events` e amostra a CPU;
  - roda com `--no-build` e `.trx`, e guarda a saída inteira.
- **Antes e depois de cada rodada** (pedido do dono, #370), o `~/.cache/buteco-agents/bin/356-baseline.sh` guarda o `podman ps -a` e o `free -m` da VM.

### Baseline de orientação (14/12/2026, `89cf527`), fora da comparação

- **Onde rodou:** no worktree de baseline. Cada suíte foi compilada uma vez, e cada uma rodou três vezes, intercaladas (b1 com as quatro, depois b2, depois b3).
- **A VM na largada:** sem contêiner e sem compose. O `podman ps -a` estava vazio, com 4980 MB disponíveis.
- **A saída:** em `~/.cache/buteco-agents/356-baseline-89cf527/<rodada>/`.

| Rodada | Suíte | Duração | Casos | Contêineres (`podman events`) | `CPU_Speed_Limit` mín. / mediana (a cada 5 s) | Load (1 min) na largada | VM antes → depois (`podman ps -a`, MB disponíveis) | Veredito |
|---|---|---|---|---|---|---|---|---|
| b1 | inbox | 39,2 s | 362 (362 ok, 0 falha, 0 ignorado) | 27 `postgres:18` | 79 / 100 | 5,46 | 0 ct, 4989 → 0 ct, 4904 | APROVADA |
| b1 | rt-crossapp | 52,9 s | 24 (24 ok, 0, 0) | 24 `pgvector:pg18` | 100 / 100 | 4,33 | 0, 4895 → 0, 4828 | APROVADA |
| b1 | rt-inbox (controle) | 63,1 s | 16 (16 ok, 0, 0) | 6 `pgvector` + 6 `postgres:18` + 6 `rabbitmq` | 41 / 49,5 | 3,85 | 0, 4834 → 0, 4807 | APROVADA |
| b1 | rt-connectors | 38,8 s | 12 (12 ok, 0, 0) | 5 `pgvector:pg18` | 97 / 100 | 4,88 | 0, 4803 → 0, 4815 | APROVADA |
| b2 | inbox | 48,5 s | 362 (343 ok, **19 falha**, 0) | **26** `postgres:18` | 62 / 69 | 3,98 | 0, 4812 → 0, 4811 | **INCONCLUSIVA** |
| b2 | rt-crossapp | 52,5 s | 24 (24 ok, 0, 0) | 24 | 100 / 100 | 5,30 | 0, 4806 → 0, 4785 | APROVADA |
| b2 | rt-inbox | 53,7 s | 16 (16 ok, 0, 0) | 6 + 6 + 6 | 62 / 76,5 | 5,54 | 0, 4781 → 0, 4790 | APROVADA |
| b2 | rt-connectors | 38,3 s | 12 (12 ok, 0, 0) | 5 | 100 / 100 | 4,95 | 0, 4796 → 0, 4808 | APROVADA |
| b3 | inbox | 48,0 s | 362 (362 ok, 0, 0) | 27 | 65 / 74 | 4,34 | 0, 4805 → 0, 4703 | APROVADA |
| b3 | rt-crossapp | 51,3 s | 24 (24 ok, 0, 0) | 24 | 100 / 100 | 4,48 | 0, 4695 → 0, 4776 | APROVADA |
| b3 | rt-inbox | 53,2 s | 16 (16 ok, 0, 0) | 6 + 6 + 6 | 72 / 86,5 | 4,34 | 0, 4771 → 0, 4650 | APROVADA |
| b3 | rt-connectors | 38,0 s | 12 (12 ok, 0, 0) | 5 | 97 / 100 | 5,16 | 0, 4617 → 0, 4781 | APROVADA |

Build (uma vez por suíte, fora das rodadas): inbox 13 s, rt-crossapp 23 s, rt-inbox 7 s, rt-connectors 5 s. Leitor: `~/.cache/buteco-agents/bin/356-tabela.py`.

**Leitura, como dado:**

- **Ignorados: zero em todas as suítes e rodadas.** Reprovados: só a b2 do inbox, abaixo.
- **A b2 do inbox foi falha de infraestrutura, e não de asserção (#368).**
  - Os 19 casos da `IssuerTokenValidationTests` reprovaram em 1 ms, todos com `DockerApiException` 500 "proxy already running" na subida do contêiner da classe.
  - Por isso foram 26 Postgres, e não 27.
  - Com a CPU mínima em 62, a rodada é inconclusiva pela regra assimétrica, e não houve repetição: a b3 aprovou.
  - A ocorrência foi comentada na #368. **Nenhum caso da fatia reprovou por asserção na baseline.**
- **Contêineres:** inbox 27 `postgres:18`, igual à contagem do inventário. **`rt-crossapp` 24 `pgvector`, um por teste**, as 6 classes com 24 casos. O D6.3 da #352 dizia 10, e o inventário vivo já dizia 24. `rt-connectors` 5. `rt-inbox` 18 (6 + 6 + 6). Nenhum contêiner de fora em nenhuma janela.
- **Nenhum órfão:** o `podman ps -a` ficou vazio antes e depois de todas as 12 rodadas, e a memória disponível ficou entre 4617 e 4989 MB.
- **A faixa nesta máquina:** inbox 39–48 s, `rt-crossapp` 51–53 s, `rt-connectors` 38–39 s, `rt-inbox` 53–63 s. A CPU caiu abaixo de 100 em quase todas as rodadas do inbox e do `rt-inbox`. Por isso a D8 fixa o critério ≥ 60 e a amostragem a cada 2 s.
- **O `rt-crossapp` é o que mais tem a ganhar:** 24 subidas de contêiner em ~52 s. A migração do api por teste continua do lado da change.

### O que muda entre o inventário e a `main` do dia

- **`apps/inbox`:** as mesmas 26 classes com contêiner da leitura de 06/12 (A 8, B 13, D 5). Os 27 Postgres são:
  - 12 `IClassFixture<InboxFactoryFixture>`;
  - 1 coleção `InboxHostCompositionCollection`;
  - 2 `OrchestrationFactoryFixture`;
  - 1 `ReconciliationFactoryFixture`;
  - 8 `PostgresOnlyFixture`;
  - 3 da `FixtureIssuerKeysWaitTests`, que instancia as três fixtures de host.
  Nenhuma classe nova, e nenhuma `[MCP]`.
- **`tests/CrossAppTaskStoreCompatibility`:** **6 classes**, contra as 4 do D6.3 da #352. Entraram a `HttpToolCrossAppCompatibilityTests` (#345) e a `HttpToolTestExecutionAgreementTests` (#346). Todas têm o `IAsyncLifetime` na própria classe, então sobem um `pgvector/pgvector:pg18` e migram o api do zero **por teste**. O `.csproj` vincula o `RawHttpServer.cs` desde a #346.
- **`tests/ApiConnectorsRoundTrip`:** as mesmas 5 classes, cada uma com um `pgvector/pgvector:pg18` (`Support/RoundTripFixture.cs:68-72`), que migra o api do zero (`:102`).
- **`tests/InboxOrchestratorRoundTrip`:** as mesmas 6 classes, com 3 contêineres cada (Postgres do api e do workers, Postgres do inbox, RabbitMQ). Nada muda nesta fatia.

## Goals / Non-Goals

**Goals:**

- As 24 instâncias de fixture do `apps/inbox` (classe ou coleção), mais as 3 da `FixtureIssuerKeysWaitTests`, no servidor compartilhado, com banco do template migrado pelo `AppDbContext` do inbox.
- O `CrossAppTaskStoreCompatibility` e o `ApiConnectorsRoundTrip` no servidor compartilhado, com **banco vazio**: por teste no primeiro e por classe no segundo. As migrations reais do api continuam partindo do zero.
- O servidor compartilhado órfão (#370) corrigido no próprio arquivo, sem limpeza à mão.
- As 4 `[conc]` do inbox provadas contra o defeito com a fixture nova.
- O seletor provando os cinco projetos que vinculam o arquivo.
- A série do fechamento decidida pela D8, registrada antes dela.
- As suítes da fatia com zero falhas e zero ignorados.

**Non-Goals:**

- **`tests/InboxOrchestratorRoundTrip`:** fica como está (D1, decisão do dono de 14/12/2026). É a suíte da #176, ainda aberta. O `02` a registra como candidata a fatia própria se a rodada final da F4 (#357) mostrar pressão de memória nela (#370).
- **Extrair as D:** `IssuerTokenSchemeSelection`, `IssuerTokenStartupValidation`, `FixtureIssuerKeysWait` e `TheMirrorMigration_HasTheSameSeedAsTheApiOne` ficam para a F4.
- **Trocar B por dublê no inbox:** recusado pela D8 da #352.
- **#61:** não trocar o banco da `DebounceSweepServiceTests` por dublê. Ela vai ao servidor compartilhado, com o motor real, e a carga que reproduz a #61 continua lá.
- **O resto da #370:** os contêineres por classe que o Testcontainers deixa sem o servidor compartilhado, como os RabbitMQ do workers e o `rt-inbox`, continuam na issue.
- **Produção:** nenhum arquivo muda.
- **`libs/`:** nada.
- **Paralelismo do xUnit:** nada muda.

## Decisions

### D1. Escopo por classe e por projeto, a partir do inventário

| Projeto | Destino | Classes | Contêineres por rodada, antes → depois |
|---|---|---|---|
| `apps/inbox` | banco do template por classe (ou por coleção) | as 26 com contêiner: as 8 A, entre elas as 4 `[conc]` (D4); as 13 B; as 5 D, que vão ao servidor até a F4 as extrair | 27 `postgres:18` → **1** |
| `tests/CrossAppTaskStoreCompatibility` | `[vazio]`: banco vazio **por teste**; a migração do api do zero continua em cada teste | `PostgresTaskStoreCompatibility`, `EnabledLlmModelsCrossAppCompatibility`, `TaskOwnerCompatibility`, `HttpToolCrossAppCompatibility`, `McpServerCrossAppCompatibility`, `HttpToolTestExecutionAgreement` | 24 `pgvector`, um por teste → **1** |
| `tests/ApiConnectorsRoundTrip` | `[vazio]`: banco vazio **por classe**; a migração do api do zero continua por classe | `ExternalApplicationRoundTrip`, `FolderValidationRoundTrip` (2 arquivos), `IssuerTokenRoundTrip`, `RoleRoundTrip`, `ServiceAccessTokenRoundTrip` | 5 `pgvector` → **1** |
| `tests/InboxOrchestratorRoundTrip` | fica (decisão do dono, 14/12/2026: é a suíte da #176, aberta): é o **controle** da série | as 6 | 12 Postgres + 6 RabbitMQ → os mesmos |

- **Por projeto, um servidor por processo.** Cada projeto de teste é um processo do `dotnet test`. A imagem é `postgres:18` no inbox, a mesma das fixtures de hoje, e `pgvector/pgvector:pg18` nos dois `tests/`, porque as migrations do api criam a extensão `vector`.
- **Por que o `ApiConnectorsRoundTrip` fica `[vazio]` mesmo sem afirmar a cadeia de migrations.**
  - O acordo afirmado ali é de token e de rota entre o api e o connectors, e não de schema. Um template migrado pelas mesmas migrations do api, no mesmo processo, daria o mesmo banco.
  - Mesmo assim, a #352 o marcou `[vazio]` (D6.3), e a spec manda que o acordo entre apps com as migrations reais parta do vazio.
  - A fatia segue as duas, e o dono confirmou o `[vazio]` pela spec na revisão da proposta (14/12/2026).
- **O `IssuerTokenRoundTripTests.cs:63` não enfraquece:** o host e o banco continuam por classe. Só o contêiner passa a ser um.

### D2. O delegado de migração de cada projeto e a regra `[vazio]`

- **`apps/inbox`: o template serve.**
  - O delegado faz `new AppDbContext(UseNpgsql(cs))` e `MigrateAsync`, o que as 4 fixtures fazem hoje. Ficam no template as 7 migrations de `apps/inbox/src/Buteco.Inbox/Infrastructure/Migrations/`, de `InitialCreate` (`20260809021250`) a `AddReconciliationClaimedAt` (`20261004121538`), com o `__EFMigrationsHistory`.
  - **Nenhuma `[vazio]` no inbox:** nenhuma classe afirma a cadeia, o estado antes de migrar ou um passo intermediário (D6.3 da #352, conferido de novo na `main` do dia).
  - **A corrida "host antes de migrar" da `InboxFactoryFixture` (`:82-84`, obs. 3 do inventário) some:** o banco chega migrado. As fixtures continuam chamando `MigrateAsync` sobre o banco da classe, que não aplica nada, e continuam dizendo o que garantem.
  - **Prova de que o template carrega as migrations do build** (convenção 15, o mesmo argumento do defeito do template da F5):
    - o defeito é tirar o filtro `"Status" = 'Pending'` do índice único parcial de `PendingDispatch`, em `20260810165646_AddPendingDispatch.cs:44`;
    - o snapshot e o modelo não mudam;
    - a `DebounceSessionSerializationTests.SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst` tem de reprovar com o banco do template, porque a Pending nova não convive com a Dispatching;
    - a migration exata e a linha são conferidas no apply e registradas no log do guarda. Se o defeito reprovar pelo motivo errado (o template não migra), ele é trocado e o caso é registrado, como na F5.
- **`tests/CrossAppTaskStoreCompatibility` e `tests/ApiConnectorsRoundTrip`: o template não serve, e fica inalcançável.**
  - O delegado de migração que cada um passa ao servidor **lança** `InvalidOperationException("… as classes deste projeto são [vazio] …")`. Um pedido de banco do template, por engano, reprova a classe na fixture, em vez de ficar verde testando outro caminho (D6.3 da #352, risco 16).
  - As classes pedem `CreateEmptyAsync()`.
  - **Teste de apoio por projeto:**
    - o banco entregue não tem `__EFMigrationsHistory` nem tabela nenhuma;
    - o banco é apagado no fim, sem sessão apontando para ele.
  - **Prova:** trocar `CreateEmptyAsync()` por `CreateFromTemplateAsync()` na fixture faz o teste de apoio e as classes reprovarem. Revertido, passam.

### D3. O servidor compartilhado órfão (#370): remover pelo rótulo, só de processo morto

**O que acontece hoje.** O servidor é apagado no `ProcessExit` (`SharedPostgresServer.cs:114-116`), com o Ryuk desligado.

- **Na tarefa 7.9 da F5,** depois de uma rodada normal, aprovada e sem nada morto à força, o contêiner ficou de pé. Foi removido à mão pelo rótulo `buteco.tests.shared-postgres`.
- **A F2 viu o mesmo nas rodadas de sonda.**
- **Hipótese, não medida:** o testhost é encerrado pelo `vstest` antes de o handler terminar o `DisposeAsync`.

**Decisão: limpar no início do processo seguinte, pelo rótulo, só os servidores cujo processo dono não existe mais.** O descarte no `ProcessExit` continua: é a tentativa barata. A limpeza no início é a correção, e vale qualquer que seja o jeito como o processo anterior terminou.

- **O rótulo do dono.** Cada servidor novo sobe com, além do `buteco.tests.shared-postgres=1` de hoje:
  - `buteco.tests.shared-postgres.pid`, o `Environment.ProcessId`;
  - `…started`, o instante de início do processo, em ticks UTC (`Process.GetCurrentProcess().StartTime`);
    - **a comparação tem tolerância declarada de ±1 s** (decisão do dono, 14/12/2026). O `StartTime` é lido do sistema a cada chamada, e duas leituras do mesmo processo podem diferir no arredondamento. O erro perigoso é remover o servidor de uma rodada viva; o oposto, deixar um órfão cujo PID foi reaproveitado por um processo iniciado no mesmo segundo, só adia a limpeza;
  - `…host`, o `Environment.MachineName`.
- **A limpeza, no `StartAsync`, antes de subir o próprio servidor e dentro do `_gate` que já existe:**
  - lista os contêineres com o rótulo, em qualquer estado;
  - para cada um com os três rótulos do dono e o `…host` igual ao desta máquina, confere o processo: existe um processo com aquele PID **e** com o instante de início dentro de ±1 s do rótulo? Se não existe, o contêiner é removido (`force`, com os volumes);
  - registra no log de teste quantos achou e quantos removeu.
- **O que ela não toca:**
  - contêiner com dono vivo;
  - contêiner de outra máquina;
  - **contêiner sem os rótulos do dono** (os servidores da `main` antes desta change). Esse pode ser de um processo vivo, de outro worktree com o código anterior, e remover seria derrubar uma rodada em andamento. Ele fica e é contado no log. Na transição, os que sobrarem assim são removidos à mão, registrados, como hoje.
  - qualquer contêiner sem o rótulo: compose, RabbitMQ de classe, `pgvector` de fixture própria. Esses são o resto da #370 e ficam na issue.
- **Dois processos ao mesmo tempo** (duas suítes em dois worktrees, ou uma suíte fora do lock) **não se atrapalham:**
  - cada um sobe o próprio servidor, com o próprio rótulo de dono;
  - a limpeza de um vê o servidor do outro com o dono vivo, e não o toca;
  - o único caso em que um remove o servidor do outro é o outro processo já ter terminado, e aí o servidor já é órfão;
  - PID reaproveitado por outro processo: o instante de início difere em mais de 1 s, e o contêiner conta como órfão, o que está certo;
  - não há escrita compartilhada além do daemon do Podman, e a remoção de um contêiner que outro processo já removeu é tratada como feita (404 ignorado).
- **Onde mora: no `tests/Shared/SharedPostgresServer.cs`, que muda (decisão do dono, 14/12/2026, pelo motivo da D13 da #352).**
  - Pôr a limpeza nas cinco instâncias por app (`ApiSharedPostgres`, `WorkerSharedPostgres` e as três desta fatia) repetiria o mesmo código cinco vezes, e uma correção numa cópia deixaria as outras com o defeito.
  - O arquivo continua sem tipo de app, e a spec continua valendo. O seletor seleciona as cinco suítes, e o fechamento roda o api e o workers completos (tarefa 7.7).
- **O cliente Docker (decisão do dono, 14/12/2026): não usar o `Docker.DotNet` só por vir junto com o Testcontainers.** O apply escolhe entre:
  - **declarar a dependência explícita:** o pacote no `Directory.Packages.props`, na versão que o Testcontainers 4.13.0 resolve, e a `PackageReference` nos cinco `.csproj` que vinculam o arquivo;
  - **ou só a API pública do Testcontainers.**

  A escolha, o motivo e a conferência contra a versão em uso ficam registrados em "O que o apply mudou".
- **Teste, `InboxSharedPostgresTests` (no inbox, o projeto novo que vincula o arquivo):**
  1. um contêiner criado, sem iniciar, com o rótulo e um dono morto (o PID de um processo que o teste iniciou e esperou terminar) é removido pela limpeza;
  2. um contêiner com o rótulo e o dono vivo (o próprio processo do teste, com o instante de início dele) fica;
  3. **dono vivo com o instante lido de novo:** o rótulo leva o instante de outra leitura do mesmo processo (`Process.GetProcessById(Environment.ProcessId).StartTime`, num objeto novo), deslocado em 500 ms, dentro da tolerância; o contêiner fica;
  4. **PID reaproveitado:** o PID do próprio processo, com o instante fora da tolerância (2 s ou mais); o contêiner é removido;
  5. um contêiner com o rótulo e sem os rótulos do dono fica;
  6. o servidor do processo sobe com os três rótulos do dono.

  A limpeza é chamada direto (método `internal` do arquivo). Os contêineres de apoio são criados sem iniciar, e o próprio teste os remove no fim.
  - **Prova (convenção 15):** com a chamada da limpeza tirada do `StartAsync` e do teste, o cenário 1 reprova. Com a comparação do instante de início tirada, o cenário 4 (PID reaproveitado) reprova. Com a tolerância tirada (comparação exata), o cenário 3 reprova, porque o rótulo está 500 ms fora do instante lido.
- **Diagnóstico, sem mudar a decisão:** numa rodada de diagnóstico, o handler do `ProcessExit` escreve em arquivo quando começa e quando termina. Isso registra se o `DisposeAsync` chega a terminar, e o resultado vai à #370.

### D4. As 4 `[conc]` do inbox: o defeito de cada uma

O protocolo é o da D4 da F5, sem mudança:

1. **Cada defeito sozinho**, com a fixture nova, como mudança mínima em `apps/inbox/src`, listada no log do guarda.
2. **A classe filtrada em ≥3 rodadas válidas**, com o `CPU_Speed_Limit` em 100 do início ao fim; o caso nomeado reprova em todas (3/3).
3. **A reversão** pela cópia com `sha256` conferido, e 3 rodadas válidas verdes.

As descartadas ficam no log, com a CPU mínima de cada uma.

**A discriminação na baseline** vale quando o defeito não reprovar 3/3 com a fixture nova: as mesmas 3 rodadas, com o mesmo defeito, no worktree da baseline (contêiner próprio).

- **Se lá reprovar 3/3:** a fixture nova enfraqueceu o guarda, e a classe volta ao contêiner próprio por uma fixture criada só para isso.
- **Se lá também falhar só às vezes:** é guarda fraco que já existia. Vira item em aberto no `02`, e a classe fica.

| # | Classe | Defeito (produção) | Caso que tem de reprovar |
|---|---|---|---|
| 1 | `ContactSessionResolverTests` | sem retentativa da Session no 23505: o `catch` de `Contacts/ContactSessionResolver.cs:24-41` deixa de existir, e a exceção escapa | `FindOrCreateSessionAsync_ConcurrentCallsNewPair_ResolveToSingleSession` e `…_ConcurrentCallsAfterTimeout_ResolveToSingleNewSessionAndClosesThePrevious` |
| 2 | `ContactSessionResolverTests` | sem o detach do Contact no 23505: sai o `dbContext.Entry(contact).State = EntityState.Detached` de `:121` | `FindOrCreateSessionAsync_ConcurrentCallsSamePair_ResolveToSameContactWithoutDuplicatingContact` |
| 3 | `InboundMessageOrchestratorTests` | sem o detach no 23505 da criação: sai o `DetachAddedEntities()` de `Orchestration/InboundMessageOrchestrator.cs:78`, e a reentrada tenta gravar de novo os registros que já falharam | `ReceiveMessageAsync_ConcurrentCallsSameSession_ResolveToSinglePendingDispatch` |
| 4 | `InboundMessageOrchestratorTests` | conflito de `xmin` no append tratado como sucesso: o `catch (DbUpdateConcurrencyException)` de `:131-142` passa a `return true`, sem rebuscar | `ReceiveMessageAsync_ConcurrentCallsExistingPendingDispatch_AppendsAllMessagesWithoutLoss` |
| 5 | `DebounceRestartAndConcurrencyTests` | o perdedor do claim por `xmin` segue para o despacho: o `return` do `catch (DbUpdateConcurrencyException)` de `Orchestration/DebounceSweepService.cs:173-179` sai | `TwoInstances_CompetingForSameExpiredPendingDispatch_OnlyOneDispatches` |
| 6 | `DispatchReconciliationTests` | o perdedor da reivindicação por `xmin` segue para a entrega: o `catch` de `Orchestration/DispatchReconciliationService.cs:272-278` devolve `pendingDispatch` em vez de `null` | `Tracked_TwoInstancesReconcilingTheSameRow_DeliverOnce` |

- **As referências de linha** foram conferidas em `89cf527`. A linha final de cada `catch` são conferidos no apply e registrados no log do guarda.
- **Os defeitos 5 e 6 mudam só o tratamento do perdedor,** e não o `IsRowVersion` (`Infrastructure/AppDbContext.cs:137`). Tirar o `xmin` do modelo apontaria a propriedade para uma coluna `Version` que não existe, e todas as classes reprovariam pelo motivo errado.
- **Se um defeito reprovar pelo motivo errado,** ele é trocado por outro que só a asserção vê, registrado como na F5 (critério de parada por premissa falsa: não muda contrato nem reduz cobertura, então segue e registra).
- **As `[conc]` dos `tests/`:** nenhuma. O `rt-inbox`, que tem concorrência de broker e lock, fica fora (D1).

### D5. A varredura do estado do servidor

Na proposta, sobre `89cf527`, um `grep` em `apps/inbox/tests`, `apps/inbox/src`, `tests/CrossAppTaskStoreCompatibility.Tests` e `tests/ApiConnectorsRoundTrip.Tests` (fora `Migrations/`) procurou:

- `pg_locks`, `pg_stat`, `pg_terminate_backend`, `pg_cancel_backend`, `pg_advisory`;
- roles, `ALTER SYSTEM`, `ALTER DATABASE`, `CREATE EXTENSION`, `set_config`, `max_connections`, `template1`;
- `CREATE DATABASE`, `DROP DATABASE`, `ClearPool`, `Command Timeout`, `WithCommand`;
- `pg_database`, `current_database`, `ALTER TABLE`, `DROP TABLE`, `TRUNCATE`.

**Não achou nenhuma ocorrência.**

**O código que esses testes sobem:**

- **O api** (no CrossApp e no ApiConnectors) usa `pg_advisory_xact_lock` no anel de chaves, no catálogo de clientes, na desativação e no bootstrap. O lock consultivo é por banco, como a varredura da #352 e da F2 registrou: dois bancos com a mesma chave não se bloqueiam.
- **O workers** (no CrossApp) usa `pg_advisory_lock` no lock de contexto. É por banco, como a F5 provou no cenário 3 dela.
- **O connectors** não tem banco.

**Nenhuma consulta precisa de filtro nesta fatia.** A varredura se repete no fechamento, sobre o código da change (tarefa 3.1), com a saída guardada. A spec pede as duas.

### D6. O vínculo nos `.csproj` e o seletor

- **Os vínculos:**
  - `Buteco.Inbox.Tests.csproj` ganha `<Compile Include="..\..\..\..\tests\Shared\SharedPostgresServer.cs" Link="Support\SharedPostgresServer.cs" />`, ao lado do `NginxRouting.cs`;
  - `CrossAppTaskStoreCompatibility.Tests.csproj` e `ApiConnectorsRoundTrip.Tests.csproj` ganham `<Compile Include="..\Shared\SharedPostgresServer.cs" Link="Support\SharedPostgresServer.cs" />`.
  - Os três já têm `Testcontainers.PostgreSql` e `Npgsql`, e nenhum pacote entra.
- **O script não muda.** A regra 9 lê os `<Compile Include … Link>` na hora, e os três projetos entram sozinhos.
- **O teste do seletor** (`scripts/tests/test_selecionar_testes.py`, classe `G5ServidorCompartilhado`):
  - o `test_mudar_so_o_servidor_postgres_seleciona_exatamente_o_api_e_o_workers` vira `…_seleciona_exatamente_quem_o_vincula`, com o conjunto literal `{"Buteco.Api.Tests", "Buteco.Workers.Tests", "Buteco.Inbox.Tests", "CrossAppTaskStoreCompatibility.Tests", "ApiConnectorsRoundTrip.Tests"}`. O conjunto literal pega um vínculo perdido, que a leitura direta dos `.csproj` acompanharia em silêncio;
  - o `test_nao_seleciona_quem_vincula_so_outro_arquivo_de_tests_shared` perde o `assertNotIn` do inbox e do CrossApp, que passam a vincular, e mantém o do `Buteco.Connectors.Tests` (só o `NginxRouting.cs`) e o do `InboxOrchestratorRoundTrip.Tests` (`ProjectReference`, sem vínculo). O nome e o docstring dizem isso;
  - o teste do `RawHttpServer.cs` não muda.
- **Prova:** com o vínculo de qualquer um dos três novos tirado do `.csproj`, o conjunto literal reprova. Restaurado, passa (tarefa 5.3).
- **`scripts/tests/selecao-esperada.md:67` e `docs/development.md:876`** passam a listar os cinco projetos.

### D7. `max_connections`

O procedimento é o da D8 da F5, **por projeto**: cada um tem o próprio servidor e a própria largada.

- **A rodada de diagnóstico** fica fora da série. O servidor sobe com 1000, pela `BUTECO_TESTES_PG_MAX_CONNECTIONS`, que só a instância de cada projeto lê, e que fica ausente em toda outra rodada.
- **O amostrador** acha o contêiner pelo rótulo e conta a cada 3 s:
  - as conexões de cliente;
  - as ativas;
  - os bancos com conexão;
  - os bancos `t_` ou `e_`.
- **A regra:** pico ≤ 50 → o padrão da imagem (100), sem `-c`. Senão, o menor valor que deixe o pico em no máximo metade, escrito aqui com o pico e a folga. 1000 não fica.
- **Estimativa, que a medida substitui:**
  - **inbox:** o xUnit roda as classes em paralelo (sem `xunit.runner.json`), e cada host da `InboxFactoryFixture` sobe o `DebounceSweepService` e o `DispatchReconciliationService`, que consultam a cada tick. As `[conc]` sobem duas instâncias. A ordem de grandeza esperada é **acima** da do workers (pico de 18), talvez perto de 50, e é o projeto em que a medida pode tirar o padrão;
  - **CrossApp:** bancos de vida curta, um por teste, poucas conexões cada;
  - **ApiConnectors:** 5 classes com dois hosts cada (api e connectors), e só o api usa o banco.
- **O risco que a medida cobre:** o `DROP … WITH (FORCE)` esconde um vazamento até ele somar 53300. A medida se refaz quando a fixture mudar.

### D8. Medição: rodada comparável, série e regra de merge (registrada antes da série)

**A comparação é só a série alternada do fechamento,** com os dois lados no mesmo commit da `main`. A baseline de orientação dá a ordem de grandeza e a largura da faixa.

**A VM antes de cada rodada** (pedido do dono), da baseline, dos guardas e da série:

- `podman ps -a` vazio: sem contêiner e sem compose nenhum, nem o de desenvolvimento (`buteco-agents_*`) nem o de outro projeto;
- o `free -m` da VM registrado no início e no fim, ao lado do `podman ps -a`.

**Se a VM não estiver vazia:**

- **o servidor compartilhado órfão da própria change** (rótulo `buteco.tests.shared-postgres`) é removido, com o lock tomado e o nome registrado. Do lado da change, a limpeza da D3 já o remove ao subir o servidor seguinte, e o registro mostra isso;
- **qualquer outro contêiner** (de outra sessão, de outro worktree ou do compose) **não é removido**: a rodada não larga e o dono é chamado. Fora da linha das Ferramentas, remover contêiner de outro dono pede autorização.

**Rodada comparável** (as condições valem do início ao fim, pela definição do `docs/development.md`):

1. **CPU:** `CPU_Speed_Limit` mínimo ≥ 60 na janela da suíte, o mesmo limiar da F2 e da F5. As suítes desta fatia duram de 20 a 50 s, então o amostrador roda a cada **2 s** (`AMOSTRA=2`), para ter ao menos 10 amostras por janela. O limiar é o mesmo nos dois lados.
2. **Contêineres:**
   - na janela da suíte, o `podman events` só tem os contêineres iniciados pela própria suíte;
   - o número por imagem é fixo em cada lado e em cada suíte. Na baseline é o da orientação; na change é 1 nas três suítes trocadas, e o mesmo da baseline no controle (`rt-inbox`);
   - um número diferente tira a suíte da faixa naquela rodada, e a causa vai ao registro.
3. **Veredito:** a regra assimétrica.
   - **APROVADA:** todos os casos verdes.
   - **Inconclusiva:** reprovação com a CPU abaixo de 100 em algum momento. A rodada se repete.
   - **Reprovação válida:** reprovação com a CPU em 100 do início ao fim. A série para, e o caso vai ao dono.
   - **Aprovada com CPU mínima abaixo de 60:** vale como resultado, e não como duração.
   - **Intermitente conhecida** (#61 e #371 no inbox, #176 no `rt-inbox`): reprovando de forma válida, segue a mesma regra e é comentada na issue dela. Pelo critério do dono, a fatia não fecha com ela vermelha.

**A série é conjunta, com veredito por suíte.**

- **Cada rodada** roda, no mesmo lado e em sequência, o `inbox`, o `rt-crossapp`, o `rt-connectors` e o controle `rt-inbox`, cada um com a própria janela, a própria CPU e os próprios contêineres.
- **Por que conjunta:** as quatro somam ~3 min por rodada, e o build de cada lado é o mesmo. Rodar uma série por suíte quadruplicaria a alternância, sem medir nada a mais.
- **Por que o veredito é por suíte:** o ganho esperado é de poucos segundos em cada uma, e uma soma esconderia uma suíte que piorou.
- **Pares alternados:** (c1 b1), (b2 c2), (c3 b3).
- **Mínimo de 3 rodadas comparáveis por lado e por suíte.** Se faltar numa suíte, a série continua alternando pares só dessa suíte até completar. Não se acrescentam rodadas depois de ver o resultado para desfazer uma sobreposição.
- **Ganho afirmado, por suíte,** só se as faixas não se sobrepõem.
  - **Número declarado:** mediana da baseline − mediana da change, com as duas faixas ao lado, comparado com a D4 da #352.
  - **Faixas sobrepostas:** a suíte é inconclusiva, e o ganho não é afirmado.
  - O "Pronto quando" não depende do ganho, e sim das suítes verdes.
- **O controle (`rt-inbox`)** não muda de código nem de binário de teste. Uma diferença nele entre os lados é ruído da máquina, e a leitura das outras três se faz com ela ao lado.
- **Registro por suíte e por rodada:**
  - duração, casos (aprovados, reprovados e **ignorados**) e veredito;
  - contêineres por imagem;
  - `CPU_Speed_Limit` mínimo e mediano;
  - load na largada;
  - `podman ps -a` e `free -m` do início e do fim;
  - a comparabilidade, com o motivo quando não for.
- **Nomes:** a lista por classe e caso do `.trx` da primeira rodada aprovada da baseline na série, comparada com cada rodada da change. Nenhum nome some, e os casos a mais são só os testes de apoio (D2 e D3).
- **Classes de prazo,** com a duração por caso dos dois lados lado a lado:
  - `InboxShutdownUnderKestrelTests`, com a parada abaixo de 10 s;
  - `DispatchShutdownTests`;
  - `DebounceRestartAndConcurrencyTests`;
  - `DebounceSweepServiceTests` (`PollUntil`, #61);
  - `IssuerKeysLifecycleTests`.

**Fora da série, no fechamento:** as suítes completas do `apps/api` e do `apps/workers`, uma rodada aprovada cada, com zero ignorados fora o da #381 no api. Elas entram pela mudança no `SharedPostgresServer.cs` (D3) e não medem ganho.

- **O ignorado do api** é a `IdentityTokenPruneQueryPlanTests`, sem `BUTECO_MEDICAO=1`. O critério da trilha o cobre pela F4, e a F3 não o conta como violação dela. A suíte do api não é da fatia.

**Mudança na `main` durante a fatia:**

- **Antes do fechamento:** merge da `origin/main` na branch (não rebase) e reconferência de D1, D4 e da varredura, sem baseline nova.
- **Durante a série, mudança que entra no binário de alguma das quatro suítes:** a série recomeça sobre a `main` nova, as rodadas feitas ficam registradas fora da comparação, e o worktree de baseline vai ao commit novo. Os caminhos são `apps/inbox/`, `apps/api/` e `apps/workers/` (que o CrossApp e o `rt-inbox` referenciam), `apps/connectors/` (o ApiConnectors), `libs/`, `tests/`, `Directory.*.props` e `global.json`.
- **Durante a série, mudança só em docs, `openspec/`, `scripts/` ou `apps/frontend/`:** basta o merge, e a série continua.
- **A conferência:** `git fetch` e `git diff --name-only <commit da série> origin/main` antes de cada rodada.

### D9. As instâncias por projeto e a superfície das fixtures

- **`apps/inbox/tests/…/Support/InboxSharedPostgres.cs` (nova):** o estático `Server`, com `Image = "postgres:18"`, o delegado da D2, o `MaxConnections` da D7 e a variável de diagnóstico, no molde do `WorkerSharedPostgres`.
- **`Support/ClassDatabase.cs` do inbox (nova):** o `GetConnectionString()` sobre o `SharedDatabase`.
  - A `PostgresOnlyFixture.Postgres` passa a ser desse tipo, e os 9 usos de `fixture.Postgres.GetConnectionString()` nas classes, mais o da `IssuerTokenFactory`, não mudam.
  - As três fixtures de host trocam o `_postgres` privado pelo banco da classe. A `ConnectionString` da `ReconciliationFactoryFixture` continua.
- **As fixtures de host** descartam o host antes do banco, pela spec viva, e o banco é apagado com `DROP DATABASE … WITH (FORCE)`.
  - **Hoje** a `InboxFactoryFixture` descarta só o contêiner no `IAsyncLifetime.DisposeAsync`. O host da WAF é descartado pelo xUnit, por `IAsyncDisposable`.
  - **A ordem nova:** o `DisposeAsync` da fixture descarta a WAF antes do banco. O apply confere que o xUnit não descarta duas vezes, e o `SharedDatabase` já é idempotente.
- **`tests/CrossAppTaskStoreCompatibility.Tests/Support/CrossAppSharedPostgres.cs` (nova):** imagem `pgvector/pgvector:pg18` e o delegado que lança (D2).
  - Cada classe troca o campo `PostgreSqlContainer _postgres` por um `SharedDatabase` criado no `InitializeAsync` (`CreateEmptyAsync`) e apagado no `DisposeAsync`.
  - Os usos de `_postgres.GetConnectionString()` passam a `_database.ConnectionString`. São 6 arquivos, só na fixture de cada um, sem mudar caso, nome ou asserção.
- **`tests/ApiConnectorsRoundTrip.Tests/Support/ApiConnectorsSharedPostgres.cs` (nova):** o mesmo, e a `RoundTripFixture` troca o `_apiPostgres` pelo banco vazio da classe, descartado depois dos hosts (`:110-117` já descarta os hosts antes).

## O que o apply mudou (14/12/2026, sobre `89cf527`)

Saídas em `~/.cache/buteco-agents/inbox-tests-postgres-compartilhado/` (`apply/`, `guardas/`, `diag/`). Roteiros:
`356-rodada.sh` (VM registrada antes e depois de cada passo, não larga com contêiner de outro dono), `356-guarda.py`,
`356-guardas.sh` e `356-diag.sh`, em `~/.cache/buteco-agents/bin/`.

### O cliente Docker (D3): dependência explícita

- **A API pública do Testcontainers 4.13.0 não lista nem remove contêiner.** Conferido no assembly: o
  `TestcontainersClient` e o `DockerContainerOperations` são `internal`. O único caminho público até o daemon, o
  `TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder()`, já devolve um tipo do
  `Docker.DotNet`. A segunda opção da decisão do dono não existe nesta versão.
- **Por isso:** `Docker.DotNet.Enhanced` 4.3.3, a versão que o Testcontainers 4.13.0 resolve (lida no
  `project.assets.json`), entra no `Directory.Packages.props`, com o comentário de que sobe junto com o Testcontainers,
  e a `PackageReference` nos cinco `.csproj` que vinculam o arquivo. Os tipos usados (`DockerClient`,
  `ListContainersAsync`, `RemoveContainerAsync`, `InspectContainerAsync`, `CreateContainerAsync`,
  `DockerContainerNotFoundException`) foram conferidos na 4.3.3. O cliente usa o mesmo endpoint do Testcontainers.
- **O build do api e do workers** continua com os mesmos avisos de antes (`NU1903` do `SSH.NET` e do
  `Microsoft.Bcl.Cryptography`, que vêm do Testcontainers e do api); nenhum aviso novo.
- **O log de teste:** a linha `[buteco.tests.shared-postgres] limpeza de órfãos: N com o rótulo, M removidos, K sem dono
  registrado` vai ao stderr do testhost. O `dotnet test` só a mostra com `--logger "console;verbosity=normal"` ou
  quando o testhost aborta; na verbosidade padrão do roteiro ela não aparece (conferido nas rodadas completas). Ela
  sempre vai ao arquivo de `BUTECO_TESTES_PG_DIAGNOSTICO`, quando a variável existe, e o `StartupCleanup` guarda o
  resultado no processo.

### Desvios do design

1. **D9, as classes do CrossApp e a `RoundTripFixture`:** em vez de trocar `_postgres` por `_database` em todos os usos,
   cada projeto ganhou um `EmptyDatabase` com a superfície do contêiner (`StartAsync`, `GetConnectionString()`,
   `DisposeAsync`). Cada classe muda só o campo (5 linhas → 2) e o `using` do Testcontainers; o resto do arquivo fica
   igual. O `EmptyDatabase` mora no mesmo arquivo da instância (`Support/CrossAppSharedPostgres.cs`,
   `Support/ApiConnectorsSharedPostgres.cs`). Sem mudança de caso, nome ou asserção.
2. **D3, o guarda "sem a chamada da limpeza" (premissa falsa):** o design dizia que tirar a chamada do `StartAsync`
   faria o cenário 1 reprovar, mas o cenário 1 chama a limpeza direto, sem passar pelo `StartAsync`. Pelo critério de
   parada, segue e registra: o guarda da chamada passa a ser o cenário 6, que afirma o `StartupCleanup` (só existe se o
   `StartAsync` chamou a limpeza), e entrou um defeito a mais, "sem a remoção", para os cenários 1 e 4. As duas linhas
   da chamada ficaram juntas (`StartupCleanup = await RemoveOrphansAsync(); Report(StartupCleanup);`) para o defeito
   ser só a chamada.
3. **D3, os cenários:** são seis no `InboxSharedPostgresTests`, mais três do D2 (bancos distintos, a última migration
   no template, o descarte sem sessão). O cenário 3 desloca o instante relido em 500 ms, para a comparação exata
   reprovar de forma determinística.
4. **D6, o leitor do teste do seletor:** o `VINCULO_DO_SERVIDOR` do `test_selecionar_testes.py` exigia o caminho
   `…\tests\Shared\`, e os dois projetos de `tests/` vinculam por `..\Shared\`. O seletor resolvia certo (o plano já
   trazia os cinco); a expressão do teste passou a aceitar os dois caminhos, como a do `RawHttpServer.cs` já fazia.
5. **D4, o caso nomeado do defeito 1:** o `NewPair` não passa pela retentativa da Session, nos dois lados (abaixo). Os
   casos que o guardam são o `SamePair` e o `AfterTimeout`.
6. **Os testes de apoio do CrossApp e do ApiConnectors** afirmam também que o template é inalcançável
   (`TheTemplate_IsUnreachable`: o pedido lança, com `[vazio]` na mensagem).

### As rodadas antes dos guardas (tarefa 2.7)

`apply/02-completas/`, `AMOSTRA=2`, VM vazia antes e depois de cada suíte:

| Suíte | Casos | Duração (`dotnet test`) | Contêineres (`podman events`) | CPU mín. / mediana |
|---|---|---|---|---|
| inbox | 371 (371 ok, 0 falha, 0 ignorado) | 32 s | 1 `postgres:18` | 100 / 100 |
| rt-crossapp | 27 (27, 0, 0) | 19 s | 1 `pgvector:pg18` | 100 / 100 |
| rt-connectors | 15 (15, 0, 0) | 38 s | 1 `pgvector:pg18` | 100 / 100 |

Os casos a mais são só os de apoio: 9 no inbox, 3 em cada `tests/`. Duração de orientação, fora da série.

### Os guardas (convenção 15)

Cada defeito sozinho, a cópia com `sha256`, a classe filtrada em 3 rodadas válidas (CPU 100 do início ao fim) com o
defeito e 3 revertido; a reversão conferida pelo `sha256` e pelo diff contra o HEAD. Nenhuma rodada descartada, salvo
as do template, abaixo.

| Id | Defeito | Classe | Com o defeito | Revertido |
|---|---|---|---|---|
| d1 | sem a retentativa da Session no 23505 (`ContactSessionResolver.cs:24`, filtro `when (false && …)`) | `ContactSessionResolverTests` | `SamePair` e `AfterTimeout` reprovam **3/3** (23505 escapa); o `NewPair` passa 3/3 | 3/3 verdes |
| d2 | sem o detach do Contact no 23505 (`:121`) | `ContactSessionResolverTests` | **0/3**: nada reprova | 3/3 verdes |
| d3 | sem `DetachAddedEntities()` no 23505 da criação (`InboundMessageOrchestrator.cs:78`) | `InboundMessageOrchestratorTests` | **3/3** | 3/3 |
| d4 | conflito de `xmin` no append como sucesso (`:131-143` → `return true`) | `InboundMessageOrchestratorTests` | **3/3** | 3/3 |
| d5 | o perdedor do claim segue (`DebounceSweepService.cs:178`, sem o `return`) | `DebounceRestartAndConcurrencyTests` | **3/3** | 3/3 |
| d6 | o perdedor da reivindicação segue (`DispatchReconciliationService.cs:277`, `return pendingDispatch`) | `DispatchReconciliationTests` | **3/3** | 3/3 |
| tpl | sem o filtro do índice único parcial (`20260810165646_AddPendingDispatch.cs:43-44`) | `DebounceSessionSerializationTests` | **3/3 vermelhas**: o `DispatchingWithinMaxWait_StillHoldsExpiredPending` reprova com 23505 no `IX_pending_dispatches_SessionId` na semeadura, e o caso nomeado **trava** (abaixo) | 3/3 |
| vz-crossapp | `CreateFromTemplateAsync` no `EmptyDatabase` | todo o CrossApp | **3/3**: 27 de 27 reprovam, o apoio e as classes | 3/3 |
| vz-connectors | idem | todo o ApiConnectors | **3/3**: 15 de 15 | 3/3 |
| l1 | sem a chamada da limpeza no `StartAsync` | `InboxSharedPostgresTests` | cenário 6 **3/3** | 3/3 |
| l2 | sem a remoção (`RemoveContainerAsync`) | `InboxSharedPostgresTests` | cenários 1 e 4 **3/3** | 3/3 |
| l3 | sem a comparação do instante (`return true`) | `InboxSharedPostgresTests` | cenário 4 **3/3** | 3/3 |
| l4 | comparação exata, sem a tolerância | `InboxSharedPostgresTests` | cenário 3 **3/3** | 3/3 |

- **O template (tpl) prova que o banco do template carrega as migrations do build:** o 23505 sai do índice que o defeito
  mudou. O caso nomeado, `SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst`, não
  reprova: fica em laço (testhost a ~75% de CPU). A primeira tentativa travou 40 min e foi parada à mão, com o arquivo
  restaurado da cópia (`sha256` conferido). A segunda rodou com `--blame-hang-timeout 90s`: 5 rodadas descartadas por
  CPU (mín. 58 a 76) e 3 válidas, todas com o testhost derrubado no caso nomeado (`Completed="False"` na sequência do
  blame, em `guardas/tpl/blame/`). O guarda está de pé (a suíte fica vermelha), mas o caso trava em vez de reprovar:
  registrado no `02`. Os dumps do blame (89 GB no `TestResults/` do worktree, ignorado pelo git) foram apagados; os
  guardas seguintes rodaram com `--blame-hang-dump-type none`.
- **Discriminação na baseline (d1, d2),** no worktree `356-baseline`, com o contêiner próprio de antes:
  - d1: igual à change, 3/3 com o `SamePair` e o `AfterTimeout` reprovando e o `NewPair` passando. A fixture nova não
    enfraqueceu o guarda; o caso nomeado no design é que não passa por aquele `catch`;
  - d2: igual à change, 0/3. **Guarda fraco anterior à fatia**: o detach do Contact não tem caso que o veja. Item em
    aberto no `02`; a classe fica no servidor compartilhado.

### A limpeza entre processos (#370)

- A rodada do guarda do template que travou foi encerrada com `kill -9` no testhost. O servidor dela ficou de pé, com
  os três rótulos do dono (PID 35468). **A rodada seguinte do inbox o removeu na subida:** "limpeza de órfãos: 1 com o
  rótulo, 1 removidos, 0 sem dono registrado". É o caso da #370 provado entre processos, e não só pelos cenários.
- Nenhuma outra rodada do apply deixou servidor para trás.

### `max_connections` e o `ProcessExit` (D7, tarefas 6.1 e 6.2)

`diag/`, servidor a 1000, amostrador por rótulo a cada 3 s (o `podman exec` alonga o intervalo real):

| Suíte | Pico de conexões de cliente | Ativas no pico | Bancos com conexão | Amostras | Valor final |
|---|---|---|---|---|---|
| inbox | 21 | 2 | 10 | 10 | nulo (padrão 100) |
| rt-crossapp | 7 | 1 | 7 | 5 | nulo |
| rt-connectors | 11 | 1 | 6 | 10 | nulo |

Os três ficam abaixo de 50, e a regra deixa o padrão da imagem. A amostra é curta (as suítes duram 20 a 37 s);
a medida se refaz quando a fixture mudar.

**O `ProcessExit`:** nas três suítes, o arquivo de diagnóstico tem "descarte começou" e **nunca** "descarte terminou",
e o servidor não existia mais 5 s depois. O processo é encerrado no meio do `DisposeAsync` do handler: a remoção
chega ao daemon às vezes, e às vezes não (o caso da tarefa 7.9 da F5). A hipótese da D3 se confirma em parte: o
handler não termina. A limpeza na subida não depende dele.

### O api e o workers completos (tarefa 7.7, fora da série)

`apply/07-api-workers/`, VM vazia antes e depois:

| Suíte | Casos | Duração | Contêineres | CPU mín. / mediana | Veredito |
|---|---|---|---|---|---|
| `apps/api` | 2644 (2643 ok, 0 falha, **1 ignorado**), 6 threads | 8 min 26 s | 25 `pgvector:pg18` + 2 `rabbitmq` | 39 / 58 | APROVADA |
| `apps/workers` | 584 (584 ok, 0, 0) | 3 min 17 s | 1 `pgvector:pg18` + 9 `rabbitmq` | 100 / 100 | APROVADA |

O ignorado do api é a `IdentityTokenPruneQueryPlanTests.FourQueries_With150kTokens_StayUnder100Ms` (sem
`BUTECO_MEDICAO=1`), o da #381, como a D8 previu. O arquivo compartilhado mudou, e as duas suítes passam com ele.

### A varredura (D5, tarefa 3.1)

`apply/03-varredura.txt`: as únicas ocorrências são as dos testes de apoio (`pg_database` e `pg_stat_activity`, sempre
com `datname = @name` do próprio banco) e os comentários do `max_connections`. Nenhuma consulta sem filtro.

### O seletor (D6, tarefas 5.1 a 5.3)

`apply/05-seletor/log.txt`: com o vínculo tirado de cada um dos três projetos novos, um de cada vez, o
`test_mudar_so_o_servidor_postgres_seleciona_exatamente_quem_o_vincula` reprova nomeando o projeto que falta;
restaurado (`sha256` igual), passa. `python3 -B -m unittest discover -s scripts/tests`: 18 OK. `check-docs.py`: OK.

### A série do fechamento (tarefa 7.3, 14 e 15/12/2026)

Change em `167d382`, baseline em `89cf527` (worktree `356-baseline`, limpo), a D8 como registrada antes da série. Saída
em `~/.cache/buteco-agents/inbox-tests-postgres-compartilhado/serie/` (roteiro `356-serie.sh`, leitor `356-tabela.py`).

- **Antes de cada rodada:** `git fetch` e diff da `origin/main` contra `89cf527`: vazio nas 8 rodadas. VM vazia
  (`podman ps -a`) na largada e no fim de todas as 26 janelas; nenhum contêiner de outro dono.
- **Pares:** (c1 b1), (b2 c2), (c3 b3) com as quatro suítes, e (b4 c4) só do `rt-inbox`, pela regra do mínimo de 3
  comparáveis por lado e por suíte: a b2 do `rt-inbox` ficou com CPU mín. 48. O par foi rodado pela regra registrada
  antes da série, e não para desfazer sobreposição. A c4 ficou com CPU mín. 53 e também fica fora; as comparáveis do
  `rt-inbox` são b1, b3, b4 e c1, c2, c3.
- **Sem `--blame-hang-timeout`:** nenhuma rodada travou; os `TestResults/` dos dois worktrees ficaram vazios, sem dump.
- **Builds** (uma vez por lado e por suíte, fora das janelas): todos com exit 0.

| Rodada | Suíte | Duração (janela) | Casos | Contêineres (`podman events`) | CPU mín. / mediana (a cada 2 s) | Load (1 min) | VM antes → depois | Veredito | Comparável |
|---|---|---|---|---|---|---|---|---|---|
| c1 | inbox | 39.4 s | 371 (371 ok, 0 falha, 0 ignorado) | 1 postgres:18 | 100 / 100 | 6.34 | 0 ct, 4953 MB → 0 ct, 4911 MB | APROVADA | sim |
| b1 | inbox | 44.6 s | 362 (362 ok, 0 falha, 0 ignorado) | 27 postgres:18 | 72 / 79 | 7.49 | 0 ct, 4866 MB → 0 ct, 4785 MB | APROVADA | sim |
| b2 | inbox | 41.4 s | 362 (362 ok, 0 falha, 0 ignorado) | 27 postgres:18 | 90 / 100 | 7.28 | 0 ct, 4748 MB → 0 ct, 4665 MB | APROVADA | sim |
| c2 | inbox | 39.7 s | 371 (371 ok, 0 falha, 0 ignorado) | 1 postgres:18 | 100 / 100 | 3.90 | 0 ct, 4770 MB → 0 ct, 4851 MB | APROVADA | sim |
| c3 | inbox | 34.8 s | 371 (371 ok, 0 falha, 0 ignorado) | 1 postgres:18 | 100 / 100 | 5.82 | 0 ct, 4889 MB → 0 ct, 4876 MB | APROVADA | sim |
| b3 | inbox | 53.0 s | 362 (362 ok, 0 falha, 0 ignorado) | 27 postgres:18 | 100 / 100 | 5.18 | 0 ct, 4833 MB → 0 ct, 4807 MB | APROVADA | sim |
| c1 | rt-crossapp | 24.8 s | 27 (27 ok, 0 falha, 0 ignorado) | 1 pgvector:pg18 | 100 / 100 | 5.03 | 0 ct, 4899 MB → 0 ct, 4869 MB | APROVADA | sim |
| b1 | rt-crossapp | 53.1 s | 24 (24 ok, 0 falha, 0 ignorado) | 24 pgvector:pg18 | 100 / 100 | 6.40 | 0 ct, 4765 MB → 0 ct, 4744 MB | APROVADA | sim |
| b2 | rt-crossapp | 49.3 s | 24 (24 ok, 0 falha, 0 ignorado) | 24 pgvector:pg18 | 100 / 100 | 7.85 | 0 ct, 4661 MB → 0 ct, 4635 MB | APROVADA | sim |
| c2 | rt-crossapp | 32.4 s | 27 (27 ok, 0 falha, 0 ignorado) | 1 pgvector:pg18 | 100 / 100 | 4.84 | 0 ct, 4841 MB → 0 ct, 4877 MB | APROVADA | sim |
| c3 | rt-crossapp | 23.5 s | 27 (27 ok, 0 falha, 0 ignorado) | 1 pgvector:pg18 | 100 / 100 | 4.75 | 0 ct, 4861 MB → 0 ct, 4872 MB | APROVADA | sim |
| b3 | rt-crossapp | 54.5 s | 24 (24 ok, 0 falha, 0 ignorado) | 24 pgvector:pg18 | 100 / 100 | 6.67 | 0 ct, 4808 MB → 0 ct, 4741 MB | APROVADA | sim |
| c1 | rt-connectors | 42.5 s | 15 (15 ok, 0 falha, 0 ignorado) | 1 pgvector:pg18 | 100 / 100 | 4.54 | 0 ct, 4892 MB → 0 ct, 4955 MB | APROVADA | sim |
| b1 | rt-connectors | 39.9 s | 12 (12 ok, 0 falha, 0 ignorado) | 5 pgvector:pg18 | 100 / 100 | 5.17 | 0 ct, 4738 MB → 0 ct, 4790 MB | APROVADA | sim |
| b2 | rt-connectors | 39.7 s | 12 (12 ok, 0 falha, 0 ignorado) | 5 pgvector:pg18 | 97 / 100 | 4.64 | 0 ct, 4648 MB → 0 ct, 4751 MB | APROVADA | sim |
| c2 | rt-connectors | 40.1 s | 15 (15 ok, 0 falha, 0 ignorado) | 1 pgvector:pg18 | 100 / 100 | 5.84 | 0 ct, 4883 MB → 0 ct, 4919 MB | APROVADA | sim |
| c3 | rt-connectors | 37.2 s | 15 (15 ok, 0 falha, 0 ignorado) | 1 pgvector:pg18 | 100 / 100 | 4.39 | 0 ct, 4862 MB → 0 ct, 4883 MB | APROVADA | sim |
| b3 | rt-connectors | 41.9 s | 12 (12 ok, 0 falha, 0 ignorado) | 5 pgvector:pg18 | 100 / 100 | 5.73 | 0 ct, 4739 MB → 0 ct, 4789 MB | APROVADA | sim |
| c1 | rt-inbox | 64.1 s | 16 (16 ok, 0 falha, 0 ignorado) | 6 pgvector:pg18; 6 postgres:18; 6 rabbitmq:4.3-management | 95 / 100 | 5.63 | 0 ct, 4953 MB → 0 ct, 4857 MB | APROVADA | sim |
| b1 | rt-inbox | 54.5 s | 16 (16 ok, 0 falha, 0 ignorado) | 6 pgvector:pg18; 6 postgres:18; 6 rabbitmq:4.3-management | 100 / 100 | 7.49 | 0 ct, 4780 MB → 0 ct, 4725 MB | APROVADA | sim |
| b2 | rt-inbox | 73.5 s | 16 (16 ok, 0 falha, 0 ignorado) | 6 pgvector:pg18; 6 postgres:18; 6 rabbitmq:4.3-management | 48 / 56.5 | 7.32 | 0 ct, 4765 MB → 0 ct, 4762 MB | APROVADA | fora: CPU mín. 48 |
| c2 | rt-inbox | 54.4 s | 16 (16 ok, 0 falha, 0 ignorado) | 6 pgvector:pg18; 6 postgres:18; 6 rabbitmq:4.3-management | 100 / 100 | 7.72 | 0 ct, 4915 MB → 0 ct, 4888 MB | APROVADA | sim |
| c3 | rt-inbox | 57.9 s | 16 (16 ok, 0 falha, 0 ignorado) | 6 pgvector:pg18; 6 postgres:18; 6 rabbitmq:4.3-management | 100 / 100 | 3.87 | 0 ct, 4885 MB → 0 ct, 4834 MB | APROVADA | sim |
| b3 | rt-inbox | 53.6 s | 16 (16 ok, 0 falha, 0 ignorado) | 6 pgvector:pg18; 6 postgres:18; 6 rabbitmq:4.3-management | 100 / 100 | 6.39 | 0 ct, 4793 MB → 0 ct, 4674 MB | APROVADA | sim |

**Todas as 26 janelas aprovadas, sem reprovado e sem ignorado.** O número de contêineres por imagem foi o mesmo em
todas as rodadas de cada lado: inbox 27 → 1, `rt-crossapp` 24 → 1, `rt-connectors` 5 → 1, `rt-inbox` 18 nos dois.

**Decisão pela D8, por suíte** (mediana e faixa das 3 comparáveis de cada lado):

| Suíte | Baseline: mediana [faixa] | Change: mediana [faixa] | Faixas | Decisão | D4 da #352 |
|---|---|---|---|---|---|
| `apps/inbox` | 44,6 s [41,4–53,0] | 39,4 s [34,8–39,7] | separadas | **ganho afirmado: −5,2 s** | [E] −5 a −10 s: dentro |
| `CrossAppTaskStoreCompatibility` | 53,1 s [49,3–54,5] | 24,8 s [23,5–32,4] | separadas | **ganho afirmado: −28,3 s** | [E] `tests/` −5 a −10 s: acima, porque são 24 contêineres e não 10 (a classe por teste) |
| `ApiConnectorsRoundTrip` | 39,9 s [39,7–41,9] | 40,1 s [37,2–42,5] | sobrepostas | **inconclusivo** em duração; o ganho é de contêineres (5 → 1) | — |
| `InboxOrchestratorRoundTrip` (controle) | 54,5 s [53,6–68,0] | 57,9 s [54,4–64,1] | sobrepostas | sem mudança, como esperado de controle | — |

- **O ApiConnectors (decisão do dono, 15/12/2026):** o ganho dessa suíte é de contêineres, 5 → 1 por rodada, com menos
  memória na VM (#370), e não de duração. A migração do api do zero por classe, que o `[vazio]` exige, domina o tempo,
  e a subida economizada de 4 contêineres some no ruído desta máquina. A fatia não afirma ganho de duração nele.
- **O controle** não mudou de binário nem de código. A diferença entre os lados (+3,4 s de mediana, faixas
  sobrepostas) é ruído da máquina, e a leitura das outras três se faz com ela ao lado: o ganho do inbox (5,2 s) e o do
  CrossApp (28,3 s) ficam acima dela e com faixas separadas.
- **Ganho somado nas duas suítes afirmadas:** ~33,5 s por rodada.

**Os nomes** (a lista por classe e caso do `.trx` da b1 contra cada rodada da change): nenhum nome ausente em nenhuma
suíte e rodada. Os casos a mais são só os de apoio: 9 da `InboxSharedPostgresTests`, 3 da `CrossAppSharedPostgresTests`
e 3 da `ApiConnectorsSharedPostgresTests`. O `rt-inbox` é idêntico nos dois lados.

**As classes de prazo** (inbox, soma das durações dos casos de cada classe, em segundos; todos os casos aprovados nos
dois lados; a parada abaixo de 10 s da `InboxShutdownUnderKestrelTests` é afirmada pelo próprio caso e passou em todas):

| Classe | Casos | Baseline b1 / b2 / b3 | Change c1 / c2 / c3 | Mediana b → c | Maior caso b / c |
|---|---|---|---|---|---|
| `InboxShutdownUnderKestrelTests` | 4 | 22.4 / 23.4 / 23.4 | 23.6 / 22.4 / 23.5 | 23.4 → 23.5 | 8.5 / 9.3 |
| `DispatchShutdownTests` | 2 | 9.9 / 9.8 / 10.2 | 9.9 / 10.0 / 10.5 | 9.9 → 10.0 | 8.8 / 9.1 |
| `DebounceRestartAndConcurrencyTests` | 2 | 3.1 / 3.2 / 2.2 | 3.1 / 2.4 / 2.6 | 3.1 → 2.6 | 1.9 / 1.8 |
| `DebounceSweepServiceTests` | 10 | 6.2 / 7.6 / 7.4 | 6.1 / 8.3 / 5.9 | 7.4 → 6.1 | 1.5 / 1.4 |
| `IssuerKeysLifecycleTests` | 10 | 11.7 / 11.8 / 10.6 | 12.6 / 7.8 / 10.0 | 11.7 → 10.0 | 2.5 / 3.2 |

Nenhuma classe de prazo ficou mais lenta além do ruído: a contenção do servidor único não aparece nelas. A #61
(`DebounceSweepServiceTests`) não apareceu em nenhum lado, e isso não conta como correção (o mesmo cuidado da D10 da F2).

**A varredura final** (tarefa 7.2, `serie/varredura-final.txt`, sobre `167d382`) é igual à do apply: só os testes de
apoio, filtrados pelo próprio banco.

## Árvore do que muda

```
tests/Shared/SharedPostgresServer.cs                         rótulo do dono e limpeza de órfãos (D3)
Directory.Packages.props                                     Docker.DotNet.Enhanced 4.3.3 (D3, no apply)
apps/api/tests/…/Buteco.Api.Tests.csproj, apps/workers/tests/…/Buteco.Workers.Tests.csproj   a PackageReference
apps/inbox/tests/Buteco.Inbox.Tests/
  Buteco.Inbox.Tests.csproj                                  vínculo (D6)
  Support/InboxSharedPostgres.cs                             novo (D9)
  Support/ClassDatabase.cs                                   novo (D9)
  Support/InboxFactoryFixture.cs                             banco do template, descarte host → banco
  Support/OrchestrationFactoryFixture.cs                     idem
  Support/ReconciliationFactoryFixture.cs                    idem
  Support/PostgresOnlyFixture.cs                             idem, Postgres → ClassDatabase
  InboxSharedPostgresTests.cs                                novo: template, descarte, órfãos (D2, D3)
tests/CrossAppTaskStoreCompatibility.Tests/
  CrossAppTaskStoreCompatibility.Tests.csproj                vínculo
  Support/CrossAppSharedPostgres.cs                          novo, template inalcançável, e o EmptyDatabase
  CrossAppSharedPostgresTests.cs                             novo: banco vazio, descarte
  *CompatibilityTests.cs, HttpToolTestExecutionAgreementTests.cs   só a fixture de cada classe
tests/ApiConnectorsRoundTrip.Tests/
  ApiConnectorsRoundTrip.Tests.csproj                        vínculo
  Support/ApiConnectorsSharedPostgres.cs                     novo, template inalcançável, e o EmptyDatabase
  Support/RoundTripFixture.cs                                banco vazio por classe
  ApiConnectorsSharedPostgresTests.cs                        novo: banco vazio, descarte
tests/InboxOrchestratorRoundTrip.Tests/                      nada
scripts/tests/test_selecionar_testes.py, selecao-esperada.md conjunto literal dos cinco (D6)
docs/inventario-testes.md, docs/development.md, 02-HISTORICO_E_STATUS.md
openspec/changes/archive/2026-12-15-inbox-tests-postgres-compartilhado/   esta change (arquivada)
```

Nada em `libs/`, em `apps/*/src` nem no `apps/frontend`. Os testes novos estão listados acima. O frontend não muda, e por isso não há teste dele nesta change.

## Risks / Trade-offs

- **[A limpeza remove o servidor de uma rodada viva]** → só remove com os três rótulos do dono, desta máquina, e com o processo inexistente ou com outro instante de início. Contêiner sem rótulo de dono nunca é removido. Os cenários 2 e 3 da D3 guardam isso.
- **[Mudar o arquivo vinculado quebra o api ou o workers]** → o seletor escolhe as cinco suítes, e o fechamento roda o api e o workers completos.
- **[O inbox passa do pico de 50 conexões]** → a D7 mede e fixa por regra. O que muda é um `-c` registrado, e não a fixture.
- **[As intermitentes do inbox (#61, #371) ou do `rt-inbox` (#176) aparecem na série]** → a regra assimétrica, mais o comentário na issue. Pelo critério do dono, a fatia não fecha vermelha. A discriminação contra a baseline diz se a fatia mudou alguma coisa.
- **[A `DebounceSweepServiceTests` muda de comportamento no servidor compartilhado e esconde a #61]** → o motor continua real. O que muda é a contenção do servidor, que fica registrada nas classes de prazo. Se a #61 sumir na série, isso não conta como correção sem prova (o mesmo cuidado da D10 da F2).
- **[O banco vazio por teste no CrossApp custa mais do que o contêiner por teste]** → é a D7 da #352. A migração continua, e a criação do banco custa menos que a subida do contêiner. A série decide.
- **[A hipótese do `ProcessExit` está errada]** → a correção não depende dela (D3). O diagnóstico só informa a #370.
- **[A #368 ("proxy already running") derruba uma classe inteira em 1 ms]** → apareceu na b2 do inbox. É inconclusiva pela regra quando a CPU cai. Com a CPU em 100, conta como reprovação de infraestrutura, e não da change: repete-se e se registra na #368. Menos contêineres por rodada deve torná-la mais rara, mas a fatia não afirma isso.
- **[Um processo do Podman diferente do da largada]** → `DOCKER_HOST` igual nos dois lados, pelo roteiro.

## Migration Plan

Só testes. Para reverter, basta reverter o merge. A limpeza de órfãos só remove contêineres de teste com o rótulo.

## Open Questions

Nenhuma. As três da proposta foram decididas pelo dono na revisão de 14/12/2026: a limpeza de órfãos no arquivo compartilhado (D3), o `rt-inbox` fora (D1 e Non-Goals) e o `ApiConnectorsRoundTrip` em `[vazio]` (D1).

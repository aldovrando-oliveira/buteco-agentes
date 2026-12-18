## Context

**Issue:** #386, F4a2 da #357. Ordem da F4: F4-0 → F4b → F4a1 → **F4a2** → F4c2 → #393 (tempo limite da VM) → F4c1 →
F4d. O escopo é o da D7 da `suites-dotnet-mais-leves`
(`openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/design.md`, F4), na parte do `apps/inbox` e de `tests/`.

**Base:** `main` em `b4d690e` (merge do PR #392, 18/12/2026). A branch é `test/386-inbox-logica-pura-fora-do-conteiner`,
no worktree `.claude/worktrees/inbox-logica-pura-fora-do-conteiner`. A baseline roda em `.claude/worktrees/386-baseline`,
destacado em `b4d690e`.

**Baseline** (`scripts/medicao/suite.sh --ignorado-reprova <386-baseline> <saida> build-inbox inbox build-rt-crossapp
rt-crossapp`, saída em `~/.cache/buteco-agents/inbox-logica-pura-fora-do-conteiner/baseline/`, com o `nomes.txt` do
`nomes-trx.py`). **Resultado (18/12/2026), código 0:**

| Suíte | Veredito | Contagem | Duração | Contêineres (`podman events`) | CPU mín./mediana |
|---|---|---|---|---|---|
| `inbox` | `APROVADA` | 371 aprovados, 0 reprovados, 0 ignorados | 36,6 s | 1 (`postgres:18`) | 100 / 100 |
| `rt-crossapp` | `APROVADA` | 27 aprovados, 0 reprovados, 0 ignorados | 22,2 s | 1 (`pgvector:pg18`) | 100 / 100 |

O `nomes.txt` tem 398 resultados. Os 14 desta fatia são: 3 da `FixtureIssuerKeysWaitTests` (um por linha da Theory), 1
da `IssuerTokenSchemeSelectionTests`, 8 da `IssuerTokenStartupValidationTests` (a Theory tem 4 linhas) e 2 da
`EnabledLlmModelsCrossAppCompatibilityTests`.

**O que a leitura da `main` do dia mostrou**, classe por classe (conferido no código, não só no inventário):

| Classe | Fixture hoje | O que a asserção decisiva lê | Casos (resultados) |
|---|---|---|---|
| `IssuerTokenSchemeSelectionTests` | `PostgresOnlyFixture` (banco do template), host pela `IssuerTokenFactory` | `GET /health` com `Bearer a.b.c` = 200 | 1 |
| `IssuerTokenStartupValidationTests` | `PostgresOnlyFixture` | o boot real que falha sem issuer ou com issuer inválido (antes de qualquer acesso ao banco); a validação pura da tabela de clientes; o log de boot `Validação do token do emissor ligada` (`IssuerTokenStartupValidation.cs:59-62`) | 5 (8) |
| `FixtureIssuerKeysWaitTests` | as três fixtures reais, criadas no caso | `TimeoutException` "as chaves do emissor de teste não foram obtidas" no `InitializeAsync`, com as chaves seguras | 1 (3) |
| `EnabledLlmModelsCrossAppCompatibilityTests` | `IAsyncLifetime`: banco vazio no servidor compartilhado e as migrations do api do zero, **por caso** | `TheMirrorMigration_…`: duas constantes `SeedSql`. `WorkersReads_…`: o banco migrado | 2 |

**O boot do inbox sem banco** (é o que decide a D1 a D3):

- O `GET /health` vem de `AddHealthChecks()` sem nenhum check (`Program.cs:20`) e de `MapHealthChecks("/health")`
  (`:148`). Não toca o banco.
- As validações de boot rodam depois do `Build()` e antes do `app.Run()` (`Program.cs:133-142`), e não resolvem o
  `AppDbContext`. O log de `ValidateIssuerTokenConfiguration` sai nesse ponto.
- Os serviços de fundo que leem o banco, o `DebounceSweepService` e o `DispatchReconciliationService`, consultam só no
  tick do timer, e a consulta está num `try` que registra a falha e espera o tick seguinte
  (`DebounceSweepService.cs`, catch em `ProcessDueDispatchesAsync`; `DispatchReconciliationService.cs:99`). Uma falha
  de conexão não derruba o host.
- O `IssuerKeysRefreshService` busca as chaves pelo cliente nomeado `IssuerKeys`, que nos testes é o handler do
  `TestIssuer`. Não toca o banco.

## Goals / Non-Goals

**Goals:**

- As 3 classes do inbox e o caso do espelho sem banco (D1 a D4), sem mudar produção e sem mudar nome de caso.
- O guarda da D5 da #357 por classe extraída, pelo `scripts/medicao/guarda.py`.
- O `inbox`, o `rt-crossapp` e o que o seletor escolher, verdes pelo `suite.sh --ignorado-reprova`, com código 0.
- O inventário atualizado.

**Non-Goals:**

- Ganho de tempo: sem série e sem comparação com a D4 (decisão de 15/12/2026 na #357).
- As classes de mesmo nome do `apps/connectors` (texto da #386).
- A `DebounceMessageInstantTests` (pede porta, D7 da #357) e o resto da coleção `InboxHostCompositionCollection`.
- O `apps/api`. Os dois `using` da `TokenEntryStorageHandlerTests` (comentário na #386) ficam para a próxima mudança no
  arquivo.

## Decisions

### D1. O host real sem banco: `NoDatabase` e a `IssuerTokenFactory`

**`Support/NoDatabase.cs`**, com `public const string ConnectionString = "Host=127.0.0.1;Port=1;Database=sem-banco;Username=sem-banco;Password=sem-banco"`.

- **Por que `127.0.0.1:1`:** a conexão é recusada na hora, sem DNS e sem rede. Um nome `.invalid` passaria pelo resolvedor
  a cada tick dos serviços de fundo.
- **Não é dublê de banco** (requisito "Dublê só nas formas aceitas"): nenhum dado passa por ele. Qualquer caminho que
  tentasse ler ou gravar falharia com `NpgsqlException`, e o caso reprovaria. É isso que faz dele uma prova, e não um
  disfarce.

**`IssuerTokenFactory`** passa a receber `string connectionString` no construtor primário. O construtor de hoje,
`(PostgresOnlyFixture postgres, TestIssuer issuer, IssuerKeysSchedule? schedule = null, Dictionary<…>? configuration =
null)`, continua e repassa `postgres.Postgres.GetConnectionString()`.

- A `IssuerTokenValidationTests` e a `IssuerKeysLifecycleTests` continuam chamando o construtor de hoje, sem mudar nada.
- **Uma diferença de momento**, sem efeito: hoje a connection string é lida dentro do `AddDbContext`, quando o host é
  montado. Passa a ser lida quando a factory é criada. As duas leituras acontecem depois do `InitializeAsync` da fixture
  da classe, porque a factory é criada dentro do caso.

**`IssuerTokenSchemeSelectionTests`:** sai o `IClassFixture<PostgresOnlyFixture>`. O caso cria a
`IssuerTokenFactory(NoDatabase.ConnectionString, issuer)`. O corpo e a asserção não mudam.

- **O que deixa de ser visto:** o host com um banco que responde. A asserção não passa pelo banco (o `/health` não tem
  check, e o pipeline de autenticação não lê o banco).
- **Quem cobre o host com banco:** toda classe da `InboxFactoryFixture`, por exemplo a coleção
  `InboxHostCompositionCollection` (`RoleMatrixTests`, `NginxRouteCoverageTests`).

### D2. `IssuerTokenStartupValidationTests`: sem fixture, e o caso de log sai com prova

Sai o `IClassFixture<PostgresOnlyFixture>`, e o construtor primário perde o parâmetro.

- **Quatro casos nunca usaram o banco:** `WithoutIssuer_…` e `InvalidIssuer_…` (4 linhas) sobem a aplicação real pelo
  `RealApplication`, sem a `IssuerTokenFactory`, e falham no boot antes de qualquer acesso ao banco. O comentário da
  classe já diz isso em `:42`. `ClientPointingToUnknownSubject_…` e `RealClientTable_…` são puros. Nenhum deles muda.
- **`WithIssuer_BootLogsTheCheckedConfiguration` sai do banco com prova.** Ele passa a criar a
  `IssuerTokenFactory(NoDatabase.ConnectionString, new TestIssuer())`. A prova tem três partes:
  1. **No código:** o log afirmado é escrito em `IssuerTokenStartupValidation.cs:59-62`, chamado em `Program.cs:137`,
     antes do `app.Run()` (`:174`). Nesse ponto, nenhum serviço de fundo começou. Quando os serviços começam, a falha de
     banco deles é capturada (ver "Context").
  2. **Na rodada:** o caso aprova com um banco que recusa conexão. Se o boot dependesse do banco, ele reprovaria (o
     `_ = factory.Server` lançaria).
  3. **No guarda g2** (D5): sem o log, o caso reprova, rodando sem banco.
- **O que deixa de ser visto:** o boot com o banco de pé. O log não depende dele. **Quem cobre:** as classes das
  fixtures com banco sobem o mesmo `Program.cs` a cada rodada.

### D3. `FixtureIssuerKeysWaitTests`: as três fixtures com uma opção sem banco

As três fixtures (`InboxFactoryFixture`, `OrchestrationFactoryFixture` e `ReconciliationFactoryFixture`) ganham
`public bool WithoutDatabase { get; set; }`, ao lado da `IssuerKeysWait`, que já é uma opção de teste com o mesmo uso.

- **O `InitializeAsync` vira:** `if (!WithoutDatabase) { await PrepareDatabaseAsync(); }`, e depois a espera das chaves.
  - O `PrepareDatabaseAsync` (privado) recebe, sem mudança, as linhas de hoje: a cópia do template e a migração. Na
    `InboxFactoryFixture`, ela continua pelo `Services`, depois de montar o host.
  - **A espera fica numa linha só**, comum aos dois caminhos. É ela que o g3 tira (D5).
- **A connection string** (`DatabaseConnectionString`, ou `ConnectionString` na `ReconciliationFactoryFixture`) devolve
  `NoDatabase.ConnectionString` quando a opção está ligada. Desligada, a de hoje.
- **O `DisposeAsync`** já confere `_database is not null`, e não muda.
- **O caso** liga a opção junto com a `IssuerKeysWait`, no `Create` (`FixtureIssuerKeysWaitTests.cs:55-71`). O corpo e as
  asserções não mudam.

**Com a opção desligada, o caminho de hoje faz as mesmas chamadas, na mesma ordem.** Mesmo assim, o código das três
fixtures muda. **Decisão do dono (18/12/2026):** "fixture alterada em `[conc]` se prova, não se argumenta". Os guardas
das `[conc]` dessas fixtures são repetidos com a opção desligada (D5, c1 a c4 e c6). São a
`ContactSessionResolverTests` e a `InboundMessageOrchestratorTests` (`InboxFactoryFixture`), e a
`DispatchReconciliationTests` (`ReconciliationFactoryFixture`). A `OrchestrationFactoryFixture` não tem `[conc]`. A
`DebounceRestartAndConcurrencyTests` (`[conc]`) usa a `PostgresOnlyFixture`, que não muda.

- **O que o caso deixa de ver:** a espera depois do banco criado e migrado. A asserção é sobre a espera, que não lê o
  banco.
- **Quem cobre o caminho com banco:** toda classe dessas fixtures. Sem a espera, o primeiro pedido delas responderia
  `503`. O próprio caso diz isso no comentário da classe.
- **O banco que recusa conexão nos serviços de fundo:** a `OrchestrationFactoryFixture` usa o sweep a cada 50 ms. Nos 2 s
  da espera, os ticks registram a falha e seguem (ver "Context"). O caso não lê esses logs.

### D4. O caso do espelho: a classe perde o `IAsyncLifetime`, e o caso de banco cria o próprio

**O desvio do texto da #386, aprovado pelo dono em 18/12/2026** (proposta, desvio 1): o caso fica na `EnabledLlmModelsCrossAppCompatibilityTests`, porque
o nome no `.trx` é `CrossAppTaskStoreCompatibility.Tests.EnabledLlmModelsCrossAppCompatibilityTests.<Método>`. É a
classe que passa a não ter banco.

- **Sai** `: IAsyncLifetime`, com os campos `_postgres` e `_apiScopeFactory`, o `InitializeAsync` e o `DisposeAsync`.
- **`WorkersReads_APairFromTheSeed_AndAPairWrittenByTheApi`** faz, no próprio corpo e na mesma ordem, o que o
  `InitializeAsync` fazia: `var postgres = new EmptyDatabase(); await postgres.StartAsync();`, o `ServiceCollection`
  com o `ApiDbContext` e o `MigrateAsync`. Depois vem o corpo de hoje, num `try` com `finally { await
  postgres.DisposeAsync(); }`. O `CreateWorkerContext` passa a receber a connection string.
  - Hoje o banco é descartado no `DisposeAsync` da classe, depois do caso. Passa a ser descartado no fim do caso.
  - **`try`/`finally`, e não `await using`:** o `EmptyDatabase` (`tests/CrossAppTaskStoreCompatibility.Tests/Support/CrossAppSharedPostgres.cs:43`)
    tem `DisposeAsync`, mas não implementa `IAsyncDisposable`. O `Support/` do `tests/` não muda.
  - **O que ele afirma não muda:** as migrations reais do api, com a carga, lidas pelo contexto espelho. O
    `Assert.Equal(10, pairs.Count)` continua sobre um banco só do caso.
- **`TheMirrorMigration_HasTheSameSeedAsTheApiOne`** não muda de texto. Passa a rodar sem banco e sem migração.
- **O que deixa de ser visto:** nada. O caso nunca leu o banco. Só pagava o `InitializeAsync` da classe.

### D5. Os guardas: um defeito por classe extraída

Os guardas rodam pelo `scripts/medicao/guarda.py`, com a tabela em `rascunhos/guardas.json` (fora do git), no worktree da
change, **depois** da extração.

- Cada um pede 3 rodadas válidas com o defeito (CPU 100 do início ao fim), em que **todos** os casos nomeados reprovam,
  e 3 revertidas verdes, com o sha256 conferido.
- O filtro é `FullyQualifiedName~.<Classe>.`. Num caso de Theory, o `guarda.py` casa o nome antes do `(`, então cada
  linha conta.

| Id | Classe | Arquivo e linha (na `main` de hoje) | Defeito | Caso(s) que reprova(m) |
|---|---|---|---|---|
| g1 | `IssuerTokenSchemeSelectionTests` | `apps/inbox/src/Buteco.Inbox/Program.cs:145` (`app.UseAuthentication();`) | logo depois da linha, um middleware que responde `401` quando há `Authorization` e o usuário não ficou autenticado: o token inválido passa a mudar a resposta da rota anônima | `AnonymousRoute_WithInvalidJwt_StillAnswersByTheRoute` |
| g2 | `IssuerTokenStartupValidationTests` | `apps/inbox/src/Buteco.Inbox/Auth/IssuerTokenStartupValidation.cs:59-62` | sai o `logger.LogInformation(…)` da configuração conferida | `WithIssuer_BootLogsTheCheckedConfiguration` |
| g3 | `FixtureIssuerKeysWaitTests` | `apps/inbox/tests/Buteco.Inbox.Tests/Support/InboxFactoryFixture.cs`, a linha da espera no `InitializeAsync` (hoje `:91`; a linha nova é conferida depois da extração) | sai o `await TestAuthentication.WaitForIssuerKeysAsync(Services, IssuerKeysWait);` | `Initialize_WithTheKeysHeld_DoesNotFinishWithoutThem` (a linha `InboxFactoryFixture`) |
| g4 | `EnabledLlmModelsCrossAppCompatibilityTests` | `apps/workers/src/Buteco.Workers/Infrastructure/Migrations/20261119211417_AddLlmEnabledModels.cs:45` | `('openai', 'gpt-5.6-sol'),` vira `('openai', 'gpt-5.6-sol-espelho'),` (o espelho diverge da carga do api) | `TheMirrorMigration_HasTheSameSeedAsTheApiOne` |

- **Por que não tirar o `AllowAnonymous` no g1:** o `/health` está na lista de rotas anônimas esperadas pelo
  `ValidateRouteAuthenticationClassification` (`Program.cs:164-167`). Sem o `AllowAnonymous`, o boot cairia, e o caso
  reprovaria pela fixture, não pela asserção. O guarda pareceria mais forte do que é. O middleware do g1 é o defeito
  que a classe nomeia: um token inválido muda a resposta de uma rota anônima.
- **O g3 é código de teste** (proposta, desvio 2, aprovado nessa parte). O `casos` pede só a linha da `InboxFactoryFixture`. As outras duas
  linhas da Theory continuam com a espera e aprovam, e o `guarda.py` registra isso sem contar.
- **O g4 com o `WorkersReads_…`:** o defeito está na carga do espelho. O `WorkersReads_…` migra pelo api, então não
  reprova. Só o caso nomeado conta.
**Os guardas das `[conc]` das fixtures alteradas** (decisão do dono, 18/12/2026). São os defeitos da F3 (#356), da tabela
do `~/.cache/buteco-agents/bin/356-guarda.py`, que a F3 rodou pelo roteiro antigo. No cache da F3 não há
`guardas.json`: a tabela é convertida para o formato do `guarda.py`, sem mudar defeito, faixa nem trecho. As linhas
foram conferidas contra a `main` em `b4d690e` (18/12/2026), e todas batem. Todos rodam no worktree da change, depois da
seção 2, com a opção `WithoutDatabase` desligada, que é o padrão, e com o filtro `FullyQualifiedName~.<Classe>.`.

| Id (F3) | Classe `[conc]` | Arquivo e linha | Defeito | Caso(s) nomeado(s) | Na F3 |
|---|---|---|---|---|---|
| c1 (d1) | `ContactSessionResolverTests` | `Contacts/ContactSessionResolver.cs:24` | `when (IsUniqueViolation(exception))` vira `when (false && IsUniqueViolation(exception))` | `…_ConcurrentCallsSamePair_ResolveToSameContactWithoutDuplicatingContact`, `…_ConcurrentCallsAfterTimeout_ResolveToSingleNewSessionAndClosesThePrevious` | 3/3, com estes dois reprovando |
| c2 (d2) | `ContactSessionResolverTests` | `Contacts/ContactSessionResolver.cs:121` | sai o `dbContext.Entry(contact).State = EntityState.Detached;` | `…_ConcurrentCallsSamePair_ResolveToSameContactWithoutDuplicatingContact` | **0/3**, também na baseline: guarda fraco anterior, no `02` |
| c3 (d3) | `InboundMessageOrchestratorTests` | `Orchestration/InboundMessageOrchestrator.cs:78` | sai o `DetachAddedEntities();` | `ReceiveMessageAsync_ConcurrentCallsSameSession_ResolveToSinglePendingDispatch` | 3/3 |
| c4 (d4) | `InboundMessageOrchestratorTests` | `Orchestration/InboundMessageOrchestrator.cs:131-143` | o `catch (DbUpdateConcurrencyException)` passa a `return true;` | `ReceiveMessageAsync_ConcurrentCallsExistingPendingDispatch_AppendsAllMessagesWithoutLoss` | 3/3 |
| c6 (d6) | `DispatchReconciliationTests` | `Orchestration/DispatchReconciliationService.cs:277` | `return null;` vira `return pendingDispatch;` | `Tracked_TwoInstancesReconcilingTheSameRow_DeliverOnce` | 3/3 |

- **Os casos do c1:** a tabela da F3 nomeava o `NewPair` e o `AfterTimeout`. O registro da F3 mostra que reprovaram o
  `SamePair` e o `AfterTimeout`, e que o `NewPair` passou 3/3: o `NewPair` não passa por aquele `catch`. O `guarda.py`
  exige que **todos** os casos nomeados reprovem. Por isso, o c1 nomeia os dois que a F3 mediu reprovando.
- **O c2 roda de novo,** embora a F3 o tenha registrado como guarda fraco anterior. Se ficar 0/3, a discriminação roda no
  `386-baseline` com o mesmo defeito. Se lá também ficar 0/3, vale a regra de sempre: é guarda fraco anterior à fatia, a
  fixture fica, e o item no `02` é atualizado com esta fatia. Se reprovar na baseline e não na change, a fixture volta
  ao que era.
- **O c5 (o d5 da F3)** é da `DebounceRestartAndConcurrencyTests`, com o defeito em
  `Orchestration/DebounceSweepService.cs:178` (o `return;` do `catch (DbUpdateConcurrencyException)` do claim sai) e o
  caso `TwoInstances_CompetingForSameExpiredPendingDispatch_OnlyOneDispatches`. A classe usa a `PostgresOnlyFixture`
  e monta os próprios hosts (`BuildHost`), sem `WebApplicationFactory`. Nenhuma das três fixtures alteradas entra nela,
  e a `PostgresOnlyFixture` não está no diff da branch. Por isso o c5 não roda.

- **Os trechos** de cada linha são conferidos contra a árvore antes de gravar a tabela. O `guarda.py` aborta com 2 se
  não conferem.
- **Se um guarda não for provado:** a classe volta à fixture anterior (requisito "Troca de infraestrutura prova…"),
  salvo se a discriminação no worktree de baseline, com o mesmo defeito, também passar. Nesse caso é guarda fraco
  pré-existente: a classe fica, e o item vai para o `02`.

### D6. Nomes e "Pronto quando"

- **Nomes:** `compare-trx.py` do `.trx` da baseline contra o do fechamento, por suíte, e o `nomes.txt` dos dois. Nenhum
  caso sem par. Nenhum caso muda de classe, então nenhum nome muda.
- **Pronto quando:** `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida> build-inbox inbox build-rt-crossapp
  rt-crossapp` sai com código 0, com zero reprovados e zero ignorados na `contagem:`. **Toda suíte que o
  `scripts/selecionar-testes.py --passos` escolher sobre o diff da branch** roda também pelo `suite.sh
  --ignorado-reprova`, com código 0. A simulação de hoje, com os arquivos previstos, escolhe o `rt-inbox`
  (`InboxOrchestratorRoundTrip`), o `scripts` e o `check-docs`. Também entram os guardas g1 a g4 e c1 a c4 e c6
  provados (ou a exceção da D5 registrada), o `grep` de que só a `FixtureIssuerKeysWaitTests` liga a opção, o
  inventário atualizado e o `openspec validate --specs --strict` e o `scripts/check-docs.py` sem erro.
- **O `rt-inbox` não tem baseline nesta change**, como os `tests/` do seletor na F4a1. O fechamento dele vale pelo código
  0. A intermitente conhecida dele é a #176. Se ele reprovar, a ocorrência vai para o `02`, com o caso, a mensagem, a
  CPU e a saída, e para um comentário na #176. Depois a rodada se repete. **A repetição só vale porque esta change não
  toca o `rt-inbox`:** nenhum arquivo do `tests/InboxOrchestratorRoundTrip.Tests` muda, e ele está no plano só pela regra
  do seletor (decisão do dono, 18/12/2026).

### D7. O inventário

Em `docs/inventario-testes.md`:

- **As linhas das 3 classes do inbox** (escopo 1) e a da `EnabledLlmModelsCrossAppCompatibilityTests` (escopo de
  `tests/`) ganham o destino feito, com a change e a data.
- **A linha F4a2** da tabela de destino por fatia diz o que foi feito.
- **A frase de contagem do escopo 1** ("Contêineres por execução da suíte … = 27 Postgres") e o parágrafo do "host
  para auth" ganham o estado depois da F3 e desta change: um contêiner, e as cópias do template a menos.
- **A lista "D: 5"** ganha o destino das três.

Os números finais são os medidos no fechamento, não os desta lista.

## Árvore de pastas

Nenhuma pasta nova. Os arquivos tocados:

```
apps/inbox/tests/Buteco.Inbox.Tests/
├── FixtureIssuerKeysWaitTests.cs          (liga WithoutDatabase no Create)
├── IssuerTokenSchemeSelectionTests.cs     (sem IClassFixture; host sem banco)
├── IssuerTokenStartupValidationTests.cs   (sem IClassFixture; o caso de log sem banco)
└── Support/
    ├── InboxFactoryFixture.cs             (WithoutDatabase, PrepareDatabaseAsync)
    ├── IssuerTokenFactory.cs              (recebe a connection string; o construtor de hoje repassa)
    ├── NoDatabase.cs                      (novo: o endereço que recusa conexão)
    ├── OrchestrationFactoryFixture.cs     (WithoutDatabase, PrepareDatabaseAsync)
    └── ReconciliationFactoryFixture.cs    (WithoutDatabase, PrepareDatabaseAsync)
tests/CrossAppTaskStoreCompatibility.Tests/
└── EnabledLlmModelsCrossAppCompatibilityTests.cs  (sem IAsyncLifetime; o caso de banco cria o próprio)
docs/inventario-testes.md
openspec/specs/test-infrastructure/spec.md  (no archive, pelo sync)
```

Nada vai para `libs/`. O `NoDatabase` é só do projeto de teste do inbox. O `tests/Shared/` não muda, porque nenhum outro
projeto precisa do endereço.

## Testes

Esta change só mexe em testes. Não há código novo de produção a cobrir, nem no `apps/api` nem no `apps/workers`. A prova
é a das próprias classes (D1 a D4), com os guardas da D5. A opção `WithoutDatabase` tem como caso a própria
`FixtureIssuerKeysWaitTests`. O `NoDatabase` tem como prova os casos que aprovam com ele e o g2.

## Risks / Trade-offs

- **[Uma rota anônima passar a ler o banco]** → o caso da D1 reprovaria com `NpgsqlException`, e não aprovaria em
  silêncio. É o comportamento desejado: a classe deixaria de ser lógica pura e voltaria a uma fixture com banco, com o
  motivo.
- **[A opção das fixtures ser ligada por engano numa classe com banco]** → a classe reprovaria no primeiro acesso ao
  banco, nunca aprovaria sem ele. Só a `FixtureIssuerKeysWaitTests` liga a opção, e o apply confere por `grep`.
- **[Logs de erro de conexão dos serviços de fundo na saída da suíte]** → são esperados nos casos sem banco e não entram
  em asserção. O apply registra se o volume deles atrapalhar a leitura do `inbox.log`.
- **[Rodadas com CPU abaixo de 100]** → os guardas só contam rodadas válidas, até 10 tentativas por fase (regra do
  `guarda.py`). O "Pronto quando" segue a regra assimétrica do roteiro.
- **[O `rt-inbox` intermitente (#176)]** → a ocorrência vai para o `02` (caso, mensagem, CPU, saída) e para um
  comentário na #176, e a rodada se repete. A repetição só vale porque a change não toca o `rt-inbox` (D6). Não abrir
  issue nova.
- **[Um guarda das `[conc]` não provar com a fixture alterada]** → discriminação no `386-baseline` e a regra da D5. O c2
  já é conhecido como fraco desde a F3.

## Migration Plan

Sem migração: só testes. O rollback é reverter a branch.

## O que o apply mudou

### Os guardas (4.2 e 4.3)

Os guardas rodaram pelo `scripts/medicao/guarda.py` no worktree da change, sobre `f33dc49` com as seções 1 a 3 na árvore,
um de cada vez, em 18/12/2026, das 16:23 às 16:41. A tabela está em
`~/.cache/buteco-agents/inbox-logica-pura-fora-do-conteiner/guardas/guardas.json`, com o log de cada guarda na mesma
pasta. Os c foram convertidos da tabela do `~/.cache/buteco-agents/bin/356-guarda.py`, sem mudar defeito, faixa nem
trecho. A única mudança foram os casos do c1 (D5). Todas as rodadas foram válidas, com CPU 100.

| Id | Classe | Alvo (sha256 do início) | Com o defeito | Revertido | Resultado |
|---|---|---|---|---|---|
| g1 | `IssuerTokenSchemeSelectionTests` | `Program.cs` (`c0abc243f764…`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| g2 | `IssuerTokenStartupValidationTests` | `IssuerTokenStartupValidation.cs` (`d151a5b88908…`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| g3 | `FixtureIssuerKeysWaitTests` | `Support/InboxFactoryFixture.cs:98` (`7526a7b26a40…`) | 3/3 reprovando (linha `InboxFactoryFixture`) | 3/3 verdes | PROVADO |
| g4 | `EnabledLlmModelsCrossAppCompatibilityTests` | `AddLlmEnabledModels.cs` do workers (`0fbd31e6199c…`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| c1 | `ContactSessionResolverTests` `[conc]` | `ContactSessionResolver.cs:24` (`f6949ec1dcf1…`) | 3/3, com `SamePair` e `AfterTimeout` reprovando | 3/3 verdes | PROVADO |
| c2 | `ContactSessionResolverTests` `[conc]` | `ContactSessionResolver.cs:121` (`f6949ec1dcf1…`) | **0/3** | 3/3 verdes | NÃO PROVADO |
| c3 | `InboundMessageOrchestratorTests` `[conc]` | `InboundMessageOrchestrator.cs:78` (`4b6d8750257e…`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| c4 | `InboundMessageOrchestratorTests` `[conc]` | `InboundMessageOrchestrator.cs:131-143` (`4b6d8750257e…`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| c6 | `DispatchReconciliationTests` `[conc]` | `DispatchReconciliationService.cs:277` (`c35cb6246d99…`) | 3/3 reprovando | 3/3 verdes | PROVADO |

- **A discriminação do c2** rodou no `386-baseline` (`b4d690e`), com o mesmo defeito. Ficou 0/3 com o defeito e 3/3
  verde revertido, como na change e como na F3. É o guarda fraco anterior à fatia: o detach do Contact não tem caso que o
  veja. A fixture fica, porque a fatia não enfraqueceu nada. O item que a F3 deixou no `02` é atualizado com esta fatia
  na 7.2.
- **Depois dos nove:** cada arquivo foi restaurado com o sha256 conferido. O diff de cada um contra o HEAD ficou igual
  ao de antes do defeito. O `git status` ficou idêntico ao de antes dos guardas (só os arquivos da change). A VM ficou
  sem contêiner no `podman ps -a`.

- **O c5 não rodou,** conferido de novo antes do archive: a `DebounceRestartAndConcurrencyTests` usa a
  `PostgresOnlyFixture` (`IClassFixture<PostgresOnlyFixture>`, linha 19), e o `git diff origin/main...HEAD` não toca
  essa fixture nem a classe. As fixtures alteradas são só a `InboxFactoryFixture`, a `OrchestrationFactoryFixture` e a
  `ReconciliationFactoryFixture`.

### O fechamento (6.1 a 6.3)

`scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento build-inbox inbox build-rt-crossapp
rt-crossapp build-rt-inbox rt-inbox scripts`, em 18/12/2026, saiu com **código 0**. A saída está em
`~/.cache/buteco-agents/inbox-logica-pura-fora-do-conteiner/fechamento/`.

| Suíte | Baseline (`b4d690e`) | Fechamento | Contêineres (`podman events`) | CPU mín./mediana |
|---|---|---|---|---|
| `inbox` | 371/371, 0 ignorados, 36,6 s | 371/371, 0 ignorados, 34,8 s | 1 e 1 | 100/100 |
| `rt-crossapp` | 27/27, 0 ignorados, 22,2 s | 27/27, 0 ignorados, 21,2 s | 1 e 1 | 100/100 |
| `rt-inbox` | sem baseline (D6) | 16/16, 0 ignorados, 51,7 s | 18 | 100/100 |
| `scripts` | sem baseline (D6) | 60/60, 0 ignorados, 10,3 s | 0 | 100/100 |

- **O seletor** (`scripts/selecionar-testes.py --passos` sobre o diff da branch) escolheu o `check-docs`, o
  `scripts-testes`, o `inbox`, o `rt-crossapp` e o `rt-inbox`. É o mesmo plano da simulação da proposta. Todos rodaram
  acima, e o `check-docs` rodou sem erro depois do inventário.
- **O `rt-inbox` não reprovou**, então a regra da #176 (D6) não foi usada.
- **Nomes:** pelo `compare-trx.py`, o `inbox` e o `rt-crossapp` não têm nenhum caso sem par e nenhum novo (371 e 27).
  O `nomes.txt` das duas suítes é igual linha a linha. As durações são de orientação: o ganho não é promessa
  (Non-Goals).
- **Os logs de conexão recusada** (Risks) não aparecem no `inbox.log`. A verbosidade do `dotnet test` não mostra o log
  do host, e o arquivo tem 5 linhas nos dois lados.

### O que mais mudou

- **A opção só é ligada pela `FixtureIssuerKeysWaitTests`** (2.2). A busca de `WithoutDatabase = true` em `apps/` e
  `tests/` acha só as três linhas do `Create` dela.
- **O escopo da migração na `InboxFactoryFixture`:** o `using var scope` da migração, que antes durava até o fim do
  `InitializeAsync`, passa a terminar no fim do `PrepareDatabaseAsync`, antes da espera das chaves. A espera não usa o
  escopo, e o c1 e o c3/c4 provaram as `[conc]` dessa fixture com a mudança.
- **Nenhuma premissa falsa.** A verificação antes dos guardas (`verificacao/`, código 0, 371 e 27) e o fechamento
  conferem com a leitura do "Context": o host do inbox sobe e responde sobre um banco que recusa conexão.

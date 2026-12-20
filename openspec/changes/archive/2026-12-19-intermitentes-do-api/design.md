## Context

O item "Duas falhas da baseline do `apps/api` da F2, sem conclusão de causa", no `02-HISTORICO_E_STATUS.md`, é a seção 2
da #381. A #388 o fecha antes da F4d (#389), que exige zero falhas numa rodada completa.

**Baseline desta change:** `83a8541` (merge do PR #396), worktree `388-baseline`, pelo `suite.sh --ignorado-reprova`.
Saiu com código 0: `api` 2644/2644, 0 ignorados, 482 s, CPU mínima 39 e mediana 54. A saída e o `nomes.txt` estão em
`~/.cache/buteco-agents/intermitentes-do-api/baseline/`.

### O histórico das duas

`SummaryQuery_CostDoesNotGrowWithNumberOfBases`: sete ocorrências, todas na suíte inteira do `api`, todas com CPU
abaixo de 100, e todas aprovadas na repetição. "1ª" e "2ª" são as capturas, e a asserção é a da l. 152.

| Ocorrência | Data | Base | Expected / Actual | CPU mín. | Captura inflada | Fonte |
|---|---|---|---|---|---|---|
| #181, `181-baseline/api-2a` | 02/11 | `a4d3495` | 3 / 4 | 53 | as duas | #232 |
| #184, baseline | 08/11 | `66ee635` | 4 / 2 | 53 | 1ª | comentário na #232 |
| #189, baseline r1 | 12/11 | `3de31dd` | 3 / 2 | 48 | 1ª | idem |
| #189, fechamento r1 | 13/11 | worktree da change | 3 / 2 | 60 | 1ª | idem |
| #189, fechamento-cache | 13/11 | worktree da change | 2 / 4 | 58 | 2ª | idem |
| #320 | 30/11 | `1a343c4` | 6 / 4 | não registrada | as duas | idem |
| #354, b1 | 07/12 | `02077dc` | 2 / 3 | 41 | 2ª | `02`, `354-baseline/b1` |

A ordem dos casos da classe é a mesma em todos os `.trx` guardados (as seis com `.trx` e a baseline da F4c2). A
`SummaryQuery` é o 7º de 8 casos e começa 2,5 a 3,5 s depois do 1º, que é o mais lento (1,3 a 2,8 s, a primeira
requisição do host).

`TwoFactorRequiredRenewalTests`: uma ocorrência, na b3 da baseline da F2 (`354-baseline/b3`, `02077dc`, 07/12/2026,
CPU mínima 58 e mediana 67, INCONCLUSIVA):
- os dois casos falharam em 1 ms, às 01:03:07,34, com `Npgsql.NpgsqlException: Received unknown response H for
  SSLRequest (expecting S or N)`;
- a pilha termina em `ApiFactoryFixture.MigrateAsync()` (`:190`), dentro do `InitializeAsync` da fixture, na abertura da
  primeira conexão ao Postgres próprio da classe. Antes da F2, cada classe tinha o seu.

Nenhuma reapareceu na baseline nova da F2 (três rodadas) nem nas sete rodadas do fechamento da F2. Depois disso, o
`02` e a #232 não registram ocorrência nova de nenhuma das duas. As 18 rodadas completas do `api` guardadas desde o merge
da F2 estão no D6.

## Goals / Non-Goals

**Goals:**
- A `SummaryQuery` fecha pela causa: a captura não conta comando de serviço em segundo plano, com guarda.
- A `TwoFactor` fecha pelas 30 rodadas, com o registro de por que a hipótese da porta mapeada não se aplica mais.
- O `api` e as suítes do seletor aprovam com zero falhas e zero ignorados.

**Non-Goals:**
- **Mudar o aquecimento do emissor ou o template do banco.** O template não traz o catálogo do OpenIddict, e cada host
  de classe cria os escopos e os clientes no aquecimento. Pôr o catálogo no template encolheria a janela, mas não a
  eliminaria, e é otimização, não correção.
- **O desvio de porta entre contêineres criados juntos** (D5). Ele cabe na #368 e na #370, e esta change só o registra.
- **As intermitentes da seção 4 da #381.** Continuam nas próprias issues.

## Decisions

### D1. A causa da `SummaryQuery`, provada

**Mecanismo.** O `EmittedSqlCapture` é um `ILoggerProvider` registrado no host da classe. O `CaptureAsync` limpa a fila
e devolve tudo o que a categoria `Microsoft.EntityFrameworkCore.Database.Command` logou até o fim da ação. Os serviços
hospedados do mesmo host logam na mesma categoria:
- **O aquecimento** (`IdentityKeyRotationService.ExecuteAsync`, fase 1) roda logo depois da subida do host, em segundo
  plano:
  - carrega o anel;
  - sincroniza o catálogo (`IdentityClientCatalog.SyncAsync`): lock consultivo, busca e criação dos escopos, e busca,
    criação e conferência de segredo dos clientes;
  - roda o bootstrap (`UserBootstrapper.RunAsync`): lock consultivo e `SELECT EXISTS` em `users`.
- **A rotação, a limpeza de tokens e a varredura de indexação** são horárias no host de teste e não entram na janela.

**Evidência**, com o diagnóstico temporário de `~/.cache/buteco-agents/intermitentes-do-api/rascunhos/diagnostico-captura.diff`,
fora do git. Ele grava num arquivo cada comando EF com a hora e o `TraceIdentifier` da requisição, ou `-` sem ela, e as
marcas de abertura e fechamento de cada captura.

| Rodada (classe sozinha, CPU 100) | O que mostrou |
|---|---|
| `diag-d1-1`, `-2`, sem atraso | aprovada 8/8. O aquecimento emite ~25 comandos `http=-` (escopos e clientes do OpenIddict criados, depois o bootstrap) em 0,5 s, e termina 0,9 s antes da 1ª captura da `SummaryQuery` |
| `diag-d2-1300-*`, catálogo atrasado 1,3 s | aprovada. Os comandos do catálogo saem **intercalados** com os das requisições dos casos 2 a 6 da mesma classe: a sobreposição natural existe |
| `diag-d2-1800`, `-1950`, `-2100` | aprovada. A janela de cada captura dura 6 a 9 ms com a CPU cheia, e os comandos do catálogo saem espaçados de 2 a 40 ms: o atraso fixo não acerta a janela |
| `diag-d3-g1-*` (3 rodadas), o catálogo real disparado na abertura da 1ª captura | **reprovada 3/3**: `Expected: 6, Actual: 2`, `7 / 2`, `6 / 2`. Os comandos a mais são `http=-` do catálogo, e os 2 da requisição têm `TraceIdentifier` |
| `diag-d3-g2-*` (3 rodadas), na abertura da 2ª | **reprovada 3/3**: `Expected: 2, Actual: 3`, idêntico à b1 da #354. O comando a mais é o lock consultivo do catálogo |

O gatilho do d3 espera 30 ms dentro da janela antes da requisição. Isso simula a requisição lenta com a CPU estrangulada.

**Por que só com a CPU baixa.** Na suíte inteira correm 6 coleções em paralelo, com a CPU estrangulada (41 a 60 de mínima nas ocorrências com CPU registrada). A
conferência de segredo do catálogo é cara em CPU e estica o aquecimento, e as requisições também ficam lentas. Os 0,9 s
de folga medidos com a CPU cheia somem, e a janela alonga. As duas formas registradas, a 1ª captura inflada (o fim do
catálogo) e a 2ª (o bootstrap logo depois), são as que a reprodução produz.

**Produção não tem defeito.** O aquecimento em segundo plano é o especificado (D3.13 de `usuarios-locais-login-emissor`).
O que erra é a premissa da captura: o comentário do `CaptureAsync` supõe que só os testes da classe usam o host.

### D2. A correção: a captura conta só a ação medida

O comando entra na captura quando a janela está aberta e uma das duas condições vale:
1. **Ele é emitido no fluxo da própria ação.** O `CaptureAsync` abre uma marca num `AsyncLocal` antes de chamar a ação,
   e o contexto de execução a leva até o `SinkLogger`. Cobre as chamadas diretas: `ring.ListSigningKeysAsync`,
   `pruner.RunCycleAsync`, a varredura do `RunSweepAsync` e o `AppDbContext` próprio da `UserRoleMigrationTests`.
2. **Ele é emitido dentro de uma requisição HTTP:** `new HttpContextAccessor().HttpContext` não é nulo. Cobre as
   requisições, inclusive o despacho de indexação que roda no fim da escrita, no fluxo da requisição. Não depende de o
   `TestServer` levar o contexto de execução do cliente.

Um serviço hospedado não tem nem a marca nem `HttpContext`, porque o contexto de execução dele é o da subida do host,
antes de qualquer captura. Então ele fica de fora.

- **Por que não só o `HttpContext`:** quebraria as capturas de chamada direta. A `IdentityTokenPruneTests` e a varredura
  do `IndexingDispatch` reprovariam.
- **Por que não marcar a requisição por cabeçalho:** a captura não conhece o cliente (`fixture.CreateClient()`, clientes
  derivados, `TwoFactorAccount.Anonymous`). Seria preciso mudar os 23 arquivos.
- **Por que não esperar o aquecimento terminar na fixture:** resolve este caso, mas não o próximo serviço de fundo, e
  muda o tempo de toda classe.
- **Os 23 arquivos que chamam a captura (30 chamadas)** medem requisição HTTP ou chamada direta no fluxo do teste. Foram
  conferidos um a um, e nenhum espera um serviço de fundo terminar dentro da janela. A assinatura do `CaptureAsync` não
  muda.
- **O comentário do `EmittedSqlCapture`** passa a dizer o que ele conta e por quê, citando a #232.

### D3. O guarda: caso novo `EmittedSqlCaptureTests`

O arquivo fica em `apps/api/tests/Buteco.Api.Tests/EmittedSqlCaptureTests.cs`, na raiz do projeto, ao lado da
`SharedPostgresServerTests.cs`. Usa `IClassFixture<ApiFactoryFixture>`, no servidor compartilhado, com banco próprio.
Tem dois casos:

- **`BackgroundCommandInsideTheWindow_IsNotCounted`**, o guarda. Dentro da ação capturada, o teste:
  - roda o catálogo real (`IIdentityClientCatalog.SyncAsync`, num escopo do host) com `ExecutionContext.SuppressFlow()`
    e `Task.Run`, e espera ele terminar. É um fluxo sem marca e sem `HttpContext`, o de um serviço hospedado;
  - depois faz o `GET /knowledge-bases/indexing-summary`.

  A asserção: exatamente 2 comandos, e nenhum com `openiddict` nem `pg_advisory_xact_lock`. Com a captura antiga, conta
  os do catálogo e reprova sempre. O teste espera o catálogo terminar dentro da janela, sem depender de tempo.
- **`DirectCallInsideTheWindow_IsCounted`**, o par. Uma chamada direta no fluxo da ação, a varredura de indexação, aparece
  na captura. Isso prova que a regra 1 do D2 não perdeu o que as capturas de chamada direta medem.

O caso que reprovava, a `SummaryQuery`, não muda. Ele passa a depender da captura corrigida.

### D4. A prova do guarda

Pelo `scripts/medicao/guarda.py`, com o executor `rodada` e `filt-api` filtrado em
`FullyQualifiedName~.EmittedSqlCaptureTests.`, CPU 100:
- **g-1**, a captura antiga: a condição do `SinkLogger` volta a aceitar todo comando com a janela aberta. Com ele,
  `BackgroundCommandInsideTheWindow_IsNotCounted` reprova 3/3. Revertido, aprova 3/3.
- **Antes do guarda,** o binário do worktree é recompilado, e os alvos são tocados. O `bin/` hoje tem o build do
  diagnóstico (memória "guarda com copy2").

### D5. A `TwoFactor`: a hipótese da porta mapeada depois da F2

**O que a b3 mostra.** A resposta começou com `H`: um servidor HTTP respondeu à mensagem inicial do Npgsql (o
`SSLRequest`, 8 bytes binários) com `HTTP/1.1 …`, e em 1 ms. A porta do host que a conexão usou levava a um serviço
HTTP, e não ao Postgres. O `podman events` da rodada mostra:
- dois `rabbitmq:4.3-management` (`crazy_herschel`, criado em 01:02:55,152; `compassionate_jackson`, em 01:03:09,907),
  dos testes A2A. O painel de administração do RabbitMQ é HTTP (15672);
- um `pgvector` (`infallible_chatterjee`) criado 26 ms antes do primeiro RabbitMQ e pronto (`pg_isready` por `exec`,
  dentro do contêiner) às 01:02:59;
- a falha da classe às 01:03:07, com os dois RabbitMQ vivos.

O mecanismo consistente com isso: dois contêineres criados quase ao mesmo tempo recebem a mesma porta aleatória do host,
e o encaminhamento do Podman fica com o do RabbitMQ. A espera do Testcontainers, por `exec` dentro do contêiner, não vê o
desvio. É a mesma família do "proxy already running" da #368. **É indício, não prova:** o `podman events` não registra
as portas, e a associação do `infallible_chatterjee` à classe é por horário.

**Outras causas da mesma mensagem:** uma porta pedida pelo cliente que, no Mac, já estava ocupada por um processo HTTP
fora da suíte, com um bind mais específico (`127.0.0.1`) que o do encaminhamento. Descartado: o `RawHttpServer` da
suíte só responde depois de um cabeçalho HTTP completo, e ficaria calado diante dos 8 bytes. A `McpSavedCredentialRawSocketTests`
só grava. Os testes de rota com `WebApplication.CreateBuilder()` não sobem o Kestrel.

**Por que não se aplica mais à classe.** Depois da F2, a `TwoFactorRequiredRenewalTests.Fixture` (`LocalUsersFixture` →
`ApiFactoryFixture`, sem `UsesOwnContainer`) usa o servidor compartilhado do processo. Ele é criado uma vez no início,
e a mesma porta serve a todas as classes da suíte. Um desvio dessa porta derrubaria todas as classes do servidor
compartilhado, e não dois casos de uma. A classe não tem mais porta própria.

**O que continua exposto:** as classes com `OwnContainerApiFactoryFixture` e o RabbitMQ da `A2ATaskLifecycleFixture`.
A baseline da F4c2 subiu 25 `pgvector` e 1 RabbitMQ na suíte do `api`. Fica registrado no `02` como risco da rodada
completa da F4d, e comentado na #368.

**Conclusão:** não há causa corrigível nesta classe. Ela fecha pelas rodadas (D6).

### D6. As 30 rodadas

O N vem da #381: 30, pela conta da #176. Pela decisão do dono de 14/12/2026, conta toda rodada aprovada da classe, com
qualquer CPU, e a CPU de cada rodada fica registrada.

**A regra de contagem** (decisão do dono de 19/12/2026) é da classe, não da suíte:
- **Conta** a rodada completa do `api` em que os dois casos da `TwoFactorRequiredRenewalTests` estão no `.trx` e passaram.
- **Zera** só uma reprovação da própria classe, com qualquer CPU. A série é parada, e a busca da causa reabre com a
  saída da rodada.
- **A reprovação de outro caso** com a classe verde não zera e conta para a classe. Ela vai para a issue do caso.
- **Não conta nem zera** a rodada sem resultado da classe: o `serie.py` parou com 3, 4, 11 ou 12, ou a rodada saiu
  `VAZIA`. A série é retomada num diretório `-r<n>`, e a contagem segue.

**De onde vêm as rodadas** (decisão do dono de 19/12/2026):
1. Primeiro, as rodadas completas do `api` já guardadas na trilha desde o merge da F2.
2. As que faltam correm na change, com a correção da `SummaryQuery`, pelo `serie.py` sobre a árvore da change.

#### As rodadas guardadas desde a F2

A F2 entrou na `main` em `e28abb9` (merge do PR #364, 08/12/2026 19:54). A tabela abaixo reúne os `.trx` do `api` em
`~/.cache/buteco-agents/`, lidos um a um (`UnitTestResult` da classe pelo `className` da definição), com o commit e a CPU
do `api-estado.txt` vizinho, em ordem de início. Entram só as rodadas completas (a suíte inteira) cujo commit contém
`e28abb9` (`git merge-base --is-ancestor`). "+N" é o número de arquivos alterados sobre o commit, a árvore de trabalho
da change.

| # | Início | Saída (`~/.cache/buteco-agents/…/api.trx`) | Commit | Duração | CPU mín./med. | Suíte | `TwoFactor` | Contagem |
|---|---|---|---|---|---|---|---|---|
| 1 | 08/12 23:30 | `execucao-de-ferramentas/rebase/baseline-e28` | `e28abb9` | 513 s | 39 / 55 | 2587 ✓, 1 ign. | 2/2 ✓ | 1 |
| 2 | 08/12 23:41 | `execucao-de-ferramentas/rebase/fechamento` | `4adef5c` +3 | 450 s | 55 / 65 | 2600 ✓, 1 ign. | 2/2 ✓ | 2 |
| 3 | 09/12 00:50 | `testar-operacao/baseline` | `07e2792` | 571 s | 34 / 51 | 2600 ✓, 1 ign. | 2/2 ✓ | 3 |
| 4 | 09/12 03:02 | `testar-operacao/fechamento` | `2a6ed0d` +26 | 443 s | 62 / 67 | 2633 ✓, 1 ign. | 2/2 ✓ | 4 |
| 5 | 10/12 21:46 | `telas-catalogo-de-ferramentas/baseline` | `57b8fb4` | 545 s | 46 / 53 | 2633 ✓, 1 ign. | 2/2 ✓ | 5 |
| 6 | 11/12 00:26 | `telas-catalogo-de-ferramentas/fechamento` | `7542149` +83 | 418 s | 60 / 74 | 2639 ✓, 1 ign. | 2/2 ✓ | 6 |
| 7 | 11/12 12:17 | `telas-da-operacao/baseline` | `a53465b` | 497 s | 44 / 58 | 2639 ✓, 1 ign. | 2/2 ✓ | 7 |
| 8 | 11/12 15:16 | `telas-da-operacao/fechamento` | `fd5581c` +68 | 762 s | 27 / 41 | 2643 ✓, 1 ign. | 2/2 ✓ | 8 |
| 9 | 11/12 18:14 | `aba-ferramentas-do-agente/baseline` | `1be6b2b` | 569 s | 37 / 46 | 2643 ✓, 1 ign. | 2/2 ✓ | 9 |
| 10 | 11/12 21:04 | `aba-ferramentas-do-agente/fechamento` | `3758d3c` +24 | 374 s | 62 / 81 | 2643 ✓, 1 ign. | 2/2 ✓ | 10 |
| 11 | 14/12 23:15 | `inbox-tests-postgres-compartilhado/apply/07-api-workers` | `6db79ff` +29 | 513 s | 39 / 58 | 2643 ✓, 1 ign. | 2/2 ✓ | 11 |
| 12 | 16/12 11:54 | `ignorados-fora-do-skip/baseline` | `72e0e08` | 358 s | 60 / 88 | 2643 ✓, 1 ign. | 2/2 ✓ | 12 |
| 13 | 16/12 12:13 | `ignorados-fora-do-skip/fechamento` | `0a4c911` +8 | 390 s | 58 / 67 | 2644 ✓ | 2/2 ✓ | 13 |
| 14 | 16/12 22:42 | `api-logica-pura-fora-do-conteiner/baseline` | `bfca1ce` | 514 s | 41 / 60 | 2644 ✓ | 2/2 ✓ | 14 |
| 15 | 17/12 14:32 | `api-logica-pura-fora-do-conteiner/fechamento` | `d409bc0` +12 | 327 s | 60 / 85 | 2644 ✓ | 2/2 ✓ | 15 |
| 16 | 18/12 19:24 | `guardas-fracos-e-prazo-do-debounce/baseline` | `19bde81` | 392 s | 32 / 67 | 2644 ✓ | 2/2 ✓ | 16 |
| 17 | 18/12 20:52 | `guardas-fracos-e-prazo-do-debounce/fechamento` | `4b2e413` +7 | 365 s | 60 / 80 | 2644 ✓ | 2/2 ✓ | 17 |
| 18 | 19/12 00:56 | `intermitentes-do-api/baseline` | `83a8541` | 482 s | 39 / 54 | 2644 ✓ | 2/2 ✓ | 18 |

Todas saíram com código 0 e veredito APROVADA. A CPU mínima foi de 27 a 62.

**Ficaram de fora:**
- as rodadas do mesmo período sobre commits sem a F2:
  - a baseline da execucao-de-ferramentas (`a272713`, 08/12 20:00);
  - o fechamento dela antes do rebase (`13a6751` +58, 08/12 21:59);
- os `api.trx` parciais (`filt-api`, `trabalho/api*.trx`).

Nenhum `api-estado.txt` do período ficou sem o `.trx`.

**Resultado:** 18 rodadas seguidas, sem nenhuma reprovação da classe, a última sendo a baseline desta change. **Faltam
12.**

#### As 12 que faltam, na árvore da change

Elas correm depois do commit do apply, com a correção da `SummaryQuery`, no worktree da change limpo:

```
python3 scripts/medicao/serie.py --so-baseline --baseline <wt intermitentes-do-api> --base 83a8541 --suites api \
  --saida ~/.cache/buteco-agents/intermitentes-do-api/serie-twofactor --cpu-min 0 --minimo 12 --max 12
```

- **O lado `b` é a árvore da change.** O `--so-baseline` só diz ao `serie.py` que há um lado. O `--base` é o commit da
  `main` sob a change, e o `serie.py` confere a cada rodada que a `main` não mudou o binário e que o worktree continua no
  commit de partida, limpo.
- **A contagem continua a da tabela,** de 18 para 30, pela regra acima, lida do `nomes.txt` de cada rodada
  (`nomes-trx.py`).
- **Achado para a F4d.** Qualquer reprovação de outro caso nessas rodadas é registrada como achado para a F4d (#389),
  além da issue do caso.
- **Retomada.** Uma parada do `serie.py` sem resultado da classe, ou com 5 por outro caso, é retomada com os mesmos
  argumentos em `serie-twofactor-r<n>`, e a contagem segue.

**O tempo.**
- **Por rodada:** de 327 a 762 s nas 18 da tabela, mediana ~480 s. O `suite.sh` ainda espera CPU 100 e load < 8 antes de
  cada rodada.
- **Estimativa:** 12 rodadas de 6 a 13 min, mais as esperas, dão **1,5 a 3 h** de máquina. A VM fica só para a série
  nesse tempo.

**A proteção.**
- **Por rodada:** o limite do `api` em `limites-suite.txt` é 13680 s (5 × 2730 s, o máximo medido na trilha). A rodada
  que o estourar é morta, e o `serie.py` para com 12.
- **A VM:** o prazo das chamadas (`MEDICAO_PRAZO_VM`, 30 s) pega a VM que não responde (11).

### D7. O registro no `02` e o fechamento

Antes do archive, o item "Duas falhas da baseline do `apps/api` da F2" do `02` é fechado:
- **a `SummaryQuery`:** a causa do D1, a correção do D2 e o guarda g-1;
- **a `TwoFactor`:** o D5 e a tabela das 30 rodadas (rodada, duração, CPU mínima e mediana, veredito da suíte, resultado
  da classe).

O fechamento roda o `api` e as suítes do seletor pelo `suite.sh --ignorado-reprova` no worktree da change. O
`compare-trx.py` contra a baseline mostra só os 2 casos novos.

### Árvore de arquivos

```
apps/api/tests/Buteco.Api.Tests/
├── EmittedSqlCaptureTests.cs          (novo: o guarda e o par, D3)
└── Support/
    └── EmittedSqlCapture.cs           (a marca AsyncLocal, o filtro e o comentário, D2)
docs/inventario-testes.md              (a linha da classe nova)
openspec/changes/archive/2026-12-19-intermitentes-do-api/ (esta change, arquivada)
02-HISTORICO_E_STATUS.md, CHANGELOG.md (antes do archive)
```

Nenhum arquivo em `libs/`, nenhum de produção, nenhuma fixture.

## O que o apply mudou

### A captura e o guarda (tarefas 1 e 2)

- **A captura (D2)** ganhou um ajuste: conta a marca da **captura corrente**, e não qualquer marca. Uma tarefa nascida
  numa captura anterior leva a marca antiga no contexto de execução e ficaria contada para sempre. Os 23 arquivos
  compilaram sem mudança.
- **O caso novo** afirma primeiro a ausência de `openiddict` e de `pg_advisory_xact_lock`, e depois os 2 comandos. Com o
  defeito, ele reprova na 1ª asserção, com os comandos do catálogo na mensagem.
- **O `api` inteiro com a correção** (`apply/1.3-classes-da-captura`, o filtro saiu vazio pelo glob do zsh): 2646/2646,
  CPU 23/25, APROVADA. Cobre as classes dos 23 arquivos.

**O g-1 pelo `guarda.py`** (`rascunhos/guardas.json`, `defeito.diff` com a l. 98 trocada por `_currentMarker is not
null;`, todo comando do host com a janela aberta). As duas execuções saíram NÃO PROVADO por falta de rodada válida, e
não por discordância:

| Execução | Com o defeito | Revertido | Saída |
|---|---|---|---|
| 1ª, 17:42–18:38 | 10/10 reprovaram o caso; 2 válidas (CPU 100), 8 descartadas (CPU mín. 72 a 97) | 10/10 verdes; 1 válida, 9 descartadas (74 a 97) | `guarda/g-1` |
| 2ª, 18:43–19:15 | 10/10 reprovaram; 2 válidas, 8 descartadas (72 a 90) | 10/10 verdes; 1 válida, 9 descartadas (72 a 97) | `guarda/g-1-r2` |

| 3ª, 21:59–22:02, depois da série | **3/3 válidas reprovaram o caso** | **3/3 válidas verdes** | `guarda/g-1-r3`, **PROVADO** |

Nas duas primeiras, a CPU caiu por limite térmico do Mac (`CPU_Speed_Limit` de 53 a 65 entre as rodadas, com load
abaixo de 4). Mesmo assim, o caso reprovou nas 20 rodadas com o defeito e aprovou nas 20 revertidas. A 3ª execução, com
a CPU em 100, provou o guarda: `RESULTADO g-1: com o defeito, 3/3 válidas com todos os casos nomeados reprovando;
revertido, 3/3 válidas verdes; 0 erro(s) de caso ausente; PROVADO`. Em todas, o arquivo foi restaurado com o sha256
conferido.

### O fechamento (tarefa 4)

| Passo | Saída | Resultado | CPU mín./med. |
|---|---|---|---|
| `api` | `fechamento` | **INCONCLUSIVA**: 2645/2646, `FederatedProviderHangingTests.TheStart_WithTheProviderSilent_GivesUpAtTheExplicitTimeout` com 13,07 s (faixa 9 a 13 s) | 23 / 34 |
| `rt-connectors`, `rt-crossapp`, `rt-inbox` | `fechamento` | 15/15, 27/27, 16/16, APROVADA | — |
| `scripts` | `fechamento` | 79/79, APROVADA | — |
| `api`, de novo | `fechamento-api-2` | **2646/2646, 0 ignorados, código 0**, 393 s | 27 / 62 |

- **Nomes:** o `compare-trx.py` da baseline contra o `fechamento-api-2` não tem caso de antes sem par. Os novos são os 2
  da `EmittedSqlCaptureTests`, aprovados. O `check-docs` está OK.
- **Achado para a F4d (#389):** a `FederatedProviderHangingTests` reprovou por tempo com a CPU em 23. Ela não tem issue
  aberta nem está na seção 4 da #381. O `02` registra uma ocorrência igual no fechamento 2 da #302 (13 s, 12 threads).
  A desistência no prazo de 10 s tem 3 s de folga, e a CPU estrangulada a estourou.
- **A `TwoFactor`** passou nas três rodadas completas do `api` sobre a árvore do apply. Elas não entram na contagem do
  D6: as 12 que faltam são as da série.

### As 12 rodadas da `TwoFactor` (tarefa 5)

Pelo `serie.py --so-baseline --baseline <wt da change> --base 83a8541 --suites api --cpu-min 0 --minimo 12 --max 12`,
sobre `6b13dc0` (o commit do apply), em `~/.cache/buteco-agents/intermitentes-do-api/serie-twofactor/`. A `main` ficou
em `83a8541` a série inteira, e o `serie.py` terminou com `FIM: comparáveis {'b': 12} de {'b': 12}`. A contagem continua
a da tabela do D6.

| # | Rodada | Início (19/12) | Duração | CPU mín./med. | Suíte | `TwoFactor` | Contagem |
|---|---|---|---|---|---|---|---|
| 19 | b1 | 19:57 | 355 s | 58 / 66 | 2646 ✓ | 2/2 ✓ | 19 |
| 20 | b2 | 20:04 | 365 s | 46 / 62 | 2646 ✓ | 2/2 ✓ | 20 |
| 21 | b3 | 20:12 | 418 s | 37 / 65 | 2646 ✓ | 2/2 ✓ | 21 |
| 22 | b4 | 20:21 | 462 s | 39 / 53 | 2646 ✓ | 2/2 ✓ | 22 |
| 23 | b5 | 20:30 | 557 s | 30 / 46 | 2646 ✓ | 2/2 ✓ | 23 |
| 24 | b6 | 20:41 | 495 s | 39 / 53 | 2646 ✓ | 2/2 ✓ | 24 |
| 25 | b7 | 20:52 | 463 s | 39 / 53 | 2646 ✓ | 2/2 ✓ | 25 |
| 26 | b8 | 21:01 | 522 s | 39 / 48 | 2646 ✓ | 2/2 ✓ | 26 |
| 27 | b9 | 21:14 | 525 s | 37 / 44 | 2646 ✓ | 2/2 ✓ | 27 |
| 28 | b10 | 21:26 | 582 s | 37 / 44 | 2646 ✓ | 2/2 ✓ | 28 |
| 29 | b11 | 21:36 | 621 s | 23 / 39 | 2646 ✓ | 2/2 ✓ | 29 |
| 30 | b12 | 21:49 | 382 s | 48 / 65 | 2646 ✓ | 2/2 ✓ | **30** |

- **As 12 saíram com código 0, APROVADA, 2646/2646 e 0 ignorados.** Cada uma subiu 25 `pgvector` e 1 RabbitMQ, e
  nenhuma parou com 3, 4, 11 ou 12.
- **Nenhuma reprovação de outro caso:** não há achado da série para a F4d. O único achado do apply é a
  `FederatedProviderHangingTests`, do fechamento.
- **A `TwoFactorRequiredRenewalTests` fecha** por 30 rodadas completas seguidas do `api` com os dois casos verdes: 18
  guardadas desde a F2 e 12 da série. A CPU mínima foi de 23 a 62.

## Risks / Trade-offs

- **[Um teste futuro que meça trabalho de um serviço hospedado pela captura deixa de ver os comandos]** → O comentário do
  `EmittedSqlCapture` e o requisito da spec dizem a regra. Esse teste chama o serviço direto, no fluxo da ação, como a
  `RunSweepAsync`.
- **[Uma tarefa disparada dentro de uma requisição, sem `await`, carrega o `HttpContext` e é contada]** → É trabalho da
  requisição, e contá-lo é o comportamento certo. O caso do despacho no fim da escrita já é assim.
- **[As 12 rodadas que faltam ocupam a VM de 1,5 a 3 h]** → Correm depois do guarda, do fechamento e do commit do apply,
  sem outra suíte na VM. As retomadas não perdem a contagem.
- **[As 18 rodadas guardadas são de commits diferentes]** → Nenhum deles toca a classe nem o servidor compartilhado
  depois da F2. A pergunta é se a classe reprova no `api` com o servidor compartilhado, e todas respondem a ela.
- **[A `TwoFactor` reprova no meio]** → A contagem zera, a série para, e a busca da causa reabre com a saída da rodada. A
  change não fecha a #388 sem as 30.
- **[A hipótese do D5 não está provada]** → Para a `TwoFactor` isso não muda a saída: a classe não tem mais porta
  própria. O mecanismo continua registrado como risco para as classes com contêiner próprio.

## Open Questions

Nenhuma. A regra de contagem e a origem das rodadas foram decididas pelo dono em 19/12/2026 (D6).

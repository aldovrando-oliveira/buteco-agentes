## Context

A #398 é sub-issue da #357 e vem antes da F4c4 (#399) e da F4d (#389). Na F4d, toda reprovação conta com qualquer CPU
(decisão do dono, 19/12/2026).

**Decisões do dono sobre a proposta (`68a0f90`, 19/12/2026):**
- **O frontend sai desta change.** O `testTimeout`, o `asyncUtilTimeout`, os arquivos mais lentos e a #226 vão para a
  F4c4 (#399), com a opção (b): acelerar os arquivos do topo e depois fixar o prazo em 5× o novo máximo. A F4c3 fica
  com o A1, o A2 e o grupo B do .NET.
- **A folga do grupo B com CPU baixa é medida, não suposta.** Contam as rodadas do apply em que a CPU cair e o máximo
  das saídas guardadas. Uma linha medida só com CPU 100 não é declarada com folga para a F4d sem dizer isso.
- **O teto da parada do inbox** (a carência do compose, requisito de produção): se a folga medida for curta, a change
  para e leva a decisão ao dono.

**Base:** `b737321`, o merge do PR #397, a F4c1. Worktrees `testes-com-relogio-real` (a change) e `398-baseline`
(destacado em `b737321`).

### Como o levantamento foi feito

Os roteiros do levantamento ficam fora do git, em `rascunhos/`, com cópia em
`~/.cache/buteco-agents/testes-com-relogio-real/rascunhos/`.

1. **As linhas:** varredura dos testes .NET (`apps/*/tests`, `tests/`, `libs/`) pelos padrões de relógio real:
   `Stopwatch`, `Elapsed`, `InRange` de tempo, diferença de `UtcNow`, `UntilAsync`/`PollUntilAsync`/`WaitUntilAsync`,
   `WaitAsync(TimeSpan)`, `CancelAfter`, `Timeout =`, `timeout:` e laços com `deadline`.
   - Ficam fora: os comentários, as definições de auxiliar, os `WaitAsync` só com token, o `Timeout =
     InfiniteTimeSpan` e as validações de campo `timeout`.
2. **O limite** sai do literal da instrução, do padrão do auxiliar (`Poll.UntilAsync`, 15 s) ou da constante lida no
   código.
3. **O dono de cada linha** é o método de teste que a contém, ou os casos do arquivo que chamam o auxiliar. A medida é
   restrita ao namespace do arquivo: o `inbox` e o `connectors` têm classes de mesmo nome.
4. **A medida:** um índice de 758.948 resultados em 8267 casos, de 1446 saídas guardadas.
   - Entram as saídas de 01/12/2026 em diante, sem as rodadas de defeito de guarda: 737 saídas .NET.
   - **O maior tempo medido** é a duração do caso dono, um limite superior do intervalo, ou a medida que o próprio caso
     imprime (`=== parada concluída em … ms`).
   - **A CPU** é o mínimo das amostras do `-cpu.txt` na janela do caso.
   - **As reprovações de dezembro** (118, fora defeito e diagnóstico) foram lidas com a mensagem, para separar o
     relógio de outras causas.

**Um viés que o levantamento mostra.** O `suite.sh` espera a CPU 100 antes de cada suíte, e por isso só o `api`, de 6
a 20 min, chega a rodar com a CPU estrangulada. O `inbox`, o `connectors`, o `workers` e os `rt-*` têm pouca ou
nenhuma medida com CPU baixa, e na F4d será igual, porque ela usa o mesmo roteiro.

## Goals / Non-Goals

**Goals:**
- Toda asserção e todo prazo de relógio real das suítes .NET têm a folga registrada, com a medida e a CPU.
- As de folga curta medida com CPU baixa saem desta change corrigidas pela causa, com guarda.
- A #371 fecha pela causa.

**Non-Goals:**
- **O frontend:** foi para a F4c4 (#399), junto com a #226.
- **As intermitentes com issue própria que reprovaram com CPU 100:** o `OrphanDispatchRoundTripTests` (#176), a
  `AgentDelegation*` (#329), a `SessionSerializationRoundTripTests` e a `ServiceTokenRoundTripTests.S2`. Elas não são
  folga de relógio, e o levantamento as registra no grupo C ou no D.
- **Mudar prazo de produção.** O B5 pode apontar para um. Se apontar, a change para.
- **Mudar a espera por CPU 100 do `suite.sh`.**

## Decisions

### D1. Os grupos e a regra

A folga é `limite ÷ medido`. Quando o intervalo soma um prazo do sistema sob teste (o piso, por exemplo os 10 s do
`ProviderTimeout`), a folga é `(limite − piso) ÷ (medido − piso)`. A regra de 5× vem da F4c2: folga de pelo menos 5×
o máximo medido.

| Grupo | Critério | Quantas | O que acontece |
|---|---|---|---|
| **A** | reprovou por relógio, ou decisão do dono (#371) | A1 1 linha, A2 4 linhas (o caso e a cópia no connectors) | correção pela causa e guarda |
| **B** | folga < 5× pela duração do caso, com CPU abaixo de 100, mas o intervalo não está isolado; ou sem duração própria (fixture) | 44 (B1 a B7) | linha `[prazo]` e a regra do D4 |
| **C** | máximo só com CPU 100 e folga < 5× pela duração do caso, ou sem medida em dezembro | 40 | registrada, com a CPU da medida; não declarada segura para a F4d |
| **D** | folga ≥ 5×; prazo do sistema sob teste que o caso espera vencer (a lentidão não reprova); piso (`>=`); reprovação com CPU 100 de outra issue | 101 | fora, com o motivo |

A tabela linha a linha está em `levantamento.md`. Os destaques:

| Grupo | Onde | Limite | Maior tempo medido | CPU | Folga |
|---|---|---|---|---|---|
| A1 | `FederatedProviderUnreachableTests.cs:72` (api) | 13 s, piso 10 s | 13,08 s, reprovou | 32 (23 na rodada) | 0,97× |
| A2 | `IssuerKeysRetrieverTests.cs:124-145` (inbox) | 15 s | 15,38 s, reprovou 2× | 100 | 0,98× |
| A2 | `IssuerKeysRetrieverTests.cs:124-145` (connectors, a cópia) | 15 s | 1,59 s | 100 | 9,5× |
| B1 | `KnowledgeDocumentCatalogTests.IndexingDispatch.cs:297, 362, 433` (api) | 20 s, 5 s, 2 s | 17,3, 22,4 e 19,0 s (o caso) | 27 a 37 | 0,1× a 1,2× |
| B2 | `DispatchReconciliationTests.cs:89` (inbox): `UtcNow − terminalAt < 3 s` | 3 s | 3,37 s (o caso) | 51 | 0,89× |
| B3 | `PasswordResetLinkCommandTests.cs:87` (api): validade ± 1 min | 60 s | 26,3 s (o caso) | 23 | 2,3× |
| B4 | `DispatchShutdownTests.cs:49, 56` (inbox): parada < 10 s | 10 s | 10,76 s (o caso) | 100 | 0,93× |
| B5 | `InboxShutdownUnderKestrelTests.cs` (inbox): parada < 10 s, a carência do compose | 10 s | 8,25 s e 6,10 s (impressas) | 100 e 41 | 1,2× e 1,6× |
| B6 | esperas de fixture: `TestIssuerTokens.RingLoadTimeout`, `UserBootstrapFixture`, `Poll` das chaves no inbox e no connectors, `FakeTokenEndpoint` | 10 a 20 s | sem duração própria | — | — |
| B7 | 12 esperas com folga de 1,4× a 5× pela duração do caso, com CPU 30 a 90 | 5 a 60 s | — | — | — |

**Os prazos de suíte do .NET:**
- o xUnit não tem timeout padrão de caso nem de coleção, e não há `[Fact(Timeout=…)]` (D);
- o limite por suíte dos roteiros (`limites-suite.txt`, 5× o máximo medido) é do roteiro, não do teste (D);
- as esperas de fixture são o B6.

### D2. A1: o teto da `FederatedProviderHangingTests`

- **O defeito que o caso guarda:** sem o `CancelAfter(ProviderTimeout)` do início (`FederatedChallenge.cs:55`), o
  `HttpClient` cai no padrão de 100 s, e o início não desiste a tempo.
- **A causa da reprovação:** o teto de 13 s deixa 3 s de margem sobre o piso de 10 s. Com a CPU em 32, o excesso foi de
  3,08 s.
- **A correção:**
  - o caso ganha a linha `[prazo] FederatedHanging inicio: <ms> ms`, e o excesso sobre o piso é medido em todas as
    rodadas do `api` do apply;
  - o teto passa a `ProviderTimeout + margem`, com a margem de pelo menos 5× o maior excesso medido com CPU baixa. O
    maior excesso medido até aqui é 3,08 s, com CPU 32. A partida é de 20 s de margem, um teto de 30 s;
  - o teto fica abaixo de 50 s, a metade dos 100 s do padrão, para o guarda discriminar;
  - o piso (`ProviderTimeout − 1 s`) não muda.
- **O guarda g-1:** tira o `CancelAfter` da linha 55. O caso reprova pelo teto, 3/3, e revertido aprova 3/3.

### D3. A2: a #371 pela causa

- **A hipótese da #371:** o teste faz `Advance(9,9 s)` e depois `Advance(0,1 s)`. Se o serviço só registra o próximo
  `Delay(10 s)` depois do primeiro `Advance`, porque a chamada anterior ainda terminava, o timer vence em 19,9 s. O
  `Poll` de 15 s espera em tempo real, que não avança o relógio falso.
- **A prova, antes da correção:** um `TimeProvider` de teste que conta os `CreateTimer`. Ele mostra que, na reprovação,
  o timer seguinte foi criado depois do `Advance`.
  - A reprodução força a ordem: o falso do gerenciador de chaves segura a volta da chamada por alguns milissegundos,
    em tempo real, e o teste antigo reprova 3/3.
  - Se a causa for outra, a change registra e pede decisão antes de corrigir.
- **A correção:**
  - o teste espera o serviço registrar o timer seguinte (a contagem de `CreateTimer`) antes de cada `Advance`;
  - a asserção de que nenhuma chamada sai antes da hora (o trecho que dá tempo de uma chamada a mais aparecer) não muda;
  - o `IssuerKeysRefreshService` não muda, e os intervalos de 10 s e 10 min ficam.
- **A cópia no `apps/connectors`** tem a mesma estrutura (`IssuerKeysRetrieverTests.cs:113-150`) e recebe a mesma
  correção.
- **Os guardas g-2 (inbox) e g-2c (connectors):** o defeito é avançar sem esperar o timer, com a volta segurada. Cada
  um reprova 3/3 e aprova 3/3 revertido.

### D4. O grupo B: medida, não suposição

- **Instrumentação:** cada trecho do grupo B ganha a linha `[prazo] <trecho>: <ms> ms`, como na F4c2. As esperas de
  fixture (B6) imprimem no `InitializeAsync`, que vai para o log da suíte.
- **As medidas:** todas as rodadas do apply (baseline sem a linha, guardas, fechamento) somadas ao máximo das saídas
  guardadas, cada uma com a CPU.
  - O `api` cai de CPU sozinho durante a suíte.
  - O `inbox` larga com CPU 100 e raramente cai.
- **A decisão por linha:**

  | Situação medida | O que acontece |
  |---|---|
  | folga < 5× com CPU abaixo de 100 | vira A: correção pela causa e guarda nesta change |
  | folga ≥ 5× com CPU baixa | registrada como segura para a F4d, com a CPU da medida |
  | medida só com CPU 100 | registrada como **"medida só com CPU 100; folga com CPU baixa desconhecida"**, sem ser dada como segura para a F4d |

- **O B5** (a carência de 10 s do compose, requisito de produção): se a folga medida for curta, a change **para e leva a
  decisão ao dono** antes de qualquer mudança.

### D5. Os guardas

Pelo `scripts/medicao/guarda.py`, com 3/3 com o defeito, 3/3 revertido e CPU 100. Para cada caso que mudar de limite,
o guarda prova que o defeito que o caso protege ainda reprova dentro do limite novo.

### D6. O fechamento

- **Baseline:** em `398-baseline`, pelo `suite.sh --ignorado-reprova`, do `api`, do `inbox` e do `connectors`, com
  `nomes.txt`.
- **Fechamento:** essas suítes e as que o `scripts/selecionar-testes.py --passos` escolher, com código 0.
- **Nomes:** o `compare-trx.py` e o `nomes.txt` contra a baseline mostram só o que a change mudou.

### Árvore de arquivos

```
apps/api/tests/Buteco.Api.Tests/
├── Identity/Federated/FederatedProviderUnreachableTests.cs   (A1: teto medido e linha [prazo])
└── <arquivos do B1, B3, B6 no api>                           (linha [prazo]; correção se virarem A)
apps/inbox/tests/Buteco.Inbox.Tests/
├── IssuerKeysRetrieverTests.cs                               (A2: espera do timer antes do Advance)
└── <arquivos do B2, B4, B5, B6, B7 no inbox>                 (linha [prazo]; correção se virarem A)
apps/connectors/tests/Buteco.Connectors.Tests/
├── IssuerKeysRetrieverTests.cs                               (A2: a cópia)
└── <arquivos do B6 no connectors>                            (linha [prazo])
openspec/changes/archive/2026-12-20-testes-com-relogio-real/
├── levantamento.md                                           (a tabela linha a linha)
└── rascunhos/                                                (fora do git: varre.py, indice.py, extrai.py,
                                                               tabela.py, classifica.py, gera_md.py, dono.py,
                                                               falhas.py, guardas.json)
02-HISTORICO_E_STATUS.md, CHANGELOG.md                        (antes do archive)
```

Nenhum arquivo de produção, nenhum de `libs/`.

## O que o apply mudou

### Baseline (0.6)

`b737321`, `398-baseline`, `suite.sh --ignorado-reprova`. Código 0 nas três suítes, com `nomes.txt` de 3359 resultados.

| Suíte | Resultado | CPU mínima |
|---|---|---|
| `api` | 2646/2646, 0 ignorados (501 s) | 34 |
| `inbox` | 372/372, 0 ignorados | 100 |
| `connectors` | 341/341, 0 ignorados | 100 |

### A1: o teto da `FederatedProviderHangingTests`

- **O teto** passa a `ProviderTimeout + 20 s` = 30 s. A espera do início (`WaitAsync`) tem o mesmo teto e uma
  `TimeoutException` com nome: sem o prazo explícito, o caso reprova em 30 s, sem esperar os 100 s do padrão.
- **O excesso sobre o piso de 10 s:**

  | Origem | Maior tempo | Excesso | CPU |
  |---|---|---|---|
  | saídas guardadas (o caso inteiro) | 13,08 s | 3,08 s | 32 |
  | linha `[prazo]`, maior medida com CPU baixa | 11,58 s | 1,58 s | 58 |
  | linha `[prazo]`, CPU 100 | 11,48 s | 1,48 s | 100 |

  A margem de 20 s dá **6,5×** o maior excesso medido, com CPU 32.
- **O guarda g-1** (`FederatedChallenge.cs:55`, o `CancelAfter` removido) saiu **PROVADO**. Com o defeito, 3/3 válidas
  reprovaram em 30,2 s com `o início não desistiu em 30 s: o prazo explícito de 10 s não cortou a busca do provedor`.
  Revertido, 3/3 verdes.

### A2: a #371 pela causa

- **A causa:** o `IssuerKeysRefreshService` é um `BackgroundService`, e no .NET 10 o `ExecuteAsync` inteiro roda em
  segundo plano.
  - Depois de cada chamada, o serviço passa pelo `catch` antes de armar o `Delay` seguinte.
  - O teste via `Calls == 1` e fazia `Advance(9,9 s)` antes de o timer existir. O timer nascia já com o relógio
    adiantado e vencia em 19,9 s, e o `Advance(0,1 s)` não o disparava.
- **A reprodução:** o falso passou a segurar a volta de cada chamada por 150 ms em tempo real, o que abre a janela
  sempre. O teste sem a espera do timer reprovou **3/3 com `esperava 2 chamadas, houve 1`**, a mensagem exata da #371,
  no `inbox` e no `connectors` (as rodadas com defeito do g-2 e do g-2c).
- **A correção:**
  - o relógio de teste conta os timers armados: no inbox, um `FakeTimeProvider` derivado; no connectors, o
    `ManualTimeProvider` ganhou `TimersCreated`;
  - cada `Advance` espera `TimersCreated >= Calls`;
  - a asserção de que nenhuma chamada sai antes da hora não mudou;
  - o `Assert.True(state.Obtained)` virou a espera do estado, porque com a volta segurada a 3ª chamada é contada antes
    de marcar as chaves obtidas.
- **A cópia no connectors** tinha uma espera de 50 ms em tempo real no lugar da do timer, que só encurtava a janela.
  Ela saiu e deu lugar à mesma correção.
- **Os guardas g-2 (inbox) e g-2c (connectors)** (a espera do timer removida) saíram **PROVADO**: 3/3 com o defeito em
  15,1 s, e 3/3 verdes revertidos.

### O grupo B: medida, não suposição

- **A instrumentação:** os auxiliares de espera imprimem `[prazo] <arquivo>:<linha>: <ms> ms` pelo
  `[CallerFilePath]`/`[CallerLineNumber]`:
  - o `Poll.UntilAsync` do inbox e do connectors;
  - os `PollUntilAsync` do debounce;
  - os `WaitUntilAsync` da reconciliação e da parada sob o Kestrel;
  - o `UserBootstrapFixture.WaitForAsync`.

  Os trechos diretos imprimem um rótulo. A saída do console do xUnit v3 vai para a saída da rodada, sem horário; a CPU
  de cada linha vem da janela do caso que a imprime.
- **As medidas** estão no `levantamento.md`, em "Medidas do apply": 92 trechos. O `inbox` e o `connectors` só rodaram
  com CPU 100 no apply, como em dezembro. O `api` caiu até 46 no fechamento.

| Grupo | Trecho | Limite | Maior medido | CPU | Folga | Decisão |
|---|---|---|---|---|---|---|
| B1 | `SweepService_SurvivesAFailedCycle`, espera da publicação | 20 s | 101 ms | 53 | 198× | segura para a F4d, medida com CPU baixa |
| B1 | `WriteWithBlockingPublication`, escrita (piso: o limite do despacho, 1 s) | 5 s | 1018 ms | 69 | 4 s ÷ 18 ms, > 100× | segura, medida com CPU baixa |
| B1 | `AfterAFailedDispatch`, escritas seguintes | 2 s | 83 ms | 46 | 24× | segura, medida com CPU baixa |
| B2 | `Tracked_TerminalWithinGrace`, desde o terminal | 3 s | 252 ms | 100 | 11,9× | **medida só com CPU 100**; folga com CPU baixa desconhecida |
| B3 | `PasswordResetLinkCommand`, o comando | 60 s | 3968 ms | 100 | 15× | **medida só com CPU 100**; nas saídas guardadas, o caso inteiro levou 26,3 s com CPU 23 (limite superior: 2,3×) |
| B4 | `DispatchShutdown`, parada (piso: `InFlightWorkDeadline`, 8 s) | 10 s | 7998 ms | 100 | excesso ~0 | **medida só com CPU 100**; margem de produção de 2 s |
| B5 | `InboxShutdownUnderKestrel`, parada (piso 8 s; teto = carência do compose) | 10 s | 8003 ms; 8,25 s nas saídas guardadas | 100 | 2 s ÷ 0,25 s = 7,9× | **medida só com CPU 100**; não é folga curta medida, então a change não parou (ver abaixo) |
| B6 | esperas de fixture: chaves do emissor (inbox, connectors), anel, bootstrap, barreira e token falsos | 10 a 20 s | 1121 ms (chaves no connectors) | 100 | ≥ 13× | **medida só com CPU 100** |
| B7 | `TheRingKeyHeldInOneDatabase`, `InitializeAsync` | 60 s | 7286 ms | 60 | 8,2× | segura, com CPU 60 |
| B7 | esperas da reconciliação (piso: a carência de 3 s ou a idade máxima de 4 s) | 10 a 15 s | 4108 ms | 100 | > 5× sobre o piso | **medida só com CPU 100** |
| B7 | esperas do debounce | 3 a 5 s | 693 ms | 100 | 4,3× a 20× | **medida só com CPU 100**; a menor é `DebounceSweepServiceTests:153`, 545 ms contra 3 s, 5,5× |
| B7 | `FixtureIssuerKeysWait`, `RoleRoundTrip` | 60 s, 30 s | 3046 ms, 63 ms | 100 | ≥ 20× | **medida só com CPU 100** |
| B7 | `McpSavedCredentialRawSocketTests:95` | 5 s | 1,01 s (o caso inteiro, nas saídas guardadas) | 48 | ≥ 4,95× | sem linha própria; registrada com a duração do caso |

**Nenhuma linha do B teve folga curta medida com CPU baixa,** e nenhuma passou para A.

**O teto da parada do inbox (B4 e B5)** é a carência de 10 s do compose sobre o `InFlightWorkDeadline` de 8 s da
produção (`DebounceSweepService.cs:57`). A margem que a produção deixa é de 2 s.
- **Medido:** o excesso sobre os 8 s foi de ~0 a 0,25 s, só com CPU 100, porque o `inbox` não rodou com CPU baixa.
- **Pela regra,** isso não é folga curta medida, e a change não parou.
- **Fica registrado:** com CPU baixa, a folga é desconhecida, e a margem de 2 s é de produção, não do teste.

### Achado do apply: um prazo de relógio real fora do levantamento

O `inbox` da rodada r1 reprovou `DebounceSweepServiceTests.MessagesWithinWindow_TriggerSingleSendMessage_WithAgentIdFromChannelAndContextIdFromSession`,
com CPU 100: `"Primeira"` sem `"Segunda"`.
- **O mecanismo:** o caso manda a 2ª mensagem 80 ms depois da 1ª e espera que as duas caiam na mesma janela de
  debounce. A janela é de 300 ms em tempo real, configurada na fixture (`OrchestrationFactoryFixture`,
  `Debounce:Window`). Se o `ReceiveAsync` da 2ª passa de ~220 ms, a 1ª sai sozinha.
- **O histórico:** já tinha reprovado em 11/12, com CPU 58 (`telas-da-operacao/fechamento`). Na repetição (r2) e no
  fechamento, passou.
- **Por que a varredura não o achou:** o prazo não está numa linha do teste, e sim na configuração da fixture. As
  outras janelas configuradas nas fixtures são a do debounce (300 ms, também no `ReconciliationFactoryFixture` e no
  `RoundTripFixture`), a varredura de 50 ms e a carência da reconciliação (1 s no `InboxShutdownUnderKestrelTests` e
  no `RoundTripFixture`).
- **Pela regra do D4,** ele seria A, porque reprovou por relógio. A correção, porém, não está no escopo aprovado. É
  decisão do dono: corrigir nesta change, com guarda, ou abrir uma issue.

### Fechamento

- **O seletor** escolheu `check-docs`, `scripts-testes`, `api`, `connectors`, `inbox`, `rt-connectors`, `rt-crossapp` e
  `rt-inbox`.
- **`suite.sh --ignorado-reprova`** no worktree da change, código 0:

  | Suíte | Resultado | CPU mínima |
  |---|---|---|
  | `api` | 2646/2646 | 46 |
  | `inbox` | 372/372 | 100 |
  | `connectors` | 341/341 | 100 |
  | `rt-connectors` | 15/15 | 72 |
  | `rt-crossapp` | 27/27 | 100 |
  | `rt-inbox` | 16/16 | 34 |
  | `scripts` | 79/79 | 100 |

- **Nomes:** pelo `compare-trx.py` e pelo `nomes.txt` da baseline contra o fechamento (`api`, `inbox`, `connectors`),
  os 3359 nomes são iguais, sem caso novo nem caso que saiu.

### Decisões do dono sobre o apply (19/12/2026) e o que elas produziram

**1. O debounce entra no grupo A.** `DebounceSweepServiceTests.MessagesWithinWindow_TriggerSingleSendMessage_…`
reprovou por relógio duas vezes: em 11/12, com CPU 58, e no apply, com CPU 100.
- **A causa:** a 2ª mensagem sai 80 ms depois da 1ª, e o caso afirma um só envio. A janela de debounce da fixture é de
  300 ms em tempo real. O `DebounceSweepService` compara `DateTimeOffset.UtcNow - LastMessageAt` com a janela e roda
  num `PeriodicTimer` real; nenhum dos dois passa por `TimeProvider`.
- **A medida:** o intervalo entre as mensagens (linha `[prazo]`) foi de 94 a 211 ms, em 6 rodadas, todas com CPU 100.
  Contra os 300 ms da janela, a folga é de **1,4×**.
- **A correção sem relógio real exige mudar produção** (o `TimeProvider` no caminho do agrupamento). A change parou e
  levou a decisão ao dono.
- **Decisão do dono (20/12/2026): a opção (b) nesta change, e a (a) numa issue própria, a #400** (fora da trilha, sem
  prazo; o `TimeProvider` nos dois webhooks, nas três leituras de relógio do `DebounceSweepService` e no
  `PeriodicTimer`).
- **A correção (b), só no teste:**
  - **O host:** o caso roda num host próprio, a `WideDebounceWindowFactoryFixture`, uma subclasse da
    `OrchestrationFactoryFixture` com a janela de 1,2 s, segundo fixture da classe.
  - **A janela de 1,2 s** é **5,7×** o maior intervalo medido entre as duas mensagens (211 ms, com CPU 100). **Não há
    medida com CPU baixa no inbox,** porque o `suite.sh` larga cada suíte com CPU 100 e o inbox termina antes de ela
    cair.
  - **O banco é próprio:** o host da classe, com a janela de 300 ms, não varre o banco deste host, e os outros casos da
    classe continuam com a janela de 300 ms.
  - **O prazo do despacho** do caso subiu de 3 s para 10 s, cerca de 7× a janela mais a varredura.
  - **Na rodada `apply/r4`,** o intervalo foi de 107 ms, e a classe aprovou 10/10.
- **O guarda g-3** (`DebounceSweepService.cs:76` com `cutoff = UtcNow`: a varredura ignora a janela) saiu **PROVADO**.
  Com o defeito, 3/3 válidas reprovaram com `"Primeira"` sem `"Segunda"`, a assinatura da reprovação real. Revertido,
  3/3 verdes.
- **Na #61:** este caso e o `ProcessingOneCandidate` ficaram corrigidos. O `DuringCandidateQuery` não depende da janela,
  e não foi corrigido: a espera dele mediu 403 ms contra 3 s (7,4×), só com CPU 100. Por isso o PR só cita a #61, sem
  fechá-la.

**2. Os prazos de configuração das fixtures** (inbox e rt-inbox):

| Prazo | Onde | Quem depende, na direção em que a lentidão reprova | Maior medido | CPU | Folga | Grupo |
|---|---|---|---|---|---|---|
| `Debounce:Window` 300 ms → **1,2 s** (`WideDebounceWindowFactoryFixture`) | `OrchestrationFactoryFixture` | `MessagesWithinWindow`: o intervalo entre as duas mensagens | 211 ms | 100 | 1,4× → **5,7×** | **A, corrigido** (b), guarda g-3; a raiz na #400 |
| `Debounce:Window` 300 ms | `OrchestrationFactoryFixture` | `InfrastructureFailure_ProcessingOneCandidate` (#61): o arranjo entre receber A e armar a falha de A | reprovou com CPU 100 (rodada m3); 400 ms reproduzem 3/3 | 100 | < 1× | **A, corrigido** |
| `Debounce:Window` 300 ms | `ReconciliationFactoryFixture`, `RoundTripFixture` | nenhum: os casos esperam o despacho, sem afirmar agrupamento | — | — | — | D |
| `Debounce:Window` 50 ms, 200 ms, 1 s e 3 s | derivados de `DebounceMessageInstantTests`, `DebounceRestartAndConcurrencyTests` e `DispatchShutdownTests` | nenhum: linhas semeadas ou espera do despacho | — | — | — | D |
| `Debounce:SweepInterval` 20 a 50 ms | todas as fixtures do debounce | nenhum: só atrasa o despacho, e as esperas com prazo estão no B7 | — | — | — | D |
| `DispatchReconciliation:Interval` 100 e 200 ms | `ReconciliationFactoryFixture`, `RoundTripFixture` | nenhum: só atrasa, as esperas estão no B7 | — | — | — | D |
| `DispatchReconciliation:TerminalGrace` 1 s | `InboxShutdownUnderKestrelTests`, `RoundTripFixture` | nenhum: a entrega espera a carência passar, e as esperas têm prazo próprio | — | — | — | D |
| `DispatchReconciliation:TerminalGrace` 3 s | `ReconciliationFactoryFixture` | `Tracked_TerminalWithinGrace` (o B2) | 252 ms | 100 | 11,9× | B2, medida só com CPU 100 |
| `UntrackedDispatchMaxAge` 4 s | `ReconciliationFactoryFixture` | piso: o caso espera a idade passar | — | — | — | D |

**A correção do caso da #61** (`InfrastructureFailure_ProcessingOneCandidate_…`, só teste):
- **A causa:** o teste recebia A, resolvia a sessão, recebia B e só então armava a falha de A, pelo `ContextId`. Se o
  arranjo passasse de 300 ms, a varredura despachava A com sucesso, e o log do erro com o id de A nunca vinha.
  - Na rodada m3, ele reprovou assim com CPU 100, em `PollUntil` (`:356`).
  - Com o arranjo atrasado em 400 ms, o caso antigo reprovou 3/3, no mesmo ponto (`repro61/`).
- **A correção:** a falha de A é armada antes de A chegar, pelo texto da mensagem.
- **O guarda g-61** (sem o `catch` por candidato, `DebounceSweepService.cs:121`) saiu **PROVADO**: 3/3 com o defeito e
  3/3 verdes revertidos.
- **O caso irmão** `InfrastructureFailure_DuringCandidateQuery_…` não depende da janela. O `PollUntil` síncrono das duas
  classes do debounce passou a imprimir a linha `[prazo]`: o maior foi 403 ms contra 3 s (7,4×), com CPU 100.
- **Na #61:** o comentário registra a causa dos dois casos da janela.

**3. B3, o trecho que o teto limita.** A linha `[prazo]` mede de `startedAt` até a volta do comando, que inclui o
instante em que o comando calcula a validade (`PasswordResetLink.cs:33`). Isso é um limite superior do trecho.

| Rodada | Trecho | CPU no caso |
|---|---|---|
| r3 (filtro) | 2,74 s | 100 |
| fechamento | 3,97 s | 100 |
| m1 | 4,72 s | — |
| m2 | **5,67 s** | **51** |
| m3 | 4,34 s | — |
| fechamento 2 | — | 44 (a menor medida) |

- **O maior com CPU baixa** foi 5,67 s com CPU 51, contra o teto de 60 s: **10,6×**. Ele fica no B, seguro com CPU de
  44 a 51.
- **O que não foi medido:** o trecho com CPU 23. Os 26,3 s das saídas guardadas eram o caso inteiro com CPU 23,
  incluindo a criação do usuário e o link anterior, antes do `startedAt`.

**4. O fechamento depois das decisões.** O seletor escolheu as mesmas suítes de antes, todas pelo
`suite.sh --ignorado-reprova`, com código 0:

| Suíte | Resultado | CPU mínima |
|---|---|---|
| `api` | 2646/2646 | 41 |
| `inbox` | 372/372, em três rodadas | 100 |
| `connectors` | 341/341 | 100 |
| `rt-connectors` | 15/15 | 100 |
| `rt-crossapp` | 27/27 | 100 |
| `rt-inbox` | 16/16 | 100 |
| `scripts` | 79/79 | 100 |

- **Nomes:** o `compare-trx.py` contra a baseline não tem caso de antes sem par nem caso novo, no `api`, no `inbox` e
  no `connectors`.
- **As rodadas de medida** m1 a m3 (`api`, `inbox` e `rt-inbox`) aprovaram, fora a m3 do `inbox`, que é a ocorrência da
  #61 acima.

### Fechamento final (20/12/2026, depois da decisão sobre o debounce)

`suite.sh --ignorado-reprova` no worktree da change (`fechamento3`), com as suítes do seletor. Código 0:

| Suíte | Resultado | CPU mínima |
|---|---|---|
| `api` | 2646/2646 | 34 |
| `inbox` | 372/372 | 100 |
| `connectors` | 341/341 | 100 |
| `rt-connectors` | 15/15 | 100 |
| `rt-crossapp` | 27/27 | 100 |
| `rt-inbox` | 16/16 | 100 |
| `scripts` | 79/79 | 100 |

Pelo `compare-trx.py`, os nomes do `api`, do `inbox` e do `connectors` são iguais aos da baseline, sem caso novo nem caso
que saiu.

## Risks / Trade-offs

- **[A duração do caso superestima a espera]** → É limite superior, e por isso o B mede o trecho antes de decidir.
  Nada entra ou sai só pela duração do caso, salvo quando ela já dá folga de 5× ou mais.
- **[O inbox quase não roda com CPU baixa]** → A linha medida só com CPU 100 é registrada assim, e não declarada segura
  para a F4d (D4).
- **[A medida do B5 pode apontar para produção]** → A change para e leva a decisão ao dono.
- **[O teto do A1 perto do padrão de 100 s não discrimina]** → O teto fica abaixo de 50 s (D2).
- **[A linha `[prazo]` fica nos testes]** → É a convenção da F4c2. Ela custa uma linha de saída por trecho e é a medida
  da próxima revisão.

## Open Questions

Nenhuma. A extensão do frontend foi decidida pelo dono e foi para a F4c4 (#399).

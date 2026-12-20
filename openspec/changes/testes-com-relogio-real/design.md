## Context

A #398 é sub-issue da #357 e vem antes da F4d (#389). Na F4d, toda reprovação conta com qualquer CPU (decisão do dono,
19/12/2026).

**Base:** `b737321`, o merge do PR #397, a F4c1. Worktrees `testes-com-relogio-real` (a change) e `398-baseline`
(destacado em `b737321`).

### Como o levantamento foi feito

Os roteiros do levantamento ficam fora do git, em `rascunhos/`, com cópia em
`~/.cache/buteco-agents/testes-com-relogio-real/rascunhos/`.

1. **As linhas:** varredura dos testes .NET (`apps/*/tests`, `tests/`, `libs/`) e do frontend (`*.test.ts(x)`,
   `src/test/setup.ts`, `vite.config.ts`) pelos padrões de relógio real:
   - .NET: `Stopwatch`, `Elapsed`, `InRange` de tempo, diferença de `UtcNow`, `UntilAsync`/`PollUntilAsync`/
     `WaitUntilAsync`, `WaitAsync(TimeSpan)`, `CancelAfter`, `Timeout =`, `timeout:` e laços com `deadline`;
   - frontend: `testTimeout`, `hookTimeout`, `asyncUtilTimeout`, `waitFor`/`findBy` com `timeout`.

   Os comentários, as definições de auxiliar e os `WaitAsync` só com token ficam fora. Também ficam fora o
   `Timeout = InfiniteTimeSpan` e as validações de campo `timeout`.
2. **O limite** sai do literal da instrução, do padrão do auxiliar (`Poll.UntilAsync`, 15 s) ou da constante lida no
   código.
3. **O dono de cada linha** é o método de teste que a contém, ou os casos do arquivo que chamam o auxiliar.
4. **A medida:** um índice de 758.948 resultados em 8267 casos, de 1446 saídas guardadas (`.trx` e `frontend*.json`).
   Entram as de 01/12/2026 em diante, sem as rodadas de defeito de guarda: 737 saídas .NET e 24 do frontend.
   - **O maior tempo medido** é a duração do caso dono, um limite superior do intervalo, ou a medida que o próprio caso
     imprime (`=== parada concluída em … ms`).
   - **A CPU** é o mínimo das amostras do `-cpu.txt` na janela do caso. No frontend, é o mínimo da rodada.
   - **As reprovações de dezembro** (118, fora defeito e diagnóstico) foram lidas com a mensagem, para separar o
     relógio de outras causas.

**Um viés que o levantamento mostra.** O `suite.sh` espera a CPU 100 antes de cada suíte. Só as longas (`api`, 6 a 20
min; `frontend`, 2 a 3 min) chegam a rodar com a CPU estrangulada. O `inbox`, o `connectors`, o `workers` e os `rt-*`
quase só têm medida com CPU 100, e na F4d será igual, porque ela usa o mesmo roteiro.

## Goals / Non-Goals

**Goals:**
- Toda asserção e todo prazo de relógio real das suítes têm a folga registrada, com a medida e a CPU.
- As de folga curta com CPU baixa saem desta change corrigidas pela causa, com guarda.
- A #371 fecha pela causa, e a #226 fecha pela causa ou fica registrada com o motivo.

**Non-Goals:**
- **As intermitentes com issue própria que reprovaram com CPU 100:** o `OrphanDispatchRoundTripTests` (#176), a
  `AgentDelegation*` (#329), a `SessionSerializationRoundTripTests` e a `ServiceTokenRoundTripTests.S2`. Elas não são
  folga de relógio, e o levantamento as registra no grupo D ou no C.
- **Mudar prazo de produção.** O B5 pode apontar para um. Se apontar, a change para.
- **Mudar a espera por CPU 100 do `suite.sh`.**

## Decisions

### D1. Os grupos e a regra

A folga é `limite ÷ medido`. Quando o intervalo soma um prazo do sistema sob teste (o piso, por exemplo os 10 s do
`ProviderTimeout`), a folga é `(limite − piso) ÷ (medido − piso)`. A regra de 5× vem da F4c2: folga de pelo menos 5×
o máximo medido.

| Grupo | Critério | Quantas | O que acontece |
|---|---|---|---|
| **A** | reprovou por relógio, ou folga medida < 5× com CPU baixa, ou decisão do dono (#371) | A1 1, A2 4 linhas (o caso e o gêmeo), A3 o prazo da suíte do frontend | correção pela causa e guarda |
| **B** | folga < 5× pela duração do caso, com CPU abaixo de 100, mas o intervalo não está isolado; ou sem duração própria (fixture) | 44 linhas .NET (B1 a B7), mais o `asyncUtilTimeout` e o `hookTimeout` do frontend (B8) | linha `[prazo]`, 5 rodadas, e a regra decide: < 5× com CPU baixa vira A |
| **C** | máximo só com CPU 100 e folga < 5× pela duração do caso, ou sem medida em dezembro | 40 | registrada com o motivo; vigiada na F4d |
| **D** | folga ≥ 5×; prazo do sistema sob teste que o caso espera vencer (a lentidão não reprova); piso (`>=`); reprovação com CPU 100 de outra issue | 101 | fora, com o motivo |

A tabela linha a linha está em `levantamento.md`. Os destaques:

| Grupo | Onde | Limite | Maior tempo medido | CPU | Folga |
|---|---|---|---|---|---|
| A1 | `FederatedProviderUnreachableTests.cs:72` (api) | 13 s, piso 10 s | 13,08 s, reprovou | 32 (23 na rodada) | 0,97× |
| A2 | `IssuerKeysRetrieverTests.cs:124-145` (inbox) | 15 s | 15,38 s, reprovou 2× | 100 | 0,98× |
| A2 | `IssuerKeysRetrieverTests.cs:124-145` (connectors, gêmeo) | 15 s | 1,59 s | 100 | 9,5× |
| A3 | `testTimeout` (`vite.config.ts:50`) | 15 s | 15,31 s; 7 casos estouraram | 27 a 32 | < 1× |
| B1 | `KnowledgeDocumentCatalogTests.IndexingDispatch.cs:297, 362, 433` (api) | 20 s, 5 s, 2 s | 17,3, 22,4 e 19,0 s (o caso) | 27 a 37 | 0,1× a 1,2× |
| B2 | `DispatchReconciliationTests.cs:89` (inbox): `UtcNow − terminalAt < 3 s` | 3 s | 3,37 s (o caso) | 51 | 0,89× |
| B3 | `PasswordResetLinkCommandTests.cs:87` (api): validade ± 1 min | 60 s | 26,3 s (o caso) | 23 | 2,3× |
| B4 | `DispatchShutdownTests.cs:49, 56` (inbox): parada < 10 s | 10 s | 10,76 s (o caso) | 100 | 0,93× |
| B5 | `InboxShutdownUnderKestrelTests.cs` (inbox): parada < 10 s, o grace do compose | 10 s | 8,25 s e 6,10 s (impressas) | 100 e 41 | 1,2× e 1,6× |
| B6 | esperas de fixture: `TestIssuerTokens.RingLoadTimeout`, `UserBootstrapFixture`, `Poll` das chaves no inbox e no connectors, `FakeTokenEndpoint` | 10 a 20 s | sem duração própria | — | — |
| B7 | 12 esperas com folga de 1,4× a 5× pela duração do caso, com CPU 30 a 90 | 5 a 60 s | — | — | — |
| B8 | `asyncUtilTimeout` 5 s e `hookTimeout` 10 s (frontend) | 5 e 10 s | sem medida por espera; nenhuma reprovação "Unable to find" em dezembro | — | — |

### D2. A1: o teto da `FederatedProviderHangingTests`

- **O defeito que o caso guarda:** sem o `CancelAfter(ProviderTimeout)` do início (`FederatedChallenge.cs:55`), o
  `HttpClient` cai no padrão de 100 s, e o início não desiste a tempo.
- **A causa da reprovação:** o teto de 13 s deixa 3 s de margem sobre o piso de 10 s. Com a CPU em 32, o excesso foi de
  3,08 s.
- **A correção:**
  - o caso ganha a linha `[prazo] FederatedHanging inicio: <ms> ms`, e o apply mede o excesso em todas as rodadas do
    `api`;
  - o teto passa a `ProviderTimeout + margem`, com a margem de pelo menos 5× o maior excesso medido. A partida é de 20 s
    de margem, um teto de 30 s;
  - o teto fica abaixo de 50 s, a metade dos 100 s do padrão, para o guarda discriminar;
  - o piso (`ProviderTimeout − 1 s`) não muda.
- **O guarda g-1:** tira o `CancelAfter` da linha 55. O caso reprova pelo teto, 3/3, e revertido aprova 3/3.
  - **Se o teto não discriminar** (o caso esperar os 100 s inteiros e o teto ficar perto disso), o guarda usa o
    `--blame-hang-timeout` ou uma espera do próprio caso. O caso nunca espera mais que o teto.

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
- **O gêmeo no `apps/connectors`** tem a mesma estrutura (`IssuerKeysRetrieverTests.cs:113-150`) e recebe a mesma
  correção.
- **O guarda g-2 (e g-2c no connectors):** o defeito é avançar sem esperar o timer, com a volta segurada. Ele reprova
  3/3 e aprova 3/3 revertido.

### D4. A3: o prazo da suíte do frontend, e a #226

- **O que os números mostram (dezembro):**
  - 7 casos estouraram os 15 s, com CPU 27 a 32, em quatro arquivos: `HttpToolOperationCreatePage`,
    `KnowledgeBaseCreatePage.sync` (#226), `McpServerForm` e `HttpToolCreatePage`;
  - 35 casos passaram de 10 s, 120 de 5 s e 207 de 3 s, em 36 arquivos (a tabela está no `levantamento.md`).
- **O pedido da #226:** "não aumentar o timeout". Isso esconderia o custo, e a próxima queda de CPU acharia o novo
  limite. A causa a medir é o custo de cada caso com a máquina ociosa: a página inteira montada por caso, o dropdown do
  Mantine em portal, ou o `findBy` esperando o prazo inteiro.
- **A causa, medida no apply:**
  - os arquivos com caso acima de 7,5 s com CPU baixa (13 arquivos, 70 casos) rodam sozinhos com a máquina ociosa;
  - um `asyncWrapper` temporário, fora do git, no `setup.ts`, registra o tempo de cada `waitFor`/`findBy`. Ele também
    serve ao B8;
  - o custo de cada caso fica dividido em montagem, digitação e espera.
- **A correção:** reduzir o custo pela causa achada nos arquivos do topo, com o caso da #226 incluído. Depois, fixar o
  `testTimeout` pela regra do D1 sobre o novo máximo, com a CPU mais baixa observada.
- **A decisão do dono** sobre a extensão disso está nas Open Questions.
- **O guarda g-3:** o caso da #226 com a causa reintroduzida (o custo que a correção tirou) passa do prazo medido, 3/3.

### D5. As rodadas de medida do grupo B

- **Instrumentação:** cada trecho do grupo B ganha a linha `[prazo] <trecho>: <ms> ms`, como na F4c2.
  - As esperas de fixture (B6) imprimem no `InitializeAsync`, que vai para o log da suíte.
  - O B8 usa o `asyncWrapper` do D4.
- **As rodadas:** 5 do `api`, do `inbox` e do `frontend`, pelo `suite.sh --ignorado-reprova` no worktree da change, uma
  suíte por vez, com qualquer CPU e a CPU de cada uma registrada. As linhas do `rt-inbox` do B7 (`RoleRoundTripTests`)
  entram com 5 rodadas do `rt-inbox`. São ~1 h de máquina.
- **A decisão por linha:** o maior tempo medido, com a CPU, contra o limite.
  - **Folga < 5× com CPU abaixo de 100:** vira A e ganha correção pela causa e guarda nesta change.
  - **O resto:** fica registrado no design com a medida.
  - **O B5** (o grace de 10 s do compose é requisito de produção): se a folga medida for curta, a change para e pede
    decisão antes de qualquer mudança.

### D6. Os guardas

Pelo `scripts/medicao/guarda.py`, com 3/3 com o defeito e 3/3 revertido, e CPU 100. Para cada caso que mudar de
limite, o guarda prova que o defeito que o caso protege ainda reprova dentro do limite novo.

### D7. O fechamento

- **Baseline:** em `398-baseline`, pelo `suite.sh --ignorado-reprova`, do `api`, do `inbox`, do `connectors` e do
  `frontend`, com `nomes.txt`.
- **Fechamento:** essas suítes e as que o `scripts/selecionar-testes.py --passos` escolher, com código 0.
- **Nomes:** o `compare-trx.py` e o `nomes.txt` contra a baseline mostram só o que a change mudou.

### Árvore de arquivos

```
apps/api/tests/Buteco.Api.Tests/
└── Identity/Federated/FederatedProviderUnreachableTests.cs   (A1: teto medido e linha [prazo])
apps/inbox/tests/Buteco.Inbox.Tests/
└── IssuerKeysRetrieverTests.cs                               (A2: espera do timer antes do Advance)
apps/connectors/tests/Buteco.Connectors.Tests/
└── IssuerKeysRetrieverTests.cs                               (A2: o gêmeo)
apps/frontend/
├── vite.config.ts                                            (A3: testTimeout pela medida)
├── src/test/setup.ts                                         (A3/B8: só se a decisão mudar o asyncUtilTimeout)
└── src/features/**/*.test.tsx                                (A3: os arquivos do topo, pela decisão do dono)
<arquivos do grupo B que a medida puser na change>            (linha [prazo] e correção)
openspec/changes/testes-com-relogio-real/
├── levantamento.md                                           (a tabela linha a linha)
└── rascunhos/                                                (fora do git: varre.py, indice.py, extrai.py,
                                                               tabela.py, classifica.py, gera_md.py, dono.py,
                                                               falhas.py, guardas.json)
02-HISTORICO_E_STATUS.md, CHANGELOG.md                        (antes do archive)
```

Nenhum arquivo de produção, nenhum de `libs/`.

## Risks / Trade-offs

- **[A duração do caso superestima a espera]** → É limite superior, e por isso o B mede o trecho antes de decidir.
  Nada entra ou sai só pela duração do caso, salvo quando ela já dá folga de 5× ou mais.
- **[As suítes curtas quase nunca rodam com CPU baixa (C)]** → Registrado. Elas ficam vigiadas na F4d, que usa o
  mesmo roteiro, com a mesma espera por CPU 100 no início de cada suíte.
- **[O A3 pode crescer muito]** → A extensão é decisão do dono (Open Questions). O mínimo é o caso da #226 e os
  arquivos que estouraram.
- **[A medida do B5 pode apontar para produção]** → A change para e pede decisão.
- **[O teto do A1 perto do padrão de 100 s não discrimina]** → O teto fica abaixo de 50 s (D2).

## Open Questions

- **A extensão do A3 (frontend).** Pela regra de 5×, o `testTimeout` de 15 s pede casos de até 3 s com a CPU mais
  baixa. Hoje, 207 casos de 36 arquivos passam disso. As opções:
  - **(a) Só reduzir o custo**, até todo caso caber em 3 s com CPU baixa. Respeita a #226 ("não aumentar o timeout"),
    mas é a reescrita de boa parte da suíte do frontend.
  - **(b) Reduzir o custo dos arquivos do topo** (13 arquivos, 70 casos acima de 7,5 s, entre eles os 4 que estouraram
    e o da #226), e depois fixar o `testTimeout` em 5× o novo máximo com a CPU mais baixa observada.
  - **(c) Só subir o `testTimeout`** para 5× o máximo medido. Contraria a #226.

  **Recomendo a (b).** Tira o custo onde ele está concentrado e torna o prazo uma medida. A #226 fecha pela causa no
  arquivo dela, e o prazo deixa de ser um número fixo a defender.

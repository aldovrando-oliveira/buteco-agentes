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
- **[O inbox quase não roda com CPU baixa]** → A linha medida só com CPU 100 é registrada assim, e não declarada segura
  para a F4d (D4).
- **[A medida do B5 pode apontar para produção]** → A change para e leva a decisão ao dono.
- **[O teto do A1 perto do padrão de 100 s não discrimina]** → O teto fica abaixo de 50 s (D2).
- **[A linha `[prazo]` fica nos testes]** → É a convenção da F4c2. Ela custa uma linha de saída por trecho e é a medida
  da próxima revisão.

## Open Questions

Nenhuma. A extensão do frontend foi decidida pelo dono e foi para a F4c4 (#399).

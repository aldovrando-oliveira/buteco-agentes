## Context

**Issue:** #383, a F4-0 da #357. A proposta tem o motivo. Aqui estão as decisões de como versionar.

**O que existe hoje, fora do git** (`~/.cache/buteco-agents/bin/`, 289 arquivos):

| Roteiro do cache | O que faz | Usado em |
|---|---|---|
| `suite-leves.sh` | Um passo (`build-<s>`, `<s>` ou `filt-<s>`) de uma das 6 suítes com contêiner. Toma o lock (`zsystem flock`, código 75 se ocupado), espera CPU 100 e load < 8, acerta o relógio da VM, amostra a CPU a cada `AMOSTRA` s, grava `podman events` e o veredito assimétrico | #352, F1 a F3 |
| `356-rodada.sh` | O estado da VM (`podman ps -a`, `free -m`) antes e depois de cada passo. Não larga com contêiner de outro dono (código 3). Espera o lock em vez de desistir | F3 |
| `356-serie.sh`, `356-baseline.sh`, `355-fechamento.py` | Série alternada c/b, ou só b. Antes de cada rodada, confere a `origin/main`, e para se ela mudar no binário. O `355-fechamento.py` decide se a rodada é comparável e completa até 3 comparáveis por lado | F5, F3 |
| `354-guarda.py` a `356-guarda.py` | Convenção 15. Confere a faixa, guarda a cópia com sha256, aplica o defeito, faz até 3 rodadas válidas, restaura no `finally`, confere o sha256, aplica `os.utime` e faz 3 rodadas revertidas. **A tabela de defeitos está no código**, com `lambda` | F2, F5, F3 |
| `compare-trx.py`, `nomes-trx.py` | Nomes por multiconjunto, com o GUID normalizado (#214) | todas |
| `356-tabela.py` | Tabela por suíte e rodada a partir dos estados, `.trx` e VM | F3 |

**Caminhos fixos que não podem ir para o repositório:** o diretório pessoal, nos worktrees (`/Users/…/.claude/worktrees/…`) e nas saídas.

**O que nenhum roteiro faz hoje:**
- rodar `apps/connectors`, as três de `libs/`, `apps/frontend` e `scripts/`;
- o levantamento de ignorados da #381.

**Levantamento na `main` de hoje (`265b468`):** as duas linhas da #381, e nenhuma outra:
- `IdentityTokenPruneQueryPlanTests.cs:20`, `Skip = "Medição: …"`;
- `ManualGoogleDriveTests.cs:23`, `Skip = "Manual: …"`.

O fechamento usa isso como prova de que o roteiro acha o que existe (tarefa 6.3).

**Seletor:** `scripts/**` já é a linha 8 (`selecionar-testes.py:269`), que não acrescenta passo aos dois de todo plano (`check-docs` e `scripts-testes`). Não há CI. Os testes de `scripts/` rodam pelo `unittest` no plano e no checklist do PR.

**Máquina:** macOS com a VM do Podman (5.8.3), zsh 5.9 e Python 3.14.6. Nenhuma dependência nova.

## Goals / Non-Goals

**Goals:**
- Reproduzir, a partir do repositório, o que as F1 a F3 fizeram: rodada, série, guarda, comparação e tabela.
- Uma rodada alcança as 12 suítes. A F4d (#389) depende disso.
- O levantamento de ignorados como comando com código de saída. A F4b (#384) e a F4d dependem disso.
- O que é do Mac documentado, e o comportamento fora dele definido.
- Cada garantia dos roteiros coberta por teste de `scripts/` com guarda.

**Non-Goals:**
- Mudar regra de medição. O que é rodada comparável, o mínimo por lado, a regra assimétrica e a regra da F4d são
  decisões de cada change, e continuam registradas nelas (`test-infrastructure`, `02`).
- Rodar roteiro em CI.
- Apagar o `~/.cache/buteco-agents/bin/`. Ele é histórico das séries já registradas no `02`.
- Medir ganho de tempo. Esta change não toca suíte, e por isso não tem baseline nem série de duração.

## Decisions

### D1. Linguagem por papel

- **`suite.sh`, `rodada.sh` e `ignorados.sh` ficam em zsh.**
  - O `suite.sh` é o `suite-leves.sh`, já validado em quatro fatias. O lock por `zsystem flock` é compatível com o dos
    roteiros que ainda estejam rodando do cache.
  - O `ignorados.sh` é um `git grep` com código de saída.
- **`serie.py` e `guarda.py` ficam em Python.**
  - A decisão de parar a série, a de rodada comparável e a de rodada válida do guarda são as partes que precisam de
    teste sem suíte.
  - Em Python elas são funções importáveis pelo `unittest`, no molde do `selecionar-testes.py`.
  - **Desvio do texto da #383:** ela diz `serie.sh`. O nome passa a ser `serie.py`, pela testabilidade. O
    `356-serie.sh` era só um laço sobre o `rodada.sh`, e a lógica que o `355-fechamento.py` já tinha em Python é a
    que fica.
- **`compare-trx.py`, `nomes-trx.py`, `tabela.py` e `contagem.py`** (novo, D3): Python, só com a biblioteca padrão.

### D2. Sem caminho fixo: argumentos e uma raiz de cache

- **Raiz:** `M=${XDG_CACHE_HOME:-$HOME/.cache}/buteco-agents`.
  - O lock é `$M/suites.lock`, o mesmo arquivo do `suite-leves.sh` quando `XDG_CACHE_HOME` não está definida. Um
    roteiro do cache e um do repositório se excluem (cenário da spec).
  - A saída padrão é `$M/<nome-da-change>/`, quando o roteiro aceita omiti-la.
- **Worktrees, saída, commit de partida e suítes vêm de argumento.**
  - Os roteiros acham os vizinhos pelo próprio diretório (`${0:A:h}` no zsh, `Path(__file__).parent` no Python).
- **O que é do projeto, e não da pessoa, fica fixo:** `TZ=America/Sao_Paulo`, `DOTNET_SYSTEM_NET_DISABLEIPV6=1` e
  `TESTCONTAINERS_RYUK_DISABLED=true`. Cada um tem o motivo registrado no `docs/development.md`.

### D3. As 12 suítes no `suite.sh`

O mapa ganha `connectors`, `libs-provider-catalog`, `libs-outbound-destinations` e `libs-http-tool-contract`, mais as
6 de hoje, e dois passos que não são `dotnet test`:

| Passo | Comando | Resultado lido por |
|---|---|---|
| .NET (10) | `dotnet test <csproj> --no-build --logger trx;LogFileName=<saida>/<s>.trx` | `.trx` (`Counters`) |
| `frontend` | `npm test -- --reporter=default --reporter=junit --outputFile.junit=<saida>/frontend.junit.xml`, em `apps/frontend` | JUnit (`tests`, `failures`, `errors`, `skipped`) |
| `scripts` | `python3 -B -m unittest discover -s scripts/tests -v` | o resumo do `unittest` (`Ran N`, `failures=`, `errors=`, `skipped=`) |

- **`build-<s>`** existe só para as .NET.
- **O `frontend` exige o `npm ci` feito antes.** O roteiro confere `apps/frontend/node_modules` e sai com erro nomeado,
  em vez de instalar por conta própria.
- **`contagem.py`** lê os três formatos (`trx`, `junit`, `unittest`), só com a biblioteca padrão:
  - `contagem.py contar <tipo> <arquivo>` devolve `total aprovados reprovados ignorados`. O `suite.sh` grava isso no
    estado, na linha `contagem:`. Arquivo ausente ou ilegível é total 0 (e o veredito vira `VAZIA`, D4).
  - `contagem.py resultados <tipo> <arquivo>` devolve uma linha por caso, `resultado<TAB>nome`, com o resultado
    normalizado para `Passed`, `Failed` ou `NotExecuted`. É o que o guarda lê (D5), em qualquer executor.
  - `contagem.py veredito …` é a regra da D4. As três são funções importáveis, as mesmas que os testes exercitam.
- **Passo desconhecido:** é recusado antes do lock, sem tocar em VM nem em suíte.

### D4. Veredito e CPU

- **O veredito vira o subcomando `suite.sh veredito <exit> <arquivo-cpu> <tipo> <resultado> [--ignorado-reprova]`**,
  que chama o `contagem.py veredito`. O laço o usa, e os testes também.
- **Regra, a de hoje mais dois pontos novos (ajustes do dono na revisão, 15/12/2026):**
  1. nenhum caso executado (aprovados + reprovados = 0) → `VAZIA`, com qualquer exit e qualquer CPU. Total 0 e "todos
     ignorados" caem aqui. `VAZIA` nunca é `APROVADA`;
  2. com `--ignorado-reprova` e ignorados > 0 → `REPROVADA (válida)`, com qualquer exit e qualquer CPU, e o passo sai
     com 6. O ignorado é contado no arquivo de resultado, e não depende de CPU, por isso a reprovação é válida;
  3. exit 0 → `APROVADA`;
  4. exit ≠ 0 e todas as amostras com 100 → `REPROVADA (válida)`;
  5. qualquer outro caso → `INCONCLUSIVA`.
- **Ignorados no rótulo:** com ignorados > 0, o veredito leva a contagem, `APROVADA (1 ignorado)`,
  `INCONCLUSIVA (2 ignorados)`, `REPROVADA (válida; 1 ignorado)`.
  - A F4d (#389) roda com `--ignorado-reprova`. O `rodada.sh` repassa a opção ao `suite.sh`.
- **Código de saída, um por veredito (ajuste do dono na revisão do apply, 16/12/2026).** No apply, todo passo que não
  aprovava saía com 6, e a reprovação e o ignorado da F4d não se distinguiam pelo código. Agora:

  | Código | Veredito |
  |---|---|
  | 0 | `APROVADA` |
  | 6 | `REPROVADA (válida)`: reprovação com CPU 100 |
  | 7 | reprovada pelo `--ignorado-reprova` (o rótulo continua `REPROVADA (válida; N ignorados)`) |
  | 8 | `INCONCLUSIVA` |
  | 9 | `VAZIA` |
  | 10 | build que falhou (só no `suite.sh`) |

  - O `suite.sh` e o `rodada.sh` saem com o mais grave dos passos, pelo `contagem.py pior`, na precedência 6, 7, 9,
    10, 8. Um código fora da tabela vem antes de todos. O 2, o 3 e o 75 continuam como estavam.
  - Com a opção, a regra 2 vem antes do exit: uma suíte com ignorado e com caso reprovado sai com 7. A contagem de
    reprovados fica na linha `contagem:`. **Corrigido depois do archive (revisão do PR #390, 16/12/2026):** ver a
    nota no fim deste documento.
  - O de hoje saía sempre com 0. A série e o guarda leem o estado, e não o código.
- **Sem `pmset`** (fora do Mac), a amostra é `n/d`.
  - A espera por CPU 100 é pulada, e a por load continua (`/proc/loadavg` ou `sysctl`).
  - Uma reprovação sem medida de CPU é `INCONCLUSIVA`, nunca `REPROVADA (válida)`.
- **O roteiro não decide o que uma inconclusiva significa.** A regra da F4d (#389), por exemplo, conta toda
  reprovação. Ela lê o exit e a CPU do estado, e não o rótulo.

### D5. O guarda com a tabela fora do código

- **A tabela é JSON**, um objeto por defeito:

  ```json
  {"d2": {"suite": "inbox", "filtro": "FullyQualifiedName~.ContactSessionResolverTests.",
          "arquivo": "apps/inbox/src/Buteco.Inbox/Contacts/ContactSessionResolver.cs", "linha": 121,
          "trechos": ["dbContext.Entry(contact).State = EntityState.Detached;"],
          "novo": [], "casos": ["FindOrCreateSessionAsync_ConcurrentCallsSamePair_…"]}}
  ```

  - **`novo` são as linhas literais**, com indentação, que substituem a faixa. Lista vazia remove a faixa.
  - **Troca o `lambda` dos roteiros antigos.** Literal é revisável no diff da change, e JSON não executa código.
- **Uso:** `guarda.py <tabela.json> <id> <worktree> <saida> [--discriminacao]`.
  - A flag só muda o subdiretório (`<id>/antiga/`), como no `356-guarda.py`.
- **Ordem, a mesma do `356-guarda.py`:**
  1. Confere cada trecho. Se algum não confere, aborta sem escrever nada.
  2. Cópia com sha256.
  3. Aplica e grava o `defeito.diff`.
  4. Build e até 3 rodadas válidas com o defeito, no máximo 10 tentativas.
  5. **No `finally`:** restaura pela cópia, confere o sha256 e aplica `os.utime`.
  6. Build e 3 rodadas válidas revertidas.
  7. A linha `RESULTADO`.
- **Rodada válida no guarda:** CPU 100 do início ao fim, como nas F2 a F3. A tabela pode trocar o limiar (`cpu_min`)
  se uma change decidir outro.
- **Os casos nomeados (ajuste do dono na revisão, 15/12/2026).** A decisão é **todos**, a mesma do `356-guarda.py`:
  - **com o defeito, "pegou"** só quando cada caso de `casos` tem ao menos um resultado `Failed`. Uma `Theory` conta
    se ao menos uma linha dela reprova. Reprovação de caso fora da lista fica registrada (`outros reprovados: …`), mas
    não conta, nem para pegar nem para descartar a rodada;
  - **revertido, "verde"** só com exit 0, caso executado, e todo resultado dos casos de `casos` `Passed`;
  - **caso nomeado ausente** do resultado é erro do guarda (`ERRO: caso nomeado ausente: <nome>`), e a rodada não conta
    como "pegou" nem como verde. Um filtro errado ou um caso renomeado não vira verde por omissão;
  - **rodada `VAZIA`** (D4) não conta como "pegou" nem como verde;
  - **casamento do nome:** o nome do resultado, sem os argumentos e com o GUID normalizado, é igual ao caso ou termina
    em `.` + caso. Caso com `(` casa o nome inteiro.
  - Por que todos, e não ao menos um: a tabela nomeia os casos que provam o defeito. Se um deles passa com o defeito,
    ele não prova o que a tabela diz, e isso é o que o guarda tem de mostrar.
- **O executor de rodada** é o `rodada.sh` vizinho, ou o que `MEDICAO_RODADA` apontar. Os testes passam um executor
  falso, que grava estado e `.trx` de exemplo. Assim provam a aplicação, a restauração e a contagem sem build nem
  contêiner.

### D6. A série

- **Uso:** `serie.py --change <wt> --baseline <wt> --base <commit> --suites <s,…> --saida <dir> --cpu-min <n> --contêineres <lado>=<imagem>:<n>,… --minimo <n> [--so-baseline] [--max <n>]`.
- **Alternância:** `(c1 b1) (b2 c2) (c3 b3)`. Depois, só o lado que ainda não tem o mínimo de comparáveis, até `--max`
  rodadas por lado.
  - É a regra do `355-fechamento.py`, sem o número fixo.
- **Antes de cada rodada:**
  - `git fetch` e `git diff --name-only <base> origin/main`, gravado;
  - **para (código 4)** se algum caminho casar com `^(apps/|libs/|tests/|Directory\..*\.props$|global\.json$)`;
  - o worktree do lado tem de estar no commit esperado e limpo (código 4).
- **Rodada comparável:** CPU mínima ≥ `--cpu-min`, contêineres iniciados iguais aos esperados do lado e VM vazia na
  largada. Os motivos de cada rodada fora ficam no `rodadas.jsonl`.
- **O critério vai para o log antes da primeira rodada**, por exigência da `test-infrastructure`. Mudar argumento no
  meio da série é recomeçar a série.
- **Reprovação com CPU 100** para a série (código 5), como no `355-fechamento.py`.
- **Rodada `VAZIA`** (D4) não é comparável e para a série (código 5), com o motivo no log.

### D7. O levantamento de ignorados

- **`ignorados.sh [<raiz>]`**: um `git grep -n -E` por família, só em arquivos versionados.

  | Família | Onde | Padrão |
  |---|---|---|
  | .NET | `apps/*/tests/**/*.cs`, `libs/*.Tests/**/*.cs`, `tests/**/*.cs` | `\bSkip\s*=`, `SkippableFact`, `SkippableTheory`, `Skip\.If\(`, `Assert\.Skip\(` |
  | frontend | `apps/frontend/src/**/*.{ts,tsx}` | `\b(it\|test\|describe)\.(skip\|todo\|only\|skipIf\|runIf)\b`, `\bx(it\|describe)\(`, `\b(ctx\|context\|t)\.skip\(` |
  | frontend | `apps/frontend/vite.config.ts` | `exclude\s*:` dentro de `test` |
  | Python | `scripts/tests/**/*.py` | `unittest\.skip`, `skipTest\(`, `xfail`, `expectedFailure` (acrescentado no apply: a falha esperada também esconde o caso) |

- **`\bSkip\s*=`, e não `Skip`:** o `.Skip(n)` do LINQ é comum nos testes e não é ignorado.
- **Os testes de `scripts/` montam os exemplos por concatenação** (`"Sk" + "ip = ..."`), para o próprio
  `test_medicao.py` não aparecer no levantamento.
  - O `ignorados.sh` não procura em `scripts/medicao/`, que não é teste.
- **`.runIf` e o `.skip()` de contexto** (ajuste do dono na revisão): `it.runIf(cond)` não roda o caso quando a
  condição é falsa, e `ctx.skip()` ignora o caso de dentro dele. Os nomes de contexto procurados são os usuais
  (`ctx`, `context`, `t`); um nome diferente não é pego.
- **É indício, não prova.** O `README.md` diz que a prova de "zero ignorados" é a contagem de ignorados do `.trx`, do
  JUnit ou do `unittest` da rodada (a linha `contagem:` do estado e o veredito), que pega qualquer forma de ignorar.
- **Saída:** `família<TAB>arquivo:linha<TAB>texto`. Sai com 1 quando há linha e com 0 quando não há.
- **Na `main` de hoje,** as duas linhas do Context. A F4b as tira.

### D8. Testes e guardas (convenção 15)

- **`scripts/tests/test_medicao.py`**, pelo `unittest`, sem contêiner, sem build e sem rede.
  - Cada teste define `XDG_CACHE_HOME` num diretório temporário. Assim nunca disputa o lock real, inclusive quando a
    própria suíte `scripts` roda pelo `suite.sh`.

| Teste | Cenário da spec |
|---|---|
| `test_sem_caminho_pessoal` | nenhum `/Users/`, `/home/` nem `$HOME` literal em `scripts/medicao/` |
| `test_lock_ocupado_sai_75` | o lock tomado pelo teste (`fcntl.lockf`), e o `suite.sh scripts` sai com 75 |
| `test_passo_desconhecido` | o `suite.sh xyz` sai com erro, sem criar o lock nem a saída |
| `test_contagem_*` | `.trx`, JUnit e `unittest` de exemplo, com um ignorado cada; arquivo ausente é total 0 |
| `test_veredito_*` | os três vereditos, o `n/d`, `VAZIA` (total 0 e todos ignorados), ignorado no rótulo e `--ignorado-reprova` |
| `test_suite_veredito_cli` | o subcomando `suite.sh veredito`, com e sem `--ignorado-reprova` |
| `test_guarda_trecho_nao_confere`, `test_guarda_restaura_*` | o executor falso; sucesso, falha da suíte e interrupção (`KeyboardInterrupt` no executor) |
| `test_guarda_outro_caso_nao_conta`, `test_guarda_caso_ausente`, `test_guarda_vazia` | o executor falso: reprova outro caso; caso nomeado fora do resultado; rodada com 0 casos |
| `test_serie_vazia_para` | a função de rodada comparável com contagem 0 |
| `test_compare_guid`, `test_compare_sumiu` | `.trx` de exemplo |
| `test_ignorados_*` | um repositório git temporário com um `Skip` de exemplo em cada família, e um sem nenhum |
| `test_serie_para_no_binario`, `test_serie_segue_em_docs`, `test_serie_comparavel` | as funções do `serie.py` |
| seletor (`test_selecionar_testes.py`, G1) | a linha `scripts/medicao/suite.sh` → `—` na `selecao-esperada.md` |

- **Guardas:** no próprio worktree da change, pelo `guarda.py` (aplica, roda, restaura com sha256). Cada defeito, sozinho,
  tem de reprovar o teste nomeado:

| Guarda | Defeito | Reprova |
|---|---|---|
| g1 | `compare-trx` e `nomes-trx` sem a troca do GUID | `test_compare_guid` |
| g2 | o veredito aprova com exit ≠ 0 e CPU < 100 | `test_veredito_inconclusiva` |
| g3 | o veredito dá `REPROVADA (válida)` com `n/d` | `test_veredito_sem_cpu` |
| g4 | o `guarda.py` restaura só no caminho de sucesso (fora do `finally`) | `test_guarda_restaura_interrompido` |
| g5 | o `guarda.py` sem a conferência dos trechos | `test_guarda_trecho_nao_confere` |
| g6 | o `ignorados.sh` sem o padrão `\bSkip\s*=` | `test_ignorados_dotnet` (o `Skip` de exemplo, a prova pedida na #383) |
| g7 | o `serie.py` sem a parada por mudança no binário | `test_serie_para_no_binario` |
| g8 | o seletor sem a linha 8 (`scripts/**` cai em "roda tudo") | G1, linha `scripts/medicao/suite.sh` |
| g9 | o veredito aprova com total 0 (sem a regra `VAZIA`) | `test_veredito_vazia` |
| g10 | o `guarda.py` aceita reprovação de qualquer caso como "pegou" | `test_guarda_outro_caso_nao_conta` |
| g11 | o veredito ignora o `--ignorado-reprova` | `test_veredito_ignorado_reprova` |
| g13 | o ignorado sai com o código da reprovação (6) | `test_saida_ignorado_separada_da_reprovacao` |

- **Desvio do texto da #383**, que pedia "o `guarda.py` sem a conferência do sha256 na restauração". Sozinho, esse
  defeito não se vê: se a restauração copia certo, o sha256 confere de qualquer jeito, e nenhum teste o distingue.
  - Os defeitos que a conferência pega são os do g4 (restauração que não acontece) e do g5 (defeito aplicado na
    faixa errada). Os dois ficam.
  - A conferência do sha256 continua no código, como defesa em profundidade.
- **Quem aplica g1 a g13 é o próprio `guarda.py`**, sobre a cópia, com uma tabela JSON da change em `rascunhos/` (fora
  do git). O executor roda o `unittest` filtrado, e não um roteiro avulso desta change.
  - É também a primeira prova de uso real do `guarda.py` fora de uma suíte .NET. Para isso, a tabela aceita
    `"executor": "unittest"`. Nesse executor, a validade da rodada não depende de CPU, porque o teste é determinístico.

### D9. A rodada de equivalência

- **Objetivo:** mostrar que o `suite.sh` do repositório mede o que o `suite-leves.sh` media.
- **Como:**
  - no worktree desta change, onde nada de app mudou, a mesma árvore da `main`;
  - `build-inbox` e `inbox` pelo `suite-leves.sh` do cache, depois os mesmos dois passos pelo `suite.sh` do
    repositório, pelo lock, um depois do outro, com a VM vazia na largada.
- **Confere:**
  - os mesmos campos no `inbox-estado.txt` (o `suite.sh` só acrescenta a linha de contagem);
  - o mesmo total de casos;
  - os mesmos contêineres por imagem (1 `postgres:18`, pela F3);
  - nenhum caso sem par no `compare-trx`.
- **Duração e CPU são registradas, mas não comparadas.** Não é série.
- **Também uma rodada de cada passo novo:** `connectors`, as três `libs-*`, `frontend` e `scripts`. É para provar que
  o mapa e a `contagem.py` funcionam com saída real. Não há o que comparar com o cache, que não tinha esses passos.

## Árvore do que muda

```
scripts/
├── medicao/                      (novo)
│   ├── README.md                 o que é cada roteiro; o que ficou no cache e por quê
│   ├── suite.sh                  um passo de uma das 12 suítes; subcomando veredito
│   ├── rodada.sh                 VM antes/depois; espera o lock; não larga com contêiner de outro dono
│   ├── serie.py                  série alternada c/b, critério por argumento, parada pela main
│   ├── guarda.py                 convenção 15 com tabela JSON
│   ├── contagem.py               total/aprovados/reprovados/ignorados de .trx, JUnit e unittest
│   ├── compare-trx.py            nomes por multiconjunto, GUID normalizado
│   ├── nomes-trx.py              nomes.txt de uma rodada
│   ├── tabela.py                 tabela por suíte e rodada
│   └── ignorados.sh              levantamento da #381
├── tests/
│   ├── test_medicao.py           (novo)
│   ├── selecao-esperada.md       + linha scripts/medicao/suite.sh
│   └── test_selecionar_testes.py (sem mudança de código: a linha nova entra pelo G1)
docs/development.md               + seção "Medição de suítes"
02-HISTORICO_E_STATUS.md          entrada da change, guardas e equivalência
CHANGELOG.md                      entrada
openspec/changes/roteiros-de-medicao/  proposal, design, specs/test-measurement-scripts, tasks
```

Nada em `apps/`, `libs/` nem `tests/`.

## Risks / Trade-offs

- **[O `suite.sh` diverge do `suite-leves.sh` num detalhe que muda a medida]** → a rodada de equivalência (D9) e o
  `compare-trx`. Uma divergência de campo ou de contêiner é corrigida antes do fechamento.
- **[Roteiro do cache rodando ao mesmo tempo]** → o mesmo arquivo de lock (D2), com cenário de teste.
- **[O `ignorados.sh` acha falso positivo, ou deixa passar uma forma nova de ignorar]** → os padrões são os da #381, e
  o teste tem um exemplo por família.
  - Uma forma nova (por exemplo, um atributo próprio que não use `Skip =`) não é pega. O `README` diz isso, e o
    levantamento da F4d (#389) é feito pelo roteiro **e** pela contagem de ignorados no estado de cada suíte (D3), que
    pega qualquer forma.
- **[JSON literal na tabela do guarda é mais verboso que o `lambda`]** → é o preço de não executar código da tabela e
  de o defeito aparecer inteiro no diff.
- **[Fora do Mac, sem medida de CPU]** → reprovação inconclusiva por construção (D4). A máquina das séries continua
  sendo o Mac. O `docs/development.md` diz isso.

## Migration Plan

- As changes seguintes (#384 a #389) usam `scripts/medicao/`. O `tasks.md` delas aponta para cá, e não para o cache.
- O cache fica como está. Os registros antigos do `02` continuam apontando para ele, porque descrevem o que rodou.
- **Rollback:** reverter o PR. Nenhuma suíte depende dos roteiros.

## Open Questions

Nenhuma. Na revisão (15/12/2026), o dono aprovou os dois desvios do texto da #383 (o `serie.py`, D1; os guardas g4 e g5
no lugar do "sem a conferência do sha256", D8) e pediu três ajustes, que estão na spec e aqui:
- `VAZIA` para suíte sem caso executado (D4, D5, D6; guarda g9);
- os casos nomeados no guarda, decididos como **todos** (D5; guarda g10);
- ignorados no veredito, a opção `--ignorado-reprova` para a F4d (D4; guarda g11), e o `runIf` e o `.skip()` de
  contexto no levantamento, que é indício e não prova (D7).

## O que o apply mudou

**Apply em 15/12/2026**, sobre `9c626cb`. Saídas em `~/.cache/buteco-agents/roteiros-de-medicao/`.

### Achados que mudaram o código durante o apply

- **O ignorado do xUnit não está no `notExecuted`.** Na rodada real do `connectors` (4.3), o `.trx` trouxe
  `total="340" executed="339" notExecuted="0"`, e a primeira versão da `contagem.py` contou 0 ignorados. Assim o
  `ManualGoogleDriveTests` passaria sem aparecer no veredito. A contagem passou a ser o maior entre `notExecuted` e
  `total − executed`. Ficaram o teste `test_contagem_trx_ignorado_do_xunit`, com os Counters no formato real, e o guarda
  g12. Refeita a rodada, ela dá `ignorados 1` e `APROVADA (1 ignorado)`.
- **`serie.py` sem permissão de execução.** Ele foi criado depois do `chmod`, e a série de fumaça saiu com 126.
  Entrou o teste `test_roteiros_executaveis`, provado à mão: com `chmod -x serie.py`, ele reprova nomeando o
  roteiro, e passa de novo depois de restaurado. O `guarda.py` só aplica defeito de texto.
- **`expectedFailure` no levantamento de `scripts/tests`** (D7): a falha esperada também esconde o caso.

### Guardas (convenção 15), pelo próprio `guarda.py`, executor `unittest`

Tabela em `rascunhos/guardas.json`, com um defeito por vez. Em todos: 3/3 rodadas com o defeito reprovando o caso
nomeado, 3/3 revertidas verdes, nenhum caso ausente, sha256 conferido na restauração, diff contra o HEAD igual ao de
antes e `git status` idêntico depois de cada um. O filtro `-k` roda só o caso nomeado, e por isso nenhuma outra
reprovação foi registrada.

| Guarda | Defeito (arquivo:linha) | Caso que reprovou | sha256 (12) |
|---|---|---|---|
| g1 | `compare-trx.py:14`, sem a troca do GUID | `test_compare_guid` | `f166592eaf13` |
| g2 | `contagem.py`, `INCONCLUSIVA` → `APROVADA` | `test_veredito_inconclusiva` | `2e45639a2e3b` |
| g3 | `contagem.py`, `n/d` (e sem amostra) contam como 100 | `test_veredito_sem_cpu` | `2e45639a2e3b` |
| g4 | `guarda.py`, restauração fora do `finally` (`except BaseException: raise`) | `test_guarda_restaura_interrompido` | `1103fd18851a` |
| g5 | `guarda.py`, sem a conferência dos trechos | `test_guarda_trecho_nao_confere` | `1103fd18851a` |
| g6 | `ignorados.sh:12`, sem `\bSkip\s*=` | `test_ignorados_dotnet` | `3e4d0f5dbce5` |
| g7 | `serie.py:39`, a parada pelo binário devolve vazio | `test_serie_para_no_binario` | `389d45b8ff82` |
| g8 | `selecionar-testes.py:269-270`, sem a linha 8 | `test_cada_linha_da_tabela` (G1) | `6949e8ecee18` |
| g9 | `contagem.py`, sem a regra `VAZIA` | `test_veredito_vazia` | `2e45639a2e3b` |
| g10 | `guarda.py`, "pegou" = exit ≠ 0, com qualquer caso | `test_guarda_outro_caso_nao_conta` | `1103fd18851a` |
| g11 | `contagem.py`, sem o `--ignorado-reprova` | `test_veredito_ignorado_reprova` | `2e45639a2e3b` |
| g12 | `contagem.py`, ignorado só pelo `notExecuted` | `test_contagem_trx_ignorado_do_xunit` | `2e45639a2e3b` |
| g13 | `contagem.py:186`, o ignorado sai com 6 | `test_saida_ignorado_separada_da_reprovacao` | `2e45639a2e3b` |

O sha256 é o do arquivo inteiro antes do defeito. Ele se repete entre guardas do mesmo arquivo, porque todos partem da
mesma versão. Os g1 a g11 rodaram duas vezes: antes e depois da correção do g12, que mudou a `contagem.py` e o
`test_medicao.py`. A tabela registra a segunda vez.

Depois da revisão do apply, os códigos de saída foram separados por veredito (D4), e a `contagem.py` mudou de novo:
g2, g3, g9, g11 e g12 foram refeitos com as linhas novas, e o g13 entrou, todos PROVADO, com `git status` idêntico.
A tabela registra essa rodada (saídas em `~/.cache/buteco-agents/roteiros-de-medicao/guardas-codigos/`).

### Equivalência (D9), `apps/inbox` no worktree desta change, VM vazia em todas as largadas

| Rodada | Roteiro | Resultado | Contêineres | CPU mín. | Duração |
|---|---|---|---|---|---|
| cache | `suite-leves.sh` | 371/371, `APROVADA` | 1 `postgres:18` | 100 | 46,1 s |
| repo | `suite.sh` | 370/371, `REPROVADA (válida)`, saída 6 | 1 `postgres:18` | 100 | 37,1 s |
| repo-2 | `suite.sh` | 371/371, `APROVADA`, saída 0 | 1 `postgres:18` | 100 | 37,1 s |

- **A reprovação da `repo`** é o `IssuerKeysRefreshServiceTests.RetriesEveryTenSecondsUntilObtained_…` ("esperava 2
  chamadas, houve 1"), a intermitente de tempo da **#371**, com load 7,2. Esta change não muda código de app. O
  roteiro a registrou como devia: `REPROVADA (válida)` e saída 6.
- **O `rc=0` do runner.log** dessas duas rodadas é um erro do roteiro avulso da equivalência, e não do `suite.sh`: o
  `$(date)` dentro do `echo` zera o `$?` antes. O código real foi conferido pelo subcomando (`veredito 1 …` → saída 6) e
  na `repo-2`.
- **Campos:** iguais nos dois estados, conferidos linha a linha sem os números. A única diferença é a linha
  `contagem:` a mais no `suite.sh`.
- **`compare-trx` cache × repo-2:** 371 de cada lado e 0 sem par. Na cache × repo, o único sem par é o caso da #371.

### Passos novos, pelo `rodada.sh` (4.3)

| Passo | Resumo da ferramenta | Linha `contagem:` | Veredito | CPU mín. |
|---|---|---|---|---|
| `connectors` (refeita, connectors-2) | 339 aprovados, 1 ignorado, 340 | total 340, 339, 0, ignorados 1 | `APROVADA (1 ignorado)` | 100 |
| `libs-provider-catalog` | 6/6 | 6, 6, 0, 0 | `APROVADA` | 100 |
| `libs-outbound-destinations` | 126/126 | 126, 126, 0, 0 | `APROVADA` | 100 |
| `libs-http-tool-contract` | 136/136 | 136, 136, 0, 0 | `APROVADA` | 100 |
| `frontend` (231,7 s) | `Tests 3500 passed (3500)` | 3500, 3500, 0, 0 | `APROVADA` | 58 |
| `scripts` (antes do g12) | `Ran 53 tests`, `OK` | 53, 53, 0, 0 | `APROVADA` | 100 |

- **`--ignorado-reprova` sobre a rodada real do `connectors`:** `REPROVADA (válida; 1 ignorado)`, saída 6. Com os códigos separados (D4), a mesma rodada sai com 7: conferido pelo subcomando `veredito` sobre o
  `.trx` guardado.
- **Série de fumaça (4.4):** `serie.py --so-baseline --suites scripts --minimo 1 --max 1`, sobre um worktree temporário
  destacado em `265b468`, porque o desta branch tinha o apply sem commit.
  - O critério foi para o `serie.log` antes da rodada.
  - A conferência da `main` registrou `main = 265b468`.
  - Resultado: b1 com 18 executados e CPU 100, comparável, `FIM` com saída 0.
- **Levantamento (2.4), nesta branch:** exatamente as duas linhas da #381, `IdentityTokenPruneQueryPlanTests.cs:20` e
  `ManualGoogleDriveTests.cs:23`, com saída 1.
- **Seletor (6.1):** o plano do diff da branch, com 19 caminhos, tem só `check-docs` e `scripts-testes`. Os dois
  passam: 55 testes de `scripts/` OK.
- **Caminho pessoal (6.2):** nenhum `/Users/`, `/home/` nem o nome do diretório pessoal em `scripts/medicao/`, nem no
  `git grep` nem na árvore.

## Correção depois do archive: a reprovação vence o ignorado (revisão do PR #390, 16/12/2026)

O texto acima registra a regra como foi arquivada, e fica como está. Na revisão do PR, o dono apontou que, com
`--ignorado-reprova`, um passo com caso ignorado **e** caso reprovado saía com 7: a reprovação ficava escondida atrás
do ignorado. A regra passou a ser a mesma dentro do passo e entre passos, a reprovação vence:

1. nenhum caso executado → `VAZIA` (9);
2. exit ≠ 0 com CPU 100 em toda amostra → `REPROVADA (válida)` (6);
3. exit ≠ 0 sem CPU 100 → `INCONCLUSIVA` (8);
4. exit 0, `--ignorado-reprova` e ignorado > 0 → `REPROVADA (válida)` (7);
5. exit 0 → `APROVADA` (0).

- O rótulo continua mostrando os ignorados: `REPROVADA (válida; 1 ignorado)`, `INCONCLUSIVA (1 ignorado)`.
- O código 7 sai da `contagem.saida` pelo exit: a única `REPROVADA` com exit 0 é a do ignorado.
- **Teste:** `test_reprovacao_vence_ignorado` (CPU 100 → 6; CPU 70 e `n/d` → 8), mais dois casos na
  `test_suite_codigo_por_veredito_cli`. A suíte de `scripts/` vai a 60 testes.
- **Guarda g14:** o ignorado avaliado antes da reprovação, como no texto arquivado. Faz o
  `test_reprovacao_vence_ignorado` reprovar.
- **Guardas refeitos pelo `guarda.py`** sobre o `contagem.py` novo (sha256 `86ea44093888`): g2, g3 (trecho novo,
  com o `exit_code != 0`), g9, g11, g12, g13 e g14, todos 3/3 com o defeito e 3/3 revertidos, `git status` idêntico.
  Saídas em `~/.cache/buteco-agents/roteiros-de-medicao/guardas-reprovacao-vence/`.
- A spec viva `test-measurement-scripts` ganhou o cenário "Ignorado e reprovado no mesmo passo". O delta arquivado fica
  como foi.

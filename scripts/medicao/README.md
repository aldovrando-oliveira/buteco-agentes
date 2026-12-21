# Roteiros de medição de suítes

São os roteiros com que uma change mede suítes, prova guardas pela convenção 15 e compara rodadas. Foram versionados na
change `roteiros-de-medicao` (#383, F4-0 da #357). Vieram dos roteiros das F1 a F3 da #352, que ficaram em
`~/.cache/buteco-agents/bin/`.

Nenhum deles tem caminho fixo. Worktree, saída e suítes vêm de argumento. O lock e a saída padrão ficam em
`${XDG_CACHE_HOME:-$HOME/.cache}/buteco-agents/`. O lock é o mesmo arquivo dos roteiros antigos, então um roteiro do
cache e um daqui não rodam ao mesmo tempo.

Pré-requisitos, onde rodar no Mac e o que muda fora dele: `docs/development.md`, seção "Medição de suítes".

## Os roteiros

| Roteiro | O que faz |
|---|---|
| `suite.sh [--ignorado-reprova] <wt> <saida> <passo>...` | Um passo de uma das 12 suítes: `build-<s>`, `<s>` ou `filt-<s>` (`FILTRO`). Toma o lock (sai com 75 se ocupado), espera CPU 100 e load < 8, amostra a CPU, grava `podman events` e escreve `<passo>-estado.txt`, com a linha `contagem:` e o veredito. A suíte roda com o limite dela (`limites-suite.txt`) |
| `suite.sh veredito <exit> <cpu> <tipo> <resultado> [--ignorado-reprova]` | Só o veredito, a partir de arquivos já gravados |
| `rodada.sh [--ignorado-reprova] <wt> <saida> <passo>...` | Os passos pelo `suite.sh`, com `podman ps -a` e `free -m` da VM antes e depois. Não larga com contêiner de outro dono (sai com 3), nem quando a conferência não responde ou falha (11). Espera o lock em vez de desistir. Com 11 ou 12, não segue para o passo seguinte |
| `serie.py --baseline … --base … --suites … --saida … --cpu-min … --minimo …` | Série alternada `(c1 b1) (b2 c2) (c3 b3)`, ou só a baseline (`--so-baseline`). O critério vai para o log antes da primeira rodada. Para quando a `main` muda no binário (4), numa reprovação válida ou numa rodada `VAZIA` (5), e com a VM que não respondeu (11) ou a suíte que estourou o limite (12) |
| `guarda.py <tabela.json> <id> <wt> <saida> [--discriminacao]` | Convenção 15, com a tabela de defeitos em JSON (o formato está no cabeçalho do roteiro). Restaura no `finally`, com sha256 e `os.utime`. Executores: `rodada` (o `rodada.sh`, ou `MEDICAO_RODADA`) e `unittest`. Para, sem veredito, com o código da rodada que não largou (3) ou parou (11, 12) |
| `vm.py chamar\|encerrar\|suite …` | O prazo de toda chamada à VM e o limite da suíte (seção abaixo). Os outros roteiros o chamam; não é para uso direto |
| `limites-suite.txt` | O limite de cada suíte, com a origem do número. Não é roteiro: o `suite.sh` lê as duas primeiras colunas |
| `contagem.py contar\|resultados\|veredito …` | Contagem e resultados por caso de `.trx`, JUnit e `unittest`; a regra do veredito |
| `compare-trx.py <baseline> <fechamento>` | Comparação por nome, como multiconjunto, com o GUID trocado por `<guid>`. Lê dois `.trx` ou dois JUnit do Vitest (o formato sai da raiz do XML, e formatos misturados saem com 2). No JUnit, o nome é `<arquivo> > <caso>` e o resultado vem no vocabulário do `.trx` (Passed, Failed, NotExecuted) |
| `nomes-trx.py <dir>` | O `nomes.txt` de uma rodada (suíte, resultado e nome), com o GUID normalizado |
| `tabela.py <dir>` | Tabela markdown por rodada e suíte |
| `ignorados.sh [<raiz>]` | Levantamento de ignorados da #381. Sai com 1 quando acha |

Passos (`<s>`): `api`, `workers`, `inbox`, `connectors`, `libs-provider-catalog`, `libs-outbound-destinations`,
`libs-http-tool-contract`, `rt-crossapp`, `rt-inbox`, `rt-connectors`, `frontend` e `scripts`. O `build-` e o `filt-` só
valem nas dez .NET.

### O passo `frontend` e o relatório dos lentos

Change `frontend-casos-lentos` (#399, #226).

- **O reporter:** quando o worktree tem `apps/frontend/src/test/slowestCasesReporter.ts`, o passo roda o Vitest com ele,
  ao lado do `default` e do `junit`. O reporter lista os 10 casos mais lentos e avisa, numa linha `AVISO`, todo caso
  acima de 1/5 do `testTimeout`. O aviso não muda o veredito.
- **A saída:** o bloco (as linhas `[lentos]` do `frontend.log`) vai para `frontend-lentos.txt`. O estado ganha a linha
  `lentos: maior <s> (<arquivo> › <caso>); <n> acima de 1/5 do testTimeout (<limite>)`.
- **Num worktree sem o reporter** (uma baseline anterior a ele), a suíte roda com os reporters de antes, e a linha diz
  `lentos: sem o reporter neste worktree`.
- **`MEDICAO_FRONTEND_ARGS`** acrescenta argumentos ao Vitest, só para medida (por exemplo `--maxWorkers=6`). O valor
  vai para o estado.

## O veredito

Em ordem:

1. **Nenhum caso executado** (aprovados + reprovados = 0) → `VAZIA`. Vale com qualquer exit e qualquer CPU, e nunca
   conta como aprovada. Isso inclui resultado ausente e o caso em que todo caso foi ignorado.
2. **Exit ≠ 0 com CPU 100 em toda amostra** → `REPROVADA (válida)`.
3. **Exit ≠ 0 sem CPU 100 do início ao fim** → `INCONCLUSIVA`. Inclui a CPU `n/d`, fora do Mac.
4. **Exit 0 com `--ignorado-reprova` e ignorado > 0** → `REPROVADA (válida)`. É a opção da F4d (#389).
5. **Exit 0** → `APROVADA`.

A reprovação vence o ignorado dentro do passo, como entre passos: um passo com caso ignorado e caso reprovado é
decidido pela reprovação, e o rótulo continua mostrando os ignorados, por exemplo `REPROVADA (válida; 1 ignorado)`.

Com ignorado, o rótulo leva a contagem: `APROVADA (1 ignorado)`.

## Códigos de saída

Cada veredito tem o seu código. O `suite.sh` e o `rodada.sh` saem com o mais grave dos passos (`contagem.py pior`).

| Código | Significado | Quem sai com ele |
|---|---|---|
| 0 | todo passo `APROVADA` (e todo build com exit 0) | `suite.sh`, `rodada.sh`, `contagem.py veredito` |
| 6 | `REPROVADA (válida)`: caso reprovado com CPU 100 do início ao fim | idem |
| 7 | reprovada pelo `--ignorado-reprova`: ignorado > 0. O rótulo é `REPROVADA (válida; N ignorados)` | idem |
| 8 | `INCONCLUSIVA` | idem |
| 9 | `VAZIA`: nenhum caso executado | idem |
| 10 | build que falhou | `suite.sh`, `rodada.sh` |
| 11 | VM não respondeu: uma chamada à VM estourou o prazo (`prazo`) ou saiu com erro (`erro`) | `suite.sh`, `rodada.sh`, `serie.py`, `guarda.py` |
| 12 | `LIMITE ESTOURADO`: a suíte foi morta pelo limite dela | `suite.sh`, `rodada.sh`, `serie.py`, `guarda.py` |
| 2 | argumento inválido ou passo desconhecido; no `guarda.py`, tabela inválida ou trecho que não confere | todos |
| 3 | VM com contêiner de outro dono | `rodada.sh`, e a série e o guarda que o chamam |
| 75 | lock ocupado (o `rodada.sh` espera) | `suite.sh` |

- **Precedência** entre passos: 6, 7, 12, 9, 10, 11, 8. Um código fora da tabela vem antes de todos.
- **No mesmo passo**, a mesma ordem: com uma chamada à VM em 11, 6, 7, 9, 10 e 12 prevalecem, e só 0 e 8 viram 11. O
  passo com 11 ou 12 **nunca sai `APROVADA`**.
- O 7 é só para o passo em que o ignorado é o único motivo. Com caso reprovado também, sai com 6 (CPU 100) ou 8
  (sem ela), com ou sem `--ignorado-reprova`.
- O `guarda.py` sai com 0 (provado), 1 (não provado, inclusive com caso nomeado ausente), 2, ou, sem veredito, com o
  código da rodada: 3, 11 ou 12. O `serie.py` sai com 0, 3, 4 (a `main` mudou no binário ou o worktree não confere), 5
  (rodada `VAZIA` ou reprovação com CPU 100), 11 ou 12. O `ignorados.sh` sai com 0, 1 (achou) ou 2.

O roteiro não decide o que uma inconclusiva significa. Quem decide é a regra da change que o usa. Na F4d, por exemplo,
toda reprovação conta.

## Prazo da VM e limite da suíte

Change `tempo-limite-chamadas-vm` (#393). Toda chamada à VM do Podman passa pelo `vm.py`, sem o `timeout` do coreutils,
que o macOS não tem:

- **O prazo de cada chamada** é `MEDICAO_PRAZO_VM`, 30 s por padrão: o `podman machine ssh` (acerto do relógio, `date` e
  `free -m`), o `podman ps` e o `podman ps -a`. A chamada roda num grupo de processos próprio. Ao estourar, o grupo
  inteiro é encerrado (o `ssh` é filho do `podman machine ssh`), e nada fica órfão.
- **O `podman events`** recebe `kill`, e `kill -9` se não terminar em `MEDICAO_PRAZO_EVENTS` segundos (10 por padrão).
  **`MEDICAO_PRAZO_EVENTS` é para uso de teste.** O `kill -9` também é 11: a contagem de contêineres pode estar incompleta.
  Antes do `kill`, o `suite.sh` espera `MEDICAO_ESPERA_EVENTS` segundos (3 por padrão) para os últimos eventos chegarem.
  **`MEDICAO_ESPERA_EVENTS` também é para uso de teste**, assim como um `AMOSTRA` curto: o `sleep` do amostrador, morto
  no fim do passo, segura o stdout do roteiro até acabar.
- **O `podman machine inspect`** do `suite.sh` fica sem prazo: só lê a configuração local da máquina.
- **O 11** sai do prazo estourado e da saída com erro. O rótulo diz a causa: `VM NÃO RESPONDEU (prazo, <chamada>)` ou
  `(erro, <chamada>)`. A linha do `vm.py` vai para o estado e para o `runner.log`. Um `podman ps -a` que falha nunca é
  lido como VM vazia.
- **O limite da suíte** está em `limites-suite.txt`: 5 vezes o máximo medido nas saídas guardadas da trilha, arredondado
  para cima em minutos, com piso de 10 min, com a origem de cada número. Vale para o `dotnet test`, o `npm test` e o
  `unittest` (não para o build); o `filt-` usa o da suíte inteira. Uma suíte sem linha no arquivo é recusada (2).
  Estourado, o grupo da suíte recebe `TERM`, e `KILL` 30 s depois, e o passo sai com 12, com o veredito
  `LIMITE ESTOURADO (<n> s; CPU mín. <a>, mediana <b>)`. **`MEDICAO_LIMITE_SUITE` sobrescreve todos os limites, só para
  teste.** Mudar um número do arquivo exige medida nova (regra 5 da F4d, no `02-HISTORICO_E_STATUS.md`).

## O levantamento de ignorados é indício, não prova

O `ignorados.sh` procura padrões de texto nos arquivos versionados:

- **.NET:** `Skip =`, `SkippableFact`, `SkippableTheory`, `Skip.If(` e `Assert.Skip(`. O `.Skip(n)` do LINQ não conta.
- **frontend:** `.skip`, `.todo`, `.only`, `.skipIf` e `.runIf`, o `.skip()` de contexto (`ctx`, `context`, `t`),
  `xit`, `xdescribe` e o `exclude:` do `vite.config.ts`.
- **`scripts/tests`:** `unittest.skip`, `skipTest(`, `xfail` e `expectedFailure`.

Uma forma que não está nessa lista não é achada: um atributo próprio, ou um contexto com outro nome. **A prova de que
uma suíte não tem ignorado é a contagem de ignorados do `.trx`, do JUnit ou do `unittest` da rodada**: a linha
`contagem:` do estado e o veredito. O `--ignorado-reprova` transforma essa contagem em reprovação.

## O que ficou no cache, e por quê

- **Os avulsos de uma issue só:** `baseline-34x`, `lock-34x`, `asserts-34x`, `alterna-*`, `suite-1xx/2xx` e
  `guardas-3xx`. Cada um tinha a sua série e os seus caminhos, e o que eles faziam de geral está nestes roteiros.
- **Os `35x-trx.py`:** a janela por coleção é análise da própria fatia, e não medição.
- **O `leves-tempo.py`:** análise da Etapa 1 da #352.
- **Os `35x-rodada`, `-serie`, `-guarda`, `-tabela`, o `suite-leves.sh` e o `355-fechamento.py`:** viraram estes
  roteiros. Os do cache continuam lá, porque os registros antigos do `02-HISTORICO_E_STATUS.md` apontam para eles.

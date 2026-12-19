## Context

Os roteiros de `scripts/medicao/` (change `roteiros-de-medicao`, #383) chamam a VM do Podman sem tempo limite. No apply
da F4a1 (#385, 16 e 17/12/2026), o retrato da VM depois do `revertido-r1` do g9 travou na negociação do ssh
(`kex_protocol_error: type 30 seq 1`). A rodada ficou parada até o processo do ssh ser encerrado à mão, e o lock das
suítes ficou preso o tempo todo.

A change roda na branch `test/393-tempo-limite-chamadas-vm`, no worktree `.claude/worktrees/tempo-limite-chamadas-vm`,
a partir da `main` em `0eabc14` (merge do PR #395). As medidas e os scripts que as tiraram estão em `rascunhos/`
(fora do git): `medir.py`, `encerra.py` e `suites.py` sobre as saídas guardadas em `~/.cache/buteco-agents/`, e
`medir-vm.zsh` ao vivo.

**Baseline** (`scripts/medicao/rodada.sh --ignorado-reprova <worktree> <saida>/baseline build-inbox inbox scripts`, na
`main` `0eabc14`, saída em `~/.cache/buteco-agents/tempo-limite-chamadas-vm/baseline/`, 18/12/2026): código 0.

| Passo | Contagem | Duração | Contêineres | CPU mín. / mediana | Veredito |
|---|---|---|---|---|---|
| `build-inbox` | — | 12 s | — | — | exit 0 |
| `inbox` | 372/372, 0 ignorados | 37,4 s | 1 `postgres:18` | 100 / 100 | `APROVADA` |
| `scripts` | 60/60, 0 ignorados | 11,4 s | 0 | 100 / 100 | `APROVADA` |

### Levantamento: toda chamada à VM em `scripts/medicao/`

Procurado `podman` e `ssh` em todo `scripts/medicao/` na `main` `0eabc14`. A tabela da issue confere linha a linha.

| # | Chamada | Onde | Caminho até a VM | Nesta change |
|---|---|---|---|---|
| 1 | `podman ps -a` (retrato antes e depois) | `rodada.sh:21` | socket da API da VM | prazo 30 s |
| 2 | `podman machine ssh free -m` (retrato) | `rodada.sh:22` | ssh | prazo 30 s |
| 3 | `podman ps -a` (contêiner de outro dono) | `rodada.sh:36` | socket da API da VM | prazo 30 s; falha não é VM vazia |
| 4 | `podman machine ssh "sudo date -u -s @…"` (acerto do relógio) | `suite.sh:104` | ssh | prazo 30 s; a falha deixa de ser descartada |
| 5 | `podman machine ssh date -u +%T` | `suite.sh:109` | ssh | prazo 30 s |
| 6 | `podman ps --format '{{.Names}}'` | `suite.sh:109` | socket da API da VM | prazo 30 s |
| 7 | `podman events` em segundo plano, e o `kill`/`wait` que o encerra | `suite.sh:117` e `suite.sh:142` | socket da API da VM | `kill`, 10 s, `kill -9` |
| 8 | `podman machine inspect --format '{{.ConnectionInfo.PodmanSocket.Path}}'` | `suite.sh:70` | **nenhum**: lê o JSON da máquina em `~/.config/containers/podman/machine/applehv/` e o estado do hipervisor local | **sem prazo** (motivo abaixo) |

**Sem chamada à VM:** `guarda.py`, `serie.py` e `tabela.py` só leem texto com "podman" nas saídas
(`serie.py:79-91`, `tabela.py:42-45`); `contagem.py`, `compare-trx.py`, `nomes-trx.py` e `ignorados.sh` não citam
`podman` nem `ssh`. O `serie.py` e o `guarda.py` chegam à VM só pelo `rodada.sh`.

**Por que o `inspect` fica sem prazo:** com `--log-level=debug`, ele só abre os arquivos de configuração da máquina e o
caminho do socket, sem ssh e sem conexão ao socket da API. Levou 0,04 s nas 5 vezes. A trava do g9 foi na negociação
do ssh, que ele não faz. Se ele falhar, o `DOCKER_HOST` fica vazio como hoje, e a primeira chamada à VM seguinte é que
sai com 11.

**Fora do prazo da VM:** o `dotnet test`, o `vitest` e o build. A duração legítima de uma suíte vai de segundos a
45 min com a CPU baixa, e um prazo de 30 s não cabe. A suíte (não o build) ganha o limite largo da D9.

### Medida das chamadas

**Nas saídas guardadas da trilha** (`rascunhos/medir.py`, `encerra.py`; resolução de 1 s, a dos arquivos):

| Medida | De onde sai | n | Mediana | Máximo |
|---|---|---|---|---|
| Retrato depois: `podman ps -a` + `ssh free -m` | cabeçalho do `<s>-vm-depois.txt` até a linha `<s> fim:` do `runner.log` | 317 | 1 s | **1 s** em 316 (301 com CPU 100, 15 abaixo); **54 574 s** no `api-logica-pura-fora-do-conteiner/guardas/g9/g9/revertido-r1` (a trava) |
| `ssh date` logo depois do acerto do relógio | `vm − mac` da linha `mac … vm …` do estado | 1296 | −1 s | 2 s (diferença de relógio inclusa, entre −2 e 2 s) |
| Encerramento do `podman events` (`kill` e `wait`) | última linha do `<s>-cpu.txt` (escrita logo depois do `wait`) menos a penúltima (a última amostra) menos o `sleep 3` | 1261 | 1 s | **9 s** brutos, com até 5 s da folga do amostrador; descontada a folga, até 4 s (4 casos, todos da 182D). Na era do `suite.sh` (desde 15/12), nenhum passa de `AMOSTRA` + 1 s |

O intervalo do cabeçalho do `vm-antes` até o `inicio` do estado (n = 329, mediana 1 s) não serve de medida: inclui a
espera por CPU e load, de 20 s em 20 s, e chega a 302 s.

**Ao vivo**, 5 vezes cada, VM ociosa e vazia, CPU 100, 18/12/2026 22:43 (`rascunhos/medir-vm.out`):

| Chamada | Tempos (s) |
|---|---|
| `podman ps -a` | 0,12 0,13 0,12 0,12 0,12 |
| `podman ps` | 0,12 0,12 0,12 0,12 0,12 |
| `podman machine ssh free -m` | 0,44 0,40 0,40 0,41 0,39 |
| `podman machine ssh date -u +%T` | 0,41 0,41 0,39 0,38 0,38 |
| `podman machine ssh "sudo date -u -s @…"` | 0,41 0,48 0,68 0,55 0,53 |
| `podman machine inspect` | 0,04 0,04 0,04 0,04 0,04 |
| `podman events`: do `kill` ao fim do `wait` | 0,00 0,00 0,00 0,00 0,00 |

Nenhuma passa de 3 s, e o prazo da issue não precisa de revisão.

## Goals / Non-Goals

**Goals:**

- Nenhuma chamada à VM em `scripts/medicao/` sem prazo, fora o `inspect`, com o motivo acima.
- Quem para a rodada pela VM diz que parou e por quê, com o código 11, e nunca é lido como `APROVADA`, como VM vazia
  ou como "não provado".
- O teste do executor que não responde nunca trava, nem com o prazo removido.
- Uma suíte que trava na F4d é morta pelo limite dela, com o código 12, e a rodada para com o registro (D9).
- O guarda sai com o código da tabela quando a VM tem contêiner de outro dono (D10).

**Non-Goals:**

- Limite no build. A suíte tem o limite largo da D9, não o prazo da VM.
- Reiniciar a VM ou tentar de novo. Com a VM parada, a rodada seguinte travaria de novo.
- Mudar qualquer app, ou o binário de qualquer suíte.

## Decisions

### Árvore dos arquivos tocados

```
scripts/
├── medicao/
│   ├── vm.py            novo: chamar | encerrar | suite, com --motivo <arquivo>
│   ├── limites-suite.txt   novo: o limite de cada suíte, com a origem do número (D9)
│   ├── suite.sh         linhas 104, 109 e 142 pelo vm.py; a suíte pelo vm.py suite; passo com 11 ou 12 para
│   ├── rodada.sh        linhas 21, 22 e 36 pelo vm.py; para com 11; comentário da precedência
│   ├── contagem.py      11 e 12 na tabela do docstring e na PRECEDENCIA
│   ├── serie.py         PARADA com 11 e 12
│   ├── guarda.py        PARADA com 3, 11 e 12, depois de restaurar
│   └── README.md        11 e 12 na tabela, a precedência, o vm.py, os limites e as variáveis
└── tests/
    └── test_medicao.py  classes VmNaoResponde e LimiteDaSuite (D6)
docs/development.md       11 e 12 na tabela e a precedência
openspec/changes/archive/2026-12-19-tempo-limite-chamadas-vm/specs/test-measurement-scripts/spec.md   delta
```

Nenhum arquivo em `apps/`, `libs/` ou `tests/`.

### Decisões do dono (18/12/2026)

A proposta (`0735dc4`) foi aprovada com estas respostas às questões que ela deixou abertas:

1. Qualquer falha de chamada à VM, prazo estourado ou saída com erro, sai com 11. O rótulo diz a causa, `prazo` ou
   `erro` (D3).
2. No mesmo passo, 6, 7, 9 e 10 prevalecem sobre o 11. Só 0 e 8 viram 11 (D4).
3. `MEDICAO_PRAZO_EVENTS` é configurável, com padrão de 10 s, e documentado como uso de teste (D2).
4. O `kill -9` no `podman events` sai com 11, porque a contagem de contêineres pode estar incompleta (D1).
5. A D9 entra nesta change: limite por suíte de 5 vezes o máximo medido, com piso de 10 min; código 12
   `LIMITE ESTOURADO`, nunca `APROVADA`; ordem 6, 7, 12, 9, 10, 11, 8; a rodada não segue. A tabela fica num arquivo
   versionado em `scripts/medicao/`, com a origem de cada número, registrada antes da F4d. Teste com um executor que
   não termina, e guarda pelo `guarda.py`.
6. O `guarda.py:134` passa a sair com 3, como diz a tabela de códigos, com teste (D10).

### D1 — Os prazos e o motivo de cada um

| Chamada | Prazo | Máximo medido | Motivo |
|---|---|---|---|
| `podman machine ssh` (`free -m`, `date`, acerto do relógio) | 30 s (`MEDICAO_PRAZO_VM`) | 1 s nas saídas guardadas (retrato com CPU 100 e abaixo, e o `ssh date`); 0,68 s ao vivo | 30 vezes o máximo guardado. A trava do g9 durou 15,2 h, então qualquer prazo de segundos a pega. Um prazo menor arriscaria um 11 falso numa VM só lenta pela carga, e na F4d um 11 para a rodada |
| `podman ps` e `podman ps -a` | 30 s, o mesmo valor | 1 s guardado; 0,13 s ao vivo | O mesmo. O socket para junto com a VM. Um valor só é um ponto só de ajuste |
| Encerramento do `podman events` | 10 s depois do `kill`, então `kill -9` (`MEDICAO_PRAZO_EVENTS`) | 9 s brutos (até 4 s sem a folga do amostrador), só na 182D; desde 15/12 dentro da folga; 0,00 s ao vivo | O `podman events` roda em segundo plano e não segura a rodada. Quem segura é o `wait`. 10 s fica acima do teto bruto guardado, que inclui a folga, e 2,5 vezes o teto sem ela |

O 10 s fica abaixo dos 5 vezes que a regra de prazo de teste da F4c2 pede. Aquela regra vale para a espera dentro de
um caso. Aqui, o `kill -9` sempre encerra o processo. **O `kill -9` sai com 11** (decisão 4): o `podman events` morto à
força pode não ter gravado os últimos eventos, e a linha de contêineres por imagem do estado pode estar incompleta.

### D2 — Um auxiliar, `vm.py`, em Python

`scripts/medicao/vm.py`, só a biblioteca padrão:

- **`vm.py chamar <rótulo> -- <comando>...`**: `Popen(start_new_session=True)`, com a saída do comando passada adiante
  (o retrato continua indo para o `vm-antes`/`vm-depois`). Espera até `MEDICAO_PRAZO_VM` (30 s por padrão). Se o comando
  termina com 0, sai com 0. Se termina com outro código, ou se o prazo estoura, escreve no stderr uma linha só,
  `VM não respondeu: <rótulo> (<causa>: <detalhe>)`, e sai com 11. A causa é `prazo` (`prazo: 30 s estourado`) ou
  `erro` (`erro: saiu com <código>`). Com `--motivo <arquivo>`, a mesma linha vai também para o fim do arquivo, de
  onde o roteiro a copia para o estado e o `runner.log`.
- **No prazo estourado**, `os.killpg` do grupo com `SIGTERM`, 2 s, e então `SIGKILL` no grupo. O grupo é o que
  impede o órfão: o `podman machine ssh` roda o `ssh` como filho, e matar só o `podman` deixaria o `ssh` preso na
  negociação, como no g9.
- **`vm.py encerrar <rótulo> <pid>`**: `SIGTERM` no pid, espera até `MEDICAO_PRAZO_EVENTS` (10 s por padrão,
  configurável só para o teste), e então `SIGKILL`. O pid é filho do `suite.sh`, não do `vm.py`: depois de morrer, ele
  fica zumbi até o `wait` do roteiro. Por isso "vivo" é conferido pelo `ps -o stat=`, e não pelo `os.kill(pid, 0)`, que
  aceitaria o zumbi. Se precisou do `SIGKILL`, escreve `VM não respondeu: <rótulo> (prazo: não encerrou em 10 s com
  TERM; encerrado com KILL)` e sai com 11. O `wait` do `suite.sh` vem depois e volta na hora.
- **`vm.py suite <limite> <rótulo> -- <comando>...`** (D9): o mesmo grupo de processos, com o limite da suíte em
  segundos. Ao estourar, `SIGTERM` no grupo, 30 s, e `SIGKILL` no grupo (o testhost do `dotnet test` e os workers do
  `vitest` estão no grupo). Escreve `LIMITE ESTOURADO: <rótulo> (<limite> s)` e sai com 12. Sem estouro, sai com o
  código do comando, como se ele tivesse rodado direto.
- **Valor inválido** em `MEDICAO_PRAZO_VM` ou `MEDICAO_PRAZO_EVENTS` (não numérico ou ≤ 0): sai com 2, sem rodar nada.

**Por que Python e não zsh:** o grupo de processos com `start_new_session` e o `killpg` são diretos em Python. No zsh,
seria preciso `setopt monitor` para cada chamada ter grupo próprio, e o `$(…)` da linha 109 roda em subshell. A
`contagem.py` já mostra que os roteiros chamam Python. **Alternativa descartada:** o `timeout` do coreutils, que o
macOS não tem (pedido da issue). **Alternativa descartada:** um prazo por chamada em cada roteiro, que seriam sete
pontos de ajuste.

### D3 — Falha também é 11, não só prazo (decisão 1)

Toda chamada da tabela que **sai com código diferente de 0** também sai com 11, com a causa `erro`. A issue pedia
isso só para o `podman ps -a` de outro dono. Vale para toda chamada porque:

- um `free -m` que falha na hora deixa o retrato tão inconferível quanto um que não volta;
- o retrato vai para um arquivo que o `serie.py` lê (`vm_vazia`, `serie.py:89-91`). Um `ps -a` que falha escreve no
  stderr, e no arquivo sobra `podman ps -a:` seguido de nada, que hoje é lido como VM vazia, no mesmo erro da linha 36;
- o acerto do relógio (`suite.sh:104`) hoje descarta saída e código (`>/dev/null 2>&1`). Sem ele, a VM fica com o
  relógio atrasado, e a linha `mac … vm …` do estado, que existe para conferir o acerto, compara contra um relógio
  que não foi acertado.

### D4 — O que o passo, a rodada, a série e o guarda fazem com o 11

- **`suite.sh`, antes da suíte** (linhas 104 e 109): se uma chamada sai com 11, a suíte **não roda**. O estado
  registra a linha do `vm.py` e termina com `VM NÃO RESPONDEU (<causa>, <rótulo>)`, que o `tail -1` do `rodada.sh` leva ao
  `runner.log`. O passo sai com 11, e o `suite.sh` não segue para o passo seguinte.
- **`suite.sh`, depois da suíte** (linha 142, o `podman events`): o veredito é calculado como hoje; a linha
  `VM não respondeu` entra no estado antes dele; o código do passo é `pior(veredito, 11)`. Quando o código fica 11
  (veredito 0 ou 8), a última linha do estado passa a `VM NÃO RESPONDEU (<causa>, <rótulo>); a suíte deu exit <n>,
  <aprovados>/<total>`, sem a palavra do veredito, para nada ler `APROVADA` no fim do estado. Com 6, 7, 9, 10 ou 12, a
  última linha continua sendo o veredito.
- **`rodada.sh`, retrato antes ou outro dono** (linhas 21, 22 e 36): sai com 11 sem rodar o passo, com a linha no
  `runner.log`. O `ps -a` de outro dono que falha **nunca** vira contagem 0.
- **`rodada.sh`, retrato depois**: o código do passo vira `pior(código do suite.sh, 11)`, a linha vai ao `runner.log`, e
  a rodada não segue.
- **Decisão 2, no mesmo passo:** a precedência vale também dentro do passo. Um 6, 7, 9 ou 10 continua saindo
  com o próprio código, e o 11 fica registrado no estado e no `runner.log`. `APROVADA` (0) e `INCONCLUSIVA` (8) viram
  11. **Nunca sai `APROVADA`** com uma chamada da tabela em 11, que é o que a issue exige. Motivo: a reprovação válida
  é achado do código mesmo com o retrato parado, o mesmo argumento que a issue usa para pôr o 11 depois de 6 e 7.
- **`serie.py`**: com `rc == 11` do `rodada.sh`, registra `PARADA <rodada>: VM não respondeu (<causa>, <rótulo>)`, com
  o texto tirado da última linha `VM não respondeu` do `runner.log` da rodada, e sai com 11. Com `rc == 12`, o mesmo
  com `LIMITE ESTOURADO`, e sai com 12. A rodada não entra no `rodadas.jsonl` nem conta como comparável.
- **`guarda.py`**: o `passo` levanta uma exceção própria com `rc` 3, 11 ou 12 (D10). A fase "defeito" já roda dentro de
  `try/finally`, e o arquivo é restaurado e conferido pelo sha256 antes de tudo. O `main` registra
  `PARADA <fase>: <motivo>`, não roda a fase seguinte e sai com o código da rodada. Não é 1: é "sem veredito", não
  "não provado".

### D5 — Precedência 6, 7, 12, 9, 10, 11, 8

A da issue, com o motivo dela: depois de 6 e 7, porque uma reprovação válida noutro passo continua sendo achado do
código; depois de 9 e 10, porque a suíte vazia e o build quebrado são defeitos do passo e o 11 é do ambiente; antes do
8, porque pede ação (reiniciar a VM) e a inconclusiva não pede. O 12 vem logo depois de 6 e 7 (D9). Os dois entram na
`PRECEDENCIA` do `contagem.py`, sem a qual
cairia em "fora da tabela" e viria antes de todos. A mesma ordem vai para o docstring do `contagem.py`, os comentários
do `suite.sh` e do `rodada.sh`, o README, a `development.md` e a spec.

### D6 — Testes do executor que não responde

Classe nova em `scripts/tests/test_medicao.py`. O ambiente de cada caso:

- **`podman` falso** no início do `PATH`, um script que grava o próprio PID num arquivo e, conforme variáveis do teste,
  responde, sai com erro ou dorme 300 s. No `machine ssh`, dorme num filho (`sleep`), para simular o `ssh` e permitir
  conferir o órfão. No `events`, ignora o `TERM` quando pedido.
- **`pmset` falso** (CPU 100), `LOAD_MAX=1000` e `XDG_CACHE_HOME` temporário (o lock), para o `suite.sh` largar sem
  esperar a máquina.
- **Worktree temporário** com `git init` e um `scripts/tests/` de um caso trivial, para o passo `scripts`. O teste
  nunca roda a suíte real dentro de si.
- `MEDICAO_PRAZO_VM=2` e `MEDICAO_PRAZO_EVENTS=2`.
- **Prazo próprio**: todo `subprocess.run` do caso tem `timeout=20` e `start_new_session=True`. No `TimeoutExpired`, o
  caso faz `killpg` do grupo e reprova com a mensagem "travou". O caso nunca trava, e não deixa processo para o
  seguinte.

Os casos:

| Caso | Executor falso | Afirma |
|---|---|---|
| `suite.sh`, `ssh` do acerto do relógio dorme | `podman machine ssh` dorme | sai com 11 em menos de 20 s; estado termina em `VM NÃO RESPONDEU`, sem `APROVADA`; a suíte não rodou; os PIDs gravados (o `podman` e o `sleep` filho) não existem mais |
| `suite.sh`, `podman events` ignora o `TERM` | `events` com `trap '' TERM` | sai com 11; o estado tem o veredito e a linha `VM não respondeu`, sem terminar em `APROVADA`; o PID do `events` não existe mais |
| `rodada.sh`, `ps -a` de outro dono dorme | `ps -a` dorme só na terceira chamada | sai com 11, e o `runner.log` não tem `NÃO LARGOU` nem largada do passo |
| `rodada.sh`, `ps -a` de outro dono falha | `ps -a` sai com 125 | sai com 11, não larga como VM vazia |
| `rodada.sh`, retrato depois dorme com a suíte verde | `free -m` dorme só na segunda vez | sai com 11, e o `runner.log` registra a chamada |
| `serie.py` e `guarda.py` com um `rodada.sh` falso que sai com 11 | `MEDICAO_RODADA` (guarda) e um `rodada.sh` falso ao lado (série, pelo mesmo mecanismo do teste atual) | saem com 11; `PARADA … VM não respondeu` no log; o guarda restaurou o arquivo (sha256) e não rodou a fase revertida |
| `contagem.py pior` | — | `pior 11 8` = 11; `pior 10 11` = 10; `pior 6 11` = 6; `pior 12 9` = 12; `pior 7 12` = 7; ordem 6, 7, 12, 9, 10, 11, 8 |
| `suite.sh`, suíte que não termina (D9) | um caso do `scripts/tests/` temporário que dorme 300 s, `MEDICAO_LIMITE_SUITE=3` | sai com 12 em menos de 20 s; estado termina em `LIMITE ESTOURADO`; o processo do caso não existe mais |
| `rodada.sh` com a suíte morta pelo limite | o mesmo, com dois passos | sai com 12, e o segundo passo não larga |
| `limites-suite.txt` | — | toda suíte do `suite.sh` tem limite; cada limite é `max(600, 60 × ⌈5 × máximo / 60⌉)` do máximo registrado; toda linha tem a origem |
| `guarda.py` com contêiner de outro dono (D10) | `rodada.sh` falso que sai com 3 | sai com 3, com o motivo no log e o arquivo restaurado |
| `vm.py` com prazo inválido | — | sai com 2 sem rodar o comando |
| caminho normal | `podman` falso que responde | `suite.sh` sai com 0 e `APROVADA`, como hoje |

### D7 — Guardas pelo `guarda.py`, executor `unittest`

Cada defeito é uma faixa de linhas na tabela JSON (`rascunhos/guardas.json`, com linha e trechos fixados no apply). 3/3
com o defeito e 3/3 revertido.

| Guarda | Defeito | Caso que tem de reprovar |
|---|---|---|
| g1 | o `vm.py chamar` sem prazo (o `wait` sem `timeout`) | o do `suite.sh` com o `ssh` que dorme, **pelo `timeout=20` do próprio teste**, em menos de 20 s, sem travar |
| g2 | o `vm.py chamar` mata só o filho direto, não o grupo | o mesmo caso, pela conferência do `sleep` órfão |
| g3 | o `vm.py encerrar` sem o `SIGKILL` | o do `podman events` que ignora o `TERM`, pelo prazo do teste |
| g4 | o `rodada.sh:36` volta a contar a saída sem conferir o código | o do `ps -a` de outro dono que falha |
| g5 | o `rodada.sh` ignora o 11 do retrato depois | o do retrato depois com a suíte verde |
| g6 | o `serie.py` sem a parada no 11 | o da série |
| g7 | o `guarda.py` sem a parada no 11 | o do guarda |
| g8 | o 11 fora da `PRECEDENCIA` | o do `pior` |
| g9 | o `vm.py suite` sem o limite | o da suíte que não termina, pelo `timeout=20` do próprio teste |
| g10 | o `guarda.py` volta a sair com `SystemExit` de texto no 3 | o do guarda com contêiner de outro dono |

O g1 é o guarda da issue. Na rodada com o defeito, o caso reprova por "travou" e o grupo é morto pelo próprio caso. O
`guarda.py` com executor `unittest` não tem prazo próprio, e é o prazo do caso que garante que ele termina.

### D8 — Fechamento

- `python3 -B -m unittest discover -s scripts/tests` aprova, com os casos da D6.
- `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento scripts` sai com 0.
- `python3 -B scripts/check-docs.py` aprova.
- **Uma rodada real** de `build-inbox inbox scripts` pelo `rodada.sh`, comparada com a baseline: código 0, as mesmas
  contagens (inbox 372/372; scripts 60 mais os casos novos), os retratos com o mesmo conteúdo, sem linha `VM não
  respondeu`, e a duração do `inbox` na faixa da baseline (37,4 s). É o caminho normal sem mudança.

### D9 — Limite largo por suíte (decisão 5)

A F4d roda todas as suítes sem supervisão. O prazo da VM não cobre uma suíte que trava dentro do `dotnet test`
ou do `vitest`. Uma rede de proteção seria um limite por suíte, largo o bastante para nunca matar uma suíte só lenta.

**Máximo medido de cada suíte nas saídas guardadas da trilha** (`rascunhos/suites.py`, só a suíte inteira, sem
`filt-` nem partes; CPU mínima/mediana da rodada do máximo):

| Suíte | n | Mediana | Máximo (CPU mín./med., veredito, data) | Máx. com CPU 100 o tempo todo | Máx. desde 15/12 | Limite com 5× (piso 10 min) |
|---|---|---|---|---|---|---|
| `api` | 138 | 416 s | 2730 s (23/23, `INCONCLUSIVA`, 08/11) | nenhuma rodada | 514 s (41/60) | 228 min |
| `workers` | 60 | 261 s | 351 s (100/100, `APROVADA`, 06/12) | 351 s | 194 s | 30 min |
| `inbox` | 68 | 48 s | 174 s (23/23, `APROVADA`, 04/11) | 78 s | 53 s | 15 min |
| `connectors` | 50 | 21 s | 83 s (23/23, `APROVADA`, 04/11) | 71 s | 21 s | 10 min |
| `libs-provider-catalog` | 2 | 4 s | 5 s (100/100) | 5 s | 3 s | 10 min |
| `libs-outbound-destinations` | 2 | 4 s | 6 s (100/100) | 6 s | 3 s | 10 min |
| `libs-http-tool-contract` | 1 | 3 s | 3 s (100/100) | 3 s | 3 s | 10 min |
| `rt-crossapp` | 68 | 24 s | 74 s (100/100, `APROVADA`, 11/12) | 74 s | 54 s | 10 min |
| `rt-inbox` | 124 | 59 s | 295 s (23/23, `APROVADA`, 08/11) | 275 s | 68 s | 25 min |
| `rt-connectors` | 83 | 39 s | 1556 s (23/23, `APROVADA`, 04/11) | 58 s | 44 s | 130 min |
| `frontend` | 104 | 178 s | 1892 s (23/23, `INCONCLUSIVA`, 08/11) | 179 s | 232 s (58/67) | 158 min |
| `scripts` | 8 | 10 s | 11 s (100/100, `APROVADA`, 18/12) | 11 s | 11 s | 10 min |

As três `libs/` não têm rodada com CPU baixa. O piso de 10 min cobre uma extrapolação de 100 vezes, e fica registrado
como extrapolação, não como medida.

**Decisão: 5 vezes o máximo medido na pior CPU, arredondado para cima em minutos, com piso de 10 min.** O máximo vem
de todas as rodadas, inclusive as de antes da F2 e da F3, quando as suítes eram mais pesadas, e as de CPU 23.

- **Por que 5×:** é o mesmo múltiplo da regra de prazo de teste da F4c2. Na F4d, um limite que mata uma suíte só lenta
  é uma reprovação que conta e não se repete (regra 1). Um limite largo demais custa só horas de uma noite parada, e a
  trava do g9 durou 15 h. **Alternativa:** 3× daria 137 min no `api`, 95 no `frontend` e 78 no `rt-connectors`, mais
  perto da trava, com menos folga sobre um máximo medido com CPU 23 que pode não ser o pior.
- **Onde fica:** no `suite.sh`, em volta do `dotnet test`, do `npm test` e do `unittest`, pelo `vm.py suite` (D2).
  Os valores ficam em `scripts/medicao/limites-suite.txt`, uma linha por suíte: nome, limite em segundos, máximo
  medido em segundos e a origem (arquivo de estado em `~/.cache/buteco-agents/`, data e CPU mín./mediana). O `filt-`
  usa o limite da suíte inteira. O build fica sem limite. Uma suíte do `suite.sh` sem linha no arquivo é passo
  inválido (saída 2, antes do lock). `MEDICAO_LIMITE_SUITE` sobrescreve todos os limites, só para o teste.
- **Registrado antes da F4d:** o arquivo entra no `main` com esta change, e a F4d registra o commit dele. Mudar um
  número depois exige medida nova (regra 5 da F4d).

**O que a rodada registra quando o limite mata a suíte:**

- **Código 12**, e veredito `LIMITE ESTOURADO (<n> s; CPU mín. <a>, mediana <b>)`. **Nunca `APROVADA`**,
  e também nunca `VAZIA` nem `INCONCLUSIVA`, que é o que a suíte morta sem `.trx` daria hoje.
- **Precedência 6, 7, 12, 9, 10, 11, 8.** Uma suíte que trava é defeito até prova em contrário (regra 2 da F4d). Vem
  depois de 6 e 7, que são achados nomeados, e antes dos demais.
- O estado guarda a saída parcial, a CPU e os contêineres que ficaram. O retrato depois roda pelo `vm.py`, e a rodada
  **não segue**: com o Ryuk desligado, os contêineres da suíte morta fariam o passo seguinte sair com 3 de qualquer jeito.

**Como conversa com a regra de falha da F4d** (`02-HISTORICO_E_STATUS.md`, "Critério de fim da trilha", 15/12/2026):

- **Regra 1, toda reprovação conta com qualquer CPU:** o 12 conta como reprovação da rodada, sem descarte e sem
  repetição. O limite é largo justamente para não matar a suíte lenta pela CPU.
- **Regra 2, "infraestrutura" exige a assinatura no log:** o 12 sozinho não é assinatura. Se o retrato depois sai com
  11, a VM parada é a assinatura candidata, ao lado do OOM no journal da VM (#370). Sem ela, a trava é tratada como
  defeito de teste ou de produção, com causa corrigida e guarda.
- **Regra 5, aumento de prazo sem causa medida não é correção:** os limites ficam registrados antes da rodada, como a
  regra. Subir um limite depois de um 12 só com medida nova.
- **Regra 4:** a rodada nova, depois da correção, roda com os mesmos limites.

### D10 — O guarda sai com 3 com contêiner de outro dono (decisão 6)

Hoje o `guarda.py:134` levanta `SystemExit("a VM tem contêiner de outro dono: …")`, e um `SystemExit` com texto sai com
1, que no guarda quer dizer "não provado". A tabela de códigos do README diz 3 ("a série e o guarda que o chamam"). O
`passo` passa a levantar a mesma exceção da D4, com o código 3 e o motivo, e o `main` sai com 3 depois de restaurar o
arquivo. O README e o docstring do `guarda.py` listam 0, 1, 2, 3, 11 e 12.

## Risks / Trade-offs

- [Um 11 falso numa VM só lenta pela carga] → 30 s é 30 vezes o máximo guardado, que inclui retratos depois de
  rodadas com CPU 23. O 11 registra a chamada e o prazo, e o dono decide se reinicia a VM.
- [O `kill -9` do `podman events` vira 11 com 10 s] → teto bruto guardado de 9 s, só na 182D; na era do `suite.sh`,
  dentro da folga do amostrador.
- [O limite mata uma suíte só lenta, e na F4d isso conta] → 5 vezes o máximo medido com CPU 23, com piso de 10 min.
  O limite mais apertado em relação à mediana é o do `workers` (30 min contra 261 s).
- [O teste depende de processos e de tempo real] → prazo próprio em todo `subprocess.run`, `killpg` no estouro e
  `MEDICAO_PRAZO_VM=2`. A classe nova deve levar alguns segundos a mais na suíte `scripts`, dentro do piso da D9.
- [O `podman` falso não reproduz o ssh de verdade] → ele reproduz o que importa para o roteiro: um processo que não
  volta, com um filho. A rodada real do fechamento confere o caminho normal com a VM de verdade.

## Migration Plan

Nada a migrar. Quem chama os roteiros passa a ver o código 11 quando a VM não responde. Reverter é reverter o merge.

## Open Questions

Nenhuma. As respostas do dono às questões da proposta estão em "Decisões do dono".

## O que o apply mudou

Implementado em 18/12/2026, sobre `0a1f9d8` (a proposta com as decisões do dono). Saídas em
`~/.cache/buteco-agents/tempo-limite-chamadas-vm/`: `baseline/`, `guardas/`, `fechamento-scripts/` e `fechamento/`.

- **`vm.py`** como na D2. Na conferência manual, um `sleep 60 &` encerrado pelo `encerrar` voltou com 0 na hora: o
  zumbi não foi confundido com processo vivo.
- **Os roteiros** como na D4, D5, D9 e D10. O `suite.sh` grava um arquivo novo por passo, `<passo>-vm.txt`, com as
  linhas do `vm.py`. No caminho normal ele fica vazio. O `rodada.sh` grava `vm-motivo.txt` só quando uma chamada falha.
- **`limites-suite.txt`** gerado de `rascunhos/suites.py`, com a fórmula e a origem no cabeçalho. Os números são os da
  D9.
- **Testes:** 19 casos novos em `scripts/tests/test_medicao.py`, de 60 para 79 (organização final em "Duração da
  suíte de `scripts/`").
  - `VmPy`: 2 casos; `EmParalelo`: 9 casos.
  - `LimiteDaSuite`: 2 casos.
  - `SerieParada`: 2 casos, com o `serie.py` copiado ao lado de um `rodada.sh` falso, porque ele usa sempre o vizinho.
  - No `Guarda`: 3 casos, os códigos 3, 11 e 12.
  - No `Veredito`: 1 caso, a precedência.

### Guardas

Tabela em `rascunhos/guardas.json`, executor `unittest`, um por vez. Os dez rodaram em 18/12/2026, das 23:33 às 23:39
(saída em `guardas/`). Depois do ajuste da duração (19/12/2026), g1, g2, g3, g4, g5 e g9 foram refeitos com os casos novos
(saída em `guardas-ajuste/`), e a tabela mostra esses. Os dez saíram
PROVADO (3/3 com o defeito, 3/3 revertido), com o diff contra o HEAD igual ao de antes e o sha256 conferido.

| Id | Arquivo:linha | Defeito | Caso | Com o defeito |
|---|---|---|---|---|
| g1 | `vm.py:107` | `chamar` com limite 10⁶ s | `test_chamar_ssh_que_nao_responde` | "travou", morto pelo prazo do caso (20,5 s nas 3) |
| g2 | `vm.py:82-89` | `terminate`/`kill` no filho em vez do grupo | `test_chamar_ssh_que_nao_responde` | o `sleep` órfão segura o pipe: "travou" (20,5 s nas 3) |
| g3 | `vm.py:135-138` | `encerrar` sem o `SIGKILL` | `test_encerrar_events_que_ignora_o_term` e `test_podman_events_ignora_o_term` | 0 em vez de 11 no `vm.py`; "travou" no `wait` do `suite.sh` (21,5 s nas 3) |
| g4 | `rodada.sh:45-47` | o `ps -a` de outro dono sem conferir o código | `test_outro_dono_com_erro_nao_e_vm_vazia` | 0 em vez de 11 (8,0 a 8,3 s) |
| g5 | `rodada.sh:56` | o retrato depois em 11 ignorado | `test_retrato_depois_com_a_suite_verde` | 0 em vez de 11 (7,9 a 8,0 s) |
| g6 | `serie.py:202` | sem a parada no 11 | `test_serie_para_com_11` | 5 em vez de 11 |
| g7 | `guarda.py:158` | sem a parada no 11 | `test_guarda_vm_nao_respondeu_sai_11` | 1 em vez de 11 |
| g8 | `contagem.py:185` | o 11 fora da `PRECEDENCIA` | `test_pior_com_vm_e_limite` | a tupla difere |
| g9 | `vm.py:144` | `suite` com limite 10⁶ s | `test_suite_que_nao_termina` e `test_rodada_nao_segue_depois_do_limite` | "travou" nos dois, morto pelo prazo do caso (20,6 s nas 3) |
| g10 | `guarda.py:157` | `SystemExit` de texto no 3 | `test_guarda_outro_dono_sai_3` | 1 em vez de 3 |

Em g1, g3 e g9, o caso reprovou dentro do próprio prazo e não travou a suíte, que é o guarda da issue. Nenhum processo
do `podman` falso ou da suíte ficou vivo depois das rodadas.

### Fechamento

| Passo | Baseline (`0eabc14`) | Fechamento (`0a1f9d8` + apply) |
|---|---|---|
| `scripts` pelo `suite.sh` | — | **79/79, 0 ignorados**, 69,8 s, CPU 100, código 0 |
| `build-inbox` pelo `rodada.sh` | exit 0, 12 s | exit 0, 12 s |
| `inbox` pelo `rodada.sh` | 372/372, 37,4 s, CPU 100, 1 `postgres:18` | **372/372, 0 ignorados**, 37,8 s, CPU 100, 1 `postgres:18` |
| `scripts` pelo `rodada.sh` | 60/60, 11,4 s | **79/79, 0 ignorados**, 68,1 s, CPU 100 |
| `rodada.sh` | código 0 | **código 0** |

- **Caminho normal sem mudança:**
  - o `runner.log` é idêntico ao da baseline, fora a hora;
  - o estado de cada passo tem as mesmas linhas, na mesma ordem, fora o commit;
  - os retratos têm o mesmo conteúdo, fora o `free -m`;
  - não houve `vm-motivo.txt`.
- **A suíte `scripts`** passou de ~11 s para ~69 s no apply, pelos casos que esperam o prazo de 2 s e o `sleep 3` do
  `suite.sh`. Depois do ajuste do dono, 26,5 s (seção "Duração da suíte de `scripts/`").
  O limite dela é o piso de 10 min, 8× o tempo de agora. O máximo registrado no `limites-suite.txt` continua o de antes
  desta change (11,2 s), porque o arquivo é o registro anterior à F4d.
- **`python3 -B scripts/check-docs.py`:** OK.

### Duração da suíte de `scripts/` (ajuste do dono na aprovação do apply, 19/12/2026)

O apply (`e42db62`) levou a suíte de `scripts/` de ~11 s para ~69 s. Quase tudo vinha de três esperas: o `sleep 3` do
`suite.sh` antes de encerrar o `podman events`, os prazos reais de 2 s dos casos que travam e o limite de 3 s. A trilha
existe para deixar testes mais leves, e o dono pediu a suíte de volta para perto do tempo anterior.

**O que mudou:**

- **Variáveis de teste, com o padrão de produção inalterado.** `MEDICAO_ESPERA_EVENTS` (3 s) é a espera antes do
  `kill` do `podman events`, documentada como uso de teste, como o `MEDICAO_PRAZO_EVENTS`. Os testes também usam
  `AMOSTRA=0.2`: o `sleep` do amostrador, morto no fim do passo, segurava o stdout do roteiro por até `AMOSTRA`
  segundos.
- **O `podman` falso em `sh`**, no lugar do Python: parte em menos de 10 ms, contra 50 ms do `python3`, e é chamado
  umas cinco vezes por passo.
- **Prazo curto só onde o falso nunca termina** (determinístico): o encerramento do `podman events` que ignora o `TERM`
  e o limite de uma suíte que dorme 300 s, os dois em 0,5 s.
- **Folga medida onde algo do falso precisa acontecer antes do prazo.** Medido 30 vezes, CPU 100, sozinho e sob a carga
  dos cenários em paralelo:

  | O que precisa acontecer | Sozinho (máx.) | Sob carga (máx.) | Valor | Folga |
  |---|---|---|---|---|
  | O filho do ssh travado existir (teste do órfão) | 96 ms | 143 ms | 3 s | 21× |
  | O `podman events` falso ignorar o `TERM` antes do `kill` | 55 ms | 29 ms | 2 s | 36× |
  | Uma chamada ao falso que responde voltar, pelo `vm.py` | 486 ms | **2,9 s** | 30 s (o de produção) | 10× |

  O soluço de 2,9 s sob carga é a razão de nenhum caso depender de uma chamada que responde dentro de um prazo curto.
  O caso do `ps -a` de outro dono que travava com prazo de 3 s saiu. O caminho dele no `rodada.sh` é o mesmo do 11 por
  erro, que ficou, e o prazo é provado no `vm.py`.
- **Prazos no `vm.py` direto.** O ssh travado e a suíte que não termina rodam o `vm.py` sem um passo em volta, porque é
  o mesmo código que os roteiros chamam. O encerramento do `podman events` também roda assim, e espera o falso gravar o
  PID, que ele grava só depois de ignorar o `TERM`: sem espera medida.
- **Os casos de ponta a ponta rodam juntos**, no `setUpClass` da classe `EmParalelo`, cada um com o próprio lock e o
  próprio `XDG_CACHE_HOME`. São nove cenários, ~8 s juntos contra ~19 s em sequência. Um cenário que trava reprova só o
  próprio caso, com "travou", e o guarda acha o caso pelo nome. No estouro, os processos do falso são mortos antes do
  `communicate`: numa sessão própria do `vm.py`, eles seguravam o pipe até o `sleep 300` acabar, e foi assim que a
  primeira refeita do g1 levou 301 s por rodada (interrompida por `SIGINT`, arquivo restaurado e conferido, refeita).
  Na primeira refeita do g2, o `killpg` de um grupo sem processo vivo levantou `PermissionError` dentro do
  `setUpClass`, e nenhum caso rodou ("caso ausente", NÃO PROVADO). Agora o `killpg` tolera o grupo vazio, e um erro de
  cenário reprova só o caso dele.
- **Os casos são os mesmos 79.** Nenhum comportamento ficou sem caso: o que saiu de ponta a ponta continua provado no
  `vm.py` ou pelo caminho do erro.

**Duração** (CPU 100):

| | Casos | `unittest discover` | Passo `scripts` pelo `suite.sh` |
|---|---|---|---|
| Antes da change (`0eabc14`) | 60 | 11,2 s | 11,4 s |
| Apply (`e42db62`) | 79 | 67,6 s | 69,8 s |
| Depois do ajuste | 79 | 21,4 a 25,8 s (3 vezes) | **26,5 s**, código 0 |

- **Ainda 2,3× o tempo de antes.** O resto é estrutural: cada cenário de ponta a ponta custa 1 a 3 s de partida de
  processo (`vm.py`, `contagem.py`, a suíte interna), e a janela paralela leva ~8 s. O que encurtaria mais é apertar as
  folgas dos dois prazos da janela (3 s e 2 s), e isso não foi feito por causa do soluço de 2,9 s sob carga.
- **Os guardas dos casos que mudaram foram refeitos** (g1, g2, g3, g4, g5 e g9; tabela em "Guardas", abaixo). Os
  roteiros que eles alteram não mudaram, e os trechos conferem nas mesmas linhas.

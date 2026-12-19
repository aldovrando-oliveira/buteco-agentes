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

**Fora, com o motivo (da issue):** o `dotnet test`, o `vitest` e o build. A duração legítima de uma suíte vai de
segundos a 45 min com a CPU baixa (D9). Com a VM parada, a chamada de retrato seguinte estoura o prazo e a rodada sai
com 11.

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

**Non-Goals:**

- Prazo no `dotnet test`, no `vitest` ou no build. A D9 traz a proposta para decisão do dono, sem implementar.
- Reiniciar a VM ou tentar de novo. Com a VM parada, a rodada seguinte travaria de novo.
- Mudar qualquer app, ou o binário de qualquer suíte.

## Decisions

### Árvore dos arquivos tocados

```
scripts/
├── medicao/
│   ├── vm.py            novo: chamar <rótulo> -- <comando>... | encerrar <rótulo> <pid>
│   ├── suite.sh         linhas 104, 109 e 142 pelo vm.py; passo com 11 para; comentário da precedência
│   ├── rodada.sh        linhas 21, 22 e 36 pelo vm.py; para com 11; comentário da precedência
│   ├── contagem.py      11 na tabela do docstring e na PRECEDENCIA
│   ├── serie.py         PARADA com 11
│   ├── guarda.py        PARADA com 11, depois de restaurar
│   └── README.md        11 na tabela, a precedência, o vm.py e as variáveis
└── tests/
    └── test_medicao.py  classe VmNaoResponde (D6)
docs/development.md       11 na tabela e a precedência
openspec/changes/tempo-limite-chamadas-vm/specs/test-measurement-scripts/spec.md   delta
```

Nenhum arquivo em `apps/`, `libs/` ou `tests/`.

### D1 — Os prazos e o motivo de cada um

| Chamada | Prazo | Máximo medido | Motivo |
|---|---|---|---|
| `podman machine ssh` (`free -m`, `date`, acerto do relógio) | 30 s (`MEDICAO_PRAZO_VM`) | 1 s nas saídas guardadas (retrato com CPU 100 e abaixo, e o `ssh date`); 0,68 s ao vivo | 30 vezes o máximo guardado. A trava do g9 durou 15,2 h, então qualquer prazo de segundos a pega. Um prazo menor arriscaria um 11 falso numa VM só lenta pela carga, e na F4d um 11 para a rodada |
| `podman ps` e `podman ps -a` | 30 s, o mesmo valor | 1 s guardado; 0,13 s ao vivo | O mesmo. O socket para junto com a VM. Um valor só é um ponto só de ajuste |
| Encerramento do `podman events` | 10 s depois do `kill`, então `kill -9` (`MEDICAO_PRAZO_EVENTS`) | 9 s brutos (até 4 s sem a folga do amostrador), só na 182D; desde 15/12 dentro da folga; 0,00 s ao vivo | O `podman events` roda em segundo plano e não segura a rodada. Quem segura é o `wait`. 10 s fica acima do teto bruto guardado, que inclui a folga, e 2,5 vezes o teto sem ela |

O 10 s fica abaixo dos 5 vezes que a regra de prazo de teste da F4c2 pede. Aquela regra vale para a espera dentro de
um caso. Aqui, o `kill -9` sempre encerra o processo, e o custo de um falso é um 11 registrado com o motivo, não uma
reprovação de caso. Ainda assim, isso entra nas questões para o dono.

### D2 — Um auxiliar, `vm.py`, em Python

`scripts/medicao/vm.py`, só a biblioteca padrão:

- **`vm.py chamar <rótulo> -- <comando>...`**: `Popen(start_new_session=True)`, com a saída do comando passada adiante
  (o retrato continua indo para o `vm-antes`/`vm-depois`). Espera até `MEDICAO_PRAZO_VM` (30 s por padrão). Se o comando
  termina com 0, sai com 0. Se termina com outro código, ou se o prazo estoura, escreve no stderr uma linha só,
  `VM não respondeu: <rótulo> (<motivo>)`, e sai com 11. O motivo é `prazo de 30 s estourado` ou `saiu com <código>`.
- **No prazo estourado**, `os.killpg` do grupo com `SIGTERM`, 2 s, e então `SIGKILL` no grupo. O grupo é o que
  impede o órfão: o `podman machine ssh` roda o `ssh` como filho, e matar só o `podman` deixaria o `ssh` preso na
  negociação, como no g9.
- **`vm.py encerrar <rótulo> <pid>`**: `SIGTERM` no pid, espera até `MEDICAO_PRAZO_EVENTS` (10 s por padrão) com
  `os.kill(pid, 0)`, e então `SIGKILL`. Se precisou do `SIGKILL`, escreve `VM não respondeu: <rótulo> (não encerrou em
  10 s com TERM; encerrado com KILL)` e sai com 11. O `wait` do `suite.sh` vem depois e volta na hora.
- **Valor inválido** em `MEDICAO_PRAZO_VM` ou `MEDICAO_PRAZO_EVENTS` (não numérico ou ≤ 0): sai com 2, sem rodar nada.

**Por que Python e não zsh:** o grupo de processos com `start_new_session` e o `killpg` são diretos em Python. No zsh,
seria preciso `setopt monitor` para cada chamada ter grupo próprio, e o `$(…)` da linha 109 roda em subshell. A
`contagem.py` já mostra que os roteiros chamam Python. **Alternativa descartada:** o `timeout` do coreutils, que o
macOS não tem (pedido da issue). **Alternativa descartada:** um prazo por chamada em cada roteiro, que seriam sete
pontos de ajuste.

### D3 — Falha também é 11, não só prazo (desvio 1 da issue)

Toda chamada da tabela que **sai com código diferente de 0** também sai com 11, com o motivo `saiu com <código>`. A
issue pede isso só para o `podman ps -a` de outro dono. O design estende a toda chamada porque:

- um `free -m` que falha na hora deixa o retrato tão inconferível quanto um que não volta;
- o retrato vai para um arquivo que o `serie.py` lê (`vm_vazia`, `serie.py:89-91`). Um `ps -a` que falha escreve no
  stderr, e no arquivo sobra `podman ps -a:` seguido de nada, que hoje é lido como VM vazia, no mesmo erro da linha 36;
- o acerto do relógio (`suite.sh:104`) hoje descarta saída e código (`>/dev/null 2>&1`). Sem ele, a VM fica com o
  relógio atrasado, e a linha `mac … vm …` do estado, que existe para conferir o acerto, compara contra um relógio
  que não foi acertado.

### D4 — O que o passo, a rodada, a série e o guarda fazem com o 11

- **`suite.sh`, antes da suíte** (linhas 104 e 109): se uma chamada sai com 11, a suíte **não roda**. O estado
  registra a linha do `vm.py` e termina com `VM NÃO RESPONDEU (<rótulo>)`, que o `tail -1` do `rodada.sh` leva ao
  `runner.log`. O passo sai com 11, e o `suite.sh` não segue para o passo seguinte.
- **`suite.sh`, depois da suíte** (linha 142, o `podman events`): o veredito é calculado como hoje e fica no estado; a
  linha `VM não respondeu` entra antes dele; o código do passo é `pior(veredito, 11)`, e a última linha do estado passa
  a `VM NÃO RESPONDEU (<rótulo>); veredito <rótulo do veredito>`.
- **`rodada.sh`, retrato antes ou outro dono** (linhas 21, 22 e 36): sai com 11 sem rodar o passo, com a linha no
  `runner.log`. O `ps -a` de outro dono que falha **nunca** vira contagem 0.
- **`rodada.sh`, retrato depois**: o código do passo vira `pior(código do suite.sh, 11)`, a linha vai ao `runner.log`, e
  a rodada não segue.
- **Desvio 2 da issue, no mesmo passo:** a precedência vale também dentro do passo. Um 6, 7, 9 ou 10 continua saindo
  com o próprio código, e o 11 fica registrado no estado e no `runner.log`. `APROVADA` (0) e `INCONCLUSIVA` (8) viram
  11. **Nunca sai `APROVADA`** com uma chamada da tabela em 11, que é o que a issue exige. Motivo: a reprovação válida
  é achado do código mesmo com o retrato parado, o mesmo argumento que a issue usa para pôr o 11 depois de 6 e 7.
- **`serie.py`**: com `rc == 11` do `rodada.sh`, registra `PARADA <rodada>: VM não respondeu (<rótulo>)`, com o rótulo
  tirado da última linha `VM não respondeu` do `runner.log` da rodada, e sai com 11. A rodada não entra no
  `rodadas.jsonl` nem conta como comparável.
- **`guarda.py`**: o `passo` levanta uma exceção própria com `rc == 11`. A fase "defeito" já roda dentro de
  `try/finally`, e o arquivo é restaurado e conferido pelo sha256 antes de tudo. O `main` registra
  `PARADA: VM não respondeu (<rótulo>) em <fase>-r<k>`, não roda a fase seguinte e sai com 11. Não é 1: é "sem
  veredito", não "não provado".

### D5 — Precedência 6, 7, 9, 10, 11, 8

A da issue, com o motivo dela: depois de 6 e 7, porque uma reprovação válida noutro passo continua sendo achado do
código; depois de 9 e 10, porque a suíte vazia e o build quebrado são defeitos do passo e o 11 é do ambiente; antes do
8, porque pede ação (reiniciar a VM) e a inconclusiva não pede. Entra na `PRECEDENCIA` do `contagem.py`, sem a qual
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
| `contagem.py pior` | — | `pior 11 8` = 11; `pior 10 11` = 10; `pior 6 11` = 6; ordem 6, 7, 9, 10, 11, 8 |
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

O g1 é o guarda da issue. Na rodada com o defeito, o caso reprova por "travou" e o grupo é morto pelo próprio caso. O
`guarda.py` com executor `unittest` não tem prazo próprio, e é o prazo do caso que garante que ele termina.

### D8 — Fechamento

- `python3 -B -m unittest discover -s scripts/tests` aprova, com os casos da D6.
- `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento scripts` sai com 0.
- `python3 -B scripts/check-docs.py` aprova.
- **Uma rodada real** de `build-inbox inbox scripts` pelo `rodada.sh`, comparada com a baseline: código 0, as mesmas
  contagens (inbox 372/372; scripts 60 mais os casos novos), os retratos com o mesmo conteúdo, sem linha `VM não
  respondeu`, e a duração do `inbox` na faixa da baseline (37,4 s). É o caminho normal sem mudança.

### D9 — Decisão para o dono, sem implementar: um limite largo por suíte na F4d

A F4d roda todas as suítes sem supervisão. O prazo desta change não cobre uma suíte que trava dentro do `dotnet test`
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

**Proposta: 5 vezes o máximo medido na pior CPU, arredondado para cima em minutos, com piso de 10 min.** O máximo vem
de todas as rodadas, inclusive as de antes da F2 e da F3, quando as suítes eram mais pesadas, e as de CPU 23.

- **Por que 5×:** é o mesmo múltiplo da regra de prazo de teste da F4c2. Na F4d, um limite que mata uma suíte só lenta
  é uma reprovação que conta e não se repete (regra 1). Um limite largo demais custa só horas de uma noite parada, e a
  trava do g9 durou 15 h. **Alternativa:** 3× daria 137 min no `api`, 95 no `frontend` e 78 no `rt-connectors`, mais
  perto da trava, com menos folga sobre um máximo medido com CPU 23 que pode não ser o pior.
- **Onde ficaria:** no `suite.sh`, em volta do `dotnet test`, do `npm test` e do `unittest`, pelo mesmo `vm.py` (grupo
  de processos, `SIGTERM`, 30 s, `SIGKILL`, que mata também o testhost e os workers do vitest). Valores numa tabela
  por suíte no próprio `suite.sh`, sobrescrevível por `MEDICAO_LIMITE_<SUITE>`.

**O que a rodada registraria quando o limite mata a suíte:**

- **Código 12, "suíte estourou o limite"**, e veredito `LIMITE ESTOURADO (<n> s, CPU mín./med.)`. **Nunca `APROVADA`**,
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

Se o dono aprovar, a implementação entra numa change própria antes da F4d, ou na própria F4d como passo de preparação.

## Risks / Trade-offs

- [Um 11 falso numa VM só lenta pela carga] → 30 s é 30 vezes o máximo guardado, que inclui retratos depois de
  rodadas com CPU 23. O 11 registra a chamada e o prazo, e o dono decide se reinicia a VM.
- [O `kill -9` do `podman events` vira 11 com 10 s] → teto bruto guardado de 9 s, só na 182D; na era do `suite.sh`,
  dentro da folga do amostrador. Está nas questões para o dono.
- [O teste depende de processos e de tempo real] → prazo próprio em todo `subprocess.run`, `killpg` no estouro e
  `MEDICAO_PRAZO_VM=2`. A classe nova deve levar alguns segundos a mais na suíte `scripts`, dentro do piso da D9.
- [O `podman` falso não reproduz o ssh de verdade] → ele reproduz o que importa para o roteiro: um processo que não
  volta, com um filho. A rodada real do fechamento confere o caminho normal com a VM de verdade.
- [Achado fora do escopo] → o README diz que o guarda sai com 3 quando a VM tem contêiner de outro dono, mas o
  `guarda.py:134` levanta `SystemExit` com texto, e o código é 1. Fica registrado aqui e não muda nesta change.

## Migration Plan

Nada a migrar. Quem chama os roteiros passa a ver o código 11 quando a VM não responde. Reverter é reverter o merge.

## Open Questions

Decisões do dono:

1. **Desvio 1:** falha de qualquer chamada da tabela também é 11 (D3), ou só o prazo estourado e o `ps -a` de outro
   dono, como no texto da issue?
2. **Desvio 2:** no mesmo passo, 6, 7, 9 e 10 vencem o 11, e só 0 e 8 viram 11 (D4), ou o 11 vence tudo no passo?
3. **Desvio 3:** `MEDICAO_PRAZO_EVENTS` configurável, só para o teste, além do `MEDICAO_PRAZO_VM`?
4. **O `podman events` que precisou de `kill -9`** sai com 11, como a issue pede, ou só registra a linha, já que o
   `kill -9` sempre o encerra e ele não segura a rodada?
5. **D9:** o limite por suíte na F4d, com 5× e piso de 10 min, o código 12 e a precedência 6, 7, 12, 9, 10, 11, 8?

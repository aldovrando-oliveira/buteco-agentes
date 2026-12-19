**Issue:** #393 (parte da #357, na trilha da #352). Vem do apply da F4a1 (#385), em que o guarda g9 ficou parado por
15 h. Entra depois da F4c2 (#387) e antes da F4c1 (#388) e da F4d (#389). Muda só os roteiros de `scripts/medicao/`.

## Why

Os roteiros de `scripts/medicao/` chamam a VM do Podman sem tempo limite. Quando uma chamada não volta, o roteiro fica
parado para sempre, segurando o lock das suítes, sem erro e sem saída nova. O caso está nas saídas guardadas da F4a1:
o retrato "depois" do `revertido-r1` do g9 (`podman ps -a` e `podman machine ssh free -m`) levou **54 574 s (15,2 h)**.
Nas outras 316 rodadas guardadas, o mesmo retrato levou no máximo 1 s, com qualquer CPU.

A F4c1 pode precisar de 30 rodadas, e a F4d roda todas as suítes sem supervisão. Uma trava dessas, sem aviso, perde a
noite inteira de medição.

## What Changes

- **Um auxiliar só para chamar a VM**, `scripts/medicao/vm.py` (Python, só a biblioteca padrão, sem o `timeout` do
  coreutils, que o macOS não tem). Dois subcomandos:
  - `chamar`: roda a chamada num grupo de processos próprio, com prazo `MEDICAO_PRAZO_VM` (30 s por padrão). Ao
    estourar, encerra o grupo inteiro (o `podman machine ssh` tem o `ssh` como filho), sem deixar órfão, e sai com 11.
  - `encerrar`: o `kill` do `podman events`, e `kill -9` se ele não terminar em 10 s (`MEDICAO_PRAZO_EVENTS`).
- **Toda chamada à VM do levantamento passa pelo auxiliar**: os retratos e a conferência de outro dono do `rodada.sh`
  (linhas 21, 22 e 36); o acerto do relógio, o `ssh date`, o `podman ps` e o encerramento do `podman events` do
  `suite.sh` (linhas 104, 109 e 142). O `podman machine inspect` (`suite.sh:70`) fica sem prazo, com o motivo no design.
- **Código 11, "VM não respondeu"**, na tabela do `scripts/medicao/README.md`, da `docs/development.md` e da spec, e na
  `PRECEDENCIA` do `contagem.py`, também no comentário do `suite.sh` e do `rodada.sh`.
- **O passo com 11 nunca sai `APROVADA`**, nem quando só o retrato de depois falhou e a suíte terminou verde. O estado e o
  `runner.log` registram "VM não respondeu", com a chamada e o prazo. O `suite.sh` e o `rodada.sh` não seguem para o
  passo seguinte.
- **O `podman ps -a` que falha deixa de ser lido como VM vazia** (`rodada.sh:36`): falha ou prazo estourado é 11.
- **A série e o guarda param com 11 e com 12**: o `serie.py` registra `PARADA <rodada>: VM não respondeu (<chamada>)` e sai com
  11; o `guarda.py` restaura o arquivo (o `finally` de hoje), registra o motivo e sai com 11, e não com 1.
- **Testes em `scripts/tests/test_medicao.py`** com um `podman` falso no `PATH` que não responde, `MEDICAO_PRAZO_VM=2`
  e prazo próprio em cada `subprocess.run`. Conferem a saída 11 dentro do prazo, o estado sem `APROVADA`, nenhum
  processo órfão, o `ps -a` que falha, a série, o guarda e a precedência.
- **Guardas pelo `guarda.py`**, executor `unittest`: sem o prazo no auxiliar, o teste do executor que não responde
  **reprova dentro do prazo do próprio teste**, e não trava (D7 do design).

- **Limite largo por suíte (D9, decisão do dono, 18/12/2026):** o `dotnet test`, o `npm test` e o `unittest` do
  `suite.sh` rodam pelo `vm.py` com um limite por suíte, de 5 vezes o máximo medido nas saídas guardadas, com piso de
  10 min. A tabela fica versionada em `scripts/medicao/limites-suite.txt`, com a origem de cada número, e é
  registrada antes da F4d. A suíte morta pelo limite sai com **12, `LIMITE ESTOURADO`**, nunca `APROVADA`, e a rodada
  não segue. A ordem de gravidade passa a ser **6, 7, 12, 9, 10, 11, 8**.
- **O guarda sai com 3 quando a VM tem contêiner de outro dono**, como diz a tabela de códigos. Hoje o
  `guarda.py:134` levanta `SystemExit` com texto e sai com 1.

**Decisões do dono na aprovação (18/12/2026):**

1. **Qualquer falha de chamada à VM sai com 11**, com o prazo estourado ou com a saída com erro. O rótulo diz a causa:
   `prazo` ou `erro` (D3).
2. **No mesmo passo, 6, 7, 9 e 10 prevalecem sobre o 11.** Só 0 e 8 viram 11 (D4).
3. **`MEDICAO_PRAZO_EVENTS` configurável**, padrão 10 s, documentado como uso de teste.
4. **O `kill -9` no `podman events` sai com 11**, porque a contagem de contêineres pode estar incompleta.
5. **A D9 entra nesta change**, com teste de um executor que não termina e guarda pelo `guarda.py`.
6. **O achado do `guarda.py:134` é corrigido junto**, com teste, e código e README seguem a tabela.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-measurement-scripts`: toda chamada à VM tem prazo, com código 11 "VM não respondeu"; cada suíte tem limite,
  com código 12 `LIMITE ESTOURADO`; a precedência é 6, 7, 12, 9, 10, 11, 8; o passo com 11 ou 12 nunca sai `APROVADA`;
  o `podman ps -a` que falha não é VM vazia; a série e o guarda param com 11 e 12 e registram o motivo; o guarda sai
  com 3 quando a VM tem contêiner de outro dono.

## Impact

- **`scripts/medicao/`:** `vm.py` e `limites-suite.txt` (novos), `suite.sh`, `rodada.sh`, `contagem.py`, `serie.py`, `guarda.py` e o
  `README.md`.
- **`scripts/tests/test_medicao.py`:** os casos do executor que não responde, da suíte que não termina e do guarda
  com contêiner de outro dono.
- **`docs/development.md`:** a tabela de códigos e a precedência.
- **Spec `test-measurement-scripts`:** o delta desta change.
- **Nenhum app muda** (`apps/api`, `apps/workers`, `apps/inbox`, `apps/connectors`, `apps/frontend`, `libs/`,
  `tests/`). O binário das suítes não muda, e o `serie.py` não para por esta change.

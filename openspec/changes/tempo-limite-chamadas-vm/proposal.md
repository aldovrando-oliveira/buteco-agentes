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
  `PRECEDENCIA` do `contagem.py`. A ordem passa a ser **6, 7, 9, 10, 11, 8**, também no comentário do `suite.sh` e do
  `rodada.sh`.
- **O passo com 11 nunca sai `APROVADA`**, nem quando só o retrato de depois falhou e a suíte terminou verde. O estado e o
  `runner.log` registram "VM não respondeu", com a chamada e o prazo. O `suite.sh` e o `rodada.sh` não seguem para o
  passo seguinte.
- **O `podman ps -a` que falha deixa de ser lido como VM vazia** (`rodada.sh:36`): falha ou prazo estourado é 11.
- **A série e o guarda param com 11**: o `serie.py` registra `PARADA <rodada>: VM não respondeu (<chamada>)` e sai com
  11; o `guarda.py` restaura o arquivo (o `finally` de hoje), registra o motivo e sai com 11, e não com 1.
- **Testes em `scripts/tests/test_medicao.py`** com um `podman` falso no `PATH` que não responde, `MEDICAO_PRAZO_VM=2`
  e prazo próprio em cada `subprocess.run`. Conferem a saída 11 dentro do prazo, o estado sem `APROVADA`, nenhum
  processo órfão, o `ps -a` que falha, a série, o guarda e a precedência.
- **Guardas pelo `guarda.py`**, executor `unittest`: sem o prazo no auxiliar, o teste do executor que não responde
  **reprova dentro do prazo do próprio teste**, e não trava (D7 do design).

**Três desvios do texto da issue, para decisão do dono** (o porquê está no design):

1. **Falha também é 11, não só prazo estourado** (D3). A issue trata assim só o `podman ps -a` de outro dono. O design
   estende a toda chamada da tabela: um `free -m` que sai com erro na hora deixa o retrato tão inconferível quanto um que
   não volta. Hoje o acerto do relógio (`suite.sh:104`) descarta a saída e o código.
2. **No mesmo passo, o 11 não apaga 6, 7, 9 nem 10** (D4). O código do passo é o `pior` entre o veredito e o 11. Uma
   reprovação válida com o retrato de depois parado continua saindo 6, como a issue já decide entre passos. `APROVADA`
   e `INCONCLUSIVA` viram 11.
3. **`MEDICAO_PRAZO_EVENTS` configurável** (10 s por padrão), além do `MEDICAO_PRAZO_VM`: só para o teste do `podman
   events` que ignora o `TERM` não esperar 10 s. Os dois prazos ficam no mesmo ponto, o `vm.py`.

**Fora do escopo:** o `dotnet test`, o `vitest` e o build que o `suite.sh` chama. O design traz, só como decisão do
dono e sem implementação, um limite largo por suíte como rede de proteção para a F4d (D9), com o máximo medido de
cada suíte nas saídas guardadas e a CPU.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-measurement-scripts`: toda chamada à VM tem prazo, com código 11 "VM não respondeu" na tabela e na precedência
  6, 7, 9, 10, 11, 8; o passo com 11 nunca sai `APROVADA`; o `podman ps -a` que falha não é VM vazia; a série e o guarda
  param com 11 e registram o motivo.

## Impact

- **`scripts/medicao/`:** `vm.py` (novo), `suite.sh`, `rodada.sh`, `contagem.py`, `serie.py`, `guarda.py` e o
  `README.md`.
- **`scripts/tests/test_medicao.py`:** os casos do executor que não responde.
- **`docs/development.md`:** a tabela de códigos e a precedência.
- **Spec `test-measurement-scripts`:** o delta desta change.
- **Nenhum app muda** (`apps/api`, `apps/workers`, `apps/inbox`, `apps/connectors`, `apps/frontend`, `libs/`,
  `tests/`). O binário das suítes não muda, e o `serie.py` não para por esta change.

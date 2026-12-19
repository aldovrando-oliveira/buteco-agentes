## MODIFIED Requirements

### Requirement: O veredito da rodada segue a regra assimétrica e registra a CPU
O veredito de cada passo SHALL ser `APROVADA` quando o código de saída é 0, com qualquer CPU. Com código diferente de 0,
SHALL ser `REPROVADA (válida)` quando a CPU mínima da janela é 100, e `INCONCLUSIVA` quando fica abaixo de 100. A CPU de
toda amostra SHALL ficar em arquivo. Numa máquina sem a medida de CPU, a CPU SHALL ser registrada como `n/d`, e a
reprovação SHALL ser `INCONCLUSIVA`. Quem decide o que uma reprovação inconclusiva significa é a regra da change que usa o
roteiro, não o roteiro. Na F4d, por exemplo, toda reprovação conta.

O veredito SHALL trazer a contagem de ignorados quando ela for maior que 0, por exemplo `APROVADA (1 ignorado)` ou
`REPROVADA (válida; 2 ignorados)`. O `suite.sh` e o `rodada.sh` SHALL aceitar uma opção (`--ignorado-reprova`) em que
uma suíte com ignorado maior que 0 tem veredito `REPROVADA (válida; N ignorados)` e o passo sai com código diferente
de 0, mesmo com a saída da ferramenta 0 e com qualquer CPU. Sem a opção, o ignorado só aparece no veredito.

Cada veredito SHALL ter o próprio código de saída: 0 `APROVADA`, 6 `REPROVADA (válida)`, 7 reprovada pelo
`--ignorado-reprova` sem caso reprovado, 8 `INCONCLUSIVA` e 9 `VAZIA`; um build que falha SHALL sair com 10, e uma chamada
à VM que não responde, com 11. O `suite.sh` e o `rodada.sh` SHALL sair com o código mais grave dos passos, na precedência
6, 7, 9, 10, 11, 8, a mesma no `contagem.py pior`, no README, na `docs/development.md` e nos comentários dos roteiros. Dentro do mesmo passo, a reprovação
SHALL vencer o ignorado: com caso reprovado, o veredito SHALL seguir a regra assimétrica (6 com CPU 100, 8 sem ela)
mesmo com `--ignorado-reprova`, e o rótulo SHALL continuar mostrando os ignorados.

#### Scenario: Reprovação com CPU 100 do início ao fim
- **WHEN** o código de saída é diferente de 0 e toda amostra da janela tem CPU 100
- **THEN** o veredito é `REPROVADA (válida)`

#### Scenario: Reprovação com CPU estrangulada
- **WHEN** o código de saída é diferente de 0 e uma amostra da janela tem CPU abaixo de 100
- **THEN** o veredito é `INCONCLUSIVA`, e não `APROVADA` nem `REPROVADA (válida)`

#### Scenario: Máquina sem a medida de CPU
- **WHEN** o `suite.sh` roda onde não há `pmset` e a suíte reprova
- **THEN** a CPU fica `n/d` e o veredito é `INCONCLUSIVA`

#### Scenario: Aprovada com ignorado
- **WHEN** a suíte sai com 0, com um caso ignorado, sem a opção `--ignorado-reprova`
- **THEN** o veredito é `APROVADA (1 ignorado)`

#### Scenario: Ignorado com a opção da F4d
- **WHEN** a suíte sai com 0, com um caso ignorado, com a opção `--ignorado-reprova`
- **THEN** o veredito é `REPROVADA (válida; 1 ignorado)` e o passo sai com 7

#### Scenario: Suíte que reprovou e ignorado não se confundem
- **WHEN** um passo reprova com CPU 100 e outro só tem ignorado com a opção `--ignorado-reprova`
- **THEN** o primeiro sai com 6 e o segundo com 7, e a rodada com os dois sai com 6

#### Scenario: Ignorado e reprovado no mesmo passo
- **WHEN** um passo tem um caso ignorado e um caso reprovado, com CPU 100 do início ao fim, com a opção `--ignorado-reprova`
- **THEN** o veredito é `REPROVADA (válida; 1 ignorado)` e o passo sai com 6, não com 7
- **AND** com uma amostra abaixo de 100, o veredito é `INCONCLUSIVA (1 ignorado)` e o passo sai com 8

#### Scenario: VM que não responde na precedência
- **WHEN** o `contagem.py pior` recebe 11 junto com 8, com 10 ou com 6
- **THEN** devolve 11 com o 8, 10 com o 10 e 6 com o 6

## ADDED Requirements

### Requirement: Toda chamada à VM tem prazo, e a VM que não responde sai com 11
Toda chamada dos roteiros de `scripts/medicao/` à VM do Podman SHALL passar por um auxiliar único,
`scripts/medicao/vm.py`: o `podman machine ssh`, o `podman ps`, o `podman ps -a` e o encerramento do `podman events`, com prazo de
`MEDICAO_PRAZO_VM` segundos (30 por padrão) por chamada, e de `MEDICAO_PRAZO_EVENTS` segundos (10 por padrão) entre o
`kill` do `podman events` e o `kill -9`. O auxiliar SHALL funcionar sem o `timeout` do coreutils. Ao estourar o prazo,
SHALL encerrar o grupo de processos da chamada inteiro, sem deixar processo órfão. Uma chamada que estoura o prazo ou
sai com código diferente de 0 SHALL sair com 11, "VM não respondeu", e o motivo SHALL nomear a chamada e o prazo ou o
código. Uma chamada que não toca a VM, como o `podman machine inspect`, SHALL ficar sem prazo só com o motivo registrado
no design da change que a deixou de fora.

Um passo com uma chamada em 11 SHALL nunca sair `APROVADA`. Antes da suíte, a suíte SHALL não rodar. Depois dela, o
código do passo SHALL ser o mais grave entre o do veredito e o 11. O arquivo de estado e o `runner.log` SHALL registrar
"VM não respondeu" com a chamada. O `suite.sh` e o `rodada.sh` SHALL não seguir para o passo seguinte. O `podman ps -a`
da conferência de outro dono que falha ou não responde SHALL sair com 11 e SHALL nunca ser lido como VM vazia.

O `serie.py` SHALL parar na primeira rodada com 11, registrar `PARADA <rodada>: VM não respondeu (<chamada>)` e sair
com 11, sem contar a rodada como comparável. O `guarda.py` SHALL restaurar o arquivo do defeito como em qualquer
interrupção, registrar o motivo, não rodar a fase seguinte e sair com 11, e não com 1.

#### Scenario: ssh que não volta
- **WHEN** o `podman machine ssh` do acerto do relógio não responde dentro do prazo
- **THEN** o `suite.sh` sai com 11 logo depois do prazo, sem rodar a suíte, e o estado termina em `VM NÃO RESPONDEU`
- **AND** nem o `podman` nem o filho dele seguem vivos depois da saída

#### Scenario: podman events que não encerra
- **WHEN** o `podman events` ignora o `kill` no fim do passo
- **THEN** recebe `kill -9` depois do prazo de encerramento, o passo não sai `APROVADA` e o estado registra o motivo

#### Scenario: Conferência de outro dono que falha
- **WHEN** o `podman ps -a` da conferência de outro dono sai com erro ou não responde
- **THEN** o `rodada.sh` sai com 11 e não larga o passo como se a VM estivesse vazia

#### Scenario: Retrato depois parado com a suíte verde
- **WHEN** a suíte termina aprovada e o `free -m` do retrato depois não responde
- **THEN** o passo sai com 11, não com 0, e o `runner.log` registra a chamada

#### Scenario: Série e guarda com a VM parada
- **WHEN** o `rodada.sh` sai com 11 numa rodada da série ou do guarda
- **THEN** o `serie.py` e o `guarda.py` saem com 11 com o motivo no log, e o guarda deixa o arquivo restaurado com o
  sha256 original

#### Scenario: O teste do executor que não responde nunca trava
- **WHEN** o prazo é removido do auxiliar e o teste roda com um `podman` falso que dorme além do prazo
- **THEN** o teste reprova pelo prazo do próprio teste, sem travar a suíte `scripts`

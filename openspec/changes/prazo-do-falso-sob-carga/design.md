## Context

A #393 (`tempo-limite-chamadas-vm`) pôs prazo em toda chamada à VM do Podman, no `scripts/medicao/vm.py`, e testou os
roteiros com um `podman` falso em `sh` (`scripts/tests/test_medicao.py`). Os casos de ponta a ponta rodam juntos, no
`setUpClass` da classe `EmParalelo`: nove cenários, cada um com o seu `Cenario` (um diretório com `podman` e `pmset`
falsos, um worktree com uma suíte falsa, lock e `XDG_CACHE_HOME` próprios). Os prazos curtos vieram de uma medida, a
tabela "Folga medida" do design arquivado da #393, com o filho do `ssh` travado existindo em até 143 ms sob carga e o
prazo de 3 s.

Em 22/12/2026, no fechamento da #378, `test_chamar_ssh_que_nao_responde` reprovou em `:900` com 0 PIDs gravados.
Reprovou também na `main` sem a change. As duas rodadas tiveram CPU 100 e load de 1 min entre 5,7 e 7,4, logo depois de
suítes .NET (issue #406).

**Regras que valem:** prazo de teste vem de medida com a pior carga, com folga ≥ 5× o máximo (decisão da F4c2, #387;
memória "prazo de teste vem de medida"); correção pela causa, sem retry e sem prazo maior "por garantia"; guarda pela
convenção 15; nenhuma mudança no comportamento dos roteiros de produção, salvo se a causa estiver neles, e aí parar e
levar ao dono.

## Goals / Non-Goals

**Goals:**

- Tirar do caminho de cada prazo curto do teste o que não é do roteiro: a primeira execução de um arquivo recém-escrito.
- Todo prazo curto que depende de um processo falso começar com folga ≥ 5× o máximo medido com a pior carga.
- A asserção de que nada ficou vivo sempre olhando o processo que importa.

**Non-Goals:**

- Mudar `scripts/medicao/` (nenhum roteiro muda).
- Encurtar a suíte `scripts` (a duração é medida, não prometida).
- Mudar os prazos de produção dos cenários que respondem (30 s e 10 s, nunca esperados).

## Decisions

### D1. A causa, medida

**Mecanismo:** a primeira execução de um arquivo executável recém-escrito, no macOS, passa por uma verificação do
sistema antes de rodar.

- **Isolado, 30 vezes, CPU 100**, script `sh` de duas linhas escrito na hora: 1ª execução com mínimo 237 ms, mediana
  254 ms e máximo 319 ms; 2ª execução do mesmo arquivo com mínimo 6 ms, mediana 6 ms e máximo 8 ms. O arquivo com o
  mesmo conteúdo, escrito noutro caminho, paga de novo: a verificação é por arquivo.
  (`~/.cache/buteco-agents/prazo-do-falso-sob-carga/medida/primeira-execucao.txt`.)
- **Durante os disparos com falsos recém-escritos**, o `XprotectService` do macOS chegou a 120,6% de CPU
  (`medida/xprotect-retratos.txt`).
- **No teste**, cada `Cenario` escreve o seu `podman` e o seu `pmset`, e os nove cenários executam os seus ao mesmo
  tempo: são 18 arquivos novos na fila de uma vez.
- **O prazo do `vm.py chamar` conta do `Popen` do falso** (`vm.py`, `rodar`). A espera da verificação entra no prazo.

**Medida nos nove cenários juntos**, pelo `rascunhos/medir_partida.py` (D2). O valor é o tempo do disparo do cenário
até o processo do caso gravar o PID, com os prazos curtos trocados por 60 s para ninguém ser morto antes.

| | Sem carga, frios | Sem carga, aquecidos | Com carga, frios | Com carga, aquecidos |
|---|---|---|---|---|
| `ssh_travado`: o `podman` falso | 1,035 / 1,154 / **1,632** | 0,113 / 0,117 / **0,163** | 1,031 / 1,124 / **2,933** | 0,115 / 0,121 / **0,288** |
| `ssh_travado`: o `sleep` filho | 1,047 / 1,166 / **1,645** | 0,127 / 0,134 / **0,197** | 1,042 / 1,133 / **2,960** | 0,131 / 0,138 / **0,355** |
| `suite_dorme`: o `sh -c` | 0,086 / 0,096 / **0,208** | 0,102 / 0,108 / **0,155** | 0,088 / 0,096 / **0,143** | 0,106 / 0,113 / **0,292** |

Segundos, mínimo / mediana / **máximo**, 30 disparos válidos em cada coluna (as tabelas completas, com p90 e p95, estão
em `rascunhos/analise.md`). "Frios" são os falsos como o teste os cria; "aquecidos" são os mesmos, executados uma vez
antes do disparo. O `suite_dorme` não muda com o aquecimento: o `sh` e o `vm.py` já existiam antes.

**Conclusão:** com carga, o filho do `ssh` levou até 2,960 s, contra o prazo de 3 s. Aquecido, levou até 0,355 s. A
causa da #406 é a verificação da primeira execução dentro do prazo. A carga só aumenta a fila.

**Não está num roteiro de produção.** O `podman` de verdade não é um arquivo recém-escrito a cada chamada, e o prazo
contando do `Popen` é o comportamento certo para a VM. Nenhum roteiro muda.

### D2. A carga, o protocolo e o que deu errado no caminho

**A condição pedida:** load de 1 min entre 6 e 7,5, com o `CPU_Speed_Limit` em 100, a das duas ocorrências.

- **1ª tentativa, laços cheios:** 5 processos `python3` em laço ocupado levaram o load a 6,2, mas a CPU caiu para 65–69
  em menos de um minuto. Descartada.
- **2ª tentativa, ciclo fixo:** 12 processos a 30% (30 ms ocupados, 70 ms parados) seguraram a faixa por 2 minutos na
  calibração. Somados à própria medida, porém, levaram a CPU a 62–76: **nenhum disparo dessa série valeu**, e as 10
  rodadas de reprodução dela (todas verdes) tiveram CPU mínima de 62 a 74. Ficam registradas e não contam.
- **A carga usada, regulada** (`rascunhos/carga_regulada.py`): trabalhadores a 30%, com um a mais ou a menos a cada 5 s
  para manter o load entre 6,3 e 7,2. Com a CPU abaixo de 100, todos param até ela voltar. O log de cada leitura está em
  `medida/carga-regulada*.log`.
- **Cada disparo só larga** com CPU 100 e load entre 6 e 7,5, e **só conta** se terminar com CPU 100. A medida repete
  até 30 válidos, no máximo 90 tentativas. Com carga: frios 30 de 30, aquecidos 30 de 32, originais 30 de 31. Sem
  carga, não há carga artificial; o load fica entre 3,7 e 15,9, só da própria medida.

**Um incidente na carga, corrigido:** o regulador, encerrado com `kill`, não passava pelo `finally`, e os trabalhadores
dele ficaram órfãos. Os da 1ª série seguiram durante a série aquecida com carga, e os da 2ª pararam a medida seguinte
(load 9, CPU 67, nenhum disparo largou). Foram encerrados pelo PID e pela linha de comando. O regulador passou a tratar
o TERM e a dar vida limitada a cada trabalhador, e a última série terminou com zero trabalhadores vivos. Os disparos da
série aquecida contam pelos mesmos critérios (CPU 100 e load na faixa medidos em cada um); a carga deles veio do
regulador e dos órfãos juntos.

**Reprodução, com a carga regulada:**

- 9 rodadas da suíte `scripts` pelo `scripts/medicao/suite.sh --ignorado-reprova`, cada uma largando na faixa: **9 de 9
  com código 0, 90/90**. Uma 10ª não largou (a carga saiu da faixa por 180 s). Só 2 delas tiveram CPU 100 do início ao
  fim; as outras ficaram com mínimo de 81 a 97. Verde conta mesmo assim.
- 30 disparos dos nove cenários com os prazos do teste (o modo "original"): em todos, o processo de cada caso gravou o
  PID, e os códigos foram os esperados (11 e 12).
- **A falha não reproduziu.** O que reproduz é a folga quase nula (D1). As duas ocorrências vieram logo depois de
  suítes .NET, que escrevem centenas de binários novos e ocupam a mesma verificação. A carga de CPU sintética não imita
  isso. É hipótese, não testada nesta proposta.

### D3. O levantamento

Todo caso de `scripts/tests/` com prazo curto, os `MEDICAO_*` reduzidos para teste incluídos.

| Caso | Prazo | O que depende de o processo ter começado | Asserção afetada | Medida (máx., com carga) | Situação |
|---|---|---|---|---|---|
| `EmParalelo.test_chamar_ssh_que_nao_responde` (`:896`) | `MEDICAO_PRAZO_VM` = 3 s (`PRAZO_SSH_PARALELO`), do `Popen` do falso no `vm.py chamar` | o `podman` falso gravar o PID e criar o `sleep` filho, que grava o dele | `:900`, `len(pids) >= 2`, que reprova; `:901`, `vivos() == []`, que fica sem objeto com 0 PIDs | frio 2,960 s; aquecido 0,355 s | **a causa da #406** |
| `EmParalelo.test_rodada_nao_segue_depois_do_limite` (`:884`) | `MEDICAO_LIMITE_SUITE` = 0,5 s (`PRAZO_NUNCA_TERMINA`), do `Popen` da suíte no `vm.py suite` | a suíte falsa (`python3 -m unittest`) gravar o PID | `:893`, `vivos() == []`: sem o PID da suíte, passa sem olhar a suíte | ≤ 0,414 s aquecido, ≤ 0,315 s frio (teto: da última chamada ao `podman` antes do passo) | folga de 1,2×; asserção que pode ficar sem objeto, sem reprovar |
| `EmParalelo.test_suite_que_nao_termina` (`:903`) | limite do `vm.py suite` = 0,5 s | o `sh -c` gravar o PID | `:907`, `vivos() == []` | 0,292 s | folga de 1,7×; idem |
| `EmParalelo.test_podman_events_ignora_o_term` (`:909`) | `MEDICAO_PRAZO_EVENTS` = 0,5 s; `MEDICAO_ESPERA_EVENTS` = 2 s | o `podman events` falso instalar o `trap` do TERM antes do TERM | `:911` a `:917` (o código 11 e a mensagem do KILL) | o `trap` veio antes de a suíte partir em 60 de 60 (0,145 a 0,333 s antes), e o TERM só sai no fim da suíte mais 2 s | não depende; fica |
| `VmPy.test_encerrar_events_que_ignora_o_term` (`:770`) | `MEDICAO_PRAZO_EVENTS` = 0,5 s | o falso gravar o PID (o `trap` já instalado) | — | espera o PID antes de chamar o `vm.py`, até 20 s | já separa "começou" de "estourou"; é o modelo |

Fora da tabela, porque nenhum prazo curto depende de partida:

- `VmPy.test_prazo_invalido`: nada roda;
- os cenários que respondem: prazos de produção (30 e 10 s), nunca esperados; a #393 mediu 2,9 s com carga, folga de 10×;
- o `Cenario.vivos`: espera até 3 s o fim, não o começo;
- `PRAZO_DO_TESTE` (20 s): só o teto de cada caso;
- `AMOSTRA` = 0,2: o amostrador, sem asserção;
- o `Guarda`, com `timeout=120`;
- `test_selecionar_testes.py`: sem prazo nem processo falso.

As linhas são de `537a3d9`. A ordem das chamadas, nos dois cenários do `suite.sh`, é
`ssh-relogio → ssh-date → ps → events → suite` (`rascunhos/analise-marcas.md`).

### D4. A correção, por caso

**1. O `ssh` travado: os falsos escritos e aquecidos uma vez por processo de teste.**

- Uma função do módulo cria, na primeira chamada, um diretório temporário com o `podman` e o `pmset` falsos. Executa
  cada um uma vez (`podman machine inspect`, que não mexe nos contadores, e `pmset -g therm`) e devolve o diretório. O
  diretório é removido no fim do processo.
- O `Cenario` deixa de escrever os falsos: o `PATH` dele fica `<bin próprio>:<falsos>:<PATH>`. O `bin` próprio continua,
  vazio, para o `npm` falso do `PassoFrontend`. O `FALSO_DIR` continua por cenário, e com ele os contadores, os PIDs, o
  `FALSO_TRAVA` e o `FALSO_FALHA`: o falso já lê tudo do ambiente.
- **O prazo de 3 s fica:** é 8,4× o máximo aquecido com carga (0,355 s).
- As asserções `:899` a `:901` não mudam.

Alternativas recusadas:

- **prazo ≥ 5× o máximo frio (15 s):** mantém a causa, alonga a janela paralela, e o máximo frio não tem teto, porque
  depende da fila da verificação;
- **repetir o caso:** retry;
- **separar "começou" de "estourou" no próprio caso:** o prazo começa dentro do `vm.py`, no `Popen` do falso, e a
  separação exigiria mudar o roteiro de produção, que não tem defeito;
- **aquecer por cenário:** paga a verificação 9 vezes em série antes do disparo (mediana medida de 0,55 s por cenário,
  máximo de 3,3 s) e não tira o arquivo novo do caminho dos `Falsos`.

**2. As duas suítes que dormem: "começou" vira asserção, e o limite sai da medida.**

- A suíte falsa (`CASO_FALSO`) e o `sh -c` do `suite_dorme` gravam o PID também em `$FALSO_DIR/suite`, além de `pids`.
- `test_rodada_nao_segue_depois_do_limite` e `test_suite_que_nao_termina` passam a exigir um PID em `suite` antes de
  exigir `vivos() == []`, com a mensagem "a suíte falsa não chegou a partir". O `vivos()` continua olhando todos os PIDs:
  a asserção de que nada fica vivo não muda, e passa a ter sempre o processo da suíte no que olha.
- **O limite desses dois cenários sai da medida feita depois do aquecimento dos falsos** (decisão do dono, 22/12/2026):
  o tempo do `vm.py suite` até a suíte falsa gravar o PID, 30 disparos sem carga e 30 com carga, no arranjo novo. O
  limite fica em ≥ 5× o máximo medido, numa constante nova (`PRAZO_SUITE_QUE_DORME`). **Os 0,5 s de hoje ficam se
  tiverem essa folga** (máximo ≤ 0,1 s). A medida da proposta não basta para decidir: o teto de 0,414 s do `limite`
  contava desde a última chamada ao `podman` antes do passo, e não do `vm.py suite`. Por isso o apply mede o trecho
  direto: um cenário a mais, só na medida, com o `vm.py suite` e a suíte falsa do `scripts` (`python3 -B -m unittest`),
  como o `suite.sh` a chama.
- O `PRAZO_NUNCA_TERMINA` (0,5 s) fica para o `podman events`, que nunca termina e não depende de partida.
- Se o limite mudar, as asserções que citam o valor (`LIMITE ESTOURADO (0.5 s; …`, `LIMITE ESTOURADO: scripts
  (0.5 s)`) passam a citar o novo.

Alternativas recusadas:

- **só subir o limite:** o caso continuaria podendo passar sem a suíte, sem ninguém ver;
- **só a asserção, com 0,5 s:** transforma o ponto cego em intermitência nova, com folga de 1,2×.

**3. O `podman events` e o `VmPy`: nada.** A medida da D3 mostra que não dependem.

**4. Os comentários dos prazos** no topo do arquivo citam esta medida no lugar da da #393 para o `ssh` e para a suíte
que dorme. O texto da #393 sobre o soluço de 2,9 s fica.

### D5. Os guardas

`scripts/medicao/guarda.py`, executor `unittest`, filtro pelo nome do caso, um por vez, 3/3 com o defeito e 3/3
revertido. A tabela em JSON fica em `rascunhos/guardas.json`.

| Id | Defeito | Arquivo | Caso que deve reprovar |
|---|---|---|---|
| g1 | `chamar` com limite 10⁶ s (o g1 da #393) | `scripts/medicao/vm.py` | `test_chamar_ssh_que_nao_responde` ("travou") |
| g2 | `terminate`/`kill` no filho em vez do grupo (o g2 da #393) | `scripts/medicao/vm.py` | `test_chamar_ssh_que_nao_responde` (o `sleep` órfão) |
| g3 | no estouro do `vm.py suite`, nada é encerrado: o `rodar` devolve `None` sem o `encerrar_grupo` | `scripts/medicao/vm.py` | `test_suite_que_nao_termina` e `test_rodada_nao_segue_depois_do_limite` (a suíte viva, ou "travou" pelo pipe) |
| g4 | a suíte falsa não grava o PID em `suite` | `scripts/tests/test_medicao.py` (o `CASO_FALSO`) | `test_rodada_nao_segue_depois_do_limite` ("a suíte falsa não chegou a partir") |

- **O g3 só é determinístico com a asserção nova:** hoje, se a suíte não gravou o PID, o processo vivo não aparece no
  `vivos()`.
- **O g4 prova que a asserção nova olha o que diz.**
- **A troca dos falsos (D4.1) não tem guarda por defeito.** Voltar a escrevê-los por cenário torna a falha possível, e
  não certa. A prova é a medida repetida depois da correção: 30 disparos com carga, máximo do filho do `ssh` abaixo de
  0,6 s, que é 1/5 do prazo.

### D6. A duração

**Hoje:** 38,6 a 41,2 s, em 6 rodadas sem carga artificial e com CPU 100 (as da discriminação da #378, na `main` e na
change). Com a carga regulada, 29,9 a 35,7 s em 8 rodadas. É mais curto, mas com CPU menor em 6 delas, então não serve
de comparação.

**O apply mede antes e depois**, pelo `suite.sh`, 3 rodadas sem carga e as 10 com carga do "Pronto quando", e registra
os dois lados. Não há promessa:

- os nove cenários deixam de esperar a verificação, até ~1,5 s cada quando enfileirados;
- os dois que dormem ganham o que a medida pedir de limite (D4.2), dentro de uma janela paralela de ~8 s.

### D7. O fechamento

Pelo `scripts/medicao/suite.sh --ignorado-reprova`, a suíte `scripts`:

- **3 rodadas sem carga**, código 0;
- **10 rodadas com a carga regulada**, cada uma largando com CPU 100 e load entre 6 e 7,5, e contando só com CPU 100 do
  início ao fim. Rodadas com CPU abaixo de 100 não contam, e a série segue até ter 10 válidas, no máximo 30 tentativas.
  Uma reprovação com CPU 100 é falha da change.
- **As rodadas depois do build do `apps/api`** (decisão do dono, 22/12/2026), que recriam a condição real das duas
  ocorrências: binários novos, com o XProtect ocupado. Cada rodada é o `rodada.sh --ignorado-reprova` com
  `build-api scripts`, num worktree com os `bin/` e `obj/` do `apps/api`, de `libs/` e de `tests/Shared` apagados antes
  (`git clean -fdX` nesses diretórios). Assim o build escreve tudo de novo, e a suíte `scripts` larga logo em seguida,
  depois da espera de CPU e load do próprio `suite.sh`. Durante a rodada, um amostrador grava a cada 2 s o load, a CPU
  e o `%CPU` do `XprotectService`.
  - **antes da correção**, 5 rodadas no worktree de baseline `.claude/worktrees/406-baseline` (em `537a3d9`). Se
    reproduzir, é a discriminação; se não, fica registrado;
  - **depois da correção**, 5 rodadas no worktree da change, todas com código 0.

A medida da D1 é repetida no worktree da change, 30 disparos sem carga e 30 com carga, com os falsos aquecidos pela
própria correção, sem o aquecimento do roteiro de medida. Ela dá o filho do `ssh` e a suíte falsa dos dois cenários que
dormem (D4.2).

## Árvore dos arquivos tocados

```
scripts/tests/test_medicao.py          os falsos uma vez por processo, o Cenario, a suíte falsa, PRAZO_SUITE_QUE_DORME (da medida),
                                       as asserções novas, os comentários dos prazos
openspec/specs/test-measurement-scripts/spec.md   no archive, pelo sync
```

Nada em `scripts/medicao/`, em `apps/` nem em `libs/`.

## Risks / Trade-offs

- **[O aquecimento não pegar em outra máquina ou versão do macOS]** → a verificação é do Mac, e o protocolo de medida
  fica em `rascunhos/`. Fora do Mac, o aquecimento não custa nada e não muda nada.
- **[Um caso dos `Falsos` depender de o `podman` ser um arquivo do próprio cenário]** → o falso só lê `FALSO_DIR`,
  `FALSO_TRAVA` e `FALSO_FALHA` do ambiente. O apply confere caso a caso e roda a suíte inteira.
- **[Um limite maior alongar a janela paralela]** → só sobe se a medida pedir, e a duração é medida (D6).
- **[A falha voltar por outra fila]**, por exemplo a dos binários de um build .NET (D2) → a correção tira a verificação
  do caminho de qualquer prazo curto, venha a fila de onde vier.

## Migration Plan

Só teste. Reverter é reverter o commit.

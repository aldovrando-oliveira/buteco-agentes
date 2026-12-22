**Issue:** #406. O caso é da change `tempo-limite-chamadas-vm` (#393); a falha apareceu no fechamento da #378. Usa os
roteiros de `scripts/medicao/`.

## Why

`EmParalelo.test_chamar_ssh_que_nao_responde` (`scripts/tests/test_medicao.py:896`) reprovou duas vezes, com CPU 100:
`AssertionError: 0 not greater than or equal to 2 : o podman falso e o filho dele` (`:900`). Uma vez foi no fechamento da
#378 e outra na `main`, sem a change.

**A causa foi medida, e está no arranjo do teste, não no roteiro** (design, D1):

- **Cada `Cenario` escreve um `podman` e um `pmset` falsos novos**, e os 9 cenários do `EmParalelo` executam os seus ao
  mesmo tempo.
- **A primeira execução de um arquivo executável recém-escrito custa 237 a 319 ms** no Mac (mediana 254 ms, 30 vezes).
  A segunda, do mesmo arquivo, custa 6 a 8 ms. Durante os disparos, o `XprotectService` do macOS chegou a 120,6% de CPU.
- **O prazo do `vm.py chamar` conta a partir do `Popen` do falso**, então esse custo entra no prazo de 3 s.

Medida nos 9 cenários juntos, o tempo do disparo até o filho do `ssh` falso gravar o PID:

| Condição (30 disparos válidos cada) | Falsos como hoje (recém-escritos) | Falsos já executados uma vez |
|---|---|---|
| Sem carga artificial | mediana 1,166 s, máx. 1,645 s | mediana 0,134 s, máx. 0,197 s |
| Carga com load de 6 a 7,5 e CPU 100 | mediana 1,133 s, **máx. 2,960 s** | mediana 0,138 s, **máx. 0,355 s** |

Com carga, o máximo de hoje fica 40 ms abaixo do prazo de 3 s: a folga é praticamente nula. A #393 mediu 143 ms nesse
trecho, sob a carga dos próprios cenários. O registro dela não diz de onde a contagem partia nem se os falsos eram
recém-escritos, e os números desta change não se comparam com os dela.

O levantamento achou mais dois casos com prazo curto que dependem de um processo começar, e a medida mostrou um problema
diferente neles. **A asserção de que nada ficou vivo pode passar sem olhar o processo da suíte**, sem reprovar nunca. Em
`test_rodada_nao_segue_depois_do_limite` e `test_suite_que_nao_termina`, a suíte falsa tem de gravar o PID antes de o
limite de 0,5 s a matar. A medida deu até 0,414 s e 0,292 s, uma folga de 1,2× e 1,7×. Se ela não gravar a tempo, o
caso passa sem ter conferido a suíte.

**Reprodução:** com a carga, a falha **não reproduziu**: 0 em 60 disparos com os prazos do teste e 0 em 9 rodadas da
suíte pelo `suite.sh` (D2). A medida mostra a folga quase nula, mas não a falha. Por isso a prova desta change é a medida
depois da correção, além dos guardas.

## What Changes

**Nenhum roteiro de `scripts/medicao/` muda.** A causa está no teste (D1). Só muda `scripts/tests/test_medicao.py`.

| Caso | O que muda | Por quê |
|---|---|---|
| `test_chamar_ssh_que_nao_responde` | **Os falsos são escritos uma vez por processo de teste e executados uma vez antes de qualquer cenário**; cada `Cenario` só aponta o `PATH` para eles. O prazo de 3 s fica | é a causa. Com os falsos já executados, o máximo com carga é 0,355 s, e 3 s dá 8,4×. As asserções `:900` e `:901` ficam como estão |
| `test_rodada_nao_segue_depois_do_limite` e `test_suite_que_nao_termina` | **"A suíte começou" vira asserção própria**: a suíte falsa grava o PID também num arquivo só dela, e o caso exige esse PID antes de exigir que nada ficou vivo. O limite desses dois cenários **sai da medida feita depois do aquecimento dos falsos**, com e sem carga: ≥ 5× o máximo medido; os 0,5 s de hoje ficam se tiverem essa folga (decisão do dono, 22/12/2026) | sem isso, a asserção de órfão pode olhar uma lista sem a suíte. Ela não afrouxa: passa a olhar sempre o processo que importa |
| `test_podman_events_ignora_o_term` | nada | em 60 de 60 disparos, o `trap` do falso foi instalado antes de a suíte partir, e o TERM só chega no fim da suíte mais 2 s. Não depende de partida dentro do prazo |
| `test_encerrar_events_que_ignora_o_term` (`VmPy`) | nada | já separa as duas coisas: espera o falso gravar o PID antes de chamar o `vm.py` com o prazo de 0,5 s |

- **Os comentários dos prazos** no topo do arquivo passam a citar a medida desta change.
- **Guardas** pelo `scripts/medicao/guarda.py`, executor `unittest` (D5):
  - **g1 e g2 da #393** no `ssh` travado (o `vm.py chamar` sem prazo; o encerramento só do filho, não do grupo)
    continuam reprovando o caso;
  - **um guarda novo para os dois casos da suíte que dorme:** o `vm.py suite` que, no estouro, não encerra o grupo.
- **A correção da causa não tem guarda por defeito reintroduzido.** Voltar aos falsos recém-escritos torna a falha
  possível, e não certa. A prova é a medida repetida depois da correção: 30 disparos com carga, com o máximo do filho do
  `ssh` abaixo de 0,6 s (1/5 do prazo).

## Efeito na duração da suíte `scripts`

Hoje a suíte leva de 38,6 a 41,2 s com CPU 100, em 6 rodadas sem carga artificial (D6). A correção mexe em duas direções:
- **diminui:** cada cenário deixa de pagar a primeira execução (0,25 s isolada, e até ~1,5 s quando as nove se
  enfileiram);
- **pode aumentar:** se a medida pedir um limite maior para os dois cenários da suíte que dorme, dentro da janela
  paralela de ~8 s.

Sem promessa. O apply mede antes e depois pelo mesmo protocolo e registra.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-measurement-scripts`: requisito novo, "O teste dos roteiros não depende de o processo falso partir dentro de um
  prazo curto". Os falsos executados antes do primeiro cenário; todo prazo curto com folga ≥ 5× o máximo medido com a
  pior carga; e a asserção de órfão olhando um processo que comprovadamente partiu.

## Impact

- **`scripts/tests/test_medicao.py`:** o `Cenario`, a criação e o aquecimento dos falsos, a suíte falsa (`CASO_FALSO` e o
  `sh -c` da suíte que dorme), dois prazos, duas asserções novas e os comentários dos prazos.
- **`scripts/medicao/`:** nenhuma mudança. Se o apply achar a causa num roteiro, para e traz ao dono.
- **Docs:** no archive, `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`.
- **Pronto quando:**
  - a suíte `scripts` pelo `scripts/medicao/suite.sh --ignorado-reprova` sai com código 0 em 3 rodadas sem carga e em
    10 rodadas com a carga da D2 (load de 6 a 7,5 e CPU 100 do início ao fim de cada uma), e nas rodadas logo depois
    de um build limpo do `apps/api` (D7), a condição real das duas ocorrências;
  - a medida repetida depois da correção dá, nos 30 disparos sem carga e nos 30 com carga, o filho do `ssh` abaixo de
    0,6 s (1/5 do prazo) e a suíte falsa de cada cenário que dorme abaixo de 1/5 do limite fixado;
  - os guardas (D5) estão provados;
  - o PR leva `Closes #406`.

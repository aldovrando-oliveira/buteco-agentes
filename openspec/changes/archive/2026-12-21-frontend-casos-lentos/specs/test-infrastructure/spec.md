## ADDED Requirements

### Requirement: Caso do frontend cabe no prazo com folga medida
Os prazos da suíte do `apps/frontend` SHALL sair de medida com a pior CPU observada. São três: o `testTimeout`, o
`hookTimeout` e o `asyncUtilTimeout`.

- **O `testTimeout`:** SHALL ter pelo menos 5× o maior caso medido nas rodadas da suíte inteira, com a CPU mínima de
  cada rodada registrada.
- **O `hookTimeout`:** SHALL ser fixado no `vite.config.ts`, e não herdado do padrão do Vitest.
- **O `asyncUtilTimeout`:** SHALL ter pelo menos 5× a maior espera única medida, e SHALL ficar menor que o
  `testTimeout`.
- **A origem:** cada valor SHALL ter a origem registrada junto dele: o máximo medido, a CPU e a folga.
- **O caso lento:** SHALL ser encurtado pela causa medida antes de o prazo aumentar. A correção não SHALL mudar o que
  o caso afirma nem o nome dele, e não SHALL tocar o código de produção.
- **O defeito que o caso acelerado protege:** SHALL continuar reprovando o caso, provado pelo
  `scripts/medicao/guarda.py` com 3 de 3 rodadas.

#### Scenario: Caso que trava reprova pelo prazo, com o nome
- **WHEN** um caso espera uma promessa que nunca se resolve
- **THEN** ele reprova com `Test timed out in <testTimeout>ms` e com o nome dele na saída, e os outros casos da suíte
  aprovam

#### Scenario: Espera que nunca acha reprova antes do prazo do caso
- **WHEN** um `findBy` procura um elemento que nunca aparece
- **THEN** o caso reprova com `Unable to find`, numa duração menor que o `testTimeout`

#### Scenario: Digitação trocada por colagem ainda pega o envio errado
- **WHEN** um caso passa a colar o texto de um campo em vez de digitá-lo, e o envio do formulário perde esse campo
- **THEN** o caso reprova

#### Scenario: Novas tentativas sem espera, com o mesmo comportamento afirmado
- **WHEN** o caso da #226 roda com as três tentativas do React Query e sem espera entre elas
- **THEN** o aviso de listagem indisponível só aparece depois das tentativas, como antes, e o caso não precisa de
  prazo próprio

### Requirement: Toda rodada do frontend lista os casos mais lentos
Toda rodada da suíte do `apps/frontend` SHALL terminar com um relatório que lista os 10 casos mais lentos, com a
duração, o arquivo e o nome. O relatório SHALL listar também todo caso acima de 1/5 do `testTimeout`, numa linha de
`AVISO`. O limite SHALL ser lido da configuração resolvida. O aviso não SHALL reprovar a rodada.

#### Scenario: Caso acima de 1/5 do prazo
- **WHEN** um caso leva mais de 1/5 do `testTimeout`
- **THEN** o relatório o lista numa linha de `AVISO`, e o código de saída da rodada não muda por isso

#### Scenario: Nenhum caso acima do limite
- **WHEN** todo caso fica abaixo de 1/5 do `testTimeout`
- **THEN** o relatório lista só os 10 mais lentos, sem linha de `AVISO`

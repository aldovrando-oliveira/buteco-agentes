## ADDED Requirements

### Requirement: O passo frontend guarda o relatório dos lentos
O passo `frontend` do `suite.sh` SHALL rodar a suíte com o reporter dos casos mais lentos, quando ele existe no
worktree. Ele SHALL gravar o bloco do relatório em `frontend-lentos.txt` e SHALL escrever no estado uma linha
`lentos:` com o maior caso e o número de casos acima de 1/5 do `testTimeout`. Num worktree sem o reporter, o passo
SHALL rodar como antes, e a linha SHALL dizer que o reporter não existe ali.

#### Scenario: Worktree com o reporter
- **WHEN** o passo `frontend` roda num worktree que tem `apps/frontend/src/test/slowestCasesReporter.ts`
- **THEN** a saída tem o `frontend-lentos.txt`, e o estado tem a linha `lentos:` com o maior caso

#### Scenario: Baseline anterior ao reporter
- **WHEN** o passo `frontend` roda num worktree sem o reporter
- **THEN** a suíte roda com os reporters de antes, o veredito não muda, e a linha diz `lentos: sem o reporter neste
  worktree`

### Requirement: O guarda roda no frontend
O `suite.sh` SHALL aceitar o passo `filt-frontend`, que roda o Vitest só nos arquivos de teste do `FILTRO`. O
`guarda.py` SHALL rodar um defeito com a suíte `frontend` sem build, lendo o JUnit. Um caso da tabela SHALL casar com o
começo do último segmento do nome do JUnit (`<arquivo> > <describe> > <caso>`).

#### Scenario: Guarda do frontend
- **WHEN** a tabela do guarda tem um defeito com a suíte `frontend` e o arquivo de teste no `filtro`
- **THEN** cada rodada roda só aquele arquivo, nenhum build é chamado, e o veredito sai dos casos nomeados no JUnit

#### Scenario: Build do frontend
- **WHEN** o `suite.sh` recebe o passo `build-frontend`
- **THEN** sai com 2, nomeando o passo

### Requirement: A comparação por nome lê também o JUnit do Vitest
O `compare-trx.py` SHALL comparar dois `.trx` ou dois JUnit do Vitest, como multiconjunto de nome e resultado. No
JUnit, o nome SHALL ser `<arquivo> > <caso>`, e o resultado SHALL vir no vocabulário do `.trx` (Passed, Failed e
NotExecuted). Dois arquivos de formatos diferentes SHALL sair com 2.

#### Scenario: Caso sumido de outro arquivo do JUnit
- **WHEN** um caso do segundo arquivo de teste do JUnit da baseline não está no JUnit do fechamento
- **THEN** a comparação o lista como sem par, com o nome do arquivo e o resultado

#### Scenario: Formatos misturados
- **WHEN** a baseline é um `.trx` e o fechamento é um JUnit
- **THEN** a comparação sai com 2, dizendo que os formatos são diferentes

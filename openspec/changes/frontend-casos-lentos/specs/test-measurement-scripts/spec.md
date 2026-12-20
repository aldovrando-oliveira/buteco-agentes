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

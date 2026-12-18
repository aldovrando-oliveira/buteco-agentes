**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/inbox-logica-pura-fora-do-conteiner/`, com a baseline, os guardas e o fechamento.
- **Rascunhos** (fora do git): `openspec/changes/inbox-logica-pura-fora-do-conteiner/rascunhos/`, com a tabela JSON dos
  guardas. Antes de remover o worktree, vão para `~/.cache/buteco-agents/inbox-logica-pura-fora-do-conteiner/rascunhos/`.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez.
  Nenhum `dotnet test` direto. **Nada é editado, nem sync/archive, num worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz o app:**
  - "(inbox)" só muda testes do `apps/inbox`;
  - "(tests)" só muda `tests/CrossAppTaskStoreCompatibility.Tests`;
  - "(docs)" só muda documentação;
  - "(repo)" é registro ou conferência.
- **Nenhuma tarefa muda código de produção.** Os guardas mexem em produção (`apps/inbox/src`, `apps/workers/src`) e na
  fixture (g3) só durante a rodada, com restauração pelo `guarda.py`.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F4a1 (18/12/2026):
  - o PR #392 está mesclado em `b4d690e`;
  - a branch estava contida na `origin/main`, local e remota;
  - o único arquivo fora do git, o `rascunhos/guardas.json` da F4a1, foi copiado para
    `~/.cache/buteco-agents/api-logica-pura-fora-do-conteiner/rascunhos/`;
  - os worktrees `.claude/worktrees/api-logica-pura-fora-do-conteiner` e `.claude/worktrees/385-baseline` foram
    removidos;
  - a branch local foi apagada com `-d`, e a remota `test/385-api-logica-pura-fora-do-conteiner` também.
- [x] 0.2 (repo) A branch é `test/386-inbox-logica-pura-fora-do-conteiner`, no worktree
  `.claude/worktrees/inbox-logica-pura-fora-do-conteiner`, sobre `b4d690e` (= `origin/main`). O worktree de baseline é
  `.claude/worktrees/386-baseline`, destacado em `b4d690e`. O primeiro commit troca, no `02`, a "sub-issue nova" pela
  #393.
- [x] 0.3 (repo) Baseline no worktree de baseline: `scripts/medicao/suite.sh --ignorado-reprova <386-baseline>
  <saida>/baseline build-inbox inbox build-rt-crossapp rt-crossapp`, e o `nomes-trx.py` em `nomes.txt`.
  - **Feito (18/12/2026, `b4d690e`):** código 0.
    - `inbox`: `APROVADA`, `contagem: total 371 aprovados 371 reprovados 0 ignorados 0`, 36,6 s, 1 `postgres:18`,
      CPU 100/100.
    - `rt-crossapp`: `APROVADA`, `contagem: total 27 aprovados 27 reprovados 0 ignorados 0`, 22,2 s, 1
      `pgvector:pg18`, CPU 100/100.
    - O `nomes.txt` tem 398 resultados, 14 deles desta fatia.
- [x] 0.4 (repo) Conferência da frente das Ferramentas (D10 da #352): a frente fechou com a #349 (fechada). O
  `apps/inbox` não tem classe `[MCP]`. No `rt-crossapp`, a `HttpToolCrossAppCompatibilityTests` é `[MCP]` e não muda:
  não divide fixture nem classe com a `EnabledLlmModelsCrossAppCompatibilityTests`.
- [x] 0.5 (repo) Revisão da proposta pelo dono (18/12/2026), aprovada em `3508b6d` com três decisões:
  - desvio 1 aprovado: o caso do espelho fica na classe, que perde o `IAsyncLifetime` (D4);
  - desvio 2 aprovado em parte: o g3 em código de teste fica. Os guardas das três `[conc]` das fixtures alteradas são
    repetidos com a opção desligada, com os defeitos da F3 conferidos contra a `main` (D5, c1 a c4 e c6);
  - `rt-inbox` (#176): uma reprovação vai para o `02` e para a #176, e a repetição só vale porque a change não o toca
    (D6).
- [x] 0.6 (repo) Imediatamente antes do apply, conferir os PRs abertos, as branches e os worktrees. Se a `main`
  avançou: merge (não rebase), e as linhas da tabela da D5 conferidas de novo.
  - **Feito (18/12/2026):** nenhum PR aberto; `origin/main` = `b4d690e`, sem merge.

## 1. Host real sem banco (inbox)

- [x] 1.1 `Support/NoDatabase.cs` com o endereço que recusa conexão (D1).
- [x] 1.2 `IssuerTokenFactory` recebe a connection string, e o construtor de hoje repassa a do banco da classe (D1).
  Conferir pela compilação que a `IssuerTokenValidationTests` e a `IssuerKeysLifecycleTests` não mudam.
- [x] 1.3 `IssuerTokenSchemeSelectionTests` sem `IClassFixture`, com a factory sobre `NoDatabase` (D1).
- [x] 1.4 `IssuerTokenStartupValidationTests` sem `IClassFixture`, com o `WithIssuer_…` sobre `NoDatabase` (D2).

## 2. Fixtures sem banco para a espera das chaves (inbox)

- [x] 2.1 `WithoutDatabase` e `PrepareDatabaseAsync` nas três fixtures, com a espera numa linha só (D3). Conferir no diff
  que as linhas do banco só mudaram de lugar.
- [x] 2.2 `FixtureIssuerKeysWaitTests` liga a opção no `Create` (D3). Conferir por `grep` que nenhuma outra classe liga
  a opção.

## 3. O caso do espelho (tests)

- [x] 3.1 `EnabledLlmModelsCrossAppCompatibilityTests` sem `IAsyncLifetime`, com o `WorkersReads_…` criando e
  descartando o próprio banco, com `try`/`finally` (D4).

## 4. Guardas (repo)

- [x] 4.1 `rascunhos/guardas.json` com g1 a g4 e c1 a c4 e c6 (D5), com os trechos conferidos contra a árvore depois
  das seções 1 a 3 (a linha do g3 muda com a 2.1). A tabela da F3 está no `~/.cache/buteco-agents/bin/356-guarda.py`,
  convertida sem mudar defeito, faixa nem trecho. Os casos do c1 são os que a F3 mediu reprovando.
- [x] 4.2 Rodar o `scripts/medicao/guarda.py` para cada guarda, no worktree da change, um de cada vez. Registrar no
  design: 3/3 com o defeito, 3/3 revertidos, o sha256 conferido e a árvore idêntica depois (`git status` limpo fora do
  que a change mudou). Nenhum contêiner órfão no `podman ps -a` no fim.
- [x] 4.3 Se um guarda não for PROVADO: a discriminação no worktree de baseline, com o mesmo defeito. A classe (ou a
  fixture, nos guardas c) volta ao que era, ou fica com o guarda fraco registrado no `02` (D5). O c2 já foi fraco na F3.

## 5. Docs (docs)

- [x] 5.1 `docs/inventario-testes.md` pela D7, com os números medidos no fechamento.
- [x] 5.2 `scripts/check-docs.py` sem erro.

## 6. Pronto quando (repo)

- [x] 6.1 `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento build-inbox inbox build-rt-crossapp
  rt-crossapp`: código 0, zero reprovados e zero ignorados na `contagem:`.
- [x] 6.2 `scripts/selecionar-testes.py --passos` sobre o diff da branch. Registrar os passos. Toda suíte escolhida além
  das da 6.1 roda pelo `suite.sh --ignorado-reprova`, com código 0. A simulação de hoje escolhe o `rt-inbox`, o
  `scripts` e o `check-docs`. Se o `rt-inbox` reprovar, a ocorrência vai para o `02` (caso, mensagem, CPU, saída) e
  para um comentário na #176, e a rodada se repete. A repetição só vale porque a change não toca o `rt-inbox` (D6).
- [x] 6.3 `compare-trx.py` contra a baseline (0.3), por suíte, e o `nomes.txt` dos dois: nenhum caso sem par.
- [x] 6.4 `openspec validate --specs --strict` sem erro.

## 7. Registro e archive (repo)

- [x] 7.1 No design, "O que o apply mudou": os guardas, a decisão do dono sobre os desvios, os logs de conexão recusada
  (D3, Risks) e qualquer premissa falsa.
- [ ] 7.2 `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`, **antes** do archive.
- [ ] 7.3 `/opsx:archive` com sync da `test-infrastructure`. Só então o push e o PR, com `Closes #386`.

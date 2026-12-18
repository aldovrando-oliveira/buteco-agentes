**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/ignorados-fora-do-skip/`, com o levantamento, as rodadas, as provas da D2 e os
  guardas.
- **Rascunhos** (fora do git): `openspec/changes/archive/2026-12-16-ignorados-fora-do-skip/rascunhos/` (antes do archive, `openspec/changes/ignorados-fora-do-skip/rascunhos/`), com a tabela JSON dos guardas.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez.
  Nenhum `dotnet test` direto.
- **Cada tarefa diz o app:** "(api)" só muda testes do `apps/api`, "(connectors)" só testes do `apps/connectors`,
  "(docs)" só documentação, "(repo)" registro ou conferência. **Nenhuma tarefa muda código de produção.** O g1 a g3
  mexem em produção só durante o guarda, com restauração pelo `guarda.py`.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F4-0 (16/12/2026):
  - o PR #390 está mesclado em `72e0e08`;
  - a branch estava contida na `origin/main`, local e remota;
  - o worktree `.claude/worktrees/roteiros-de-medicao` foi removido. O único arquivo fora do git, o
    `rascunhos/guardas.json`, foi lido antes;
  - a branch local foi apagada com `-d`, e a remota `test/383-roteiros-de-medicao` também.
- [x] 0.2 (repo) A branch é `test/384-ignorados-fora-do-skip`, no worktree `.claude/worktrees/ignorados-fora-do-skip`,
  sobre `72e0e08` (= `origin/main`). O worktree de baseline é `.claude/worktrees/384-baseline`, destacado em `72e0e08`
  e limpo. Nenhum PR aberto.
- [x] 0.3 (repo) Levantamento na `main` do dia (`ignorados.sh`, código 1): as duas linhas da #381, e nenhuma outra
  (design, Context).
- [x] 0.4 (repo) Plano de hoje medido antes da proposta, com `BUTECO_MEDICAO=1`, CPU 100: dois `Seq Scan` (design,
  Context). Daí o desvio 1.
- [x] 0.5 (repo) Revisão da proposta pelo dono (16/12/2026), aprovada em `024b640`:
  - desvio 1 aceito, com a atribuição corrigida na D1;
  - desvio 2 aprovado, com o g3;
  - a cópia dos guardas da F4-0 foi para `~/.cache/buteco-agents/roteiros-de-medicao/guardas-f40.json`.
- [x] 0.6 (repo) Imediatamente antes do apply: PRs abertos, branches e worktrees. Se a `main` avançou: merge (não
  rebase), e o levantamento da 0.3 de novo.
  - 16/12/2026: nenhum PR aberto, e a `origin/main` continua em `72e0e08`.

## 1. Baseline (repo)

- [x] 1.1 No worktree de baseline, pelo `suite.sh` (sem `--ignorado-reprova`): `build-api api build-connectors
  connectors scripts`. Registrar a `contagem:` de cada passo: o `api` e o `connectors` com 1 ignorado cada, e o
  `scripts` sem nenhum.

## 2. A forma do plano (api)

- [x] 2.1 `IdentityTokenPruneQueryPlanTests`:
  - `EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)`;
  - a forma normalizada de cada consulta (D2);
  - as asserções da D1, com a mensagem que traz a consulta, o nó e o plano;
  - o SQL, o plano e o tempo na saída;
  - `BUTECO_PLANO_TOKENS` (D4).
  - Sai o `MeasurementFactAttribute`, o `Trait` `Medicao` e a asserção de tempo. O caso vira `[Fact]` com nome que diz
    o que afirma.
- [x] 2.2 Na `QueryPlanPostgresFixture` ainda, para isolar a mudança de asserção da mudança de servidor: o caso aprova
  com 150.000 tokens, com CPU 100, e a forma impressa é a do Context.
- [x] 2.3 A prova da D2, pelo `filt-api` com `BUTECO_PLANO_TOKENS` em 150.000, 50.000, 15.000 e 5.000:
  - a tabela de formas normalizadas por quantidade;
  - o diff de cada quantidade recusada;
  - a menor igual à de 150.000.
  - **Se nenhuma for igual, ficam 150.000, e isso é registrado.**
  - **Feito:** 50.000 é a menor igual; 15.000 e 5.000 recusadas, com o diff no design.
- [x] 2.4 Na quantidade escolhida: três rodadas com a mesma forma (risco "estatística instável"). Fixar a constante,
  com comentário que aponta a prova.
- [x] 2.5 A classe no servidor compartilhado (D3): banco próprio copiado do template, e a `QueryPlanPostgresFixture`
  sai. A forma na quantidade escolhida é igual à do contêiner próprio (2.4). Se não for, a classe volta ao contêiner
  próprio sempre ligado, e isso é registrado.
- [x] 2.6 O custo como leitura isolada: uma rodada do `filt-api` com CPU 100, na quantidade e no servidor finais.
  Registrar a duração do caso no design e no `02`, ao lado dos 9 s de hoje.
  - **Feito:** 3,3 s na suíte padrão, e 12,5 s no `filt-api` isolado, que inclui a subida do servidor.

## 3. O Drive (connectors)

- [x] 3.1 Sai a `ManualGoogleDriveTests`, com o `ManualDriveFactAttribute`.
- [x] 3.2 `GoogleDriveContentSourceCompositionTests`, pela D6. O `IFolderContentSource`
  keyed do host do `ConnectorsFactory`, com listagem, markdown exportado e baixado, e `access-denied` com o e-mail da
  conta.
- [x] 3.3 O seletor (`scripts/selecionar-testes.py --passos` sobre o diff da branch) para os arquivos tocados: nenhuma regra nova, e o
  `RawHttpServer` sem vínculo novo (D5).
  - **Feito:** nenhuma regra nova. Os três projetos de `tests/` saem pela regra que já existia, e nenhum compila arquivo tocado (design).
  - **Rodados antes do archive, a pedido do dono:** `rt-connectors` 15/15, `rt-crossapp` 27/27 e `rt-inbox` 16/16, todos com 0 ignorados, pelo `suite.sh --ignorado-reprova`, com código 0 (design).

## 4. Roteiros e docs (docs)

- [x] 4.1 `docs/development.md`: o roteiro da medição de tempo do prune (D4), na seção "Medição de suítes" ou ao lado
  dela.
- [x] 4.2 `docs/development.md`: o roteiro "Conferência no Drive real" (D7), no lugar do parágrafo do `Category=Manual`.
  Decidir entre o programa de console no roteiro e a sincronização real, pelo critério da D7, e registrar o critério.
  Sem conteúdo, sem chave e sem valor de credencial.
- [x] 4.3 `docs/inventario-testes.md`: a linha da classe do plano (servidor compartilhado, forma do plano) e a do
  manual (fora da suíte, roteiro).
- [x] 4.4 `01-ARQUITETURA_E_CONVENCOES.md`: o exemplo da convenção 5 (e) deixa de citar a classe. A regra não muda.
- [x] 4.5 `scripts/check-docs.py` sem erro.

## 5. Guardas (repo)

- [x] 5.1 `rascunhos/guardas.json` com o g1, o g2 e o g3 (D8), com os trechos conferidos contra a
  árvore.
- [x] 5.2 `scripts/medicao/guarda.py` para cada um, no worktree da change. Registrar o resultado no design: 3/3 com o
  defeito, 3/3 revertidos, o sha256 conferido e a árvore idêntica depois.
- [x] 5.3 Se um não for PROVADO: a discriminação no worktree de baseline (D8), e o registro.
  - **Não foi preciso:** os três deram PROVADO.

## 6. Pronto quando (repo)

- [x] 6.1 `scripts/medicao/ignorados.sh` no worktree da change: código 0, saída vazia.
- [x] 6.2 `scripts/medicao/suite.sh --ignorado-reprova <wt> <saida> build-api api build-connectors connectors scripts`:
  código 0. Zero reprovados e zero ignorados na `contagem:` de cada passo.
- [x] 6.3 `compare-trx.py` contra a baseline (1.1): em cada suíte, só sem par o caso que saiu e o que entrou.
- [x] 6.4 `openspec validate --specs --strict` sem erro.

## 7. Registro e archive (repo)

- [x] 7.1 Design, "O que o apply mudou": a prova da D2, o custo, a decisão do servidor, os guardas, a escolha do
  roteiro do Drive e qualquer premissa falsa.
- [x] 7.2 `02-HISTORICO_E_STATUS.md` (entrada da change, com o custo isolado e a decisão sobre o servidor compartilhado)
  e `CHANGELOG.md`, **antes** do archive.
- [x] 7.3 Comentário na #381, seção 1: os dois ignorados fechados, com o link do PR quando houver.
  - Depois do PR, na própria #381: o link do PR só existe depois do archive.
  - **Feito na #381 depois do PR #391** (16/12/2026,
    [comentário](https://github.com/aldovrando-oliveira/buteco-agentes/issues/381#issuecomment-7791884023)). Marcada
    aqui no primeiro commit da F4a1 (#385), porque o archive veio antes do PR.
- [x] 7.4 `/opsx:archive` com sync da `test-infrastructure`, e só então o push e o PR, com `Closes #384`.

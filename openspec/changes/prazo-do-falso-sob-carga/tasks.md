**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/prazo-do-falso-sob-carga/`. A medida da proposta está em `medida/` (os `.jsonl`,
  os logs da carga e dos condutores, os retratos do XProtect e as reproduções).
- **Rascunhos** (fora do git): `openspec/changes/prazo-do-falso-sob-carga/rascunhos/`. São os roteiros da medida
  (`medir_partida.py`, `carga_regulada.py`, `carga.sh`, `condutor.sh`, `condutor2.sh`), as análises (`analise.py`,
  `analise_marcas.py` e as saídas `.md`) e, no apply, o `guardas.json`.
- **Máquina:** o Mac. A suíte `scripts` roda pelo `scripts/medicao/suite.sh`, com o lock, uma de cada vez. **Nada é
  editado num worktree enquanto uma suíte ou uma medida roda nele.**
- **Cada tarefa diz o app:** "(scripts)" muda `scripts/tests/`; "(repo)" é registro ou conferência. **Nenhuma tarefa
  muda `scripts/medicao/`.** Os guardas mexem em `vm.py` e no `test_medicao.py` só durante a rodada, e o `guarda.py`
  restaura.
- **A carga** é a regulada da D2 (`rascunhos/carga_regulada.py`), sempre com `kill` do regulador e a conferência de zero
  trabalhadores vivos no fim.

## 0. Preparação

- [x] 0.1 (repo) A #406 no card In progress; a branch `test/406-prazo-do-falso-sob-carga`, no worktree
  `.claude/worktrees/prazo-do-falso-sob-carga`, sobre `537a3d9` (o merge do PR #407).
- [x] 0.2 (repo) Levantamento, medida e reprodução (design, D1 a D3), em 22/12/2026.
- [ ] 0.3 (repo) Revisão da proposta pelo dono. **O apply não começa sem ela.**
- [ ] 0.4 (repo) Imediatamente antes do apply: PRs abertos, branches e worktrees. Se a `main` avançou: merge (não
  rebase), e as linhas da D3 conferidas de novo.
- [x] 0.3a (repo) Ajustes do dono (22/12/2026), sobre `87254ea`: as rodadas depois do build do `apps/api`, antes e
  depois da correção (D7); o limite das suítes que dormem pela medida depois do aquecimento (D4.2).
- [ ] 0.5 (repo) Baseline da duração: a suíte `scripts` pelo `suite.sh --ignorado-reprova`, 3 rodadas sem carga, no
  worktree antes da primeira edição. Registrar a duração, a CPU e o código de cada uma.
- [ ] 0.6 (repo) Antes da correção, no worktree de baseline `.claude/worktrees/406-baseline` (`537a3d9`): 5 rodadas do
  `rodada.sh --ignorado-reprova build-api scripts`, com os `bin/` e `obj/` apagados antes de cada uma e o amostrador do
  XProtect (D7). Registrar código, CPU, load e o XProtect no intervalo da suíte `scripts`.

## 1. Os falsos uma vez por processo (scripts)

- [ ] 1.1 A função do módulo que escreve o `podman` e o `pmset` falsos num diretório temporário, executa cada um uma vez
  (`podman machine inspect`, `pmset -g therm`) e remove o diretório no fim do processo (D4.1).
- [ ] 1.2 O `Cenario` sem escrever os falsos: o `PATH` com o `bin` próprio (para o `npm` do `PassoFrontend`), o
  diretório dos falsos e o `PATH` de antes; o `FALSO_DIR` continua por cenário.
- [ ] 1.3 Conferir caso a caso das classes `Falsos` (`VmPy`, `LimiteDaSuite`, `PassoFrontend`) e do `EmParalelo` que
  nenhum depende de o `podman` ser um arquivo do próprio cenário. Registrar.

## 2. A suíte que dorme (scripts)

- [ ] 2.1 O `CASO_FALSO` e o `sh -c` do `suite_dorme` gravam o PID também em `$FALSO_DIR/suite`.
- [ ] 2.2 `PRAZO_SUITE_QUE_DORME` para os cenários `limite` e `suite_dorme`, ≥ 5× o máximo da medida da 4.1 (0,5 s se
  couber); o `PRAZO_NUNCA_TERMINA` fica para o `podman events`. Depois da 4.1.
- [ ] 2.3 `test_rodada_nao_segue_depois_do_limite` e `test_suite_que_nao_termina` exigem o PID em `suite` ("a suíte
  falsa não chegou a partir") antes do `vivos() == []`; as asserções com o valor do limite seguem a 2.2.
- [ ] 2.4 Os comentários dos prazos no topo do arquivo, com a medida desta change (D4.4).

## 3. Guardas (repo)

- [ ] 3.1 `rascunhos/guardas.json` com g1 a g4 (D5), executor `unittest`, os trechos conferidos contra a árvore.
- [ ] 3.2 `scripts/medicao/guarda.py` para cada um, um de cada vez: 3/3 com o defeito, 3/3 revertido, sha256 conferido,
  árvore idêntica depois. Registrar no design.
- [ ] 3.3 Se um não for PROVADO: parar e trazer ao dono, com a saída.

## 4. A medida depois da correção (repo)

- [ ] 4.1 O `medir_partida.py` adaptado ao arranjo novo: sem o aquecimento dele, porque a correção já aquece; com um
  cenário a mais, só na medida, para o trecho direto `vm.py suite` → suíte falsa do `scripts` (D4.2). 30 disparos
  válidos sem carga e 30 com a carga regulada. Esperado: o filho do `ssh` abaixo de 0,6 s. O máximo da suíte falsa
  decide a 2.2.
- [ ] 4.2 Se o máximo passar de 1/5 do prazo: parar e trazer ao dono, com a medida.

## 5. Pronto quando (repo)

- [ ] 5.1 A suíte `scripts` pelo `suite.sh --ignorado-reprova`, 3 rodadas sem carga: código 0 nas 3. Registrar duração
  e CPU (D6).
- [ ] 5.2 A suíte `scripts` pelo `suite.sh --ignorado-reprova`, 10 rodadas válidas com a carga regulada (D7): código 0
  nas 10. Uma reprovação com CPU 100 é falha da change: parar e trazer ao dono.
- [ ] 5.2a Depois da correção, no worktree da change: 5 rodadas do `rodada.sh --ignorado-reprova build-api scripts`,
  com os `bin/` e `obj/` apagados antes e o amostrador do XProtect (D7): código 0 nas 5.
- [ ] 5.3 `scripts/selecionar-testes.py --passos` sobre o diff da branch; cada passo escolhido além do `scripts` pelo
  `suite.sh --ignorado-reprova`, com código 0.
- [ ] 5.4 `scripts/check-docs.py` e `openspec validate --all --strict` sem erro.

## 6. Registro e archive (repo)

- [ ] 6.1 Design, "O que o apply mudou": os guardas, a medida depois, a duração antes e depois, e qualquer premissa
  falsa.
- [ ] 6.2 `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`, **antes** do archive.
- [ ] 6.3 `/opsx:archive` com sync da `test-measurement-scripts`, e só então o push e o PR, com `Closes #406`.

**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/tempo-limite-chamadas-vm/`, com a baseline, os guardas e o fechamento.
- **Rascunhos** (fora do git): `openspec/changes/tempo-limite-chamadas-vm/rascunhos/`, com as medidas da proposta
  (`medir.py`, `encerra.py`, `suites.py`, `medir-vm.zsh` e as saídas `.out`) e, no apply, o `guardas.json` da D7.
  Antes de remover o worktree, vão para `~/.cache/buteco-agents/tempo-limite-chamadas-vm/rascunhos/`.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez.
  **Nada é editado, nem sync/archive, num worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz onde roda:**
  - "(scripts)" muda só `scripts/medicao/` ou `scripts/tests/`;
  - "(docs)" muda só documentação;
  - "(repo)" é registro ou conferência.
- **Nenhum app muda.**

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F4c2 (18/12/2026):
  - o PR #395 está mesclado em `0eabc14`;
  - a branch estava contida na `origin/main`, local e remota;
  - os rascunhos já estavam em `~/.cache/buteco-agents/guardas-fracos-e-prazo-do-debounce/rascunhos/`, conferidos
    com `diff -rq` (iguais, fora um `__pycache__` só no cache);
  - os worktrees `.claude/worktrees/guardas-fracos-e-prazo-do-debounce` e `.claude/worktrees/387-baseline` foram
    removidos;
  - a branch local foi apagada com `-d`, e a remota `test/387-guardas-fracos-e-prazo-do-debounce` também.
- [x] 0.2 (repo) A branch é `test/393-tempo-limite-chamadas-vm`, no worktree `.claude/worktrees/tempo-limite-chamadas-vm`,
  a partir da `main` em `0eabc14`.
- [x] 0.3 (repo) Levantamento das chamadas à VM e medida de cada uma, nas saídas guardadas e ao vivo (design, Context).
- [x] 0.4 (repo) Baseline `build-inbox inbox scripts` pelo `rodada.sh`, na `main` `0eabc14`: código 0 (design,
  Context).
- [ ] 0.5 (repo) Revisão da proposta pelo dono, com as cinco questões do design.

## 1. O auxiliar (scripts)

- [ ] 1.1 `scripts/medicao/vm.py`, com `chamar` e `encerrar`, os dois prazos, o `killpg` no grupo e a saída 2 com
  prazo inválido (D2).

## 2. Os roteiros (scripts)

- [ ] 2.1 `contagem.py`: o 11 no docstring e na `PRECEDENCIA`, na ordem 6, 7, 9, 10, 11, 8 (D5).
- [ ] 2.2 `suite.sh`: as linhas 104, 109 e 142 pelo `vm.py`; o passo com 11 antes da suíte não roda a suíte; depois da
  suíte, `pior(veredito, 11)` e a última linha do estado; não seguir para o passo seguinte; o comentário da precedência
  (D4).
- [ ] 2.3 `rodada.sh`: as linhas 21, 22 e 36 pelo `vm.py`; o `ps -a` de outro dono que falha sai com 11; o retrato
  depois em 11 muda o código do passo; não seguir; a linha no `runner.log`; o comentário da precedência (D4).
- [ ] 2.4 `serie.py`: a `PARADA … VM não respondeu (<chamada>)` com 11, e o docstring (D4).
- [ ] 2.5 `guarda.py`: a exceção do 11 no `passo`, a parada depois da restauração, a saída 11 e o docstring (D4).

## 3. Testes (scripts)

- [ ] 3.1 A classe da D6 em `scripts/tests/test_medicao.py`: o `podman` e o `pmset` falsos, o worktree temporário, o
  prazo próprio com `killpg` em todo `subprocess.run`, e os casos da tabela.
- [ ] 3.2 `python3 -B -m unittest discover -s scripts/tests` aprova.

## 4. Guardas (repo)

- [ ] 4.1 `rascunhos/guardas.json` com g1 a g8 (D7), linha e trechos conferidos contra o código do apply.
- [ ] 4.2 Os oito pelo `guarda.py`, executor `unittest`, um por vez: 3/3 com o defeito, todos dentro do prazo do teste
  e sem travar, e 3/3 revertidos. Registro no design, em "O que o apply mudou".

## 5. Documentação (docs)

- [ ] 5.1 `scripts/medicao/README.md`: o 11 na tabela, quem sai com ele, a precedência, o `vm.py`, `MEDICAO_PRAZO_VM` e
  `MEDICAO_PRAZO_EVENTS`.
- [ ] 5.2 `docs/development.md`: o 11 na tabela e a precedência.
- [ ] 5.3 `02-HISTORICO_E_STATUS.md`, antes do archive: o item da #393, a trava do g9 resolvida e a decisão do dono
  sobre a D9.
- [ ] 5.4 `CHANGELOG.md`, antes do archive.

## 6. Fechamento (repo)

- [ ] 6.1 `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento-scripts scripts`: código 0.
- [ ] 6.2 `python3 -B scripts/check-docs.py` aprova.
- [ ] 6.3 Rodada real `build-inbox inbox scripts` pelo `rodada.sh`, comparada com a baseline: código 0, as mesmas
  contagens (inbox 372/372; scripts 60 mais os casos novos), retratos sem `VM não respondeu`, duração do `inbox` na
  faixa da baseline (D8).
- [ ] 6.4 Archive com sync da spec `test-measurement-scripts`, depois dos docs do grupo 5.

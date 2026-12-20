**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/testes-com-relogio-real/`: a baseline, as medidas, os guardas e o fechamento.
- **Rascunhos** (fora do git): `openspec/changes/testes-com-relogio-real/rascunhos/`, com os roteiros do levantamento,
  já copiados para `~/.cache/buteco-agents/testes-com-relogio-real/rascunhos/`, e a `guardas.json`. Antes de remover o
  worktree, os rascunhos vão para o cache.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez,
  sem `dotnet test` direto. **Nada é editado, nem sync/archive, num worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz o app:**
  - "(api)", "(inbox)", "(connectors)" e "(frontend)" mudam só os testes desse app;
  - "(docs)" muda só documentação;
  - "(repo)" é registro ou conferência.
- **Nenhuma tarefa muda código de produção.** Os guardas mexem em produção só durante a rodada, com a restauração pelo
  `guarda.py`.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F4c1 (19/12/2026):
  - o PR #397 está mesclado em `b737321`;
  - os rascunhos estão em `~/.cache/buteco-agents/intermitentes-do-api/rascunhos/`;
  - os worktrees `intermitentes-do-api` e `388-baseline` foram removidos;
  - a branch local foi apagada com `-d`, e a remota, depois de conferida contida na `origin/main`.
- [x] 0.2 (repo) A branch é `test/398-testes-com-relogio-real`, no worktree `.claude/worktrees/testes-com-relogio-real`,
  sobre `b737321`. O worktree de baseline é `.claude/worktrees/398-baseline`, destacado em `b737321`.
- [x] 0.3 (repo) O levantamento (design, Context e D1; `levantamento.md`):
  - 188 linhas .NET, 36 arquivos do frontend e os prazos da suíte inteira;
  - grupos: A 5 linhas mais o prazo do frontend, B 44 linhas mais B8, C 40, D 101.
- [ ] 0.4 (repo) Revisão da proposta pelo dono, com a extensão do A3 (Open Questions).
- [ ] 0.5 (repo) Imediatamente antes do apply, conferir os PRs abertos, as branches e os worktrees. Se a `main` avançou:
  merge (não rebase), e a baseline refeita se o diff tocar o binário das suítes.
- [ ] 0.6 (repo) Baseline em `398-baseline`: `suite.sh --ignorado-reprova` com `build-api api build-inbox inbox
  build-connectors connectors frontend`, e o `nomes-trx.py` em `nomes.txt`.

## 1. A1, a `FederatedProviderHangingTests` (api)

- [ ] 1.1 A linha `[prazo] FederatedHanging inicio: <ms> ms` no caso, e o excesso sobre o `ProviderTimeout` medido em
  todas as rodadas do `api` da tarefa 4.
- [ ] 1.2 O teto passa a `ProviderTimeout + margem`, com a margem de pelo menos 5× o maior excesso medido e o teto
  abaixo de 50 s (D2). O piso não muda.

## 2. A2, a #371 (inbox, connectors)

- [ ] 2.1 A prova da causa: o `TimeProvider` de teste que conta os `CreateTimer`, e a reprodução com a volta do falso
  segurada. O caso antigo reprova 3/3. Se a causa for outra: registrar e pedir decisão.
- [ ] 2.2 A correção no `apps/inbox`: esperar o timer seguinte antes de cada `Advance`, sem mudar a asserção de que
  nenhuma chamada sai antes da hora.
- [ ] 2.3 O mesmo no gêmeo do `apps/connectors`.

## 3. A3, o prazo do frontend e a #226 (frontend)

- [ ] 3.1 Pela decisão do dono (Open Questions): os arquivos do topo rodam sozinhos com a máquina ociosa, com o
  `asyncWrapper` temporário fora do git. O custo de cada caso fica dividido em montagem, digitação e espera.
- [ ] 3.2 A redução do custo pela causa em cada arquivo do escopo decidido, com o da #226.
- [ ] 3.3 O `testTimeout` fixado pela regra do D1 sobre o novo máximo, com a medida no design.

## 4. Grupo B: medida e decisão (api, inbox, frontend)

- [ ] 4.1 As linhas `[prazo]` nos trechos B1 a B7, e o `asyncWrapper` do B8.
- [ ] 4.2 Cinco rodadas do `api`, do `inbox`, do `frontend` e do `rt-inbox` (B7) pelo `suite.sh --ignorado-reprova`, com
  a CPU de cada uma.
- [ ] 4.3 A decisão de cada linha pela regra do D1, numa tabela no design. Folga < 5× com CPU baixa vira A, com correção
  e guarda nesta change. **O B5 com folga curta: parar e pedir decisão.**

## 5. Guardas (repo)

- [ ] 5.1 Antes de cada guarda: o build do app no worktree, com os alvos tocados.
- [ ] 5.2 `rascunhos/guardas.json` com g-1 (sem o `CancelAfter` do `FederatedChallenge.cs:55`), g-2 e g-2c (o
  `Advance` sem esperar o timer), g-3 (o custo da #226 reintroduzido), e um por linha do B que virar A.
- [ ] 5.3 Cada guarda pelo `guarda.py`: 3/3 com o defeito, 3/3 revertido, CPU 100. Registro no design, em "O que o apply
  mudou".

## 6. Documentação (docs)

- [ ] 6.1 `levantamento.md` atualizado com as medidas do apply; `docs/inventario-testes.md` se algum caso mudar de nome.

## 7. Fechamento da change (repo)

- [ ] 7.1 O seletor: `scripts/selecionar-testes.py --passos` sobre o diff, com a lista registrada.
- [ ] 7.2 `suite.sh --ignorado-reprova` no worktree da change com as suítes da baseline e as do seletor. Pronto com
  código 0.
- [ ] 7.3 Nomes: `compare-trx.py` e `nomes.txt` contra a baseline.

## 8. Registros e archive (docs, repo)

- [ ] 8.1 `02-HISTORICO_E_STATUS.md`, antes do archive: o levantamento, as correções, os guardas e os registrados (C e
  D) com o motivo.
- [ ] 8.2 `CHANGELOG.md`, antes do archive.
- [ ] 8.3 Archive com sync da spec `test-infrastructure`. O PR leva `Closes #398` e `Closes #371`, e `Closes #226` se
  ela entrar.

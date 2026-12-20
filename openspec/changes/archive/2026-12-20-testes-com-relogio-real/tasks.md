**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/testes-com-relogio-real/`: a baseline, as medidas, os guardas e o fechamento.
- **Rascunhos** (fora do git): `openspec/changes/archive/2026-12-20-testes-com-relogio-real/rascunhos/` (antes do archive, `openspec/changes/testes-com-relogio-real/rascunhos/`), com os roteiros do levantamento,
  já copiados para `~/.cache/buteco-agents/testes-com-relogio-real/rascunhos/`, e a `guardas.json`. Antes de remover o
  worktree, os rascunhos vão para o cache.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez,
  sem `dotnet test` direto. **Nada é editado, nem sync/archive, num worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz o app:**
  - "(api)", "(inbox)" e "(connectors)" mudam só os testes desse app;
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
  - grupos do .NET: A 5 linhas, B 44, C 40, D 101.
- [x] 0.4 (repo) Revisão da proposta pelo dono.
  - **Feito (19/12/2026):** o frontend (A3, B8) e a #226 foram para a F4c4 (#399), com a opção (b). A F4c3 fica com o
    A1, o A2 e o grupo B do .NET. A folga do B com CPU baixa é medida, não suposta. O teto da parada do inbox com folga
    curta para a change.
- [x] 0.5 (repo) Imediatamente antes do apply, conferir os PRs abertos, as branches e os worktrees. Se a `main` avançou:
  merge (não rebase), e a baseline refeita se o diff tocar o binário das suítes.
  - **Feito (19/12/2026):** a `origin/main` continua em `b737321`, sem PR aberto, e a VM estava vazia.
- [x] 0.6 (repo) Baseline em `398-baseline`: `suite.sh --ignorado-reprova` com `build-api api build-inbox inbox
  build-connectors connectors`, e o `nomes-trx.py` em `nomes.txt`.
  - **Feito (19/12/2026):** código 0. `api` 2646/2646 (CPU 34), `inbox` 372/372 e `connectors` 341/341 (CPU 100), 0
    ignorados; `nomes.txt` com 3359 resultados.

## 1. A1, a `FederatedProviderHangingTests` (api)

- [x] 1.1 A linha `[prazo] FederatedHanging inicio: <ms> ms` no caso, e o excesso sobre o `ProviderTimeout` medido em
  todas as rodadas do `api` do apply, com a CPU.
  - **Feito:** o maior excesso medido foi de 1,58 s com CPU 58 e de 1,48 s com CPU 100. Nas saídas guardadas, 3,08 s com
    CPU 32.
- [x] 1.2 O teto passa a `ProviderTimeout + margem`, com a margem de pelo menos 5× o maior excesso medido e o teto
  abaixo de 50 s (D2). O piso não muda.
  - **Feito:** o teto ficou em 30 s (6,5× o maior excesso). A espera do início tem o mesmo teto, com
    `TimeoutException` nomeada.

## 2. A2, a #371 (inbox, connectors)

- [x] 2.1 A prova da causa: o `TimeProvider` de teste que conta os `CreateTimer`, e a reprodução com a volta do falso
  segurada. O caso antigo reprova 3/3. Se a causa for outra: registrar e pedir decisão.
  - **Feito:** a causa é o `ExecuteAsync` do `BackgroundService` em segundo plano no .NET 10, com o timer armado depois
    do `Advance`. Com a volta segurada por 150 ms, o caso sem a espera reprovou 3/3 com `esperava 2 chamadas, houve 1`.
- [x] 2.2 A correção no `apps/inbox`: esperar o timer seguinte antes de cada `Advance`, sem mudar a asserção de que
  nenhuma chamada sai antes da hora.
  - **Feito:** `TimerCountingTimeProvider` e a espera `TimersCreated >= Calls`. O `state.Obtained` passou a ser
    esperado.
- [x] 2.3 O mesmo no gêmeo do `apps/connectors`.
  - **Feito:** o `ManualTimeProvider` ganhou `TimersCreated`, e a espera de 50 ms em tempo real saiu.

## 3. Grupo B: medida e decisão (api, inbox, connectors)

- [x] 3.1 As linhas `[prazo]` nos trechos B1 a B7 (D4).
  - **Feito:** os auxiliares de espera (`[CallerFilePath]`/`[CallerLineNumber]`) e os trechos diretos, com o
    `PrazoLine` no `Support/` do `api`, do `inbox` e do `connectors`.
- [x] 3.2 As medidas: todas as rodadas do apply, mais o máximo das saídas guardadas, cada uma com a CPU.
  - **Feito:** r1 a r3, as revertidas dos guardas e o fechamento; 92 trechos, no `levantamento.md`.
- [x] 3.3 A decisão de cada linha pela tabela do D4, numa tabela no design:
  - folga < 5× com CPU baixa vira A, com correção e guarda nesta change;
  - medida só com CPU 100 fica registrada assim, sem ser dada como segura para a F4d;
  - **o B5 com folga curta: parar e levar a decisão ao dono.**
  - **Feito:** nenhuma linha teve folga curta medida com CPU baixa. O B4 e o B5 foram medidos só com CPU 100, com
    margem de produção de 2 s; não é folga curta medida, então a change não parou. O achado do debounce (fora do
    levantamento) está no design.

- [x] 3.4 (inbox) Os prazos de configuração das fixtures (decisão do dono, 19/12/2026): a tabela no design, item 2.
  - **Feito:** a janela de 300 ms tem dois dependentes. O caso da #61 foi corrigido (só teste), com o guarda g-61
    provado.
- [x] 3.5 (inbox) `MessagesWithinWindow`: a correção e o guarda.
  - **Feito (20/12/2026), pela opção (b) do dono:** o host do caso tem a janela de 1,2 s (5,7× os 211 ms medidos, só com
    CPU 100), e o guarda g-3 está provado. A raiz, o `TimeProvider`, ficou na #400.
- [x] 3.6 (api) B3: o trecho que o teto limita, com CPU baixa.
  - **Feito:** o maior foi 5,67 s com CPU 51 (10,6×); fica no B. Não houve medida com CPU 23.

## 4. Guardas (repo)

- [x] 4.1 Antes de cada guarda: o build do app no worktree, com os alvos tocados.
  - **Feito.**
- [x] 4.2 `rascunhos/guardas.json` com g-1 (sem o `CancelAfter` do `FederatedChallenge.cs:55`), g-2 e g-2c (o
  `Advance` sem esperar o timer), e um por linha do B que virar A.
  - **Feito:** g-1, g-2 e g-2c.
- [x] 4.3 Cada guarda pelo `guarda.py`: 3/3 com o defeito, 3/3 revertido, CPU 100. Registro no design, em "O que o apply
  mudou".
  - **Feito:** os três saíram PROVADO (design, "O que o apply mudou").

## 5. Documentação (docs)

- [x] 5.1 `levantamento.md` atualizado com as medidas do apply; `docs/inventario-testes.md` se algum caso mudar de nome.
  - **Feito:** a seção "Medidas do apply" no `levantamento.md`. Nenhum caso mudou de nome, e o inventário não muda.

## 6. Fechamento da change (repo)

- [x] 6.1 O seletor: `scripts/selecionar-testes.py --passos` sobre o diff, com a lista registrada.
  - **Feito:** `check-docs`, `scripts-testes`, `api`, `connectors`, `inbox`, `rt-connectors`, `rt-crossapp` e `rt-inbox`.
- [x] 6.2 `suite.sh --ignorado-reprova` no worktree da change com as suítes da baseline e as do seletor. Pronto com
  código 0.
  - **Feito:** código 0 em todas (design, "Fechamento").
- [x] 6.3 Nomes: `compare-trx.py` e `nomes.txt` contra a baseline.
  - **Feito:** os 3359 nomes são iguais aos da baseline.

## 7. Registros e archive (docs, repo)

- [x] 7.1 `02-HISTORICO_E_STATUS.md`, antes do archive: o levantamento, as correções, os guardas e os registrados (C e
  D) com o motivo.
- [x] 7.2 `CHANGELOG.md`, antes do archive.
- [x] 7.3 Archive com sync da spec `test-infrastructure`. O PR leva `Closes #398` e `Closes #371`.

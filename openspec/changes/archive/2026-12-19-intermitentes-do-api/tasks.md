**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/intermitentes-do-api/`: a baseline, os diagnósticos, o guarda, o fechamento e a
  série das 12 rodadas que faltam.
- **Rascunhos** (fora do git): `openspec/changes/archive/2026-12-19-intermitentes-do-api/rascunhos/` (antes do archive,
  `openspec/changes/intermitentes-do-api/rascunhos/`), com a `guardas.json` do D4, já copiada para o cache. O
  diagnóstico da causa já está em `~/.cache/buteco-agents/intermitentes-do-api/rascunhos/diagnostico-captura.diff`.
  Antes de remover o worktree, os rascunhos vão para `~/.cache/buteco-agents/intermitentes-do-api/rascunhos/`.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez,
  sem `dotnet test` direto. **Nada é editado, nem sync/archive, num worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz o app:**
  - "(api)" muda só testes do `apps/api`;
  - "(docs)" muda só documentação;
  - "(repo)" é registro ou conferência.
- **Nenhuma tarefa muda código de produção.** O guarda mexe só no `Support/` dos testes, durante a rodada, com a
  restauração pelo `guarda.py`.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da #393 (19/12/2026):
  - o PR #396 está mesclado em `83a8541`;
  - os rascunhos já estavam em `~/.cache/buteco-agents/tempo-limite-chamadas-vm/rascunhos/`;
  - o worktree `.claude/worktrees/tempo-limite-chamadas-vm` foi removido;
  - a branch local foi apagada com `-d`, e a remota, depois de conferida contida na `origin/main`.
- [x] 0.2 (repo) A branch é `test/388-intermitentes-do-api`, no worktree `.claude/worktrees/intermitentes-do-api`,
  sobre `83a8541` (= `origin/main`). O worktree de baseline é `.claude/worktrees/388-baseline`, destacado em `83a8541`.
- [x] 0.3 (repo) Baseline no `388-baseline`: `scripts/medicao/suite.sh --ignorado-reprova <388-baseline>
  <saida>/baseline build-api api`, e o `nomes-trx.py` em `nomes.txt`.
  - **Feito (19/12/2026, `83a8541`):** código 0. `api` 2644/2644, 0 ignorados, 482,3 s, CPU 39/54 (mín./mediana). O
    `nomes.txt` tem 2644 resultados.
- [x] 0.4 (repo) O histórico das duas, do `02` e das issues #232 e #381, com CPU, mensagem e saída (design, Context).
- [x] 0.5 (repo) A causa da `SummaryQuery`, pelo diagnóstico temporário fora do git (design, D1).
  - **Feito (19/12/2026):** `diag-d1-*`, `diag-d2-*` e `diag-d3-*`, com o `filt-api` da classe. O catálogo real dentro
    da 1ª ou da 2ª captura reprovou 6/6 com as formas registradas. O worktree foi devolvido ao `83a8541`.
- [x] 0.6 (repo) Revisão da proposta pelo dono.
  - **Feito (19/12/2026):** aprovada, com a regra de contagem do D6 e a origem das rodadas: primeiro as guardadas desde a
    F2, depois as que faltam na árvore da change.
- [x] 0.6a (repo) A contagem das rodadas guardadas do `api` desde o merge da F2 (`e28abb9`), com a tabela no design (D6).
  - **Feito (19/12/2026):** 18 rodadas seguidas com os dois casos verdes, CPU mínima de 27 a 62. Faltam 12.
- [x] 0.7 (repo) Imediatamente antes do apply, conferir os PRs abertos, as branches e os worktrees. Se a `main` avançou:
  merge (não rebase), a baseline refeita se o diff tocar o binário do `api`, e o `--base` da série ajustado.
  - **Feito (19/12/2026):** a `origin/main` continua em `83a8541`, sem PR aberto, e a VM estava vazia.

## 1. A captura (api)

- [x] 1.1 `Support/EmittedSqlCapture.cs` (D2):
  - a marca `AsyncLocal` aberta no `CaptureAsync` em volta da ação;
  - o `SinkLogger` só enfileira com a marca presente ou com `HttpContext`;
  - o comentário com a regra, a #232 e o que fica de fora.

  A assinatura do `CaptureAsync` não muda. Conferir pela compilação que os 23 arquivos que o chamam não mudam.
  - **Feito:** com a marca da captura corrente (uma tarefa nascida numa captura anterior leva a marca antiga e não
    entra). Os 23 arquivos compilaram sem mudança.
- [x] 1.2 `EmittedSqlCaptureTests.cs` na raiz do projeto de teste (D3):
  - `BackgroundCommandInsideTheWindow_IsNotCounted`: o catálogo real com `SuppressFlow` e `Task.Run`, esperado dentro da
    janela, e depois o `GET /knowledge-bases/indexing-summary`. Afirma 2 comandos, nenhum com `openiddict` nem
    `pg_advisory_xact_lock`;
  - `DirectCallInsideTheWindow_IsCounted`: a varredura chamada direto, e o `SELECT … FOR UPDATE SKIP LOCKED` dela na
    captura.
- [x] 1.3 A classe da `SummaryQuery` e as classes que usam a captura, pelo `filt-api`: verde. O filtro cobre as classes
  dos 23 arquivos.
  - **Feito (19/12/2026):** o filtro saiu vazio (o glob do zsh), e o passo rodou o `api` inteiro com a correção:
    2646/2646, 0 ignorados, CPU 23/25, APROVADA (`apply/1.3-classes-da-captura`). Cobre as classes dos 23 arquivos e a
    nova.

## 2. Guarda (repo)

- [x] 2.1 Antes do guarda: `build-api` no worktree da change, com os alvos tocados. O `bin/` tem o build do diagnóstico.
  - **Feito:** o `build-api` do passo 1.3 recompilou o `bin/` sobre a árvore do apply, e o `guarda.py` recompila antes
    de cada fase.
- [x] 2.2 `rascunhos/guardas.json` com o g-1 (D4), com a linha conferida contra a árvore do apply.
  - **Feito:** `_currentMarker is not null;` no lugar da condição (l. 98): todo comando do host com a janela aberta.
- [x] 2.3 g-1 pelo `guarda.py` no worktree da change: `BackgroundCommandInsideTheWindow_IsNotCounted` reprova 3/3 com
  a captura antiga e aprova 3/3 revertido, CPU 100.
  - **Feito (19/12/2026):** as duas primeiras execuções saíram NÃO PROVADO por falta de rodada válida (limite térmico),
    com o caso reprovando 20/20 com o defeito e verde 20/20 revertido. A 3ª, depois da série, saiu PROVADO: 3/3 e 3/3
    válidas (`guarda/g-1-r3`).
- [x] 2.4 Registrar no design, em "O que o apply mudou", o resultado do guarda, com a saída e o `defeito.diff`.

## 3. Documentação (docs)

- [x] 3.1 `docs/inventario-testes.md`: a linha da `EmittedSqlCaptureTests` e a contagem do `api` (2644 → 2646).
  - **Feito:** a linha nova na tabela do `apps/api`, e a contagem das classes A (36 → 37) e do total com contêiner
    (82 → 83). O inventário não registra o número de casos do `api`.

## 4. Fechamento da change (repo)

- [x] 4.1 O seletor: `scripts/selecionar-testes.py --passos` sobre o diff, com a lista registrada.
  - **Feito:** `check-docs`, `scripts-testes`, `Buteco.Api.Tests`, `ApiConnectorsRoundTrip.Tests`,
    `CrossAppTaskStoreCompatibility.Tests` e `InboxOrchestratorRoundTrip.Tests`, o mesmo da simulação da proposta.
- [x] 4.2 `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento` com `build-api api` e os passos do
  seletor. Pronto com código 0.
- [x] 4.3 Nomes: `compare-trx.py` da baseline contra o fechamento, e os dois `nomes.txt`. A única diferença são os 2
  casos novos.
  - **Feito (19/12/2026):** o `api` do `fechamento` saiu INCONCLUSIVA pela `FederatedProviderHangingTests` (13,07 s,
    CPU 23), e o `fechamento-api-2` saiu com código 0, 2646/2646. `rt-connectors`, `rt-crossapp`, `rt-inbox` e
    `scripts` aprovaram no `fechamento`. O `compare-trx.py` contra a baseline: nenhum caso de antes sem par, 2 novos
    aprovados. Design, "O que o apply mudou".

## 5. As 12 rodadas que faltam da `TwoFactor` (repo)

- [x] 5.1 Antes da série: o commit do apply feito, o worktree da change limpo, a VM sem contêiner, a fila conferida e
  nenhuma outra suíte rodando.
- [x] 5.2 A série do D6 em segundo plano: `serie.py --so-baseline --baseline <wt da change> --base 83a8541 --suites api
  --cpu-min 0 --minimo 12 --max 12`. O critério vai para o `serie.log`.
- [x] 5.3 Depois de cada rodada: o `nomes-trx.py` e o resultado dos dois casos da classe na tabela do D6 (rodada,
  duração, CPU mín./mediana, veredito da suíte, resultado da classe, contagem). A regra do D6 decide se a rodada conta,
  zera ou não conta. A reprovação de outro caso vai para a issue dele e é registrada como achado para a F4d (#389).
- [x] 5.4 Uma parada do `serie.py` sem resultado da classe (3, 4, 11, 12, `VAZIA`), ou com 5 por outro caso: retomar com
  os mesmos argumentos em `serie-twofactor-r<n>`, a contagem seguindo. Uma reprovação da classe: parar, zerar e reabrir a
  busca da causa, com o registro no design.
- [x] 5.5 30 seguidas: a tabela completa no design, em "O que o apply mudou".
  - **Feito (19/12/2026):** b1 a b12 sobre `6b13dc0`, todas com código 0 e a classe 2/2 verde, CPU mínima de 23 a 58.
    Nenhuma parada, nenhuma retomada e nenhuma reprovação de outro caso. Contagem 18 → 30.

## 6. Registros e archive (docs, repo)

- [x] 6.1 `02-HISTORICO_E_STATUS.md`, antes do archive (D7):
  - fechar o item "Duas falhas da baseline do `apps/api` da F2", com a causa, a correção e o guarda da `SummaryQuery`, e
    o D5 e a tabela das 30 rodadas da `TwoFactor`;
  - o risco das classes com contêiner próprio e do RabbitMQ do A2A (D5), com o comentário na #368.
    - **O comentário na #368 está feito (19/12/2026):** issuecomment-7876234584.
- [x] 6.2 `CHANGELOG.md`, antes do archive.
- [x] 6.3 Archive com sync da spec `test-infrastructure`, depois dos registros. O PR leva `Closes #388` e `Closes #232`.
  - **Feito (19/12/2026):** sync do requisito "Captura do SQL emitido conta só a ação medida" e arquivada em
    `openspec/changes/archive/2026-12-19-intermitentes-do-api/`.

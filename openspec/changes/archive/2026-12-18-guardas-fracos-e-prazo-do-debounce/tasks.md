**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/guardas-fracos-e-prazo-do-debounce/`, com a baseline, a reprodução, os guardas e
  o fechamento.
- **Rascunhos** (fora do git): `openspec/changes/guardas-fracos-e-prazo-do-debounce/rascunhos/`. São três:
  - `reproducao.json`, a tabela da reprodução;
  - `guardas.json`, a tabela da D5;
  - `rodada-com-prazo.py`, o invólucro com prazo do `MEDICAO_RODADA`.

  Antes de remover o worktree, vão para `~/.cache/buteco-agents/guardas-fracos-e-prazo-do-debounce/rascunhos/`.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez,
  sem `dotnet test` direto. **Nada é editado, nem sync/archive, num worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz o app:**
  - "(api)", "(workers)" e "(inbox)" mudam só testes do app;
  - "(docs)" muda só documentação;
  - "(repo)" é registro ou conferência.
- **Nenhuma tarefa muda código de produção.** Os guardas mexem em `apps/*/src` só durante a rodada, com restauração
  pelo `guarda.py`.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F4a2 (18/12/2026):
  - o PR #394 está mesclado em `19bde81`;
  - a branch estava contida na `origin/main`, local e remota;
  - o único arquivo fora do git, o `rascunhos/guardas.json` da F4a2, foi copiado para
    `~/.cache/buteco-agents/inbox-logica-pura-fora-do-conteiner/rascunhos/`;
  - os worktrees `.claude/worktrees/inbox-logica-pura-fora-do-conteiner` e `.claude/worktrees/386-baseline` foram
    removidos;
  - a branch local foi apagada com `-d`, e a remota `test/386-inbox-logica-pura-fora-do-conteiner` também.
- [x] 0.2 (repo) A branch é `test/387-guardas-fracos-e-prazo-do-debounce`, no worktree
  `.claude/worktrees/guardas-fracos-e-prazo-do-debounce`, sobre `19bde81` (= `origin/main`). O worktree de baseline é
  `.claude/worktrees/387-baseline`, destacado em `19bde81`.
- [x] 0.3 (repo) Baseline no `387-baseline`: `scripts/medicao/suite.sh --ignorado-reprova <387-baseline>
  <saida>/baseline build-api api build-workers workers build-inbox inbox`, e o `nomes-trx.py` em `nomes.txt`.
  - **Feito (18/12/2026, `19bde81`):** código 0.
    - `api`: 2644/2644, 0 ignorados, 392,4 s, CPU 32/67 (mín./mediana).
    - `workers`: 584/584, 0 ignorados, 194,3 s, CPU 97/100.
    - `inbox`: 371/371, 0 ignorados, 35,6 s, CPU 100/100.
    - O `nomes.txt` tem 3599 resultados.
- [x] 0.4 (repo) Reprodução dos quatro na `main` de hoje, pelo `guarda.py` no `387-baseline` (design, Context).
  - **Feito (18/12/2026):**
    - r-a, r-b e r-c passaram 3/3 com o defeito e 3/3 revertido;
    - o r-d travou em 4 de 4 rodadas, mortas no prazo de 240 s do invólucro, e ficou 3/3 verde revertido.
- [x] 0.5 (repo) Revisão da proposta pelo dono: aprovada em `0210fd0` (18/12/2026), com um ajuste.
  - Os prazos novos vêm de medida (D8): o `ReceiveDeadline` da D4 e as esperas dos passos 4 e 5 da D1.
  - E um comentário na #393: o invólucro com prazo mostrou o valor de uma rede de proteção, e a proposta é avaliar lá
    um limite largo por suíte para a F4d.
    - **Feito (18/12/2026):** o comentário está na #393.
- [x] 0.6 (repo) Imediatamente antes do apply, conferir os PRs abertos, as branches e os worktrees. Se a `main`
  avançou: merge (não rebase), e as linhas da tabela da D5 conferidas de novo.
  - **Feito (18/12/2026):** nenhum PR aberto; `origin/main` = `19bde81`, sem merge.

## 1. a — a corrida das duas varreduras (api)

- [x] 1.1 `FakeKnowledgeIndexingJobPublisher` com o gancho `BeforePublish`, nulo por padrão (D1).
- [x] 1.2 `TwoConcurrentSweeps_PublishEachRequestExactlyOnce`, com os passos da D1:
  - o host da segunda instância sobe antes;
  - o portão segura só a primeira publicação, e cada espera tem prazo;
  - o "solta" fica num `finally`;
  - o caso afirma que a segunda publicou 0 e que cada documento tem uma publicação.

  Sem o `Delay` de 150 ms. Registrar quantos pedidos a tabela tem antes da corrida (risco do lote, D1).

## 2. b — a liberação dos locks com duas em voo (workers)

- [x] 2.1 `BuildHost` com o parâmetro opcional `connectionString` (D2). Conferir pela compilação que os outros chamadores
  não mudam.
- [x] 2.2 `StopAsync_WithTwoExecutionsInFlight_…`:
  - o host recebe a string com `NoResetOnClose = true`;
  - a contagem fica onde está;
  - no fim, o `ClearPool` da string do host.

## 3. c — o detach do Contact (inbox)

- [x] 3.1 O interceptor de teste e o caso `FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName`
  (D3). O caso afirma:
  - um Contact só, com o nome desta chamada;
  - a Session aponta para ele;
  - o interceptor disparou uma vez.

## 4. d — o prazo do debounce (inbox)

- [x] 4.1 `ReceiveAsync` da `DebounceSessionSerializationTests` com o token de prazo de 10 s e a `TimeoutException`
  nomeada (D4).

## 5. Guardas (repo)

- [x] 5.1 `rascunhos/guardas.json` com g-a a g-d (D5), as linhas conferidas contra a árvore do apply.
- [x] 5.2 g-a, g-b e g-c pelo `guarda.py` no worktree da change: 3/3 com o defeito e 3/3 revertido, CPU 100.
- [x] 5.3 g-d pelo `guarda.py` com o invólucro (`MEDICAO_RODADA`, `PRAZO_RODADA=240`). Vale com 3/3 reprovando pelo
  caso, e com o `prazo.log` de toda rodada dizendo "dentro do prazo". Uma rodada morta pelo invólucro não conta.
- [x] 5.4 (repo) Medida dos prazos (D8):
  - as linhas `[prazo]` de todas as rodadas do apply em que os casos a e d rodam, com a CPU de cada rodada;
  - o máximo medido, o valor escolhido e a folga no design;
  - se 10 s não tiver a folga, o valor ajustado e os guardas g-a e g-d repetidos com ele.
- [x] 5.5 Registrar no design, em "O que o apply mudou", o resultado de cada guarda, com a saída e o `defeito.diff`.

## 6. Documentação (docs)

- [x] 6.1 `docs/inventario-testes.md`: as linhas das quatro classes, a exceção da linha da corrida do defeito 2 e a
  contagem do inbox (D6).
- [x] 6.2 `02-HISTORICO_E_STATUS.md`, antes do archive:
  - a decisão de cada um dos quatro, com o motivo e o guarda;
  - os três itens em aberto (a corrida das varreduras, a `TaskJobConsumerConcurrencyTests` e o detach do Contact) e o
    do caso que trava, fechados com referência a esta change.
- [x] 6.3 `CHANGELOG.md`, antes do archive.

## 7. Fechamento (repo)

- [x] 7.1 O seletor: `scripts/selecionar-testes.py --passos` sobre o diff, com a lista registrada.
- [x] 7.2 `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento` com `build-api api build-workers
  workers build-inbox inbox` e os passos do seletor. Pronto com código 0. Uma reprovação do `rt-inbox` segue a D7.
  - **Feito (18/12/2026):** código 0 em todos os passos. As tabelas estão no design, em "O que o apply mudou".
- [x] 7.3 Nomes: `compare-trx.py` da baseline contra o fechamento, por suíte, e os dois `nomes.txt`. A única diferença
  é o caso novo do inbox (D6).
- [x] 7.4 Archive com sync da spec `test-infrastructure`, depois dos docs do grupo 6.

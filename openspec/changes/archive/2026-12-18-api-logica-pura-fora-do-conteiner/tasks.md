**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/api-logica-pura-fora-do-conteiner/`, com a baseline, os guardas e o fechamento.
- **Rascunhos** (fora do git): `openspec/changes/archive/2026-12-18-api-logica-pura-fora-do-conteiner/rascunhos/`, com a tabela JSON dos
  guardas.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh`, uma de cada vez.
  Nenhum `dotnet test` direto. **Nada é editado, nem sync/archive, num worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz o app:** "(api)" só muda testes do `apps/api`, "(docs)" só documentação, "(repo)" registro ou
  conferência. **Nenhuma tarefa muda código de produção.** Os guardas mexem em produção (e no `nginx.conf`) só durante a
  rodada, com restauração pelo `guarda.py`.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F4b (16/12/2026):
  - o PR #391 está mesclado em `bfca1ce`;
  - a branch estava contida na `origin/main`, local e remota;
  - os worktrees `.claude/worktrees/ignorados-fora-do-skip` e `.claude/worktrees/384-baseline` foram removidos. O
    único arquivo fora do git, o `rascunhos/guardas.json` da F4b, foi lido antes e copiado para o scratchpad da sessão (depois movido para
    `~/.cache/buteco-agents/ignorados-fora-do-skip/`, pela regra do dono de 16/12/2026);
  - a branch local foi apagada com `-d`, e a remota `test/384-ignorados-fora-do-skip` também.
- [x] 0.2 (repo) A branch é `test/385-api-logica-pura-fora-do-conteiner`, no worktree
  `.claude/worktrees/api-logica-pura-fora-do-conteiner`, sobre `bfca1ce` (= `origin/main`). O worktree de baseline é
  `.claude/worktrees/385-baseline`, destacado em `bfca1ce`. Primeiro commit: a 7.3 da F4b marcada.
- [x] 0.3 (repo) Baseline do `apps/api` no worktree de baseline: `scripts/medicao/suite.sh --ignorado-reprova
  <385-baseline> <saida>/baseline build-api api`, e o `nomes-trx.py` em `nomes.txt`. Registrar a `contagem:`, o código
  de saída (esperado 0, zero ignorados) e os RabbitMQ e Postgres dos `podman events`.
  - **Feito (16/12/2026, `bfca1ce`):** código 0, `APROVADA`; `contagem: total 2644 aprovados 2644 reprovados 0
    ignorados 0`; 513,7 s; 25 `pgvector:pg18` e 2 `rabbitmq:4.3-management`; CPU mínima 41, mediana 60; 6 threads. O
    `nomes.txt` tem 2644 linhas, 24 delas das 8 classes.
- [x] 0.4 (repo) Revisão da proposta pelo dono (16/12/2026), aprovada em `41dec72` com três decisões:
  - `AgentCardSecuritySchemeTests` fica como está (D4); o critério do AHC não muda; o guarda dela sai;
  - a URL da `AgentCardEndpointTests` sai da url pública, com o guarda g9 (D3, D5);
  - na D1, a classe e o caso que afirmam o status pelo banco, e a perda declarada do texto desconhecido.
- [x] 0.5 (repo) Imediatamente antes do apply: PRs abertos, branches e worktrees. Se a `main` avançou: merge (não
  rebase), e as linhas da tabela da D5 conferidas de novo.
  - **Feito (16/12/2026):** nenhum PR aberto; `origin/main` = `bfca1ce`, sem merge.

## 1. Sem host (api)

- [x] 1.1 `IdentityTokenLifetimesTests` pela D1: composição pelo `AddIdentityIssuer` sem o configurer do anel; sem
  fixture. Decidir se o auxiliar vai para `Support/` com a `TokenEntryStorageHandlerTests`, e registrar.
  - **Decidido:** vai para `Support/IssuerServerOptionsComposition.cs`, compartilhado com a
    `TokenEntryStorageHandlerTests` (design, "O que o apply mudou").
- [x] 1.2 `UserStatusConversionTests` pela D1: o conversor do modelo, sem conexão; sai a `Fixture` aninhada. Conferir o
  requisito da spec `local-users` citado no comentário.

## 2. Host compartilhado (api)

- [x] 2.1 `ApiHostCompositionCollection`: o comentário cita as quatro novas; o critério não muda (D2).
- [x] 2.2 `CorsTests`, `HealthCheckTests` e `ServiceTokenDelegatingHandlerTests` para a coleção.
- [x] 2.3 `NginxNavigationEndpointsWithoutProviderTests` para a coleção, com `ApiFactoryFixture` no lugar da
  `LocalUsersFixture`.

## 3. Sem o RabbitMQ (api)

- [x] 3.1 `AgentCardEndpointTests` com `IClassFixture<ApiFactoryFixture>`, e a URL do `:149` pela `PublicBaseUrl` (D3).

## 4. Guardas (repo)

- [x] 4.1 `rascunhos/guardas.json` com g1, g2 e g4 a g9 (D5; o g3 saiu com a decisão do dono), com os trechos conferidos contra a árvore.
- [x] 4.2 `scripts/medicao/guarda.py` para cada um, no worktree da change, um de cada vez. Registrar no design: 3/3 com
  o defeito, 3/3 revertidos, o sha256 conferido e a árvore idêntica depois (`git status` limpo fora do que a change
  mudou).
  - **Feito:** os oito PROVADOS (16 e 17/12/2026); tabela no design, "O que o apply mudou". A 4.3 não se aplica.
- [x] 4.3 Se um não for PROVADO: a discriminação no worktree de baseline, e a classe volta à fixture anterior ou fica
  com o guarda fraco registrado no `02` (D5). **Não se aplica:** os oito foram PROVADOS.

## 5. Docs (docs)

- [x] 5.1 `docs/inventario-testes.md` pela D7, com os números medidos no fechamento.
- [x] 5.2 `scripts/check-docs.py` sem erro.

## 6. Pronto quando (repo)

- [x] 6.1 `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida>/fechamento build-api api`: código 0, zero
  reprovados e zero ignorados na `contagem:`. Registrar os RabbitMQ dos `podman events` (esperado: um a menos que a
  baseline).
  - **Feito (17/12/2026):** código 0, `contagem: total 2644 aprovados 2644 reprovados 0 ignorados 0`; 25 Postgres e
    **1 RabbitMQ** (2 na baseline).
- [x] 6.2 `compare-trx.py` contra a baseline (0.3) e o `nomes.txt` dos dois: nenhum caso sem par.
- [x] 6.3 `scripts/selecionar-testes.py --passos` sobre o diff da branch: registrar os passos.
- [x] 6.4 `openspec validate --specs --strict` sem erro.

## 7. Registro e archive (repo)

- [x] 7.1 Design, "O que o apply mudou": os guardas, a decisão do auxiliar da 1.1, os contêineres da rodada e qualquer
  premissa falsa.
- [x] 7.2 `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`, **antes** do archive.
- [x] 7.3 `/opsx:archive` com sync da `test-infrastructure`, e só então o push e o PR, com `Closes #385`.
  - **Feito (18/12/2026):** antes, as três suítes de `tests/` e o `scripts` escolhidos pelo seletor, com código 0 e zero
    ignorados (design, "O fechamento"). Sync do requisito "Lógica pura não sobe host nem banco próprio" na
    `test-infrastructure`; arquivada em `openspec/changes/archive/2026-12-18-api-logica-pura-fora-do-conteiner/`.

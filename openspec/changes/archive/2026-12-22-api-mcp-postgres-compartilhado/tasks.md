**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/api-mcp-postgres-compartilhado/`, com a baseline, as varreduras, os guardas e o
  fechamento.
- **Rascunhos** (fora do git): `openspec/changes/archive/2026-12-22-api-mcp-postgres-compartilhado/rascunhos/`, com a tabela JSON dos
  guardas.
- **Máquina:** o Mac, com a VM do Podman. As rodadas passam pelo lock do `scripts/medicao/suite.sh` (ou pelo
  `rodada.sh`, que o chama), uma de cada vez. Nenhum `dotnet test` direto. **Nada é editado, nem sync/archive, num
  worktree enquanto uma suíte roda nele.**
- **Cada tarefa diz o app:** "(api)" só muda testes do `apps/api`, "(api-prod)" muda produção do `apps/api` (só a
  mudança de lugar da D3), "(docs)" só documentação, "(repo)" registro ou conferência.

## 0. Preparação

- [x] 0.1 (repo) A #378 lida pela API REST; card movido para In progress (21/12/2026).
- [x] 0.2 (repo) A branch é `test/378-api-mcp-postgres-compartilhado`, no worktree
  `.claude/worktrees/api-mcp-postgres-compartilhado`, sobre `ea08cc8` (= `origin/main`). O worktree de baseline é
  `.claude/worktrees/378-baseline`, destacado em `ea08cc8`.
- [x] 0.3 (repo) Baseline do `apps/api` no worktree de baseline: `scripts/medicao/rodada.sh --ignorado-reprova
  <378-baseline> <saida>/baseline build-api api`, e o `nomes-trx.py` em `nomes.txt`. Registrar a `contagem:`, o código
  de saída (esperado 0, zero ignorados) e os Postgres e RabbitMQ dos `podman events`.
  - **Feito (21/12/2026, `ea08cc8`):** código 0, `APROVADA`; `contagem: total 2646 aprovados 2646 reprovados 0
    ignorados 0`; 601,0 s; 25 `pgvector:pg18` e 1 `rabbitmq:4.3-management`; CPU mínima 34, mediana 46 (verde vale com a
    CPU baixa); 6 threads. O `nomes.txt` tem 2646 casos, 14 deles da `McpServerDestinationTests`, da
    `McpServerRestrictedDestinationTests` e da `OwnContainerApiFactoryFixtureTests`.
- [x] 0.4 (repo) Varredura do servidor na baseline (D5) em `<saida>/varredura-baseline.txt`.
  - **Feito:** resultado na D5 do design.
- [x] 0.5 (repo) Revisão da proposta pelo dono, com a saída da D3 e a resposta sobre as outras D (D2).
  - **Feito (22/12/2026), sobre `1d85f94`:** D3, saída 1 (o registro numa função, só mudança de lugar, sem cópia no
    teste); D2, a `HttpClientHeaderRedactionTests` no host compartilhado de composição. O estudo `estudo/testes-rapidos`
    foi descartado pelo dono, com o worktree removido e a branch apagada.
- [x] 0.6 (repo) Imediatamente antes do apply: PRs abertos, branches e worktrees. Se a `main` avançou: merge (não
  rebase), e as linhas da D1 conferidas de novo.
  - **Feito (22/12/2026):** nenhum PR aberto; `origin/main` = `ea08cc8`, sem merge.

## 1. Banco do template (api)

- [x] 1.1 `McpConnectionTestFixture`: o contêiner próprio pelo `ApiSharedPostgres.Server.CreateFromTemplateAsync()`, o
  host descartado antes do banco; a configuração do host e os falsos ficam (D2).
- [x] 1.2 `McpDestinationFixture` (e a derivada): idem.
- [x] 1.3 `HttpToolTestFixture`: idem.
- [x] 1.4 `AgentMcpBindingEndpointsTests` e `McpServerEndpointsTests` para a `ApiFactoryFixture`.
- [x] 1.4a `HttpClientHeaderRedactionTests` para a `ApiHostCompositionCollection`; o comentário da coleção a cita (D2).
- [x] 1.5 Saem a `OwnContainerApiFactoryFixture`, o `UsesOwnContainer` e o ramo do contêiner na `ApiFactoryFixture`, e a
  `OwnContainerApiFactoryFixtureTests` com a coleção dela (D6).

## 2. Banco vazio (api)

- [x] 2.1 `McpServerAuthHeaderNameMigrationTests` e `McpServerOAuthMigrationTests` para a `SharedMigrationCollection`.
- [x] 2.2 Saem a `MigrationPostgresFixture` e a `MigrationPostgresCollection`; os comentários da
  `SharedMigrationCollection` e da `SharedMigrationDatabases` sem a exceção `[MCP]`.

## 3. As D fora do host e do banco (api, api-prod)

- [x] 3.1 (api-prod) O registro do `Program.cs:140-144` para `McpConnectionTesterHttpClient.Add`, chamado pelo
  `Program.cs` no mesmo ponto e na mesma ordem: só mudança de lugar (D3).
- [x] 3.2 (api) `McpServerDestinationTests`: os 8 métodos D compõem o `IMcpConnectionTester` pela função, com o DNS falso
  e o `VersionSpyHandler`, e a configuração do `appsettings.json` + `appsettings.Development.json`; sem fixture de
  classe. O `SavedServer_Discovery_WithLinkLocalIpv6_IsDestinationBlocked` cria e descarta o próprio host (MD, banco
  do template). Nomes iguais.
- [x] 3.3 (api) `McpServerRestrictedDestinationTests`: idem, com as duas opções desligadas.
- [x] 3.4 (api) Se a `McpRestrictedDestinationFixture` ficar sem uso, sai.
  - **Saiu:** só fornecia as sobrescritas, que foram para a `McpServerRestrictedDestinationTests` (design, "O que o
    apply mudou").

## 4. Guardas (repo)

- [x] 4.1 `rascunhos/guardas.json` com g1 e g2 (D4), os trechos conferidos contra a árvore; o caso nomeado do g2
  decidido pelo padrão de `DestinationPolicyOptions` da lib.
- [x] 4.2 `scripts/medicao/guarda.py` para cada um, no worktree da change, um de cada vez: 3/3 com o defeito, 3/3
  revertido, sha256 conferido, árvore idêntica depois.
  - **Feito (22/12/2026):** g1 e g2 PROVADOS, 3/3 e 3/3 com CPU 100; tabela no design, "O que o apply mudou".
- [x] 4.3 Se um não for PROVADO: discriminação no worktree de baseline, e a classe volta à fixture anterior ou fica com
  o guarda fraco registrado no `02` (spec, "Verde com o defeito também na infraestrutura anterior não volta").
  - **Não se aplica:** os dois foram PROVADOS.

## 5. Docs (docs)

- [x] 5.1 `docs/inventario-testes.md`: as 24 linhas pela D1, sem `[MCP]`; a marca sai das 4 que já estavam no template e
  das 21 U; a pendência da #341 fechada (as três do api pelo código de hoje); a linha da F2 e a da tabela "Destino por
  fatia"; a legenda sem `[MCP]`, com a data em que a frente fechou; os totais e a contagem de contêineres medida.
- [x] 5.2 `scripts/check-docs.py` sem erro.

## 6. Pronto quando (repo)

- [x] 6.1 `scripts/medicao/rodada.sh --ignorado-reprova <worktree> <saida>/fechamento build-api api`: código 0, zero
  reprovados e zero ignorados na `contagem:`. Registrar os Postgres e RabbitMQ dos `podman events` (esperado: 1 e 1;
  D7).
  - **Feito (22/12/2026):** código 0, `contagem: total 2645 aprovados 2645 reprovados 0 ignorados 0`; **1 Postgres e
    1 RabbitMQ** (25 e 1 na baseline).
- [x] 6.2 `compare-trx.py` contra a baseline (0.3) e o `nomes.txt` dos dois: nenhum caso sem par, salvo o da D6.
  - **Feito:** um caso sem par, o da D6; nenhum caso novo.
- [x] 6.3 Varredura do servidor no fechamento (D5) em `<saida>/varredura-fechamento.txt`; toda ocorrência restrita ao
  próprio banco.
- [x] 6.4 `scripts/selecionar-testes.py --passos` sobre o diff da branch, e cada passo escolhido além do `api` pelo
  `suite.sh --ignorado-reprova`, com código 0.
  - **Feito:** `rt-connectors`, `rt-crossapp` e `rt-inbox` com código 0; `scripts` com 6, pelo intermitente
    `test_chamar_ssh_que_nao_responde`, que reprovou também na baseline (`ea08cc8`) na discriminação, e 3/3 verdes na
    change depois (design, "O que o apply mudou"). O registro fica com o dono.
- [x] 6.5 `openspec validate --specs --strict` sem erro.

## 7. Registro e archive (repo)

- [x] 7.0 (repo) O diff completo do `Program.cs` e do `McpConnectionTesterHttpClient.cs` vai ao dono antes do sync e do
  archive, para conferir que é só mudança de lugar.
  - **Feito (22/12/2026):** o dono conferiu linha a linha e aprovou o apply (`5f79f04`). O intermitente do `scripts`
    virou a #406.
- [x] 7.1 Design, "O que o apply mudou": a saída da D3, os guardas, os contêineres da rodada, a varredura e qualquer
  premissa falsa.
- [x] 7.2 `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`, **antes** do archive.
- [x] 7.3 `/opsx:archive` com sync da `test-infrastructure`, e só então o push e o PR, com `Closes #378`.
  - **Feito (22/12/2026):** sync da `test-infrastructure` (sai o cenário da exceção; entram "Nenhuma classe do apps/api
    sobe Postgres próprio" e "Registro de produção composto sem host pela mesma função"); arquivada em
    `openspec/changes/archive/2026-12-22-api-mcp-postgres-compartilhado/`.

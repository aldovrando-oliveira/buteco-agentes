**Só testes do `apps/api`, `tests/Shared/`, `scripts/` e docs.** Nenhum arquivo de `apps/api/src/` fica alterado (os
defeitos da D5 são temporários e voltam pela cópia com `sha256`). Nenhuma classe `[MCP]` muda de caso, nome ou
asserção; as 3 da `ApiFactoryFixture` só trocam o tipo da fixture (design, D6). **Nada de commit** até o dono pedir.

**Parada** (convenção 9, critério da #219): parar e voltar ao dono se uma correção mudar comportamento ou contrato, ou
**reduzir cobertura** (caso removido, asserção afrouxada, tolerância maior, cenário retirado). Seguir e registrar se só
acrescentar teste ou cenário para pôr um guarda no lugar certo, ou tocar comentário ou documentação.

Scripts locais (fora do repo): `~/.cache/buteco-agents/bin/suite-leves.sh` (lock, CPU 100 e load < 8, `--no-build`,
`podman events`, veredito assimétrico) e `354-baseline.sh` (a série). Saídas em `~/.cache/buteco-agents/354-baseline/`
(baseline e série) e `~/.cache/buteco-agents/api-postgres-compartilhado/` (guardas, diagnóstico e fechamento).

**Critérios de aceite da F2** (seção 4 do `tasks.md` da #352, copiados): a F2 só fecha com os quatro.

- **Pool e banco desfeitos por classe:** no fim de cada classe, `NpgsqlConnection.ClearPool` da connection string dela e
  `DROP DATABASE … WITH (FORCE)`; um teste da própria fixture afirma que, terminada a classe, o banco não existe mais e
  nenhuma conexão aponta para ele.
- **Pico de conexões medido de novo, `max_connections` fixado por ele:** rodada à parte com o amostrador; padrão da
  imagem (100) se o pico couber em 50; senão o menor valor que deixe o pico em no máximo metade, no `design.md` com o
  pico e a folga; 1000 não é aceito sem essa medida.
- **`IdentityTokenPruneQueryPlanTests` em contêiner próprio**, com fixture só dela e banco vazio; conferida por rodada
  com `BUTECO_MEDICAO=1` da classe sozinha, aprovada, saída guardada.
- **A série alternada de fechamento** com `max_connections` no valor final.
- **O seletor conhece o arquivo vinculado:** mapeia o arquivo de `tests/Shared/` para toda suíte que o vincula por
  `<Compile Include … Link>`, com teste em `scripts/tests/test_selecionar_testes.py` (mudar só o arquivo seleciona cada
  suíte que o vincula, e nenhuma outra).
- **O arquivo vinculado não conhece app nenhum:** nenhum tipo de app; a migração do template e a imagem por parâmetro;
  compila sem alteração nos projetos que o vinculam.

## 0. Baseline e conferências (feitos na proposta)

- [x] 0.1 (repo) Worktree da baseline `.claude/worktrees/baseline-api-pg-compartilhado`, destacado em `02077dc` (`main`
  do dia, com o PR #361), árvore limpa. **Fica até o fim da série de fechamento** (o lado da baseline da série do fechamento roda nele, destacado no commit da série; D10).
- [x] 0.2 (apps/api) Baseline b1, b2 e b3 pelo `354-baseline.sh` (`build-api` e três rodadas `api`), saída completa em
  `~/.cache/buteco-agents/354-baseline/`, sem `grep`/`head` no cano. Por rodada: duração, casos, contêineres por imagem,
  CPU mín. e mediana, threads do `.trx`, veredito. Tabela no design.
  **Feito:** b1 e b3 INCONCLUSIVAS (reprovaram com CPU abaixo de 100), repetidas como b1r e b3r; APROVADAS b2, b1r e
  b3r: 491,9 / 407,7 / 526,5 s, 189 Postgres + 2 RabbitMQ, 6 threads; a b3r com 29 Postgres de fora da suíte na janela,
  fora da faixa comparável.
- [x] 0.3 (apps/api) Lista de casos por nome, por classe, do `.trx` da b2 (a primeira aprovada) em `354-baseline/nomes.txt`; duração por caso
  das classes de prazo (design, D10) em `354-baseline/prazo.txt`.
  **Feito:** 2313 casos em 258 classes, iguais nas cinco rodadas; 32 casos de prazo.
- [x] 0.3a (repo) Merge da `origin/main` (`bbd40f4`, #343) nesta branch, sem rebase e sem conflito. Conferências contra
  a `main` nova no design: D1 (contagens iguais; a #343 não criou classe com contêiner), D5 (só o item 3 moveu), D6 (a
  frente agora é #344–#349, sem branch que altere as 3 `[MCP]`). As 0.1–0.3 acima são histórico de `02077dc`.
- [x] 0.3c (repo) Merge da `origin/main` (`a272713`, #344), sem rebase e sem conflito. Reconferências contra a `main`
  nova no design:
  - D1 recontada: 186; 145 / 16 / 1 / 24; 11 `[conc]`;
  - D5: o item 3 moveu de novo (`:452` / `:865`); os itens 12 e 13 entraram;
  - D6: as `[MCP]` novas seguem o padrão;
  - D7 e a varredura: o `pg_stat_activity`;
  - D10 revista: comparação só na série do fechamento; sem baseline nova.
- [x] 0.3b (apps/api) Baseline nova sobre `bbd40f4` (hoje histórico e orientação, fora da comparação; D10), no mesmo worktree (agora destacado em `bbd40f4`, limpo) e no
  mesmo regime, em `~/.cache/buteco-agents/354-baseline-bbd40f4/`.
  **Feito:** b1, b2 e b3 APROVADAS e comparáveis: 638,4 / 484,1 / 468,8 s, 189 Postgres + 2 RabbitMQ, 6 threads.
  `nomes.txt` (da b1) com 2529 casos em 260 classes, iguais nas três; `prazo.txt` com 32 casos. As duas falhas da
  baseline de `02077dc` não reapareceram.
- [x] 0.4 (repo) Conferência da frente das Ferramentas (#340–#349) em 07/12/2026: nenhum PR aberto; #341 e #342
  fechadas; a branch `feat/343-operacoes-de-ferramenta` sem commit próprio, com a change não commitada no worktree dela
  (migration nova, testes no molde da `HttpToolTestFixture`). As `[MCP]` que derivam de fixture que a fatia muda: 3 da
  `ApiFactoryFixture` (vão para a `OwnContainerApiFactoryFixture`) e 2 da `MigrationPostgresCollection` (ficam nela).
  Escolha no design, D6. Repetir no fechamento (7.6).
- [x] 0.5 (repo) A POC contra a `main` de hoje (design, "A POC contra a `main` de hoje") e a varredura do servidor em
  `02077dc` (design, "Varredura"): só o `pg_locks` da `UserRoleChangeTests` vaza.
- [x] 0.5a (docs) Revisão do dono (07/12/2026), registrada no design: as 3 `[MCP]` para a
  `OwnContainerApiFactoryFixture` (D6); regra do seletor só para o arquivo novo (D8); regra de decisão da série
  pré-registrada e baseline comparável (D10); discriminação na fixture antiga e CPU 100 nas rodadas filtradas (D5).
  No `02`, o item em aberto de `tests/Shared/**` atualizado e as duas falhas da baseline como itens em aberto.
- [x] 0.5b (repo) Comentário no épico #340 (classe nova com `ApiFactoryFixture` vai para o servidor compartilhado; quem
  precisar de contêiner próprio usa a `OwnContainerApiFactoryFixture`), publicado em 07/12/2026.
- [ ] 0.7 (repo) Imediatamente antes da 1.1: conferir de novo que nenhuma branch aberta da #345–#349 altera:
  - `AgentMcpBindingEndpointsTests`, `McpServerEndpointsTests` ou `HttpClientHeaderRedactionTests` (as 3 da
    `OwnContainerApiFactoryFixture`);
  - nem a `AgentHttpToolBindingTests`.

  A conferência cobre branch remota, branch local e trabalho não commitado nos worktrees; a #343 e a #344 estão
  mescladas desde `a272713`. Na conferência da proposta (08/12/2026) não havia branch nenhuma da #345–#349. Se alguma alterar, parar e voltar ao dono.
- [ ] 0.6 (repo) Worktree `poc-pg-compartilhado` removido antes da tarefa 1.1 (é referência da F2 e está registrado no
  design da #352 e aqui), conferido um a um: nada fora dos 3 arquivos da POC do api e dos 3 do workers já descritos.

## 1. O arquivo vinculado (tests/Shared, apps/api)

- [ ] 1.1 (tests/Shared) `tests/Shared/SharedPostgresServer.cs` (design, D2): servidor por instância, template migrado
  por delegado uma vez e só no primeiro pedido de template, `CreateFromTemplateAsync`/`CreateEmptyAsync` com nome único e
  `CREATE DATABASE` serializado, `SharedDatabase.DisposeAsync` com `ClearPool` e `DROP DATABASE … WITH (FORCE)`, rótulo
  `buteco.tests.shared-postgres`, descarte no `ProcessExit`. Só `Npgsql` e `Testcontainers.PostgreSql`.
- [ ] 1.2 (apps/api) `Buteco.Api.Tests.csproj` com o `<Compile Include … Link>` do arquivo; `Support/ApiSharedPostgres.cs`
  com a instância do api (imagem `pgvector/pgvector:pg18`, delegado com `AppDbContext.MigrateAsync`) e o
  `max_connections` da D9 (constante; a variável de ambiente só para a rodada de diagnóstico).
- [ ] 1.3 (apps/api) `SharedPostgresServerTests` (teste da fixture): o banco de uma classe não existe mais depois do
  descarte e nenhuma sessão de `pg_stat_activity` aponta para ele; dois pedidos dão dois nomes; o banco vazio não tem
  `__EFMigrationsHistory` nem tabela do schema; o do template tem a última migration do assembly.

## 2. As fixtures do api no servidor compartilhado (apps/api, testes)

- [ ] 2.1 (apps/api) `ApiFactoryFixture`: banco do template com `MigratesOnInitialize`, vazio sem ele;
  `PostgresConnectionString` do banco da classe; descarte dos hosts derivados e depois do banco; `UsesOwnContainer`
  (design, D3). `NoProviderSameDatabaseHost` sem mudança de comportamento.
- [ ] 2.2 (apps/api) `Support/OwnContainerApiFactoryFixture.cs`; as 3 `[MCP]` (`AgentMcpBindingEndpointsTests`,
  `McpServerEndpointsTests`, `HttpClientHeaderRedactionTests`) passam a ela, só o tipo.
- [ ] 2.3 (apps/api) `AgentDeactivationFixture`, `AgentProviderRejectionFixture`, `NoProvidersConfiguredFixture` e o
  Postgres da `A2ATaskLifecycleFixture` no banco do template; o RabbitMQ da A2A fica.
- [ ] 2.4 (apps/api) `Support/LockWaits.cs`: `AdvisoryWaitersAsync` (o `pg_locks`, filtrado pelo próprio banco) e
  `BlockedBackendsAsync` (o `pg_stat_activity` da #344, com o mesmo texto). A `UserRoleChangeTests` e a
  `AgentHttpToolBindingTests.Concurrency.cs` esperam por ele (design, D7).
- [ ] 2.5 (apps/api) Cenários de servidor na `SharedPostgresServerTests` (design, D7): a espera vista no banco A não
  aparece na consulta do guarda rodada no banco B; o lock da chave do anel preso no banco A não impede um host com o
  banco B de carregar o anel; a espera em `pg_stat_activity` (linha em `FOR UPDATE` no banco A, outra sessão do A
  esperando) não aparece no `BlockedBackendsAsync` rodado no banco B e aparece no A.
- [ ] 2.6 (apps/api) Teste de apoio: uma `OwnContainerApiFactoryFixture` iniciada não cria banco no servidor
  compartilhado (a lista de bancos do servidor antes e depois) e tem connection string de outro host/porta.
- [ ] 2.7 (apps/api) Rodada da suíte completa de api no worktree da change, uma vez, antes dos guardas: aprovada,
  saída guardada; falha de infraestrutura (banco em uso, conexões) é corrigida aqui, sem tocar caso.

## 3. Migration e o teste de tempo (apps/api, testes)

- [ ] 3.1 (apps/api) `Support/SharedMigrationCollection.cs` e `SharedMigrationDatabases.cs` (design, D4), com o mesmo
  contrato da `MigrationPostgresFixture` e os bancos apagados no fim da coleção.
- [ ] 3.2 (apps/api) As 9 classes não `[MCP]` da `MigrationPostgresCollection`, fora a `QueryPlan`, trocam só o nome da
  coleção: `KnowledgeBaseContentMode`, `KnowledgeDocumentEvents`, `KnowledgeIndexingRequests`, `RejectionMetrics`,
  `ExtendIdentityKeyRetention`, `IdentityIssuerMigration`, `UserRoleMigration`, `IdentityTokenPruneConcurrency`,
  `IdentityKeyRingConcurrency`.
- [ ] 3.3 (apps/api) As 5 de `IAsyncLifetime` na classe (`AgentDescriptionAndSkills`, `AgentMcpServerAllowedTools`,
  `EmbeddingMetrics`, `ExecutionMetrics`, `LlmEnabledModels`) entram na coleção nova, com `CreateDatabaseAsync()` no
  lugar do contêiner.
- [ ] 3.4 (apps/api) `IdentityTokenPruneQueryPlanTests` com `QueryPlanPostgresFixture` (contêiner próprio, banco vazio,
  sem contêiner quando `BUTECO_MEDICAO` não é `1`); rodada da classe sozinha com `BUTECO_MEDICAO=1`, aprovada, saída em
  `api-postgres-compartilhado/query-plan/`.
- [ ] 3.5 (apps/api) `MigrationPostgresFixture`/`MigrationPostgresCollection`: o comentário diz que ficam só com as 2
  `[MCP]` até a frente fechar.

## 4. Prova das `[conc]` (apps/api, testes; defeitos temporários em apps/api/src)

Para cada linha da D5:

1. Cópia do arquivo de produção, com `sha256`.
2. O defeito sozinho, listado no log.
3. A classe filtrada em **3 rodadas válidas**, o caso nomeado reprovando em **todas**.
4. Revertido pela cópia, `sha256` conferido, **3 rodadas válidas verdes**.

**Toda rodada filtrada só conta com `CPU_Speed_Limit` 100 do início ao fim**, verde ou reprovada; sem isso é descartada
e repetida, e as descartadas ficam no log com a CPU mínima. Saída completa de cada rodada em
`api-postgres-compartilhado/guardas/conc-<n>/`.

**Se o defeito não reprovar 3/3 com a fixture nova** (design, D5, discriminação): as mesmas 3 rodadas válidas com o
mesmo defeito no worktree da baseline (fixture antiga), revertido lá pela cópia com `sha256`, saídas em
`guardas/conc-<n>/antiga/`.

- Reprova 3/3 lá: a classe volta à fixture antiga e o caso vai para "O que o apply mudou".
- Também falha só às vezes lá: guarda fraco pré-existente, registrado em "O que o apply mudou" e como item em aberto
  no `02`; a classe não volta.

- [ ] 4.1 (apps/api) Defeito 1, `KnowledgeBaseCatalogTests` (índice da pasta não único na migration).
- [ ] 4.2 (apps/api) Defeito 2, `KnowledgeDocumentCatalogTests` (varredura sem `FOR UPDATE SKIP LOCKED`).
- [ ] 4.3 (apps/api) Defeito 3, `KnowledgeDocumentCatalogTests` (sem token de concorrência, modelo e snapshot juntos).
- [ ] 4.4 (apps/api) Defeito 4, `UserEditTests` (sem o `catch` do 23505).
- [ ] 4.5 (apps/api) Defeito 5, `InvitationCreateTests` (sem o `catch` do 23505).
- [ ] 4.6 (apps/api) Defeito 6, `FederatedInvitationConcurrencyTests` (commit no lugar do rollback).
- [ ] 4.7 (apps/api) Defeito 7, `UserBootstrapWithoutEmailTests` (sem o lock do bootstrap).
- [ ] 4.8 (apps/api) Defeito 8, `UserRoleChangeTests` (troca de papel sem o lock; prova também o filtro do `pg_locks`).
- [ ] 4.9 (apps/api) Defeito 9, `UserDeactivationRoutesTests` (desativação sem o lock).
- [ ] 4.10 (apps/api) Defeito 10, `IdentityTokenPruneConcurrencyTests` (chave da rotação na limpeza).
- [ ] 4.11 (apps/api) Defeito 11, `IdentityKeyRingConcurrencyTests` (carga do anel sem o lock).
- [ ] 4.12 (apps/api) Defeito 12, `AgentHttpToolBindingTests` (o `PUT` sem o `FOR UPDATE` do agente; reprova a
  `Race3_TwoPutsOnTheSameAgent_TheLastWins_WithoutCollision`; prova também a espera filtrada do `pg_stat_activity`).
- [ ] 4.13 (apps/api) Defeito 13, `AgentHttpToolBindingTests` (índice `(AgentId, FunctionName)` não único na
  migration; reprova a `TheIndexRejectsACollisionWrittenStraightIntoTheDatabase`).
- [ ] 4.14 (apps/api) Defeito 14, `AgentHttpToolBindingTests` (as operações lidas sem o `FOR SHARE`; reprovam a
  `Race2_PutDuringARename_CopiesTheNewName` e a `Race4_OperationDeletedDuringThePut_Is400_NotA500`, as duas 3/3).
- [ ] 4.15 (apps/api) `git diff --stat apps/api/src` vazio depois da 4.14.

## 5. O seletor (scripts)

- [ ] 5.1 (scripts) `selecionar-testes.py`: `SERVIDOR_PG_COMPARTILHADO`, classificação própria antes de "tudo",
  `_exigir` e suíte completa de cada `_dono` (design, D8). O `NginxRouting.cs` continua em "tudo".
- [ ] 5.2 (scripts) `test_selecionar_testes.py`: só o arquivo novo seleciona `Buteco.Api.Tests` completo e não
  `Buteco.Inbox.Tests` nem `Buteco.Connectors.Tests`; arquivo ausente falha. Linha nova em `selecao-esperada.md`,
  **partindo da versão da `main` (`bbd40f4`, igual em `a272713`)**, em que o "tudo" já inclui o `Buteco.HttpToolContract.Tests` (#343). A
  linha nova e as conferências do teste do seletor contam com esse projeto; nenhuma linha da `main` é desfeita.
- [ ] 5.3 (scripts) `python3 -B -m unittest discover -s scripts/tests` aprovado.

## 6. `max_connections` (apps/api)

- [ ] 6.1 (apps/api) Amostrador adaptado (`~/.cache/buteco-agents/bin/354-diag.sh`, pelo rótulo do contêiner); rodada
  de diagnóstico da suíte completa, fora da série, com o servidor a 1000; pico, p95 e mediana de conexões de cliente,
  ativas e bancos abertos, e a CPU do contêiner, em `api-postgres-compartilhado/diag/`.
- [ ] 6.2 (apps/api) `max_connections` final pela regra (100 se o pico ≤ 50), escrito no design com o pico e a folga; a
  constante da 1.2 ajustada; sem 1000.

## 7. Fechamento

- [ ] 7.1 (apps/api) Série alternada no regime da baseline, `max_connections` final, change e baseline no mesmo commit
  da `main` (worktree de baseline destacado nele e limpo): (c1 b1), (b2 c2), (c3 b3), pelo `suite-leves.sh`, saída
  completa. Tabela por rodada (duração, casos, contêineres por imagem, CPU mín. e mediana,
  threads do `.trx`, veredito, comparável ou não e por quê).
  - A regra de decisão é a da D10, pré-registrada: 3 rodadas comparáveis por lado no mínimo, e a série continua
    alternando até haver. Só a série entra na comparação; as baselines de `02077dc` e `bbd40f4` são histórico.
  - `main` com mudança em `apps/api/`, `libs/`, `tests/` ou `scripts/` durante a série: a série recomeça sobre a `main`
    nova (D10).
  - Inconclusiva se repete.
  - As falhas da baseline, se reaparecerem, são comparadas com a baseline antes de concluir.
- [ ] 7.2 (repo) Varredura do estado do servidor de novo (a mesma da proposta), saída guardada; todo achado filtrado
  pelo banco ou fora do servidor compartilhado.
- [ ] 7.3 (apps/api) Nomes de caso iguais entre os dois lados da série (`diff` dos `.trx`); pares "com item"/"sem item" do
  inventário com os dois lados; classes de prazo lado a lado com a baseline (D10).
- [ ] 7.4 (apps/api) A lista das classes que recebem banco vazio (lida do código) igual às 16 da D1 e às `[vazio]` não
  `[MCP]` do inventário; o `podman events` do fechamento sem Postgres de classe fora das `[MCP]`, da `QueryPlan` (só com
  `BUTECO_MEDICAO`) e do servidor.
- [ ] 7.5 (apps/api) Decisão pela regra da D10, que não muda depois de ver os números:
  - ganho afirmado só se as faixas comparáveis não se sobrepõem;
  - o número declarado é a diferença das medianas, com as duas faixas;
  - faixas sobrepostas: série inconclusiva, ganho não afirmado.

  Depois, a comparação com a D4 da #352 ([M] −91,7 s, faixa −76 a −92, + [E] −10 a −15 s), com o desvio explicado.
- [ ] 7.6 (repo) Frente das Ferramentas conferida de novo; interseção nova registrada no design e na #354.
- [ ] 7.7 (tests/Shared, apps/workers) O arquivo vinculado sem tipo de app (grep guardado); compilado sem alteração num
  vínculo de prova no projeto do workers, desfeito depois (a F5 faz o vínculo de verdade).
- [ ] 7.8 (docs) `docs/inventario-testes.md`: destino das 161 classes do api que a fatia mudou (template, vazio,
  contêiner próprio) e as `[MCP]` com a fixture em que ficaram.
- [ ] 7.9 (docs) `docs/development.md`: a fixture do servidor compartilhado do api ("Rodar os testes") e a exceção do
  arquivo vinculado na tabela do seletor.
- [ ] 7.10 (docs) `02-HISTORICO_E_STATUS.md`, antes do archive:
  - a entrada da fatia (baseline, guardas, `max_connections`, série pela regra da D10, comparação com a D4);
  - os itens em aberto das falhas da baseline atualizados com o que o fechamento viu, sem contar como corrigidas sem
    prova;
  - os guardas fracos pré-existentes, se a discriminação da D5 achar algum.
- [ ] 7.11 (repo) `python3 scripts/check-docs.py`; `python3 scripts/selecionar-testes.py --passos` guardado em
  `selecao-de-testes.txt`, e os passos que ele pedir além do api rodados uma vez; `openspec validate
  api-postgres-compartilhado --strict`.
- [ ] 7.12 (repo) Archive com sync antes do PR (o requisito novo de `test-infrastructure`); worktree
  `baseline-api-pg-compartilhado` removido depois de a série estar no `02`.

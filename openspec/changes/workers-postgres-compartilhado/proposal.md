**Issue:** #355 (F5 da #352)

## Why

No `apps/workers`, cada uma das 29 classes com contêiner sobe o próprio Postgres e migra do zero (29 `pgvector` + 9
RabbitMQ numa rodada da suíte, baseline de 09/12/2026 sobre `07e2792`). A POC da #352 levou a suíte de 279,0 para
247,4 s com um servidor só (**[M] −31,6 s**, D4 da #352), com os mesmos RabbitMQ dos dois lados. A F2 (#354) criou o
arquivo vinculado `tests/Shared/SharedPostgresServer.cs` para isso; a F5 é o segundo consumidor dele (convenção 2) e
vem na ordem F1 → F2 → **F5** → F3 → F4.

## What Changes

Só `apps/workers/tests/`, `scripts/` e docs. **Nenhum arquivo de produção muda** (os defeitos da prova são temporários
e voltam pela cópia com `sha256`). **O `tests/Shared/SharedPostgresServer.cs` entra por vínculo, sem alteração.**
Nenhum caso sai, muda de nome ou de asserção.

- **Instância do workers, `Support/WorkerSharedPostgres.cs` (nova):** a imagem `pgvector/pgvector:pg18` e o delegado
  que migra o template com o `AppDbContext` do **próprio workers** (as 13 migrations espelho de
  `apps/workers/src/Buteco.Workers/Infrastructure/Migrations/`), sem depender das migrations do api. Vínculo do arquivo
  no `Buteco.Workers.Tests.csproj`.
- **Banco do template por classe, servidor compartilhado:**
  - as **20** classes da `WorkerPostgresFixture` (inclui as 3 `[MCP]` novas da #345 que a usam);
  - as **6** da `WorkerInfrastructureFixture` que ficam no padrão: as 5 não `[MCP]` (`TaskJobConsumer`,
    `AgentDelegationConcurrency`, `ConversationContextLockFailure`, `KnowledgeToolExecutionEndToEnd`, `WorkerTests`) e a
    `HttpToolEndToEndTests`, `[MCP]` nova da #345, pela regra da F2 para as `[MCP]` novas (design, D1 e D6). **Nessas, o
    Postgres vai ao servidor compartilhado e o RabbitMQ continua um contêiner próprio por classe**, subindo em paralelo
    com a criação do banco.
  - **Superfície da fixture igual:** `fixture.Postgres.GetConnectionString()` continua compilando (165 usos em 29
    arquivos), agora devolvendo a connection string do banco da classe (design, D3).
- **Banco vazio:** **nenhuma classe** do workers é `[vazio]`. Os três espelhos de schema afirmam o estado migrado, que
  o template é, e não a cadeia de migrations a partir do zero (design, D2). A prova é um defeito numa migration espelho
  que tem de chegar ao template e reprovar o espelho.
- **Ficam em contêiner próprio** as 3 `[MCP]` anteriores ao aviso da #340 (`McpToolExecutionEndToEnd`,
  `McpToolSetResolver`, `McpToolSetResolverOAuth`): passam a uma `OwnContainerWorkerInfrastructureFixture`, uma linha
  cada (só o tipo), como na F2.
- **Guardas que leem o servidor filtrados pelo próprio banco**: o `pg_locks` da `TaskJobConsumerTests`
  (`:990`) e o `pg_terminate_backend` sobre `pg_locks` da `ConversationContextLockFailureTests` (`:391`), numa classe de
  apoio com os cenários de outro banco e da mesma chave do lock de contexto em dois bancos (design, D5).
- **Prova pela convenção 15 das 4 `[conc]` do workers com a fixture nova** (6 defeitos): cada defeito sozinho, a classe
  filtrada em ≥3 rodadas válidas, revertido pela cópia com `sha256`; discriminação na baseline quando não reprovar 3/3
  (design, D4).
- **`max_connections`** pelo pico medido, preferindo o padrão da imagem (100) (design, D8).
- **`scripts/`:** nenhuma linha do seletor muda (a regra 9 lê os `<Compile Include … Link>`); o teste do seletor passa a
  afirmar que só o `SharedPostgresServer.cs` seleciona `Buteco.Api.Tests` **e** `Buteco.Workers.Tests` completos, e a
  `selecao-esperada.md` ganha o workers (design, D7).
- **`WorkerHostCollection`:** a coleção fica como está (nenhuma classe entra nem sai, #358); a referência e o limite de
  contenção do comentário são recalibrados pela série do fechamento, e a F5 entrega à #358 a janela da coleção e a
  duração das 4 classes de fora, nos dois lados (design, D9).
- **Docs:** `docs/inventario-testes.md` (destino das 29), `docs/development.md` (a fixture do workers, a regra 9 com os
  dois projetos, a máquina de medição e o critério de CPU em Linux), `02-HISTORICO_E_STATUS.md` (a entrada da fatia, a
  série contra a D4 da #352, o gatilho da #358).

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: o requisito "Fechamento da fatia mede contra a baseline" passa a exigir que a definição de
  rodada comparável (critério de CPU da máquina, com a fonte quando não há `CPU_Speed_Limit`, e regra de contêineres na
  janela) seja registrada antes da série, com o mínimo de rodadas por lado. Os demais requisitos a fatia cumpre sem
  mudar texto; o do arquivo vinculado já fala de "cada projeto que o vincula", e o workers passa a ser o segundo.

## Impact

- **`apps/workers` (só testes):** `Support/WorkerPostgresFixture.cs`, `Support/WorkerInfrastructureFixture.cs`,
  `Support/WorkerHostCollection.cs` (só o comentário de calibração); novos `Support/WorkerSharedPostgres.cs`,
  `Support/ClassDatabase.cs`, `Support/OwnContainerWorkerInfrastructureFixture.cs`, `Support/ContextAdvisoryLocks.cs`,
  `WorkerSharedPostgresTests.cs`; `TaskJobConsumerTests.cs` e `ConversationContextLockFailureTests.cs` (a consulta vai
  para a classe de apoio); 3 `[MCP]` (só o tipo da fixture); `Buteco.Workers.Tests.csproj` (vínculo).
- **`tests/Shared/`:** nada muda.
- **`scripts/`:** `tests/test_selecionar_testes.py`, `tests/selecao-esperada.md`.
- **Frente das Ferramentas:** a #345 foi mesclada (PR #367, `07e2792`) e está na base desta branch. Ela não tocou
  `WorkerInfrastructureFixture`, `WorkerPostgresFixture` nem `WorkerHostCollection`; acrescentou 4 classes `[MCP]` com
  contêiner (as 3 da `WorkerPostgresFixture` e a `HttpToolEndToEndTests`), o registro do resolvedor nulo das
  Ferramentas em 12 classes (1 a 3 linhas cada) e casos novos na `AgentToolNamespaceTests`. Não há branch local nem remota da #346–#349 (design, D6).
- **Máquina de medição:** a F5 mede no `srvlnxllm` (Linux, Docker, 16 threads, 7 GiB), não no Mac da F2, por decisão do
  dono; os números não se comparam com os da F2 nem com os da POC, só dentro da série (design, D10).
- **Ganho esperado:** [M] −31,6 s (D4 da #352, medido no Mac). A comparação é só a série alternada do fechamento, com os
  dois lados no mesmo commit (design, D10).

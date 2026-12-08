**Issue:** #354 (F2 da #352)

## Why

No `apps/api`, cada classe de teste sobe o próprio Postgres e migra do zero: são 186 Postgres numa rodada da suíte
(série da #352, 06/12/2026), e o custo fixo de ~9 s por classe ocupa a maior parte da parede. A POC da #352, com um
servidor por processo e banco por classe copiado de um template, levou a suíte de 420,4 para 328,7 s na mediana
(**[M] −91,7 s**, faixa −76 a −92 s, 6 threads), e a parte que ela não levou ao servidor compartilhado foi estimada em
**[E] −10 a −15 s** (D4 da #352). É a segunda fatia (F2) da ordem F1 → F2 → F5 → F3 → F4, e cria o arquivo de
`tests/Shared/` que a F5 (workers) e a F3 (inbox e `tests/`) vão vincular.

## What Changes

Só `apps/api/tests/`, `tests/Shared/`, `scripts/` e docs. **Nenhum arquivo de produção muda** (os defeitos da prova são
temporários e voltam pela cópia com `sha256`). **As `[MCP]` anteriores ao aviso da #340 ficam no contêiner em que estão**: as 3 da
`ApiFactoryFixture` passam à `OwnContainerApiFactoryFixture`, uma linha cada. A `[MCP]` nova da #344
(`AgentHttpToolBindingTests`) segue o padrão (design, D6). Nenhum caso sai, muda de nome ou de asserção.

- **Arquivo vinculado novo, `tests/Shared/SharedPostgresServer.cs`**, por `<Compile Include … Link>` no projeto de
  teste do api: um servidor Postgres por processo, o template migrado uma vez por um delegado do app, banco do template
  ou banco vazio por pedido, nome único, e o pool fechado e o banco apagado no fim (`ClearPool`,
  `DROP DATABASE … WITH (FORCE)`). Não referencia tipo de app nenhum: recebe a imagem e o delegado da migração.
- **Banco do template por classe** nas fixtures que montam o próprio Postgres e migram:
  - a `ApiFactoryFixture` e todas as derivadas, inclusive a `AgentHttpToolBindingTests`, `[MCP]` nova da #344;
  - `AgentDeactivationFixture`, `AgentProviderRejectionFixture`, `NoProvidersConfiguredFixture`;
  - o Postgres da `A2ATaskLifecycleFixture` (o RabbitMQ dela fica).
- **Banco vazio no mesmo servidor** para as exceções `[vazio]` do api que não são `[MCP]`:
  - quem desliga `MigratesOnInitialize`: `IdentityKeyRingGateTests` e `AgentBeforeCurationMigrationTests`;
  - as 5 classes de migration com `IAsyncLifetime` na classe (hoje um contêiner por **teste**);
  - 9 das 12 classes da `MigrationPostgresCollection` (todas menos as 2 `[MCP]` e a `IdentityTokenPruneQueryPlanTests`),
    que passam a uma coleção nova no servidor compartilhado.
- **Ficam em contêiner próprio:**
  - `IdentityTokenPruneQueryPlanTests`, numa fixture só dela, com banco vazio (afirma tempo de `EXPLAIN ANALYZE`);
  - as 5 `[MCP]` que derivam de fixture que a fatia muda: as 3 da `ApiFactoryFixture` vão para uma subclasse que
    mantém o contêiner próprio (troca só do tipo no `IClassFixture`), e as 2 da `MigrationPostgresCollection`
    continuam nela, que mantém o contêiner. É o "manter na fixture antiga" da D10 da #352 (design, D6);
  - as fixtures `[MCP]` (`McpConnectionTestFixture`, `McpDestinationFixture`, `HttpToolTestFixture`), intocadas.
- **Guarda que lê o servidor filtrado pelo próprio banco:**
  - o `pg_locks` da `UserRoleChangeTests`, que vaza para os outros bancos;
  - o `pg_stat_activity` da `AgentHttpToolBindingTests`, já filtrado.

  As duas consultas vão para uma classe de apoio, com os cenários de espera em outro banco e da mesma chave em dois
  bancos.
- **Prova pela convenção 15** das 11 classes `[conc]` do api com a fixture nova (14 defeitos): cada defeito sozinho, em
  pelo menos 3 rodadas, revertido pela cópia com `sha256` (design, D5).
- **`max_connections`** pelo pico medido com os bancos apagados por classe, preferindo o padrão da imagem (100).
- **`scripts/selecionar-testes.py`**: o arquivo novo seleciona a suíte completa de cada projeto que o vincula, e nenhuma
  outra, com teste do seletor. O `tests/Shared/NginxRouting.cs` continua em "tudo" (decisão anterior do dono).
- **Docs:** `docs/inventario-testes.md` (destino das classes), `docs/development.md` (a fixture e a regra do seletor),
  `02-HISTORICO_E_STATUS.md` (a entrada da fatia, com a série contra a D4).

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: um requisito novo, "Fixture do servidor compartilhado em arquivo vinculado, sem tipo de app e
  conhecida pelo seletor" (design, D2 e D8). Os requisitos que vieram da #352 não mudam; a fatia os cumpre ("Reuso de
  servidor com banco próprio por classe", "Teste que afirma tempo de execução no Postgres não divide servidor", "Teste
  não altera nem lê o servidor fora do próprio banco", "Migrations e acordo entre apps partem do schema vazio", "Troca de
  infraestrutura prova que o teste ainda pega o defeito", "A migração não perde caso nem par" e "Fechamento da fatia
  mede contra a baseline").

## Impact

- **`apps/api` (só testes):** `Support/ApiFactoryFixture.cs`, `Support/MigrationPostgresFixture.cs` e as quatro
  fixtures de Postgres próprio; uma coleção e duas fixtures novas (migration no servidor compartilhado, contêiner
  próprio do `QueryPlan` e do `[MCP]`); 5 classes de migration, 10 da coleção de migration (9 de coleção e a `QueryPlan` de fixture), a `UserRoleChangeTests` e
  3 `[MCP]` (só o tipo da fixture); `Buteco.Api.Tests.csproj` com o vínculo.
- **`tests/Shared/`:** `SharedPostgresServer.cs`, novo.
- **`scripts/`:** `selecionar-testes.py`, `tests/test_selecionar_testes.py`, `tests/selecao-esperada.md`.
- **Frente das Ferramentas (#340–#349):** a #343 e a #344 foram mescladas (PRs #362 e #363, `a272713`) e entraram
  nesta branch por merge.
  - As migrations delas entram no template sem mudança aqui.
  - A classe nova da #344 com contêiner, `AgentHttpToolBindingTests`, segue o padrão (design, D1 e D6).
  - A frente agora é #345–#349, sem branch que toque as 3 `[MCP]` da `OwnContainerApiFactoryFixture` nem a
    `AgentHttpToolBindingTests`.
- **Ganho esperado:** [M] −91,7 s + [E] −10 a −15 s (D4 da #352). A comparação é só a série alternada do fechamento,
  com os dois lados no mesmo commit (design, D10).

**Issue:** #378. Fecha a pendência das classes `[MCP]` do `apps/api` no `docs/inventario-testes.md`, deixada fora das
fatias da #352 até a frente das Ferramentas (#340–#349) fechar. Usa os roteiros de `scripts/medicao/`.

## Why

A frente das Ferramentas fechou com a #349 (PR #377, 11/12/2026), e o `apps/workers` já perdeu a marca `[MCP]` na F5
(#355). No `apps/api`, 24 classes com contêiner ainda ficam fora do servidor compartilhado por causa dela: 23 sobem
Postgres próprio, e a `OwnContainerApiFactoryFixtureTests` (teste de apoio) sobe mais um para provar a exceção. É o que
faz o api ter 25 Postgres por rodada, e não 1 (`docs/inventario-testes.md`, seção da F2). Além disso, a pendência da
#341 (cinco classes que testam código que saiu do domínio MCP) só existe no inventário, e três delas estão no api.

**A #378 pedia só documentação.** O dono ampliou o escopo (pedido de 21/12/2026): a classificação pela asserção e a
migração entram na mesma change, e a #378 fecha com ela.

**O ganho de tempo não é promessa.** Como na F4a1 (#385), esta change não tem série de duração, e o "Pronto quando" não
fala de tempo. O que ela mede é a contagem de contêineres antes e depois, pelos `podman events` da rodada.

## What Changes

**Um arquivo de produção muda, só de lugar** (decisão do dono, 22/12/2026): o registro do cliente do
`McpConnectionTester`, hoje inline no `Program.cs:140-144`, passa para uma função que o `Program.cs` chama no mesmo ponto
e na mesma ordem (D3). Nada mais de produção muda.

### Classificação, pela asserção (design, D1; tabela completa no design)

| Categoria | Classes com contêiner `[MCP]` hoje fora do servidor compartilhado |
|---|---|
| **A** (6) | `AgentMcpBindingEndpoints` (SQL emitido, collation), `McpServerEndpoints` (SQL emitido, SQL cru), `McpServerOAuthEndpoints` (SQL cru na coluna), `HttpToolCatalog` (SQL cru, `json`), `McpServerAuthHeaderNameMigration` e `McpServerOAuthMigration` (migração, `[vazio]`) |
| **B** (13) | `AgentMcpBindingToolValidation`, `McpAuthHeaderValidation`, `McpConnectionTestEndpoints`, `McpServerSavedCredentialRecheck`, `McpOAuthValidation`, `McpServerCustomHeaderConnection`, `McpServerOAuthConnection`, `McpServerResultMessage`, `McpServerToolsEndpoint`, `McpServerUrlChangeByRole`, `McpServerUrlChange`, `McpServerUrlFormat`; e a `McpServerDestination`, **B por um caso só** (o `:61`, que salva), com os outros 8 métodos D |
| **D** (5) | `McpServerRestrictedDestination`, `McpServerOAuthDestination`, `HttpToolTokenDestination`, `McpConnectionTesterListTools`, `HttpClientHeaderRedaction` |

Total 24. O caso decisivo de cada uma, com arquivo e linha, está no design (D1).

**As três da pendência da #341 no api**, pelo código de hoje:

- `McpOAuthTokenClientTests`: testa o `OAuthTokenClient` (`OutboundAuth/`), sem contêiner: **U**;
- `McpOAuthValidationTests`: testa as `OAuthClientCredentialsRules` (`OutboundAuth/`) pela rota `POST /mcp-servers`: **B**;
- `McpAuthHeaderValidationTests`: testa as `OutboundAuthHeaderRules` (`OutboundAuth/`) pela rota `POST /mcp-servers`: **B**.

As duas do workers (`McpOAuthTokenCache`, `McpOAuthBearerHandler`) já saíram da marca na F5.

A marca `[MCP]` sai também das 4 classes `[MCP]` que já estão no banco do template (`AgentHttpToolBinding`,
`HttpToolOperationTest`, `HttpToolOperationCount`, `HttpToolOperationSecretKeptWireAgreement`) e das 21 unitárias U,
sem mudança de código.

### Destino (design, D2)

| Hoje | Vai para | Classes |
|---|---|---|
| `McpConnectionTestFixture` (Postgres próprio) | **banco do template** no servidor compartilhado | as 14 da MCT |
| `McpDestinationFixture` e a derivada `McpRestrictedDestinationFixture` | **banco do template** | `McpServerOAuthDestination`, `HttpToolTokenDestination`, e o caso `:61` da `McpServerDestination` (D3) |
| `HttpToolTestFixture` | **banco do template** | `HttpToolCatalog` |
| `OwnContainerApiFactoryFixture` | **`ApiFactoryFixture`** (banco do template) | `AgentMcpBindingEndpoints`, `McpServerEndpoints` |
| `OwnContainerApiFactoryFixture` | **host compartilhado de composição** (`ApiHostCompositionCollection`), sem banco próprio, como a `CorsTests` e a `HealthCheckTests` na F4a1 (decisão do dono, 22/12/2026) | `HttpClientHeaderRedaction` |
| `MigrationPostgresCollection` (contêiner próprio) | **banco vazio**, `SharedMigrationCollection` | as 2 de migração |

- Os servidores falsos de MCP e de HTTP das fixtures continuam: `FakeMcpServerHttpMessageHandler`,
  `FakeOAuthTokenEndpointHandler`, o DNS falso, o `VersionSpyHandler`, o `TokenShortCircuit` e a captura de log.
- **Saem, por ficarem sem uso:** a `OwnContainerApiFactoryFixture`, o `UsesOwnContainer` da `ApiFactoryFixture`, a
  `MigrationPostgresFixture` e a `MigrationPostgresCollection`. Com elas sai o teste de apoio
  `OwnContainerApiFactoryFixtureTests.AnOwnContainerFixture_CreatesNoDatabaseOnTheSharedServer_AndPointsElsewhere`, que
  prova a exceção que deixa de existir. **É o único caso sem par no `compare-trx`**, declarado (D6).

### As D: fora do host e do banco (design, D3; decisão do dono, 22/12/2026)

Os 8 métodos D da `McpServerDestinationTests` e os 2 da `McpServerRestrictedDestinationTests` passam a compor o
`IMcpConnectionTester` pelo **registro real** do cliente nomeado, com o DNS falso, sem host e sem banco, como a F4a1 fez
com a `IdentityTokenLifetimesTests`. O caso `:61`, que salva, cria e descarta o próprio host com banco do template
(cenário "Caso de lógica pura não muda de classe"). Nomes de caso preservados.

O registro está inline no `Program.cs:140-144` e não é alcançável sem host. **Ele vai para uma função**,
`McpConnectionTesterHttpClient.Add`, no padrão do `HttpToolOperationTestHttpClient.Add` (change testar-operacao, D9). O
`Program.cs` a chama no mesmo ponto e na mesma ordem; opções, handlers, nome do cliente e ordem do registro não mudam. As
duas classes usam essa mesma função, sem cópia. Não é porta criada só para teste (design, D3): não cria interface nem
abstração, só dá nome a um registro que já existe, e o repositório já tem o precedente.

### Concorrência e guardas (design, D4)

- **Nenhuma das 24 é `[conc]`**: nenhuma corrida, `xmin`, lock consultivo, `FOR UPDATE` ou espera em `pg_locks`/
  `pg_stat_activity` nos arquivos das classes e das fixtures (varredura no design). Por isso não há guarda de fixture.
- **Para as D extraídas**, um defeito por classe pelo `scripts/medicao/guarda.py`: 3/3 reprovando com o defeito, 3/3
  aprovando revertido, CPU 100 do início ao fim, e a discriminação na baseline se algum ficar verde.

### Varredura do servidor (design, D5)

`pg_locks`, `pg_stat_activity`, `pg_terminate_backend`, `ALTER SYSTEM/ROLE/DATABASE`, `CREATE ROLE/EXTENSION/DATABASE`,
`template1` e `pg_settings` nas classes que entram e no código de teste que elas chamam, na baseline e no fechamento,
com a saída guardada. Na leitura desta proposta, a única ocorrência é o `CREATE DATABASE` da `MigrationPostgresFixture`,
que sai.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: sai o cenário "Classe deixada fora do reuso não alcança o servidor compartilhado" (a fixture de
  contêiner próprio deixa de existir); requisito novo "Nenhuma classe do apps/api sobe Postgres próprio"; e requisito
  novo "Registro de produção composto sem host pela mesma função": a classe sem host que afirma o registro de um
  cliente HTTP compõe a função que o `Program.cs` chama, nunca uma cópia.

## Impact

- **`apps/api` (testes):** as 24 classes, as fixtures `McpConnectionTestFixture`, `McpDestinationFixture`,
  `HttpToolTestFixture` (trocam só o contêiner pelo banco do template, sem mudar a configuração do host; D2), a `ApiFactoryFixture` (sai o `UsesOwnContainer`), e
  as quatro que saem. Os casos e os nomes ficam, salvo o teste de apoio da exceção.
- **`apps/api` (produção):** `Program.cs` (as linhas 140-144 viram uma chamada) e o arquivo novo
  `McpServers/Connectivity/McpConnectionTesterHttpClient.cs`. Só mudança de lugar, sem mudança de comportamento.
- **Contêineres numa rodada do `apps/api`:** na baseline, 25 Postgres (o servidor, 23 `[MCP]` e o teste de apoio) e 1
  RabbitMQ (a `A2ATaskLifecycleFixture`). No fechamento, esperado: **1 Postgres** e 1 RabbitMQ. Os números valem pelos
  `podman events`, não por esta projeção.
- **Docs:** `docs/inventario-testes.md` (sem nenhuma `[MCP]` no api, a pendência da #341 fechada, os totais); no
  archive, `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`.
- **Fora:** `apps/workers` (feito na F5), `apps/inbox` e `tests/` (nenhuma `[MCP]`), renomear classes `Mcp*` que testam
  `OutboundAuth/` (pode ser proposto, por change própria), e a extração das outras três D (D2).
- **Pronto quando:**
  - a suíte do `apps/api`, e as que o `scripts/selecionar-testes.py --passos` escolher sobre o diff da branch, pelo
    `scripts/medicao/suite.sh --ignorado-reprova`, saem com código 0;
  - o `compare-trx.py` contra a baseline não tem caso sem par, salvo o teste de apoio declarado (D6);
  - o `docs/inventario-testes.md` não tem nenhuma `[MCP]` no `apps/api`;
  - o PR leva `Closes #378`.

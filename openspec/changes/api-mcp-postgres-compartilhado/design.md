## Context

A F2 (#354, `api-postgres-compartilhado`) levou o `apps/api` ao servidor Postgres compartilhado por processo, com banco
próprio por classe copiado do template (`tests/Shared/SharedPostgresServer.cs`, instância em
`Support/ApiSharedPostgres.cs`). Ficaram de fora, por decisão daquela change (D6), as classes `[MCP]` anteriores ao
aviso da #340: a frente das Ferramentas (#340–#349) ainda mexia nelas. A frente fechou com a #349 (PR #377,
11/12/2026). O `apps/workers` tirou a marca na F5 (#355, 14/12/2026). No `apps/api` sobram:

| Fixture de hoje | Contêiner | Classes |
|---|---|---|
| `McpConnectionTestFixture` (MCT) | Postgres próprio por classe | 14 |
| `McpDestinationFixture` (MD) e `McpRestrictedDestinationFixture` | Postgres próprio por classe | 4 |
| `HttpToolTestFixture` (HTF) | Postgres próprio | 1 |
| `OwnContainerApiFactoryFixture` (OCAFF) | Postgres próprio por classe | 3 |
| `MigrationPostgresCollection` / `MigrationPostgresFixture` (MPC) | 1 Postgres para a coleção | 2 |

São 23 Postgres por rodada, mais o do teste de apoio `OwnContainerApiFactoryFixtureTests` e o servidor compartilhado:
os 25 medidos no fechamento da F4a1 (#385, 17/12/2026). A baseline desta change, em `ea08cc8`, fica na tarefa 0.3.

**Regras que valem** (convenção 5 do `01-ARQUITETURA_E_CONVENCOES.md`; spec `test-infrastructure`): reuso de servidor
com banco próprio por classe vale também para as classes A, com as condições (a) a (e); classe de migração parte do
schema vazio; classe `[conc]` prova o guarda na troca de fixture; dublê só nas formas aceitas, sem porta de produção
para o teste; lógica pura sai do host e do banco quando alcançável sem mudar produção (F4a1).

**Pedido do dono (21/12/2026):** classificação pela asserção, tirando a marca; destino banco do template para MCT, MD e
derivada, HTF e OCAFF (que sai se ficar sem uso), banco vazio para as 2 de migração; servidores falsos ficam; as D da
`McpServerDestinationTests` (8 métodos) e a `McpServerRestrictedDestinationTests` fora do host e do banco, como na
F4a1; sem promessa de tempo; sem mudança de produção, e se precisar, parar e trazer ao dono.

## Goals / Non-Goals

**Goals:**

- Nenhuma classe `[MCP]` no `apps/api` do inventário; cada uma com categoria e caso decisivo citado.
- Nenhum Postgres próprio no `apps/api`: um só, o servidor compartilhado.
- As D pedidas fora do host e do banco, com guarda por classe, se o dono decidir a D3.
- Os nomes de caso iguais aos da baseline, salvo o teste de apoio da exceção que deixa de existir (D6).

**Non-Goals:**

- Série de duração e ganho de tempo (como na F4a1).
- Extrair as outras D (`McpServerOAuthDestination`, `HttpToolTokenDestination`, `McpConnectionTesterListTools`,
  `HttpClientHeaderRedaction`): vão ao banco do template, pelo pedido (D2).
- Renomear as classes `Mcp*` que testam `OutboundAuth/`.
- `apps/workers`, `apps/inbox`, `tests/`.

## Decisions

### D1. A classificação, pela asserção

Leitura em `ea08cc8`. "Caso decisivo" é o que decide a categoria: o que segura a classe A no motor, ou o que mostra
que o banco é só armazenamento (B), ou que nenhum caso precisa do banco (D). Linha = a do método.

| Classe | Fixture | Cat. | Caso decisivo (arquivo:linha) e por quê |
|---|---|---|---|
| `AgentMcpBindingEndpointsTests` | OCAFF | A | `McpServersQuery_EmitsTieBreakAsLastOrderByTerm` (`AgentMcpBindingEndpointsTests.cs:259`): SQL emitido pelo `SqlCapture`; `McpServers_OrderedByDatabaseCollation_MatchesAcrossBothSurfaces` (`:291`): collation |
| `McpServerEndpointsTests` | OCAFF | A | `McpServerCatalogQuery_EmitsTieBreakAsLastOrderByTerm` (`McpServerEndpointsTests.cs:41`): SQL emitido; `AuthType` lido por SQL cru (`:339`) |
| `HttpClientHeaderRedactionTests` | OCAFF | D | `McpConnectionTesterClient_RedactsHeaderValuesInLogs` (`HttpClientHeaderRedactionTests.cs:32`): lê as `HttpClientFactoryOptions` do DI; nenhum caso toca o banco |
| `McpServerAuthHeaderNameMigrationTests` `[vazio]` | MPC | A | `ExistingBearerTokenServer_IsReadWithNullAuthHeaderName_AfterMigration` (`:24`): migra até a anterior pelo `IMigrator`, grava e migra |
| `McpServerOAuthMigrationTests` `[vazio]` | MPC | A | `AServerSavedBeforeTheMigration_ReadsTheSixColumnsAsNull` (`:23`): idem |
| `McpServerOAuthEndpointsTests` | MCT | A | `TheColumns_HoldTheMemberNames` (`McpServerOAuthEndpointsTests.cs:90`): `AuthType`/`OAuthClientAuthMethod` por SQL cru (o formato do conversor). Os outros 21 são B |
| `AgentMcpBindingToolValidationTests` | MCT | B | `ReplaceAgentMcpServers_ToolNotOfferedByServer_ReturnsValidationProblemAndKeepsExistingLinks` (`:44`): o banco guarda os vínculos |
| `McpAuthHeaderValidationTests` | MCT | B | `CreateCustomHeader_RejectedHeaderName_ReturnsValidationProblemWithoutCreating` (`:54`): 400 pelas `OutboundAuthHeaderRules` (`OutboundAuth/`, pendência da #341) |
| `McpConnectionTestEndpointsTests` | MCT | B | `TestSavedConfig_CredentialDecryptionFailure_ReturnsFailureWithoutNetworkAttempt` (`:192`): o `UPDATE` cru só corrompe a credencial (arranjo) |
| `McpServerSavedCredentialRecheckTests` | MCT | B | `SavedBearerWithLineBreak_TestAndTools_ReturnTheOwnReason_WithoutAnyRequestOrTheValue` (`:37`): o SQL cru só semeia a linha (`:117`) |
| `McpOAuthValidationTests` | MCT | B | `TokenUrlWithUserInfo_IsRejected_WithoutEchoingIt` (`:59`): 400 pelas `OAuthClientCredentialsRules` (`OutboundAuth/`, pendência da #341) |
| `McpServerCustomHeaderConnectionTests` | MCT | B | `Update_BearerToCustomHeader_WithoutCredential_Returns400AndKeepsTheRecordUntouched` (`:202`); SQL cru (`:264`) só arranjo |
| `McpServerOAuthConnectionTests` | MCT | B | `ACredentialThatCannotBeDecrypted_AsksForNoToken` (`:213`); SQL cru (`:244`) só arranjo |
| `McpServerResultMessageTests` | MCT | B | `SavedCustomHeaderServer_Answering308_IsRedirectRefused_AndNothingGoesToTheLocation` (`:83`); a maioria é classificação pura |
| `McpServerToolsEndpointTests` | MCT | B | `ListTools_InactiveMcpServer_StillExecutesDiscovery` (`:87`) |
| `McpServerUrlChangeByRoleTests` | MCT | B | `DemotedAdmin_WithTheTokenStillAdmin_Gets400` (`:102`): o papel gravado contra o do token |
| `McpServerUrlChangeTests` | MCT | B | `Update_BearerToken_WithBlankCredential_KeepsOnlyWhenTheUrlIsTheSame` (`:57`) |
| `McpServerUrlFormatTests` | MCT | B | `SavedRowOutOfFormat_Retest_ReturnsUnknownWithFixedText_WithoutRequest` (`:64`): linha fora do formato semeada |
| `McpConnectionTesterListToolsTests` | MCT | D | `ListToolsAsync_HandshakeSuccessful_ReturnsToolsFromServer` (`:12`): resolve o `IMcpConnectionTester` do DI; nenhum caso toca o banco |
| `McpServerDestinationTests` | MD | B | `SavedServer_Discovery_WithLinkLocalIpv6_IsDestinationBlocked` (`McpServerDestinationTests.cs:61`): o único que salva. Os outros 8 métodos (10 casos, com a teoria de 3) são D |
| `McpServerRestrictedDestinationTests` | `McpRestrictedDestinationFixture` | D | `Loopback_WithTheOptionOff_IsDestinationBlocked_WithoutRequest` (`McpServerDestinationTests.cs:212`): teste não salvo; o banco só sobe o host |
| `McpServerOAuthDestinationTests` | MD | D | `ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent` (`:34`): teste não salvo |
| `HttpToolTokenDestinationTests` | MD | D | idem (`HttpTools/HttpToolTokenDestinationTests.cs:22`); o banco só guarda o Admin do arranjo |
| `HttpToolCatalogTests` | HTF | A | `TiedCreation_IsOrderedById` (`.Endpoints.cs:161`): empate de `CreatedAt` forçado por SQL cru; `Admin_CreatesAnOAuthTool_…StoredByName` (`.Endpoints.cs:59`): enums por SQL cru; `BodyKeyOrder_SurvivesTheColumn_TheApi_AndThePreview` (`.BodyOrder.cs:39`): ordem das chaves na coluna `json` |

**Totais:** A 6, B 13, D 5. As 4 `[MCP]` que já estão no template (`AgentHttpToolBinding` A `[conc]`,
`HttpToolOperationTest` B, `HttpToolOperationCount` A, `HttpToolOperationSecretKeptWireAgreement` B) só perdem a
marca. As 21 unitárias `[MCP]` continuam U e perdem a marca; entre elas a `McpOAuthTokenClientTests` (api), que testa o
`OAuthTokenClient` de `OutboundAuth/` sem contêiner.

### D2. O destino: só o banco muda, a configuração do host fica

Cada fixture troca o `PostgreSqlContainer` pelo `ApiSharedPostgres.Server.CreateFromTemplateAsync()`, como a
`ApiFactoryFixture` faz, com o host descartado antes do banco (requisito "Reuso de servidor com banco próprio por
classe"). O `MigrateAsync` do `InitializeAsync` fica: no template ele não aplica nada.

- **Alternativa recusada: derivar MCT, MD e HTF da `ApiFactoryFixture`.** Traria configuração que hoje elas não têm
  (`PublicUrl:BaseUrl` fixa, chaves de provedor vazias, `Connectors:BaseUrl` vazio, publisher de indexação falso, o
  `SqlCapture`). Mudaria o host de 19 classes ao mesmo tempo que o banco, e um caso que passasse a reprovar não diria
  qual das duas trocas o derrubou. A troca de banco sozinha é a que a F2 já provou.
- **OCAFF:** as 3 classes passam à `ApiFactoryFixture`. Saem a `OwnContainerApiFactoryFixture`, o `UsesOwnContainer`
  e o ramo do contêiner próprio da `ApiFactoryFixture`.
- **MPC:** as 2 de migração passam à `SharedMigrationCollection` (mesmo contrato `CreateDatabaseAsync`, banco vazio do
  `template1`). Saem a `MigrationPostgresFixture` e a `MigrationPostgresCollection`.
- **As outras D** (`McpServerOAuthDestination`, `HttpToolTokenDestination`, `McpConnectionTesterListTools`,
  `HttpClientHeaderRedaction`) vão ao banco do template, como pedido. Ficam D no inventário, com o destino "candidata a
  extração em change própria". A `HttpClientHeaderRedaction` caberia no host de composição (AHC) sem produção; as duas de
  token têm o mesmo obstáculo da D3.

### D3. As D da `McpServerDestinationTests` e a `McpServerRestrictedDestinationTests` — **decisão pendente**

**O que se pede:** os 8 métodos D e os 2 da `McpServerRestrictedDestinationTests` sem host e sem banco, compondo o
`IMcpConnectionTester` pelo registro real, com o DNS falso e o `VersionSpyHandler`; o `:61` cria e descarta o próprio
host (MD com banco do template), pelo cenário "Caso de lógica pura não muda de classe"; nomes preservados.

**O obstáculo:** o registro do cliente nomeado está inline no `Program.cs:140-144` (`Configure<DestinationPolicyOptions>`
de `Mcp:Destinations`, `AddHttpClient(McpConnectionTester.HttpClientName)` com `GuardedConnect.CreateHandler`). Não há
função que um `ServiceCollection` de teste chame. Por isso **parei aqui, pelo pedido**, e trago as três saídas:

| Saída | Produção | O que o teste vê | Contra |
|---|---|---|---|
| **1. Extrair o registro** para `McpConnectionTesterHttpClient.Add(services, configuration)`, chamada pelo `Program.cs` | sim: mover as linhas 140-144, sem mudar comportamento | o mesmo registro do `Program.cs`, sem host | mudança de produção. Tem precedente: `HttpToolOperationTestHttpClient.Add` (change testar-operacao, D9), feito "para o teste do registro exercitar ESTE registro" |
| 2. Copiar o registro no teste | não | uma cópia | o `RegisteredPrimaryHandler_HasTheGuard_NoProxy_AndNoRedirect` passa a afirmar a cópia, e os outros 7 deixam de ver o acordo com o `Program.cs`. **Reduz cobertura**: pelo critério de parada, não segue |
| 3. Não extrair | não | o host, com banco do template | as duas classes continuam D com host e banco, como as outras quatro D |

**Recomendação: a 1.** Não é porta (nenhuma interface nova, nenhum consumidor novo além do `Program.cs`), e é a forma
que o repositório já usa para o mesmo problema.

**Com a saída 1, o que cada teste deixa de ver, e quem cobre:**

| Deixa de ver | Quem cobre |
|---|---|
| a rota `POST /mcp-servers/test`, a autorização e o JSON da requisição e da resposta | `McpConnectionTestEndpointsTests` (`TestUnsavedConfig_*`, `:18` a `:99`) e a `RoleMatrixTests`, no host |
| o `TestUnsavedMcpServerConnectionCommandHandler`, que só monta o `OutboundAuthConfiguration.From` e repassa | as mesmas `TestUnsavedConfig_*` |
| o `DestinationBlocked` serializado pela rota | o `:61` da própria classe (pela rota `/tools`) e a `McpServerOAuthDestinationTests` (`TokenEndpointBlocked`) |
| a configuração do host em `Development` (o loopback ligado) | a configuração vem do `appsettings.json` + `appsettings.Development.json` do `src`, lidos como no `Configuration_OutsideDevelopment_LeavesLoopbackOff` (`:134`), que já é sem host |

O `Configuration_OutsideDevelopment_LeavesLoopbackOff` já não usa a fixture; só muda de ciclo de vida.

### D4. Concorrência e guardas

**Nenhuma das 24 é `[conc]`.** Varredura dos arquivos das classes e das fixtures por `Task.WhenAll`, `Barrier`,
`SemaphoreSlim`, `Parallel.`, `xmin`, `Concurrency`, `Race`, `advisory`, `FOR UPDATE` e `LockWaits`: uma ocorrência só,
o comentário "advisory GHSA" de `HttpToolCatalogTests.Destination.cs:9`, que não é lock. A única `[conc]` `[MCP]` do api,
a `AgentHttpToolBindingTests`, já está no template e provada na F2. Sem guarda de fixture.

**Para as D extraídas (só com a saída 1)**, um defeito por classe, pelo `scripts/medicao/guarda.py` (3/3 com o defeito,
3/3 revertido, CPU 100 do início ao fim; se ficar verde, discriminação no worktree de baseline, e a classe volta à
fixture anterior):

| Id | Classe | Defeito (na função extraída) | Caso que deve reprovar |
|---|---|---|---|
| g1 | `McpServerDestinationTests` | o handler primário sem a guarda (`new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }` no lugar do `GuardedConnect.CreateHandler`) | `NameResolvingToAlwaysBlockedAddress_IsDestinationBlocked` e `RegisteredPrimaryHandler_HasTheGuard_NoProxy_AndNoRedirect` |
| g2 | `McpServerRestrictedDestinationTests` | as opções lidas de `new DestinationPolicyOptions()` em vez de `Mcp:Destinations` | `Loopback_WithTheOptionOff_…` ou `PrivateNetwork_WithTheOptionOff_…`, a conferir contra o padrão da lib no apply |

Com a saída 3, não há guarda: nenhuma classe troca infraestrutura além do banco, e nenhuma é `[conc]`.

### D5. Varredura do servidor

Pela condição (a) da convenção 5 e o cenário "Estado do servidor não é alterado por teste": `grep` por `pg_locks`,
`pg_stat_activity`, `pg_terminate_backend`, `ALTER SYSTEM|ROLE|DATABASE`, `CREATE ROLE|EXTENSION|DATABASE`,
`template1` e `pg_settings` nos arquivos das 24 classes, nas fixtures delas e no `Support/` que chamam, na baseline e no
fechamento, com a saída em `<saida>/varredura-{baseline,fechamento}.txt`. **Na baseline** (`ea08cc8`, 21/12/2026):
o `CREATE DATABASE` da `MigrationPostgresFixture.cs:56`, no contêiner próprio dela, que sai; as duas consultas do
`LockWaits.cs` (`:15-16`, `:20`), já filtradas por `current_database()` e não usadas por nenhuma das 24; e dois
comentários. Toda ocorrência nova tem de filtrar pelo próprio banco, como o `LockWaits` da F2.

### D6. Casos sem par

O `compare-trx.py` compara baseline e fechamento por nome. Um caso some, declarado:
`OwnContainerApiFactoryFixtureTests.AnOwnContainerFixture_CreatesNoDatabaseOnTheSharedServer_AndPointsElsewhere`. Ele
prova a exceção da OCAFF; sem a fixture, não há o que provar, e o cenário da spec sai junto. Nenhum outro caso pode
ficar sem par.

### D7. Contêineres

Contados pelos `podman events` de cada rodada (linha `contagem:` do estado e o `runner.log`), sem projeção no "Pronto
quando". Esperado no fechamento: 1 Postgres e 1 RabbitMQ (o da `A2ATaskLifecycleFixture`).

## Árvore dos arquivos tocados

```
apps/api/src/Buteco.Api/
  Program.cs                                         só com a saída 1 da D3
  McpServers/Connectivity/McpConnectionTesterHttpClient.cs   novo, só com a saída 1
apps/api/tests/Buteco.Api.Tests/
  AgentMcpBindingEndpointsTests.cs                   OCAFF → ApiFactoryFixture
  McpServerEndpointsTests.cs                         OCAFF → ApiFactoryFixture
  HttpClientHeaderRedactionTests.cs                  OCAFF → ApiFactoryFixture
  McpServerAuthHeaderNameMigrationTests.cs           MPC → SharedMigrationCollection
  McpServerOAuthMigrationTests.cs                    MPC → SharedMigrationCollection
  McpServerDestinationTests.cs                       D3
  SharedPostgresServerTests.cs                       sai a OwnContainerApiFactoryFixtureTests e a coleção dela
  Support/
    ApiFactoryFixture.cs                             sai o UsesOwnContainer
    McpConnectionTestFixture.cs                      banco do template
    McpDestinationFixture.cs                         banco do template
    HttpToolTestFixture.cs                           banco do template
    OwnContainerApiFactoryFixture.cs                 sai
    MigrationPostgresFixture.cs                      sai
    MigrationPostgresCollection.cs                   sai
    SharedMigrationCollection.cs, SharedMigrationDatabases.cs   comentário sem a exceção [MCP]
docs/inventario-testes.md
openspec/specs/test-infrastructure/spec.md           no archive, pelo sync
```

Nada em `libs/`.

## Risks / Trade-offs

- **[Um caso B/A reprova no banco do template por depender de estado vazio que o contêiner próprio dava]** → a classe
  tinha banco só dela, e continua tendo; o template só traz as migrations, como o `MigrateAsync` do contêiner próprio
  fazia. Se reprovar, é premissa falsa: registrar e parar se mudar comportamento.
- **[A `HttpToolTestFixture` e a MCT usam a `IdentityIssuerLogCapture`, e as linhas do anel passam a vir de outro
  banco]** → o anel é por banco (cenário "A mesma chave de lock em dois bancos não se bloqueia"); nada muda.
- **[A coleção de migração serial ganha 2 classes]** → cada uma tem 1 caso. Sem promessa de tempo.
- **[Com a saída 3, as duas classes D ficam com host e banco]** → registrado no inventário como candidatas.

## Migration Plan

Só testes (e, com a saída 1, a função extraída). Reverter é reverter o commit.

## Open Questions

- **D3: qual saída** (1, 2 ou 3)? Recomendação: 1. Sem a decisão, o apply não começa.
- **D2: as outras quatro D** ficam no banco do template nesta change, como pedido, ou alguma vai ao AHC (a
  `HttpClientHeaderRedaction` não pede produção)?

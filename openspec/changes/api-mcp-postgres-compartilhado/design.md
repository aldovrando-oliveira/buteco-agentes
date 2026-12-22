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
- As D pedidas fora do host e do banco, pelo registro real (D3), com guarda por classe; a
  `HttpClientHeaderRedactionTests` no host compartilhado de composição.
- Os nomes de caso iguais aos da baseline, salvo o teste de apoio da exceção que deixa de existir (D6).

**Non-Goals:**

- Série de duração e ganho de tempo (como na F4a1).
- Extrair as outras três D (`McpServerOAuthDestination`, `HttpToolTokenDestination`, `McpConnectionTesterListTools`):
  vão ao banco do template, pelo pedido (D2).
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
- **OCAFF:** a `AgentMcpBindingEndpointsTests` e a `McpServerEndpointsTests` passam à `ApiFactoryFixture`. A
  `HttpClientHeaderRedactionTests` vai ao host compartilhado de composição (`ApiHostCompositionCollection`), sem banco
  próprio (decisão do dono, 22/12/2026): os 3 casos leem as `HttpClientFactoryOptions` do host composto, nenhum afirma,
  lê para decidir ou grava estado de banco, que é o critério da coleção, o mesmo pelo qual a `CorsTests` e a
  `HealthCheckTests` entraram na F4a1. O comentário da coleção passa a citá-la. Saem a
  `OwnContainerApiFactoryFixture`, o `UsesOwnContainer` e o ramo do contêiner próprio da `ApiFactoryFixture`.
- **MPC:** as 2 de migração passam à `SharedMigrationCollection` (mesmo contrato `CreateDatabaseAsync`, banco vazio do
  `template1`). Saem a `MigrationPostgresFixture` e a `MigrationPostgresCollection`.
- **As outras três D** (`McpServerOAuthDestination`, `HttpToolTokenDestination`, `McpConnectionTesterListTools`) vão
  ao banco do template, como pedido. Ficam D no inventário, com o destino "candidata a extração em change própria". As
  duas de token afirmam o registro dos clientes de token, inline no `Program.cs:151-162`, e teriam o mesmo tratamento da
  D3 numa change que as tirasse do host.

### D3. As D da `McpServerDestinationTests` e a `McpServerRestrictedDestinationTests`: o registro numa função

**Decisão do dono (22/12/2026), saída 1 da proposta `1d85f94`.** Os 8 métodos D e os 2 da
`McpServerRestrictedDestinationTests` saem do host e do banco, compondo o `IMcpConnectionTester` pelo registro real, com
o DNS falso e o `VersionSpyHandler`. O `:61` cria e descarta o próprio host (MD com banco do template), pelo cenário
"Caso de lógica pura não muda de classe". Nomes preservados.

**O registro vai para uma função.** As linhas `Program.cs:140-144` (o `Configure<DestinationPolicyOptions>` de
`Mcp:Destinations` e o `AddHttpClient(McpConnectionTester.HttpClientName)` com o `GuardedConnect.CreateHandler`) passam
para `McpConnectionTesterHttpClient.Add(IServiceCollection, IConfiguration)`, em
`McpServers/Connectivity/McpConnectionTesterHttpClient.cs`, no padrão do `HttpToolOperationTestHttpClient.Add`. O
`Program.cs` a chama no mesmo ponto e na mesma ordem. **Só muda de lugar:** as mesmas opções, o mesmo handler primário,
o mesmo nome de cliente, a mesma ordem do registro; o comentário que explica o registro vai junto. As duas classes de
teste chamam essa mesma função num `ServiceCollection`, sem cópia.

**Por que não é "porta criada só para teste"** (convenção 2; convenção 5, "Porta de produção criada só para o teste não
é forma aceita"; requisito "Dublê só nas formas aceitas", cenário "Sem porta nova para teste"):

- **Não cria abstração.** Porta é interface ou tipo que o código de produção passa a depender para o teste trocar a
  implementação. A função não é interface, não tem implementação alternativa e não muda quem depende de quê: o
  `McpConnectionTester` continua recebendo o `IHttpClientFactory` de sempre.
- **Só dá nome a um registro que já existe.** O código registrado é o mesmo, byte a byte; o teste não troca nada
  dentro dele. O que o teste troca, o `DestinationResolver`, já era o ponto de troca que o `Program.cs` documenta
  ("Um DestinationResolver registrado (só em teste) substitui o DNS").
- **Há precedente no repositório:** o `HttpToolOperationTestHttpClient.Add` (change testar-operacao, D9), feito "numa
  função própria, para o teste do registro exercitar ESTE registro", e chamado pelo `Program.cs` e pela
  `HttpToolOperationTestUnitTests`.

**Alternativas recusadas:** copiar o registro no teste (o `RegisteredPrimaryHandler_HasTheGuard_NoProxy_AndNoRedirect`
afirmaria a cópia, e os outros 7 deixariam de ver o acordo com o `Program.cs`: reduz cobertura); não extrair (as duas
classes seguiriam D com host e banco).

**A composição sem host:** a função, o `IConfiguration` do `appsettings.json` + `appsettings.Development.json` do `src`
(o mesmo par que o host de teste lê em `Development`, já usado pelo `Configuration_OutsideDevelopment_LeavesLoopbackOff`),
com as sobrescritas da `McpRestrictedDestinationFixture` para a classe restrita; o `DestinationResolver` com o DNS falso;
o `VersionSpyHandler.Forwarder` como handler adicional; e o que o `McpConnectionTester` recebe (`OAuthTokenClient`,
`TimeProvider`, logging).

**O que cada teste deixa de ver, e quem cobre:**

| Deixa de ver | Quem cobre |
|---|---|
| a rota `POST /mcp-servers/test`, a autorização e o JSON da requisição e da resposta | `McpConnectionTestEndpointsTests` (`TestUnsavedConfig_*`, `:18` a `:99`) e a `RoleMatrixTests`, no host |
| o `TestUnsavedMcpServerConnectionCommandHandler`, que só monta o `OutboundAuthConfiguration.From` e repassa | as mesmas `TestUnsavedConfig_*` |
| o `DestinationBlocked` serializado pela rota | o `:61` da própria classe (pela rota `/tools`) e a `McpServerOAuthDestinationTests` (`TokenEndpointBlocked`) |
| o `Program.cs` chamando a função | todo caso que passa pelo host com o cliente real: o `:61`, a `McpServerOAuthDestinationTests` e a `HttpToolTokenDestinationTests` (MD, sem trocar o handler primário) |

### D4. Concorrência e guardas

**Nenhuma das 24 é `[conc]`.** Varredura dos arquivos das classes e das fixtures por `Task.WhenAll`, `Barrier`,
`SemaphoreSlim`, `Parallel.`, `xmin`, `Concurrency`, `Race`, `advisory`, `FOR UPDATE` e `LockWaits`: uma ocorrência só,
o comentário "advisory GHSA" de `HttpToolCatalogTests.Destination.cs:9`, que não é lock. A única `[conc]` `[MCP]` do api,
a `AgentHttpToolBindingTests`, já está no template e provada na F2. Sem guarda de fixture.

**Para as D extraídas**, um defeito por classe, pelo `scripts/medicao/guarda.py` (3/3 com o defeito,
3/3 revertido, CPU 100 do início ao fim; se ficar verde, discriminação no worktree de baseline, e a classe volta à
fixture anterior):

| Id | Classe | Defeito (na função extraída) | Caso que deve reprovar |
|---|---|---|---|
| g1 | `McpServerDestinationTests` | o handler primário sem a guarda (`new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }` no lugar do `GuardedConnect.CreateHandler`) | `NameResolvingToAlwaysBlockedAddress_IsDestinationBlocked` e `RegisteredPrimaryHandler_HasTheGuard_NoProxy_AndNoRedirect` |
| g2 | `McpServerRestrictedDestinationTests` | as opções lidas de `new DestinationPolicyOptions()` em vez de `Mcp:Destinations` | `Loopback_WithTheOptionOff_…` ou `PrivateNetwork_WithTheOptionOff_…`, a conferir contra o padrão da lib no apply |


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
  Program.cs                                         as linhas 140-144 viram a chamada (D3)
  McpServers/Connectivity/McpConnectionTesterHttpClient.cs   novo: as mesmas linhas (D3)
apps/api/tests/Buteco.Api.Tests/
  AgentMcpBindingEndpointsTests.cs                   OCAFF → ApiFactoryFixture
  McpServerEndpointsTests.cs                         OCAFF → ApiFactoryFixture
  HttpClientHeaderRedactionTests.cs                  OCAFF → ApiHostCompositionCollection
  McpServerAuthHeaderNameMigrationTests.cs           MPC → SharedMigrationCollection
  McpServerOAuthMigrationTests.cs                    MPC → SharedMigrationCollection
  McpServerDestinationTests.cs                       D3
  SharedPostgresServerTests.cs                       sai a OwnContainerApiFactoryFixtureTests e a coleção dela
  Support/
    ApiFactoryFixture.cs                             sai o UsesOwnContainer
    ApiHostCompositionCollection.cs                  comentário cita a HttpClientHeaderRedactionTests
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
- **[A função extraída muda o registro sem que ninguém veja]** → o diff do `Program.cs` e do arquivo novo vai ao dono
  antes do sync e do archive, para conferir que é só mudança de lugar; e a suíte inteira, com os casos de host da MD,
  passa pelo `Program.cs`.

## Migration Plan

Só testes e a função extraída. Reverter é reverter o commit.

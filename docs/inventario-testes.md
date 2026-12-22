# Inventário dos testes .NET que sobem contêiner

A categoria de cada classe de teste com contêiner de `apps/api`, `apps/workers`, `apps/inbox` e `tests/`, pela régua da
convenção 5 do `01-ARQUITETURA_E_CONVENCOES.md` (resumida em [development.md](development.md#teste-novo-infraestrutura-real-reuso-de-contêiner-e-dublê)):

- **A:** a asserção depende do motor;
- **B:** o banco serve só como armazenamento;
- **C:** o broker é transporte entre serviços;
- **D:** lógica pura.

**É documento vivo.** Cada fatia da #352 (F1 #353, F2 #354, F5 #355, F3 #356, F4 #357) atualiza aqui o destino das
classes que muda. Uma classe nova com contêiner entra aqui pela asserção dela, na change que a cria. As marcas são
`[vazio]` (fora do template: banco vazio) e `[conc]` (concorrência provada contra o defeito quando a fixture muda).
A marca `[MCP]` (fora das fatias até a frente das Ferramentas fechar) saiu: a frente fechou com a #349 (PR #377,
11/12/2026), e a marca deixou o `apps/workers` na F5 (#355, 14/12/2026) e o `apps/api` na #378
(`api-mcp-postgres-compartilhado`, 22/12/2026). As menções a ela abaixo são registro do que valia antes.

Nasceu na change `suites-dotnet-mais-leves` (#352). O design dela, com as decisões D1 a D14 citadas abaixo como
"design", fica em `openspec/changes/archive/` depois do archive. A leitura que segue é a de 06/12/2026, conferida contra
`41c0d09` no merge da `main` na branch da #352 (seção abaixo).

## Conferência contra `41c0d09` (merge da `main`, 06/12/2026)

A `main` trouxe a #167 e a #341 depois da leitura. O que mudou aqui:

- **Uma classe nova com contêiner:** `McpServerSavedCredentialRecheckTests` `[MCP]`, B, pela `McpConnectionTestFixture`
  (Postgres próprio). Entrou na tabela do api e nos totais.
- **Sete classes novas sem contêiner (U),** todas `[MCP]` (código da frente das Ferramentas ou da #167). No api:
  - `McpSavedCredentialRawSocketTests` (um `TcpListener` local, sem host nem banco);
  - `McpFailureReasonWireAgreementTests`;
  - `OutboundAuthHeadersTests`, `OutboundAuthValidationTests` e `OutboundCredentialBindingTests`.

  No workers, `OutboundAuth/OAuthFingerprintCharacterizationTests` e `OutboundAuth/OAuthTokenCacheTargetTests`.
- **Renomeações da #341:** nenhum arquivo de teste foi renomeado ou apagado, e nenhum nome de código de produção que a
  #341 renomeou é citado aqui. Nada a corrigir.
- **Pendência, sem reclassificar agora:** a #341 tirou do domínio MCP o código que estas classes `[MCP]` testam. Elas
  continuam marcadas `[MCP]` até a frente das Ferramentas (#340–#349) fechar, e aí são reclassificadas pela asserção,
  com o código onde ele estiver:

  | Classe | O que testa agora |
  |---|---|
  | `McpOAuthTokenClientTests` (api e workers) | `OAuthTokenClient` |
  | `McpOAuthTokenCacheTests` (workers) | `OAuthTokenCache` |
  | `McpOAuthBearerHandlerTests` (workers) | `OAuthBearerHandler` |
  | `McpOAuthValidationTests` | `OAuthClientCredentialsRules` |
  | `McpAuthHeaderValidationTests` | `OutboundAuthHeaderRules` |

  As outras `[MCP]` só passaram a usar tipos renomeados (como `OutboundAuthType`) e continuam testando comportamento
  MCP.
- **Pendência fechada.** As duas do workers foram classificadas na F5 (#355). As três do api, pela #378 (22/12/2026), pelo
  código de hoje: `McpOAuthTokenClientTests` é **U** (o `OAuthTokenClient`, sem contêiner); `McpOAuthValidationTests` e
  `McpAuthHeaderValidationTests` são **B** (as `OAuthClientCredentialsRules` e as `OutboundAuthHeaderRules`, pela rota
  `POST /mcp-servers`, com o banco só guardando o cadastro). Os nomes `Mcp*` ficam; renomear é change própria.

## Conferência da #342 (`catalogo-de-ferramentas`, rebase sobre `0807ce8`)

A change do catálogo de Ferramentas criou classes no `apps/api`, todas `[MCP]` (frente das Ferramentas):

- **Duas novas com contêiner:** `HttpTools/HttpToolCatalogTests` (cinco arquivos parciais, Postgres próprio pela
  `HttpToolTestFixture`), **A**: o desempate por id com o empate forçado por `UPDATE` em SQL cru e os enums lidos por
  SQL cru na coluna; e `HttpTools/HttpToolTokenDestinationTests` (**MD**), **D**: o banco só sobe o host e grava o
  usuário Admin do arranjo.
- **Cinco novas sem contêiner (U):** `HttpTools/HttpToolCredentialKeyStartupValidationTests` (host sem PG; a composição
  real falha no boot antes do banco) e, em `HttpTools/HttpToolUnitTests.cs`, `AesGcmHttpToolCredentialCipherTests`,
  `HttpToolTokenTestFailureReasonWireTests`, `OAuthTokenFailureReasonMappingTests` e
  `OutboundAuthHeaderRulesMcpPrefixTests`.
- **Sem mudar de categoria:** `HttpClientHeaderRedactionTests` (ganhou o caso do client `HttpToolOAuthToken`),
  `RoleMatrixTests` (as oito rotas na matriz) e `FederatedClientWithoutProviderTests` (as oito rotas na lista). Os
  testes do cliente de token do `apps/api` (`McpOAuthTokenClientTests`) agora testam `OAuthTokenClient`, em
  `OutboundAuth/`, como a tabela de pendências acima já dizia para o workers.

## Conferência da #343 (`operacoes-de-ferramenta`, rebase sobre `02077dc`)

A change das operações da Ferramenta não criou classe com contêiner. Todas as classes que ela toca são `[MCP]`:

- **`HttpTools/HttpToolCatalogTests` ganhou três parciais** (`.Operations`, `.OperationSecrets` e `.BodyOrder`), no
  mesmo contêiner da `HttpToolTestFixture`, e continua **A**. Ganhou também mais uma asserção que depende do motor:
  `BodyKeyOrder_SurvivesTheColumn_TheApi_AndThePreview` (.BodyOrder.cs) lê por SQL cru o texto da coluna `json` do
  body. Com `jsonb`, o Postgres reordena as chaves e o caso reprova (G36 da change).
- **Duas novas sem contêiner (U):** `HttpTools/HttpToolOperationUnitTests` (regras da operação, do body e da junção
  de URL, a projeção pela prévia e `KeepsFixedSecrets`) e `HttpTools/HttpToolPathRulesTests` (o R1 adversarial do
  path).
- **A lib nova `libs/HttpToolContract.Tests`** fica fora deste inventário, como as outras libs: não sobe contêiner.
- **Sem mudar de categoria:** `RoleMatrixTests` (as sete rotas na matriz) e `FederatedClientWithoutProviderTests` (as
  sete rotas na lista).

## Conferência da #344 (`vinculo-agente-operacao`, sobre `bbd40f4`)

A change do vínculo entre agente e operação de Ferramenta criou uma classe com contêiner e uma sem. As duas são
`[MCP]` (frente das Ferramentas):

- **Uma nova com contêiner:** `AgentHttpToolBindings/AgentHttpToolBindingTests` (cinco arquivos parciais, `ApiFactoryFixture`,
  sem contêiner próprio, pelo aviso da F2 da #354 na #340), **A**: a recusa da colisão é o índice único do motor
  (inclusive um `INSERT` em SQL cru que precisa reprovar), as quatro corridas seguram bloqueio de linha numa conexão
  própria e esperam o pedido em `pg_stat_activity` filtrado pelo próprio banco, a cascata é conferida por `DELETE` em
  SQL cru e o empate de `CreatedAt` é forçado por `UPDATE`.
- **Uma nova sem contêiner (U):** `AgentHttpToolBindings/HttpToolFunctionNameCollisionsTests` (a colisão do conjunto,
  as mensagens e o reconhecimento da violação do índice).
- **Sem mudar de categoria:** `RoleMatrixTests` (a rota na matriz), `FederatedClientWithoutProviderTests` (a rota na
  lista) e `AgentResponseWireFormatTests` (U; o argumento novo no construtor).

## Conferência da #345 (`execucao-de-ferramentas`, rebase sobre `e28abb9`)

A execução das Ferramentas criou uma classe sem contêiner no `apps/api`, quatro com contêiner e uma sem no
`apps/workers`, e uma com contêiner em `tests/`. Todas são `[MCP]` (frente das Ferramentas):

- **`apps/api`, uma nova sem contêiner (U):** `HttpTools/HttpToolHeaderAgreementTests` (o cadastro e a execução
  reservam os mesmos nomes de header de parâmetro). Não sobe host nem banco: fora do servidor compartilhado da F2.
- **`apps/workers`, quatro novas com contêiner** (`WorkerPostgresFixture` ou `WorkerInfrastructureFixture`, na
  `WorkerHostCollection`; o worker ainda não tem servidor compartilhado, que é a F5, #355):
  `HttpTools/HttpToolSetResolverTests` (**A**: as linhas gravadas por SQL cru nas colunas `jsonb` e `json` do espelho,
  e os índices únicos do espelho recusando o que o de produção recusa), `HttpTools/HttpToolResponseTests` (**A**: o R8
  segura o `pg_advisory_lock` real da conversa e mede a segunda execução adquirindo-o; a sessão salva é lida do
  `jsonb`), `HttpTools/HttpToolInvocationTests` (**B**: o banco só guarda o cadastro e a task; o que decide é o
  servidor falso de linha bruta) e `HttpTools/HttpToolEndToEndTests` (**B**, com RabbitMQ: a entrada pela fila é o
  ponto do teste, como no `McpToolExecutionEndToEndTests`).
- **`apps/workers`, uma nova sem contêiner (U):** `HttpTools/HttpToolRegistrationTests` (o registro dos dois clients,
  o alvo OAuth e a checagem de boot da chave).
- **`tests/`, uma nova com contêiner:** `CrossAppTaskStoreCompatibility.Tests/HttpToolCrossAppCompatibilityTests`
  (**A**, `[vazio]`, no molde do `McpServerCrossAppCompatibilityTests`: migração real do `apps/api`, um contêiner por
  teste, 2).
- **A lib `libs/HttpToolContract.Tests`** ganhou cinco classes e continua fora deste inventário: não sobe contêiner.
- **Sem mudar de categoria:** `AgentToolNamespaceTests` (casos novos do R10, com o resolvedor real das Ferramentas
  pelo `AddHttpTools`) e os harness que só ganharam o registro do resolvedor nulo.

## Conferência da #346 (`testar-operacao`, sobre `07e2792`)

O "Testar" da operação criou uma classe com contêiner e duas sem no `apps/api`, e uma com contêiner em `tests/`.
Todas são `[MCP]`:

- **`apps/api`, uma nova com contêiner:** `HttpTools/HttpToolOperationTestTests` (`HttpToolOperationTestFixture`,
  derivada da `ApiFactoryFixture`: banco próprio copiado do template, no servidor compartilhado), **B**: o banco só
  guarda a Ferramenta e a operação; o que decide é o servidor falso de linha bruta (requisição, corpo, prazo) e o log.
- **`apps/api`, duas novas sem contêiner (U):** `HttpTools/HttpToolOperationTestOutcomeWireTests` e
  `HttpTools/HttpToolOperationTestHttpClientTests`.
- **`tests/`, uma nova com contêiner:** `CrossAppTaskStoreCompatibility.Tests/HttpToolTestExecutionAgreementTests`
  (**A**, `[vazio]`: migração real do `apps/api`, a operação gravada por ele e lida pelo resolvedor real do worker;
  um contêiner por caso, 12).
- **O `RawHttpServer`** saiu de `apps/workers/tests` para `tests/Shared` (vinculado por `Compile Include` no worker, no
  api e no acordo; regra 9 do seletor). As classes do worker que o usam não mudam de categoria.
- **Sem mudar de categoria:** `RoleMatrixTests` e `FederatedClientWithoutProviderTests` (as duas rotas nas listas).

## Conferência da #347 (`telas-catalogo-de-ferramentas`, sobre `57b8fb4`)

As telas do catálogo de Ferramentas criaram uma classe com contêiner e uma sem no `apps/api`, as duas `[MCP]`:

- **Uma nova com contêiner:** `HttpTools/HttpToolOperationCountTests` (`ApiFactoryFixture`: banco próprio copiado do
  template, no servidor compartilhado), **A**: a contagem é da subconsulta que o EF manda ao Postgres, e
  `List_CountsInASingleQuery` afirma sobre o SQL emitido pelo caminho de produção (`SqlCapture`). 4 casos.
- **Uma nova sem contêiner (U):** `HttpTools/HttpToolFailureReasonWireAgreementTests`, o acordo dos motivos do teste
  de token com a tela da Ferramenta (lê dois arquivos do frontend; acréscimo A6 do seletor). 2 casos.
- **Sem mudar de categoria:** `libs/OutboundDestinations.Tests/EdgeSpaceListAgreementTests` (só o caminho do
  `urlChanged.ts`, que foi para `components/outbound-auth/`).

## Conferência da #348 (`telas-da-operacao`, sobre `a53465b`)

As telas da operação criaram no `apps/api` só os dois testes de acordo com a tela, os dois `[MCP]`:

- **Uma nova com contêiner:** `HttpTools/HttpToolOperationSecretKeptWireAgreementTests` (`HttpToolOperationTestFixture`:
  banco próprio copiado do template, no servidor compartilhado), **B**: o banco só guarda a Ferramenta e a operação; o
  que decide é a linha bruta que chega ao servidor falso, com o segredo gravado, depois do `PUT` com o fixture da tela
  (acréscimo A8 do seletor). 2 casos.
- **Uma nova sem contêiner (U):** `HttpTools/HttpToolOperationTestOutcomeWireAgreementTests`, o acordo dos desfechos
  do "Testar" com a tela (lê dois arquivos do frontend; acréscimo A7 do seletor). 2 casos.

## F2 (#354, `api-postgres-compartilhado`): o destino das classes do `apps/api`

A F2 levou o `apps/api` ao servidor Postgres compartilhado por processo, com banco próprio por classe
(`tests/Shared/SharedPostgresServer.cs`, instância em `Support/ApiSharedPostgres.cs`; change arquivada em
`openspec/changes/archive/2026-12-08-api-postgres-compartilhado/`). Contra `a272713`, são **186**
classes com contêiner. Nas tabelas abaixo, as siglas **AF**, **LU**, **EA**, **MC**, **ADF**, **APR** e **A2AF**
passam a significar "banco do template no servidor compartilhado", e não mais "PG próprio".

| Destino | Classes | Quantas |
|---|---|---|
| **Banco do template**, servidor compartilhado | todas as da `ApiFactoryFixture` e derivadas (LU, EA, MC, `UserBootstrap`, `FederatedLogin` e derivadas, as `Fixture` aninhadas, AHC), mais ADF, APR, `NoProvidersConfiguredFixture` e o Postgres da A2AF (o RabbitMQ dela fica). Inclui a `AgentHttpToolBindingTests`, `[MCP]` nova da #344, que segue o padrão, e a `IdentityTokenPruneQueryPlanTests`, que veio do contêiner próprio na F4b (#384). **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** a `AgentCardEndpointTests` saiu da A2AF para a AF (sem o RabbitMQ), e a `IdentityTokenLifetimesTests` e a `UserStatusConversionTests` saíram desta contagem (sem host nem banco) | 144 (146 antes da F4a1) |
| **Banco vazio**, servidor compartilhado (`[vazio]`) | `IdentityKeyRingGateTests` e `AgentBeforeCurationMigrationTests` (`MigratesOnInitialize = false`); na coleção nova `SharedMigrationCollection`, sem pool: `AgentDescriptionAndSkills`, `AgentMcpServerAllowedTools`, `EmbeddingMetrics`, `ExecutionMetrics` e `LlmEnabledModels` (`*MigrationTests`, antes um contêiner por teste), e `KnowledgeBaseContentMode`, `KnowledgeDocumentEvents`, `KnowledgeIndexingRequests`, `RejectionMetrics`, `ExtendIdentityKeyRetention`, `IdentityIssuer` e `UserRole` (`*MigrationTests`), `IdentityTokenPruneConcurrencyTests` e `IdentityKeyRingConcurrencyTests` (antes na MPC) | 16 |
| **`[MCP]` anteriores ao aviso da #340, no contêiner em que estavam** | 3 na `OwnContainerApiFactoryFixture` (`AgentMcpBindingEndpoints`, `McpServerEndpoints`, `HttpClientHeaderRedaction`, antes na AF); 2 na MPC, que ficou só com elas (`McpServerAuthHeaderNameMigration`, `McpServerOAuthMigration`); 14 na MCT; 4 na MD e derivada; 1 na `HttpToolTestFixture`. **Feito na #378 (`api-mcp-postgres-compartilhado`, 22/12/2026):** MCT, MD e HTF trocaram só o contêiner pelo banco do template; `AgentMcpBindingEndpoints` e `McpServerEndpoints` na AF, `HttpClientHeaderRedaction` no AHC; as 2 de migração na `SharedMigrationCollection`; a `McpServerRestrictedDestination` e 8 métodos da `McpServerDestination` sem host nem banco. Saíram a `OwnContainerApiFactoryFixture`, a MPC, a `McpRestrictedDestinationFixture` e o teste de apoio `OwnContainerApiFactoryFixtureTests` | 0 (24 antes da #378) |

- **Contêineres numa rodada da suíte:** **1 Postgres e 1 RabbitMQ** desde a #378 (medido no fechamento, 22/12/2026:
  o servidor compartilhado e o broker da `A2ATaskLifecycleFixture`). Antes, 25 Postgres e 1 RabbitMQ (2 RabbitMQ antes
  da F4a1: o da `AgentCardEndpointTests` saiu; medido no fechamento da #385, 17/12/2026, e de novo na baseline da #378).
  - Os 25 Postgres eram o servidor compartilhado, as 23 `[MCP]` de contêiner próprio e o do teste de apoio
    `OwnContainerApiFactoryFixtureTests`.
  - Antes eram 190 Postgres, com a #344.
- **`[conc]`:** 11 classes, as 10 de antes e a `AgentHttpToolBindingTests`, provadas com a fixture nova em 14
  defeitos (design da change, D5).
  - **Resultado dos guardas (08/12/2026):** os 14 reprovaram nos casos nomeados, 3 rodadas válidas com o defeito e 3
    revertidas para cada um, CPU 100 do início ao fim, nenhuma descartada.
  - **Exceção:** no defeito 2, a corrida `KnowledgeDocumentCatalogTests.TwoConcurrentSweeps_PublishEachRequestExactlyOnce`
    passou 3/3 também na fixture antiga; a classe reprova pelo par determinístico. É guarda fraco pré-existente, e a
    classe fica no servidor compartilhado (convenção 15).
  - **Fechado pela F4c2** (`guardas-fracos-e-prazo-do-debounce`, #387, 18/12/2026). A corrida passou a ser forçada: a
    primeira varredura fica presa na primeira publicação, com os pedidos tomados, até a segunda terminar. O caso reprova
    3/3 sem o `FOR UPDATE SKIP LOCKED`, porque a segunda publica 6 em vez de 0.
- **Série do fechamento (08/12/2026):** ganho não demonstrado pela D10 (84,0 s nas medianas, faixas sobrepostas pela c1 com CPU mín. 30); nas rodadas com CPU mín. 60–62, −87,6 s, só como leitura, coerente com a POC da #352.
  - 25 Postgres e 2 RabbitMQ em cada rodada da change; nenhum Postgres de classe fora das `[MCP]`, do teste de apoio
    e do servidor.
- **Classe nova** com `ApiFactoryFixture` vai para o banco do template sem fazer nada. Desde a #378 não há exceção:
  nenhuma fixture do `apps/api` sobe Postgres próprio (a `OwnContainerApiFactoryFixture` saiu).

## Leitura de 06/12/2026 (Etapa 2 da #352)

Leitura estática do código em `49d3d66` (main de 06/12/2026), feita em quatro partes (api raiz e Knowledge; api
Identity e Users; workers; inbox e `tests/`) com a mesma régua A/B/C/D da proposta. Nada foi rodado para classificar.
Conferido por amostra contra o código antes de entrar aqui: o anel de chaves do `apps/api` carrega sob
`pg_advisory_xact_lock` em SQL cru (`IdentityKeyRing.cs:129`), o que põe Postgres real sob todo host do api; as cinco
classes de migration do api com `IAsyncLifetime` na própria classe; o `IAsyncLifetime` por classe no
`CrossAppTaskStoreCompatibility.Tests`; o mapeamento de `Channel` no inbox sem nenhum item A. **A classificação de cada
classe B/C/D é hipótese até a fatia que a migrar provar, pela convenção 15, que o teste ainda pega o defeito** (design,
D5): o inventário decide o que é candidato, não o que migra.

Legenda:

- **A**: depende de comportamento do Postgres/RabbitMQ. Mantém o motor de que a asserção depende (infraestrutura que
  nenhum caso usa pode sair pela forma (a)); nenhuma fatia move uma classe A para dublê.
- **B**: o banco é só armazenamento até a lógica testada. Candidato a dublê. "exige porta" = mudança de produção.
- **C**: o RabbitMQ é só transporte. Candidato a publisher/consumer em memória.
- **D**: lógica pura presa a um host com contêiner. Sai para teste sem contêiner (ou host compartilhado sem banco próprio).
- **U**: já não sobe contêiner. Listada para o total, não classificada.
- **[MCP]**: código tocado pela frente das Ferramentas (#340–#349) e pela #167. Fora das fatias até a frente fechar
  (design, D10). **Saiu:** do `apps/workers` na F5 (#355) e do `apps/api` na #378 (22/12/2026).

Totais (classes com contêiner): api 183 (A 62, B 105, D 16), workers 25 (A 12, B 12, C 1), inbox 26 (A 8, B 13, D 5),
`tests/` 15 (A 15). Total 249: **A 97, B 130, C 1, D 21** (248 e B 129 na leitura de 06/12; +1 na conferência
contra `41c0d09`; +2 na da #342, A e D; −2 na F4a1, #385, 17/12/2026: `IdentityTokenLifetimes` e `UserStatusConversion`
sem host). As tabelas abaixo são as quatro leituras, com a asserção que
decide citada por arquivo e linha.

## Revisão (06/12/2026, depois da medição): destino por fatia, exceções ao template e eixo do RabbitMQ

**O objetivo mudou** (design, "O que a medição mudou"): reuso de contêiner primeiro; dublê só onde a infraestrutura não é
usada pela asserção. A coluna "Dublê proposto ou destino" das tabelas abaixo é a leitura da Etapa 2; **o destino que vale
é o desta seção**. Os B do `apps/api` e do `apps/inbox` **não** vão para dublê (design, D8): ficam com o motor real e
entram no reuso (F2, F3).

Marcas novas nas linhas das tabelas:

- **[vazio]**: **fora do template**. A classe parte do schema vazio (ou do passo intermediário que escolhe), porque
  afirma a cadeia de migrations a partir do zero, o estado anterior à migração, ou o acordo entre apps com as migrations
  reais. Num servidor compartilhado recebe banco vazio (`template1`), nunca o template (design, D6.3). São 27: as 15
  `*MigrationTests` do api, `IdentityKeyRingGateTests` (503 **antes** de migrar), as 2 que migram do zero dentro da
  `MigrationPostgresCollection` (`IdentityTokenPruneConcurrency` e `IdentityKeyRingConcurrency`; a
  `IdentityTokenPruneQueryPlan` saiu do `[vazio]` na F4b, #384, e usa o template), as 4 de `tests/CrossAppTaskStoreCompatibility` e as 5 de `tests/ApiConnectorsRoundTrip`.
  As 6 de `tests/InboxOrchestratorRoundTrip` também migram do zero e **ficam como estão** (sem reuso).
- **[conc]**: **A de concorrência** (`xmin`, token, índice único parcial com 23505 e detach, lock consultivo). A fatia que
  mudar a fixture dela reintroduz o defeito, vê reprovar e reverte (design, D5). São 18.

Destino por fatia (as classes `[MCP]` ficaram fora de todas até a frente fechar; as do api foram na #378):

| Fatia | O que muda | Classes |
|---|---|---|
| F1 workers (**feito**, `workers-sem-rabbitmq-nao-usado`, [`openspec/changes/archive/2026-12-07-workers-sem-rabbitmq-nao-usado/design.md`](../openspec/changes/archive/2026-12-07-workers-sem-rabbitmq-nao-usado/design.md)) | RabbitMQ não usado: fixture só de Postgres (`WorkerPostgresFixture`) | as 10 não `[MCP]` da obs. 1 do workers |
| F1 workers | RabbitMQ só gatilho: `ExecuteAsync` direto | `AgentToolNamespace`, `HistorySummarization`, `PushNotificationEndToEnd`, `ChannelContextMessage`, `ConversationHistory`, `TemporalContextMessageInstant` |
| F1 workers | C: publisher em memória | `AgentDelegationExecution` |
| F2 api | servidor compartilhado, banco do template por classe | todas as A, B e D com host, salvo `[vazio]` e `[MCP]` |
| F2 api | servidor compartilhado, banco vazio por teste | 18 das 19 `[vazio]` do api |
| F2 api | **contêiner próprio**, banco vazio (design D6.6) | `IdentityTokenPruneQueryPlanTests`: afirma tempo de `EXPLAIN ANALYZE`, que o cache e o I/O de outros bancos mudariam; só roda com `BUTECO_MEDICAO=1`, então o reuso não ganharia nada. **Mudou na F4b (#384, `ignorados-fora-do-skip`, 16/12/2026; arquivada em `openspec/changes/archive/2026-12-16-ignorados-fora-do-skip/`):** sem asserção de tempo, sempre ligada, no banco do template do servidor compartilhado |
| F3 inbox (**feito**, `inbox-tests-postgres-compartilhado`, #356, 15/12/2026; arquivada em `openspec/changes/archive/2026-12-15-inbox-tests-postgres-compartilhado/`) | servidor `postgres:18` compartilhado, banco do template por classe, pelas 4 fixtures | as 26: 27 contêineres por rodada → 1; série: −5,2 s (44,6 → 39,4 s, faixas separadas) |
| F3 `tests/` (**feito**, #356) | servidor por assembly, banco vazio, template inalcançável | `rt-crossapp` (por teste, 24 contêineres → 1; série: −28,3 s), `rt-connectors` (por classe, 5 → 1; série inconclusiva em duração: o ganho é de contêineres e de memória na VM, #370, porque a migração do api do zero por classe, exigida pelo `[vazio]`, domina o tempo) |
| F4a1 api (**feito**, `api-logica-pura-fora-do-conteiner`, #385, 17/12/2026) | D extraída | sem host: `IdentityTokenLifetimes`, `UserStatusConversion`; host compartilhado (AHC, 2 → 6 classes, critério sem mudança): `Cors`, `HealthCheck`, `NginxNavigationEndpointsWithoutProvider`, `ServiceTokenDelegatingHandler`; `AgentCardEndpoint` sem RabbitMQ (2 → 1 por rodada). Fica, por decisão do dono: `AgentCardSecurityScheme` (levá-la ao AHC afrouxaria o critério da coleção, e ela seguiria com host e banco). 2644/2644 nos dois lados, nenhum caso sem par; guardas g1, g2, g4 a g9 provados |
| F4a2 inbox e `tests/` (**feito**, `inbox-logica-pura-fora-do-conteiner`, #386, 18/12/2026) | D extraída | inbox, host real sobre um endereço que recusa conexão (`Support/NoDatabase`): `IssuerTokenSchemeSelection`, `IssuerTokenStartupValidation` (sem fixture; o caso de log sai do banco com prova); `FixtureIssuerKeysWait` pelas três fixtures com a opção `WithoutDatabase`. `tests/`: a `EnabledLlmModelsCrossAppCompatibility` sem `IAsyncLifetime`, com o caso do espelho na mesma classe (nome mantido) e o caso de banco criando o próprio. 5 cópias do template a menos no inbox e 1 banco vazio migrado a menos no `rt-crossapp`; 1 contêiner por suíte, antes e depois. 371/371 e 27/27 nos dois lados, nenhum caso sem par; guardas g1 a g4 provados, e os das `[conc]` das fixtures alteradas repetidos (c1, c3, c4 e c6 provados; c2 fraco também na baseline, como na F3) |
| F4c2 api, workers e inbox (**feito**, `guardas-fracos-e-prazo-do-debounce`, #387, 18/12/2026) | guarda fraco com saída provada | sem mudança de infraestrutura nem de produção. `KnowledgeDocumentCatalog.TwoConcurrentSweeps_…`: sobreposição forçada pelo gancho `BeforePublish` do duplo. `TaskJobConsumer.StopAsync_WithTwoExecutionsInFlight_…`: host com `No Reset On Close=true`. `ContactSessionResolver`: caso novo `…_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName`, para o detach do Contact (inbox 371 → 372). `DebounceSessionSerialization`: prazo em cada recepção, e o índice sem o filtro vira `TimeoutException` nomeada. Guardas g-a a g-d provados, 3/3 e 3/3 |
| F5 workers (**feito**, `workers-postgres-compartilhado`, #355, 14/12/2026; arquivada em `openspec/changes/archive/2026-12-14-workers-postgres-compartilhado/`) | servidor compartilhado, banco do template por classe, fixture de `tests/Shared/` (design D13 da #352) | as 29 com contêiner: 20 só com Postgres (`WorkerPostgresFixture`) e 9 com RabbitMQ próprio (`WorkerInfrastructureFixture`), as `[MCP]` incluídas (decisão do dono, a frente fechou com a #349); nenhuma em contêiner próprio |
| #378 api (**feito**, `api-mcp-postgres-compartilhado`, 22/12/2026) | as `[MCP]` do api, pela asserção | banco do template: as 14 da MCT, as 2 da MD que ficam com host, a da HTF, 2 da OCAFF; AHC: `HttpClientHeaderRedaction`; banco vazio na `SharedMigrationCollection`: as 2 de migração; sem host nem banco (D, pelo registro do `Program.cs` numa função, só mudado de lugar): `McpServerRestrictedDestination` e 8 métodos da `McpServerDestination`. Postgres por rodada do api: 25 → 1. Guardas g1 (o handler sem a guarda) e g2 (a seção errada das opções) PROVADOS, 3/3 e 3/3 com CPU 100 |
| fica | sem mudança | `rt-inbox` (6); D que pedem porta (`Federated*` ×3, `DebounceMessageInstant`) ou já estão no host compartilhado (`NginxRouteCoverage` ×2, `RouteDeclarationValidation`); `NginxNavigationEndpoints` |

**Eixo do RabbitMQ no `apps/workers`** (o que decide o ganho da F1; a categoria da classe é pelo Postgres). "Subida na
coleção" é o corpo da classe na rodada com RabbitMQ preguiçoso menos o da baseline (`.trx` das duas, design D4): é quanto
a subida do broker custa a essa classe.

| Uso do RabbitMQ | Classes | Na `WorkerHostCollection`? | Subida medida | Destino |
|---|---|---|---|---|
| Não usado (12) | as 12 da obs. 1 | 5 sim, 7 não | em bloco: −35,4 s na suíte | F1 (10); as 2 então `[MCP]` (`McpToolSetResolver`, `McpToolSetResolverOAuth`) ficaram com o broker, que a F5 não tira (ela troca só o Postgres) |
| Gatilho de entrada (8) | `AgentToolNamespace` B | sim | 9,2 s | F1 |
| | `HistorySummarization` B | sim | 7,6 s | F1 |
| | `PushNotificationEndToEnd` B | sim | 6,4 s | F1 |
| | `KnowledgeToolExecutionEndToEnd` **A** | sim | 7,4 s | **fica** (A: um caso usa o broker como gatilho) |
| | `McpToolExecutionEndToEnd` B | sim | 7,4 s | fica com o broker (era `[MCP]` na F1; a F5 só trocou o Postgres) |
| | `ChannelContextMessage`, `ConversationHistory`, `TemporalContextMessageInstant` B | não | 12,0 / 10,0 / 12,0 s, em paralelo | F1, ganho de parede ~0 |
| Transporte entre serviços (1, a C) | `AgentDelegationExecution` | sim | 7,1 s | F1 |
| Semântica do broker (4, A) | `TaskJobConsumer`, `AgentDelegationConcurrency`, `ConversationContextLockFailure`, `WorkerTests` | 3 sim, 1 não | 6,2 / 7,3 / 6,3 / 10,7 s | fica |

Soma do que a F1 tira do caminho crítico além do "não usado": 9,2 + 7,6 + 6,4 + 7,1 = **30,3 s** (design, D4).

**Medido no fechamento da F1** (`workers-sem-rabbitmq-nao-usado`, #353, [`openspec/changes/archive/2026-12-07-workers-sem-rabbitmq-nao-usado/design.md`](../openspec/changes/archive/2026-12-07-workers-sem-rabbitmq-nao-usado/design.md); 06/12/2026, contra `0807ce8`, rodadas alternadas,
CPU 100): suíte **302,7 → 180,8 s** na mediana (−121,9 s), contêineres 50 → 33 (25 Postgres + 8 RabbitMQ), janela da
`WorkerHostCollection` ~260 → ~154 s. Os intervalos entre classes da coleção caíram −55,1 s (o eixo acima, abaixo do
projetado, como o [M] teto previa) e os corpos −51,7 s, quase todo na `HistorySummarizationTests`, que a projeção não
contava. Ficam com o broker 8 classes: as 4 da linha "Semântica do broker", a `KnowledgeToolExecutionEndToEnd` (A, gatilho) e as 3
de MCP com contêiner, então `[MCP]`, que a F1 não tocou (duas delas nem usam o broker). Com a `HttpToolEndToEnd` da #345,
são 9 usuárias da `WorkerInfrastructureFixture`; a F5 (#355) manteve o broker delas e trocou só o Postgres.


---

## Inventário de contêiner — apps/api/tests/Buteco.Api.Tests (raiz + ExternalApplications, Infrastructure, Knowledge, KnowledgeSync, Providers)

Leitura só (nada rodado). Caminhos relativos a `apps/api/tests/Buteco.Api.Tests/`.

Siglas de fixture: **AF** = `ApiFactoryFixture` (PG próprio por classe, sem RabbitMQ, publisher de indexação fake); **LU** = `LocalUsersFixture : AF`; **EA** = `ExternalApplicationsFixture : LU` (FakeTaskJobPublisher, `ArmedCommandFailure`); **MC** = `ModelCurationFixture : LU`; **MCT** = `McpConnectionTestFixture` (MCP/token fakes; banco do template no servidor compartilhado desde a #378); **MD** = `McpDestinationFixture` (DNS fake; banco do template desde a #378); **ADF** = `AgentDeactivationFixture` (PG, FakeTaskJobPublisher); **APR** = `AgentProviderRejectionFixture` (PG, FakeTaskJobPublisher); **A2AF** = `A2ATaskLifecycleFixture` (PG **+ RabbitMQ**, publishers reais); **MPC** = `MigrationPostgresCollection` (1 PG compartilhado, banco por teste; removida na #378, as classes dela estão na `SharedMigrationCollection`); **AHC** = `ApiHostCompositionCollection` (1 AF compartilhado).

"exige porta" = em apps/api não há I*Repository; handlers/endpoints usam `AppDbContext` direto.

| Classe | Arquivo(s) | Fixture / contêiner | Cat. | Asserção que decide (teste, file:line) | Dublê proposto (B/C) ou destino | Exige produção? |
|---|---|---|---|---|---|---|
| A2ATaskLifecycleTests | A2ATaskLifecycleTests.cs, A2ATaskLifecycleTests.IndexingConfirm.cs | A2AF (PG+Rabbit) | A | `DocumentCreated_ReachesTheIndexingQueue_ThroughTheConfirmedPublisher_AndTheRequestIsRemoved` (IndexingConfirm.cs:24): pedido só sai da tabela após ack do broker (publisher confirm real) + BasicGet na fila | mantém; o .cs principal (4 testes, só BasicGet do job) é C se separado — ver Obs. | não |
| EmittedSqlCaptureTests | EmittedSqlCaptureTests.cs | AF | A | `BackgroundCommandInsideTheWindow_IsNotCounted`: o catálogo real do OpenIddict rodado dentro da janela num fluxo de serviço hospedado (sem a marca da captura e sem `HttpContext`) fica fora do SQL capturado, só os 2 comandos do `GET /knowledge-bases/indexing-summary`; `DirectCallInsideTheWindow_IsCounted`: a varredura chamada direto entra | mantém; entrou com a #388 (o guarda da #232) | não |
| AgentDelegationEndpointsTests | AgentDelegationEndpointsTests.cs | AF | A | `DelegatesToQuery_EmitsTieBreakAsLastOrderByTerm` (:418) SqlCapture do ORDER BY; `DelegatesTo_OrderedByDatabaseCollation_MatchesAcrossBothSurfaces` (:436) collation PG | mantém | não |
| AgentDescriptionAndSkillsMigrationTests [vazio] | AgentDescriptionAndSkillsMigrationTests.cs | PG próprio via IAsyncLifetime **na classe** (1 por teste) | A | `ExistingAgent_MigratesToNullDescriptionAndEmptySkills` (:37) migration | mantém; mover para MPC | não |
| AgentEndpointsTests | AgentEndpointsTests.cs | AF | A | `AgentListQuery_EmitsTieBreakAsLastOrderByTerm` (:45) SqlCapture; `AgentsWithEqualCreatedAt_AreTieBrokenById` (:24) empate forçado por UPDATE SQL | mantém | não |
| AgentHttpToolBindings/AgentHttpToolBindingTests | AgentHttpToolBindings/AgentHttpToolBindingTests.cs e os parciais .Replace, .Collision, .Response, .Concurrency | AF | A | `TheIndexRejectsACollisionWrittenStraightIntoTheDatabase` (.Collision.cs): o índice único recusa o `INSERT` em SQL cru; `Race2_PutDuringARename_CopiesTheNewName` e os outros três `Race*` (.Concurrency.cs): bloqueio de linha seguro pelo teste e o pedido visto esperando em `pg_stat_activity`; `TiedCreatedAt_IsOrderedById_InBothRoutes` (.Response.cs): empate forçado por `UPDATE` | mantém; entrou com a #344 **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): a marca `[MCP]` saiu. | não |
| AgentInsightsEndpointsTests | AgentInsightsEndpointsTests.cs | AgentInsightsFixture : AF | A | `DailyBucket_UsesTheLocalDay_NotTheUtcDay` (:381): handler é SQL cru (`SqlQuery`, bucket por fuso) | mantém | não |
| AgentKnowledgeBindingEndpointsTests | AgentKnowledgeBindingEndpointsTests.cs | AF | A | `KnowledgeBases_OrderedByDatabaseCollation_MatchesAcrossBothSurfaces` (:383) ordem pela collation do PG | mantém | não |
| AgentMcpBindingEndpointsTests | AgentMcpBindingEndpointsTests.cs | AF (banco do template) | A | `McpServersQuery_EmitsTieBreakAsLastOrderByTerm` (:259): SQL emitido pelo `SqlCapture`; `McpServers_OrderedByDatabaseCollation_MatchesAcrossBothSurfaces` (:291): collation | mantém o motor; **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template, saiu da `OwnContainerApiFactoryFixture` | não |
| AgentMcpServerAllowedToolsMigrationTests [vazio] | AgentMcpServerAllowedToolsMigrationTests.cs | PG próprio IAsyncLifetime na classe | A | `ExistingAgentMcpServerBinding_MigratesToEmptyAllowedTools` (:33) migration/jsonb default | mantém; mover para MPC | não |
| EmbeddingMetricsMigrationTests [vazio] | EmbeddingMetricsMigrationTests.cs | PG próprio IAsyncLifetime na classe (5 casos → 5 contêineres) | A | `EmbeddingCalls_HasAForeignKeyTo` (:67) schema/FK | mantém; mover para MPC | não |
| ExecutionMetricsMigrationTests [vazio] | ExecutionMetricsMigrationTests.cs | PG próprio IAsyncLifetime na classe (~10 casos) | A | `DecisionColumns_AreNullable_WithTheExpectedType` (:71) schema | mantém; mover para MPC | não |
| InsightsEndpointsTests | InsightsEndpointsTests.cs | InsightsFixture : AF | A | `DailyBucket_UsesTheLocalDay_NotTheUtcDay` (:194): handler SQL cru | mantém | não |
| KnowledgeBaseContentModeMigrationTests [vazio] | KnowledgeBaseContentModeMigrationTests.cs | MPC | A | `Migration_ReplacesTheSimpleForeignKeyByTheCompositeOne` (:122) FK composta | mantém | não |
| KnowledgeDocumentEventsMigrationTests [vazio] | KnowledgeDocumentEventsMigrationTests.cs | MPC | A | `Migration_HasTheChangeDetailCheckAndTheRouteIndex` (:115) CHECK; cascade (:93) | mantém | não |
| KnowledgeIndexingRequestsMigrationTests [vazio] | KnowledgeIndexingRequestsMigrationTests.cs | MPC | A | `Migration_CascadesFromTheDocument` (:100) | mantém | não |
| McpServerAuthHeaderNameMigrationTests [vazio] | McpServerAuthHeaderNameMigrationTests.cs | `SharedMigrationCollection` (banco vazio) | A | `ExistingBearerTokenServer_IsReadWithNullAuthHeaderName_AfterMigration` (:24): migra até a anterior pelo `IMigrator`, grava e migra | mantém o motor; **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco vazio na `SharedMigrationCollection`, saiu da MPC | não |
| McpServerEndpointsTests | McpServerEndpointsTests.cs | AF (banco do template) | A | `McpServerCatalogQuery_EmitsTieBreakAsLastOrderByTerm` (:41): SQL emitido; `AuthType` lido por SQL cru (:339) | mantém o motor; **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template, saiu da `OwnContainerApiFactoryFixture` | não |
| McpServerOAuthEndpointsTests | McpServerOAuthEndpointsTests.cs | MCT (banco do template) | A | `TheColumns_HoldTheMemberNames` (:90): `AuthType`/`OAuthClientAuthMethod` por SQL cru (o formato do conversor). Os outros 21 são B | mantém o motor; **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco) | não |
| McpServerOAuthMigrationTests [vazio] | McpServerOAuthMigrationTests.cs | `SharedMigrationCollection` (banco vazio) | A | `AServerSavedBeforeTheMigration_ReadsTheSixColumnsAsNull` (:23): idem | mantém o motor; **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco vazio na `SharedMigrationCollection`, saiu da MPC | não |
| RejectionMetricsMigrationTests [vazio] | RejectionMetricsMigrationTests.cs | MPC | A | `RejectionTable_HasNoForeignKeyAtAll` (:106) | mantém | não |
| SendMessageProviderRejectionTests | SendMessageProviderRejectionTests.cs | APR | A | `RejectionRow_SurvivesAgentDeletion_BecauseItHasNoForeignKey` (:166): cascade agents→a2a_tasks apaga a task, task_rejections fica | mantém | não |
| ExternalApplicationAgentEndpointsTests | ExternalApplications/ExternalApplicationAgentEndpointsTests.cs | EA | A | `TheDatabase_RefusesAnEmptyList_AndRepeatedValuesAreStoredOnce` (:20) CHECK `cardinality(operations) > 0` → DbUpdateException | mantém | não |
| ExternalApplicationEndpointsTests | ExternalApplications/ExternalApplicationEndpointsTests.cs | EA | A | `ARepeatedName_IgnoringCase_IsConflict_EvenAgainstADeactivatedOne` (:82) índice único NormalizedName; `ADeactivationThatFailsHalfway_LeavesTheApplicationAndItsSecretsAsTheyWere` (:258) rollback de transação (interceptor) | mantém | não |
| ExternalApplicationIssuerTests | ExternalApplications/ExternalApplicationIssuerTests.cs | EA | A | `OfflineAccess_GivesNoRefreshToken_AndWritesNoTokenNorAuthorization` (:243) conta linhas `openiddict_tokens/authorizations` por SQL cru; `ABurstOfTokens_WritesTheLastUseAtMostOncePerMinute` (:198) ExecuteUpdate condicional (ButecoApplicationManager) | mantém | não |
| KnowledgeBaseCatalogTests [conc] | Knowledge/KnowledgeBaseCatalogTests.cs, .Deletion.cs, .Synced.cs, .SyncedCreation.cs | AF (+ hosts derivados WithWebHostBuilder) | A | `Database_RefusesSyncedBaseWithoutFolder` (Synced.cs:168) CHECK; `FolderIndex_ConcurrentInsertsOfTheSameFolder_ExactlyOneWins` (Synced.cs:246) índice único parcial; `DeleteBase_LocksTheBaseRowBeforeDeletingDocuments_InOneTransaction` (Deletion.cs:238) FOR UPDATE; SqlCapture (cs:48) | mantém | não |
| KnowledgeBaseIndexingSummaryTests | Knowledge/KnowledgeBaseIndexingSummaryTests.cs | AF | A | `SummaryQuery_EmitsTieBreakAsLastOrderByTerm` (:190); `SummaryQuery_CostDoesNotGrowWithNumberOfBases` (:131) SQL capturado | mantém | não |
| KnowledgeDocumentCatalogTests [conc] | Knowledge/KnowledgeDocumentCatalogTests.cs, .BaseDeletion.cs, .Concurrency.cs, .ContentRefusal.cs, .IndexingDispatch.cs, .IndexingRequests.cs, .Synced.cs | AF (+ hosts derivados) | A | `ContentLengthBytes_IsMeasuredInUtf8Bytes_NotCharacters` (cs:320) coluna gerada; `DocumentUpdateAndDelete_CarryTheReadRevisionInTheWhereClause` (Concurrency.cs:33) token de concorrência; `DispatchQueries_AreEmittedWithForUpdateSkipLocked` (IndexingDispatch.cs:181); `Database_RefusesDuplicatedExternalRefInTheSameBase` (Synced.cs:212) índice parcial | mantém | não |
| KnowledgeDocumentDeleteTests | Knowledge/KnowledgeDocumentDeleteTests.cs | AF | A | `DeletingTheBaseRow_RemovesItsEventsAndOnlyIts` (:175) cascade do banco (DELETE cru) | mantém | não |
| KnowledgeDocumentIndexingContractTests | Knowledge/KnowledgeDocumentIndexingContractTests.cs | AF | A | `DeletingAnIndexedDocument_Succeeds_AndLeavesNoOrphanFragment` (:189) fragmento `::vector` + cascade | mantém | não |
| KnowledgeDocumentUpdateTests | Knowledge/KnowledgeDocumentUpdateTests.cs | AF | A | `DocumentEventsTable_RejectsUpdatedWithoutAnyChange` (:261) PostgresException de CHECK; `UpdateDocument_RecalculatesContentLengthBytes` (:70) coluna gerada | mantém | não |
| KnowledgeIndexDiagnosticsTests | Knowledge/KnowledgeIndexDiagnosticsTests.cs | AF | A | `Items_AreOrderedByDatabaseCollation_NotByDotNetComparer` (:145); `Route_EmitsASingleQuery_RegardlessOfBasesAndDocuments` (:163) | mantém | não |
| AgentBeforeCurationMigrationTests [vazio] | Providers/AgentBeforeCurationMigrationTests.cs | Fixture : AF (MigratesOnInitialize=false) | A | `AnAgentWithAPairOutsideTheNine_RecordedBeforeTheMigration_IsAcceptedAfterIt` (:47) migra até a anterior, insere, migra | mantém | não |
| LlmEnabledModelsMigrationTests [vazio] | Providers/LlmEnabledModelsMigrationTests.cs | PG próprio IAsyncLifetime na classe | A | `OnAPopulatedDatabase_PairsInUseAreEnabledOnce_WithoutNullsAndWithoutUnknownProviders` (:59) migration com dados | mantém; mover para MPC | não |
| ModelCurationEndpointsTests | Providers/ModelCurationEndpointsTests.cs | MC | A | `TwoRequestsForTheSamePair_AnswerTheSecondWith200_NeverWith500` (:195) violação de PK no SaveChanges tratada | mantém | não |
| ProviderAvailabilityTests | Providers/ProviderAvailabilityTests.cs | MC | A | `AConfiguredProvider_BringsExactlyTheEnabledModels_InTheDatabaseOrder` (:55) compara com `ORDER BY "Model"` do PG (collation) | mantém | não |
| AgentA2AAddressesTests | AgentA2AAddressesTests.cs | AF | B | `GetAgentById_ReturnsBothA2AAddresses` (:23): endereços vêm de PublicUrl; banco só guarda o agente | fake em memória de porta de Agent; exige porta. InMemory não: Agent.Skills é jsonb com conversão | sim: porta Agent + anel sem PG (ver Obs. 1) |
| AgentCardEndpointTests | AgentCardEndpointTests.cs | **A2AF (PG+Rabbit, Rabbit não usado)** | B | `GetAgentCard_AfterUpdatingAgent_ReflectsNewValuesWithoutStaleData` (:76): mapeamento agente→card; SQL cru só para semear legado (:200) | trocar fixture para AF já (sem dublê); depois fake de porta Agent **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** AF, sem o RabbitMQ; a URL esperada vem da url pública; guardas g8 e g9 | troca de fixture: não; dublê: sim (porta) |
| AgentCreateProviderValidationTests | AgentCreateProviderValidationTests.cs | AF | B | `CreateAgent_WithModelNotInProviderCatalog_ReturnsValidationProblem` (:36) validação 400 | fake de porta de modelos habilitados/Agent; exige porta | sim |
| AgentDeactivationTests | AgentDeactivationTests.cs | ADF | B | `SendMessage_ForInactiveAgent_RecordsAgentInactiveReason` (:139) regra de domínio + FakeTaskJobPublisher | fakes de porta Agent/TaskRejection/task store; InMemory não: PostgresTaskStore usa ExecuteDelete e payload jsonb | sim |
| AgentMcpBindingToolValidationTests | AgentMcpBindingToolValidationTests.cs | MCT (banco do template) | B | `ReplaceAgentMcpServers_ToolNotOfferedByServer_ReturnsValidationProblemAndKeepsExistingLinks` (:44): o banco guarda os vínculos | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| AgentUpdateProviderValidationTests | AgentUpdateProviderValidationTests.cs | AF | B | `UpdateAgent_WithModelNotInProviderCatalog_ReturnsValidationProblem` (:46); SQL cru só arranjo legado (:94) | fake de porta Agent/modelos; exige porta | sim |
| GoneLoginTests | GoneLoginTests.cs | LU | B | `GoneLogin_WithIssuerUserToken_Is404` (:45) rota removida; banco só p/ usuário e tokens do emissor | fake de porta User + stores OpenIddict | sim (alto) |
| McpAuthHeaderValidationTests | McpAuthHeaderValidationTests.cs | MCT (banco do template) | B | `CreateCustomHeader_RejectedHeaderName_ReturnsValidationProblemWithoutCreating` (:54): 400 pelas `OutboundAuthHeaderRules` (`OutboundAuth/`; pendência da #341) | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpConnectionTestEndpointsTests | McpConnectionTestEndpointsTests.cs | MCT (banco do template) | B | `TestSavedConfig_CredentialDecryptionFailure_ReturnsFailureWithoutNetworkAttempt` (:192): o `UPDATE` cru só corrompe a credencial (arranjo) | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerSavedCredentialRecheckTests | McpServerSavedCredentialRecheckTests.cs | MCT (banco do template) | B | `SavedBearerWithLineBreak_TestAndTools_ReturnTheOwnReason_WithoutAnyRequestOrTheValue` (:37): o SQL cru só semeia a linha (:117) | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpOAuthValidationTests | McpOAuthValidationTests.cs | MCT (banco do template) | B | `TokenUrlWithUserInfo_IsRejected_WithoutEchoingIt` (:59): 400 pelas `OAuthClientCredentialsRules` (`OutboundAuth/`; pendência da #341) | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerCustomHeaderConnectionTests | McpServerCustomHeaderConnectionTests.cs | MCT (banco do template) | B | `Update_BearerToCustomHeader_WithoutCredential_Returns400AndKeepsTheRecordUntouched` (:202); SQL cru (:264) só arranjo | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerDestinationTests | McpServerDestinationTests.cs (classe 1) | sem fixture de classe; o `:61` com MD própria (banco do template) | B | `SavedServer_Discovery_WithLinkLocalIpv6_IsDestinationBlocked` (:61): o único que salva. Os outros 8 métodos (10 casos) são D | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): os 8 métodos D sem host nem banco, pela `McpConnectionTesterHttpClient.Add` (o registro do `Program.cs`, só mudado de lugar; design D3); o `:61` sobe e descarta o próprio host; guarda g1 | sim (só p/ :61) |
| McpServerRestrictedDestinationTests | McpServerDestinationTests.cs (classe 2, :207) | sem fixture (a `McpRestrictedDestinationFixture` saiu) | D | `Loopback_WithTheOptionOff_IsDestinationBlocked_WithoutRequest` e `PrivateNetwork_WithTheOptionOff_IsDestinationBlocked`: teste não salvo | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): sem host nem banco, pela mesma função, com as duas opções desligadas; guarda g2 | não (se compor serviços sem host) |
| McpServerOAuthConnectionTests | McpServerOAuthConnectionTests.cs | MCT (banco do template) | B | `ACredentialThatCannotBeDecrypted_AsksForNoToken` (:213); SQL cru (:244) só arranjo | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerResultMessageTests | McpServerResultMessageTests.cs | MCT (banco do template) | B | `SavedCustomHeaderServer_Answering308_IsRedirectRefused_AndNothingGoesToTheLocation` (:83); a maioria é classificação pura | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerToolsEndpointTests | McpServerToolsEndpointTests.cs | MCT (banco do template) | B | `ListTools_InactiveMcpServer_StillExecutesDiscovery` (:87) | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerUrlChangeByRoleTests | McpServerUrlChangeByRoleTests.cs | MCT (banco do template) | B | `DemotedAdmin_WithTheTokenStillAdmin_Gets400` (:102): o papel gravado contra o do token | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerUrlChangeTests | McpServerUrlChangeTests.cs | MCT (banco do template) | B | `Update_BearerToken_WithBlankCredential_KeepsOnlyWhenTheUrlIsTheSame` (:57) | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| McpServerUrlFormatTests | McpServerUrlFormatTests.cs | MCT (banco do template) | B | `SavedRowOutOfFormat_Retest_ReturnsUnknownWithFixedText_WithoutRequest` (:64): linha fora do formato semeada | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco); o dublê pediria porta | sim |
| ProviderEndpointsTests | ProviderEndpointsTests.cs | AF | B | `ListProviders_ProviderWithApiKeyConfigured_AppearsWithItsModels` (:13): modelos vêm do seed da migration de llm_enabled_models | fake de porta de modelos habilitados (ProviderCatalogService já é o ponto natural) | sim |
| NoProvidersConfiguredTests | NoProvidersConfiguredTests.cs | NoProvidersConfiguredFixture (PG próprio) | B | `ListProviders_NoProviderConfigured_ReturnsEmptyListWithoutError` (:13) via ProviderCatalogService (lê banco) | idem ProviderEndpointsTests; ou fundir com ele | sim |
| RoleMatrixTests | RoleMatrixTests.cs | Fixture : LU | B | `EachRoute_ForEachRole_FollowsTheTable` (:188) 403 vazio × não-403; chama TODA rota com ids aleatórios | inviável na prática: dublê de toda persistência + OpenIddict. `TheProductionTable_IsTheExpectedMatrix` (:171) é D puro | sim (alto) |
| RoleRoutesServiceOnlyTests | RoleRoutesServiceOnlyTests.cs | ADF | B | `PanelAdmin_IsForbiddenOnTheSyncRoutes_AndWritesNothing` (:20) 403 + nada gravado | fakes de porta KnowledgeBase/Document/Agent | sim |
| RouteAuthenticationTests | RouteAuthenticationTests.cs | AF | B | `GetAgentCard_WithoutToken_StaysAnonymous` (:34) cria agente; o resto é 401/anônimo (D) | separar; os 401 → AHC | sim (só :34) |
| ServiceScopeAuthorizationTests | ServiceScopeAuthorizationTests.cs | AF | B | `ConnectorsToken_OnDeleteKnowledgeBase_ReturnsForbiddenAndKeepsTheBase` (:135); `ProductionServiceRouteLists_MatchTheBuiltHostEndpoints` (:218) é D | fakes de porta; InMemory não: DeleteKnowledgeBase usa FOR UPDATE + ExecuteDelete | sim |
| ApplicationA2ARouteTests | ExternalApplications/ApplicationA2ARouteTests.cs | EA | B | `SomeoneElsesTask_AnOwnerlessTask_AndAnOwnTaskOnAnotherAgent_AreNotFound` (:260) dono da task | fake de task store/porta ExternalApplication + stores OpenIddict (client credentials); InMemory não: PostgresTaskStore ExecuteDelete, payload jsonb, CHECK em external_application_agents | sim (alto) |
| ExternalApplicationAuthorizationTests | ExternalApplications/ExternalApplicationAuthorizationTests.cs | EA | B | `ApplicationToken_OnEveryAuthenticatedRoute_ExceptTheA2A_ReturnsForbidden` (:32) | idem (OpenIddict stores) | sim (alto) |
| KnowledgeDocumentReindexTests | Knowledge/KnowledgeDocumentReindexTests.cs | AF | B | `Reindexing_DoesNotChangeContentRevision` (:85) regra de domínio + publisher fake | fake de porta KnowledgeDocument + dispatcher; InMemory não: coluna gerada ContentLengthBytes, ContentRevision concurrency token, CHECKs, índice parcial ExternalRef, dispatcher `FromSql … FOR UPDATE SKIP LOCKED` em toda escrita | sim |
| KnowledgeEmptyCatalogTests | Knowledge/KnowledgeEmptyCatalogTests.cs | AF | B | `ListKnowledgeBases_WithNoBases_ReturnsEmptyListNotNotFound` (:21) precisa de banco vazio | fake de porta KnowledgeBase | sim |
| KnowledgeRouteAuthenticationTests | Knowledge/KnowledgeRouteAuthenticationTests.cs | AF | B | `DeleteKnowledgeDocument_WithoutToken_ReturnsUnauthorizedAndDocumentSurvives` (:72) 401 + estado | 401 puros → AHC; os de "nada gravado" → fake de porta | sim |
| VendorModelsEndpointTests | Providers/VendorModelsEndpointTests.cs | MC | B | `AnEnabledModel_ComesMarked` (:153) único que lê banco; resto é HTTP do fornecedor fake | fake de porta de modelos habilitados | sim |
| CorsTests | CorsTests.cs | AF | D | `GetAgents_WithAllowedOrigin_ReturnsAccessControlAllowOriginHeader` (:10) só header CORS | AHC (host compartilhado) **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** AHC; guarda g4 | não |
| HealthCheckTests | HealthCheckTests.cs | AF | D | `Health_Endpoint_Returns_Ok` (:9); health sem check de banco | AHC **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** AHC; guarda g5 | não |
| HttpClientHeaderRedactionTests | HttpClientHeaderRedactionTests.cs | AHC | D | `McpConnectionTesterClient_RedactsHeaderValuesInLogs` (:32): lê as `HttpClientFactoryOptions` do host composto; nenhum caso toca o banco | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): AHC, sem banco próprio (decisão do dono), saiu da `OwnContainerApiFactoryFixture` | não |
| ServiceTokenDelegatingHandlerTests | ServiceTokenDelegatingHandlerTests.cs | AF | D | `ALateUnauthorized_ForATokenAlreadyReplaced_KeepsTheNewOne` (:61) lógica de cache do handler; banco só p/ o anel do ServiceAccessTokenIssuer | unitário com emissor dublado (ServiceAccessTokenIssuer é sealed → precisa interface) ou AHC **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** AHC, sem interface nova; guarda g7 | sim p/ unitário (interface do emissor); não p/ AHC |
| NginxNavigationEndpointsTests | NginxNavigationEndpointsTests.cs | FederatedLoginFixture (: LU) | D | `EveryTopLevelNavigationPath_HasItsOwnExactBlock_ToTheApi_WithoutTheDeviation` (:31) lê OpenIddictClientOptions + nginx.conf | host compartilhado com provedor federado | não |
| NginxNavigationEndpointsWithoutProviderTests | NginxNavigationEndpointsTests.cs | LU | D | mesmo teste herdado (:31) | AHC **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** AHC, com `ApiFactoryFixture` no lugar da LU; guarda g6 | não |
| NginxRouteCoverageTests | NginxRouteCoverageTests.cs | AHC (já compartilhado) | D | `EveryServedPrefixHasABlock_AndEveryBlockPrefixIsServed` (:42) EndpointDataSource | já otimizado | não |
| RouteDeclarationValidationTests | RouteDeclarationValidationTests.cs | AHC (já compartilhado) | D | `RealComposition_EveryAuthenticatedRouteIsDeclared` (:147); demais são puros | já otimizado | não |
| McpConnectionTesterListToolsTests | McpConnectionTesterListToolsTests.cs | MCT (banco do template) | D | `ListToolsAsync_HandshakeSuccessful_ReturnsToolsFromServer` (:12): resolve o `IMcpConnectionTester` do DI; nenhum caso toca o banco | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MCT só trocou o banco), pelo pedido; candidata a extração D em change própria | não |
| HttpTools/HttpToolCatalogTests | HttpTools/HttpToolCatalogTests.cs e os parciais .Endpoints, .Destination, .Credential, .TokenTest, .Sentinel e, da #343, .Operations, .OperationSecrets, .BodyOrder | HTF (`HttpToolTestFixture`: banco do template; endpoints de token falsos da Ferramenta e do MCP, captura de log) | A | `TiedCreation_IsOrderedById` (.Endpoints.cs): empate de `CreatedAt` forçado por `UPDATE` em SQL cru e ordem por id; `Admin_CreatesAnOAuthTool_WithResourceOffByDefault_AndTheMethodsAreStoredByName` (.Endpoints.cs): enums lidos por SQL cru na coluna; `BodyKeyOrder_SurvivesTheColumn_TheApi_AndThePreview` (.BodyOrder.cs, #343): ordem das chaves lida por SQL cru na coluna `json` | mantém o motor; **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a HTF só trocou o banco) | não |
| HttpTools/HttpToolOperationTestTests | HttpTools/HttpToolOperationTestTests.cs | `HttpToolOperationTestFixture` (derivada da AF: banco do template; endpoint de token falso; destino em loopback; captura de log) | B | `Get_ReachesTheSavedBaseUrl_AndReturnsTheThreeParts`: decide pela linha bruta do servidor falso; o banco só guarda a Ferramenta e a operação. `TheTest_IsLoggedWithTheUser_WithoutTheOperationId_AndCreatesNoTask` conta `a2a_tasks` antes e depois | porta de catálogo das Ferramentas; entrou com a #346 **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): a marca `[MCP]` saiu. | sim (porta) |
| HttpTools/HttpToolOperationCountTests | HttpTools/HttpToolOperationCountTests.cs | AF (banco do template) | A | `List_CountsInASingleQuery`: o SQL emitido pela lista (um comando lê `http_tools` e `http_tool_operations`); os outros casos leem a contagem da subconsulta | mantém; entrou com a #347 **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): a marca `[MCP]` saiu. | não |
| HttpTools/HttpToolOperationSecretKeptWireAgreementTests | HttpTools/HttpToolOperationSecretKeptWireAgreementTests.cs | `HttpToolOperationTestFixture` (derivada da AF: banco do template; destino em loopback) | B | `ThePutTheEditorSends_KeepsTheSecret_ProvedByTheTestRoute`: decide pela linha bruta do servidor falso; o banco só guarda a Ferramenta e a operação | porta de catálogo das Ferramentas; entrou com a #348 **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): a marca `[MCP]` saiu. | sim (porta) |
| HttpTools/HttpToolTokenDestinationTests | HttpTools/HttpToolTokenDestinationTests.cs | MD (banco do template) | D | `ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent` (:22); o banco só guarda o Admin do arranjo | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MD só trocou o banco), pelo pedido; candidata a extração D em change própria | não |
| McpServerOAuthDestinationTests | McpServerOAuthDestinationTests.cs | MD (banco do template) | D | `ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent` (:34): teste não salvo | **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): banco do template (a MD só trocou o banco), pelo pedido; candidata a extração D em change própria (o registro dos clientes de token está inline no `Program.cs`) | não |
| AgentCardSecuritySchemeTests | AgentCardSecuritySchemeTests.cs | AF | D | `GetAgentCard_DeclaresTheButecoOAuth2ClientCredentialsScheme` (:15) esquema estático; agente criado só p/ ter rota | unitário do montador do card, ou AHC **Fica (decisão do dono, F4a1, #385, 16/12/2026):** levá-la ao AHC afrouxaria o critério da coleção, e ela seguiria com host e banco | não |

### Unitárias sem contêiner

- AdvisoryLockKeysTests — U (sem contêiner)
- AesGcmMcpCredentialCipherTests — U (sem contêiner)
- AgentDelegationCycleDetectorTests — U (sem contêiner)
- AgentResponseWireFormatTests — U (sem contêiner)
- AgentSkillMapperTests — U (sem contêiner)
- ConnectorsConfigurationStartupValidationTests — U (sem contêiner; WebApplicationFactory sem PG)
- CreateAgentCommandHandlerTests — U (sem contêiner; **EF InMemory**)
- McpConnectionTesterDnsTests — U (sem contêiner)
- McpOAuthResourceAndRedactionTests — U (sem contêiner)
- McpOAuthTokenClientTests — U (sem contêiner)
- McpFailureReasonWireAgreementTests — U (sem contêiner; entrou com a #167)
- McpSavedCredentialRawSocketTests — U (sem contêiner; `TcpListener` local, entrou com a #167)
- OutboundAuthHeadersTests — U (sem contêiner; entrou com a #341)
- OutboundAuthValidationTests — U (sem contêiner; entrou com a #341)
- OutboundCredentialBindingTests — U (sem contêiner; entrou com a #341)
- MetricsRegimeStartupValidationTests — U (sem contêiner; host sem PG)
- NginxRoutingReaderTests — U (sem contêiner)
- ProductVersionCoherenceTests — U (sem contêiner)
- RejectionMetricsWriterTests — U (sem contêiner; Npgsql para 127.0.0.1:1 de propósito)
- RouteAuthenticationStartupFailureTests — U (sem contêiner)
- ServiceScopeRouteValidationTests — U (sem contêiner)
- TimeZoneStartupValidationTests — U (sem contêiner; host sem PG)
- ExternalApplications/ExternalApplicationSecretTests — U (sem contêiner)
- Infrastructure/AesGcmEnvelopeTests — U (sem contêiner)
- Knowledge/KnowledgeContentRefusalCodesTests — U (sem contêiner)
- Knowledge/KnowledgeDocumentEventCursorTests — U (sem contêiner)
- Knowledge/KnowledgeDocumentUpdateOutcomeTests — U (sem contêiner)
- Knowledge/KnowledgeExtractorStartupValidationTests — U (sem contêiner; host sem PG)
- Knowledge/KnowledgeIndexingDispatchWindowTests — U (sem contêiner)
- Knowledge/KnowledgeIndexingPublisherDependencyTests — U (sem contêiner)
- Knowledge/KnowledgeProductionRegistrationTests — U (sem contêiner; host sem PG)
- Knowledge/KnowledgeSyncEntityTests — U (sem contêiner)
- Knowledge/KnowledgeWireFormatTests — U (sem contêiner)
- Knowledge/MarkdownSourceExtractorTests — U (sem contêiner)
- Knowledge/SyncCodeTests — U (sem contêiner)
- KnowledgeSync/ConnectorsFolderClientTests — U (sem contêiner)
- Providers/VendorModelListerRegistrationTests — U (sem contêiner; host sem PG)
- HttpTools/HttpToolCredentialKeyStartupValidationTests — U (sem contêiner; host sem PG; entrou com a #342)
- HttpTools/AesGcmHttpToolCredentialCipherTests — U (sem contêiner; entrou com a #342)
- HttpTools/HttpToolTokenTestFailureReasonWireTests — U (sem contêiner; entrou com a #342)
- HttpTools/OAuthTokenFailureReasonMappingTests — U (sem contêiner; entrou com a #342)
- HttpTools/OutboundAuthHeaderRulesMcpPrefixTests — U (sem contêiner; entrou com a #342)
- HttpTools/HttpToolOperationUnitTests — U (sem contêiner; entrou com a #343)
- HttpTools/HttpToolPathRulesTests — U (sem contêiner; entrou com a #343)
- HttpTools/HttpToolHeaderAgreementTests — U (sem contêiner; entrou com a #345)
- HttpTools/HttpToolOperationTestOutcomeWireTests — U (sem contêiner; entrou com a #346)
- HttpTools/HttpToolOperationTestHttpClientTests — U (sem contêiner; entrou com a #346)
- HttpTools/HttpToolFailureReasonWireAgreementTests — U (sem contêiner; entrou com a #347)
- HttpTools/HttpToolOperationTestOutcomeWireAgreementTests — U (sem contêiner; entrou com a #348)

(Infrastructure/ e KnowledgeSync/ não têm classe com contêiner. Knowledge/KnowledgeSyncTestSeed.cs e Knowledge/KnowledgeTestClient.cs são helpers.)

### Observações

1. **Todo host precisa de Postgres, mesmo sem tocar dado.** O `IdentityKeyRingGate` (src/Buteco.Api/Identity/Keys/IdentityKeyRingGate.cs) responde 503 a toda rota enquanto o anel não carrega, e o anel carrega do PG com `pg_advisory_xact_lock` em SQL cru (IdentityKeyRing.cs:130). O token do painel nas fixtures é assinado por esse anel. Logo, qualquer B/D que continue com host HTTP exige, além da porta do agregado, **uma porta para o armazenamento do anel** (mudança de produção). Os fluxos de usuário e de aplicação (LU/EA) também passam pelos stores EF do OpenIddict. Na prática, o B barato é testar o handler Mediator direto, sem host; códigos HTTP/autorização continuam pedindo host.
2. **EF InMemory é inviável em quase todo o apps/api**, além de xmin/check/coluna gerada/jsonb: o dispatcher de indexação roda `FromSql … FOR UPDATE SKIP LOCKED` em toda escrita de documento (KnowledgeIndexingRequestDispatcher.cs:155); DeleteKnowledgeBase e ExternalApplicationEndpoints usam `FOR UPDATE`; `ExecuteUpdate/ExecuteDelete` (sem suporte no InMemory) aparecem em PostgresTaskStore, ProviderCurationEndpoints, ExternalApplicationAgentEndpoints, ButecoApplicationManager; Insights é SQL cru. Já existe precedente de InMemory em CreateAgentCommandHandlerTests (só Agent).
3. **Ganhos sem dublê e sem produção (maiores que os B):**
   - 5 classes de migration sobem PG em `IAsyncLifetime` **na própria classe**, o que no xUnit é 1 contêiner **por teste** (o próprio MigrationPostgresFixture documenta isso): AgentDescriptionAndSkills (1), AgentMcpServerAllowedTools (1), EmbeddingMetrics (≈5), ExecutionMetrics (≈10, theory com 8 InlineData), LlmEnabledModels (2) ≈ 19 contêineres. Mover para `MigrationPostgresCollection` → 0 contêiner novo.
   - AgentCardEndpointTests usa A2ATaskLifecycleFixture e paga **RabbitMQ sem usar**: trocar para AF.
   - As classes D de composição/header (Cors, HealthCheck, HttpClientHeaderRedaction, NginxNavigationWithoutProvider, AgentCardSecurityScheme, partes D de RouteAuthentication/ServiceScopeAuthorization/RoleMatrix) cabem na `ApiHostCompositionCollection` (contêiner compartilhado). McpServerOAuthDestinationTests e McpServerRestrictedDestinationTests poderiam dividir um MD. (Feito: Cors, HealthCheck e NginxNavigationWithoutProvider na F4a1, #385; HttpClientHeaderRedaction na #378; a McpServerRestrictedDestination saiu do host na #378.)
4. **Classes que parecem B mas têm um teste A:** McpServerOAuthEndpointsTests (só :90 lê coluna crua); AgentEndpointsTests e McpServerEndpointsTests (só os guardas de ordenação :24/:45 e :21/:40, mais o :323); A2ATaskLifecycleTests (só IndexingConfirm.cs é semântica de broker; os 4 testes do .cs principal só fazem BasicGet do job → C com FakeTaskJobPublisher, que já existe, se a classe for separada; o contêiner Rabbit continua por causa do IndexingConfirm). ProviderAvailabilityTests é A só pelo :55 (ordem da collation).
5. **Classes B que são quase inteiras D:** McpServerDestinationTests (8 de 9 casos não salvam), McpServerResultMessageTests (classificação pura na maioria), RouteAuthenticationTests (só :34 cria dado), VendorModelsEndpointTests (só :153 lê banco).
6. **Ex-`[MCP]`** (frente #341–#349, fechada com a #349; a marca saiu na #378, 22/12/2026): as 28 com contêiner e as 21
   unitárias desta tabela. As 24 que ficavam no contêiner em que estavam foram ao servidor compartilhado, e as 4 que já
   estavam no template (`AgentHttpToolBinding`, `HttpToolOperationTest`, `HttpToolOperationCount`,
   `HttpToolOperationSecretKeptWireAgreement`) só perderam a marca. Ficam D com banco do template, candidatas a
   extração em change própria: `McpConnectionTesterListTools`, `McpServerOAuthDestination` e `HttpToolTokenDestination`.
7. RoleMatrixTests: B no papel, mas o dublê exigiria fakes de toda a persistência + OpenIddict. Custo alto para economizar 1 contêiner. Só `TheProductionTable_IsTheExpectedMatrix` (:171) sai barato como unitário.
8. ExternalApplications*: além da porta, o fluxo client_credentials depende dos stores EF do OpenIddict (openiddict_applications/tokens). Dublê = stores customizados, fora de escopo razoável.

### Contagem (classes com contêiner, 1 linha = 1 classe)

- **A: 38** (34 na leitura; +1 `HttpToolCatalogTests`, da #342; +1 `AgentHttpToolBindingTests`, da #344; +1 `HttpToolOperationCountTests`, da #347, que a contagem não tinha somado até a #378; +1 `EmittedSqlCaptureTests`, da #388)
- **B: 33** (30 na leitura; +1 `McpServerSavedCredentialRecheckTests`, conferência contra `41c0d09`; +1 `HttpToolOperationTestTests`, da #346; +1 `HttpToolOperationSecretKeptWireAgreementTests`, da #348)
- **C: 0** (A2ATaskLifecycleTests.cs principal viraria C se a classe for separada)
- **D: 13** (12 na leitura; +1 `HttpToolTokenDestinationTests`, da #342)
- Total com contêiner: 84 (83 até a #378, sem a `HttpToolOperationCountTests`). Linhas, não contêineres: 3 delas já não sobem banco próprio (`HttpClientHeaderRedaction` no AHC; `McpServerRestrictedDestination` e 8 métodos da `McpServerDestination` sem host)
- U (sem contêiner): 49 (32 na leitura; +5 da #167 e da #341; +5 da #342; +2 da #343; +1 da #344; +1 da #345; +2 da #346; +1 da #348)
- Marcadas `[MCP]`: nenhuma desde a #378 (22/12/2026). Antes, 28 com contêiner (A 8, B 15, D 5; a contagem dizia 27, sem a `HttpToolOperationCountTests` da #347) e 21 unitárias

---

## Inventário apps/api — Identity/ e Users/ (contêiner → dublê?)

Base: `apps/api/tests/Buteco.Api.Tests/`. Linhas citadas são do arquivo de teste. Leitura estática; nada rodado.

Fixtures: `ApiFactoryFixture` (1 Postgres por instância; migra e carrega o anel no `InitializeAsync`); `LocalUsersFixture`, `UserBootstrapFixture`, `FederatedLoginFixture` (e derivadas: `HostedDomain…`, `Unreachable…`, `Hanging…`, `DiscoveryCount…`, `FederatedInvitationFixture`, `RestartedWithoutProviderFixture`, `WithoutProviderCountingFixture`, `LogPrivacyFixture`) herdam dela → 1 contêiner por classe. `MigrationPostgresFixture` (collection `Migration Postgres`) → 1 contêiner para todas as classes da collection, banco novo por caso.

Siglas na coluna dublê: **PA** = porta do anel de chaves (hoje `IdentityKeyRing` lê `identity_keys` sob `pg_advisory_xact_lock`, IdentityKeyRing.cs:129); **SO** = stores do OpenIddict em memória (applications/authorizations/tokens/scopes; o OpenIddict não traz store em memória, e o modo degradado muda o comportamento); **PU** = porta(s) de usuários/links/2 etapas/vínculos (hoje endpoints usam `AppDbContext` direto, com `ExecuteUpdate` condicional, `FromSql … FOR UPDATE`, lock consultivo e captura de 23505); **PT** = `LoginThrottleStore` atrás de interface (hoje `INSERT … ON CONFLICT`, `FOR UPDATE`, `ExecuteDelete`). Todo B "exige porta".

| Classe | Arquivo(s) | Fixture / contêiner | Cat. | Asserção que decide (teste, file:line) | Dublê proposto (B/C) ou destino | Exige produção? |
|---|---|---|---|---|---|---|
| IdentityKeyRingGateTests [vazio] | Identity/IdentityKeyRingGateTests.cs | host por teste (`new UnmigratedFactory`/`new ApiFactoryFixture`): 3 contêineres | A | `BeforeMigration_EveryRouteIs503…`: 503 + Retry-After antes de migrar, JWKS 200 depois do `MigrateAsync` sem reinício (:39-53) | mantém | não |
| IdentityKeyPersistenceTests | Identity/IdentityKeyPersistenceTests.cs | IClassFixture<ApiFactoryFixture> + 2 hosts `WithWebHostBuilder` no mesmo banco | B | `Restart_AgainstTheSameDatabase_KeepsTheKid_AndCreatesNoRow`: 2º host lê o mesmo kid e não cria linha (:33-43) | fake de PA singleton compartilhado entre os hosts | sim (PA) |
| ServiceClientTokenTests | Identity/ServiceClientTokenTests.cs | IClassFixture<ApiFactoryFixture> | B | `AnotherAppScope_IsRefused_WithoutToken`: invalid_request sem access_token (:60-68) | SO + PA | sim (SO, PA) |
| IdentityKeyRotationTests | Identity/IdentityKeyRotationTests.cs | IClassFixture<RotationFixture : ApiFactoryFixture> | B | `Rotation_PublishesAhead_SwitchesWithoutRestart…`: kid troca/JWKS pelo relógio (:59-102) | fake de PA (criação de chave hoje sob lock consultivo) | sim (PA) |
| IdentityTokenPruneConcurrencyTests [vazio] [conc] | Identity/IdentityTokenPruneConcurrencyTests.cs | collection Migration Postgres | A | `WithThePruneLockHeld_TheCycleSkips…`: lock `pg_advisory_xact_lock` preso por outra transação → Skipped (:43-56) | mantém | não |
| IdentityOverviewEndpointTests | Identity/IdentityOverviewEndpointTests.cs | IClassFixture<Fixture : LocalUsersFixture> | A | `ListSigningKeys_DoesNotSelectTheMaterialColumn`: SQL capturado sem `protected_material` (:184-194); demais casos são B | mantém (ou separar o caso SQL) | não |
| IdentityOverviewKeyStatesTests | Identity/IdentityOverviewEndpointTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `InUseNextAndRetiring_InTheOrderOfTheBoard…`: estados e datas = linhas gravadas (:299-317) | fake de PA semeável | sim (PA) |
| IdentityIssuerCoexistenceTests | Identity/IdentityIssuerCoexistenceTests.cs | IClassFixture<ApiFactoryFixture> | B | `IssuerJwt_OnAgents_IsUnauthorized` (:27-39) | SO + PA | sim |
| ExtendIdentityKeyRetentionMigrationTests [vazio] | Identity/ExtendIdentityKeyRetentionMigrationTests.cs | collection Migration Postgres | A | `ExtendsOnlyTheSigningKeysBelowFifteenDays`: migra até a anterior, insere por SQL, migra, confere janelas (:26-65) | mantém | não |
| ServiceAccessTokenIssuerCacheTests | Identity/ServiceAccessTokenIssuerCacheTests.cs | IClassFixture<ApiFactoryFixture> | B | `Generating_WritesNoTokenRow`: contagem do token store inalterada (:77-86); `ThePublicSurface…` é D puro (:26-33) | SO + PA | sim |
| UserGrantClaimsRefreshTests | Identity/UserGrantClaimsRefreshTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `AnEditedName_ReachesTheNextRenewal…` (:35-46) | PU + SO + PA (PUT /users usa lock consultivo e 23505) | sim |
| IdentityTokenPruneTests | Identity/IdentityTokenPruneTests.cs | IClassFixture<PruneFixture : ApiFactoryFixture> | A | `Prune_RemovesWhatIsDeadAndOld…`: todo DELETE de `openiddict_tokens` com `"ExpirationDate" < now()` no SQL capturado (:132-145) | mantém | não |
| FederatedClientWithoutProviderTests | Identity/FederatedClientWithoutProviderTests.cs | IClassFixture<WithoutProviderCountingFixture> | D | `TheHostWithoutProvider_ExposesTheSameEndpoints`: lista de endpoints (:29-41); `…MakesNoNetworkRequest` (:15-26) só passa o gate com o anel carregado | host sem contêiner (molde `IdentityIssuerStartupValidationTests`) | caso :29 não; caso :15 sim (PA, gate) |
| IdentityIssuerDiscoveryTests | Identity/IdentityIssuerDiscoveryTests.cs | IClassFixture<ApiFactoryFixture> | B | `TokenEndpoint_IsReachableWithoutToken…`: invalid_client vem da busca no store de aplicações (:89-98); JWKS vem do anel (:67-86); discovery (:17-46) é D | SO + PA | sim |
| IdentityIssuerMigrationTests [vazio] | Identity/IdentityIssuerMigrationTests.cs | collection Migration Postgres | A | `information_schema`/`pg_indexes` (:47-95) | mantém | não |
| UserDeactivationFlowTests | Identity/UserDeactivationFlowTests.cs | IClassFixture<LocalUsersFixture> | B | `DeactivatedBetweenAuthorizeAndRedeem_GetsNoTokens` (:78-91) | PU + SO + PA; arranjo `ReactivateAsync` é SQL cru (:42-43) → método no fake | sim |
| RefreshRotationTests | Identity/RefreshRotationTests.cs | IClassFixture<LocalUsersFixture> | B | `Refresh_IssuesANewPair…`: status `redeemed` no token store (:34-50); `ReuseAfterTheLeeway…` (:53-67) | SO + PU + PA | sim |
| IssuerTokenAcceptanceTests | Identity/IssuerTokenAcceptanceTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `ClientOutsideTheTable_Is403` (:112-117) | SO + PU + PA | sim |
| EndSessionTests | Identity/EndSessionTests.cs | IClassFixture<LocalUsersFixture> | B | `ValidHint_RevokesTheSession…`: autorização `revoked` (:43-61) | SO + PU + PA | sim |
| IdentityWarmupTests | Identity/IdentityWarmupTests.cs | IClassFixture<FailingBootstrapFixture : UserBootstrapFixture> | B | `TheBootstrapFailsOnce_TheRingLoadsAnyway…` (:95-111) | `IUserBootstrapper`/`IIdentityClientCatalog` já são portas; falta PA e o fake de usuários/aplicações | sim (PA, SO) |
| IdentityClientCatalogSyncTests | Identity/IdentityClientCatalogSyncTests.cs | IClassFixture<UserBootstrapFixture> | B | `ATamperedServiceClient_GoesBackToTheDescriptor…` (:120-141) | SO; o catálogo trava `pg_advisory_xact_lock` (IdentityClientCatalog.cs:59) → lock na porta | sim |
| TestIssuerTokensTests | Identity/TestIssuerTokensTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `PanelToken_HasTheShapeOfARealPanelToken` (:25-44) | SO + PU + PA | sim |
| IdentityKeyRingConcurrencyTests [vazio] [conc] | Identity/IdentityKeyRingConcurrencyTests.cs | collection Migration Postgres | A | 4 anéis concorrentes → uma chave de cada uso (:21-38) | mantém | não |
| UserLoginFlowTests | Identity/UserLoginFlowTests.cs | IClassFixture<LocalUsersFixture> | B | `FullFlow_IssuesTokensForTheThreeApps` (:43-82) | SO + PU + PT + PA | sim |
| AuthorizeBeforeCatalogTests | Identity/UserLoginFlowTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `Authorize_Is400InvalidRequest…`: cliente ausente no store (:214-228) | SO + PA (catálogo já é porta) | sim |
| IdentityIssuerTokenTests | Identity/IdentityIssuerTokenTests.cs | IClassFixture<ApiFactoryFixture> | B | `ClientCredentials_IssuesAJwt…` (:27-54) | SO + PA | sim |
| IdentityKeyRetentionRefreshTests | Identity/IdentityKeyRetentionRefreshTests.cs | IClassFixture<LocalUsersFixture> | B | `ARefreshSignedByThePreviousKey_Renews…` (:32-62) | PA + SO + PU | sim |
| IdentityTokenPruneQueryPlanTests | Identity/IdentityTokenPruneQueryPlanTests.cs | banco do template no servidor compartilhado, criado no próprio caso | A | forma do plano das 4 consultas, com 50 mil tokens: índices esperados e só os dois `Seq Scan` nomeados (F4b, #384) | mantém; **F2: contêiner próprio**; **F4b: servidor compartilhado** (sem asserção de tempo) | não |
| IdentityTokenStorageTests | Identity/IdentityTokenStorageTests.cs | IClassFixture<ApiFactoryFixture> | B | `ClientCredentials_WritesNoTokenAndNoAuthorization…` (:33-61) | SO (contar chamadas ao store) + PA | sim |
| IdentityUserTokenStorageTests | Identity/IdentityTokenStorageTests.cs | IClassFixture<LocalUsersFixture> | B | `UserFlow_WritesOnlyTheCodeAndTheRefresh…` (:87-115) | SO + PU + PA | sim |
| ServiceClientRouteTests | Identity/ServiceClientRouteTests.cs | IClassFixture<ApiFactoryFixture> | B | `TheInboxClient_ReadsAnAgent_AndIsForbidden…` (:38-46) | SO + PA + agente (fora do escopo) | sim |
| PanelRoleDeadlinesTests | Identity/PanelRoleDeadlinesTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `UntilTheRenewal_ADemotedOperator_StillWrites…` (:26-37) | PU + SO + PA | sim |
| UserGrantRoleClaimTests | Identity/UserGrantRoleClaimTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `ARefreshPrincipalWithoutRole_GetsTheRecordedRole…`: handler com `AppDbContext` (:79-108) | PU (o handler recebe `AppDbContext`) + SO + PA | sim |
| ServiceAccessTokenIssuerTests | Identity/ServiceAccessTokenIssuerTests.cs | IClassFixture<ApiFactoryFixture> | B | `TheTokenGeneratedInProcess_HasTheSameShape…` (:29-65) | SO + PA | sim |
| IdentityTokenLifetimesTests | Identity/IdentityTokenLifetimesTests.cs | IClassFixture<ApiFactoryFixture> | D | as 4 durações = constantes (:26-47); banco só para carregar o anel | compor `OpenIddictServerOptions` sem host, molde `TokenEntryStorageHandlerTests.ComposedHandlers` (:92-116) **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** sem host, por `Support/IssuerServerOptionsComposition` (compartilhado com a `TokenEntryStorageHandlerTests`); guarda g1 | não |
| LogPrivacyTests (`LogPrivacyFlows<LogPrivacyFixture>`) | Identity/LogPrivacyTests.cs | IClassFixture<LogPrivacyFixture : FederatedLoginFixture> | B | `AssertNoLeak` sobre categorias `Buteco.Api*`/`OpenIddict*` nos 5 fluxos (:47-95, :236-246) | PU + PT + SO + PA | sim; ver Observações |
| CallerConfirmationTests | Identity/Federated/CallerConfirmationTests.cs | IClassFixture<LocalUsersFixture> | B | `WhoHasAPassword_DoesNotConfirmWithTheCode`: 401 + 1 falha contada + convite não criado (:23-36) | PU + PT + PA | sim |
| UserFederatedIdentityStorageTests | Identity/Federated/UserFederatedIdentityStorageTests.cs | IClassFixture<LocalUsersFixture> | A | `OneProviderAccount_LinksOneUserOnly` / `OneUser_LinksOneAccountPerIssuer`: `DbUpdateException` do índice único (:19-29, :33-41) | mantém | não |
| FederatedConnectTests | Identity/Federated/FederatedConnectTests.cs | IClassFixture<FederatedLoginFixture> | A | `TheCheck_LocksTheUserRow_BeforeTheDelete`: `SELECT … FOR UPDATE` antes do DELETE no SQL capturado (:158-171); resto B | mantém (ou separar o caso) | não |
| FederatedEndToEndTests | Identity/Federated/FederatedEndToEndTests.cs | IClassFixture<FederatedLoginFixture> | B | `ConnectByTheRoute_ThenEnterByTheProvider…` (:18-58) | PU + SO + PA | sim |
| FederatedInvitationAcceptTests | Identity/Federated/FederatedInvitationAcceptTests.cs | IClassFixture<FederatedInvitationFixture> | B | `Accepting_OpensThePendingSession…` (:27-51); "em-uso" vem da pré-conferência (FederatedInvitationEndpoints.cs:129) | PU (consumo é `ExecuteUpdate` em transação) + SO + PA | sim |
| FederatedInvitationHostedDomainTests | Identity/Federated/FederatedInvitationAcceptTests.cs | IClassFixture<HostedDomainFederatedLoginFixture> | B | `AnotherDomain_IsRefused…` (:387-399) | PU + SO + PA | sim |
| FederatedInvitationConcurrencyTests [conc] | Identity/Federated/FederatedInvitationConcurrencyTests.cs | IClassFixture<FederatedInvitationFixture> | A | `TheLinkThatFails_UndoesTheConsumption`: 23505 no vínculo + rollback devolve o convite (:105-121); `PasswordAndProvider_AtTheSameTime…` (:53-80) | mantém | não |
| FederatedInvitationEndToEndTests | Identity/Federated/FederatedInvitationEndToEndTests.cs | IClassFixture<FederatedLoginFixture> | B | `InviteByTheRoute_AcceptByTheProvider…` (:15-43) | PU + SO + PA | sim |
| FederatedInvitationStartTests | Identity/Federated/FederatedInvitationStartTests.cs | IClassFixture<FederatedLoginFixture> | B | `Start_WithAnInvalidInvitation_IsTheSingleInvalidLinkAnswer…` (:54-88) | PU + SO (state token) + PA | sim |
| FederatedLoginTests | Identity/Federated/FederatedLoginTests.cs | IClassFixture<FederatedLoginFixture> | A | `ThePrune_RemovesADeadStateToken`: `ExecuteUpdate` nas datas + ciclo do pruner (lock consultivo, DELETE com `now()`) (:493-513); resto B | mantém (ou separar o caso) | não |
| FederatedLoginHostedDomainTests | Identity/Federated/FederatedLoginTests.cs | IClassFixture<HostedDomainFederatedLoginFixture> | B | `AnotherDomain_IsRefused_EvenWhenLinked` (:561-572) | PU + SO + PA | sim |
| FederatedProviderRoutesTests | Identity/Federated/FederatedProviderRoutesTests.cs | IClassFixture<HostedDomainFederatedLoginFixture> | B | `TheAdmin_ReadsTheProviders_WithoutTheSecret`: `vinculos >= 1` contado no banco (:18-39) | PU (contagem de vínculos) + PA | sim |
| FederatedProviderUnreachableTests | Identity/Federated/FederatedProviderUnreachableTests.cs | IClassFixture<UnreachableGoogleFixture> | B | `TheInvitationStart_WithTheProviderDown…`: convite inalterado (:44-61); `TheStart…` (:19-28) é D | PU + PA | sim |
| FederatedProviderHangingTests | Identity/Federated/FederatedProviderUnreachableTests.cs | IClassFixture<HangingGoogleFixture> | D | `TheStart_WithTheProviderSilent_GivesUpAtTheExplicitTimeout`: 503 em ~10 s, antes de gravar o state (:65-73) | host sem contêiner com anel dublado | sim (PA, gate) |
| FederatedDiscoveryCacheTests | Identity/Federated/FederatedProviderUnreachableTests.cs | IClassFixture<DiscoveryCountFixture> | B | `TwoStartsInARow_FetchTheDiscoveryOnce` (:84-93); cada início grava state token no store | SO + PA | sim |
| FederatedUnreadableStateTests | Identity/Federated/FederatedUnreadableStateTests.cs | IClassFixture<RestartedWithoutProviderFixture> (+ 2º host no mesmo banco) | B | `TheReturn_WithAReusedConnectState…` (:56-71) | SO + PU + PA **compartilhados entre os dois hosts** | sim |
| FederatedExpiredStateTests | Identity/Federated/FederatedUnreadableStateTests.cs | IClassFixture<FederatedLoginFixture> | B | `TheReturn_WithAnExpiredConnectState…` (:77-90) | SO + PU + PA | sim |
| FederatedRenamedProviderLoginTests | Identity/Federated/FederatedRemovedProviderTests.cs | IClassFixture<RenamedProviderLoginFixture> | B | `TheLogin_WithTheKeyRenamedInTheMiddle…` (:43-60) | PU + SO + PA | sim |
| FederatedRenamedProviderConnectTests | Identity/Federated/FederatedRemovedProviderTests.cs | IClassFixture<RenamedProviderConnectFixture> | B | `TheConnect_WithTheKeyRenamedInTheMiddle…`: sem vínculo (:65-85) | PU + SO + PA | sim |
| FederatedRenamedProviderInvitationTests | Identity/Federated/FederatedRemovedProviderTests.cs | IClassFixture<RenamedProviderInvitationFixture> | B | `TheAccept_WithTheKeyRenamedInTheMiddle…`: convite segue pendente (:90-115) | PU + SO + PA | sim |
| FederatedNoProviderTests | Identity/Federated/FederatedRemovedProviderTests.cs | IClassFixture<NoProviderFixture : LocalUsersFixture> | D | `TheReturn_WithNoProviderConfigured…`: state malformado → `/entrar?recusa=falha` (:123-130) | host sem contêiner com anel dublado (confirmar se o cliente OIDC consulta o store antes de recusar o state malformado) | sim (PA, gate) |
| FederatedNoProviderAfterRestartTests | Identity/Federated/FederatedRemovedProviderTests.cs | IClassFixture<RestartedWithoutProviderFixture> (+ 2º host no mesmo banco) | B | `TheConnect_WithNoProviderConfigured…`: state `valid`→`redeemed` lido pelo host reiniciado (:142-161) | SO + PU + PA compartilhados entre hosts | sim |
| SessionCsrfTests | Users/SessionCsrfTests.cs | IClassFixture<LocalUsersFixture> | B | `OtherOrigin_Is403_WithoutCookie_AndTheCountDoesNotChange` (:34) | PT + PU + PA | sim |
| UserRoleResponsesTests | Users/UserRoleResponsesTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `TheList_AndTheDetail_CarryEachUsersRole` (:19) | PU + SO + PA | sim |
| UserRoleMigrationTests [vazio] | Users/UserRoleMigrationTests.cs | collection Migration Postgres | A | CHECK `CK_users_role` → `CheckViolation` (:119-124); migração com `EmittedSqlCapture` (:83-88) | mantém | não |
| UserDeactivationTests | Users/UserDeactivationTests.cs | IClassFixture<LocalUsersFixture> | B | `Deactivated_RightPassword_NeitherCountsNorZeroes` (:61) | PU + PT + PA | sim |
| UserStatusConversionTests | Users/UserStatusConversionTests.cs | IClassFixture<Fixture : LocalUsersFixture> | D | `UnknownText_FailsTheRead_CitingTheValue` (:41-48); o SQL cru (:28) só põe o texto na coluna | teste unitário do `ValueConverter` de `User.Status` tirado do modelo do `AppDbContext` (sem conexão) **Feito na F4a1 (#385, `api-logica-pura-fora-do-conteiner`, 17/12/2026):** conversor do modelo, sem conexão; o SQL → entidade segue na `InvitationLifecycleTests`; perda declarada: o texto desconhecido lido pelo banco; guarda g2 | não |
| UserBootstrapTests | Users/UserBootstrapTests.cs | IClassFixture<UserBootstrapFixture> | B | `EmptyDatabase_TheWarmupCreatesTheUser…` (:37); `TheFirstLogin_Rehashes…` (:67) | PU (bootstrapper usa lock consultivo, UserBootstrapper.cs:65) + PA | sim |
| UserBootstrapWithoutEmailTests [conc] | Users/UserBootstrapTests.cs | IClassFixture<UserBootstrapWithoutEmailFixture> | A | `WithoutTheEmail_OnlyWarns_ThenTwoConcurrentBootstrapsCreateOneUser`: 2 bootstraps concorrentes → Created+Ignored, 1 usuário (:117-153) | mantém | não |
| LoginThrottlePruneTests | Users/LoginThrottlePruneTests.cs | IClassFixture<Fixture : ApiFactoryFixture> | A | `Prune_RemovesOnlyStoppedCounts`: o predicado roda no DELETE do pruner, sob lock consultivo (:42-62) | mantém (A fraco: a regra poderia ir para unidade, mas o teste cobre o SQL) | não |
| LoginRateLimitTests | Users/LoginRateLimitTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `BurstAboveTheLimit_Gets429…`: contagens gravadas = pedidos não limitados (:22-41); `OtherRoutes…` é D | PT (contar `RecordFailure`) + PU + PA | sim |
| SessionLoginTests | Users/SessionLoginTests.cs | IClassFixture<LocalUsersFixture> | B | `UnknownHashFormat_AnswersAsWrongPassword` (:75-89; arranjo SQL cru :82) | PU + PT + PA | sim |
| LoginThrottleTests | Users/LoginThrottleTests.cs | IClassFixture<LocalUsersFixture> | B | `FiveFailures_TheSixthIs423…` (:35-46) | PT + PU + PA | sim |
| AdminRoutesRecordedRoleTests | Users/AdminRoutesRecordedRoleTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `ADemotedAdmin_IsRefusedOnTheNextRequest…` (:38) | PU + SO + PA | sim |
| TwoFactorRequiredRenewalTests | Users/TwoFactor/TwoFactorRequiredRenewalTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `Renewal_WithoutTwoFactor_IsInvalidGrant…` (:27) | PU + SO + PA | sim |
| TwoFactorRequiredLoginTests | Users/TwoFactor/TwoFactorRequiredLoginTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `WithoutTheVerification_TheLoginEnrolls…` (:87); arranjo SQL cru do stamp (:197) | PU + PT + SO + PA | sim |
| TwoFactorCallerTests | Users/TwoFactor/TwoFactorCallerTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `OperatorWithoutUser_OnTheReset_Is403_AndChangesNothing` (:38) | PU + PA | sim |
| TwoFactorEmergencyResetTests | Users/TwoFactor/TwoFactorEmergencyResetTests.cs | IClassFixture<Fixture : LocalUsersFixture> + processo à parte (`EmergencyCommandRunner` com a connection string) | A | `TheCommand_DoesNotApplyMigrations`: apaga a última linha de `__EFMigrationsHistory`, o comando não migra (:151-173) | mantém | não |
| TwoFactorThrottleTests | Users/TwoFactor/TwoFactorThrottleTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `RightPasswordAndWrongCode_Alternating_StillLocks` (:38) | PT + PU + PA | sim |
| TwoFactorLoginTests | Users/TwoFactor/TwoFactorLoginTests.cs | IClassFixture<Fixture : LocalUsersFixture> | A | `SimultaneousSubmissionsOfTheSameCode_OnlyOneIsAccepted`: um 204 e um 401 (UPDATE condicional de `TwoFactorLastStep`, TwoFactorVerifier.cs:82) (:155-170) | mantém (ou separar o caso) | não |
| TwoFactorKeyChangeTests | Users/TwoFactor/TwoFactorKeyChangeTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `TheAppCode_Is500_LogsTheEvent_AndCountsNothing` (:55) | PU + PT + PA | sim |
| TwoFactorEnrollmentTests | Users/TwoFactor/TwoFactorEnrollmentTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `TheSecret_NeverComesBackInARead` (:35) | PU + SO + PA | sim |
| TwoFactorAdminResetTests | Users/TwoFactor/TwoFactorAdminResetTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `ResetAnotherUser_TurnsItOff_AndTheirRenewalIsRefused` (:38) | PU + SO + PA | sim |
| TwoFactorResetParityTests | Users/TwoFactor/TwoFactorResetParityTests.cs | IClassFixture<Fixture : LocalUsersFixture> + processo à parte | A | `TheRouteAndTheCommand_EndInTheSameState` (:45-60): o comando roda em outro processo contra o mesmo banco | mantém (não é semântica do PG: dublê em memória não cruza o processo) | não |
| TwoFactorEnrollmentLogoutTests | Users/TwoFactor/TwoFactorEnrollmentLogoutTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `LogoutDuringTheEnrollment_EndsTheCookieOnTheServer` (:42) | PU + SO + PA | sim |
| UserDetailTests | Users/Management/UserDetailTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `CountsTheLiveSessions_AndTheLastActivity` (:24) | PU + SO + PA | sim |
| UserActivationTests | Users/Management/UserActivationTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `Reactivate_LoginComesBack_TheOldSessionsDoNot` (:23) | PU + SO + PA | sim |
| UserEditTests [conc] | Users/Management/UserEditTests.cs | IClassFixture<Fixture : LocalUsersFixture> + host derivado `WithWebHostBuilder` (interceptor) | A | `AWriteBetweenTheCheckAndTheUpdate_Is409_NotA500`: interceptor grava o rival, 23505 → 409 (:131-150); `TwoConcurrentEdits…` (:106-130) | mantém | não |
| UserListTests | Users/Management/UserListTests.cs | IClassFixture<Fixture : LocalUsersFixture> | A | `SameName_TieBreaksById…`: `ORDER BY` termina em `u.id` no SQL capturado (:51-67) | mantém | não |
| UserListInvitationTests | Users/Management/UserListInvitationTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `AnExpiredInvitation_StaysListed_AsExpired` (:70) | PU + PA | sim |
| UserRoleChangeTests [conc] | Users/Management/UserRoleChangeTests.cs | IClassFixture<Fixture : LocalUsersFixture> | A | `AWriteWaitingOnTheLock_RereadsTheCallerAsAdmin`: lock preso por conexão Npgsql, espera vista em `pg_locks` (:197-230); `AChange_TakesTheLock…` (:123-140) | mantém | não |
| UserDeactivationRoutesTests [conc] | Users/Management/UserDeactivationRoutesTests.cs | IClassFixture<Fixture : LocalUsersFixture> | A | `ADeactivation_TakesTheLock_ThenRereadsTheCaller_ThenWrites` (:111-126); `TwoUsersDeactivatingEachOther…` (:86-100) | mantém | não |
| UserSessionsAdminTests | Users/Management/UserSessionsAdminTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `EndSomeoneElsesSessions` (:21) | SO + PU + PA | sim |
| UserRoutesCallerTests | Users/Management/UserRoutesCallerTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `OperatorWithoutUser_Is403_OnEveryRoute_AndNothingChanges` (:25) | PU + PA | sim |
| AccessLinkPublicRoutesTests | Users/AccessLinks/AccessLinkPublicRoutesTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `EveryInvalidLink_GetsTheSameStatusAndBody` (:46; arranjo SQL cru :67) | PU + PA | sim |
| PasswordResetLinkCommandTests | Users/AccessLinks/PasswordResetLinkCommandTests.cs | IClassFixture<Fixture : LocalUsersFixture> + processo à parte | A | `TheCommand_DoesNotApplyMigrations` (:251-273) | mantém | não |
| AccessLinkCallerTests | Users/AccessLinks/AccessLinkCallerTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `OperatorWithoutUser_Is403_OnTheFourRoutes…` (:27) | PU + PA | sim |
| InvitationLifecycleTests | Users/AccessLinks/InvitationLifecycleTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `Activate_OnTheInvited_Is409_AndItStaysInvited` (:35) | PU + PA | sim |
| InvitationRoleTests | Users/AccessLinks/InvitationRoleTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `AnInvitationWithoutAValidRole_Is400…` (:25) | PU + PT + PA | sim |
| InvitationCreateTests [conc] | Users/AccessLinks/InvitationCreateTests.cs | IClassFixture<Fixture : LocalUsersFixture> + host derivado (interceptor) | A | `AnInsertBetweenTheCheckAndTheWrite_Is409_NotA500`: 23505 do índice único de e-mail (:168-190) | mantém | não |
| AccessLinkRateLimitTests | Users/AccessLinks/AccessLinkRateLimitTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `ABurstOfAccepts_GetsSome429…`: os não limitados respondem 404 da busca por hash (:25-41) | PU (busca por hash: stub "nenhum") + PA | sim |
| AccessLinkCallerPasswordTests | Users/AccessLinks/AccessLinkCallerPasswordTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `TheFailure_CountsOnTheCallersEmail_NotTheTargets` (:66) | PU + PT + PA | sim |
| AccessLinkLogTests | Users/AccessLinks/AccessLinkLogTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `AWholeCycle_LeavesTheTokenInNoLogLine` (:57) | PU + PA | sim |
| PasswordResetLinkParityTests | Users/AccessLinks/PasswordResetLinkParityTests.cs | IClassFixture<Fixture : LocalUsersFixture> + processo à parte | A | `TheRouteAndTheCommand_EndInTheSameState` (:55-76) | mantém (processo à parte) | não |
| PasswordResetTests | Users/AccessLinks/PasswordResetTests.cs | IClassFixture<Fixture : LocalUsersFixture> | A | `TwoConcurrentCompletions_OneWins…`: 20 rodadas + WHERE do UPDATE condicional no SQL capturado (:209-243) | mantém (ou separar o caso) | não |
| InvitationAcceptTests | Users/AccessLinks/InvitationAcceptTests.cs | IClassFixture<Fixture : LocalUsersFixture> | A | `TwoConcurrentAccepts_OneWins…`: idem, UPDATE condicional (:131-165) | mantém (ou separar o caso) | não |
| AccountProfileTests | Users/Account/AccountProfileTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `ReadsTheCallersOwnData` (:12) | PU + SO + PA | sim |
| AccountSessionsTests | Users/Account/AccountSessionsTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `ASessionPastItsRefresh_IsNotASession_BeforeThePrune` (:98) | SO (consulta de sessões vivas) + PU + PA | sim |
| AccountPasswordTests | Users/Account/AccountPasswordTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `FiveWrongCurrentPasswords_LockTheEmail…` (:47) | PU + PT + SO + PA | sim |
| InvitedLoginTests | Users/Login/InvitedLoginTests.cs | IClassFixture<Fixture : LocalUsersFixture> | B | `TheInvited_GetsTheSameAnswerAsAnUnknownEmail…` (:50) | PU + PT + PA | sim |

### Unitárias sem contêiner

- IdentityIssuerEndpointsPassthroughTests — U (sem contêiner; `WebApplication` mínimo, `Host=localhost` nunca usado)
- IdentityIssuerStartupValidationTests — U (sem contêiner; `WebApplicationFactory` sem banco)
- IssuerClientSubjectsStartupValidationTests — U (sem contêiner)
- FederatedProvidersStartupValidationTests — U (sem contêiner; `WebApplicationFactory` sem banco)
- TokenEntryStorageHandlerTests — U (sem contêiner; compõe opções do OpenIddict)
- IdentityKeyRingSigningOrderTests — U (sem contêiner)
- OpenIddictFutureSigningCertificateTests — U (sem contêiner)
- IdentityKeyFactoryTests — U (sem contêiner)
- IdentityKeyMaterialCipherTests — U (sem contêiner)
- IdentityKeyRotationPolicyTests — U (sem contêiner)
- IdentityTokenPruneServiceTests — U (sem contêiner)
- IdentityTokenPrunePolicyTests — U (sem contêiner)
- IdentityClientCatalogTests — U (sem contêiner)
- IssuerPrincipalRoleTests — U (sem contêiner)
- IssuerPrincipalMappingTests — U (sem contêiner)
- ServiceClientSecretTests — U (sem contêiner)
- FakeGoogleTests — U (sem contêiner)
- EmailNormalizationTests — U (sem contêiner)
- BootstrapLegacyHashTests — U (sem contêiner)
- PasswordHasherTests — U (sem contêiner)
- LoginThrottlePolicyTests — U (sem contêiner)
- PasswordPolicyTests — U (sem contêiner)
- Base32Tests — U (sem contêiner)
- OtpAuthUriTests — U (sem contêiner)
- RecoveryCodeTests — U (sem contêiner)
- TotpTests — U (sem contêiner)
- TotpWindowTests — U (sem contêiner)
- TwoFactorSecretCipherTests — U (sem contêiner)
- AccessLinkTokenTests — U (sem contêiner)
- UserAccessLinkTests — U (sem contêiner)
- AccessLinkUrlsTests — U (sem contêiner)

(`TwoFactorAccountScenario.cs` é apoio, sem testes.)

### Observações

1. **Todo host paga banco antes de qualquer asserção.** O gate responde 503 a toda rota até o anel carregar (ApiFactoryFixture.cs:139-147), e o anel carrega de `identity_keys` sob `pg_advisory_xact_lock` (IdentityKeyRing.cs:129). O aquecimento também sincroniza o catálogo de clientes sob lock consultivo (IdentityClientCatalog.cs:59). Por isso todo B e todo D "com host" exige pelo menos PA. Só sobem sem banco os hosts que afirmam falha de boot (molde `IdentityIssuerStartupValidationTests`).
2. **EF Core InMemory não serve em nenhum B daqui.** Todo login completo (`SignedInUser.CreateAsync`) passa por `ExecuteUpdate` condicional da 2ª etapa (TwoFactorVerifier.cs:82/91) e por `ExecuteDelete` do throttle (LoginThrottleStore.ResetAsync). A falha de login usa `INSERT … ON CONFLICT` + `FromSql … FOR UPDATE`. Desativar e trocar papel usam `pg_advisory_xact_lock` (UserAdministration.cs:43). O conectar usa `SELECT … FOR UPDATE` (FederatedAccountEndpoints.cs:160). O InMemory não executa nada disso e também não impõe os índices únicos de `users.normalized_email`, `access_link_hash` e do par federado, que são itens A (UserFederatedIdentityStorageTests, InvitationCreateTests, UserEditTests).
3. **O custo de B é estrutural.** Os 74 B pedem 3 a 4 portas novas (PA, SO com 4 stores do OpenIddict, PU largo, PT). O ganho também é de host: o contêiner sai, mas o host continua. Fica como fila "após portas"; nenhum B migra sem mudar produção.
4. **Classes com cara de B e um caso A** (separar o caso, num contêiner compartilhado, libera o resto para B quando as portas existirem):
   - IdentityOverviewEndpointTests (:184)
   - FederatedConnectTests (:158)
   - FederatedLoginTests (:493)
   - TwoFactorLoginTests (:155)
   - TwoFactorEmergencyResetTests e PasswordResetLinkCommandTests (só `TheCommand_DoesNotApplyMigrations`; os outros casos são A só por causa do processo à parte)
   - InvitationAcceptTests (:131)
   - PasswordResetTests (:209)
   - InvitationCreateTests (:146, :168)
   - UserEditTests (:106, :131)
   - UserListTests (:51)
   - UserDeactivationRoutesTests (:86, :111)
   - UserRoleChangeTests (:90, :107, :123, :173, :197)
   - O par UserBootstrapTests (B) / UserBootstrapWithoutEmailTests (A) já está separado por classe.
5. **A por processo à parte, não por semântica do PG:** TwoFactorResetParityTests e PasswordResetLinkParityTests. TwoFactorEmergencyResetTests e PasswordResetLinkCommandTests também rodam o binário com a connection string. Um dublê em memória não atravessa o processo.
6. **D que só sai do contêiner com PA:** FederatedClientWithoutProviderTests (caso :15), FederatedProviderHangingTests e FederatedNoProviderTests, porque passam pelo gate. Saem sem mudar produção: IdentityTokenLifetimesTests (compor opções como TokenEntryStorageHandlerTests) e UserStatusConversionTests (conversor pelo modelo).
7. **LogPrivacyTests perde cobertura com dublê.** A captura inclui as categorias `OpenIddict*` (IdentityIssuerLogCapture.cs:18), e com isso as linhas dos stores EF Core do OpenIddict. Trocar os stores (SO) tira do guarda o que esses stores logam. O guarda da #277 nasceu justamente de uma linha da biblioteca. Recomendo manter com contêiner mesmo depois de SO.
8. **Dois hosts no mesmo banco:** FederatedUnreadableStateTests, FederatedNoProviderAfterRestartTests e IdentityKeyPersistenceTests. O dublê tem de ser singleton fora do host, senão "reinício" vira banco novo e o caso passa por motivo errado.
9. **Guardas "verificados contra o defeito"** (comentário na classe). Migrar exige reprovar de novo com o defeito reintroduzido, porque o dublê pode mascarar o defeito:
   - Identity: ServiceClientTokenTests, IdentityTokenPruneConcurrencyTests, UserFederatedIdentityStorageTests, FederatedInvitationAcceptTests, FederatedInvitationConcurrencyTests, FederatedInvitationStartTests, FederatedLoginTests.
   - Users: SessionCsrfTests, UserDeactivationTests, UserStatusConversionTests, UserBootstrapTests (e a WithoutEmail), LoginThrottleTests, TwoFactorRequiredRenewalTests, TwoFactorRequiredLoginTests, TwoFactorCallerTests, TwoFactorEmergencyResetTests, TwoFactorThrottleTests, TwoFactorLoginTests, TwoFactorKeyChangeTests, TwoFactorEnrollmentTests, TwoFactorAdminResetTests, TwoFactorResetParityTests, TwoFactorEnrollmentLogoutTests, UserDetailTests, UserActivationTests, UserEditTests, UserListTests, UserListInvitationTests, UserDeactivationRoutesTests, UserSessionsAdminTests, UserRoutesCallerTests, AccessLinkPublicRoutesTests, PasswordResetLinkCommandTests, AccessLinkCallerTests, InvitationLifecycleTests, InvitationCreateTests, AccessLinkRateLimitTests, AccessLinkCallerPasswordTests, AccessLinkLogTests, PasswordResetLinkParityTests, PasswordResetTests, InvitationAcceptTests, AccountSessionsTests, AccountPasswordTests, InvitedLoginTests.
   - FederatedDiscoveryCacheTests e FederatedRemovedProviderTests citam guarda sem a frase exata.
10. **Já baratos:** as 6 classes da collection `Migration Postgres` dividem um contêiner. São IdentityTokenPruneConcurrency, ExtendIdentityKeyRetentionMigration, IdentityIssuerMigration, IdentityKeyRingConcurrency, IdentityTokenPruneQueryPlan (no servidor compartilhado desde a F4b, #384) e UserRoleMigration. O mais caro da área é IdentityKeyRingGateTests, com 3 contêineres em série.
11. **LoginThrottlePruneTests é A fraco.** A regra "parada > 24 h e fora de bloqueio" poderia virar unidade, mas o caso afirma o DELETE do pruner sob lock. Fica A.

### Contagem

- A: 27
- B: 74
- C: 0
- D: 5
- Total com contêiner: 106 classes.
- U (sem contêiner): 31.

---

## Inventário de contêineres: apps/workers/tests/Buteco.Workers.Tests

Lido em `main` @ 49d3d66. Nenhum arquivo do repo alterado; nada compilado nem executado.
Caminhos relativos a `apps/workers/tests/Buteco.Workers.Tests/`.

Base: `Support/WorkerInfrastructureFixture.cs:11-34` sobe **pgvector/pgvector:pg18 + rabbitmq:4.3-management** em `Task.WhenAll` e roda `MigrateAsync` (fixture **por classe**, via `IClassFixture`). `Support/WorkerHostCollection.cs:51-54` só serializa: não compartilha contêiner.

Fatos de produção que pesam em toda a tabela:
- **Não existe porta de dados** em `apps/workers`: nenhum `I*Store`/`I*Repository` próprio. As interfaces existentes são `ITaskJobPublisher`, `IKnowledgeIndexingJobPublisher`, `IChatClientResolver`, `IEmbeddingGeneratorResolver`, `IKnowledgeChunker`, `IMcpCredentialCipher` e os três `I*ToolSetResolver`. Os resolvedores MCP e Knowledge recebem `AppDbContext` na assinatura (`Mcp/IMcpToolSetResolver.cs:20`, `Knowledge/Execution/IKnowledgeToolSetResolver.cs:41`). `ITaskStore` existe (SDK A2A), mas `AgentExecutionService` faz `new PostgresTaskStore(...)` (`src/.../Agents/AgentExecutionService.cs:108`): não é injetável.
- **Toda execução de task passa por `pg_advisory_lock`** com SQL cru (`src/.../Agents/ConversationContextLock.cs:113-114`, 135-136). Por isso o EF Core InMemory **não serve** para nenhuma classe que rode `AgentExecutionService`: `ExecuteSqlInterpolated` não existe no InMemory. Dublê de Postgres nessas classes exige porta para o lock, além do `ITaskStore` injetável.
- `KnowledgeFragment` só é mapeado com Npgsql. Sob InMemory ele vira `Ignore` (`src/.../Infrastructure/AppDbContext.cs`, bloco `if (Database.IsNpgsql())`). `KnowledgeIndexingService` usa `ExecuteUpdateAsync`, `ExecuteDeleteAsync` e `BeginTransactionAsync` (linhas 292, 318, 322, 341, 370), que o InMemory também não suporta. Conclusão: o InMemory não serve para nada que toque índice, fragmento ou indexação.
- `a2a_tasks.payload` é `jsonb` (`AppDbContext.cs`, `HasColumnType("jsonb")`). Um fake que guarde a string literal não reproduz a normalização do jsonb (reordenação de chaves).
- `AgentExecutionService.ExecuteAsync(TaskJobMessage, CancellationToken)` é público (`AgentExecutionService.cs:93`). Quando o RabbitMQ é só o gatilho de entrada, dá para chamá-lo direto, **sem mudar produção**.
- `Microsoft.EntityFrameworkCore.InMemory` está em `Directory.Packages.props:35`, mas **não** está referenciado no csproj de teste do workers.

### Tabela (classes que pagam contêiner)

| Classe | Arquivo | Coleção (WorkerHostCollection?) | Usa RabbitMQ? | Cat. | Asserção que decide (teste, file:line) | Dublê proposto ou destino | Exige produção? |
|---|---|---|---|---|---|---|---|
| TaskJobConsumerTests [conc] (partial, 2 arquivos) | TaskJobConsumerTests.cs + Messaging/TaskJobConsumerConcurrencyTests.cs | sim | sim | A | `StopAsync_WithProviderCallInFlight_LeavesTaskWorking_AndRequeuesTheJobOnce`: nack com requeue deixa 1 mensagem na fila (TaskJobConsumerTests.cs:728). `JobRequeuedByStop_..._ContextLockWasReleased`: conta `pg_locks` = 0 após o stop (:796). `TwoSlots_ThreeSlowTasks_...`: prefetch N=2 deixa a 3ª pronta na fila (TaskJobConsumerConcurrencyTests.cs:100). `MetricsTableMissing_...` usa `ALTER TABLE` cru (:520). `StopAsync_WithTwoExecutionsInFlight_...`: conta `pg_locks` = 0 após o stop, com o host numa conexão sem o reset de sessão (`No Reset On Close=true`), que esconderia o unlock ausente (F4c2, #387) | mantém o motor: RabbitMQ real próprio; o Postgres vai ao servidor compartilhado na F5, com a prova `[conc]` lá (design, D5) | — |
| AgentDelegationConcurrencyTests [conc] | AgentDelegationConcurrencyTests.cs | sim | sim | A | `SingleInstanceWithTwoSlots_ProcessesSourceAndTarget_DelegationSucceeds`: com prefetch=2 o Target é consumido a tempo (:227-230). `DelegationTimeout_WithTargetNeverConsumed_...`: com 1 slot, o Target fica `Submitted` (:342, :352). Afirma a semântica de slot/prefetch e de consumidores concorrentes na mesma fila | mantém o motor: RabbitMQ real próprio; o Postgres vai ao servidor compartilhado na F5, com a prova `[conc]` lá (design, D5) | — |
| ConversationContextLockFailureTests [conc] | ConversationContextLockFailureTests.cs | sim | sim | A | `UnlockFailingAfterCompletion_...`: `pg_terminate_backend` sobre `pg_locks`, terminated=1 (:391, :410). `AcquisitionTimingOut_*` segura advisory lock real (:80, :360). `RepeatedAcquisitionFailures_DoNotExhaustTheConnectionPool` (:286) | mantém o motor: RabbitMQ real próprio; o Postgres vai ao servidor compartilhado na F5, com a prova `[conc]` lá (design, D5) | — |
| KnowledgeIndexingTests | Knowledge/KnowledgeIndexingTests.cs | sim | não | A | `EachFragmentKeepsTheVectorOfItsOwnText_...`: lê de volta a coluna `vector` (:250-257). `MetricsTableMissing_DoesNotChangeTheIndexingOutcome`: `ALTER TABLE` cru (:831). O serviço usa ExecuteUpdate/transação | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: **F1: sai o RabbitMQ; Postgres real (reuso na F5).** Os ~20 testes de loteamento e métrica seriam B só com uma porta para o serviço de indexação | — |
| KnowledgeIndexingConcurrencyTests [conc] | Knowledge/KnowledgeIndexingConcurrencyTests.cs | sim | não | A | `DocumentUpdatedDuringIndexing_DiscardsTheStaleResultEntirely`: UPDATE concorrente de `ContentRevision` descarta o resultado (:112-115). `DocumentDeletedDuringIndexing_DiscardsByZeroRowsAffected` (:163-167): concorrência otimista por linhas afetadas | **Feito na F1 (#353): fixture só de Postgres; os dois defeitos de concorrência otimista reprovaram 3/3 com ela; sem RabbitMQ.** Antes: **F1: sai o RabbitMQ; Postgres real (reuso na F5).** Por ser `[conc]`, a prova contra o defeito (design, D5) vale já na F1, porque a fixture muda nela, e de novo na F5 | — |
| KnowledgeToolSetResolverTests | Knowledge/KnowledgeToolSetResolverTests.cs | não (só IClassFixture) | não | A | `Invoke_EmittedSql_OrdersByVectorDistanceAndLimits`: SQL emitido contém `<=>` + ORDER BY/LIMIT (:291-292). `Invoke_BaseWithManyFragments_ReturnsFiveNearestInAscendingDistance` (:180-181) | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: **F1: sai o RabbitMQ; Postgres real (reuso na F5).** Os 7 `ResolveAsync_*` (:41-160) não tocam vetor: seriam B, mas a assinatura recebe `AppDbContext` (exige porta) | — |
| KnowledgeToolExecutionEndToEndTests | Knowledge/KnowledgeToolExecutionEndToEndTests.cs | sim | sim (gatilho) | A | `RoundTrip_AgentWithLinkedBase_AnswersWithContentThatOnlyExistsInTheIndex`: trecho mais próximo por pgvector chega à resposta, com distância (:86, :90) | mantém Postgres. O RabbitMQ sai sem produção (chamar `AgentExecutionService.ExecuteAsync`) | não (para tirar o Rabbit) |
| KnowledgeSchemaMirrorTests | Knowledge/KnowledgeSchemaMirrorTests.cs | não | não | A | `ContentLengthBytes_IsAStoredGeneratedColumnOverOctetLength`: `is_generated = ALWAYS` (:81). `ForeignKeyFromDocumentToBase_UsesRestrictNotCascade` (:101), via information_schema | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: **F1: sai o RabbitMQ; Postgres real (reuso na F5).** Espelho de schema | — |
| EmbeddingMetricsSchemaMirrorTests | EmbeddingMetrics/EmbeddingMetricsSchemaMirrorTests.cs | não | não | A | `Columns_HaveTheExpectedTypeAndNullability` (:91) e `EmbeddingCalls_HasNoOutputTokenColumn` (:107), via information_schema | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: **F1: sai o RabbitMQ; Postgres real (reuso na F5).** `EfModel_*` (:119, :140) são D: só o modelo EF, sem banco | — |
| ExecutionMetricsSchemaMirrorTests | ExecutionMetrics/ExecutionMetricsSchemaMirrorTests.cs | não | não | A | `Columns_HaveTheExpectedTypeAndNullability`: tipo/nulidade via information_schema (:65) | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: **F1: sai o RabbitMQ; Postgres real (reuso na F5).** `EfModel_HasNoForeignKeyFromMetricsToAgents` (:86) é D | — |
| McpToolSetResolverTests | Mcp/McpToolSetResolverTests.cs | não | não | A (por 1 teste) | `ResolveAsync_UnknownAuthType_ExcludesOnlyThatServer_...`: linha gravada por SQL cru com `AuthType='FuturoTipo'` (que o modelo EF não grava) passa pelo conversor tolerante e só aquele servidor sai (:650, :657-658) | mantém por esse teste. Os outros 35 são B (assinatura com `AppDbContext`, exige porta). O conversor tolerante poderia virar D pelo `ValueConverter` do modelo. `RegisteredPrimaryHandler_*` (:789) já é D (void, sem banco). **F5 (#355): o Postgres vai ao servidor compartilhado, com banco do template, decidido em 13/12/2026; a marca `[MCP]` sai porque a frente fechou com a #349 (#378).** | sim (para os 35) |
| WorkerTests | WorkerTests.cs | não | sim | A | `Host_WithTaskJobConsumer_Starts_And_Stops_Without_Errors`: o consumidor conecta e declara a fila no broker real (:52-53) | mantém, ou remove por redundância (`TaskJobConsumerTests` sobe o mesmo host com consumidor real) | — |
| AgentDelegationExecutionTests | AgentDelegationExecutionTests.cs | sim | sim | C (+B no PG) | `RoundTrip_ToolCallDecidedByLlm_DelegatesToTarget_AndResultReachesSource`: o texto do Target chega ao Source (:101). `TimeoutExpires_...`: o Source completa com "tempo limite" (:466). O broker só transporta Source→Target, sem afirmar semântica | **Feito na F1 (#353): publisher em memória atrás do `ITaskJobPublisher` (despacha à segunda instância ou retém); o Source por `ExecuteAsync` direto; sem RabbitMQ.** Antes: publisher in-memory (`ITaskJobPublisher` já existe) que despacha para `AgentExecutionService.ExecuteAsync`, ou retém para simular o "Target nunca consumido". Padrão: `tests/ApiConnectorsRoundTrip.Tests/Support/InMemoryIndexingPublisher.cs`. O Postgres fica (polling de `a2a_tasks` + lock) | não para o Rabbit. Sim para tirar o PG (porta de lock + `ITaskStore` injetável + resolvedores) |
| AgentToolNamespaceTests | Agents/AgentToolNamespaceTests.cs | sim | sim (gatilho) | B | `ExecuteAsync_McpToolNameCollidesWithDelegationToolName_BothNamesSurviveDistinct`: nomes distintos no `ChatOptions.Tools` (:111-123). O banco só guarda o cadastro que os resolvedores reais leem | **Feito na F1 (#353): gatilho por `AgentExecutionService.ExecuteAsync` direto; delegação atrás do publisher em memória, que reprova o caso se receber job; sem RabbitMQ.** Antes: fake de porta nova de leitura de catálogo (agentes/vínculos MCP/delegação/bases). Rabbit sai chamando `ExecuteAsync` direto. InMemory não serve: lock advisory | sim (porta) |
| ChannelContextMessageTests | ChannelContextMessageTests.cs | **não** (sobe host completo) | sim (gatilho) | B | `BothFieldsPresent_InstructionsIncludeFullChannelContextBlock` (:44-45). `ProcessingTask_DoesNotPersistChannelContextBlockIntoAgentInstructions` relê `agents` (:160) | **Feito na F1 (#353): gatilho por `ExecuteAsync` direto; coleção inalterada (#358); sem RabbitMQ.** Antes: porta de task/agente + lock. Rabbit sai sem produção. Os casos de tipo errado e warning (:73, :92) virariam D se `ExtractChannelContext` (AgentExecutionService.cs:689, privado) fosse promovido | sim |
| ConversationHistoryTests | ConversationHistoryTests.cs | **não** (sobe host completo) | sim (gatilho) | B | `SecondMessageInSameContext_ProcessedByDifferentWorkerInstance_IncludesFirstTurnHistory`: o histórico vem do store compartilhado, não da memória da instância (:90-92) | **Feito na F1 (#353): gatilho por `ExecuteAsync` direto; coleção inalterada (#358); sem RabbitMQ.** Antes: `ITaskStore` em memória compartilhado entre hosts (porta já existe no SDK, mas exige injeção) + porta de lock. InMemory não serve (lock). Atenção: o round-trip passa pelo `jsonb` | sim |
| HistorySummarizationTests | HistorySummarizationTests.cs | sim | sim (gatilho) | B (atenção) | `CrossingThreshold_TriggersSummarization_AndMainCallReceivesSummaryPlusRecentTurns` (:119-121). `CompactionState_SurvivesRealSerializeDeserializeRoundTrip_AcrossSeparateWorkerInstances` (:341-343): o estado de compactação atravessa `payload jsonb` | **Feito na F1 (#353): gatilho por `ExecuteAsync` direto; sem RabbitMQ.** Antes: idem ConversationHistory. **Não verifiquei** se a sessão serializada depende da ordem de chaves que o jsonb reordena. Se depender, o teste de :288 fica A, com contêiner | sim |
| TemporalContextMessageInstantTests | TemporalContextMessageInstantTests.cs | **não** (sobe host completo) | sim (gatilho) | B | `MessageInstantPresent_PrecedenceResolvesAgainstMessageInstant_NotProcessingInstant`: o bloco no `ChatOptions.Instructions` (:45-47) | **Feito na F1 (#353): gatilho por `ExecuteAsync` direto; coleção inalterada (#358); sem RabbitMQ.** Antes: idem. A extração (`ExtractMessageInstant`, AgentExecutionService.cs:660, privado) viraria D se fosse promovida | sim |
| McpToolExecutionEndToEndTests | Mcp/McpToolExecutionEndToEndTests.cs | sim | sim (gatilho) | B | `RoundTrip_ToolCallDecidedByLlm_ReachesRealMcpServer_AndAffectsFinalTaskResult` (:75-76). `ToolCallFailsWithServerContent_...`: o payload persistido não contém o sentinel (:332) | porta de catálogo MCP + `ITaskStore` + lock. Rabbit sai sem produção. **F5 (#355): o Postgres vai ao servidor compartilhado, com banco do template, decidido em 13/12/2026; a marca `[MCP]` sai porque a frente fechou com a #349 (#378).** | sim |
| PushNotificationEndToEndTests | Notifications/PushNotificationEndToEndTests.cs | sim | sim (gatilho) | B | `RoundTrip_TaskCompletedWithPushConfig_MetadataPersistedAndFakeReceivesExpectedPayload`: metadata persistida + chamada ao webhook (:67-85) | **Feito na F1 (#353): gatilho por `ExecuteAsync` direto, com a ida e volta JSON do fio (o defeito `[JsonIgnore]` no `PushNotificationConfig` reprova); sem RabbitMQ.** Antes: `ITaskStore` em memória + lock. Rabbit sai sem produção | sim |
| DelegationToolNameSlugifierTests | DelegationToolNameSlugifierTests.cs | não | não | B | `ResolveAsync_TwoTargetsWithCollidingName_ProducesTheSameBaseName`: nome-base `delegate_to_atendimento` (:59) | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: EF Core InMemory viável: `Agent`/`AgentDelegation` não têm item A, o resolvedor só faz LINQ (join) e o seed troca SQL cru por `Add`. Alternativa: porta de catálogo | não (InMemory; só PackageReference no teste) |
| NonTerminalTaskDetectorTests | Diagnostics/NonTerminalTaskDetectorTests.cs | sim | não | B | `Detect_WithSubmittedTaskOlderThanWindow_CountsItAsSubmitted` (:57-60): filtro por estado e `StatusTimestamp` | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: EF Core InMemory viável: `DetectAsync(AppDbContext, ...)` é LINQ simples e não lê `payload`. `Sweep_WithFailingQuery_LogsAndKeepsCycling` (:242) já usa string de conexão inválida, sem banco. A doc da classe (:13-17) prefere o timestamp gravado no banco real: decisão do dono | não (InMemory) |
| EmbeddingIndexConsistencyTests | Knowledge/EmbeddingIndexConsistencyTests.cs | sim | não | B | `DivergentModel_FailsTheBoot_AndNamesBothSides` (:69-73): o boot reprova lendo modelo/dimensões distintos dos fragmentos | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: porta nova "ler (modelo, dimensões) distintos do índice". InMemory não serve: `KnowledgeFragment` é ignorado fora do Npgsql. `DivergenceScenariosRunAgainstAPopulatedIndex_NotACleanOne` (:126) semeia via indexação real e perde sentido com fake | sim (porta) |
| KnowledgeIndexingZeroFragmentGuardTests | Knowledge/KnowledgeIndexingZeroFragmentGuardTests.cs | sim | não | B | `ChunkerReturningEmptySet_DoesNotProduceIndexedWithZeroFragments`: estado Failed, nunca Indexed (:85-94) | **Feito na F1 (#353): fixture só de Postgres; sem RabbitMQ.** Antes: porta de persistência da indexação. InMemory não serve (ExecuteUpdate/transação/`KnowledgeFragment`). `TheSubstitutionDoesNotReachTheRealChunker` (:127) já é D (void, sem banco) | sim (porta) |
| HttpToolSetResolverTests | HttpTools/HttpToolSetResolverTests.cs | sim | não | A | `SavedOperationThatFailsTheRecheck_LeavesOnlyThatFunctionOut` ("jsonb", "enum"): o `jsonb` dos parâmetros gravado por SQL cru; `Definition_IsTheLibProjection_KeyByKey_WithoutAnyFixedValue`: o body na coluna `json`, com a ordem das chaves | mantém o motor; o Postgres vai ao servidor compartilhado na F5. **F5 (#355): o Postgres foi ao servidor compartilhado, com banco do template; a marca `[MCP]` saiu porque a frente fechou com a #349 (#378).** | — |
| HttpToolResponseTests | HttpTools/HttpToolResponseTests.cs | sim | não | A | `ServerThatNeverResponds_ReleasesTheContextLockWithinTheDeadline`: a segunda mensagem adquire o `pg_advisory_lock` real da conversa dentro da margem; os casos do V1 leem a sessão salva do `jsonb` | mantém o motor; o Postgres vai ao servidor compartilhado na F5. **F5 (#355): o Postgres foi ao servidor compartilhado, com banco do template; a marca `[MCP]` saiu porque a frente fechou com a #349 (#378).** | — |
| HttpToolInvocationTests | HttpTools/HttpToolInvocationTests.cs | sim | não | B | `PathValueFromTheModel_IsASingleSegment_OnTheRawRequestLine`: decide pelo servidor falso de linha bruta; o banco só guarda o cadastro e a task | porta de catálogo das Ferramentas (a assinatura recebe `AppDbContext`). **F5 (#355): o Postgres foi ao servidor compartilhado, com banco do template; a marca `[MCP]` saiu porque a frente fechou com a #349 (#378).** | sim (porta) |
| HttpToolEndToEndTests | HttpTools/HttpToolEndToEndTests.cs | sim | sim | B | `RoundTrip_ModelCallsTheFunction_TheApiReceivesTheRequest_AndTheTaskCompletesWithTheResult`: a entrada pela fila é o ponto do teste | mantém o RabbitMQ (a fila é o que se prova). **F5 (#355): o Postgres foi ao servidor compartilhado, com banco do template; a marca `[MCP]` saiu porque a frente fechou com a #349 (#378).** | — |
| McpToolSetResolverOAuthTests | Mcp/McpToolSetResolverOAuthTests.cs | não | não | B | `AnInvalidSavedConfiguration_DegradesWithoutAskingForAToken` (:127-130). O banco só guarda a config OAuth seedada | porta de catálogo MCP (a assinatura recebe `AppDbContext`). `TheTokenClient_InTheProductionRegistration_*` (:213) e `ThePerServerClient_*` (:240) já são D (void, sem banco). **F5 (#355): o Postgres vai ao servidor compartilhado, com banco do template, decidido em 13/12/2026; a marca `[MCP]` sai porque a frente fechou com a #349 (#378).** | sim (porta) |

### Unitárias sem contêiner

U (sem contêiner): Agents/ChatClientResolverTests
U (sem contêiner): Agents/ConversationSessionCodecTests
U (sem contêiner): Agents/LlmCallDurationChatClientTests
U (sem contêiner): ChannelContextBlockBuilderTests
U (sem contêiner): ExecutionMetrics/CompactionCallChatClientTests
U (sem contêiner): ExecutionMetrics/ExecutionMetricsScopeTests
U (sem contêiner): Http/OutboundConnectTimeoutTests
U (sem contêiner): Http/OutboundConnectTimeoutEnvironmentTests (coleção própria `OutboundConnectTimeoutEnvironmentCollection`)
U (sem contêiner): Knowledge/EmbeddingBatchSizeValidationTests
U (sem contêiner): Knowledge/EmbeddingGeneratorResolverTests
U (sem contêiner): Knowledge/KnowledgeChunkerInvariantTests
U (sem contêiner): Mcp/AesGcmMcpCredentialCipherTests
U (sem contêiner): Mcp/HttpClientHeaderRedactionTests
U (sem contêiner): Mcp/McpOAuthBearerHandlerTests
U (sem contêiner): Mcp/McpOAuthTokenCacheTests
U (sem contêiner): Mcp/McpOAuthTokenClientTests
U (sem contêiner): Messaging/TaskConsumerConcurrencyValidationTests
U (sem contêiner): Naming/ToolNameSlugifierTests
U (sem contêiner): TemporalContextBlockBuilderTests
U (sem contêiner): TimeZoneStartupValidationTests
U (sem contêiner): ToolNameDeduplicatorTests
U (sem contêiner): ToolNameSanitizerTests
U (sem contêiner): OutboundAuth/OAuthFingerprintCharacterizationTests (entrou com a #341)
U (sem contêiner): OutboundAuth/OAuthTokenCacheTargetTests (entrou com a #341)
U (sem contêiner): HttpTools/HttpToolRegistrationTests (entrou com a #345)

A marca `[MCP]` saiu de todas as classes do `apps/workers` com o fechamento da frente das Ferramentas (#349), na F5 (#355, 14/12/2026); as unitárias continuam U. As do `apps/api` saíram na #378 (22/12/2026).

### Observações

1. **RabbitMQ não usado: 12 de 25, não 11 de 24.** A contagem de `fixture.RabbitMq` (grep) dá zero em: DelegationToolNameSlugifier, NonTerminalTaskDetector, EmbeddingMetricsSchemaMirror, ExecutionMetricsSchemaMirror, EmbeddingIndexConsistency, KnowledgeIndexingConcurrency, KnowledgeIndexing, KnowledgeIndexingZeroFragmentGuard, KnowledgeSchemaMirror, KnowledgeToolSetResolver, McpToolSetResolver e McpToolSetResolverOAuth. Hoje são 25 classes com contêiner: `TaskJobConsumerTests` é partial em 2 arquivos e conta como uma. A diferença em relação ao estudo anterior bate com uma classe nova sem Rabbit. **Hipótese:** é `McpToolSetResolverOAuthTests` (migração OAuth de 30/11). Não conferi o estudo. Essas 12 recebem o RabbitMQ de graça. Um fixture só-Postgres as alivia **sem tocar produção nem asserção**. Desse lote, 5 estão na WorkerHostCollection (NonTerminal, EmbeddingIndexConsistency e os 3 KnowledgeIndexing*).
2. **Segundo ganho sem produção:** em 8 classes o Rabbit é só o gatilho de entrada: AgentToolNamespace, ChannelContextMessage, ConversationHistory, HistorySummarization, TemporalContextMessageInstant, McpToolExecutionEndToEnd, PushNotificationEndToEnd e KnowledgeToolExecutionEndToEnd. Elas publicam em `agent-tasks` e fazem polling. Chamando `AgentExecutionService.ExecuteAsync` direto, viram só-Postgres. Na AgentDelegationExecution (C), um publisher in-memory resolve o mesmo.
3. **B quase sempre "exige porta".** O caminho de execução amarra `AppDbContext` + `new PostgresTaskStore` + advisory lock por SQL cru. Só DelegationToolNameSlugifier e NonTerminalTaskDetector aceitam EF InMemory sem porta.
4. **Classes que sobem host completo fora da WorkerHostCollection:** ChannelContextMessage, ConversationHistory, TemporalContextMessageInstant e WorkerTests. Isso contradiz a doc da coleção (`WorkerHostCollection.cs:4-6`) e o critério de 14 classes. Registrado, não corrigido.
5. **A por um teste só:** McpToolSetResolverTests (1 de 36) e KnowledgeToolSetResolverTests (pgvector em ~9 `Invoke_*`; 7 `ResolveAsync_*` sem vetor). Dividir a classe libera a maior parte, mas o resto continua B com porta, porque a assinatura recebe `AppDbContext`.
6. **D só parcial, nenhuma classe inteira.** Testes `void` que já não usam banco mas pagam o fixture da classe: EmbeddingMetricsSchemaMirror (`EfModel_*`, :119/:140), ExecutionMetricsSchemaMirror (`EfModel_*`, :86), McpToolSetResolver (`RegisteredPrimaryHandler_*`, :789), McpToolSetResolverOAuth (:213, :240), ZeroFragmentGuard (:127) e NonTerminalTaskDetector (`Sweep_WithFailingQuery`, :222, conexão inválida). As extrações privadas `ExtractChannelContext` e `ExtractMessageInstant` viram D se forem promovidas (mudança de produção).
7. **Ex-`[MCP]`** (frente #341–#349, fechada com a #349): McpToolSetResolverTests (A), McpToolSetResolverOAuthTests (B), McpToolExecutionEndToEndTests (B), as 4 `HttpTool*` com contêiner da #345 e, sem contêiner, AesGcm, HttpClientHeaderRedaction, os 3 McpOAuth*, os 2 de `OutboundAuth/` e a `HttpToolRegistrationTests`. As com contêiner foram ao servidor compartilhado na F5 (#355), e a marca saiu de todas.
8. **jsonb:** nenhuma asserção cita jsonb. O risco de normalização em HistorySummarization e ConversationHistory é inferência, não verificada (ver linha da tabela).

### Contagem

- A: 14. TaskJobConsumer, AgentDelegationConcurrency, ConversationContextLockFailure, KnowledgeIndexing, KnowledgeIndexingConcurrency, KnowledgeToolSetResolver, KnowledgeToolExecutionEndToEnd, KnowledgeSchemaMirror, EmbeddingMetricsSchemaMirror, ExecutionMetricsSchemaMirror, McpToolSetResolver, WorkerTests; +2 da #345: HttpToolSetResolver, HttpToolResponse
- B: 14. AgentToolNamespace, ChannelContextMessage, ConversationHistory, HistorySummarization, TemporalContextMessageInstant, McpToolExecutionEndToEnd, PushNotificationEndToEnd, DelegationToolNameSlugifier, NonTerminalTaskDetector, EmbeddingIndexConsistency, KnowledgeIndexingZeroFragmentGuard, McpToolSetResolverOAuth; +2 da #345: HttpToolInvocation, HttpToolEndToEnd
- C: 1. AgentDelegationExecution
- D: 0 classes inteiras (6 classes com testes D avulsos, obs. 6)
- Total com contêiner: 29 (+4 da #345). WorkerHostCollection: 18. Usa RabbitMQ: 14 sim / 15 não
- U (sem contêiner): 25 (22 na leitura; +2 da #341; +1 da #345)

---

## Inventário: testes com contêiner — apps/inbox e tests/ cross-app

> **F3 (#356, `inbox-tests-postgres-compartilhado`, 14/12/2026; arquivada em `openspec/changes/archive/2026-12-15-inbox-tests-postgres-compartilhado/`):** as 26 classes do inbox estão no servidor
> compartilhado com banco do template, e as do `CrossAppTaskStoreCompatibility` e do `ApiConnectorsRoundTrip` com banco
> vazio. O `InboxOrchestratorRoundTrip` fica como estava (decisão do dono). As `[conc]` do inbox foram provadas
> contra o defeito com a fixture nova (design da change, "O que o apply mudou"): `InboundMessageOrchestratorTests`
> (2 defeitos), `DebounceRestartAndConcurrencyTests` e `DispatchReconciliationTests` reprovaram 3/3; na
> `ContactSessionResolverTests`, o defeito da retentativa da Session reprova 3/3 pelo `SamePair` e pelo
> `AfterTimeout` (o `NewPair` não passa por ele, nos dois lados), e o do detach do Contact **não reprova nem com
> contêiner próprio**: guarda fraco anterior, item em aberto no `02`. A tabela abaixo é a leitura de 06/12.

Leitura só; nada rodado. Linhas = arquivo atual em `main` (49d3d66).
Caminhos relativos a `apps/inbox/tests/Buteco.Inbox.Tests/` (escopo 1) e `tests/` (escopo 2).

### Fatos de base (decidem o "por que não EF InMemory")

`apps/inbox/src/Buteco.Inbox/Infrastructure/AppDbContext.cs`:
- **Channel**: nenhum item A (só `HasDefaultValue(true)` em IsActive).
- **Contact**: `Metadata` jsonb com conversor (:50-58); índice único (ChannelId, ExternalId) (:79) — o resolver depende do 23505 (`ContactSessionResolver.cs:24,113,130`).
- **Session**: índice único parcial `ClosedAt IS NULL` (:100-102).
- **PendingDispatch**: `OwnsMany(...).ToJson()` (:114), índice único parcial `Status = 'Pending'` (:126-128), `xmin` via `uint Version IsRowVersion()` (:137).
- **Message**: índice único parcial (SessionId, ExternalId) onde Inbound e ExternalId não nulo (:168-170).

Por que o EF InMemory não serve quando a entidade é Contact, Session, PendingDispatch ou Message: ele não aplica índice único (nem parcial), então não há 23505; não gera nem confere `xmin`; ignora `ToJson`/jsonb; não aceita `ExecuteSqlInterpolated` nem `ExecuteDelete`, que vários testes usam na preparação; e ignora o CancellationToken. O caminho de gravação deixaria de ser o de produção sem que nenhum teste reprovasse.

Portas que já existem em apps/inbox: `IContactSessionResolver`, `IInboundMessageOrchestrator`, `IA2AClientFactory` (com fake: `Support/FakeA2AClientFactory`), `IAgentReferenceValidator`, `IOutboundMessageSender`, `IInboundWebhookHandler`, `IChannelCredentialCipher`. **Nenhum handler, query, `DebounceSweepService`, `DispatchOutcomeProcessor` ou `DispatchReconciliationService` tem porta de persistência: todos usam `AppDbContext` direto.** Qualquer dublê de armazenamento para eles exige porta nova.

O EF InMemory já é usado na suíte para handlers de Channel (`CreateChannelCommandHandlerTests`, `UpdateChannelCommandHandlerTests`, `TelegramInboundWebhookHandlerTests`, `WahaInboundWebhookHandlerTests` e um caso de `ContactEndpointsTests:20-37`).

Todo host (`Program.cs:117,121`) sobe `DebounceSweepService` e `DispatchReconciliationService`, que consultam PendingDispatch a cada tick. Um host com InMemory só serve se nenhum teste semear PendingDispatch, porque aí os serviços leem tabela vazia.

---

### Escopo 1 — apps/inbox/tests/Buteco.Inbox.Tests

Fixtures (todas `postgres:18`, um contêiner por instância de fixture):
- `InboxFactoryFixture`: WAF + Postgres. Migra **depois** de tocar `Services` (:82-84), ou seja, o host é construído antes de migrar.
- `OrchestrationFactoryFixture`: WAF + Postgres. Migra **antes**, por `AppDbContext` isolado (:111-115). Debounce de 300 ms/50 ms. Tem `ThrowOnceOnCommandTextInterceptor`, interceptor relacional (:76-78).
- `ReconciliationFactoryFixture`: WAF + Postgres, reconciliação curta.
- `PostgresOnlyFixture`: só Postgres migrado. As classes montam o próprio IHost ou a `IssuerTokenFactory`.
- `InboxHostCompositionCollection`: um `InboxFactoryFixture` dividido entre `NginxRouteCoverageTests` e `RoleMatrixTests`.

Contêineres por execução da suíte: 12 (IClassFixture de InboxFactoryFixture) + 1 (collection) + 2 (Orchestration) + 1 (Reconciliation) + 8 (PostgresOnly) + 3 (`FixtureIssuerKeysWaitTests`, um por caso da Theory) = **27 Postgres**. Leitura de 06/12. **Depois da F3 (#356) e da F4a2 (#386, 18/12/2026):** 1 contêiner por rodada, o servidor compartilhado; as 3 cópias do template da `FixtureIssuerKeysWaitTests` e as 2 da `PostgresOnlyFixture` das duas classes do issuer saíram.

| Classe | Arquivo | Fixture / contêineres | Cat. | Asserção que decide (teste, file:line) | Dublê proposto ou destino | Exige produção? |
|---|---|---|---|---|---|---|
| ContactSessionResolverTests [conc] | ContactSessionResolverTests.cs | InboxFactoryFixture / 1 PG | **A** | `FindOrCreateSessionAsync_ConcurrentCallsNewPair_ResolveToSingleSession` (:155-170): 8 chamadas concorrentes resultam numa Session só, o que exige o índice parcial `ClosedAt IS NULL` e o 23505 com detach. `..._ConcurrentCallsAfterTimeout_...` (:173-203) cobre o catch/detach de Added+Modified. `..._ConcurrentCallsSamePair_...` (:138-152) cobre o índice único de Contact. `..._ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName` (F4c2, #387) cobre o detach do Contact no 23505, com o rival gravado por um interceptor entre a leitura e o INSERT. | mantém | — |
| InboundMessageOrchestratorTests [conc] | InboundMessageOrchestratorTests.cs | InboxFactoryFixture / 1 PG | **A** | `ReceiveMessageAsync_ConcurrentCallsSameSession_ResolveToSinglePendingDispatch` (:53-76): uma PendingDispatch com 8 mensagens, nenhuma Message órfã; depende do índice parcial Pending, do 23505 com detach/re-fetch e do xmin no append. `..._ConcurrentCallsExistingPendingDispatch_...` (:79-103) cobre a retentativa por `DbUpdateConcurrencyException`. `..._ConcurrentCallsSameExternalMessageId_...` (:126-150) cobre o índice parcial de Message. | mantém | — |
| MessageSummaryEndpointsTests | MessageSummaryEndpointsTests.cs | InboxFactoryFixture / 1 PG | **A** | `GetMessageSummary_BoundsWithoutOffset_AreInterpretedAsUtc` (:335-347): sem AssumeUniversal, o Npgsql recusa o offset não-UTC e a rota responde 500. Num dublê o instante só desloca 3 h, a contagem continua 1 e o guarda passa sem a correção. Os limites exatos (:70-91) dependem da precisão de µs do timestamptz. Retrodata por SQL (:461,473). | mantém. Os 8 casos de validação (5.1-5.10, :225-329) não tocam o banco e poderiam ir para teste sem contêiner (D parcial). | — |
| SessionSummaryEndpointsTests | SessionSummaryEndpointsTests.cs | InboxFactoryFixture / 1 PG | **A** | `GetSessionSummary_BoundsWithoutOffset_AreInterpretedAsUtc` (:293-305): mesmo guarda de recusa do Npgsql (comentário :287-291, "verificado por mutação"). Igualdade exata nas bordas depende de timestamptz (remarks :32-35). Retrodata por SQL (:404). | mantém. A validação (:180-284) poderia ir para teste sem contêiner (D parcial). | — |
| DebounceRestartAndConcurrencyTests [conc] | DebounceRestartAndConcurrencyTests.cs | PostgresOnlyFixture / 1 PG (+2 IHost) | **A** | `TwoInstances_CompetingForSameExpiredPendingDispatch_OnlyOneDispatches` (:57-107): duas instâncias disputam a linha e sai exatamente 1 SendMessage (:107); quem decide é o claim por xmin. | mantém | — |
| DebounceSessionSerializationTests | DebounceSessionSerializationTests.cs | OrchestrationFactoryFixture / 1 PG | **A** | `SecondAndThirdMessages_WhileFirstIsDispatching_...` (:44-80): `["msg1"]` enquanto ocupado (:67), uma Pending `"msg2\nmsg3"` (:70). A regra vive no predicado `NOT EXISTS` traduzido para SQL (`DebounceSweepService.cs:237`, usado em :81 e :151) e no índice parcial Pending, que deixa uma Pending conviver com uma Dispatching. `OtherSessionDispatching_...` (:94-116) guarda contra um NOT EXISTS sem amarrar SessionId. Cada recepção tem prazo (`ReceiveDeadline`, F4c2, #387): com o índice Pending sem o filtro, a recursão do 23505 vira `TimeoutException` nomeada, e não laço. Num fake, o predicado seria reimplementado e o guarda testaria o fake. | mantém | — |
| DispatchReconciliationTests [conc] | DispatchReconciliationTests.cs | ReconciliationFactoryFixture / 1 PG | **A** | `Tracked_TwoInstancesReconcilingTheSameRow_DeliverOnce` (:178-220): "só o xmin decide quem entrega" (:186), com `Assert.Single(DeliveredTo)` (:219). `Processor_LosingTheRowAtTheFinalSave_ReturnsAlreadyResolved_WithAWarning` (:249-279): o claim concorrente gera `DbUpdateConcurrencyException` e `AlreadyResolved` (:272). | mantém | — |
| InboxShutdownUnderKestrelTests | InboxShutdownUnderKestrelTests.cs | PostgresOnlyFixture / 1 PG (+WAF Kestrel por teste) | **A (julgamento)** | `PendingThatMaturesWhileKestrelWaits_...` (:45-74) e `ThreeWorksInFlight_StopFitsTheGracePeriod` (:129-166): parada abaixo de 10 s (o grace do Compose) com I/O real; é a medição do portão 1, e um dublê muda o que se mede. A preparação usa `ExecuteDelete` (:177), que só existe em provider relacional. `ReconciliationDeliveryInFlight_BeyondTheDeadline_...` (:99-122) afirma `ExpectedToken` trocado e `ReconciliationClaimedAt` persistidos (claim sob xmin, sem disputa). Não está na lista A do pedido: é A por ser medição. | mantém | — |
| ChannelEndpointsTests | ChannelEndpointsTests.cs | InboxFactoryFixture / 1 PG | **B** | `CreateChannel_NeverIncludesCredentialField` (:58-70), `UpdateChannel_WithoutNewCredential_KeepsExistingCredential` (:224-238), `DeactivateTwice_IsIdempotent` (:327-338): formato de fio, validação e regra de domínio. Nada depende do Postgres. | Host com `AppDbContext` em EF InMemory é aceitável: **Channel não tem item A**, e já há precedente em `CreateChannelCommandHandlerTests`. Nenhum teste semeia PendingDispatch, então os hosted services leem tabela vazia. Alternativa: porta `IChannelStore`. | não (InMemory) / sim (porta) |
| WebhookEndpointsTests | WebhookEndpointsTests.cs | InboxFactoryFixture / 1 PG | **B** | `ReceiveAsync_RegisteredChannelType_DispatchesToHandlerOfThatType` (:39-48): só busca Channel e despacha ao handler registrado. | Mesmo dublê de ChannelEndpoints (InMemory aceitável, Channel sem item A). | não |
| ContactEndpointsTests | ContactEndpointsTests.cs | InboxFactoryFixture / 1 PG | **B** | `GetContactSessions_SessionSupersededByTimeout_ReturnsClosedAtOfPreviousSession` (:71-102): mapeamento de `ClosedAt` no DTO. O backdate por SQL (:82) é só preparação. | Exige porta: leitura de Contact/Session para `ListContactsQueryHandler` e `GetContactSessionsQueryHandler`, com fake em memória semeado direto (o fake recebe `LastActivityAt` sem SQL). InMemory não serve: Contact jsonb, Session com índice parcial, e o teste usa `ExecuteSqlInterpolated`. | sim |
| ChannelSessionEndpointsTests | ChannelSessionEndpointsTests.cs | InboxFactoryFixture / 1 PG | **B** | `GetChannelSessions_ChannelWithSessions_ReturnsOrderedByLastActivityWithDisplayNameAndPreview` (:21-51): ordem, display name e prévia. `..._SerializesPreviewDirectionAsString` (:71-86): enum como string no fio. | Exige porta para `GetChannelSessionsQueryHandler`; a semeadura passa a ser feita direto no fake, sem orquestrador. InMemory não serve: a semeadura atual passa pelo orquestrador (PendingDispatch com ToJson/xmin/índice parcial). | sim |
| MessagePersistenceTests | MessagePersistenceTests.cs | InboxFactoryFixture / 1 PG | **B** | `GetSessionMessages_InboundAndOutboundMessages_SerializesEnumsAsStrings` (:92-116): formato de fio. `ReceiveMessageAsync_SameExternalMessageIdTwice_...` (:66-82) é dedup **sequencial**, feita por consulta (`IsDuplicateAsync`, `InboundMessageOrchestrator.cs:47,151`) e não pelo índice; a corrida fica coberta em InboundMessageOrchestratorTests. | Exige porta para `GetSessionMessagesQueryHandler` e semeadura direta. Para a dedup, a porta do orquestrador existe (`IInboundMessageOrchestrator`), mas o teste é da implementação, então ainda exigiria porta de Message. InMemory não serve: o caminho passa por PendingDispatch (ToJson/xmin). | sim |
| PushNotificationEndpointsTests | PushNotificationEndpointsTests.cs | InboxFactoryFixture / 1 PG | **B** | `ReceiveAsync_CredentialDecryptFails_PersistsOutboundMessageAsFailed...` (:153-175), `ReceiveAsync_ForFailedTask_MarksInboundMessagesFailed_...` (:224-237): regra de desfecho, token de capacidade e cifra. Nenhum teste disputa a linha. | Exige porta: persistência de `DispatchOutcomeProcessor` e do endpoint (busca por TaskId, remoção, gravação de Message). `IOutboundMessageSender` já é dublê. InMemory não serve: a remoção final é condicionada a xmin (`DispatchOutcomeProcessor.cs:105`) e a linha tem ToJson. | sim |
| RouteAuthenticationTests | RouteAuthenticationTests.cs | InboxFactoryFixture / 1 PG | **B** | `GetChannels_WithoutToken_ReturnsUnauthorized` (:23-30) e outros sobre autenticação. `PushNotification_WithoutToken_StaysAnonymous` (:64-79) semeia PendingDispatch e afirma a remoção (:78). | Fixture de host para auth (ver Observações). O caso de push exige a mesma porta de PushNotificationEndpoints, ou basta afirmar só "não é 401". InMemory não serve para esse caso (PendingDispatch). | sim (só o caso push) |
| SubjectAuthorizationTests | SubjectAuthorizationTests.cs | InboxFactoryFixture / 1 PG | **B** | `EveryAuthenticatedRoute_WithServiceSubject_ReturnsForbidden` (:39-56) e `..._WithOperator_IsNeitherUnauthorizedNorForbidden` (:61-78): só status. `CreateChannel_WithServiceSubject_ReturnsForbiddenAndCreatesNothing` (:81-93) conta Channels. | Host para auth com AppDbContext InMemory vazio. Nenhum teste semeia; as rotas que leem Session/Message leem tabela vazia. Ressalva: se um teste futuro semear Session ou PendingDispatch, o InMemory deixa de servir. | não |
| RoleMatrixTests | RoleMatrixTests.cs | InboxHostCompositionCollection / 1 PG (dividido com Nginx) | **B** | `EachRoute_ForEachRole_FollowsTheMatrix` (:73-93): 403 sem corpo contra resposta da rota, com ids inexistentes. Banco vazio basta. `TheProductionTable_IsTheExpectedMatrix` (:57-71) e os dois de `ValidateRouteDeclarations` (:103-130) são puros. | Mesmo host para auth (InMemory vazio). Os 3 testes puros poderiam ir para unitário. | não |
| IssuerTokenValidationTests | IssuerTokenValidationTests.cs | PostgresOnlyFixture / 1 PG (+IssuerTokenFactory) | **B** | `PanelToken_IsAccepted` (:28-31): `/channels` responde 200; o banco só serve para a rota responder. As recusas (:40-158) não precisam de dado. | `IssuerTokenFactory` com AppDbContext InMemory (Channel sem item A; nada é semeado). | não |
| IssuerKeysLifecycleTests | IssuerKeysLifecycleTests.cs | PostgresOnlyFixture / 1 PG (+1 IssuerTokenFactory por teste) | **B** | `RecoversWithoutRestart_WhenTheIssuerComesBack` (:52-66): 503 e depois 200 em `/channels`. O assunto é o ciclo das chaves; o banco só responde a rota. | Igual a IssuerTokenValidation. | não |
| DebounceSweepServiceTests (**flake #61**) | DebounceSweepServiceTests.cs | OrchestrationFactoryFixture / 1 PG | **B** | `TransportFailure_ExhaustsMaxAttempts_MarksFailedAndRemoves` (:251-279), `SendMessage_ReturnsRejectedTask_...` (:164-191): regra de tentativas e desfecho. `InfrastructureFailure_DuringCandidateQuery_...` (:285-318) injeta a falha por **interceptor de comando relacional** (:298); o que se afirma é catch+log, não comportamento do Postgres. Nenhum teste disputa xmin. | Exige porta: persistência do sweep (consulta de candidatos, claim, Message status). A falha de infra viraria exceção lançada pelo fake. `SendMessage_IncludesChannelTypeAndContactExternalIdAsSeparateScalarKeysInMetadata` (:66-94) é D (ver DebounceMessageInstant). #61: 3 casos reprovam só com a suíte cheia (`02-HISTORICO_E_STATUS.md:12797-12808`), dois por timeout do `PollUntil` e um `Assert.Single` com 2 itens em `MessagesWithinWindow_...` (:22-60, não classificado; pode ser defeito de produção). **Trocar o banco não fecha #61 e pode mascarar o despacho duplo**: discriminar antes. | sim |
| DispatchShutdownTests | DispatchShutdownTests.cs | PostgresOnlyFixture / 1 PG (+IHost por teste) | **B** | `Source1_InboxStopsWithSendMessageInFlight_StopWaitsAndTaskIdIsRecorded` (:64-96): parada abaixo de 10 s e TaskId gravado depois da parada pedida. A regra é qual token cancela o quê; não há disputa de linha. | Mesma porta do sweep. **O fake precisa honrar o CancellationToken** (o InMemory não honra, então não serve). | sim |
| DebounceMessageInstantTests | DebounceMessageInstantTests.cs | PostgresOnlyFixture / 1 PG (+IHost) | **D** | `MultiMessageBuffer_DispatchedMessage_CarriesLastMessageInstant_NotFirst` (:62-89): `messageInstant` igual a `LastMessageAt` da última mensagem. É lógica de `BuildSendMessageRequest` (`DebounceSweepService.cs:266`, private). A ida e volta pelo banco só existe para alcançar o método. | Extrair `BuildSendMessageRequest` (de PendingDispatch e dispatchInfo para SendMessageRequest) como internal/static e testar sem host. O mesmo serve para `DebounceSweepServiceTests` :66-94. O acordo de fio cross-app já está em `tests/InboxOrchestratorRoundTrip.Tests/RoundTripTests.cs:88-134`. | sim (visibilidade/extração) |
| NginxRouteCoverageTests | NginxRouteCoverageTests.cs | InboxHostCompositionCollection / (dividido) | **D** | `EveryServedPrefixHasABlock_AndEveryBlockPrefixIsServed` (:25-36): só lê `EndpointDataSource`. | Host sem contêiner (como `HealthCheckTests`) ou o mesmo host para auth com InMemory. | não |
| IssuerTokenSchemeSelectionTests | IssuerTokenSchemeSelectionTests.cs | PostgresOnlyFixture / 1 PG | **D** | `AnonymousRoute_WithInvalidJwt_StillAnswersByTheRoute` (:14-24): GET `/health`, que não toca o banco (`Program.cs:20,148`; `HealthCheckTests` já roda sem contêiner). | Host sem contêiner. **Feito na F4a2 (#386, `inbox-logica-pura-fora-do-conteiner`, 18/12/2026):** host real sobre o `NoDatabase`, sem `IClassFixture`; guarda g1 | não |
| IssuerTokenStartupValidationTests | IssuerTokenStartupValidationTests.cs | PostgresOnlyFixture / 1 PG | **D** | 4 de 5 testes não usam o contêiner: `WithoutIssuer_...` (:19-26) e `InvalidIssuer_...` (:44-56) falham no boot "antes de qualquer acesso ao banco" (:42); `ClientPointingToUnknownSubject_...` (:58-68) e `RealClientTable_...` (:70-78) são puros. Só `WithIssuer_BootLogsTheCheckedConfiguration` (:29-38) usa a factory com PG, e afirma só um log de boot. | Tirar o IClassFixture; o caso de log usa host sem contêiner. **Feito na F4a2 (#386, `inbox-logica-pura-fora-do-conteiner`, 18/12/2026):** sem `IClassFixture`; o `WithIssuer_…` sobre o `NoDatabase` (o log sai antes do `app.Run()`); guarda g2 | não |
| FixtureIssuerKeysWaitTests | FixtureIssuerKeysWaitTests.cs | instancia as 3 fixtures / **3 PG** (um por caso) | **D** | `Initialize_WithTheKeysHeld_DoesNotFinishWithoutThem` (:24-53): `TimeoutException` "as chaves do emissor de teste não foram obtidas" (:43-44). Sobe e migra o Postgres só porque `InitializeAsync` da fixture faz isso antes da espera. | Separar a espera (`TestAuthentication.WaitForIssuerKeysAsync`) do start do contêiner e testar contra host sem banco. Esta classe acompanha o que as fixtures virarem. **Feito na F4a2 (#386, `inbox-logica-pura-fora-do-conteiner`, 18/12/2026):** as três fixtures com a opção `WithoutDatabase` (o banco vai para um `PrepareDatabaseAsync`, e a espera é uma linha só); só esta classe liga a opção; guarda g3 (código de teste) e os das `[conc]` das fixtures repetidos | sim (só em Support/, código de teste) |

### Unitárias sem contêiner (apps/inbox)
- AesGcmChannelCredentialCipherTests — U (sem contêiner)
- ChannelAdapterRegistrationExtensionsTests — U (sem contêiner)
- CreateChannelCommandHandlerTests — U (sem contêiner; EF InMemory)
- DebounceOptionsValidationTests — U (sem contêiner; WAF sem Postgres)
- HealthCheckTests — U (sem contêiner; WAF puro)
- IssuerPrincipalRoleTests — U (sem contêiner)
- IssuerKeysRetrieverTests — U (sem contêiner)
- IssuerKeysRefreshServiceTests (em IssuerKeysRetrieverTests.cs:116) — U (sem contêiner)
- RouteAuthenticationStartupFailureTests — U (sem contêiner)
- ServiceAccessTokenSourceTests — U (sem contêiner)
- ServiceClientConfigurationTests — U (sem contêiner; WAF)
- ServiceTokenDelegatingHandlerTests — U (sem contêiner)
- TelegramChannelConfigValidatorTests — U (sem contêiner)
- TelegramInboundWebhookHandlerTests — U (sem contêiner; EF InMemory)
- TelegramOutboundMessageSenderTests — U (sem contêiner)
- TelegramWebhookProvisionerTests — U (sem contêiner)
- UpdateChannelCommandHandlerTests — U (sem contêiner; EF InMemory)
- WahaChannelConfigValidatorTests — U (sem contêiner)
- WahaInboundWebhookHandlerTests — U (sem contêiner; EF InMemory)
- WahaOutboundMessageSenderTests — U (sem contêiner)

### Contagem — apps/inbox (26 classes com contêiner)
- **A: 8** — ContactSessionResolver, InboundMessageOrchestrator, MessageSummaryEndpoints, SessionSummaryEndpoints, DebounceRestartAndConcurrency, DebounceSessionSerialization, DispatchReconciliation, InboxShutdownUnderKestrel (este por julgamento).
- **B: 13** — 4 sem porta nova (Channel ou auth com InMemory: ChannelEndpoints, WebhookEndpoints, SubjectAuthorization, RoleMatrix) + 2 auth do emissor (IssuerTokenValidation, IssuerKeysLifecycle) + 7 que exigem porta (ContactEndpoints, ChannelSessionEndpoints, MessagePersistence, PushNotificationEndpoints, RouteAuthentication[caso push], DebounceSweepService, DispatchShutdown).
- **C: 0** (apps/inbox não usa RabbitMQ).
- **D: 5** — DebounceMessageInstant, NginxRouteCoverage, IssuerTokenSchemeSelection, IssuerTokenStartupValidation, FixtureIssuerKeysWait. As três últimas saíram do banco na F4a2 (#386, 18/12/2026).
- U: 20.

Ganho barato, sem porta nova e sem tocar produção: um único "host para auth" sem contêiner (AppDbContext InMemory, nada semeado) para ChannelEndpoints, WebhookEndpoints, SubjectAuthorization, RoleMatrix, NginxRouteCoverage, IssuerTokenValidation, IssuerKeysLifecycle, IssuerTokenSchemeSelection e IssuerTokenStartupValidation, mais os 3 do FixtureIssuerKeysWait se a fixture for separada. Seriam 9 a 12 dos 27 Postgres a menos. Isso precisa de uma fixture nova em Support/; produção não muda. **Na F4a2 (#386, 18/12/2026)** saíram do banco só as três D (IssuerTokenSchemeSelection, IssuerTokenStartupValidation e FixtureIssuerKeysWait), pelo host real sobre um endereço que recusa conexão, sem InMemory; as demais classes do parágrafo ficam como estão.

---

### Escopo 2 — tests/ cross-app (convenção 11)

Esses projetos existem para provar o acordo entre apps com o artefato real de um app lido pelo outro. Por isso toda classe é A na classificação. A pergunta útil é **contêiner por contêiner**: qual é necessário para o acordo afirmado, e se dá para compartilhar.

Base: o emissor do apps/api roda `pg_advisory_xact_lock` em SQL cru (`apps/api/src/Buteco.Api/Identity/Clients/IdentityClientCatalog.cs:59`, `Identity/Keys/IdentityKeyRing.cs:130`, `Users/Bootstrap/UserBootstrapper.cs:34-49`) e usa pgvector. **Nenhum apps/api real sobe sem Postgres real**, então todo acordo que passa pelo emissor (tokens, chaves) precisa do PG do apps/api.

### tests/ApiConnectorsRoundTrip.Tests
Fixture `Support/RoundTripFixture.cs`: **1 Postgres pgvector** (:68-72) por classe, que só o apps/api usa (o apps/connectors não tem banco). RabbitMQ **já é dublê**: `InMemoryIndexingPublisher` (:94, :213-214). São 5 classes (FolderValidation é partial em 2 arquivos), logo 5 contêineres.

| Classe | Arquivo | Fixture / contêineres | Cat. | Asserção que decide (teste, file:line) | Dublê proposto ou destino | Exige produção? |
|---|---|---|---|---|---|---|
| ExternalApplicationRoundTripTests [vazio] | ExternalApplicationRoundTripTests.cs | RoundTripFixture / 1 PG | **A** | `AnApplicationToken_Is401OnTheConnectors_And403OnTheApi` (:29-84): token `client_credentials` emitido pelo apps/api real; o connectors responde 401 e o api 403 (:82-83). | mantém PG (emissor). Compartilhar por assembly. | — |
| FolderValidationRoundTripTests [vazio] (+ .SyncCycle) | FolderValidationRoundTripTests.cs, .SyncCycle.cs | RoundTripFixture / 1 PG | **A** | `CreateSynced_ConnectorAccessDenied_CodeAndEmailCrossBothApps` (:50-64): code/email atravessam os dois apps. `SyncCycle_CreatesUpdatesKeepsUnchangedAndDeletes_AgainstTheRealApi` (.SyncCycle.cs:75-131): regra de "mudou" do apps/api gravada e lida. | mantém PG. RabbitMQ já é fake (C feito). | — |
| IssuerTokenRoundTripTests [vazio] | IssuerTokenRoundTripTests.cs | RoundTripFixture / 1 PG | **A** | `RealUserToken_IsAcceptedByTheConnectors_AndTheInboxOnlyTokenIsRefused` (:35-78): typ/kid/iss/aud do token real (:49-54) e jwks buscado pelo endereço interno (:63). | mantém PG. | — |
| RoleRoundTripTests [vazio] | RoleRoundTripTests.cs | RoundTripFixture / 1 PG | **A** | `AReader_Is403OnTheFolders_AndTheBootstrapAdminIsNot` (:26-48): papel no token real, convite e 2 etapas reais. | mantém PG. | — |
| ServiceAccessTokenRoundTripTests [vazio] | ServiceAccessTokenRoundTripTests.cs | RoundTripFixture / 1 PG | **A** | `TheTokenGeneratedInProcess_IsAcceptedByTheRealConnectors_OnlyOnTheFolderRoute` (:23-44): token gerado no processo, aceito na rota de pasta e com 403 em `/connectors/providers` (:43). | mantém PG. | — |

### tests/CrossAppTaskStoreCompatibility.Tests
**Atenção: o `IAsyncLifetime` está na própria classe de teste.** O xUnit cria uma instância por método, então sobe **um Postgres pgvector e roda uma migração completa do apps/api por teste**: 2+2+2+4 = **10 contêineres**. Não há RabbitMQ.

| Classe | Arquivo | Fixture / contêineres | Cat. | Asserção que decide (teste, file:line) | Dublê proposto ou destino | Exige produção? |
|---|---|---|---|---|---|---|
| PostgresTaskStoreCompatibilityTests [vazio] | PostgresTaskStoreCompatibilityTests.cs | próprio / 1 PG **por teste** (2) | **A** | `TaskWrittenByApiStore_IsReadCorrectlyByWorkersStore` (:56-71): comparação de **texto bruto** de `conversationSession` (:168-170) depois da ida e volta pelo jsonb (o comentário :103-108 fala da reordenação do jsonb; já pegou bug real). | mantém PG; trocar por IClassFixture (1 contêiner). | — |
| EnabledLlmModelsCrossAppCompatibilityTests [vazio] | EnabledLlmModelsCrossAppCompatibilityTests.cs | próprio / 1 PG **por teste** (2) | **A** | `WorkersReads_APairFromTheSeed_AndAPairWrittenByTheApi` (:43-60): migrations reais do api com carga inicial, lidas pelo contexto espelho do workers; `Equal(10, pairs.Count)` (:59). **`TheMirrorMigration_HasTheSameSeedAsTheApiOne` (:67-70) é D**: compara duas constantes `SeedSql` e mesmo assim sobe contêiner e migra. | mantém PG no 1º; o 2º sai para classe sem IAsyncLifetime. **Feito na F4a2 (#386, `inbox-logica-pura-fora-do-conteiner`, 18/12/2026):** a própria classe perdeu o `IAsyncLifetime` (mover o caso mudaria o nome; decisão do dono): o 1º cria e descarta o próprio banco vazio, o 2º roda sem banco; guarda g4 | não |
| TaskOwnerCompatibilityTests [vazio] | TaskOwnerCompatibilityTests.cs | próprio / 1 PG **por teste** (2) | **A** | `TheOwner_SurvivesTheTransitions_OfBothApps` (:57-77): `application_id` mapeado só no api sobrevive às gravações do workers (:75); é compatibilidade de schema entre apps. | mantém PG; IClassFixture. | — |
| HttpToolCrossAppCompatibilityTests [vazio] | HttpToolCrossAppCompatibilityTests.cs | próprio / 1 PG **por teste** (2) | **A** | `OperationWrittenByApi_IsReadByWorkers_AndTheResolvedFunctionIsThePreview`: a operação gravada pelas peças reais do api é lida pelo espelho do workers, com o body na ordem gravada, e a função resolvida é igual à prévia; `EveryToolWrittenByApi_...`: enums pelo nome e a credencial decifrada. Entrou com a #345 | mantém PG; IClassFixture. **#378** (`api-mcp-postgres-compartilhado`, 22/12/2026): a marca `[MCP]` saiu (já no banco vazio do servidor compartilhado do `rt-crossapp` desde a F3, #356). | — |
| McpServerCrossAppCompatibilityTests [vazio] | McpServerCrossAppCompatibilityTests.cs | próprio / 1 PG **por teste** (4) | **A** | `EveryAuthTypeWrittenByApi_IsReadByWorkersWithTheSameName` (:67-100): enum gravado pelo api e lido pelo NOME no workers (:98). `OAuthRowWrittenByApi_IsResolvedByWorkers_WithTheTokenFromTheEndpoint` (:181-222): cifra api→workers e token do endpoint falso. | mantém PG; IClassFixture. | — |

### tests/InboxOrchestratorRoundTrip.Tests
Fixture `Support/RoundTripFixture.cs`: **3 contêineres por classe** (:60-75): PG pgvector do api+workers, PG do inbox e RabbitMQ 4.3. Sobem apps/api (WAF), apps/inbox (WAF) e apps/workers (IHost com `TaskJobConsumer` real, N=1 fixo, :358). São 6 classes, logo **18 contêineres**. O workers consome com `autoAck:false` e `BasicQos(prefetch=N)`, e dá Nack com requeue (`apps/workers/src/Buteco.Workers/Messaging/TaskJobConsumer.cs:72,85,100,109`). O lock de contexto do workers é `pg_advisory_lock` (`apps/workers/src/Buteco.Workers/Agents/ConversationContextLock.cs:9`).

| Classe | Arquivo | Fixture / contêineres | Cat. | Asserção que decide (teste, file:line) | Contêiner por contêiner | Exige produção? |
|---|---|---|---|---|---|---|
| OrphanDispatchRoundTripTests | OrphanDispatchRoundTripTests.cs | RoundTripFixture / 3 | **A** | `Source3_WorkerStopsBetweenTerminalWriteAndPush_IsReconciled_AndTheReplyIsDelivered` (:87-134): para o workers (:107); "a mensagem devolvida à fila na parada já foi reentregue e confirmada" (:114-116). É **semântica de broker (ack/redelivery)**. | RabbitMQ: **necessário** (redelivery). PG api: necessário (emissor + `a2a_tasks`). PG inbox: necessário (reconciliação por xmin). | — |
| SessionSerializationRoundTripTests | SessionSerializationRoundTripTests.cs | RoundTripFixture / 3 (+2º workers) | **A** | `SecondMessage_WhileFirstTaskIsWorking_TwoWorkerInstances_BothCompleteAndBothRepliesAreDelivered` (:54-112): resultado `[COMPLETED, COMPLETED, resposta, resposta]` (:103-106). O defeito aparece quando a msg2 cai na 2ª instância, porque a 1ª tem prefetch 1 (:37-40); depende de **consumidores concorrentes no broker** e do advisory lock com Command Timeout curto (:57). | RabbitMQ: **necessário** (distribuição entre consumidores). PG api/workers: necessário (advisory lock). PG inbox: necessário. | — |
| RoundTripTests | RoundTripTests.cs | RoundTripFixture / 3 | **A** | `MessageReceived_TriggersFullRoundTrip_TaskCarriesMessageInstantInRawPersistedJson` (:88-134): `messageInstant` lido como JSON bruto persistido no apps/api (:132-133). `..._TheInboxTaskHasNoOwner` (:143-176): `application_id` nulo (:173-175). | PG api e PG inbox: necessários. RabbitMQ: **só transporte (C)**; nenhum teste afirma ack, ordem ou redelivery. Dá para trocar por `ITaskJobPublisher` fake (a porta existe em `apps/api/src/Buteco.Api/Messaging/ITaskJobPublisher.cs:5`) que serializa a mensagem do api em JSON, desserializa como `TaskJobMessage` do workers e chama `AgentExecutionService.ExecuteAsync` (`apps/workers/.../Agents/AgentExecutionService.cs:93`). Passar por bytes JSON preserva o acordo de fio. O consumo não tem porta, mas o fake chama o serviço direto. | não (fake no teste); conferir a desserialização do TaskJobConsumer (:79) |
| ServiceTokenRoundTripTests | ServiceTokenRoundTripTests.cs | RoundTripFixture / 3 | **A** | `S2_AChannelMessageReachesTheAgent_WithTheIssuerToken_AndOneTokenRequest` (:39-60): chamadas A2A sem 401/403, com token `service:inbox`, e **exatamente 1** pedido de token (:59). | PG api: necessário (emissor). PG inbox: necessário. RabbitMQ: **só transporte (C)**, e só o S2 usa (espera a PendingDispatch sumir, :45-48). S1 e o caso de segredo divergente não usam workers nem RabbitMQ. | não |
| IssuerTokenRoundTripTests | IssuerTokenRoundTripTests.cs | RoundTripFixture / 3 | **A** | `RealUserToken_IsAcceptedByTheInbox_AndStillAcceptedWithTheApiUnreachable` (:27-62): typ/kid/iss/aud/sub do token real (:39-44) e jwks pelo endereço interno (:53-54). | PG api: necessário. PG inbox: necessário só para `/channels` responder 200. **RabbitMQ e workers: não usados.** | — |
| RoleRoundTripTests | RoleRoundTripTests.cs | RoundTripFixture / 3 | **A** | `ATokenWithoutRole_Is401WithoutBody_OnBothApps_AndTheRenewalBringsTheRole` (:30-58): papel no token real; 401 sem corpo no api e no inbox; a renovação traz o papel (:47-49). | PG api: necessário. PG inbox: só para `/channels`. **RabbitMQ e workers: não usados.** | — |

### Contagem — tests/ (17 classes, todas A por definição)
- A: 17 (ApiConnectors 5, CrossApp 6, InboxOrchestrator 6; +1 da #345 e +1 da #346 no CrossApp).
- Dentro delas, por contêiner: RabbitMQ necessário por semântica de broker em **2 classes** (Orphan, SessionSerialization); só transporte (C) em **2** (RoundTrip, ServiceToken[S2]); **não usado** em **2** (IssuerToken, Role). D embutido: **1 teste** (`EnabledLlmModels...TheMirrorMigration_HasTheSameSeedAsTheApiOne`).
- Contêineres hoje: ApiConnectors 5, CrossApp 24 (+2 da #345, +12 da #346), InboxOrchestrator 18, total **47**.

---

### Observações

1. **Compartilhar por assembly em tests/**:
   - **CrossAppTaskStoreCompatibility**: o ganho maior e mais simples. Hoje são 10 contêineres e 10 migrações, um por teste. Com IClassFixture ficam 4; com uma fixture por assembly (collection única), 1. Os dados já usam ids novos (Guid) por teste. O risco é `EnabledLlmModels...:59`, que afirma `Equal(10, pairs.Count)` sobre a tabela inteira: segue válido enquanto nenhuma outra classe gravar `EnabledLlmModels` (hoje nenhuma grava). Mover `TheMirrorMigration_...` para fora tira mais 1.
   - **ApiConnectorsRoundTrip**: parece viável. O fixture já foi feito para vários `Build()` (hosts novos) sobre o mesmo banco, com o estado das 2 etapas indexado pela connection string (`Support/IssuerUserFlow.cs:203`) e um Reader com e-mail único por teste (`RoleRoundTripTests.cs:35`). `Indexing`, `ConnectorsToApi` e `ApiIssuerKeys` são acumulativos na fixture; as asserções filtram por id (`.SyncCycle.cs:92`) ou por presença. Conferir antes `IssuerTokenRoundTripTests.cs:63` (presença de `/.well-known/jwks` em `PassedPaths`): com a fixture compartilhada a asserção fica mais fraca, porque o caminho pode ter passado por outra classe. Ganho: 5 contêineres para 1.
   - **InboxOrchestratorRoundTrip**: compartilhar é possível, mas **serializa as 6 classes**: a fixture tem controles mutáveis (`PushGate`, `ChatClientFails`, `ChatClientDelay`, `WorkerCommandTimeoutSeconds`, `ApiIssuerKeys.Closed`), reinicia e duplica o workers, e usa N=1 fixo. Hoje elas rodam em paralelo (sem `xunit.runner.json`, uma collection por classe). Pontos que podem quebrar: a sentinela da Source3 (:114-127) supõe que a fila só tem mensagens deste teste; `ServiceTokenRoundTripTests.cs:59` (`Assert.Single` no pedido de token sobre `InboxToApi` acumulado) continua 1 só enquanto o token em cache não vencer durante a suíte inteira; `IssuerTokenRoundTripTests.cs:53-54` fica mais fraca (presença acumulada). **Alternativa melhor que compartilhar tudo:** separar em 2 fixtures. (a) "emissor" = PG api + PG inbox, sem RabbitMQ nem workers, para IssuerToken, Role e ServiceToken S1/segredo divergente; (b) "ida e volta" com os 3 contêineres para Orphan e SessionSerialization; RoundTrip e ServiceToken S2 ficam em (b) ou vão para (a) com o `ITaskJobPublisher` em memória (C). Hoje são 18 contêineres; com (a) por classe (3×2) e (b) por classe (2×3 ou 4×3) ficam 12-18. Com (a) e (b) por assembly, 5. Pela memória do projeto, suítes em paralelo já derrubaram a VM do Podman, então menos contêineres simultâneos é ganho em si.
2. **apps/inbox — `InboxFactoryFixture` em IClassFixture** custa 12 Postgres com o mesmo schema. Mesmo nas classes A, uma collection por assembly com isolamento por dado é viável, porque os testes já usam canal novo e `UniqueExternalId` por caso. As exceções que contam a tabela inteira (MessageSummary e SessionSummary com janelas de anos disjuntos, `SubjectAuthorization` com `CountChannelsAsync` antes/depois) já foram escritas pensando nisso, mas `SubjectAuthorizationTests:85-92` fica sujeito a corrida se outra classe criar canal em paralelo na mesma base. Isso não está no escopo A/B/C/D; anoto como opção.
3. **`InboxFactoryFixture` constrói o host antes de migrar** (:82-84), ao contrário de Orchestration/Reconciliation (:100-115). Com debounce default de 10 s/2 s, o primeiro sweep costuma vir depois da migração, mas a corrida que a Orchestration documenta (:100-110) vale aqui também. Quem trocar a fixture deve manter a ordem "migra antes".
4. **#61 (DebounceSweepServiceTests)**: o caso `MessagesWithinWindow_...` com 2 SendMessage só aparece com a suíte cheia e pode ser defeito de produção (despacho duplo). A classe é B, mas convém **não trocar o banco antes de discriminar o #61**: um fake sem latência real some com a carga que o reproduz.
5. Itens "A (julgamento)": InboxShutdownUnderKestrelTests (medição de parada). Os 4 critérios explícitos do pedido (xmin, índice parcial, CHECK/jsonb, SQL cru) não decidem esta classe sozinhos; ela é A pelo valor da medição com I/O real.
6. Nenhum teste de apps/inbox usa RabbitMQ, CHECK ou lock (FOR UPDATE/advisory). Os A do inbox vêm de xmin, índice parcial com 23505, jsonb/ToJson e conversão de DateTimeOffset do Npgsql.

### Totais
| Escopo | A | B | C | D | U |
|---|---|---|---|---|---|
| apps/inbox | 8 | 13 | 0 | 5 | 20 |
| tests/ (por classe) | 17 | 0 | 0 | 0 | 0 |
| tests/ (por contêiner RabbitMQ) | 2 necessários | — | 2 só transporte | — | 2 não usados |

# Levantamento das asserções e prazos de relógio real (F4c3, #398)

> **O frontend foi para a F4c4 (#399)** por decisão do dono (19/12/2026). As seções do frontend ficam aqui como ponto de partida dela, e os grupos A3 e B8 não são desta change.

Gerado na proposta, a partir das saídas guardadas em `~/.cache/buteco-agents/` de **01/12/2026 em diante** (fora as rodadas de defeito de guarda): 737 saídas .NET e 24 do frontend. O "maior tempo medido" é a duração do caso dono da linha (limite superior do intervalo, que o `.trx` registra), ou a medida que o próprio caso imprime quando existe. A CPU é o `CPU_Speed_Limit` mínimo das amostras do `-cpu.txt` na janela do caso (frontend: o mínimo da rodada). A folga é `limite ÷ medido`, ou `(limite − piso) ÷ (medido − piso)` quando o intervalo soma um prazo do sistema sob teste (piso).

Grupos (design, D1): **A** entra com correção e guarda; **B** é medido no apply com linha `[prazo]` e entra se a folga medida com CPU baixa ficar abaixo de 5× (medida só com CPU 100 fica registrada assim, sem ser dada como segura para a F4d); **C** fica registrado com a CPU da medida (máximo só com CPU 100, ou sem medida); **D** fica fora com o motivo.

## Prazos da suíte inteira

| Suíte | Prazo | Limite | Maior tempo medido | CPU | Folga | Grupo |
|---|---|---|---|---|---|---|
| `apps/frontend` | `testTimeout` (`vite.config.ts:50`) | 15 s | 15,31 s (`HttpToolOperationCreatePage`, estourou), 7 casos estouraram em dez/2026 | 27 a 32 | < 1× | F4c4 (#399) |
| `apps/frontend` | `asyncUtilTimeout` (`src/test/setup.ts:16`), herdado por todo `waitFor`/`findBy` sem `timeout` | 5 s | sem medida por espera; nenhuma reprovação "Unable to find" em dez/2026 | — | — | F4c4 (#399) |
| `apps/frontend` | `hookTimeout` (padrão do Vitest, não fixado no `vite.config.ts`) | 10 s | sem medida por gancho; nenhuma reprovação | — | — | F4c4 (#399) |
| suítes .NET | timeout padrão de caso ou de coleção do xUnit | nenhum (`xunit.runner.json` do api só fixa `maxParallelThreads: 6`; nenhum `[Fact(Timeout=…)]`) | — | — | — | D |
| suítes .NET | limite por suíte dos roteiros (`scripts/medicao/limites-suite.txt`) | 5× o máximo medido | é do roteiro, não do teste (#393) | — | ≥ 5× | D |
| suítes .NET | esperas de fixture (`TestIssuerTokens.RingLoadTimeout` 20 s, `UserBootstrapFixture.WaitForAsync` 20 s, chaves do emissor nas fixtures do inbox e do connectors pelo `Poll.UntilAsync` 15 s) | 15 a 20 s | sem duração própria no `.trx` (fora do caso) | — | — | **B6** |

## Frontend: arquivos com caso acima de 3 s em dez/2026 (5× abaixo dos 15 s)

| Arquivo | Maior caso | Casos > 3 s | CPU | Grupo |
|---|---|---|---|---|
| `src/features/http-tools/pages/HttpToolOperationCreatePage.test.tsx` | 15.31 s (estourou) | 21 | 27 | F4c4 (#399) |
| `src/features/knowledge-bases/pages/KnowledgeBaseCreatePage.sync.test.tsx` | 15.24 s (estourou) | 19 | 27 | F4c4 (#399) |
| `src/features/mcp-servers/components/McpServerForm.test.tsx` | 15.15 s (estourou) | 47 | 27 | F4c4 (#399) |
| `src/features/http-tools/pages/HttpToolCreatePage.test.tsx` | 15.10 s (estourou) | 5 | 32 | F4c4 (#399) |
| `src/features/http-tools/pages/HttpToolOperationEditPage.test.tsx` | 13.59 s | 22 | 27 | F4c4 (#399) |
| `src/features/users/components/InviteLinkPanel.test.tsx` | 13.38 s | 7 | 27 | F4c4 (#399) |
| `src/features/channels/pages/ChannelCreatePage.test.tsx` | 12.40 s | 5 | 27 | F4c4 (#399) |
| `src/features/http-tools/pages/HttpToolEditPage.test.tsx` | 10.69 s | 8 | 27 | F4c4 (#399) |
| `src/features/models/pages/curationReachesAgentForm.test.tsx` | 10.36 s | 1 | 32 | F4c4 (#399) |
| `src/features/mcp-servers/pages/McpServerEditPage.test.tsx` | 9.28 s | 4 | 32 | F4c4 (#399) |
| `src/features/agents/pages/AgentCreatePage.test.tsx` | 9.17 s | 3 | 32 | F4c4 (#399) |
| `src/features/knowledge-bases/components/KnowledgeBaseForm.test.tsx` | 9.14 s | 10 | 32 | F4c4 (#399) |
| `src/features/channels/components/ChannelForm.test.tsx` | 8.36 s | 2 | 32 | F4c4 (#399) |
| `src/features/agents/components/AgentForm.test.tsx` | 7.57 s | 1 | 32 | F4c4 (#399) |
| `src/features/account/passwordChangeLogout.test.tsx` | 7.30 s | 1 | 32 | F4c4 (#399) |
| `src/features/users/callerPassword.test.tsx` | 7.27 s | 6 | 27 | F4c4 (#399) |
| `src/features/knowledge-bases/pages/KnowledgeBaseCreatePage.test.tsx` | 6.65 s | 3 | 32 | F4c4 (#399) |
| `src/features/mcp-servers/pages/McpServerCreatePage.test.tsx` | 6.54 s | 3 | 32 | F4c4 (#399) |
| `src/features/applications/pages/ApplicationCreatePage.test.tsx` | 6.28 s | 5 | 32 | F4c4 (#399) |
| `src/features/users/components/UserDataCard.test.tsx` | 4.97 s | 3 | 27 | F4c4 (#399) |
| `src/features/auth/loginFlow.integration.test.tsx` | 4.74 s | 2 | 32 | F4c4 (#399) |
| `src/features/users/components/InviteForm.test.tsx` | 4.65 s | 10 | 32 | F4c4 (#399) |
| `src/features/http-tools/components/ParametersTable.test.tsx` | 4.65 s | 1 | 32 | F4c4 (#399) |
| `src/features/channels/pages/ChannelEditPage.test.tsx` | 4.50 s | 3 | 32 | F4c4 (#399) |
| `src/features/agents/pages/AgentEditPage.test.tsx` | 4.42 s | 1 | 32 | F4c4 (#399) |
| `src/app/router.test.tsx` | 3.92 s | 2 | 32 | F4c4 (#399) |
| `src/features/users/components/PasswordResetLinkPanel.test.tsx` | 3.78 s | 1 | 32 | F4c4 (#399) |
| `src/components/layout/AppShell.test.tsx` | 3.59 s | 3 | 27 | F4c4 (#399) |
| `src/features/http-tools/components/BodyTreeEditor.test.tsx` | 3.51 s | 1 | 32 | F4c4 (#399) |
| `src/features/knowledge-bases/components/KnowledgeDocumentModal.test.tsx` | 3.19 s | 1 | 32 | F4c4 (#399) |
| `src/features/agents/components/AgentToolsTab.test.tsx` | 3.10 s | 1 | 32 | F4c4 (#399) |
| `src/features/insights/components/AgentInsightsTab.test.tsx` | 3.10 s | 1 | 32 | F4c4 (#399) |
| `src/features/auth/pages/EntrarPage.test.tsx` | 3.05 s | 1 | 27 | F4c4 (#399) |
| `src/features/account/components/AccountSignInFormsCard.test.tsx` | 3.03 s | 1 | 32 | F4c4 (#399) |
| `src/features/account/components/AccountPasswordCard.test.tsx` | 3.02 s | 1 | 58 | F4c4 (#399) |
| `src/features/http-tools/components/OperationForm.test.tsx` | 3.02 s | 1 | 32 | F4c4 (#399) |

## Asserções e esperas .NET, linha a linha

| Arquivo | Linha | Tipo | Trecho | Limite | Maior tempo medido | CPU | Folga | Grupo | Motivo |
|---|---|---|---|---|---|---|---|---|---|
| `api/Buteco.Api.Tests/HttpTools/HttpToolOperationTestTests.cs` | 291 | espera | :var toolId = await CreateToolAsync(server.BaseUrl, timeout: 30); | 30 s | 0.50 s | 23 | 59.52× | D | folga ≥ 5× (59.5×) |
| `api/Buteco.Api.Tests/HttpTools/HttpToolOperationTestTests.cs` | 298 | tempo decorrido | InfiniteBody_IsCutAtTheLimit_WellBeforeTheDeadline | 15 s | 0.50 s | 23 | 29.76× | D | folga ≥ 5× (29.8×) |
| `api/Buteco.Api.Tests/HttpTools/HttpToolOperationTestTests.cs` | 310 | espera | :var toolId = await CreateToolAsync(server.BaseUrl, timeout: 30); | 30 s | 0.40 s | 23 | 74.26× | D | folga ≥ 5× (74.3×) |
| `api/Buteco.Api.Tests/HttpTools/HttpToolOperationTestTests.cs` | 317 | tempo decorrido | EndlessBinaryBody_IsDiscarded_WithoutBeingRead | 15 s | 0.40 s | 23 | 37.13× | D | folga ≥ 5× (37.1×) |
| `api/Buteco.Api.Tests/HttpTools/HttpToolOperationTestTests.cs` | 330 | espera | :var (_, result, _) = await TestAsync(client, toolId, Request(Operatio | 2 s | 2.38 s | 23 | 0.84× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `api/Buteco.Api.Tests/HttpTools/HttpToolOperationTestTests.cs` | 335 | tempo decorrido | BodyThatTrickles_EndsAtTheDeadline | 12 s (piso 2 s) | 2.38 s | 23 | 26.18× | D | folga ≥ 5× (26.2×) |
| `api/Buteco.Api.Tests/Identity/Federated/FederatedProviderUnreachableTests.cs` | 72 | tempo decorrido | TheStart_WithTheProviderSilent_GivesUpAtTheExplicitTimeout | 13 s (piso 10 s) | 13.08 s | 32 | 0.97× | A1 | entra |
| `api/Buteco.Api.Tests/Identity/IdentityTokenPruneConcurrencyTests.cs` | 37 | tempo decorrido | FourConcurrentCycles_RemoveEachDeadRowOnce_WithoutErrors | 30 s | 4.14 s | 51 | 7.24× | D | folga ≥ 5× (7.2×) |
| `api/Buteco.Api.Tests/Knowledge/KnowledgeDocumentCatalogTests.IndexingDispatch.cs` | 297 | espera | while (factory.IndexingPublisher.PublishedFor(documentId).Count == 0 & | 20 s | 17.30 s | 27 | 1.16× | B1 | medir no apply |
| `api/Buteco.Api.Tests/Knowledge/KnowledgeDocumentCatalogTests.IndexingDispatch.cs` | 297 | tempo decorrido | SweepService_SurvivesAFailedCycle_AndPublishesInALaterOne_WithoutAnyCa | 20 s | 17.30 s | 27 | 1.16× | B1 | medir no apply |
| `api/Buteco.Api.Tests/Knowledge/KnowledgeDocumentCatalogTests.IndexingDispatch.cs` | 362 | tempo decorrido | WriteWithBlockingPublication_RespondsWithinTheDispatchLimit_WithTheReq | 5 s | 22.42 s | 34 | 0.22× | B1 | medir no apply |
| `api/Buteco.Api.Tests/Knowledge/KnowledgeDocumentCatalogTests.IndexingDispatch.cs` | 433 | tempo decorrido | AfterAFailedDispatch_FollowingWritesSkipIt_OneAttemptForFiveWrites_And | 2 s | 19.03 s | 37 | 0.11× | B1 | medir no apply |
| `api/Buteco.Api.Tests/KnowledgeSync/ConnectorsFolderClientTests.cs` | 135 | espera | :timeout: TimeSpan.FromMilliseconds(100)); | 0.1 s | 1.64 s | 65 | 0.06× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `api/Buteco.Api.Tests/KnowledgeSync/ConnectorsFolderClientTests.cs` | 230 | espera | Timeout = timeout ?? TimeSpan.FromSeconds(30), | 30 s | 1.64 s | 65 | 18.27× | D | folga ≥ 5× (18.3×) |
| `api/Buteco.Api.Tests/McpOAuthTokenClientTests.cs` | 134 | espera | var result = await pending.WaitAsync(TimeSpan.FromSeconds(10)); | 10 s | 0.03 s | 23 | 333.33× | D | folga ≥ 5× (333.3×) |
| `api/Buteco.Api.Tests/McpSavedCredentialRawSocketTests.cs` | 95 | espera | timeout.CancelAfter(TimeSpan.FromSeconds(5)); | 5 s | 1.01 s | 48 | 4.95× | B7 | folga 5.0× pela duração do caso, com CPU 48: medir no apply |
| `api/Buteco.Api.Tests/Providers/VendorModelsEndpointTests.cs` | 319 | tempo decorrido | AVendorThatNeverAnswers_Is503_WithinTheBudget_AndWithoutVendorStatus | 40 s (piso 30 s) | 15.28 s | 60 | 10000.00× | D | folga ≥ 5× (10000.0×) |
| `api/Buteco.Api.Tests/ServiceTokenDelegatingHandlerTests.cs` | 117 | espera | Assert.True(await _arrived.WaitAsync(TimeSpan.FromSeconds(10))); | 10 s | 0.50 s | 65 | 20.12× | D | folga ≥ 5× (20.1×) |
| `api/Buteco.Api.Tests/SharedPostgresServerTests.cs` | 87 | espera | await UntilAsync(async () => await LockWaits.AdvisoryWaitersAsync(obse | 15 s | 1.05 s | 44 | 14.31× | D | folga ≥ 5× (14.3×) |
| `api/Buteco.Api.Tests/SharedPostgresServerTests.cs` | 113 | espera | await UntilAsync(async () => await LockWaits.BlockedBackendsAsync(obse | 15 s | 8.65 s | 100 | 1.73× | C | máximo só com CPU 100 (1.7× pela duração do caso); suíte curta, larga com CPU 100 |
| `api/Buteco.Api.Tests/SharedPostgresServerTests.cs` | 136 | espera | await ((IAsyncLifetime)host).InitializeAsync().WaitAsync(TimeSpan.From | 60 s | 18.32 s | 41 | 3.28× | B7 | folga 3.3× pela duração do caso, com CPU 41: medir no apply |
| `api/Buteco.Api.Tests/Support/FakeConnectorsHttpMessageHandler.cs` | 138 | espera | await barrier.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationTok | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `api/Buteco.Api.Tests/Support/TestIssuerTokens.cs` | 55 | espera | private static readonly TimeSpan RingLoadTimeout = TimeSpan.FromSecond | 20 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `api/Buteco.Api.Tests/Support/UserBootstrapFixture.cs` | 41 | espera | var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(20)) | 20 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `api/Buteco.Api.Tests/Users/AccessLinks/PasswordResetLinkCommandTests.cs` | 87 | tempo decorrido | Issued_ExitsZero_PrintsTheLinkOnce_AndTheEffectIsTheRoutes | 60 s | 26.28 s | 23 | 2.28× | B3 | medir no apply |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 44 | espera | await Poll.UntilAsync(() => issuer.DiscoveryRequests >= 1, "a primeira | 15 s | 1.83 s | 100 | 8.19× | D | folga ≥ 5× (8.2×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 78 | espera | await Poll.UntilAsync(() => issuer.Requests.Count >= 3, "a renovação p | 15 s | 1.53 s | 100 | 9.78× | D | folga ≥ 5× (9.8×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 91 | espera | await Poll.UntilAsync(() => issuer.DiscoveryRequests == 1, "a primeira | 15 s | 2.48 s | 100 | 6.06× | D | folga ≥ 5× (6.1×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 113 | espera | await Poll.UntilAsync(async () => (await client.GetAsync(OperatorRoute | 15 s | 3.20 s | 100 | 4.69× | C | máximo só com CPU 100 (4.7× pela duração do caso); suíte curta, larga com CPU 100 |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 128 | espera | await Poll.UntilAsync(() => issuer.JwksRequests == jwksBefore + 1, "o  | 15 s | 2.46 s | 100 | 6.09× | D | folga ≥ 5× (6.1×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 154 | espera | await Poll.UntilAsync(async () => (await newClient.GetAsync(OperatorRo | 15 s | 2.27 s | 100 | 6.60× | D | folga ≥ 5× (6.6×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 161 | espera | await Poll.UntilAsync(() => issuer.JwksRequests > jwksBefore, "a renov | 15 s | 2.27 s | 100 | 6.60× | D | folga ≥ 5× (6.6×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 162 | espera | await Poll.UntilAsync(async () => (await oldClient.GetAsync(OperatorRo | 15 s | 2.27 s | 100 | 6.60× | D | folga ≥ 5× (6.6×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysLifecycleTests.cs` | 174 | espera | await Poll.UntilAsync(() => issuer.DiscoveryRequests >= 1, "a primeira | 15 s | 0.71 s | 100 | 21.07× | D | folga ≥ 5× (21.1×) |
| `connectors/Buteco.Connectors.Tests/IssuerKeysRetrieverTests.cs` | 124 | espera | await Poll.UntilAsync(() => manager.Calls == 1, "a primeira tentativa  | 15 s | 1.59 s | 100 | 9.46× | A2 | entra: gêmeo do caso da #371 no connectors, mesma estrutura |
| `connectors/Buteco.Connectors.Tests/IssuerKeysRetrieverTests.cs` | 145 | espera | await Poll.UntilAsync(() => manager.Calls == expectedCalls, $"esperava | 15 s | 1.59 s | 100 | 9.46× | A2 | entra: gêmeo do caso da #371 no connectors, mesma estrutura |
| `connectors/Buteco.Connectors.Tests/SecretLeakTests.cs` | 58 | espera | await recorded.Task.WaitAsync(TimeSpan.FromSeconds(30)); | 30 s | 1.94 s | 100 | 15.50× | D | folga ≥ 5× (15.5×) |
| `connectors/Buteco.Connectors.Tests/SecretLeakTests.cs` | 106 | espera | await Poll.UntilAsync( | 15 s | 2.74 s | 100 | 5.47× | D | folga ≥ 5× (5.5×) |
| `connectors/Buteco.Connectors.Tests/ServiceAccessTokenSourceTests.cs` | 122 | espera | var source = NewSource(new ServiceAccessTokenSchedule { RequestTimeout | 0.3 s | 0.55 s | 100 | 0.54× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `connectors/Buteco.Connectors.Tests/ServiceTokenDelegatingHandlerTests.cs` | 110 | espera | Assert.True(await _arrived.WaitAsync(TimeSpan.FromSeconds(10))); | 10 s | 0.35 s | 100 | 28.57× | D | folga ≥ 5× (28.6×) |
| `connectors/Buteco.Connectors.Tests/Support/ConnectorsFactory.cs` | 152 | espera | await Poll.UntilAsync(() => state.Obtained, "as chaves do emissor não  | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `connectors/Buteco.Connectors.Tests/Support/ConnectorsFactory.cs` | 160 | espera | var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(15)) | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `connectors/Buteco.Connectors.Tests/Support/ConnectorsFactory.cs` | 174 | espera | var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(15)) | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `connectors/Buteco.Connectors.Tests/Support/FakeTokenEndpoint.cs` | 63 | espera | if (!await _arrived.WaitAsync(TimeSpan.FromSeconds(10))) | 10 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `connectors/Buteco.Connectors.Tests/SyncEndpointsTests.cs` | 154 | espera | await WaitUntilAsync(() => inProgress.TryStart(knowledgeBase.Id)); | 30 s | 1.23 s | 100 | 24.41× | D | folga ≥ 5× (24.4×) |
| `inbox/Buteco.Inbox.Tests/DebounceMessageInstantTests.cs` | 47 | espera | await PollUntilAsync(() => Task.FromResult(a2AClientFactory.Requests.C | 5 s | 0.91 s | 100 | 5.48× | D | folga ≥ 5× (5.5×) |
| `inbox/Buteco.Inbox.Tests/DebounceMessageInstantTests.cs` | 76 | espera | await PollUntilAsync(() => Task.FromResult(a2AClientFactory.Requests.C | 5 s | 2.54 s | 100 | 1.97× | C | máximo só com CPU 100 (2.0× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceRestartAndConcurrencyTests.cs` | 45 | espera | await PollUntilAsync( | 5 s | 3.66 s | 69 | 1.37× | B7 | folga 1.4× pela duração do caso, com CPU 69: medir no apply |
| `inbox/Buteco.Inbox.Tests/DebounceRestartAndConcurrencyTests.cs` | 92 | espera | await PollUntilAsync( | 5 s | 1.80 s | 100 | 2.78× | C | máximo só com CPU 100 (2.8× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceSessionSerializationTests.cs` | 37 | espera | private static readonly TimeSpan ReceiveDeadline = TimeSpan.FromSecond | 10 s | 4.37 s | 100 | 2.29× | C | máximo só com CPU 100 (2.3× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceSessionSerializationTests.cs` | 64 | espera | var first = await PollUntilAsync( | 5 s | 4.37 s | 100 | 1.15× | C | máximo só com CPU 100 (1.1× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceSessionSerializationTests.cs` | 112 | espera | await PollUntilAsync( | 5 s | 2.18 s | 100 | 2.29× | C | máximo só com CPU 100 (2.3× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceSweepServiceTests.cs` | 119 | espera | var first = await PollUntilAsync( | 3 s | 1.44 s | 100 | 2.08× | C | máximo só com CPU 100 (2.1× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceSweepServiceTests.cs` | 153 | espera | await PollUntilAsync( | 3 s | 0.70 s | 100 | 4.27× | C | máximo só com CPU 100 (4.3× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceSweepServiceTests.cs` | 234 | espera | var pendingDispatch = await PollUntilAsync( | 5 s | 1.01 s | 90 | 4.95× | B7 | folga 5.0× pela duração do caso, com CPU 90: medir no apply |
| `inbox/Buteco.Inbox.Tests/DebounceSweepServiceTests.cs` | 349 | espera | var pendingDispatchA = await PollUntilAsync( | 3 s | 1.40 s | 100 | 2.15× | C | máximo só com CPU 100 (2.2× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DebounceSweepServiceTests.cs` | 443 | espera | await PollUntilAsync( | — | 2.51 s | 100 | — | C | limite passado por variável de outro método; sem folga calculada |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 56 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 10 s | 0.43 s | 100 | 23.26× | D | folga ≥ 5× (23.3×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 72 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 10 s | 0.28 s | 58 | 35.97× | D | folga ≥ 5× (36.0×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 88 | espera | await WaitUntilAsync(() => Task.FromResult(GetTaskCalls(row.TaskId!) > | 10 s | 3.37 s | 51 | 2.97× | B7 | folga 3.0× pela duração do caso, com CPU 51: medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 89 | tempo decorrido | Tracked_TerminalWithinGrace_IsNotTouched_UntilTheGracePasses | 3 s | 3.37 s | 51 | 0.89× | B2 | medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 93 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 10 s | 3.37 s | 51 | 2.97× | B7 | folga 3.0× pela duração do caso, com CPU 51: medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 104 | espera | await WaitUntilAsync(() => Task.FromResult(GetTaskCalls(row.TaskId!) > | 10 s | 0.68 s | 100 | 14.64× | D | folga ≥ 5× (14.6×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 122 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(completed.Ses | 10 s | 0.62 s | 100 | 16.10× | D | folga ≥ 5× (16.1×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 123 | espera | await WaitUntilAsync(() => Task.FromResult(GetTaskCalls(notFound.TaskI | 10 s | 0.62 s | 100 | 16.10× | D | folga ≥ 5× (16.1×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 144 | espera | var firstSeen = await firstCall.Task.WaitAsync(TimeSpan.FromSeconds(10 | 10 s | 3.38 s | 44 | 2.96× | B7 | folga 3.0× pela duração do caso, com CPU 44: medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 145 | espera | await WaitUntilAsync(() => Task.FromResult(GetTaskCalls(row.TaskId!) > | 10 s | 3.38 s | 44 | 2.96× | B7 | folga 3.0× pela duração do caso, com CPU 44: medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 149 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 10 s | 3.38 s | 44 | 2.96× | B7 | folga 3.0× pela duração do caso, com CPU 44: medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 162 | espera | await _factory.GatedSender.Entered.Task.WaitAsync(TimeSpan.FromSeconds | 10 s | 0.75 s | 90 | 13.32× | D | folga ≥ 5× (13.3×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 171 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 10 s | 0.75 s | 90 | 13.32× | D | folga ≥ 5× (13.3×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 195 | espera | await bothAsked.Task.WaitAsync(TimeSpan.FromSeconds(10), token); | 10 s | 1.78 s | 34 | 5.61× | D | folga ≥ 5× (5.6×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 208 | espera | await _factory.GatedSender.Entered.Task.WaitAsync(TimeSpan.FromSeconds | 15 s | 1.78 s | 34 | 8.42× | D | folga ≥ 5× (8.4×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 211 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 15 s | 1.78 s | 34 | 8.42× | D | folga ≥ 5× (8.4×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 231 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 10 s | 0.31 s | 95 | 32.05× | D | folga ≥ 5× (32.1×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 286 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(row.SessionId | 10 s | 1.66 s | 69 | 6.04× | D | folga ≥ 5× (6.0×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 323 | espera | await WaitUntilAsync(async () => DeliveredTo(externalId).Count == 1 && | 15 s | 3.59 s | 100 | 4.18× | C | máximo só com CPU 100 (4.2× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 336 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(sessionId) is | 15 s | 4.39 s | 41 | 3.42× | B7 | folga 3.4× pela duração do caso, com CPU 41: medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 352 | espera | await WaitUntilAsync(() => Task.FromResult(DeliveredTo(externalId).Cou | 10 s | 0.45 s | 41 | 22.47× | D | folga ≥ 5× (22.5×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 363 | espera | await WaitUntilAsync(() => Task.FromResult(DeliveredTo(externalId).Cou | 10 s | 0.76 s | 100 | 13.11× | D | folga ≥ 5× (13.1×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 374 | espera | await WaitUntilAsync(() => Task.FromResult(DeliveredTo(externalId).Cou | 15 s | 1.73 s | 100 | 8.68× | D | folga ≥ 5× (8.7×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 388 | espera | await WaitUntilAsync(async () => (await FindDispatchAsync(sessionId))? | 10 s | 1.14 s | 100 | 8.79× | D | folga ≥ 5× (8.8×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 401 | espera | await WaitUntilAsync(async () => | 10 s | 0.64 s | 100 | 15.55× | D | folga ≥ 5× (15.6×) |
| `inbox/Buteco.Inbox.Tests/DispatchReconciliationTests.cs` | 414 | espera | await WaitUntilAsync(async () => await FindDispatchAsync(sessionId) is | 10 s | 1.73 s | 100 | 5.79× | D | folga ≥ 5× (5.8×) |
| `inbox/Buteco.Inbox.Tests/DispatchShutdownTests.cs` | 49 | espera | await entered.Task.WaitAsync(TimeSpan.FromSeconds(10)); | 10 s | 10.76 s | 100 | 0.93× | B4 | medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchShutdownTests.cs` | 56 | tempo decorrido | Source1_InboxStopsWithApiNotResponding_StopIsBoundedByTheUnitDeadline | 10 s | 10.76 s | 100 | 0.93× | B4 | medir no apply |
| `inbox/Buteco.Inbox.Tests/DispatchShutdownTests.cs` | 84 | espera | await entered.Task.WaitAsync(TimeSpan.FromSeconds(10)); | 10 s | 1.81 s | 100 | 5.52× | D | folga ≥ 5× (5.5×) |
| `inbox/Buteco.Inbox.Tests/DispatchShutdownTests.cs` | 95 | tempo decorrido | Source1_InboxStopsWithSendMessageInFlight_StopWaitsAndTaskIdIsRecorded | 10 s | 1.81 s | 100 | 5.52× | D | folga ≥ 5× (5.5×) |
| `inbox/Buteco.Inbox.Tests/FixtureIssuerKeysWaitTests.cs` | 40 | espera | var failure = await Record.ExceptionAsync(() => lifetime.InitializeAsy | 60 s | 17.94 s | 30 | 3.34× | B7 | folga 3.3× pela duração do caso, com CPU 30: medir no apply |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 63 | espera | await sender.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15)); | 15 s | 7.03 s | 41 | 2.13× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 70 | tempo decorrido | PendingThatMaturesWhileKestrelWaits_IsNotClaimed_AndStopFitsTheGracePe | 10 s | 6.09 s (impressa) | 41 | 1.64× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 88 | espera | await sender.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15)); | 15 s | 3.14 s | 100 | 4.78× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 93 | tempo decorrido | ReconciliationDeliveryInFlight_WithinTheDeadline_IsAwaited_AndTheRowIs | 10 s | 2.76 s (impressa) | 100 | 3.63× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 110 | espera | await sender.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15)); | 15 s | 9.34 s | 100 | 1.61× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 115 | tempo decorrido | ReconciliationDeliveryInFlight_BeyondTheDeadline_IsCancelled_AndTheRow | 10 s | 8.25 s (impressa) | 100 | 1.21× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 153 | espera | await WaitUntilAsync(() => sender.EnteredCount >= 1, TimeSpan.FromSeco | 15 s | 7.16 s | 100 | 2.10× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 155 | espera | await WaitUntilAsync(() => sender.EnteredCount >= 2, TimeSpan.FromSeco | 15 s | 7.16 s | 100 | 2.10× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 157 | espera | await sendEntered.Task.WaitAsync(TimeSpan.FromSeconds(15)); | 15 s | 7.16 s | 100 | 2.10× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/InboxShutdownUnderKestrelTests.cs` | 163 | tempo decorrido | ThreeWorksInFlight_StopFitsTheGracePeriod | 10 s | 3.81 s (impressa) | 100 | 2.63× | B5 | medir; limite é requisito (grace do compose) |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 44 | espera | await Poll.UntilAsync(() => issuer.DiscoveryRequests >= 1, "a primeira | 15 s | 2.12 s | 51 | 7.07× | D | folga ≥ 5× (7.1×) |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 78 | espera | await Poll.UntilAsync(() => issuer.Requests.Count >= 3, "a renovação p | 15 s | 2.33 s | 100 | 6.43× | D | folga ≥ 5× (6.4×) |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 93 | espera | await Poll.UntilAsync(() => issuer.DiscoveryRequests == 1, "a primeira | 15 s | 1.98 s | 100 | 7.57× | D | folga ≥ 5× (7.6×) |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 115 | espera | await Poll.UntilAsync(async () => (await client.GetAsync("/channels")) | 15 s | 2.12 s | 100 | 7.06× | D | folga ≥ 5× (7.1×) |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 130 | espera | await Poll.UntilAsync(() => issuer.JwksRequests == jwksBefore + 1, "o  | 15 s | 3.24 s | 100 | 4.63× | C | máximo só com CPU 100 (4.6× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 156 | espera | await Poll.UntilAsync(async () => (await newClient.GetAsync("/channels | 15 s | 3.13 s | 100 | 4.79× | C | máximo só com CPU 100 (4.8× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 163 | espera | await Poll.UntilAsync(() => issuer.JwksRequests > jwksBefore, "a renov | 15 s | 3.13 s | 100 | 4.79× | C | máximo só com CPU 100 (4.8× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 164 | espera | await Poll.UntilAsync(async () => (await oldClient.GetAsync("/channels | 15 s | 3.13 s | 100 | 4.79× | C | máximo só com CPU 100 (4.8× pela duração do caso); suíte curta, larga com CPU 100 |
| `inbox/Buteco.Inbox.Tests/IssuerKeysLifecycleTests.cs` | 176 | espera | await Poll.UntilAsync(() => issuer.DiscoveryRequests >= 1, "a primeira | 15 s | 1.51 s | 100 | 9.91× | D | folga ≥ 5× (9.9×) |
| `inbox/Buteco.Inbox.Tests/IssuerKeysRetrieverTests.cs` | 127 | espera | await Poll.UntilAsync(() => manager.Calls == 1, "a primeira tentativa  | 15 s | 15.38 s | 100 | 0.98× | A2 | entra |
| `inbox/Buteco.Inbox.Tests/IssuerKeysRetrieverTests.cs` | 145 | espera | await Poll.UntilAsync(() => manager.Calls == expectedCalls, $"esperava | 15 s | 15.38 s | 100 | 0.98× | A2 | entra |
| `inbox/Buteco.Inbox.Tests/ServiceAccessTokenSourceTests.cs` | 123 | espera | var source = NewSource(new ServiceAccessTokenSchedule { RequestTimeout | 0.3 s | 0.49 s | 100 | 0.62× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `inbox/Buteco.Inbox.Tests/ServiceTokenDelegatingHandlerTests.cs` | 108 | espera | Assert.True(await _arrived.WaitAsync(TimeSpan.FromSeconds(10))); | 10 s | 0.21 s | 100 | 48.08× | D | folga ≥ 5× (48.1×) |
| `inbox/Buteco.Inbox.Tests/Support/FakeTokenEndpoint.cs` | 63 | espera | if (!await _arrived.WaitAsync(TimeSpan.FromSeconds(10))) | 10 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `inbox/Buteco.Inbox.Tests/Support/IssuerTokenFactory.cs` | 87 | espera | await Poll.UntilAsync(() => state.Obtained, "as chaves do emissor não  | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `inbox/Buteco.Inbox.Tests/Support/IssuerTokenFactory.cs` | 95 | espera | var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(15)) | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `inbox/Buteco.Inbox.Tests/Support/IssuerTokenFactory.cs` | 109 | espera | var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(15)) | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `inbox/Buteco.Inbox.Tests/Support/TestAuthentication.cs` | 47 | espera | return Poll.UntilAsync(() => state.Obtained, "as chaves do emissor de  | 15 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `workers/Buteco.Workers.Tests/AgentDelegationConcurrencyTests.cs` | 248 | espera | var shortTimeout = TimeSpan.FromSeconds(3); | 3 s | 3.41 s | 60 | 0.88× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `workers/Buteco.Workers.Tests/AgentDelegationConcurrencyTests.cs` | 285 | tempo decorrido | SingleInstance_DelegationTimesOutGracefully_DoesNotHangOrFailSourceTas | 30 s (piso 3 s) | 3.41 s | 60 | 65.53× | D | folga ≥ 5× (65.5×) |
| `workers/Buteco.Workers.Tests/AgentDelegationConcurrencyTests.cs` | 645 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 7.97 s | 100 | 0.63× | C | máximo só com CPU 100; reprovações são da #329 |
| `workers/Buteco.Workers.Tests/AgentDelegationExecutionTests.cs` | 857 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 8.03 s | 100 | 0.62× | C | máximo só com CPU 100; reprovações são da #329 |
| `workers/Buteco.Workers.Tests/Agents/AgentToolNamespaceTests.cs` | 678 | espera | options.Timeout = TimeSpan.FromSeconds(5); | 5 s | 7.64 s | 100 | 0.65× | C | máximo só com CPU 100 (0.7× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/Agents/AgentToolNamespaceTests.cs` | 684 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 7.64 s | 100 | 0.65× | C | máximo só com CPU 100 (0.7× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/ChannelContextMessageTests.cs` | 240 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 0.86 s | 100 | 5.79× | D | folga ≥ 5× (5.8×) |
| `workers/Buteco.Workers.Tests/ConversationContextLockFailureTests.cs` | 429 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 16.06 s | 100 | 0.31× | C | máximo só com CPU 100 (0.3× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/ConversationHistoryTests.cs` | 346 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 37.91 s | 100 | 0.13× | C | máximo só com CPU 100 (0.1× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/Diagnostics/NonTerminalTaskDetectorTests.cs` | 235 | espera | await PollUntilAsync(() => CountLogged(logs, "Falha ao varrer tasks nã | 5 s | 0.84 s | 25 | 5.97× | D | folga ≥ 5× (6.0×) |
| `workers/Buteco.Workers.Tests/Diagnostics/NonTerminalTaskDetectorTests.cs` | 286 | espera | builder.Services.Configure<AgentDelegationToolOptions>(options => opti | 120 s | 1.62 s | 25 | 73.94× | D | folga ≥ 5× (73.9×) |
| `workers/Buteco.Workers.Tests/HistorySummarizationTests.cs` | 745 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 22.88 s | 100 | 0.22× | C | máximo só com CPU 100 (0.2× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/Http/OutboundConnectTimeoutTests.cs` | 47 | tempo decorrido | OpenAiChat_WhenConnectionNeverCompletes_FailsWithConnectTimeoutWithinT | 30 s (piso 20 s) | 20.33 s | 100 | 30.03× | D | folga ≥ 5× (30.0×) |
| `workers/Buteco.Workers.Tests/Http/OutboundConnectTimeoutTests.cs` | 68 | tempo decorrido | OpenAiEmbedding_WhenConnectionNeverCompletes_FailsWithConnectTimeoutWi | 30 s (piso 20 s) | 20.98 s | 100 | 10.21× | D | folga ≥ 5× (10.2×) |
| `workers/Buteco.Workers.Tests/Http/OutboundConnectTimeoutTests.cs` | 109 | tempo decorrido | Anthropic_WhenConnectionNeverCompletes_FailsWithConnectTimeout | 10 s (piso 5 s) | 5.21 s | 100 | 23.36× | D | folga ≥ 5× (23.4×) |
| `workers/Buteco.Workers.Tests/Http/OutboundConnectTimeoutTests.cs` | 123 | tempo decorrido | Gemini_WhenConnectionNeverCompletes_FailsWithConnectTimeout | 10 s (piso 5 s) | 5.47 s | 62 | 10.53× | D | folga ≥ 5× (10.5×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolInvocationTests.cs` | 51 | espera | var task = await _harness.RunAsync(host, agentId).WaitAsync(TimeSpan.F | 45 s | 5.24 s | 100 | 8.59× | D | folga ≥ 5× (8.6×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolInvocationTests.cs` | 345 | espera | :var (agentId, _) = await SeedAsync(silent.Url, "buscar", timeout: 30) | 30 s | 5.24 s | 100 | 5.73× | D | folga ≥ 5× (5.7×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolInvocationTests.cs` | 352 | tempo decorrido | TlsThatNeverCompletes_EndsWithinTheConnectTimeout_AsANetworkFailure | 20 s | 5.24 s | 100 | 3.82× | C | máximo só com CPU 100 (3.8× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 38 | espera | var task = await _harness.RunAsync(host, agentId).WaitAsync(TimeSpan.F | 45 s | 2.36 s | 100 | 19.06× | D | folga ≥ 5× (19.1×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 66 | espera | :var agentId = await SeedAsync(server.BaseUrl, timeout: 30, responseMa | 30 s | 0.23 s | 37 | 131.00× | D | folga ≥ 5× (131.0×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 73 | tempo decorrido | InfiniteBody_IsCutAtTheLimit_WellBeforeTheDeadline | 15 s | 0.23 s | 37 | 65.50× | D | folga ≥ 5× (65.5×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 93 | espera | :var agentId = await SeedAsync(server.BaseUrl, timeout: 2); | 2 s | 2.26 s | 37 | 0.89× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 100 | tempo decorrido | BodyThatTricklesForever_EndsAtTheDeadline_WithoutAnyPartOfTheBody | 12 s (piso 2 s) | 2.26 s | 37 | 38.61× | D | folga ≥ 5× (38.6×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 110 | espera | :var agentId = await SeedAsync(server.BaseUrl, timeout: 2); | 2 s | 2.36 s | 100 | 0.85× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 126 | espera | var firstTask = await first.WaitAsync(TimeSpan.FromSeconds(45)); | 45 s | 2.36 s | 100 | 19.06× | D | folga ≥ 5× (19.1×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 127 | espera | var secondTask = await second.WaitAsync(TimeSpan.FromSeconds(45)); | 45 s | 2.36 s | 100 | 19.06× | D | folga ≥ 5× (19.1×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolResponseTests.cs` | 130 | tempo decorrido | ServerThatNeverResponds_ReleasesTheContextLockWithinTheDeadline | 8 s (piso 2 s) | 2.36 s | 100 | 16.62× | D | folga ≥ 5× (16.6×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolSetResolverTests.cs` | 196 | espera | :"timeout" => await _harness.SeedToolAsync(BaseUrl, timeout: 31), | 31 s | 0.78 s | — | 39.79× | D | folga ≥ 5× (39.8×) |
| `workers/Buteco.Workers.Tests/HttpTools/HttpToolSetResolverTests.cs` | 270 | espera | :_ => await BindAsync(agentId, toolId, functionName, timeout: 0), | 0 s | 0.59 s | — | 0.00× | D | prazo do sistema sob teste que o caso espera vencer: a lentidão não reprova |
| `workers/Buteco.Workers.Tests/HttpTools/Support/HttpToolHarness.cs` | 392 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |
| `workers/Buteco.Workers.Tests/Knowledge/KnowledgeToolExecutionEndToEndTests.cs` | 252 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 8.86 s | 100 | 0.56× | C | máximo só com CPU 100 (0.6× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/Mcp/McpOAuthTokenCacheTests.cs` | 174 | espera | var other = await GetAsync(cache, McpServerStub.OAuth(tokenUrl: "https | 5 s | 0.02 s | 100 | 208.33× | D | folga ≥ 5× (208.3×) |
| `workers/Buteco.Workers.Tests/Mcp/McpOAuthTokenClientTests.cs` | 140 | espera | var failure = await Assert.ThrowsAsync<OAuthTokenException>(() => pend | 10 s | 0.11 s | — | 89.29× | D | folga ≥ 5× (89.3×) |
| `workers/Buteco.Workers.Tests/Mcp/McpToolExecutionEndToEndTests.cs` | 521 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 8.88 s | 100 | 0.56× | C | máximo só com CPU 100 (0.6× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/Mcp/McpToolSetResolverOAuthTests.cs` | 108 | espera | await using var toolSet = await resolving.WaitAsync(TimeSpan.FromSecon | 20 s | 1.00 s | 100 | 19.94× | D | folga ≥ 5× (19.9×) |
| `workers/Buteco.Workers.Tests/Mcp/McpToolSetResolverTests.cs` | 286 | tempo decorrido | ResolveAsync_ServerWhoseConnectionNeverCompletes_IsExcludedWithinTheCo | 30 s | 15.04 s | 100 | 1.99× | C | máximo só com CPU 100 (2.0× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/Messaging/TaskJobConsumerConcurrencyTests.cs` | 226 | tempo decorrido | StopAsync_WithTwoExecutionsInFlight_ReturnsPromptly_RequeuesBothJobs_A | 10 s | 2.81 s | 100 | 3.55× | C | máximo só com CPU 100 (3.6× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/TaskJobConsumerTests.cs` | 536 | espera | await PollUntilAsync(() => MetricsWriteFailureLogged(logs, taskId)); | 15 s | 0.45 s | 100 | 33.71× | D | folga ≥ 5× (33.7×) |
| `workers/Buteco.Workers.Tests/TaskJobConsumerTests.cs` | 707 | tempo decorrido | StopAsync_WithProviderCallInFlight_ReturnsWithoutWaitingForCloseTimeou | 10 s | 0.46 s | 100 | 21.98× | D | folga ≥ 5× (22.0×) |
| `workers/Buteco.Workers.Tests/TaskJobConsumerTests.cs` | 772 | tempo decorrido | StopAsync_WithToolCallInFlight_ReturnsPromptly_AndDoesNotContinueTheRu | 10 s | 0.31 s | 48 | 32.36× | D | folga ≥ 5× (32.4×) |
| `workers/Buteco.Workers.Tests/TaskJobConsumerTests.cs` | 913 | espera | await entered.Task.WaitAsync(TimeSpan.FromSeconds(30)); | 30 s | 7.73 s | 100 | 3.88× | C | máximo só com CPU 100 (3.9× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/TaskJobConsumerTests.cs` | 1104 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 0.68 s | 48 | 7.36× | D | folga ≥ 5× (7.4×) |
| `workers/Buteco.Workers.Tests/TaskJobConsumerTests.cs` | 1169 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 0.46 s | 60 | 10.85× | D | folga ≥ 5× (10.8×) |
| `workers/Buteco.Workers.Tests/TaskJobConsumerTests.cs` | 1215 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 0.72 s | 48 | 6.92× | D | folga ≥ 5× (6.9×) |
| `workers/Buteco.Workers.Tests/TemporalContextMessageInstantTests.cs` | 184 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 17.52 s | 100 | 0.29× | C | máximo só com CPU 100 (0.3× pela duração do caso); suíte curta, larga com CPU 100 |
| `workers/Buteco.Workers.Tests/WorkerSharedPostgresTests.cs` | 125 | espera | options.UseButecoAgentsNpgsql($"{b.ConnectionString};Command Timeout=3 | — | 1.38 s | 100 | — | C | limite passado por variável de outro método; sem folga calculada |
| `workers/Buteco.Workers.Tests/WorkerTests.cs` | 45 | espera | .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5 | 5 s | 16.30 s | 100 | 0.31× | C | máximo só com CPU 100 (0.3× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/ApiConnectorsRoundTrip.Tests/IssuerTokenRoundTripTests.cs` | 117 | espera | var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30); | 30 s | 7.58 s | 100 | 3.96× | C | máximo só com CPU 100 (4.0× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/ApiConnectorsRoundTrip.Tests/ServiceAccessTokenRoundTripTests.cs` | 48 | espera | var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30); | 30 s | 5.67 s | 100 | 5.29× | D | folga ≥ 5× (5.3×) |
| `tests/InboxOrchestratorRoundTrip.Tests/IssuerTokenRoundTripTests.cs` | 77 | espera | var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30); | 30 s | 5.71 s | 41 | 5.26× | D | folga ≥ 5× (5.3×) |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 33 | espera | private static readonly TimeSpan ReconciliationTimeout = TimeSpan.From | 15 s | 21.29 s | 100 | 0.70× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 46 | espera | await PollUntilAsync(() => HasPendingDispatchAsync(channelId, external | 15 s | 15.20 s | 100 | 0.99× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 73 | espera | await PollUntilAsync(() => HasPendingDispatchAsync(channelId, external | 20 s | 21.29 s | 100 | 0.94× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 98 | espera | await fixture.PushGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(20) | 20 s | 20.12 s | 100 | 0.99× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 122 | espera | var sentinelOutbound = await PollUntilAsync( | 20 s | 20.12 s | 100 | 0.99× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 127 | espera | await PollUntilAsync(() => HasPendingDispatchAsync(sentinelChannelId,  | 20 s | 20.12 s | 100 | 0.99× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 129 | espera | await PollUntilAsync(() => HasPendingDispatchAsync(channelId, external | 15 s | 20.12 s | 100 | 0.75× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 147 | espera | await PollUntilAsync(() => HasPendingDispatchAsync(channelId, external | 15 s | 15.18 s | 100 | 0.99× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/OrphanDispatchRoundTripTests.cs` | 172 | espera | await PollUntilAsync(() => HasPendingDispatchAsync(channelId, external | 20 s | 20.93 s | 100 | 0.96× | D | reprovações com CPU 100: #176, não é relógio |
| `tests/InboxOrchestratorRoundTrip.Tests/RoleRoundTripTests.cs` | 111 | espera | var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30); | 30 s | 6.34 s | 41 | 4.73× | B7 | folga 4.7× pela duração do caso, com CPU 41: medir no apply |
| `tests/InboxOrchestratorRoundTrip.Tests/RoundTripTests.cs` | 62 | espera | await PollUntilAsync( | 20 s | 2.92 s | 100 | 6.86× | D | folga ≥ 5× (6.9×) |
| `tests/InboxOrchestratorRoundTrip.Tests/RoundTripTests.cs` | 124 | espera | await PollUntilAsync( | 20 s | 19.88 s | 100 | 1.01× | C | máximo só com CPU 100 (1.0× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/InboxOrchestratorRoundTrip.Tests/RoundTripTests.cs` | 164 | espera | await PollUntilAsync( | 20 s | 1.67 s | 100 | 11.96× | D | folga ≥ 5× (12.0×) |
| `tests/InboxOrchestratorRoundTrip.Tests/RoundTripTests.cs` | 209 | espera | await PollUntilAsync( | 20 s | 1.66 s | 100 | 12.07× | D | folga ≥ 5× (12.1×) |
| `tests/InboxOrchestratorRoundTrip.Tests/ServiceTokenRoundTripTests.cs` | 209 | espera | var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30); | 30 s | 23.03 s | 100 | 1.30× | C | máximo só com CPU 100 (1.3× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/InboxOrchestratorRoundTrip.Tests/SessionSerializationRoundTripTests.cs` | 51 | espera | private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60); | 60 s | 64.43 s | 100 | 0.93× | C | máximo só com CPU 100 (0.9× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/InboxOrchestratorRoundTrip.Tests/SessionSerializationRoundTripTests.cs` | 69 | espera | await AgentTasks.WaitUntilAsync(fixture, agentId, rows => rows.Any(Lef | 60 s | 64.43 s | 100 | 0.93× | C | máximo só com CPU 100 (0.9× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/InboxOrchestratorRoundTrip.Tests/SessionSerializationRoundTripTests.cs` | 77 | espera | await PollUntilAsync(() => GetTaskStateAsync(agentId, firstTaskId), st | 60 s | 64.43 s | 100 | 0.93× | C | máximo só com CPU 100 (0.9× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/InboxOrchestratorRoundTrip.Tests/SessionSerializationRoundTripTests.cs` | 82 | espera | var others = (await AgentTasks.WaitUntilAsync( | 60 s | 64.43 s | 100 | 0.93× | C | máximo só com CPU 100 (0.9× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/InboxOrchestratorRoundTrip.Tests/SessionSerializationRoundTripTests.cs` | 88 | espera | await PollUntilAsync(async () => (await FindDispatchesAsync(channelId, | 60 s | 64.43 s | 100 | 0.93× | C | máximo só com CPU 100 (0.9× pela duração do caso); suíte curta, larga com CPU 100 |
| `tests/InboxOrchestratorRoundTrip.Tests/Support/AgentTasks.cs` | 72 | espera | WaitUntilAsync(fixture, agentId, rows => rows.Any(row => row.IsTermina | — | — | — | — | B6 | prazo de fixture ou auxiliar, sem duração própria no .trx: medir no apply |

Totais das linhas .NET: A 5, B 44, C 40, D 99.

## Medidas do apply (linhas `[prazo]`, 19/12/2026)

Todas as rodadas do apply com a árvore da change (`apply/r1` a `r3`, as revertidas dos guardas e o `fechamento`), fora as rodadas com defeito. A CPU é o mínimo das amostras na janela do caso que imprime a linha; "—" quando a linha sai de uma fixture ou de um auxiliar sem caso único. O número depois do arquivo é a linha da chamada na árvore da change.

| Trecho | Medidas | Maior tempo | CPU do maior | Menor CPU medida | Maior tempo com CPU < 100 |
|---|---|---|---|---|---|
| `AfterAFailedDispatch escrita-seguinte` | 8 | 83 ms | 46 | 46 | 83 ms (CPU 46) |
| `ConnectorsFactory.cs:152` | 202 | 1121 ms | — | — | nenhuma: medida só com CPU 100 |
| `Debounce.OtherSessionDispatching_DoesNotHoldExpiredPendingOfThisSession ReceiveAsync(sessão A)` | 2 | 142 ms | — | — | nenhuma: medida só com CPU 100 |
| `Debounce.OtherSessionDispatching_DoesNotHoldExpiredPendingOfThisSession ReceiveAsync(sessão B)` | 2 | 37 ms | — | — | nenhuma: medida só com CPU 100 |
| `Debounce.SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst ReceiveAsync(msg1)` | 2 | 122 ms | — | — | nenhuma: medida só com CPU 100 |
| `Debounce.SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst ReceiveAsync(msg2)` | 2 | 27 ms | — | — | nenhuma: medida só com CPU 100 |
| `Debounce.SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst ReceiveAsync(msg3)` | 2 | 34 ms | — | — | nenhuma: medida só com CPU 100 |
| `DebounceMessageInstantTests.cs:47` | 2 | 222 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceMessageInstantTests.cs:76` | 2 | 579 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceRestartAndConcurrencyTests.cs:45` | 2 | 249 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceRestartAndConcurrencyTests.cs:92` | 2 | 267 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceSessionSerializationTests.cs:112` | 2 | 206 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceSessionSerializationTests.cs:64` | 2 | 562 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceSweepServiceTests.cs:119` | 3 | 416 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceSweepServiceTests.cs:153` | 3 | 545 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceSweepServiceTests.cs:234` | 3 | 693 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceSweepServiceTests.cs:349` | 3 | 391 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DebounceSweepServiceTests.cs:443` | 12 | 1063 ms | — | — | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:105` | 2 | 507 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:123` | 2 | 57 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:124` | 2 | 102 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:146` | 2 | 203 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:150` | 2 | 2916 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:172` | 2 | 80 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:212` | 2 | 57 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:232` | 2 | 360 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:287` | 2 | 659 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:324` | 2 | 3446 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:337` | 2 | 4108 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:353` | 2 | 362 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:364` | 2 | 353 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:375` | 2 | 1260 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:389` | 2 | 793 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:402` | 2 | 598 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:415` | 6 | 104 ms | — | — | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:56` | 2 | 109 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:72` | 2 | 200 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:88` | 2 | 251 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchReconciliationTests.cs:94` | 2 | 2926 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `DispatchShutdown entrada` | 4 | 280 ms | — | — | nenhuma: medida só com CPU 100 |
| `DispatchShutdown parada` | 4 | 7998 ms | — | — | nenhuma: medida só com CPU 100 |
| `FakeConnectorsHttpMessageHandler barreira` | 40 | 2 ms | — | — | nenhuma: medida só com CPU 100 |
| `FakeTokenEndpoint pedido` | 2 | 0 ms | — | — | nenhuma: medida só com CPU 100 |
| `FederatedHanging inicio` | 5 | 11575 ms | 58 | 58 | 11575 ms (CPU 58) |
| `FixtureIssuerKeysWait InitializeAsync` | 6 | 3046 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IdentityClientCatalogSyncTests.cs:78` | 1 | 7 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IdentityWarmupTests.cs:104` | 1 | 3 ms | 60 | 60 | 3 ms (CPU 60) |
| `IdentityWarmupTests.cs:80` | 1 | 0 ms | 60 | 60 | 0 ms (CPU 60) |
| `IdentityWarmupTests.cs:83` | 1 | 26 ms | 60 | 60 | 26 ms (CPU 60) |
| `IdentityWarmupTests.cs:97` | 1 | 1 ms | 60 | 60 | 1 ms (CPU 60) |
| `InboxShutdownUnderKestrel parada` | 8 | 8003 ms | — | — | nenhuma: medida só com CPU 100 |
| `InboxShutdownUnderKestrelTests.cs:153` | 2 | 499 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `InboxShutdownUnderKestrelTests.cs:155` | 2 | 1237 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:113` | 2 | 203 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:115` | 2 | 12 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:128` | 2 | 1 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:130` | 2 | 0 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:154` | 2 | 81 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:156` | 2 | 38 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:161` | 2 | 26 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:162` | 2 | 1 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:163` | 2 | 26 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:164` | 2 | 2 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:174` | 2 | 0 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:176` | 2 | 0 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:44` | 4 | 0 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:78` | 4 | 28 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:91` | 2 | 0 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysLifecycleTests.cs:93` | 2 | 0 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:135` | 6 | 28 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:141` | 6 | 27 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:142` | 5 | 103 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:148` | 5 | 103 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:152` | 3 | 204 ms | — | — | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:154` | 25 | 388 ms | — | — | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:157` | 3 | 151 ms | — | — | nenhuma: medida só com CPU 100 |
| `IssuerKeysRetrieverTests.cs:159` | 25 | 152 ms | — | — | nenhuma: medida só com CPU 100 |
| `IssuerTokenFactory.cs:87` | 52 | 659 ms | — | — | nenhuma: medida só com CPU 100 |
| `PasswordResetLinkCommand comando` | 2 | 3968 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `RoleRoundTrip PollAsync` | 1 | 63 ms | — | — | nenhuma: medida só com CPU 100 |
| `SecretLeakTests.cs:106` | 2 | 1 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `ServiceClientTokens.cs:17` | 16 | 24 ms | — | — | nenhuma: medida só com CPU 100 |
| `SweepService_SurvivesAFailedCycle espera-da-publicacao` | 2 | 101 ms | 100 | 53 | 0 ms (CPU 53) |
| `TestAuthentication.cs:47` | 33 | 646 ms | — | — | nenhuma: medida só com CPU 100 |
| `TestIssuerTokens espera-do-anel` | 1 | 345 ms | — | — | nenhuma: medida só com CPU 100 |
| `TheRingKeyHeldInOneDatabase InitializeAsync` | 2 | 7286 ms | 60 | 60 | 7286 ms (CPU 60) |
| `Tracked_TerminalWithinGrace desde-o-terminal` | 2 | 252 ms | 100 | 100 | nenhuma: medida só com CPU 100 |
| `TwoConcurrentSweeps primeira-no-portao` | 2 | 11 ms | 62 | 62 | 11 ms (CPU 62) |
| `TwoConcurrentSweeps segunda-varredura` | 2 | 3 ms | 100 | 62 | 3 ms (CPU 62) |
| `UserBootstrapTests.cs:119` | 1 | 2 ms | 46 | 46 | 2 ms (CPU 46) |
| `UserBootstrapTests.cs:27` | 3 | 34 ms | — | — | nenhuma: medida só com CPU 100 |
| `WriteWithBlockingPublication escrita` | 2 | 1018 ms | 69 | 69 | 1018 ms (CPU 69) |

## Prazos de configuração das fixtures (inbox e rt-inbox, decisão do dono de 19/12/2026)

A tabela com o dependente de cada prazo está no design ("Decisões do dono sobre o apply", item 2). As de folga curta
foram corrigidas:
- **A janela de 300 ms do `MessagesWithinWindow`:** 211 ms medidos contra 300 ms, folga de 1,4×. O host do caso passou
  a ter a janela de 1,2 s (5,7×; medida só com CPU 100). Guarda g-3. A raiz é a #400.
- **A janela de 300 ms do `InfrastructureFailure_ProcessingOneCandidate` (#61):** reprovou com CPU 100. A falha de A
  passou a ser armada antes de A chegar, e o caso não depende mais da janela. Guarda g-61.

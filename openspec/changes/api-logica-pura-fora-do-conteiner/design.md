## Context

**Issue:** #385, F4a1 da #357 (ordem da F4: F4-0 → F4b → **F4a1** → F4a2 → F4c2 → F4c1 → F4d). Escopo da D7 da
`suites-dotnet-mais-leves` (`openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/design.md`, F4), só a parte do
`apps/api`. O `apps/inbox` e o caso de `tests/` são a F4a2.

**Base:** `main` em `bfca1ce` (merge do PR #391, 16/12/2026). Branch `test/385-api-logica-pura-fora-do-conteiner`,
worktree `.claude/worktrees/api-logica-pura-fora-do-conteiner`; baseline em `.claude/worktrees/385-baseline`, destacado
em `bfca1ce`.

**Baseline** (`scripts/medicao/suite.sh --ignorado-reprova <385-baseline> <saida> build-api api`, saída em
`~/.cache/buteco-agents/api-logica-pura-fora-do-conteiner/baseline/`, com o `nomes.txt` do `nomes-trx.py`): registrada
na tarefa 0.3. **Resultado (16/12/2026):** código 0, `APROVADA`, `contagem: total 2644 aprovados 2644 reprovados 0
ignorados 0`, 513,7 s, 25 Postgres (`pgvector:pg18`) e 2 RabbitMQ nos `podman events`, CPU mínima 41 e mediana 60
(verde vale com qualquer CPU), 6 threads. Os 24 casos das 8 classes estão no `nomes.txt`.

**O que a leitura da `main` do dia mostrou**, classe por classe (conferido no código, não só no inventário):

| Classe | Fixture hoje | O que a asserção decisiva lê | Casos |
|---|---|---|---|
| `IdentityTokenLifetimesTests` | `ApiFactoryFixture` | `IOptionsMonitor<OpenIddictServerOptions>` do host, depois de carregar o anel; os valores vêm de `IdentityIssuerServiceCollectionExtensions.cs:120-123` | 4 |
| `UserStatusConversionTests` | `LocalUsersFixture` (aninhada) | `SignedInUser.ReloadAsync` depois de um `UPDATE users SET status`; o conversor é `AppDbContext.cs:849-850` → `UserStatusText.Read` | 2 |
| `AgentCardSecuritySchemeTests` | `ApiFactoryFixture` | o card de um agente criado pela rota; esquema em `AgentCardEndpoints.cs:84-100` e `:105-122`, dentro do handler privado | 2 |
| `CorsTests` | `ApiFactoryFixture` | header `Access-Control-Allow-Origin` do `GET /agents`; `Program.cs:226-227` e `:281` | 1 |
| `HealthCheckTests` | `ApiFactoryFixture` | `GET /health` = 200; `Program.cs:69` e `:294`, sem check de banco | 1 |
| `NginxNavigationEndpointsWithoutProviderTests` | `LocalUsersFixture` | `OpenIddictClientOptions` compostas e o `apps/frontend/deploy/nginx.conf` | 1 (herdado) |
| `ServiceTokenDelegatingHandlerTests` | `ApiFactoryFixture` | o handler com emissor novo por caso; do host só o anel (o `InitializeAsync` pede o JWKS) | 3 |
| `AgentCardEndpointTests` | `A2ATaskLifecycleFixture` (Postgres + RabbitMQ) | cards de agentes criados e alterados pela rota; nenhum caso publica ou consome | 10 |

## Goals / Non-Goals

**Goals:**

- Cada uma das 8 classes no destino da D1 a D3, sem mudar produção e sem mudar nome de caso.
- O guarda da D5 da #357 por classe extraída, pelo `scripts/medicao/guarda.py`.
- A suíte do `apps/api` verde pelo `suite.sh --ignorado-reprova`, código 0.
- O inventário atualizado.

**Non-Goals:**

- Ganho de tempo: sem série, sem comparação com a D4 (decisão de 15/12/2026 na #357).
- `apps/inbox`, `tests/` (F4a2), as `[MCP]` (#378), as `Federated*` (pedem porta).
- Mudar a `A2ATaskLifecycleFixture`, que continua para a `A2ATaskLifecycleTests`.

## Decisions

### D1. Sem host: `IdentityTokenLifetimesTests` e `UserStatusConversionTests`

**`IdentityTokenLifetimesTests`.** As opções saem do registro real, como na `TokenEntryStorageHandlerTests.ComposedHandlers`:
`ServiceCollection` com logging, `TimeProvider`, `AppDbContext` com `UseButecoAgentsNpgsql("Host=localhost")` (não
conecta), `AddIdentityIssuer(configuration)`, e cada `IConfigureOptions<OpenIddictServerOptions>` aplicado, menos o
`IdentityKeyRingOptionsConfigurer`, que exigiria as chaves. Os quatro casos leem `AccessTokenLifetime`,
`RefreshTokenLifetime`, `IdentityTokenLifetime` e `AuthorizationCodeLifetime` dessas opções. A composição fica num
auxiliar da classe; se a `TokenEntryStorageHandlerTests` e esta ficarem com o mesmo corpo, o auxiliar vai para
`Support/` e as duas o usam (decisão no apply, registrada).

- **O que deixa de ser visto:** o `PostConfigure` do OpenIddict e um `Configure` que alguém pusesse fora do
  `AddIdentityIssuer`. Nenhum dos dois toca as durações hoje: o `Program.cs` não configura o servidor (conferido por
  `grep`), e as durações só aparecem em `:120-123`. O comentário da classe passa a dizer isso.
- **Por que não reflexão nem as constantes de novo:** a spec `identity-issuer-overview` pede que as durações lidas sejam
  as que o emissor usa. O registro real é o que o emissor usa.

**`UserStatusConversionTests`.** O conversor da propriedade `Status` da entidade de usuário, pelo modelo de um
`AppDbContext` montado com `UseButecoAgentsNpgsql("Host=localhost")`, sem abrir conexão:
`ConvertFromProvider("invited")` = `UserStatus.Invited`; `ConvertFromProvider("qualquer")` lança
`InvalidOperationException` com `'qualquer'` na mensagem. É o mesmo delegate que o EF usa na materialização.

- **O que deixa de ser visto:** o caminho SQL → materialização. A asserção da classe é sobre o texto da coluna, e o
  delegate é o mesmo; a leitura de usuário pelo banco continua em toda classe que faz login. O apply confere na spec
  `local-users` que o requisito citado no comentário da classe fala da conversão, e registra se não falar.
- **InMemory não entra:** a entidade de usuário tem índice único de e-mail (requisito "Dublê só nas formas aceitas"). O
  modelo sem conexão não é dublê de banco: nenhum dado passa por ele.

### D2. Host compartilhado de composição (AHC): cinco classes, e o critério da coleção

Entram na `ApiHostCompositionCollection` (`ICollectionFixture<ApiFactoryFixture>`), com `[Collection(...)]` no lugar do
`IClassFixture`: `CorsTests`, `HealthCheckTests`, `NginxNavigationEndpointsWithoutProviderTests`,
`ServiceTokenDelegatingHandlerTests` e, pelo desvio da proposta, `AgentCardSecuritySchemeTests`.

- **`NginxNavigationEndpointsWithoutProviderTests`** troca `LocalUsersFixture` por `ApiFactoryFixture`. O que a
  `LocalUsersFixture` acrescenta (`FakeTimeProvider`, o intervalo do aquecimento do anel, o limitador de login desligado)
  não entra nas `OpenIddictClientOptions`; o cliente OIDC sem provedor é o mesmo nas duas. A classe base continua
  recebendo `ApiFactoryFixture`.
- **`ServiceTokenDelegatingHandlerTests`** mantém o `InitializeAsync` que pede o JWKS: com o anel carregado pelo host
  compartilhado, o pedido é idempotente. Cada caso cria o seu `ServiceAccessTokenIssuer`, então nenhum cache passa de uma
  classe para outra.
- **`AgentCardSecuritySchemeTests`** cria um agente pela rota em cada caso. Por isso o critério da coleção muda.

**O critério novo**, no comentário da `ApiHostCompositionCollection`: *a classe precisa do host montado, e nenhum caso
afirma estado de banco. Ela pode gravar o que precisa para chegar à rota (um agente), mas nada que outra classe da coleção
leia.* As duas de hoje (`NginxRouteCoverage`, `RouteDeclarationValidation`) cumprem. O `CorsTests` lê `GET /agents`, mas
afirma só o header.

- **Paralelismo:** classes da mesma coleção não rodam em paralelo entre si. Os casos são sub-segundo, salvo a espera de
  até 10 s do `ServiceTokenDelegatingHandlerTests`, que só acontece em falha. Não se mede (Non-Goals).

### D3. `AgentCardEndpointTests` sem o RabbitMQ

Troca `IClassFixture<A2ATaskLifecycleFixture>` por `IClassFixture<ApiFactoryFixture>`. Fica com host e banco próprios,
porque os casos afirmam o card depois de gravar e alterar o agente (critério da D2).

- **O broker não é usado:** nenhum caso chama `message/send` nem tarefa; o `GetExtendedAgentCard` responde erro sem
  publicar. Conferido no apply pelos `podman events` da rodada: um RabbitMQ a menos.
- **A URL do `supportedInterfaces`** (`AgentCardEndpointTests.cs:149`): hoje `http://localhost:5017/agents/{id}/a2a`,
  que vem do `appsettings.Development.json`, porque a `A2ATaskLifecycleFixture` não fixa a url pública. A
  `ApiFactoryFixture` fixa `PublicBaseUrl` (`https://api.exemplo.test`) justamente para nenhum teste depender desse
  arquivo. A asserção passa a `$"{ApiFactoryFixture.PublicBaseUrl}/agents/{agentId}/a2a"`. **O que ela afirma não muda**
  (a URL sai da url pública, pelo `AgentA2AAddressBuilder`); muda o valor esperado, e o nome do caso fica.
- **`TestAuthentication.InboxServiceClient(fixture)`** recebe a `ApiFactoryFixture` como recebia a outra; conferido no
  apply pela compilação.

### D4. As que ficam, conferidas na `main` do dia

| Classe | Fixture | Motivo |
|---|---|---|
| `FederatedClientWithoutProviderTests` | `WithoutProviderCountingFixture` | o caso `…MakesNoNetworkRequest` só passa o gate com o anel do Postgres; tirar o host pediria porta (D9 da #357) |
| `FederatedProviderHangingTests` | `HangingGoogleFixture` | idem, gate; e o prazo de ~10 s do provedor mudo |
| `FederatedNoProviderTests` | `NoProviderFixture : LocalUsersFixture` | idem, gate |
| `NginxRouteCoverageTests` | AHC | já no host compartilhado |
| `RouteDeclarationValidationTests` | AHC | já no host compartilhado |
| `NginxNavigationEndpointsTests` | `FederatedLoginFixture` | host com provedor federado; não há coleção desse host, e criar uma para uma classe não vale |

### D5. Os guardas, um defeito por classe extraída

Pelo `scripts/medicao/guarda.py`, com a tabela em `rascunhos/guardas.json` (fora do git, como na F4b), no worktree da
change **depois** da extração. Cada um: 3 rodadas válidas com o defeito (CPU 100 do início ao fim) em que **todos** os
casos nomeados reprovam, e 3 revertidas verdes, com o sha256 conferido. Filtro `FullyQualifiedName~.<Classe>.`.

| Id | Classe | Arquivo e linha | Defeito | Caso(s) que reprova(m) |
|---|---|---|---|---|
| g1 | `IdentityTokenLifetimesTests` | `apps/api/src/Buteco.Api/Identity/IdentityIssuerServiceCollectionExtensions.cs:120` | sai o `server.SetAccessTokenLifetime(IdentityTokenLifetimes.AccessToken);` (volta o padrão de 1 h do OpenIddict, contra 15 min) | `AccessToken_IsTheConstant` |
| g2 | `UserStatusConversionTests` | `apps/api/src/Buteco.Api/Infrastructure/AppDbContext.cs:850` | `value => UserStatusText.Read(value)` vira `value => value == UserStatusText.Active ? UserStatus.Active : UserStatus.Deactivated` (a conversão de antes da convites-redefinicao-senha) | `Invited_IsReadAsInvited`, `UnknownText_FailsTheRead_CitingTheValue` |
| g3 | `AgentCardSecuritySchemeTests` | `apps/api/src/Buteco.Api/A2A/AgentCardEndpoints.cs:113` | `"connect/token"` vira `"token"` | `GetAgentCard_DeclaresTheButecoOAuth2ClientCredentialsScheme` |
| g4 | `CorsTests` | `apps/api/src/Buteco.Api/Program.cs:281` | sai o `app.UseCors();` | `GetAgents_WithAllowedOrigin_ReturnsAccessControlAllowOriginHeader` |
| g5 | `HealthCheckTests` | `apps/api/src/Buteco.Api/Program.cs:294` | `MapHealthChecks("/health")` vira `MapHealthChecks("/healthz")` | `Health_Endpoint_Returns_Ok` |
| g6 | `NginxNavigationEndpointsWithoutProviderTests` | `apps/frontend/deploy/nginx.conf:166-173` | sai o bloco `location = /auth/federated/callback` (o retorno cai no bloco de regex de `/auth`, com o desvio) | `EveryTopLevelNavigationPath_HasItsOwnExactBlock_ToTheApi_WithoutTheDeviation` |
| g7 | `ServiceTokenDelegatingHandlerTests` | `apps/api/src/Buteco.Api/Identity/ServiceTokens/ServiceAccessTokenIssuer.cs:94` | `if (_cached?.Token == token)` vira `if (_cached is not null)` (o 401 atrasado descarta o token novo) | `ALateUnauthorized_ForATokenAlreadyReplaced_KeepsTheNewOne` |
| g8 | `AgentCardEndpointTests` | `apps/api/src/Buteco.Api/A2A/AgentCardEndpoints.cs:57` | `Description = agent.Description ?? string.Empty` vira `Description = string.Empty` | `GetAgentCard_ForRecentlyCreatedAgentWithDescribedSkill_ReflectsNameDescriptionAndSkills`, `GetAgentCard_AfterUpdatingAgent_ReflectsNewValuesWithoutStaleData` (a asserção decisiva do inventário, `:76`) |

- **Os trechos** de cada linha são conferidos contra a árvore antes de gravar a tabela (o `guarda.py` aborta com 2 se
  não conferem).
- **g5 e a validação do boot:** se o `/healthz` derrubar o boot por alguma validação de rota anônima, o caso reprova do
  mesmo jeito (a fixture falha), mas o guarda fica mais fraco do que parece. Nesse caso o defeito troca para um que o
  boot aceite, e a troca fica registrada.
- **Se um guarda não for provado:** a classe volta à fixture anterior (requisito "Troca de infraestrutura prova…"), salvo
  se a discriminação no worktree de baseline, com o mesmo defeito, também passar: aí é guarda fraco pré-existente, a
  classe fica e o item vai para o `02`.

### D6. Nomes e "Pronto quando"

- **Nomes:** `compare-trx.py` do `.trx` da baseline contra o do fechamento, e o `nomes.txt` dos dois. Nenhum caso sem par.
  A troca de fixture não muda o nome no `.trx` (o nome é `Namespace.Classe.Método`).
- **Pronto quando:** `scripts/medicao/suite.sh --ignorado-reprova <worktree> <saida> build-api api`, código 0, com zero
  reprovados e zero ignorados na `contagem:`; os 8 guardas provados (ou a exceção da D5 registrada); o inventário
  atualizado; `openspec validate --specs --strict` e `scripts/check-docs.py` sem erro.
- **O seletor** (`scripts/selecionar-testes.py --passos` sobre o diff) é registrado: só testes do `apps/api` mudam, e
  `nginx.conf` não é tocado fora do guarda.

### D7. O inventário

`docs/inventario-testes.md`:

- as linhas das 8 classes na leitura de 06/12 ganham o destino feito;
- a linha **F4** da tabela de destino por fatia passa a dizer o que foi feito no `apps/api` (com a change e a data), e o
  que fica para a F4a2;
- a tabela da F2: a `AgentCardEndpointTests` sai de "o Postgres da A2AF (o RabbitMQ dela fica)" e os 2 RabbitMQ por
  rodada viram 1; as 3 sem host saem da contagem de classes com contêiner (185 → 182 no api, D 18 → 15).

Os números finais são os medidos no fechamento, não os desta lista.

## Risks / Trade-offs

- **[Cobertura do caminho de leitura do status]** → a D1 diz o que deixa de ser visto; o caminho SQL → entidade continua
  nas classes de login e de usuários.
- **[Composição sem host diverge do host]** → a composição usa o registro real; uma configuração das durações fora do
  `AddIdentityIssuer` não seria vista. Mitigação: o comentário da classe diz isso, e hoje não existe nenhuma.
- **[AHC acumula estado]** → `AgentCardSecuritySchemeTests` grava agentes no banco da coleção. Nenhuma classe da coleção
  afirma agentes. O critério novo vai no comentário da coleção, para a próxima classe que entrar.
- **[Mudança de valor esperado na `AgentCardEndpointTests`]** → o caso continua afirmando a URL a partir da url pública;
  só deixa de depender do `appsettings.Development.json`. Declarado aqui e na proposta.
- **[Rodadas com CPU abaixo de 100]** → os guardas só contam rodadas válidas, até 10 tentativas por fase (regra do
  `guarda.py`); o "Pronto quando" é a regra assimétrica do roteiro.

## Migration Plan

Sem migração: só testes. O rollback é reverter a branch.

## Open Questions

- **O desvio da `AgentCardSecuritySchemeTests`** (AHC em vez de sem host): decisão do dono na revisão. A alternativa é
  deixá-la como está, na D4.

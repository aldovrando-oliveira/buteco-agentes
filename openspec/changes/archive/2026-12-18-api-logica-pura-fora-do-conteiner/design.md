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
| `AgentCardSecuritySchemeTests` | `ApiFactoryFixture` | o card de um agente criado pela rota; esquema em `AgentCardEndpoints.cs:84-100` e `:105-122`, dentro do handler privado. **Fica** (D4) | 2 |
| `CorsTests` | `ApiFactoryFixture` | header `Access-Control-Allow-Origin` do `GET /agents`; `Program.cs:226-227` e `:281` | 1 |
| `HealthCheckTests` | `ApiFactoryFixture` | `GET /health` = 200; `Program.cs:69` e `:294`, sem check de banco | 1 |
| `NginxNavigationEndpointsWithoutProviderTests` | `LocalUsersFixture` | `OpenIddictClientOptions` compostas e o `apps/frontend/deploy/nginx.conf` | 1 (herdado) |
| `ServiceTokenDelegatingHandlerTests` | `ApiFactoryFixture` | o handler com emissor novo por caso; do host só o anel (o `InitializeAsync` pede o JWKS) | 3 |
| `AgentCardEndpointTests` | `A2ATaskLifecycleFixture` (Postgres + RabbitMQ) | cards de agentes criados e alterados pela rota; nenhum caso publica ou consome | 10 |

## Goals / Non-Goals

**Goals:**

- Sete das 8 classes da #385 no destino da D1 a D3 (a oitava fica, D4), sem mudar produção e sem mudar nome de caso.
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

- **O caminho SQL → entidade continua afirmado** por outra classe: `Users/AccessLinks/InvitationLifecycleTests`,
  caso `Activate_OnTheInvited_Is409_AndItStaysInvited` (`:34`), que lê o usuário pelo `SignedInUser.ReloadAsync`
  (`AppDbContext.Users`, `Support/SignedInUser.cs:63-67`) e afirma `UserStatus.Invited` (`:43`); na mesma classe,
  `CancellingAnAcceptedInvitation_Is409_AndTheUserStaysActive` afirma `Active` (`:116`). Com o defeito do g2, o
  `invited` seria lido como `Deactivated`, e o primeiro reprovaria.
- **Perda declarada:** nenhuma classe lê pelo banco um texto **desconhecido** e afirma a falha. Esse lado passa a ser
  afirmado só sobre o delegate do modelo (`UnknownText_FailsTheRead_CitingTheValue`), que é o mesmo que o EF usa na
  materialização.
- O apply confere na spec `local-users` que o requisito citado no comentário da classe fala da conversão, e registra se
  não falar.
- **InMemory não entra:** a entidade de usuário tem índice único de e-mail (requisito "Dublê só nas formas aceitas"). O
  modelo sem conexão não é dublê de banco: nenhum dado passa por ele.

### D2. Host compartilhado de composição (AHC): quatro classes, com o critério de hoje

Entram na `ApiHostCompositionCollection` (`ICollectionFixture<ApiFactoryFixture>`), com `[Collection(...)]` no lugar do
`IClassFixture`: `CorsTests`, `HealthCheckTests`, `NginxNavigationEndpointsWithoutProviderTests`,
e `ServiceTokenDelegatingHandlerTests`.

- **`NginxNavigationEndpointsWithoutProviderTests`** troca `LocalUsersFixture` por `ApiFactoryFixture`. O que a
  `LocalUsersFixture` acrescenta (`FakeTimeProvider`, o intervalo do aquecimento do anel, o limitador de login desligado)
  não entra nas `OpenIddictClientOptions`; o cliente OIDC sem provedor é o mesmo nas duas. A classe base continua
  recebendo `ApiFactoryFixture`.
- **`ServiceTokenDelegatingHandlerTests`** mantém o `InitializeAsync` que pede o JWKS: com o anel carregado pelo host
  compartilhado, o pedido é idempotente. Cada caso cria o seu `ServiceAccessTokenIssuer`, então nenhum cache passa de uma
  classe para outra.
**O critério da coleção não muda** (decisão do dono, 16/12/2026): *só lê a composição do host construído, e não lê
nem grava estado de banco; o contêiner existe porque o host não sobe sem ele.* As quatro cumprem:

- `CorsTests`: a rota `GET /agents` lê a tabela, mas a asserção é só o header, que não depende do que ela devolve; nada
  é gravado.
- `HealthCheckTests`: `GET /health`, sem check de banco.
- `NginxNavigationEndpointsWithoutProviderTests`: opções do cliente OIDC e o `nginx.conf`.
- `ServiceTokenDelegatingHandlerTests`: o anel de chaves é estado do host, carregado pelo `InitializeAsync` da própria
  fixture da coleção (o JWKS só confirma); nenhuma linha de domínio é gravada nem lida.

O comentário da coleção passa a citar as quatro novas, e deixa de dizer "as duas".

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
- **Guarda da URL (g9, decisão do dono):** com a fixture de hoje a url pública coincide com o endereço de
  desenvolvimento, e um montador que a ignorasse e usasse um endereço fixo de desenvolvimento passaria. Com a
  `PublicBaseUrl` própria, o montador que usa o host da requisição (`http://localhost`, o do `TestServer`) faz o caso da
  URL reprovar.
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
| `AgentCardSecuritySchemeTests` | `ApiFactoryFixture` | **decisão do dono (16/12/2026):** sem host pediria extrair o montador do card (produção); no AHC afrouxaria o critério da coleção (grava agente no banco compartilhado) e continuaria com host e banco, sem servir ao motivo da extração. Sem guarda nesta change |

### D5. Os guardas: um defeito por classe extraída, e o da URL do card

Pelo `scripts/medicao/guarda.py`, com a tabela em `rascunhos/guardas.json` (fora do git, como na F4b), no worktree da
change **depois** da extração. Cada um: 3 rodadas válidas com o defeito (CPU 100 do início ao fim) em que **todos** os
casos nomeados reprovam, e 3 revertidas verdes, com o sha256 conferido. Filtro `FullyQualifiedName~.<Classe>.`.

| Id | Classe | Arquivo e linha | Defeito | Caso(s) que reprova(m) |
|---|---|---|---|---|
| g1 | `IdentityTokenLifetimesTests` | `apps/api/src/Buteco.Api/Identity/IdentityIssuerServiceCollectionExtensions.cs:120` | sai o `server.SetAccessTokenLifetime(IdentityTokenLifetimes.AccessToken);` (volta o padrão de 1 h do OpenIddict, contra 15 min) | `AccessToken_IsTheConstant` |
| g2 | `UserStatusConversionTests` | `apps/api/src/Buteco.Api/Infrastructure/AppDbContext.cs:850` | `value => UserStatusText.Read(value)` vira `value => value == UserStatusText.Active ? UserStatus.Active : UserStatus.Deactivated` (a conversão de antes da convites-redefinicao-senha) | `Invited_IsReadAsInvited`, `UnknownText_FailsTheRead_CitingTheValue` |
| g4 | `CorsTests` | `apps/api/src/Buteco.Api/Program.cs:281` | sai o `app.UseCors();` | `GetAgents_WithAllowedOrigin_ReturnsAccessControlAllowOriginHeader` |
| g5 | `HealthCheckTests` | `apps/api/src/Buteco.Api/Program.cs:294` | `MapHealthChecks("/health")` vira `MapHealthChecks("/healthz")` | `Health_Endpoint_Returns_Ok` |
| g6 | `NginxNavigationEndpointsWithoutProviderTests` | `apps/frontend/deploy/nginx.conf:166-172` | sai o bloco `location = /auth/federated/callback` (o retorno cai no bloco de regex de `/auth`, com o desvio) | `EveryTopLevelNavigationPath_HasItsOwnExactBlock_ToTheApi_WithoutTheDeviation` |
| g7 | `ServiceTokenDelegatingHandlerTests` | `apps/api/src/Buteco.Api/Identity/ServiceTokens/ServiceAccessTokenIssuer.cs:94` | `if (_cached?.Token == token)` vira `if (_cached is not null)` (o 401 atrasado descarta o token novo) | `ALateUnauthorized_ForATokenAlreadyReplaced_KeepsTheNewOne` |
| g8 | `AgentCardEndpointTests` | `apps/api/src/Buteco.Api/A2A/AgentCardEndpoints.cs:57` | `Description = agent.Description ?? string.Empty` vira `Description = string.Empty` | `GetAgentCard_ForRecentlyCreatedAgentWithDescribedSkill_ReflectsNameDescriptionAndSkills`, `GetAgentCard_AfterUpdatingAgent_ReflectsNewValuesWithoutStaleData` (a asserção decisiva do inventário, `:76`) |
| g9 | `AgentCardEndpointTests` (a URL, D3) | `apps/api/src/Buteco.Api/A2A/AgentA2AAddresses.cs:29` (o `AgentA2AAddressBuilder`) | `var baseUrl = options.BaseUrl!.TrimEnd('/');` vira `var baseUrl = "http://localhost";`, o host da requisição do `TestServer` (o montador ignora a url pública) | `GetAgentCard_Shape_MatchesFixedProtocolFieldsAndIsStableAcrossCalls` |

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
  reprovados e zero ignorados na `contagem:`; os 8 guardas (g1, g2, g4 a g9) provados (ou a exceção da D5 registrada); o inventário
  atualizado; `openspec validate --specs --strict` e `scripts/check-docs.py` sem erro.
- **O seletor** (`scripts/selecionar-testes.py --passos` sobre o diff) é registrado: só testes do `apps/api` mudam, e
  `nginx.conf` não é tocado fora do guarda.

### D7. O inventário

`docs/inventario-testes.md`:

- as linhas das 8 classes na leitura de 06/12 ganham o destino feito (ou o motivo de ficar);
- a linha **F4** da tabela de destino por fatia passa a dizer o que foi feito no `apps/api` (com a change e a data), e o
  que fica para a F4a2;
- a tabela da F2: a `AgentCardEndpointTests` sai de "o Postgres da A2AF (o RabbitMQ dela fica)" e os 2 RabbitMQ por
  rodada viram 1; as 2 sem host saem da contagem de classes com contêiner (185 → 183 no api, D 18 → 16), e a `AgentCardSecuritySchemeTests` ganha o motivo de ficar.

Os números finais são os medidos no fechamento, não os desta lista.

## Risks / Trade-offs

- **[Cobertura do caminho de leitura do status]** → a D1 diz o que deixa de ser visto; o caminho SQL → entidade continua
  nas classes de login e de usuários.
- **[Composição sem host diverge do host]** → a composição usa o registro real; uma configuração das durações fora do
  `AddIdentityIssuer` não seria vista. Mitigação: o comentário da classe diz isso, e hoje não existe nenhuma.
- **[Mudança de valor esperado na `AgentCardEndpointTests`]** → o caso continua afirmando a URL a partir da url pública;
  só deixa de depender do `appsettings.Development.json`. Declarado aqui e na proposta.
- **[Rodadas com CPU abaixo de 100]** → os guardas só contam rodadas válidas, até 10 tentativas por fase (regra do
  `guarda.py`); o "Pronto quando" é a regra assimétrica do roteiro.

## Migration Plan

Sem migração: só testes. O rollback é reverter a branch.

## Open Questions

Nenhuma. O desvio da `AgentCardSecuritySchemeTests` foi decidido pelo dono em 16/12/2026 (D4).

## O que o apply mudou

### Os guardas (4.2)

Rodados pelo `scripts/medicao/guarda.py` no worktree da change, sobre `d409bc0`, um de cada vez, entre 16/12/2026 23:05 e
17/12/2026 14:31. Tabela em `~/.cache/buteco-agents/api-logica-pura-fora-do-conteiner/guardas/guardas.json`, com um log
por guarda na mesma pasta. Todos ficaram **PROVADOS**: com o defeito, 3/3 válidas, com todos os casos nomeados
reprovando; revertido, 3/3 válidas e verdes; 0 casos ausentes. O arquivo foi restaurado com o sha256 conferido, e o diff
contra o HEAD ficou igual ao de antes.

| Id | Classe | sha256 do alvo (início) | Defeito r1 a r3 | Revertido r1 a r3 | Resultado |
|---|---|---|---|---|---|
| g1 | `IdentityTokenLifetimesTests` | `53c5056fbbd9…` | 3/3 reprovando | 3/3 verdes | PROVADO |
| g2 | `UserStatusConversionTests` | `7e61edf17dbb…` | 3/3 reprovando (os dois casos) | 3/3 verdes | PROVADO |
| g4 | `CorsTests` | `c31b8f17ff77…` (`Program.cs`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| g5 | `HealthCheckTests` | `c31b8f17ff77…` (`Program.cs`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| g6 | `NginxNavigationEndpointsWithoutProviderTests` | `146397fd8c14…` (`nginx.conf`) | 3/3 reprovando | 3/3 verdes | PROVADO |
| g7 | `ServiceTokenDelegatingHandlerTests` | `c79e15e7275c…` | 3/3 reprovando | 3/3 verdes | PROVADO |
| g8 | `AgentCardEndpointTests` (descrição) | `ba80353c42aa…` | 3/3 reprovando (os dois casos) | 3/3 verdes | PROVADO |
| g9 | `AgentCardEndpointTests` (URL pública) | `854911cf431a…` | 3/3 reprovando | 3/3 verdes | PROVADO |

- **Depois dos oito:** o `git status` só mostra os arquivos de teste da change e o design. Nada em `apps/api/src/` nem
  em `apps/frontend/deploy/`. Nenhum contêiner órfão no `podman ps -a`.
- **Uma rodada ficou parada 15 h, sem efeito no veredito.** O teste do g9 revertido-r1 terminou verde às 23:20:50 de
  16/12. Em seguida, o retrato da VM depois da rodada (`podman machine ssh free -m`, no `scripts/medicao/rodada.sh:22`)
  travou na negociação do ssh, com `kex_protocol_error: type 30 seq 1`, e não voltou. O roteiro não tem tempo limite
  nessa chamada. O ssh travado foi encerrado em 17/12 às 14:30, e o guarda seguiu (r2 e r3 verdes). Só ficou faltando a
  linha do `free -m` no `filt-api-vm-depois.txt` daquela rodada. O tempo limite no `rodada.sh` fica fora desta change.

### O auxiliar da composição do emissor (1.1)

A composição das `OpenIddictServerOptions` sem host foi para `Support/IssuerServerOptionsComposition.WithoutKeyRing()`.
Ela é usada pela `IdentityTokenLifetimesTests` e pela `TokenEntryStorageHandlerTests`, que já montava a mesma composição
à mão. É a única mudança fora das oito classes: a `TokenEntryStorageHandlerTests` continua com os mesmos casos e as
mesmas asserções, e só a montagem passou para o auxiliar.

### A spec `local-users` (1.2)

Os cenários da spec `local-users` citados pelo comentário da `UserStatusConversionTests` falam de "uma linha de users".
O caminho do SQL até a entidade, com o status `Invited`, segue afirmado pela `InvitationLifecycleTests` (D1). O texto
desconhecido lido do banco é a perda declarada na D1.

### O fechamento (6.1 a 6.4)

O `scripts/medicao/suite.sh --ignorado-reprova` rodou no worktree da change, sobre `d409bc0` com as mudanças do apply,
em 17/12/2026, das 14:31:59 às 14:37:30, com CPU mínima 60 e mediana 85,5. A baseline rodou em 16/12/2026, sobre `bfca1ce`.

| | Baseline | Fechamento |
|---|---|---|
| Código de saída | 0 | 0 |
| `contagem:` | total 2644, aprovados 2644, reprovados 0, ignorados 0 | total 2644, aprovados 2644, reprovados 0, ignorados 0 |
| Duração do `dotnet test` | 513,7 s | 327,1 s |
| `pgvector:pg18` (podman events) | 25 | 25 |
| `rabbitmq:4.3-management` (podman events) | 2 | **1** |

- **A duração não é comparável.** A CPU da baseline foi mais baixa (mínima 41, mediana 60), e uma rodada de cada lado não
  forma série. A change não afirma ganho de tempo, só de contêineres.
- **Os 25 Postgres não mudam.** As classes que saíram do host próprio já usavam um banco do template no servidor
  compartilhado, e não um contêiner. O ganho delas é um host e um banco a menos por classe, não um contêiner.
- **`compare-trx.py`:** 2644 resultados `Passed` dos dois lados. Nenhum (nome, resultado) da baseline ficou sem par, e
  nenhum caso é novo. O `nomes.txt` do fechamento é idêntico ao da baseline (2644 linhas).
- **`scripts/selecionar-testes.py --passos`** sobre o diff da branch escolheu:
  - `check-docs`, que deu OK;
  - `scripts-testes`;
  - `Buteco.Api.Tests`, que é a suíte acima;
  - `ApiConnectorsRoundTrip.Tests`, `CrossAppTaskStoreCompatibility.Tests` e `InboxOrchestratorRoundTrip.Tests`.

  Os três de `tests/` vêm do grafo de dependência do `apps/api`. Por decisão do dono (18/12/2026), o fechamento segue o
  seletor sem exceção, como na F4b, e a CI não conta ignorados. Eles e o `scripts-testes` rodaram pelo `suite.sh --ignorado-reprova`, sobre
  `0f29a02`, com código 0:

  | Suíte | Resultado | Duração | CPU mín. | Contêineres (podman events) |
  |---|---|---|---|---|
  | `rt-connectors` | **15/15, 0 ignorados** | 41,5 s | 100 | 1 `pgvector:pg18` |
  | `rt-crossapp` | **27/27, 0 ignorados** | 22,4 s | 100 | 1 `pgvector:pg18` |
  | `rt-inbox` | **16/16, 0 ignorados** | 58,1 s | 100 | 6 `pgvector:pg18`, 6 `postgres:18`, 6 `rabbitmq:4.3-management` |
  | `scripts` (o `scripts-testes`) | **60/60, 0 ignorados** | 11,2 s | 100 | nenhum |

  Os números são os mesmos da F4b (#384). Saída em
  `~/.cache/buteco-agents/api-logica-pura-fora-do-conteiner/fechamento-tests/`.
- **`openspec validate --specs --strict`:** 116 de 116 válidos.

Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Não há tela: não há
portão de protótipo. Os dois Open Questions da proposta foram respondidos pelo dono antes do
`/opsx:apply` (tarefa 1.1).

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo;
- uma suíte de cada vez, nunca build junto; carga da VM conferida antes; regra assimétrica de
  validade da rodada.

Regras de parada desta change:
- um teste existente do MCP precisar mudar além do mapa do D5 do `design.md` (nome de tipo,
  `using`, `McpConnectionTestFailureReason.Token*` → `OAuthTokenFailureReason.Token*` nos testes
  do cliente, e o `OAuthTokenCaller` do MCP na chamada): **parar e avisar o dono**;
- qualquer motivo, mensagem, status ou nome de client do MCP mudar: parada;
- migração do `apps/api` tocando outra tabela que não `http_tools`: parada.

## 1. Antes de codificar

- [x] 1.1 [docs] Registrar aqui a resposta do dono aos Open Questions 1 (faixas do timeout e do
  limite da resposta) e 2 (sair do OAuth como alteração da URL de token). Resposta diferente da
  proposta muda o `design.md` e a spec antes do código (convenção 9).
  **Respondido em 06/12/2026:** (1) timeout de 1 a 30 s (R8 da #340: o timeout segura o
  `ConversationContextLock`) e resposta de 1.000 a 20.000 caracteres (50.000 são ~12 mil tokens por
  chamada; 500 cortam um objeto JSON simples), padrões 15 s e 8.000; (2) sair do OAuth liberado ao
  Operador ("o Operador não cria nem altera destino"); entrar no OAuth e trocar a URL de token
  continuam só do Admin. Mais duas decisões no mesmo dia: o teste de acordo com o frontend **não**
  lê a tela do MCP e nasce na #347 (fica só a serialização no `apps/api`); a chave nova chega ao
  contêiner pelo compose de produção, com CHANGELOG BREAKING e item de homologação (#336). Design
  (D1, D3, D5, D8) e spec atualizados antes do código.
- [x] 1.2 [apps/api] Reconferir V1 a V5 do `design.md` na árvore do início: mensagem da
  `McpUrlRules`; quem cita o cliente de token; EventIds livres (3300 e 3301); o leitor do frontend
  no `scripts/selecionar-testes.py`; quem configura `Mcp:CredentialEncryptionKey` em teste.
  Diferença corrige o design antes (convenção 9).
  **Feito:** V1 a V5 conferidos na árvore `41c0d09`, sem diferença: a mensagem da `McpUrlRules` é neutra; quem cita o cliente é a lista do V2; EventIds 3300 e 3301 livres; o `selecionar-testes.py` não muda (nenhum teste novo lê o frontend); a chave do MCP vem do `appsettings.Development.json`.
- [x] 1.3 [apps/api, tests] Listar todo host de teste que constrói o `apps/api` (fixtures de
  `apps/api/tests`, `tests/InboxOrchestratorRoundTrip.Tests`, `tests/ApiConnectorsRoundTrip.Tests`,
  `tests/CrossAppTaskStoreCompatibility.Tests`) e de onde cada um tira a configuração: é a lista
  que recebe a chave nova na tarefa 3.3.
  **Feito:** todos os hosts de teste que constroem o `apps/api` (fixtures de `apps/api/tests`, os dois `RoundTripFixture` e o `CrossAppTaskStoreCompatibility`) sobem em `Development` e leem a configuração do `appsettings.Development.json` do `apps/api`; só os testes de boot do emissor sobrescrevem chaves de cifra. A chave nova nesse arquivo cobre todos.

## 2. Baseline (antes de qualquer código; convenção 19, `design.md` D11)

- [x] 2.1 [todos] Worktree limpo destacado em `41c0d09`
  (`.claude/worktrees/342-baseline`). Plano do `scripts/selecionar-testes.py` sobre o diff
  esperado, guardado: a lista de suítes do D11 é conferida contra ele.
  **Feito:** worktree `.claude/worktrees/342-baseline` destacado em `41c0d09`. O plano do `selecionar-testes.py` sobre o diff final pede **tudo** (14 passos), porque a change toca `docker-compose.prod.yml`, `.env.example` e `.env.prod.example`; as suítes a mais entraram na baseline pela 2.3 (`plano-selecao.txt` em `fechamento/`).
- [x] 2.2 [apps/api] Suíte completa do `apps/api` na baseline, saída inteira e `.trx` em
  `~/.cache/buteco-agents/catalogo-de-ferramentas/baseline/`, com threads efetivas do `.trx`,
  veredito, duração e `CPU_Speed_Limit` mínimo e mediano.
  **Feito:** APROVADA, 2197 aprovados e 1 ignorado de 2198, 615 s, 6 threads (`.trx`), `CPU_Speed_Limit` mínimo 39 e mediano 58 (verde conta com a queda, regra assimétrica).
- [x] 2.3 [tests] Suítes completas de `tests/CrossAppTaskStoreCompatibility.Tests`,
  `tests/InboxOrchestratorRoundTrip.Tests` e `tests/ApiConnectorsRoundTrip.Tests` na baseline,
  uma de cada vez, mesmo formato; e as que o plano da 2.1 pedir a mais.
  **Feito:** todas APROVADAS na baseline `41c0d09`: `CrossAppTaskStoreCompatibility` 10/10, `InboxOrchestratorRoundTrip` 16/16, `ApiConnectorsRoundTrip` 12/12; e, pelo plano (tudo): `apps/workers` 493/493, `apps/inbox` 362/362, `apps/connectors` 339 + 1 ignorado de 340, `apps/frontend` 3125/3125 em 221 arquivos, as libs `OutboundDestinations` 126/126 e `ProviderCatalog` 6/6, `tsc -b` e `lint` sem erro. CPU 100 em todas, exceto o frontend (mínimo 62, mediano 67; verde conta). A primeira rodada das libs falhou por caminho de projeto errado no roteiro (`extras-342.sh`), não por teste; guardada em `baseline/r1-extras/`.
- [x] 2.4 [scripts] `check-docs.py` e os testes de `scripts/` na baseline.
  **Feito:** `check-docs.py` OK; testes de `scripts/` 12/12.
- **Depois do rebase sobre `0807ce8` (a #352), antes do push:** baseline medida de novo no worktree `342-baseline`, destacado em `0807ce8`, com o mesmo plano (tudo), em `baseline2/`: `apps/api` 2197 + 1 ignorado de 2198 (484 s, CPU mínima 48, mediana 60, 6 threads); as demais com os mesmos números da baseline original, `check-docs.py`, `scripts/`, `tsc` e `lint` sem erro.

## 3. apps/api — cifra, chave e checagem de boot (D8)

- [x] 3.1 [apps/api] `HttpTools/Security/`: `HttpToolCryptoOptions` (seção `HttpTools`),
  `IHttpToolCredentialCipher` e `AesGcmHttpToolCredentialCipher` sobre o `AesGcmEnvelope`, com
  mensagens próprias que nomeiam `HttpTools:CredentialEncryptionKey`.
- [x] 3.2 [apps/api] `ValidateHttpToolCredentialKey` sobre o host construído, chamada no
  `Program.cs` ao lado das outras checagens: presente, base64, 32 bytes, diferente de
  `Mcp:CredentialEncryptionKey`, `Identity:SigningKeyEncryptionKey` e
  `Identity:TwoFactorEncryptionKey`; mensagem sem valor.
- [x] 3.3 [apps/api, tests] Chave de desenvolvimento em `appsettings.Development.json` (distinta das
  outras) e em cada host da lista da 1.3.
- [x] 3.4 [apps/api] Testes: `AesGcmHttpToolCredentialCipherTests` (ida e volta; valor gravado
  sem o texto claro) e `HttpToolCredentialKeyStartupValidationTests` (ausente, base64 inválido, 16
  bytes, igual a cada uma das três outras, composição real sobe), com a mensagem sem valor.

## 4. apps/api — o cliente de token sai do MCP (D5, D7)

- [x] 4.1 [apps/api] Mover para `OutboundAuth/` com o mapa do D5: `OAuthTokenClient`,
  `OAuthClientCredentialsConfiguration` (`TargetUrl`), `OAuthTokenResult`, `OAuthResource`,
  `OAuthRedaction`; criar `OAuthTokenFailureReason` (os cinco do token) e
  `OAuthTokenCaller(HttpClientName, AfterFailure)`. Texto das mensagens igual, com o fecho vindo
  do caller. `McpServers/OAuth/` some.
- [x] 4.2 [apps/api] `McpConnectionTester`: o caller do MCP (`"McpOAuthToken"` e " Nenhuma
  requisição foi feita ao servidor MCP.") e a tradução por nome, com `switch` exaustivo, para
  `McpConnectionTestFailureReason`. `Program.cs`: o client do MCP com o mesmo nome e a mesma
  configuração.
- [x] 4.3 [apps/api] `OutboundAuthHeaderRules.ValidateHeaderName(name, reserveMcpPrefix)` e
  `OutboundAuthValidation.Validate` repassando o parâmetro; os três pontos do MCP passam `true`.
- [x] 4.4 [apps/api] Testes do MCP só pelo mapa do D5; testes novos:
  `OAuthTokenFailureReasonMappingTests` (cada membro tem par de mesmo nome nos dois enums de fio, e
  as duas traduções o devolvem) e `OutboundAuthHeaderRulesMcpPrefixTests` (com `true` recusa
  `Mcp-Chave` com a mensagem de hoje; com `false` aceita; `Host` recusado nos dois).

## 5. apps/api — a entidade, a migração e as rotas (D1, D2, D3, D4, D6)

- [x] 5.1 [apps/api] `HttpTool` (construtor, `UpdateDetails` com `OutboundCredentialBinding.Decide`,
  `SetEncryptedCredential`, `Activate`, `Deactivate`), mapeamento em `AppDbContext` (tabela
  `http_tools`, enums por nome) e a migração `AddHttpTools`; `has-pending-model-changes` sem
  mudança depois.
- [x] 5.2 [apps/api] `HttpToolRules`: nome, URL base (`McpUrlRules`), faixas dos limites, mensagens
  da Ferramenta; validação da autenticação por `OutboundAuthValidation.Validate` com
  `defaultSendResource: false` e `reserveMcpPrefix: false`.
- [x] 5.3 [apps/api] `HttpToolDestinationChange`: a regra do D3 (URL base; URL de token efetiva)
  sobre a comparação de `OutboundCredentialBinding.Differs`, com o comentário do motivo citando
  `GHSA-3j3v-pm5v-5jqv` só pelo identificador.
- [x] 5.4 [apps/api] Comandos e consultas: criar, listar (`CreatedAt`, desempate por `Id`),
  detalhar, atualizar (ordem `400` → `404` → `403` → `400` de credencial; política pelo
  `UrlChangeCredentialPolicyResolver`; eventos 3300 e 3301 sem caminho, query nem credencial),
  ativar e desativar. `HttpToolResponse` sem credencial.
- [x] 5.5 [apps/api] `HttpToolEndpoints` com as rotas do D2, papel gravado no `POST`, no `PUT`
  (quando muda destino) e no `token-test` não salvo; `MapHttpToolEndpoints` no `Program.cs`.
- [x] 5.6 [apps/api] `RoleRoutes`: as linhas do D2; `RoleMatrixTests`: as mesmas linhas na matriz
  escrita à parte; a checagem de boot existente sobe com a composição real.

## 6. apps/api — o teste de token (D5, D7, D9)

- [x] 6.1 [apps/api] `HttpToolTokenTestFailureReason` (sete membros, `JsonStringEnumConverter`),
  `HttpToolTokenTestResult` e `HttpToolTokenTester`: só OAuth (`400` em `authType` nos outros),
  `SavedConfigurationProblem` → `Unknown`, decifra com falha → `CredentialDecryptionFailed`, pedido
  pelo caller `("HttpToolOAuthToken", "")`, `resource` da URL base só com `oauthSendResource`.
- [x] 6.2 [apps/api] `Program.cs`: client `"HttpToolOAuthToken"` com `GuardedConnect`, opções de
  `Mcp:Destinations`, `ConnectTimeout` de 5 s e `Timeout` infinito.
- [x] 6.3 [apps/api] `HttpToolTokenTestFailureReasonWireTests` (D5): o conjunto exato dos sete nomes
  pela serialização da Minimal API, escrito à parte no teste, e o `failureReason` como string no JSON
  bruto de uma resposta real. Nenhum arquivo do frontend é lido.
- [x] 6.4 [apps/api] `HttpClientHeaderRedactionTests`: o client `"HttpToolOAuthToken"` existe no
  container de produção e redige `Authorization`.

## 7. apps/api — testes de comportamento (spec `http-tool-catalog` e `route-roles`)

- [x] 7.1 [apps/api] `HttpToolEndpointsTests`: cadastro com as quatro autenticações e os padrões,
  validação (nome, URL base, credencial, limites), lista e desempate (inserção em ordem oposta à
  dos ids), consulta, `404`, atualização, limites ausentes no `PUT`, ativar, desativar, inativa
  editável, `DELETE` `405`, enums gravados por nome no banco.
- [x] 7.2 [apps/api] `HttpToolDestinationRoleTests`: Operador trocando URL base, URL de token e
  entrando no OAuth (`403`, `title`, linha relida igual em todos os campos, nada gravado); Operador
  saindo do OAuth com credencial nova (`200`) e sem ela (`400`, nada gravado); só espaço nas pontas
  passa; Admin passa; Admin rebaixado com token `admin` recusado no `POST`, no
  `PUT` e no `token-test` não salvo; token sem usuário segue quem não é Admin.
- [x] 7.3 [apps/api] `HttpToolCredentialTests`: Operador trocando o client id sem secret (`400`, a
  mensagem da Ferramenta); Admin trocando a URL base sem credencial (mantida, log `Information` com
  origens, sem caminho, query nem credencial); troca de tipo exige credencial; `None` remove;
  `Mcp-Chave` aceito; `Host` recusado; CR/LF recusado.
- [x] 7.4 [apps/api] `HttpToolTokenTestEndpointsTests` com servidor de autorização falso: sucesso
  sem token no corpo; `resource` ausente por padrão e presente com `true`; os cinco motivos do token
  com as mensagens sem fecho; destino bloqueado sem conexão e sem o endereço; 307 não seguido; dois
  testes, dois pedidos; `CredentialDecryptionFailed`; Operador no não salvo recebe `403` sem
  conexão; Ferramenta sem OAuth `400` sem conexão; o pedido sai pelo client `"HttpToolOAuthToken"`.
- [x] 7.5 [apps/api] Sentinela `sentinela-342` (D11): cadastro, edição, `400`, os dois testes de
  token com o servidor ecoando o secret em `error_description`; nenhum corpo e nenhuma linha de log
  capturada contém a marca nem o valor cifrado.
- [x] 7.6 [apps/api] Cenários de `route-roles`: "Ferramentas por papel" e "Operador testa o token
  da Ferramenta salva, e não o da configuração não salva".

## 8. Configuração e documentação

- [x] 8.1 [deploy] `docker-compose.prod.yml` (serviço `api`):
  `HttpTools__CredentialEncryptionKey: ${HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY:?…}`;
  `.env.prod.example` e `.env.example` (ambiente local) com a variável, como gerá-la e distinta das
  outras.
- [x] 8.1a [deploy] Conferência antes do archive (#336): `docker compose -f docker-compose.prod.yml
  --env-file <env de teste> config` mostra `HttpTools__CredentialEncryptionKey` no serviço `api`; e
  sem a variável o `config` recusa com a mensagem do `:?`. Saída guardada sem o valor.
  **Feito:** `podman-compose -f docker-compose.prod.yml --env-file <teste> config`: a variável aparece só no serviço `api`; sem ela, `exit 1` com "defina HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY — use --env-file .env.prod" (`fechamento/compose-config.txt`, sem o valor).
- [x] 8.2 [docs] `docs/configuration.md` (a chave, a checagem de boot, distinta das outras) e
  `docs/deployment.md` (passo de atualização: gerar a chave, pô-la no `.env.prod` e conferir que ela
  chega ao contêiner do `api` antes de dar a atualização por feita).
- [x] 8.2a [docs] `CHANGELOG.md`, `[Unreleased]`: entrada **BREAKING** da variável nova, com o que
  acontece sem ela (o `api` não sobe, mensagem nomeando a chave) e o passo de `docs/deployment.md`.
- [x] 8.4 [deploy, apps/api] Achado no fechamento (design, Divergências): `http-tools` no bloco do
  `apps/api` do `apps/frontend/deploy/nginx.conf`; as oito rotas na lista de
  `FederatedClientWithoutProviderTests`; o delta de `server-deployment`.
  **Feito:** reprovada a 1ª rodada do `apps/api` pelo `NginxRouteCoverageTests` ('http-tools' sem bloco) e
  pelo `FederatedClientWithoutProviderTests` (8 rotas a mais), corrigida.
- [x] 8.3 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: modelo de domínio da `HttpTool`; a convenção 3
  passa a contar quatro cifradores no `AesGcmEnvelope`; a exclusão (D6) na seção "Exclusão: catálogo
  × conteúdo"; o cliente de token em `OutboundAuth/`.

## 9. Fechamento

- [x] 9.1 [todos] Provas, uma suíte de cada vez, no formato da baseline, em
  `~/.cache/buteco-agents/catalogo-de-ferramentas/fechamento/`: `apps/api` completo; as três de
  `tests/`; `check-docs.py` e testes de `scripts/`; o plano do `selecionar-testes.py` sobre o diff
  final. `compare-trx.py`: nenhum teste da baseline ausente nem reprovando; a sobra só de testes
  novos desta change. `asserts-342.py` (cópia do `asserts-341.py` com o mapa do D5): zero linha de
  asserção alterada além do mapa. Varredura do diff: nenhum `EventId`, `EventName`, template de
  `LoggerMessage` ou `HttpClientName` do MCP mudou. Guardas G1 a G11 pelo `guardas-342.py` (cópia
  do `guardas-341.py` com os caminhos novos) e G12 a G20 (D11), cada um reintroduzindo só o defeito
  nomeado, restaurado de cópia com sha256 conferido, com o resultado e o que voltou registrados
  aqui. `openspec validate catalogo-de-ferramentas --strict`.
  **Feito:** em `~/.cache/buteco-agents/catalogo-de-ferramentas/fechamento/`. `apps/api`: 2 rodadas, 0 inconclusivas, 6 threads. A 1ª (CPU mínima 48) **reprovou por dois casos que a change mudou**, `NginxRouteCoverageTests` e `FederatedClientWithoutProviderTests` (tarefa 8.4), corrigida (rodada em `fechamento/r1-api/`); a 2ª: 2312 aprovados e 1 ignorado de 2313, 470 s, CPU mínima 58 e mediana 65. Todas as outras do plano (tudo) iguais à baseline: `workers` 493, `inbox` 362, `connectors` 339 + 1, `CrossApp` 10, `InboxOrchestrator` 16, `ApiConnectors` 12, libs 126 e 6, frontend 3125 em 221 arquivos, `tsc` e `lint` sem erro; `inbox` e `connectors` rodaram de novo depois do nginx. `compare` dos `.trx`: nenhum nome da baseline ausente; no `apps/api`, 115 novos, todos da change; no `connectors`, 5 casos com GUID gerado no nome, os mesmos. `asserts-342.py`: zero linha de asserção alterada em 9 arquivos, uma linha nova (o teste do client da Ferramenta). Varredura: nenhum `EventId`, `EventName` ou template do MCP mudado; `"McpOAuthToken"` só mudou de classe (`varredura-eventos.txt`). Guardas G1 a G20: os vinte reprovaram com só o defeito nomeado, e cada arquivo voltou com o sha256 de antes (`fechamento/guardas/resultado.json`; números no `02`). `openspec validate --strict`: válida.
  **Depois do rebase sobre `0807ce8`:** uma rodada de cada suíte do plano na branch rebaseada (`c512782`), em `fechamento2/`: `apps/api` 2312 + 1 ignorado de 2313 (405 s, CPU mínima 62, mediana 69, 6 threads), 115 novos, todos da change, nenhum nome da `baseline2` ausente; as demais iguais à `baseline2` por nome (no `connectors`, os 5 casos de GUID); `asserts-342.py` contra `0807ce8`: zero diferença em 10 arquivos; `openspec validate --specs --strict` 108 válidas. A `main` não trouxe código nem migração; G1 a G20 não rodaram de novo.
- [ ] 9.2 [docs] `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` escritos **antes** do archive, com o
  que foi medido, a linha "`apps/api`: N rodadas, M inconclusivas, K threads", o **BREAKING** de
  implantação e as dívidas de nome que ficam (D7). Archive com sync das specs; push e PR com
  `Closes #342`, só com a autorização do dono. **Pós-merge, na issue de cada uma:**
  - **#343**: a releitura do V8 (D6): exclusão real da operação condicionada à #345, FK para a
    Ferramenta em `Restrict`; a descrição da Ferramenta fora da prévia "O que o agente vê"; o
    junte da URL base com o path (a URL base aceita query).
  - **#345**: a cifra do worker com `HttpTools:CredentialEncryptionKey` e a checagem de boot dela
    no `apps/workers` (R9); o acordo em `tests/CrossAppTaskStoreCompatibility.Tests` (D10); o
    catálogo e a impressão do alvo OAuth; o `"McpOAuthToken"` do worker; o uso de
    `defaultTimeoutSeconds` e `responseMaxCharacters`; a descrição nunca no modelo.
  - **#347**: a delta de `panel-roles` (D12); **pendência**: o teste de acordo de fio de
    `HttpToolTokenTestFailureReason` contra a lista própria da tela da Ferramenta, que esta change
    não criou para não prender a Ferramenta à tela do MCP (D5), e a entrada dele como leitor do
    frontend no `scripts/selecionar-testes.py`; o `403` com `title` da troca de destino; o teste não
    salvo só para o Admin; a saída do OAuth liberada ao Operador.
  **Archive feito (06/12, 2026-12-07 em UTC no nome da pasta), com sync:** `http-tool-catalog` criada (14 requisitos; `Purpose` escrito depois), `route-roles` e `server-deployment` com 1 requisito modificado cada. `02` e `CHANGELOG.md` escritos antes, `check-docs.py` OK. Push, PR e os comentários de pós-merge aguardam.

## 10. Homologação (pós-merge, fora do PR)

A lista vai em `rascunhos/HOMOLOGACAO-342.md`, escrita antes do archive e levada para o corpo do PR.

- [ ] 10.1 [homologação] Antes de subir a versão: `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY` no
  `.env.prod`, gerada com `openssl rand -base64 32` e diferente das outras chaves.
- [ ] 10.2 [homologação] Depois de subir: a variável `HttpTools__CredentialEncryptionKey` presente
  no contêiner do `api`, conferida sem imprimir o valor (por exemplo, o comprimento dela com
  `printenv` dentro do contêiner), e o `api` saudável. É a conferência que a #336 pede.
- [ ] 10.3 [homologação] Pela API, com o token do Admin: cadastrar uma Ferramenta `None` contra um
  host `.invalid` ou `.test`, editar, desativar e reativar; com o token de um Operador, a troca da URL
  base recebe `403`.

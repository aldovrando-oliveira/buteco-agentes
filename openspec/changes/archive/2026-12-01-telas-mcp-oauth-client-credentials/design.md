# Design: tela do tipo OAuth client credentials (#310)

## Context

A #161 entregou o tipo de autenticação `OAuthClientCredentials` no `apps/api` e no `apps/workers`
(merge `f288f11`, PR #331) e deixou a tela para esta change (D13 do design da #161). O protótipo foi
aprovado antes do backend e é requisito de entrada: canvas
https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK, versão `1796015944-5763` (o canvas informa
`1796015983-04ff`, mesmo conteúdo, conferido pelos sha256). Os quadros estão copiados sem edição em
`design/`; o `PROTOTIPO.md` com as decisões do dono e as regras de uso fica no archive da #161
(`openspec/changes/archive/2026-11-30-mcp-autenticacao-oauth-client-credentials/design/PROTOTIPO.md`)
e vale para esta change como está.

Escopo: só `apps/frontend`. Lacuna da API ou divergência entre protótipo e API vira registro e para
para o dono; nenhuma mudança de backend entra aqui.

**Nome da change: `telas-mcp-oauth-client-credentials`.** A casa nomeia o par de tela de uma change
de backend com o prefixo `telas-` e o tema: `provedores-federados-google` (backend, #189) teve
`telas-login-google` (#190) e `telas-contas-federadas` (#279)
(`openspec/changes/archive/2026-11-14-telas-*`). O worktree e a branch seguem o nome pedido na
rodada (`.claude/worktrees/mcp-oauth-tela`, `feat/310-mcp-oauth-tela`).

### Verificações (convenção 6)

Tudo lido no worktree desta change, criado de `origin/main` = `f288f11`. Nada de memória da #161.

**V1. O protótipo.** Os cinco arquivos do archive da #161 copiados para `design/` sem edição, e os
sha256 conferidos com `shasum -a 256` contra os informados pelo dono:

| arquivo | sha256 | confere |
|---|---|---|
| `Main.dc.html` | `55efc475c4cad6cdbb48328bea252444acb67d56cee3599742b8c570562c616a` | sim |
| `Erros.dc.html` | `70f274fc561802d399381f649d9861513062bcf927ddbc3fc3a79bbbb1f72bc1` | sim |
| `Testes.dc.html` | `6ddca9adf410a5a08322121bd7f5f5a14b94797e12af661addcbf0ac2a7bd75e` | sim |
| `Detalhe.dc.html` | `0022b1e957ecaf71a63739643dbaff047a87f55274d16c9c91e22bfcb6c1c018` | sim |
| `canvas.json` | `7222f4716f565bbf39ebdfbcd09377e3a644a581cb730e7cf268312676a32fb0` | sim |

O `BRIEFING-PROTOTIPO.md` e o `PROTOTIPO.md` do archive não foram copiados (não fazem parte dos cinco
pedidos); são lidos de lá.

**V2. O contrato da API mesclada.** Lido no código e nas specs vivas `mcp-server-catalog` e
`mcp-oauth-client-credentials`.

- **Nomes de fio** (fixados por `JsonPropertyName`, porque a política camelCase geraria
  `oAuthTokenUrl`): `oauthTokenUrl`, `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`,
  `oauthAudience`, `oauthSendResource`, iguais no pedido
  (`apps/api/src/Buteco.Api/McpServers/Requests/CreateMcpServerRequest.cs:16-21`; o `Update` e o
  `TestMcpServerConfigRequest` usam os mesmos) e na resposta (`Responses/McpServerResponse.cs:25-30`).
  O tipo vai como `"OAuthClientCredentials"` (`Entities/McpServerAuthType.cs:24`). O método vai como
  `"ClientSecretBasic"` ou `"ClientSecretPost"`, sem diferenciar caixa na entrada
  (`Validation/McpOAuthRules.cs:107-124`) e com o nome do membro na saída.
- **Obrigatoriedade e defaults:** `oauthTokenUrl` e `oauthClientId` obrigatórios em toda gravação e no
  teste não salvo; `oauthScope` e `oauthAudience` opcionais; `oauthClientAuthMethod` ausente vale
  `ClientSecretBasic` (`McpOAuthRules.cs:109-113`); `oauthSendResource` ausente ou `null` vale `true`
  (`Endpoints/McpServerEndpoints.cs:346-362`). A credencial é o client secret: obrigatória no cadastro
  e no teste não salvo (`McpServerEndpoints.cs:240-243`, `:370-374`), em branco mantém na edição.
  **Atenção:** `oauthScope: ""` e `oauthAudience: ""` são **recusados** (`McpOAuthRules.cs:93` e
  `:103` exigem comprimento maior que zero quando o campo vem); o campo em branco tem de ir ausente.
  Os seis campos com outro tipo são ignorados e gravados nulos (`Entities/McpServer.cs:157-166`).
- **Mensagens de validação, campo a campo** (`McpOAuthRules.cs`; montadas em
  `McpServerEndpoints.cs:313-365`):

  | campo do 400 | mensagem | linha |
  |---|---|---|
  | `oauthTokenUrl` | "Informe a URL de token do servidor de autorização." | `:14` |
  | `oauthTokenUrl` | "A URL de token precisa começar com https://." | `:15` |
  | `oauthTokenUrl` | "A URL de token não pode ter fragmento (#)." | `:16` |
  | `oauthTokenUrl` | "A URL de token não pode ter usuário e senha. Informe o client id e o secret nos campos abaixo." | `:17` |
  | `oauthClientId` | "Informe o client id emitido pelo serviço." | `:18` |
  | `oauthClientId` | "O client id só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim." | `:19` |
  | `credential` | "O client secret é obrigatório para o tipo de autenticação informado." | `:20` |
  | `credential` | "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente." (edição, ver abaixo) | `:21` |
  | `credential` | "O client secret só pode ter caracteres ASCII visíveis ou espaço, sem quebra de linha nem caractere de controle." | `:22` |
  | `credential` | "O client secret não pode começar nem terminar com espaço." | `:23` |
  | `oauthScope` | "O escopo só pode ter caracteres visíveis, sem aspas nem barra invertida, separados por um espaço." | `:24` |
  | `oauthAudience` | "A audience só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim." | `:25` |
  | `oauthSendResource` | "O envio do parâmetro resource precisa ser true ou false." | `:26` |
  | `oauthClientAuthMethod` | "A forma de autenticação do cliente é inválida. Valores aceitos: ClientSecretBasic, ClientSecretPost." | `:28-29` |

- **Os seis motivos e as mensagens** (`Connectivity/McpConnectionTestFailureReason.cs:31-46`; textos em
  `OAuth/McpOAuthTokenClient.cs` e `Connectivity/McpConnectionTester.cs`):

  | `failureReason` | `message` | linha |
  |---|---|---|
  | `TokenEndpointBlocked` | "O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita." | `McpOAuthTokenClient.cs:35` |
  | `TokenEndpointUnavailable` | "Não foi possível obter o token em `<host>`: `<causa>`. Nenhuma requisição foi feita ao servidor MCP." (causa `HTTP <status>`, `tempo esgotado (5 s)` ou o texto de categoria de rede) | `:250`, `:69`, `:150` |
  | `OAuthClientRejected` | "O servidor de autorização `<host>` recusou o cliente (`<status>`[, `<error>`]). Nenhuma requisição foi feita ao servidor MCP." | `:139` |
  | `TokenRequestRejected` | "O servidor de autorização `<host>` recusou o pedido de token (`<status>`[, `<error>`]).[ Se o servidor de autorização não aceita o parâmetro resource, desligue o envio dele.] Nenhuma requisição foi feita ao servidor MCP." | `:147`, `:36` |
  | `TokenResponseInvalid` | "A resposta do endpoint de token `<host>` não pode ser usada: `<o que faltou>`. Nenhuma requisição foi feita ao servidor MCP." | `:245` |
  | `AccessTokenRejected` | "O servidor MCP recusou o token obtido (HTTP `<status>`)." | `McpConnectionTester.cs:138` |

  A configuração salva que não pode ser usada sai como `Unknown`, com "A configuração OAuth salva para
  este servidor não pode ser usada (`<campo>`). Edite o servidor e salve a configuração de novo.
  Nenhuma requisição foi feita." (`McpConnectionTester.cs:115-118`, `McpOAuthRules.cs:145-146`).
  `HostUnreachable` e `RedirectRefused` continuam valendo, com as mensagens de
  `Connectivity/McpFailureClassification.cs:25` e `:32`.
- **A mensagem do 400 da edição:** com o tipo OAuth mantido, a Url do servidor, a `oauthTokenUrl` ou
  o `oauthClientId` diferentes dos gravados e o secret em branco, quem não é Admin pelo papel gravado
  recebe 400 em `credential` com a mensagem de `McpOAuthRules.cs:21`
  (`McpServerEndpoints.cs:379-385`). A comparação dos três é uma só, `McpServer.Differs`: ordinal,
  depois de remover das pontas a lista de `McpUrlRules.TrimEdges` (`Entities/McpServer.cs:105-155`,
  `:111` para os dois campos OAuth). Mudar só escopo, audiência, método ou envio do `resource` mantém
  o secret (`McpServer.cs:104`).
- **Regra por papel:** com o secret em branco, o endpoint relê do banco se quem chama é Admin
  (`CurrentUser.FindAdminAsync`, `McpServerEndpoints.cs:121-132`); sendo, o secret salvo é mantido com
  os valores novos e o `apps/api` registra a troca no log (`UpdateMcpServerCommandHandler.cs:66-68`,
  `:118-122`). A mesma política da Url dos tipos existentes vale para os três campos, sem decisão a
  mais (`McpServerEndpoints.cs:134-135`).

**V3. A tela de hoje** (`apps/frontend/src/features/mcp-servers/`):

| arquivo | o que faz com o tipo de autenticação | onde o tipo novo quebra ou fica sem tratamento |
|---|---|---|
| `types/mcpServer.ts` | união `McpServerAuthType` de três (`:1`); `McpServer` sem campos OAuth (`:3-15`); `CreateMcpServerInput`/`TestMcpServerConfigInput` sem eles (`:17-34`); união de motivos com sete (`:37-44`) | o tipo, os seis campos e os seis motivos não existem; o `as` dos dados da API esconde o valor novo |
| `utils/authTypeLabels.ts` | `Record` exaustivo de rótulos (`:12-16`) | sem a chave, o rótulo sai `undefined`, que é o rótulo vazio da janela |
| `components/McpServerForm.tsx` | cartões de três (`:86-92`), colunas 1 ou 3 (`:102`), aviso de Url por tipo e papel (`:142-143`, `:376-394`), obrigatoriedade local (`:175-202`), modo do teste (`:220-228`), comparação do último teste (`:238-245`), checagem antes do teste (`:277-293`), payload do teste (`:303-309`) e do envio (`:337-349`), avisos de troca de tipo (`:358-366`, `:450-457`), campo de credencial (`:473-500`), caixa do `CustomHeader` (`:515-538`), notas do teste (`:540-562`), alerta do 400 do teste (`:573-586`); campos que recebem 400 do teste (`:81`) | não há cartão nem campos OAuth; um servidor OAuth aberto na edição perde a configuração no envio (400); o aviso de Url mudada diria "credencial" e ignoraria a URL de token e o client id; um 400 em `oauthScope` iria para o alerta e não para um campo |
| `McpServerForm.tsx:502-514` (comentário da caixa) | afirma que a caixa "Como a credencial sai em cada requisição" fica falsa se "a #161 trocar a forma (token obtido e renovado)" | a caixa continua verdadeira (só aparece com `CustomHeader`, e a #161 não mudou a montagem dele, D5 da #161); a cláusula do gatilho é que ficou errada. O tipo novo precisa da caixa própria |
| `components/ConnectionTestResultAlert.tsx` | `Record` exaustivo de orientações (`:23-38`); sucesso com texto único (`:45-46`); motivo nulo com texto neutro (`:49`) | sem as seis chaves, a orientação sai vazia; um motivo futuro também sairia vazio (o `Record` só protege em tempo de compilação) |
| `utils/connectionTestMode.ts` | `saved`/`unsaved`/`blocked` por tipo, credencial e Url (`:42-60`) | não conhece URL de token nem client id: com OAuth, mudar só a URL de token e deixar o secret em branco testaria a configuração salva, que é outra |
| `utils/urlChanged.ts` | a lista de espaços das pontas igual à da API (`:14-17`) e a comparação (`:19-29`); lida pelo teste de acordo da lib (`libs/OutboundDestinations.Tests/EdgeSpaceListAgreementTests.cs:15-18`) e pela seleção de testes (`scripts/selecionar-testes.py:55`) | nada quebra; é a peça a reaproveitar para os dois campos OAuth |
| `components/McpServerConfigCard.tsx` | rótulo do tipo (`:31-35`), linha "Header" só com `CustomHeader` (`:42-54`), linha "Credencial" com qualquer tipo que não `None` (`:60-66`) | rótulo vazio; nenhuma linha da configuração OAuth; a linha do secret diz "Credencial" |
| `components/McpServerTable.tsx` | rótulo do tipo (`:83`) | rótulo vazio |
| `pages/McpServerCreatePage.tsx` | 400 vira erros por campo (`:12-19`, `:37-42`) | nada específico; os campos novos chegam pelo mesmo mapa |
| `pages/McpServerEditPage.tsx` | papel por `usePermissoes()` (`:28`, `:92`); `initialValues` com nome, descrição, Url, tipo e header (`:94-100`) | os seis campos salvos não chegam ao formulário |
| `pages/McpServerDetailPage.tsx` | re-teste salvo e `ConnectionTestResultAlert` (`:80-96`, `:168`) | o alerta não sabe o tipo, e o sucesso do OAuth teria o texto genérico |
| `api/mcpServersApi.ts` | `JSON.stringify` do input (`:77-89`, `:99-106`) | nada; serializa o que o tipo tiver |

**V4. Fora da pasta.** Busca no `apps/frontend/src` por `McpServerAuthType`, `authTypeLabels`,
`McpConnectionTestFailureReason`, `failureReason`, `authType` e pelos nomes dos motivos:

| lugar | o que lê | entra no escopo? |
|---|---|---|
| `features/agents/components/AgentMcpServerRow.tsx:84`, `:118` | Url, nome e estado do servidor; na falha da descoberta, só a `message` | não: não lê tipo nem motivo; a `message` OAuth já é texto de produto |
| `features/agents/components/AgentToolsTab.tsx:118-125` | no 502 do vínculo, o `title` e o `detail` do ProblemDetails | não: mostra o texto da API (spec `agent-mcp-binding-ui`, "Tratamento do erro atômico de validação (502)"); o 502 de um servidor OAuth chega pelo mesmo caminho (cenário "Falha do token no vínculo de agente" de `mcp-server-catalog`) |
| `features/mcp-servers/components/McpServerToolsCatalog.tsx:77` | a `message` da descoberta | não: idem |
| `features/inventory/pages/InventoryPage.test.tsx:80` | `authType: 'BearerToken'` numa fixture de teste | não: fixture, sem leitura de produto |
| `features/knowledge-bases/*` | `failureReason` de indexação de documento | não: outro domínio |

A spec `agent-mcp-binding-ui` não cita tipo nem motivo de servidor MCP, só a `message` e o 502. A spec
`panel-roles` não cita a permissão de manter a credencial. Única spec de UI afetada:
`mcp-server-catalog-ui`.

**V5. O papel na tela.** O papel vem do claim `role` do id token (`auth/roles.ts:22-25`) e vira
permissões (`:82-86`). A #324 criou `manterCredencialAoMudarUrl`, `true` só para o Admin
(`roles.ts:51-56`, `:64`, `:71`, `:78`); a página de edição a lê por `usePermissoes()`
(`auth/session.ts:73-75`; `McpServerEditPage.tsx:28`) e a passa como `keepsCredentialOnUrlChange`
(`:92`; `McpServerForm.tsx:60-63`). Os testes simulam o papel com `signInAsRole`
(`src/test/authFakes.ts:144-150`), o mecanismo real da sessão. A regra da API para os três campos OAuth
é a mesma da Url (V2, último item), então a tela do tipo OAuth usa **esta mesma permissão**, sem outra.

**V6. Conferência frase a frase** do protótipo contra a API mesclada e o produto. Origem: **API** (a
frase é constante da API, citada), **tela-P** (texto só de tela, do protótipo, novo nesta change),
**tela-H** (texto de tela que já existe no produto, citado), **simulação** (regra 5 do `PROTOTIPO.md`,
não vira produto). "Afirma" lista o fato do sistema que a frase afirma, quando afirma algum.

*Quadro `Main` (formulário)*

| # | frase ou elemento | origem | afirma / confere |
|---|---|---|---|
| M1 | "Novo servidor MCP" / "Editar servidor MCP" | tela-H (`McpServerCreatePage.tsx:54`, `McpServerEditPage.tsx:84`) | — |
| M2 | "Servidores MCP" (volta) | tela-H (`McpServerCreatePage.tsx:53`) | — |
| M3 | "Nome", "Url", placeholders | tela-H (`McpServerForm.tsx:400-421`) | placeholder da Url do quadro difere; fica o do produto (precedente P8 da #168) |
| M4 | "Autenticação" (rótulo de seção) | tela-H (`McpServerForm.tsx:424`) | — |
| M5 | "Tipo de autenticação" | tela-H (`McpServerForm.tsx:427`) | — |
| M6 | "Nenhuma", "Bearer Token", "Token em header customizado" e as três descrições | tela-H (`authTypeLabels.ts:13-15`, `McpServerForm.tsx:87-89`) | iguais ao produto |
| M7 | "OAuth (client credentials)" | tela-P (decisão 1 do dono) | — |
| M8 | "Obtém o token com client id e secret e o envia em Authorization: Bearer." | tela-P | pedido de token e `Authorization: Bearer` (`McpConnectionTester.cs:204`; spec `mcp-oauth-client-credentials`, "Pedido de token ao endpoint configurado") — confere |
| M9 | "Ao salvar, a credencial atual (`<tipo salvo>`) é apagada. Ela não fica guardada sem uso." | tela-H (`McpServerForm.tsx:453-454`) | com OAuth salvo: a credencial é apagada na ida para `None` (`McpServer.cs`, `UpdateDetails`) — confere; a configuração OAuth também é apagada (`McpServer.cs:157-166`) e a frase não diz (Q2) |
| M10 | "O tipo mudou de `<salvo>` para `<atual>`. Informe a credencial nova: a credencial salva era do tipo anterior e não é reaproveitada." | tela-H (`McpServerForm.tsx:362-363`) | troca entre tipos com credencial exige credencial nova, nos dois sentidos com OAuth (spec `mcp-server-catalog`, "Atualização", item da troca de tipo) — confere |
| M11 | "URL de token", "O endpoint do servidor de autorização que emite o token, como está na documentação do serviço. Só https.", placeholder `https://auth.exemplo.com/oauth/token` | tela-P | "Só https" (`McpOAuthRules.cs:39-42`) — confere |
| M12 | "A URL de token precisa começar com https://." / "… não pode ter fragmento (#)." / "… não pode ter usuário e senha. Informe o client id e o secret nos campos abaixo." | API (`McpOAuthRules.cs:15-17`) | no produto, só pelo 400 (regra 4 do `PROTOTIPO.md`; DP4) |
| M13 | "Informe a URL de token do servidor de autorização." | API (`McpOAuthRules.cs:14`) e obrigatoriedade local com o mesmo texto | — |
| M14 | "Client ID", "O identificador do cliente emitido pelo serviço. Não é segredo: aparece no detalhe do servidor.", placeholder `buteco-agentes` | tela-P | o client id volta na resposta (`McpServerResponse.cs:26`) e o detalhe passa a mostrá-lo (D9) — confere |
| M15 | "Informe o client id emitido pelo serviço." | API (`McpOAuthRules.cs:18`) e obrigatoriedade local com o mesmo texto | — |
| M16 | "Client secret" (rótulo) | tela-P | — |
| M17 | placeholder "Client secret" / "Deixe em branco para manter o client secret atual" | tela-P (padrão de `McpServerForm.tsx:476-479`) | em branco mantém, com o tipo mantido (V2) — confere |
| M18 | descrição "Enviado cifrado (AES-GCM) e nunca retorna na API." / "Deixe em branco para manter o client secret atual." | tela-P (padrão de `McpServerForm.tsx:481-485`) | o secret é a credencial, cifrada pelo mesmo `IMcpCredentialCipher` e fora da resposta (`McpServerResponse.cs:6-9`) — confere |
| M19 | "O client secret é obrigatório para o tipo de autenticação informado." | API (`McpOAuthRules.cs:20`) e obrigatoriedade local no cadastro com o mesmo texto | — |
| M20 | "Informe a credencial nova para o tipo OAuth (client credentials)." | tela-H (padrão de `McpServerForm.tsx:193`) | — |
| M21 | "Informe o client secret de novo para salvar esta alteração." | tela-P (padrão de `McpServerForm.tsx:196-198`) | o 400 da API para o Operador (V2) — confere |
| M22 | "Mudou `<lista>`." com a lista "a Url do servidor MCP", "a URL de token", "o client id"; dois itens com "e", três com vírgula e "e" | tela-P | os três campos da regra (`McpServer.cs:111`) — confere |
| M23 | Admin: "Ao salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo." | tela-P | Admin pelo papel gravado mantém o secret (`McpServerEndpoints.cs:121-132`, `McpServer.cs:130-132`) — confere |
| M24 | Operador: "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente." | API (`McpOAuthRules.cs:21`), repetida no aviso | — |
| M25 | Operador: "Sem o secret, um Admin pode fazer esta troca mantendo o salvo." | tela-P | idem M23 — confere |
| M26 | "Escopo", "Opcional. Um ou mais escopos separados por espaço. Em branco, o pedido de token vai sem escopo.", placeholder `mcp:read mcp:tools` | tela-P | `scope` só quando presente (`McpOAuthTokenClient.cs:80-83`) — confere, se o branco for enviado ausente (D4) |
| M27 | "O escopo só pode ter caracteres visíveis, sem aspas nem barra invertida, separados por um espaço." (quadro `Erros`) | API (`McpOAuthRules.cs:24`) | só pelo 400 |
| M28 | "Audiência", "Opcional. Vai no parâmetro audience do pedido de token. Preencha se o servidor de autorização exigir.", placeholder `https://api.exemplo.com` | tela-P | `audience` só quando presente (`McpOAuthTokenClient.cs:85-88`) — confere, com o branco ausente (D4) |
| M29 | erro de `oauthAudience` | API (`McpOAuthRules.cs:25`), **fora do protótipo** | a mensagem diz "A audience" e o rótulo é "Audiência" (Q3) |
| M30 | "Como o cliente se autentica no endpoint de token" | tela-P | — |
| M31 | "Header Authorization: Basic" / "Padrão. O client id e o secret vão no header do pedido de token." | tela-P | default `ClientSecretBasic` e Basic sem os dois no corpo (`McpOAuthRules.cs:109`; `McpOAuthTokenClient.cs:96-108`) — confere |
| M32 | "Corpo do pedido" / "O client id e o secret vão como campos do formulário. Use se o serviço exigir." | tela-P | `client_id` e `client_secret` no corpo (`McpOAuthTokenClient.cs:100-101`) — confere |
| M33 | "Enviar o parâmetro resource no pedido de token" / "Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o parâmetro." | tela-P | default `true` (`McpServerEndpoints.cs:346`) — confere |
| M34 | erros de `oauthClientAuthMethod` e `oauthSendResource` | API (`McpOAuthRules.cs:26`, `:28-29`), fora do protótipo | inalcançáveis pela tela, que só envia valores válidos; mapeados ao campo assim mesmo (D4) |
| M35 | caixa: "1. A plataforma pede o token ao servidor de autorização", `POST <url de token>`, `Authorization: Basic ••••••••`, a linha do corpo | tela-P | o pedido (`McpOAuthTokenClient.cs:76-110`) — confere, **menos o valor do `resource` e a codificação** (DP1) |
| M36 | caixa: "2. E envia o token obtido em cada requisição ao servidor MCP", `Authorization: Bearer <token obtido>` | tela-P | `McpConnectionTester.cs:204` e o espelho em `apps/workers` — confere |
| M37 | "O parâmetro resource é a Url do servidor MCP, sem a query." / "O parâmetro resource não é enviado." | tela-P | `McpOAuthResource.cs:11-15` tira query e fragmento — confere (o valor exibido é a DP1) |
| M38 | "O token não é digitado nem gravado no banco. Na execução dos agentes ele fica em memória: é renovado antes de vencer quando o servidor de autorização informa a validade, e trocado quando o servidor MCP o recusa. Cada teste de conexão pede um token novo." | tela-P | specs `mcp-oauth-client-credentials`: "Token em cache por servidor em apps/workers", "401 e 403 do servidor MCP com token obtido em apps/workers", "apps/api pede token novo a cada conexão" — confere |
| M39 | "Para testar o tipo novo, informe a credencial nova." | tela-H (`McpServerForm.tsx:551`) | — |
| M40 | Admin: "Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret." | tela-P | o teste salvo usa a linha gravada, e o não salvo exige o secret (`McpServerEndpoints.cs:240-243`) — confere |
| M41 | Operador: "Para testar esta alteração, informe o client secret." | tela-P | — |
| M42 | "Sem digitar o client secret, o teste usa a configuração salva deste servidor, inclusive o escopo, a audiência, o envio do resource e a forma de autenticação do cliente: uma alteração neles só é testada depois de salvar." | tela-P | `POST /mcp-servers/{id}/test` lê a linha (`McpConnectionTester.cs:108-129`) — confere |
| M43 | "Corrija os campos destacados antes de salvar." (alerta de resumo) | tela-P | **DP2** |
| M44 | "Corrija a URL de token e o client id antes de testar. Nenhuma requisição foi feita." | tela-P | **DP3** |
| M45 | "(simulada no protótipo)", "protótipo: nada é gravado", o ajuste `resultadoDoTeste` | simulação | não vira produto |
| M46 | "Cadastrar servidor", "Salvar alterações", "Cancelar", "Testar conexão" | tela-H (`McpServerForm.tsx:124`, `:592-602`; `McpServerEditPage.tsx:93`) | — |

*Quadro `Erros`*

| # | frase ou elemento | origem | afirma / confere |
|---|---|---|---|
| E1 | título "Editar servidor MCP — Operador" e legenda "Admin — a API recusou a troca (caso raro: …)" | rótulo do quadro | não é texto de tela |
| E2 | alerta de resumo "Corrija os campos destacados antes de salvar." | tela-P | **DP2** |
| E3 | campos com `aria-invalid` e `aria-describedby` para o erro | — | o `TextInput` do Mantine faz os dois; o `PasswordField` acrescenta o `aria-invalid` (`components/forms/PasswordField.tsx:13-15`) — confere |
| E4 | "A URL de token precisa começar com https://." | API (`McpOAuthRules.cs:15`) | — |
| E5 | "Informe o client id emitido pelo serviço." | API (`:18`) | — |
| E6 | aviso do Operador com dois itens: "Mudou a URL de token e o client id. Informe o client secret de novo: … Sem o secret, um Admin pode fazer esta troca mantendo o salvo." | tela-P + API | M22, M24, M25 |
| E7 | "Informe o client secret de novo para salvar esta alteração." | tela-P | M21 |
| E8 | "O escopo só pode ter caracteres visíveis, …" | API (`:24`) | — |
| E9 | "Para testar esta alteração, informe o client secret." | tela-P | M41 |
| E10 | bloco Admin: aviso "Mudou a URL de token. Ao salvar, …", descrição "Deixe em branco para manter o client secret atual.", campo sem asterisco, e no campo o 400 "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente." | tela-P + API (`:21`) | o 400 da API para quem a tela tratou como Admin aparece no campo, como qualquer 400 — confere |

*Quadro `Testes`*

| # | frase ou elemento | origem | afirma / confere |
|---|---|---|---|
| T1 | "Conexão bem-sucedida" / "Falha na conexão" | tela-H (`ConnectionTestResultAlert.tsx:58`) | — |
| T2 | sucesso: "O token foi obtido e a conexão com o servidor MCP foi estabelecida." | tela-P | só com OAuth; sem falha de token, o token foi obtido (`McpConnectionTester.cs:108-129`) — confere |
| T3 | "testado às `<hora>` · resultado não é persistido" | tela-H (`ConnectionTestResultAlert.tsx:51-53`, `:75-77`) | — |
| T4 | `TokenEndpointBlocked`: "URL de token bloqueada — a URL de token aponta para um endereço que esta instalação não acessa. Use o endereço do servidor de autorização que a plataforma pode alcançar." | tela-P (decisão 12 do dono) | — |
| T5 | `TokenEndpointUnavailable`: "Endpoint de token indisponível: a URL de token não respondeu ou respondeu com erro do servidor. Verifique o endereço e se o servidor de autorização está no ar." | tela-P | 408, 429, 5xx, rede e prazo (spec `mcp-server-catalog`, "Motivos de falha… OAuth") — confere |
| T6 | `OAuthClientRejected`: "Cliente recusado: o servidor de autorização não aceitou o client id e o secret. Confira os dois e a forma de autenticação do cliente." | tela-P | — |
| T7 | `TokenRequestRejected`: "Pedido de token recusado pelo servidor de autorização. Confira o escopo, a audiência e o envio do parâmetro resource." | tela-P | — |
| T8 | `TokenResponseInvalid`: "Resposta de token inválida: o servidor de autorização respondeu, mas sem um token que a plataforma possa usar. Confira se a URL de token é mesmo o endpoint de token do serviço." | tela-P | — |
| T9 | `AccessTokenRejected`: "Token recusado pelo servidor MCP: o token foi obtido, e o servidor MCP não o aceitou. Confira o escopo, a audiência e se o cliente tem acesso a este servidor." | tela-P | 401/403 do MCP ao token (`McpConnectionTester.cs:134-139`) — confere |
| T10 | as dez linhas de detalhe | API: são a `message` real (V2, tabela dos motivos); exemplos conferidos no formato de `McpOAuthTokenClient.cs:35`, `:139`, `:147`, `:245`, `:250`, `McpConnectionTester.cs:138`, `McpFailureClassification.cs:25`, `:32` | a tela mostra o que vier, sem montar texto |
| T11 | `HostUnreachable` e `RedirectRefused`: as duas orientações | tela-H (`ConnectionTestResultAlert.tsx:24-25`, `:34-35`), iguais | — |
| T12 | as legendas de seção ("O endpoint de token não foi alcançado" etc.) | rótulo do quadro | não é texto de tela |

*Quadro `Detalhe`*

| # | frase ou elemento | origem | afirma / confere |
|---|---|---|---|
| D-1 | "Configuração", "Url", "Autenticação", "Criado em", "Atualizado em" | tela-H (`McpServerConfigCard.tsx:23-35`, `:68-78`) | — |
| D-2 | "OAuth (client credentials)" no card e na tabela | tela-P (decisão 1) | — |
| D-3 | "URL de token", "Client ID", "Escopo", "Audiência" em monoespaçado, valores em claro | tela-P | os quatro voltam na resposta (`McpServerResponse.cs:25-29`) — confere |
| D-4 | "Parâmetro resource": "Enviado" / "Não enviado" | tela-P (decisão 11) | `oauthSendResource` (`McpServerResponse.cs:30`) — confere |
| D-5 | "Autenticação do cliente": "Header Authorization: Basic" / "Corpo do pedido" | tela-P (os rótulos dos cartões, M31 e M32) | `oauthClientAuthMethod` (`McpServerResponse.cs:28`) — confere |
| D-6 | "Client secret": "•••••••• cifrado, nunca devolvido pela API" | tela-P (decisão 4) | idem M18 — confere |
| D-7 | "Nenhum (o pedido de token vai sem escopo)" / "Nenhuma (o pedido de token vai sem audience)" | tela-P | `oauthScope`/`oauthAudience` nulos, e o parâmetro não vai (M26, M28) — confere |
| D-8 | tabela com as colunas Nome, Autenticação, Status | rótulo do quadro ("Lista — coluna Autenticação") | o quadro recorta a coluna; a tabela do produto mantém as suas cinco colunas e só ganha o rótulo |
| D-9 | datas e valores de exemplo | simulação | — |

Resultado: **nenhuma lacuna da API** (todo campo, motivo e mensagem que a tela pede existe no `main`).
**Três divergências entre o protótipo e o sistema** pedem o dono: DP1 (contra a API), DP2 e DP3
(contra o padrão de formulário já decidido na #168). Ver "Divergências do protótipo".

## Goals / Non-Goals

**Goals:** cadastrar, editar, testar e ver um servidor `OAuthClientCredentials` pelo painel, com os
textos do protótipo aprovado; fechar a janela da #161 (rótulo vazio, edição que não salva, motivos
sem explicação).

**Non-Goals:** mudar a API; validar no cliente o formato que a API valida; mostrar o secret ou o
token; mudar o vínculo de agente ou o catálogo de tools (V4); mexer em `urlChanged.ts` ou na lista
de espaços; etapa de versão.

## Decisions

### D1. Uma change só de `apps/frontend`, com o protótipo como especificação de texto

O texto de tela é o do protótipo (V6). Onde o protótipo é simulação, vale a regra 5 do
`PROTOTIPO.md`; onde ele é composição visual, vale a regra 2 (identidade do `theme.ts` e componentes
Mantine). Divergência do texto com o sistema não é resolvida aqui: vai para "Divergências do
protótipo" e para o dono.

### D2. Tipos e contrato no frontend

- `McpServerAuthType` ganha `'OAuthClientCredentials'`. Os `Record` exaustivos (`authTypeLabels`,
  `authTypeDescriptions`, `failureExplanations`) fazem o `tsc` reprovar se faltar uma chave, que é o
  guarda que já existe (`authTypeLabels.ts:7-8`).
- Tipo novo `McpOAuthClientAuthMethod = 'ClientSecretBasic' | 'ClientSecretPost'`.
- `McpServer` ganha os seis campos, como a API devolve: `oauthTokenUrl`, `oauthClientId`,
  `oauthScope` e `oauthAudience` `string | null`, `oauthClientAuthMethod`
  `McpOAuthClientAuthMethod | null`, `oauthSendResource` `boolean | null`.
  **Divergência da implementação (convenção 9, 30/11/2026):** os seis ficaram opcionais no tipo
  (`?: … | null`), porque as fixtures de `McpServer` de outros testes não têm as chaves; ausente e
  nulo são lidos igual (D9). Sem mudança visível.
- `CreateMcpServerInput` (e por ele o `UpdateMcpServerInput`) e `TestMcpServerConfigInput` ganham os
  seis como opcionais, **enviados só com OAuth** (D4).
- `McpConnectionTestFailureReason` ganha os seis motivos.
- **Motivo que a tela não conhece** (uma versão da API à frente do frontend): a orientação passa a ser
  o texto neutro que já existe para o motivo nulo, "Não foi possível conectar ao servidor MCP."
  (`ConnectionTestResultAlert.tsx:49`), e o `<Code>` continua mostrando o valor cru, com a `message`
  da API como detalhe. Nenhuma frase nova; nunca a orientação de outro motivo (convenção 13). Hoje
  esse caso mostra uma frase vazia, que é o defeito da janela.

### D3. Estado do formulário com os nomes do fio

Os seis campos entram em `McpServerFormValues` **com os nomes de fio** (`oauthTokenUrl`,
`oauthClientId`, `oauthScope`, `oauthAudience`, `oauthClientAuthMethod`, `oauthSendResource`). Assim
a chave do 400 da API é o nome do campo da tela, nos dois caminhos que já existem: o erro da página
(`fieldError`, `McpServerForm.tsx:247-248`) e o 400 do teste (`testErrorFields`, `:81`, que ganha os
seis). Um mapa de nomes seria uma segunda fonte que pode divergir. Como o `authHeaderName`
(`:36-39`), os valores ficam no estado quando o tipo muda e voltam se o usuário voltar ao OAuth antes
de enviar; só não são enviados. Defaults: `oauthClientAuthMethod: 'ClientSecretBasic'` e
`oauthSendResource: true` (decisões 3 e 10 do `PROTOTIPO.md`, iguais aos defaults da API, V2).

### D4. Formulário, criação: campos, ordem, envio e validação

- **Leiaute:** os quatro cartões de tipo em uma ou **duas** colunas, por container query, como hoje
  (`McpServerForm.tsx:94-102`), e os dois cartões da forma de autenticação no mesmo corte. O ponto de
  corte é **medido** na implementação (tarefa 1.3), com o pior caso de título marcado, como o
  comentário de `:97-101` manda; o número de hoje (`760px`, para três colunas) não vale para duas.
- **Ordem, com OAuth:** URL de token, Client ID, Client secret, Escopo, Audiência, "Como o cliente se
  autentica no endpoint de token" (dois `RadioCardOption`, Basic marcado) e "Enviar o parâmetro
  resource no pedido de token" (`Checkbox` do Mantine, marcado), seguidos da caixa (D10). URL de
  token, Client ID, Escopo e Audiência em monoespaçado, com `autoComplete="off"` e
  `spellCheck={false}`, como o nome do header (`:463-467`). O secret é o `PasswordField` de hoje,
  com o rótulo "Client secret" e os textos M17 e M18.
- **Obrigatórios no cliente** (só obrigatoriedade, como hoje, `:172-174`): URL de token ("Informe a
  URL de token do servidor de autorização."), Client ID ("Informe o client id emitido pelo
  serviço.") e, no cadastro, o secret ("O client secret é obrigatório para o tipo de autenticação
  informado."). As três frases são as constantes da API (V2), então a tela e a API dizem o mesmo
  para o mesmo campo, e nenhuma regra é diferente: a tela checa só "vazio", que a API também checa.
  O formato (https, fragmento, userinfo, caracteres do client id, do secret, do escopo e da
  audiência) fica com a API, e a mensagem do 400 aparece no campo.
- **Envio com OAuth:** `authType: 'OAuthClientCredentials'`, `oauthTokenUrl` e `oauthClientId` como
  digitados (a API apara a URL de token e recusa espaço no client id com mensagem própria; aparar aqui
  seria corrigir no cliente o que é dela, o mesmo motivo de `:345-346`), `oauthClientAuthMethod` e
  `oauthSendResource` sempre, e `oauthScope` e `oauthAudience` **só quando não estão em branco**,
  como digitados. Em branco é ausente, porque a API recusa `""` (V2) e o protótipo diz "Em branco, o
  pedido de token vai sem escopo". Com outro tipo, nenhum dos seis vai.

### D5. Rótulo e cartão do tipo

`authTypeLabels.OAuthClientCredentials = 'OAuth (client credentials)'` e a descrição M8;
`authTypeOrder` passa a `['None', 'BearerToken', 'CustomHeader', 'OAuthClientCredentials']`.

### D6. Formulário, edição, por papel

- **Pré-preenchimento:** `McpServerEditPage` passa os seis campos salvos nos `initialValues`
  (`oauthScope`/`oauthAudience` nulos viram `''`; método e envio nulos viram os defaults).
- **O que mudou:** utilitário novo `utils/oauthRebind.ts`, função pura que recebe os três valores
  salvos e os três digitados e devolve a lista ordenada dos itens que mudaram ("a Url do servidor
  MCP", "a URL de token", "o client id") e a frase "Mudou `<lista>`." (dois itens com "e", três com
  vírgula e "e"). A comparação é `urlChanged` (`utils/urlChanged.ts:27-29`) **para os três**, que é a
  regra da API para os três (`McpServer.cs:111`, `:154-155`). Só vale com o tipo salvo e o atual
  iguais a `OAuthClientCredentials`.
- **O acordo entre as duas listas continua garantido** porque continua havendo uma lista só de cada
  lado: a tela não cria lista nova nem usa `trim()` nativo, e `urlChanged.ts` não é alterado, então o
  `EdgeSpaceListAgreementTests` da lib (que lê `URL_EDGE_SPACES` desse arquivo e o compara com
  `McpUrlRules.EdgeSpaceCharacters`) continua sendo o guarda. Um teste de `oauthRebind` afirma o
  comportamento nas bordas para o client id (U+00A0 nas pontas não conta; U+FEFF conta), escrito à
  parte da implementação (convenção 15, sexta forma).
- **Admin** (`keepsCredentialOnUrlChange`, a permissão da #324, V5): secret opcional, com placeholder
  e descrição de "manter" (M17, M18); enquanto o secret está em branco, o aviso "Mudou `<lista>`. Ao
  salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret,
  informe-o abaixo."; **digitado o secret, o aviso some** (a frase deixa de ser verdade, convenção
  13); salvar em branco envia sem `credential`.
- **Operador:** secret obrigatório, com placeholder "Client secret" e descrição de cifrado; o aviso
  "Mudou `<lista>`. Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url
  de servidor, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca
  mantendo o salvo." **continua depois de digitar** (a causa continua verdadeira, como na #316);
  enviar em branco mostra "Informe o client secret de novo para salvar esta alteração." no campo, sem
  requisição.
- **Quando o aviso some:** os três valores voltam a ser iguais aos salvos (pela comparação acima), o
  tipo deixa de ser OAuth, ou, só para o Admin, o secret é digitado.
- **Lugar:** o mesmo do aviso de Url de hoje, dentro do campo do secret, antes da caixa
  (`McpServerForm.tsx:487-496`). Com OAuth, o aviso composto **substitui** o aviso de Url de hoje
  (`:376-394`), que falaria em "credencial" e só na Url.
- **400 para quem a tela tratou como Admin** (papel trocado e sessão ainda não renovada): a mensagem
  da API aparece no campo do secret, como qualquer 400 (quadro `Erros`, bloco Admin).
- **"Testar conexão":** D8.
- O comentário de `keepsCredentialOnUrlChange` (`McpServerForm.tsx:60-63`) e o de
  `manterCredencialAoMudarUrl` (`auth/roles.ts:51-55`) passam a citar também a URL de token e o client
  id do tipo OAuth. Nenhuma permissão nova.

### D7. Troca de tipo, nos dois sentidos

- **Para OAuth** a partir de `BearerToken` ou `CustomHeader`: o aviso de troca de tipo de hoje (M10),
  o secret obrigatório com "Informe a credencial nova para o tipo OAuth (client credentials)." ao
  enviar em branco, e os campos OAuth vazios com os defaults (ou o que o usuário já tinha digitado
  neles nesta edição, D3). A partir de `None`: secret obrigatório, sem aviso (regra de hoje).
- **De OAuth** para `BearerToken` ou `CustomHeader`: os campos OAuth e a caixa somem, o aviso de troca
  de tipo aparece, e a credencial nova é obrigatória. Para `None`: o aviso de que a credencial é
  apagada (M9). Os valores OAuth ficam no estado e não são enviados; a API grava os seis nulos
  (`McpServer.cs:157-166`).
- O aviso composto (D6) só existe com o tipo OAuth salvo **e** mantido; com troca de tipo, vale só o
  aviso de tipo, para os dois papéis (a mesma precedência de hoje, `:368-369`).

### D8. Teste de conexão

- `connectionTestMode` ganha os valores salvos e digitados da URL de token e do client id. Com o tipo
  OAuth mantido, o secret em branco e qualquer dos três mudado (pela mesma comparação de D6), o modo é
  `blocked`; sem mudança, `saved`; com o secret digitado, `unsaved`. É a regra de hoje estendida, e a
  mesma do protótipo (`testDisabled`).
- **Notas:** `blocked` por troca de tipo, M39; `blocked` por mudança, M40 para o Admin e M41 para o
  Operador; `saved` com OAuth, M42.
- **Antes do `POST /mcp-servers/test`** com OAuth, a tela barra só a ausência da URL de token e do
  client id (além da Url, como hoje). O texto da barreira é a DP3.
- **Payload do teste não salvo:** o mesmo do envio (D4), com os seis campos só com OAuth.
- **400 do teste:** os seis campos entram em `testErrorFields`, então o erro vai ao campo, e o alerta
  "Corrija os campos destacados antes de testar. Nenhuma conexão foi tentada." (`:576-578`) continua
  sendo o do 400.
- **Resultado que some ao editar:** a comparação do último teste (`:238-245`) passa a incluir os seis
  campos, para que um sucesso não fique na tela depois de mudar o escopo, por exemplo.
- **`ConnectionTestResultAlert`** ganha a prop `authType` (do formulário: o tipo do que foi testado;
  do detalhe: o tipo do servidor). Com `OAuthClientCredentials`, o sucesso diz T2; com os outros, o
  texto de hoje. As seis orientações T4 a T9 entram no `Record`, e a linha de detalhe continua sendo a
  `message` real (`:69-73`), sem montagem na tela.

### D9. Detalhe, tabela e card

- Tabela: só o rótulo (D5).
- Card de configuração, com OAuth, nesta ordem: Url, Autenticação, URL de token, Client ID, Escopo,
  Audiência, Parâmetro resource, Autenticação do cliente, Client secret, Criado em, Atualizado em
  (quadro `Detalhe`). URL de token, Client ID, Escopo e Audiência em monoespaçado e com quebra, como a
  Url (`McpServerConfigCard.tsx:26`).
- **Três estados por linha** (convenção 13): valor; vazio com frase (D-7: só escopo e audiência, onde
  o nulo é decisão gravada e quer dizer "não vai"); e `—` quando o campo que a API sempre grava com
  OAuth (URL de token, client id, método, envio do `resource`) chega nulo, que é registro que não
  veio, como a linha "Header" (`:37-41`).
- A linha do secret, com OAuth, chama-se "Client secret" e diz "•••••••• cifrado, nunca devolvido pela
  API" (D-6); nos outros tipos, a linha "Credencial" de hoje. O valor nunca é exibido: a API não o
  devolve (`McpServerResponse.cs:6-9`), e o teste afirma a ausência (G14).
- O re-teste do detalhe passa `authType` ao alerta (D8).

### D10. A caixa do tipo OAuth e o comentário de `McpServerForm.tsx:502-514`

- **Caixa:** componente novo `OAuthTokenFlowPreview.tsx`, com as frases M35 a M38, só com OAuth, na
  mesma superfície da caixa do `CustomHeader` (`--buteco-surface-subtle` e
  `--mantine-color-default-border`, `:516-524`). Valores: `POST` mais a URL de token aparada (ou
  `<url de token>`); a linha `Authorization: Basic ••••••••` só com Basic; o corpo com
  `grant_type=client_credentials`, `client_id` (ou `<client id>`) e `client_secret=••••••••` só no
  modo corpo, `scope` com os termos unidos por `+`, `audience` se preenchida e `resource` só com a
  caixa marcada. O secret e o token nunca entram. O valor do `resource` segue a DP1 (b) e a
  regra do DP1-a; o corpo aparece sem a codificação de formulário (só o espaço do escopo vira `+`).
- **Comentário da caixa do `CustomHeader`:** reescrito sem a cláusula "ou a #161 trocar a forma
  (token obtido e renovado)", que supunha mudança no tipo existente (V3). O gatilho fica: "a montagem
  do header mudar em qualquer dos dois apps".
- **Comentário da caixa OAuth** (convenção 13): cita `McpOAuthTokenClient.cs:76-110` (o pedido),
  `McpOAuthResource.cs:11-15` (o `resource`), `McpConnectionTester.cs:204` (o Bearer) e as três
  specs de M38, com o gatilho: mudar o corpo do pedido, o default do método ou do `resource`, ou a
  política de cache e renovação em `apps/workers`, torna a caixa falsa.

### D11. Acessibilidade e padrões visuais

- Secret no `PasswordField` (spec `frontend-password-field`: `aria-invalid` com erro; o
  `PasswordInput` direto é barrado por lint e por guarda).
- Tipos e forma de autenticação em `Radio.Group` com rótulo (um `div` com `role="radiogroup"` e
  `aria-labelledby` para o rótulo, no Mantine 9.4.2; tarefa 1.2) e `RadioCardOption`, o
  componente real (regra 3 do `PROTOTIPO.md`); o `resource` no `Checkbox` do Mantine, com rótulo e
  descrição ligados ao controle.
- Erros: o Mantine liga a mensagem ao campo por `aria-describedby` e marca `aria-invalid`, que é o
  que o quadro `Erros` mostra (E3). **Foco no erro: a tela não move o foco.** Nenhum formulário do
  painel move (busca sem ocorrência em `apps/frontend/src` fora do histórico de documento), e
  inventar aqui faria este formulário diferente dos outros; fica como os outros.
- Avisos em `Alert color="yellow"`, como os de hoje (precedente P10 da #168), e cores, raios e
  espaçamentos do `theme.ts` (regra 2). Nenhum hex do protótipo.
- Rótulo de seção e card seguem `frontend-visual-patterns` como hoje; nada novo nessa spec.
- Conferência visual quadro a quadro, nos dois esquemas (convenção 14, grupo 11 do `tasks.md`).

### D12. Specs

Só `mcp-server-catalog-ui` (V4). MODIFIED, cada um copiado da spec viva e só com acréscimos (o
`diff` de cada um vai na tarefa 0.5): "Cadastro de servidor MCP pela interface", "Detalhe de servidor
MCP", "Edição de servidor MCP pela interface" e "Teste de conexão exibido inline na interface".
ADDED: "Campos do tipo OAuth client credentials no formulário", "Caixa de como o token OAuth é obtido
e enviado", "Edição do tipo OAuth client credentials por papel", "Teste de conexão do tipo OAuth
client credentials no formulário", "Configuração OAuth no detalhe e rótulo do tipo" e "Orientação dos
motivos do tipo OAuth client credentials". Os requisitos novos já trazem a proposta das DP1 e DP3
(caixa com o `resource` como a API envia; barreira com o texto do protótipo) e não têm alerta de
resumo (DP2); se o dono decidir outra coisa, o delta muda na tarefa 0.3.

## Estrutura de pastas proposta

```
apps/frontend/src/
├── auth/
│   └── roles.ts                                (modificado: comentário da permissão, D6)
└── features/mcp-servers/
    ├── api/
    │   └── mcpServersApi.test.ts               (modificado: nomes de fio no corpo, G4)
    ├── components/
    │   ├── ConnectionTestResultAlert.tsx       (modificado: seis motivos, sucesso OAuth, motivo desconhecido)
    │   ├── ConnectionTestResultAlert.test.tsx  (modificado)
    │   ├── McpServerConfigCard.tsx             (modificado: linhas OAuth, D9)
    │   ├── McpServerConfigCard.test.tsx        (modificado)
    │   ├── McpServerForm.tsx                   (modificado: D3, D4, D6, D7, D8, D10)
    │   ├── McpServerForm.test.tsx              (modificado)
    │   ├── McpServerTable.test.tsx             (modificado: rótulo)
    │   ├── OAuthTokenFlowPreview.tsx           (novo, D10)
    │   └── OAuthTokenFlowPreview.test.tsx      (novo)
    ├── pages/
    │   ├── McpServerDetailPage.tsx             (modificado: authType ao alerta)
    │   ├── McpServerDetailPage.test.tsx        (modificado)
    │   ├── McpServerEditPage.tsx               (modificado: initialValues OAuth)
    │   └── McpServerEditPage.test.tsx          (modificado: papéis com signInAsRole)
    ├── types/
    │   └── mcpServer.ts                        (modificado: D2)
    └── utils/
        ├── authTypeLabels.ts                   (modificado: rótulo)
        ├── connectionTestMode.ts               (modificado: D8)
        ├── connectionTestMode.test.ts          (modificado)
        ├── oauthRebind.ts                      (novo, D6)
        └── oauthRebind.test.ts                 (novo)
```

`utils/urlChanged.ts` **não** muda. Nada em `libs/`.

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10).

- **[A comparação da tela diverge da API]** → `oauthRebind` chama `urlChanged` para os três campos;
  teste com U+00A0 e U+FEFF nas pontas do client id (G9); `EdgeSpaceListAgreementTests` continua
  verde sem mudança (tarefa 12.4).
- **[Nome de campo errado no fio]** → teste do corpo enviado com as chaves escritas à parte do tipo
  (G4).
- **[Escopo ou audiência em branco enviados como `""` viram 400]** → teste de que o corpo não tem a
  chave com o campo em branco (G5).
- **[Motivo novo da API sai com frase vazia]** → teste com um motivo fora da união (G3).
- **[A caixa ou uma descrição afirma o que o sistema não faz]** → comentários com gatilho (D10) e a
  tabela V6; a DP1 trata o único caso medido.
- **[Aviso do Admin com a API recusando]** (papel mudou, sessão não renovou) → o 400 aparece no campo;
  teste do caso (cenário "Recusa da API para quem a tela tratou como Admin" estendido ao OAuth).
- **[Secret exibido em algum lugar]** → asserção negativa no card (G14); o secret só existe no
  `PasswordField`.
- **[Os quatro cartões não cabem em duas colunas]** → ponto de corte medido (tarefa 1.3) e conferência
  visual nos dois esquemas.
- **[Papel testado por prop, não pelo mecanismo]** → os casos por papel da página de edição usam
  `signInAsRole`, Admin e Operador nos dois sentidos (G15).
- **[Suíte do frontend reprova por carga da máquina]** → conferir a carga antes de medir; número de
  suíte só medido, nunca de memória (tarefa 12.1).

## Demonstração de que cada guarda reprova (convenção 15)

Cada guarda é escrito, o defeito é reintroduzido de propósito, a reprovação é registrada no
`tasks.md` (grupo 10) e só então a correção fica. A expectativa de texto vem da spec e do protótipo,
escrita no teste, e não lida do código de produção (sexta forma).

| guarda | defeito reintroduzido | onde precisa reprovar |
|---|---|---|
| G1 rótulo do tipo | tirar `OAuthClientCredentials` de `authTypeLabels` | `tsc` (Record exaustivo) e `McpServerTable.test`: a célula não mostra "OAuth (client credentials)" |
| G2 seis orientações | tirar uma das seis entradas (com `as` para o `tsc` passar) | `ConnectionTestResultAlert.test`: o caso daquele motivo |
| G3 motivo desconhecido | tirar o texto neutro de reserva | `ConnectionTestResultAlert.test`: motivo `MotivoFuturo` mostra frase vazia |
| G4 nomes de fio | `oAuthTokenUrl` no lugar de `oauthTokenUrl` | `McpServerForm.test` (corpo do `POST`) e `mcpServersApi.test` |
| G5 opcional em branco | enviar `oauthScope: ''` | `McpServerForm.test`: o corpo tem a chave |
| G6 aviso do Admin some | aviso sem a condição do secret em branco | `McpServerForm.test`: o aviso continua depois de digitar |
| G7 Operador obrigado | obrigatoriedade sem o papel | `McpServerForm.test`: o Operador salva em branco |
| G8 lista com "e" | juntar só com vírgula | `oauthRebind.test`: os três itens |
| G9 comparação da API | `trim()` nativo em `oauthRebind` | `oauthRebind.test`: U+FEFF no fim do client id não conta como mudança |
| G10 teste bloqueado | `connectionTestMode` sem a URL de token | `connectionTestMode.test`: modo `saved` com a URL de token mudada |
| G11 resultado some | comparação do último teste sem `oauthScope` | `McpServerForm.test`: o sucesso continua depois de mudar o escopo |
| G12 400 no campo | tirar `oauthScope` de `testErrorFields` | `McpServerForm.test`: a mensagem vai ao alerta e não ao campo |
| G13 sucesso só do OAuth | sucesso do token para qualquer tipo | `ConnectionTestResultAlert.test`: o `BearerToken` diz "O token foi obtido" |
| G14 secret nunca exibido | o card renderizar um campo de credencial se vier | `McpServerConfigCard.test`: a sentinela do valor aparece |
| G15 papel real | a página passar `keepsCredentialOnUrlChange` sempre `true` | `McpServerEditPage.test`: o Operador (por `signInAsRole`) salva em branco |
| G16 acordo do `resource` (DP1) | a Url sem o `URL`; ou sem a lista de caracteres concordantes | `oauthResource.test`: as linhas copiadas do teste da API; os casos de discordância |

## Migration Plan

Só `apps/frontend`; sem migração, sem ordem de deploy (a API do `main` já serve tudo). Rollback:
reverter o frontend devolve a janela da #161, sem perda de dado.

## Divergências do protótipo (convenção 17)

Precedente da casa para os itens visuais (cor, borda, colunas, radio desenhado, Descrição, placeholder
da Url): a tabela P1 a P13 de
`openspec/changes/archive/2026-10-18-frontend-mcp-autenticacao-header-customizado/design.md`, que vale
igual aqui e não se repete.

| # | quadro | o protótipo | o sistema | proposta | estado |
|---|---|---|---|---|---|
| **DP1** | Main (caixa) | o `resource` da linha do corpo é a Url como digitada, sem query e sem fragmento (`Main.dc.html:324`), e os valores aparecem sem percent-encoding (só o espaço do escopo vira `+`) | a API envia `scheme://host[:porta]/path` com esquema e host em minúsculas e sem a porta padrão (`McpOAuthResource.cs:11-15`, `UriComponents.SchemeAndServer`), e o corpo inteiro em `application/x-www-form-urlencoded` (`McpOAuthTokenClient.cs:110`) | (a) caixa como no protótipo; ou (b) a tela calcula o `resource` como a API (minúsculas e sem porta padrão, com o `URL` do navegador), mantendo os valores legíveis sem percent-encoding. Recomendação: **(b)**, porque a linha mostra um valor que, com `HTTPS://MCP.Exemplo.com:443/mcp`, não é o enviado (convenção 13), e nenhuma frase muda | **decidida (b)**, 30/11/2026 |
| **DP2** | Main, Erros | alerta de resumo "Corrija os campos destacados antes de salvar." no topo | nenhum formulário do painel tem resumo; os erros ficam nos campos | seguir o precedente P4 da #168: sem o alerta de resumo | **decidida: sem o alerta**, 30/11/2026 |
| **DP3** | Main | testar com URL de token inválida ou vazia, ou client id vazio: alerta "Corrija a URL de token e o client id antes de testar. Nenhuma requisição foi feita." (o quadro valida o formato no cliente) | a tela não valida formato (regra 4 do `PROTOTIPO.md`); o 400 do teste vai aos campos com "Corrija os campos destacados antes de testar. Nenhuma conexão foi tentada." (`McpServerForm.tsx:576-578`); a barreira local do `CustomHeader` põe "Informe … antes de testar." no campo, sem alerta (precedente P6 da #168) | barreira local só de obrigatoriedade (URL de token e client id vazios), com as mensagens M13 e M15 nos campos e o alerta do protótipo; formato pelo 400, com o alerta de hoje. Alternativa: seguir o P6 (sem o alerta do protótipo). Recomendação: **a primeira**, que usa o texto aprovado e só no caso em que ele é verdadeiro | **decidida: a primeira**, 30/11/2026 |
| DP4 | Main | validação do formato da URL de token ao digitar (`checkTokenUrl`) | só pelo 400 | já decidida: regra 4 do `PROTOTIPO.md` | fechada |
| DP5 | Main | comparação da Url com `url.trim() !== savedUrl` | `urlChanged`, para os três campos | já decidida: precedente da #324 ("Divergências do protótipo", última linha) | fechada |
| DP6 | Detalhe | tabela com três colunas | as cinco colunas de hoje, com o rótulo novo | o quadro recorta a coluna (D-8) | fechada |

### Decisões do dono (30/11/2026)

Nenhuma versão nova do protótipo: as três divergências ficam registradas como decididas.

- **DP1: opção (b).** A caixa mostra o `resource` como a API o envia (esquema e host em
  minúsculas, sem a porta padrão, sem query e sem fragmento), com os valores legíveis, sem a
  codificação de formulário. Como passa a haver uma segunda implementação da regra, o acordo é
  testado com os **mesmos** casos de `apps/api/tests/Buteco.Api.Tests/McpOAuthResourceAndRedactionTests.cs:11-17`,
  mais os casos de borda pedidos. Onde o `URL` do navegador dá resultado diferente da API, a caixa
  mostra o marcador `<url do servidor MCP>`, e o caso fica registrado (DP1-a, abaixo).
- **DP2: sem o alerta de resumo.** Os erros ficam nos campos (precedente P4 da #168).
- **DP3: a primeira opção.** Barreira local só para URL de token ou client id vazios, com as
  mensagens nos campos e o alerta do protótipo; valor malformado segue para a API, e o 400 volta aos
  campos com o alerta de hoje.
- **Questão 2:** sem aviso novo na ida de OAuth para outro tipo; os avisos de hoje continuam
  verdadeiros.
- **Questão 3:** a mensagem "A audience…" da API fica; sem issue.
- **Tarefa nova 9.4:** a linha sobre uma versão de correção em `02-HISTORICO_E_STATUS.md` recebe,
  logo abaixo, a nota datada de que ela não aconteceu.
- **Proposta aprovada** (tarefa 0.6), com estas decisões.

**DP1-a. Onde o `URL` do navegador e a API discordam** (medido em 30/11/2026: a API com `dotnet fsi`
chamando `Uri.GetComponents(SchemeAndServer | Path, UriEscaped)`, como `McpOAuthResource.From`; o
navegador com o `URL` do Node, que segue o mesmo padrão WHATWG):

| Url digitada (antes da query) | API | `URL` (origin + pathname) |
|---|---|---|
| host com caractere fora do ASCII (`mcpção.example.com`) | o host como digitado | o host em punycode |
| `%7E` no caminho | `~` | `%7E` |
| `|` no caminho | `%7C` | `|` |
| barra invertida | exceção | `/` |

Concordam nos quatro casos da API e em: Url sem caminho (`https://mcp.example.com` → `/` no fim),
porta 80 explícita em http, porta `0443`, caminho com acentos (percent-encoding UTF-8 igual), espaço
no caminho, IPv6, ponto no fim do host, segmentos `.` e `..`, `{`, `}`, `^`, crase, apóstrofo,
`[`/`]`, `%2f`, userinfo. **Regra da tela, sem regra inventada:** a caixa calcula o `resource` pelo
`URL` só quando a Url (aparada, até o primeiro `?` ou `#`) tem apenas os caracteres ASCII medidos
como concordantes: letras, dígitos, `-._~:/?#[]@!$&'()*+,;=`, `{`, `}`, `^` e crase, **sem `%`, sem
`|` e sem barra invertida**; fora disso, e com a Url vazia ou inválida, mostra
`<url do servidor MCP>`. Os casos de discordância ficam no teste afirmando o marcador.

### Decisões do dono no fechamento (30/11/2026)

- **Conferência visual parcial aceita.** O que não foi conferido vai para a homologação, como na
  #316: o papel Operador nos quadros `Main` e `Erros`; o bloco do Admin com o 400 da API; o aviso com
  três itens; as trocas de tipo nos dois sentidos; e os resultados que pedem servidor de autorização
  e servidor MCP de verdade (sucesso, `OAuthClientRejected`, `TokenResponseInvalid`,
  `AccessTokenRejected`, `HostUnreachable` e `RedirectRefused` num servidor OAuth, e a frase do
  `resource`). Todos têm teste com o texto inteiro. Lista em `rascunhos/HOMOLOGACAO-310.md`, também
  no corpo do PR. Ajuste achado na homologação vira bug, em issue própria.
- **DP1-a aceita:** nos quatro casos de discordância, a caixa mostra o marcador.
- **As divergências de forma do apply aceitas** (D2, a tarefa 1.2, o utilitário do `resource`, o
  código das tarefas 6.1 e 7.1 no commit do grupo 5, o G16).
- **Requisição que saiu da máquina:** na conferência, um teste de conexão foi a
  `auth.exemplo.com`, que resolve na internet, com o client id de exemplo e um secret gerado na hora;
  sem dado real, nada a revogar. Regra a partir daqui: conferência manual só com hosts `.invalid`,
  `.test` ou endereços locais. Medido no fechamento: a suíte do frontend, com uma sentinela no
  `fetch` real, tem 24 chamadas fora dos clientes simulados, nenhuma para a internet e nenhuma em
  arquivo desta change (`EntrarPage.test.tsx` e `router.test.tsx`; #332).

## Open Questions

1. ~~DP1, DP2 e DP3.~~ **Fechadas pelo dono em 30/11/2026** ("Decisões do dono", acima).
2. ~~A ida de OAuth para outro tipo~~ **Fechada em 30/11/2026: sem aviso novo.** **A ida de OAuth para outro tipo apaga também a configuração OAuth** (URL de token, client id,
   escopo, audiência, método, `resource`; `McpServer.cs:157-166`), e os avisos de hoje (M9, M10) só
   falam da credencial. Nenhum deles fica falso. Avisar também da configuração exige frase nova, que
   só o protótipo dá. Proposta: não avisar nesta change.
3. ~~A mensagem do 400 de `oauthAudience`~~ **Fechada em 30/11/2026: manter, sem issue.** **A mensagem do 400 de `oauthAudience`** diz "A audience …" (`McpOAuthRules.cs:25`), e o rótulo da
   tela é "Audiência". A tela mostra o texto da API, como em todo 400. Mudar é change de backend, fora
   deste escopo. Proposta: manter e, se o dono quiser, abrir issue para a API.

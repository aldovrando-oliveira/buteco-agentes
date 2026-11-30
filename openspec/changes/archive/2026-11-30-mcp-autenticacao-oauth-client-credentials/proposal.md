**Issue:** #161

## Why

Alguns serviços MCP que estamos avaliando não aceitam token fixo. Eles entregam
um `client_id` e um `client_secret`, e o access token precisa ser obtido num
endpoint de token pelo grant `client_credentials` e renovado quando vence. A
plataforma só sabe enviar uma credencial estática (`BearerToken` e
`CustomHeader`), então esses servidores não podem ser cadastrados, e gerar o
token por fora e salvá-lo como `BearerToken` faz a execução falhar em silêncio
quando ele vence.

A verificação feita antes desta proposta (`design.md`, seção "Verificações")
achou seis coisas que a issue não previa e que decidem o desenho:

- o OAuth do `ModelContextProtocol.Core` 2.0.0 **não implementa**
  `client_credentials`. As únicas concessões dele são `authorization_code` e
  `refresh_token`, o fluxo cai num callback interativo, e ele exige discovery.
  A plataforma pede o token por conta própria (V1);
- o `HttpClient` do MCP em `apps/workers` é **um só** para todos os servidores,
  e o SDK não tem gancho por requisição. O token certo chega à requisição certa
  por um `HttpClient` por servidor, montado sobre o handler compartilhado, com
  um `DelegatingHandler` que anexa o token. Medido sem mistura entre servidores
  (V2);
- um redirect `307` do endpoint de token **reenvia o `client_secret`** do corpo
  ao host do `Location`. Medido (V4);
- um endpoint de token que aceita a conexão e não responde segura a chamada por
  100 s com só o `ConnectTimeout`, e isso acontece com o lock de contexto em
  posse (V7);
- o SDK põe o **corpo da resposta de erro** do servidor MCP na mensagem da
  exceção, e essa mensagem vai para o log de `apps/workers` (V5, V6);
- a migração "`AuthHeaderName` para dentro de um jsonb", prevista no D2 da #160
  como "`UPDATE` e `DROP`, sem perda", **derruba** o `apps/workers` v1.0.0 num
  rollback, porque ele mapeia a coluna (V10).

## What Changes

- **apps/api**: tipo novo `OAuthClientCredentials` em `McpServerAuthType`,
  gravado como a string `"OAuthClientCredentials"` no banco e no JSON. Seis
  colunas novas em claro em `mcp_servers`: `OAuthTokenUrl`, `OAuthClientId`,
  `OAuthScope`, `OAuthClientAuthMethod`, `OAuthAudience` e `OAuthSendResource`.
  Elas são devolvidas em `McpServerResponse` como `oauthTokenUrl`,
  `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`, `oauthAudience` e
  `oauthSendResource`, com o nome no fio fixado explicitamente. `audience` e o
  envio do `resource` (ligado por padrão) existem porque cada serviço MCP pode
  usar um servidor de autorização diferente, e o Entra ID e o Auth0 tratam esses
  parâmetros de formas opostas (`design.md`, V13 e D3). O `client_secret` vai para
  `EncryptedCredential`, cifrado e nunca devolvido.
- **apps/api**: validação dos campos do tipo novo no cadastro, na atualização e
  no teste não salvo, com 400 antes de qualquer conexão. A URL de token tem de
  ser absoluta e `https`, sem userinfo e sem fragmento. Nenhuma mensagem cita o
  segredo.
- **apps/api**: na atualização, o secret em branco mantém o atual quando o tipo, a
  `Url` do servidor, a URL de token e o `client_id` não mudam. Mudar um dos três
  últimos, com o secret em branco, mantém o secret para o Admin pelo papel gravado,
  com uma linha de log, e responde 400 para os demais, com o registro intacto (D-1 por
  papel, a regra da #324).
- **apps/api**: `McpConnectionTester` obtém um token **novo** a cada teste
  (sem cache) e o envia como `Authorization: Bearer` no teste não salvo, no
  re-teste, na descoberta de tools e no handshake do `PUT
  /agents/{id}/mcp-servers`.
- **apps/api**: seis motivos novos em `McpConnectionTestFailureReason`:
  `TokenEndpointBlocked`, `TokenEndpointUnavailable`, `OAuthClientRejected`,
  `TokenRequestRejected`, `TokenResponseInvalid` e `AccessTokenRejected`. É contrato com o frontend
  (janela em `design.md`, D13).
- **Portões** (`design.md`, D13; `tasks.md`, grupo 0), todos cumpridos: protótipo
  aprovado, versão `1796015944-5763`, copiada em `design/`; correção do achado S1
  mesclada (`1a343c4`, #316); correção do achado S2 mesclada (`17f4d84`, #320); regra
  da `Url` por papel mesclada (`960cbe0`, #324). Uma change só, decisão do dono.
- **apps/workers**: membro, colunas e migração espelho (nunca aplicada em
  runtime). Um cache de token em memória, por processo e por `McpServer`,
  invalidado quando a configuração muda. Renovação antes de vencer, pedido único
  por servidor sob concorrência, espera de 10 s depois de uma falha, e, num
  `401` do servidor MCP, descarte do token e uma única repetição da chamada
  quando o token recusado veio do cache (`design.md`, D11). O token
  vai por um `DelegatingHandler` num `HttpClient` próprio de cada servidor, e
  por isso é renovado no meio de uma execução longa.
- **apps/workers**: falha ao obter o token **exclui só aquele servidor** da
  execução, com log sem o segredo e sem o token.
- **apps/api** e **apps/workers**: o pedido de token usa um `HttpClient`
  nomeado próprio, sem seguir redirect, com prazo total de 5 s.
- **tests/** (projeto de compatibilidade entre apps): teste de acordo com a
  linha gravada pelo `apps/api` real e lida pelo `apps/workers` real, com um
  endpoint de token e um servidor MCP falsos que conferem o que recebem.
- **apps/frontend**: **fora desta change**. A tela é a **#310**, sequenciada
  depois desta (`design.md`, D13).
- **Fora do escopo**: três achados nos tipos existentes, registrados pela regra
  de achados de segurança desta change (`design.md`, "Achados fora do escopo"),
  e a validação da URL do servidor MCP.

## Capabilities

### New Capabilities

- `mcp-oauth-client-credentials`: como a plataforma obtém o access token de um
  `McpServer` `OAuthClientCredentials`. Cobre o formato do pedido ao endpoint de
  token, a leitura e a classificação da resposta, o prazo, o cache e a
  renovação em `apps/workers`, o pedido único por servidor, a espera depois de
  uma falha, o descarte num `401` e o que nunca vai para log ou resposta. É
  capability própria porque o ciclo de vida do token é comportamento que não
  pertence nem ao catálogo nem à resolução de tools, e os dois apps o
  implementam.

### Modified Capabilities

- `mcp-server-catalog`: o cadastro, a atualização, a consulta, o teste salvo e
  não salvo, a descoberta de tools, o formato de fio e a validação passam a
  conhecer o tipo `OAuthClientCredentials` e os seis campos novos. A
  atualização ganha a regra de secret por URL de token e `client_id`. O teste
  de conexão ganha os seis motivos novos.
- `mcp-tool-execution`: "Autenticação da conexão MCP na execução" passa a cobrir
  o Bearer obtido, em toda requisição e renovado durante a execução.
  "Degradação por servidor…" passa a cobrir a falha ao obter o token.

## Impact

- **apps/api**: `McpServers/Entities` (enum, entidade e o enum novo do método de
  autenticação do cliente), `McpServers/Validation`, `McpServerEndpoints`, os
  três requests e o response, os handlers de create e update,
  `McpConnectionTester` e a sua interface, uma pasta nova
  `McpServers/OAuth/` com o cliente do endpoint de token, `Program.cs` (client
  nomeado novo), `Infrastructure/AppDbContext.cs` e uma migração aditiva
  (`AddMcpServerOAuthClientCredentials`, seis colunas anuláveis, sem
  backfill).
- **apps/workers**: `Mcp/Entities`, `Mcp/McpTransportFactory.cs`,
  `Mcp/McpToolSetResolver.cs`, uma pasta nova `Mcp/OAuth/` (cliente do endpoint
  de token, cache e handler), `Program.cs`, `Infrastructure/AppDbContext.cs` e a
  migração espelho.
- **tests/CrossAppTaskStoreCompatibility.Tests**: cenários novos de acordo.
- **Docs**: `01-ARQUITETURA_E_CONVENCOES.md` (modelo de domínio do
  `McpServer`), `docs/configuration.md`, `docs/deployment.md` e `CHANGELOG.md`.
- **Deploy**: migração aditiva. `apps/workers` e `apps/api` no mesmo `docker
  compose up`. O rollback só do `apps/workers` para a v1.0.0 é seguro, porque
  ela já exclui tipo desconhecido (D5 da #160, conferido na tag). O rollback do
  `apps/api` exige converter os servidores do tipo novo antes. Nenhuma variável
  de ambiente nova.
- **Dependências**: nenhuma nova. O OAuth do SDK não é usado (V1).
- **Nenhuma referência de projeto** entre `apps/api`, `apps/workers` e
  `apps/frontend`, e nada em `libs/` (D14).

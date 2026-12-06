## MODIFIED Requirements

### Requirement: Autenticação da conexão MCP na execução

`apps/workers` SHALL enviar a credencial conforme o `AuthType` persistido em
toda requisição HTTP que faz a um `McpServer` durante uma execução (sonda
`server/discover`, `initialize`, notificações, `tools/list`, `tools/call` e o
encerramento de sessão): em `BearerToken`, no header
`Authorization` com o valor `Bearer <credencial>`; em `CustomHeader`, no
header cujo nome é o `AuthHeaderName` persistido, com a credencial como
valor, sem nenhum prefixo e sem enviar `Authorization`; em
`OAuthClientCredentials`, no header `Authorization` com o valor `Bearer <access
token>`, com o token do cache por servidor conferido **a cada requisição**, e
renovado quando vence durante a execução (capability
`mcp-oauth-client-credentials`); em `None`, sem nenhum dos dois.

No tipo `OAuthClientCredentials`, o token de um servidor SHALL NOT ser enviado a
outro, e o `client_secret` SHALL NOT ser enviado ao servidor MCP.

Nos tipos `BearerToken` e `CustomHeader`, `apps/workers` SHALL excluir do conjunto
de tools da execução, antes de montar o transporte e sem nenhuma requisição ao
servidor, um `McpServer` cuja credencial decifrada tenha algum caractere fora de
`0x20`–`0x7E`. A exclusão SHALL deixar no log uma linha do evento
`McpServerSavedCredentialRejected`, nível `Warning`, com só o servidor e o motivo
(id do servidor, tipo de autenticação e `SavedCredentialInvalid`), e SHALL NOT pôr no log o
valor da credencial nem a exceção. A resolução SHALL continuar para os demais
servidores vinculados, e a execução do agente SHALL seguir com o conjunto que sobrou,
sem falhar a task por isso (degradação graciosa). Espaço nas pontas SHALL NOT ser
reconferido.

#### Scenario: Execução com header customizado chama a tool com o token no header configurado
- **WHEN** um agente tem vinculado um `McpServer` com `AuthType`
  `CustomHeader`, `AuthHeaderName` `X-API-TOKEN` e credencial `abc`, cujo
  servidor só aceita requisições com `X-API-TOKEN: abc`, e o LLM decide
  chamar uma tool desse servidor
- **THEN** a tool é chamada de verdade, o resultado dela chega à resposta
  final da task, e nenhuma requisição recebida pelo servidor tem header
  `Authorization`

#### Scenario: Execução com BearerToken continua enviando Authorization Bearer
- **WHEN** um agente tem vinculado um `McpServer` com `AuthType`
  `BearerToken` e credencial `abc`, cujo servidor só aceita
  `Authorization: Bearer abc`
- **THEN** a resolução inclui as tools desse servidor no conjunto da
  execução

#### Scenario: Linha gravada pelo apps/api é lida e usada pelo apps/workers
- **WHEN** `apps/api` grava, pelo próprio contexto e com a própria cifra, um
  `McpServer` com `AuthType` `CustomHeader`, `AuthHeaderName` `X-API-TOKEN`
  e uma credencial, e `apps/workers` resolve as tools de um agente vinculado
  a ele, com a mesma chave de criptografia
- **THEN** `apps/workers` lê o `AuthType` como `CustomHeader`, e o servidor
  recebe o header `X-API-TOKEN` com a credencial original

#### Scenario: Todo tipo gravado pelo apps/api é conhecido pelo apps/workers
- **WHEN** `apps/api` grava, pelo próprio contexto, um `McpServer` para cada
  valor do seu tipo de autenticação, inclusive `OAuthClientCredentials` com os
  campos OAuth, e `apps/workers` lê cada linha pelo próprio contexto
- **THEN** cada linha é lida com o `AuthType` de mesmo nome que foi gravado,
  nenhuma é tratada como tipo desconhecido, e a linha OAuth é lida com o
  `OAuthClientAuthMethod` de mesmo nome e os demais campos OAuth iguais aos
  gravados

#### Scenario: Execução com OAuth chama a tool com o token obtido
- **WHEN** um agente tem vinculado um `McpServer` `OAuthClientCredentials`, cujo
  endpoint de token emite o token `abc` e cujo servidor só aceita
  `Authorization: Bearer abc`, e o LLM decide chamar uma tool desse servidor
- **THEN** a tool é chamada de verdade, o resultado dela chega à resposta final
  da task, e nenhuma requisição recebida pelo servidor MCP contém o
  `client_secret`

#### Scenario: Cada servidor recebe o próprio token
- **WHEN** um agente tem vinculados dois `McpServer`s `OAuthClientCredentials`,
  com endpoints de token que emitem `token-a` e `token-b`, e as requisições aos
  dois acontecem em paralelo
- **THEN** o servidor A recebe só `Bearer token-a`, e o servidor B só
  `Bearer token-b`

#### Scenario: Linha OAuth gravada pelo apps/api é lida e usada pelo apps/workers
- **WHEN** `apps/api` grava, pelo próprio contexto e com a própria cifra, um
  `McpServer` `OAuthClientCredentials` com `OAuthTokenUrl`, `OAuthClientId`
  `buteco`, `OAuthScope` `mcp:read`, `ClientSecretBasic` e um secret, e
  `apps/workers` resolve as tools de um agente vinculado a ele, com a mesma chave
  de criptografia
- **THEN** o endpoint de token falso recebe o `client_id` `buteco` e o secret
  original pelo Basic decodificado, o `scope` `mcp:read` e o `resource` da URL do
  servidor, e o servidor MCP falso recebe o token que o endpoint emitiu

#### Scenario: Servidor com credencial salva inválida sai do conjunto e a execução termina
- **WHEN** um agente tem vinculados dois `McpServer`s, um `BearerToken` cuja
  credencial salva por SQL direto decifra para a sentinela
  `sentinela-167\r\nX-Injetado: 1` e um `None` saudável, e uma task é executada
  pelo caminho de produção (fila, consumidor e `AgentExecutionService`)
- **THEN** as tools do servidor saudável entram no conjunto entregue ao modelo e as
  do primeiro não, nenhuma requisição chega ao primeiro servidor falso, a task
  termina em estado terminal de sucesso, o log tem uma linha do evento
  `McpServerSavedCredentialRejected` com o id do primeiro servidor, o tipo
  `BearerToken` e o motivo `SavedCredentialInvalid`, e nenhuma linha de log capturada
  contém `sentinela-167`

#### Scenario: CustomHeader com credencial salva inválida sai do conjunto
- **WHEN** um agente tem vinculado um `McpServer` `CustomHeader` cuja credencial
  salva decifra para um valor com `\u0000`, e uma task é executada
- **THEN** o servidor fica de fora do conjunto, nenhuma requisição chega a ele,
  e a task termina sem falhar por isso


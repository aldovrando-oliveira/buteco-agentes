# mcp-oauth-client-credentials Specification

## Purpose
TBD - created by archiving change mcp-autenticacao-oauth-client-credentials. Update Purpose after archive.
## Requirements
### Requirement: Pedido de token ao endpoint configurado

`apps/api` e `apps/workers` SHALL obter o access token de um `McpServer` com
`authType` `OAuthClientCredentials` com `POST <oauthTokenUrl>`, a URL persistida
ou informada, sem discovery, com `Content-Type: application/x-www-form-urlencoded`
e `Accept: application/json`, e com um corpo que SHALL levar:

- `grant_type=client_credentials`;
- `scope` igual a `oauthScope`, só quando `oauthScope` estiver presente;
- `audience` igual a `oauthAudience`, só quando `oauthAudience` estiver presente;
- `resource` igual à URL do servidor MCP na forma `scheme://host[:porta]/path`,
  com esquema e host em minúsculas, sem query e sem fragmento, só quando
  `oauthSendResource` for `true`, que é o default.

Com `oauthClientAuthMethod` `ClientSecretBasic` (o default), o cliente SHALL se
autenticar pelo header `Authorization: Basic`. O usuário e a senha SHALL ser o
`client_id` e o `client_secret` codificados como `application/x-www-form-urlencoded`
antes do Base64, e o corpo SHALL NOT levar `client_id` nem `client_secret`. Com
`ClientSecretPost`, o corpo SHALL levar `client_id` e `client_secret`, e o
pedido SHALL NOT levar header `Authorization`.

#### Scenario: Basic com caracteres especiais chega íntegro
- **WHEN** o pedido de token sai com `ClientSecretBasic`, o `client_id`
  `cliente:1 é` e o `client_secret` `s3+cr/et=%&: ç~`
- **THEN** o endpoint de token, decodificando o Basic e depois a codificação de
  formulário, lê exatamente o `client_id` e o `client_secret` originais, e o
  corpo não contém `client_id` nem `client_secret`

#### Scenario: client_secret_post leva as credenciais no corpo
- **WHEN** o pedido de token sai com `ClientSecretPost`
- **THEN** o corpo recebido contém `grant_type=client_credentials`, o
  `client_id` e o `client_secret` configurados, e o pedido não tem header
  `Authorization`

#### Scenario: scope presente vai no corpo
- **WHEN** o servidor tem `oauthScope` `mcp:read mcp:write`
- **THEN** o corpo recebido contém `scope` com o valor `mcp:read mcp:write`

#### Scenario: Sem scope o parâmetro não vai
- **WHEN** o servidor não tem `oauthScope`
- **THEN** o corpo recebido não contém o parâmetro `scope`

#### Scenario: resource sem query e sem fragmento
- **WHEN** a URL do servidor MCP é `HTTPS://MCP.Example.com:8443/mcp?api_key=x`
- **THEN** o corpo recebido contém `resource` com o valor
  `https://mcp.example.com:8443/mcp`

#### Scenario: resource desligado não vai
- **WHEN** o servidor tem `oauthSendResource` `false`
- **THEN** o corpo recebido não contém o parâmetro `resource`

#### Scenario: audience presente vai no corpo
- **WHEN** o servidor tem `oauthAudience` `https://api.exemplo.com`
- **THEN** o corpo recebido contém `audience` com o valor `https://api.exemplo.com`

#### Scenario: Sem audience o parâmetro não vai
- **WHEN** o servidor não tem `oauthAudience`
- **THEN** o corpo recebido não contém o parâmetro `audience`

#### Scenario: Query da URL de token é preservada
- **WHEN** a URL de token é `https://auth.example.com/oauth/token?tenant=t1`
- **THEN** o endpoint recebe o pedido nessa URL, com a query `tenant=t1`

### Requirement: Cliente HTTP do pedido de token sem redirect e com prazo total

O pedido de token SHALL usar um `HttpClient` nomeado próprio (`McpOAuthToken`)
em cada app, sem o handler que anexa o token ao servidor MCP, montado pelo
`GuardedConnect.CreateHandler` de `libs/OutboundDestinations`, com as mesmas opções
`Mcp:Destinations:*` dos clientes MCP: a guarda de destino sobre o IP resolvido, sem o
proxy do ambiente. Um destino recusado pela guarda SHALL resultar na falha
`TokenEndpointBlocked`, sem nenhuma requisição ao endpoint de token, com a descrição
fixa "O destino da URL de token não é permitido nesta instalação. Nenhuma requisição
foi feita.", que SHALL NOT citar o endereço recusado. Essa falha SHALL NOT ser
classificada como `DestinationBlocked` nem como `TokenEndpointUnavailable`. O cliente SHALL NOT seguir redirect. A resposta 3xx
SHALL ser tratada como resposta inutilizável.
O pedido SHALL desistir em 5 segundos **no total** (conexão, envio e resposta).
O cancelamento pedido pelo próprio chamador SHALL continuar
`OperationCanceledException`.

#### Scenario: Redirect do endpoint de token não é seguido
- **WHEN** o endpoint de token responde `307` com `Location` para outro host
- **THEN** nenhum pedido é feito ao outro host, e o resultado é a falha
  `TokenResponseInvalid`

#### Scenario: O registro de produção não segue redirect
- **WHEN** o handler primário do client `McpOAuthToken` é obtido do registro de
  DI que o processo de cada app usa no startup
- **THEN** ele tem `AllowAutoRedirect` igual a `false`, `UseProxy` igual a `false` e o
  `ConnectCallback` da guarda de destino

#### Scenario: URL de token com destino recusado não recebe o secret
- **WHEN** o host da URL de token resolve para `169.254.169.254`
- **THEN** o resultado é a falha `TokenEndpointBlocked`, sem nenhuma requisição, o
  secret não sai para o endereço, e a descrição não contém `169.254.169.254`

#### Scenario: Endpoint de token que não responde falha no prazo
- **WHEN** o endpoint de token aceita a conexão e nunca responde
- **THEN** o pedido falha com `TokenEndpointUnavailable` depois de 5 segundos,
  sem esperar o timeout padrão do cliente HTTP

### Requirement: Leitura e classificação da resposta do endpoint de token

A resposta do endpoint de token SHALL ser lida assim:

- é **token** quando o status é 2xx, o corpo é um objeto JSON com
  `access_token` string não vazia só de caracteres `0x21` a `0x7E`,
  `token_type` igual a `Bearer` sem diferenciar maiúsculas, e `expires_in`
  ausente ou inteiro de 1 a `2147483647`, como número JSON ou como string só de
  dígitos;
- é `TokenResponseInvalid` quando o status é 2xx e qualquer item acima falha, e
  quando o status é 3xx;
- é `OAuthClientRejected` quando o status é 4xx, exceto 408 e 429, e o `error` é
  `invalid_client`, e quando o status é 401 sem `error`;
- é `TokenRequestRejected` nos demais status 4xx, exceto 408 e 429;
- é `TokenEndpointUnavailable` em falha de conexão, de DNS ou de TLS, no prazo de 5
  segundos, e nos status 408, 429 e 5xx.

A descrição de uma falha lida da resposta SHALL citar o host da URL de token, sem
userinfo e sem query, e o status HTTP. Com `OAuthClientRejected` e
`TokenRequestRejected`, ela SHALL citar também o `error` da resposta **só quando ele
for um destes códigos**, comparado como texto exato: `invalid_request`,
`invalid_client`, `invalid_grant`, `unauthorized_client`, `unsupported_grant_type`,
`invalid_scope` (RFC 6749 §5.2) e `invalid_target` (RFC 8707). Um `error` fora dessa
lista SHALL NOT aparecer. A descrição e o log SHALL NOT conter a `error_description`,
o `error_uri`, o corpo da resposta nem outro campo dela. Com `TokenRequestRejected`,
quando o pedido levou `resource` e o `error` for `invalid_target` ou o
`error_description` citar `resource` sem diferenciar maiúsculas, a descrição SHALL
acrescentar: "Se o servidor de autorização não aceita o parâmetro resource, desligue
o envio dele." Fora desses casos, ela SHALL NOT sugerir causa.

Com `TokenEndpointUnavailable`, a descrição SHALL ser "Não foi possível obter o token
em `<host>`: `<causa>`.", com a causa "HTTP `<status>`" nos status, "tempo esgotado
(5 s)" no prazo, e, nas falhas de rede, o texto de categoria de rede do teste de
conexão (capability `mcp-server-catalog`) com a inicial minúscula e sem o ponto: "o
nome do servidor não foi encontrado (DNS)", "a conexão com o servidor não foi
estabelecida", "a conexão segura (TLS) com o servidor falhou" ou "não foi possível
conectar ao servidor". A causa SHALL NOT conter a mensagem da exceção.

#### Scenario: token_type em minúsculas é aceito
- **WHEN** o endpoint responde 200 com `access_token` `abc`, `token_type`
  `bearer` e `expires_in` 300
- **THEN** o resultado é o token `abc`

#### Scenario: token_type desconhecido é recusado
- **WHEN** o endpoint responde 200 com `access_token` `abc` e `token_type` `mac`
- **THEN** o resultado é `TokenResponseInvalid`, e o token não é usado

#### Scenario: Resposta sem token_type é recusada
- **WHEN** o endpoint responde 200 com `access_token` `abc` e sem `token_type`
- **THEN** o resultado é `TokenResponseInvalid`

#### Scenario: access_token com quebra de linha é recusado
- **WHEN** o endpoint responde 200 com um `access_token` que contém `\r\n`
- **THEN** o resultado é `TokenResponseInvalid`, e nenhuma requisição ao servidor
  MCP é feita com esse valor

#### Scenario: Corpo que não é JSON
- **WHEN** o endpoint responde 200 com um corpo HTML
- **THEN** o resultado é `TokenResponseInvalid`

#### Scenario: Sem expires_in o token é aceito
- **WHEN** o endpoint responde 200 com `access_token`, `token_type` `Bearer` e sem
  `expires_in`
- **THEN** o resultado é o token

#### Scenario: expires_in zero é recusado
- **WHEN** o endpoint responde 200 com `expires_in` 0
- **THEN** o resultado é `TokenResponseInvalid`

#### Scenario: expires_in fora de intervalo
- **WHEN** o endpoint responde 200 com `expires_in` -1, depois 3600.5, depois
  1e20
- **THEN** o resultado é `TokenResponseInvalid` nas três vezes

#### Scenario: expires_in como string de dígitos
- **WHEN** o endpoint responde 200 com `expires_in` `"3599"`
- **THEN** o resultado é o token, com validade de 3599 segundos

#### Scenario: Cliente recusado pelo endpoint de token
- **WHEN** o endpoint responde 401 com `{"error":"invalid_client","error_description":"Client secret is wrong"}`
- **THEN** o resultado é `OAuthClientRejected`, e a descrição cita o host,
  `401` e `invalid_client`, e não contém `Client secret is wrong`

#### Scenario: 401 sem código é cliente recusado
- **WHEN** o endpoint responde 401 com corpo vazio
- **THEN** o resultado é `OAuthClientRejected`

#### Scenario: Pedido recusado mostra o código OAuth
- **WHEN** o endpoint responde 400 com `{"error":"invalid_scope"}`
- **THEN** o resultado é `TokenRequestRejected`, e a descrição cita o host, `400`
  e `invalid_scope`

#### Scenario: Pedido recusado sem corpo JSON
- **WHEN** o endpoint responde 400 com corpo vazio
- **THEN** o resultado é `TokenRequestRejected`, e a descrição cita o host e `400`

#### Scenario: Servidor de autorização recusa o resource
- **WHEN** o pedido levou `resource`, e o endpoint responde 400 com
  `{"error":"invalid_request","error_description":"AADSTS901002: The 'resource' request parameter isn't supported."}`
- **THEN** o resultado é `TokenRequestRejected`, e a descrição cita
  `invalid_request` e a frase sobre desligar o envio do resource, e não contém
  `AADSTS901002`

#### Scenario: invalid_target sugere desligar o resource
- **WHEN** o pedido levou `resource`, e o endpoint responde 400 com
  `{"error":"invalid_target"}`
- **THEN** o resultado é `TokenRequestRejected`, e a descrição contém a frase sobre
  desligar o envio do resource

#### Scenario: Sem os sinais, não sugere o resource
- **WHEN** o pedido levou `resource`, e o endpoint responde 400 com
  `{"error":"invalid_scope"}`
- **THEN** a descrição não contém a frase sobre o resource

#### Scenario: Com o resource desligado, não sugere o resource
- **WHEN** o pedido não levou `resource`, e o endpoint responde 400 com
  `{"error":"invalid_target"}`
- **THEN** a descrição não contém a frase sobre o resource

#### Scenario: error_description nunca aparece
- **WHEN** o endpoint responde 400 com `error` `invalid_client` e um
  `error_description` que contém o `client_secret` enviado e a sentinela
  `descricao-sentinela`
- **THEN** a descrição não contém o secret nem `descricao-sentinela`

#### Scenario: error fora da lista registrada não aparece
- **WHEN** o endpoint responde 400 com `{"error":"sentinela_fora_da_lista"}`
- **THEN** o resultado é `TokenRequestRejected`, e a descrição cita o host e `400`
  e não contém `sentinela_fora_da_lista`

#### Scenario: Causa de rede com o texto de categoria
- **WHEN** o host da URL de token não existe no DNS
- **THEN** o resultado é `TokenEndpointUnavailable`, com a descrição "Não foi
  possível obter o token em `<host>`: o nome do servidor não foi encontrado (DNS).",
  e a descrição não contém `NameResolutionError`

#### Scenario: Endpoint indisponível
- **WHEN** o endpoint responde 503
- **THEN** o resultado é `TokenEndpointUnavailable`

#### Scenario: Muitas requisições
- **WHEN** o endpoint responde 429
- **THEN** o resultado é `TokenEndpointUnavailable`

### Requirement: Token em cache por servidor em apps/workers

`apps/workers` SHALL manter em memória, por processo, um token por `McpServer`,
reaproveitado enquanto faltar mais que `min(60 segundos, validade / 2)` para
vencer. A validade SHALL ser o `expires_in` informado, sem teto, contada pelo
relógio local na chegada da resposta. A entrada SHALL guardar uma impressão
de `Url`, `OAuthTokenUrl`, `OAuthClientId`, `OAuthScope`,
`OAuthClientAuthMethod`, `OAuthAudience`, `OAuthSendResource` e
`EncryptedCredential` da linha usada no pedido. Uma linha lida com impressão
diferente SHALL descartar a entrada antes de qualquer uso. Token obtido sem
`expires_in` SHALL NOT entrar no cache, e SHALL valer só para a sessão que o
pediu, até o primeiro `401` dela ou o fim da sessão. O token SHALL NOT ser
persistido.

#### Scenario: Duas execuções, um pedido
- **WHEN** duas execuções seguidas resolvem as tools de um agente vinculado ao
  mesmo servidor, com o token em cache e dentro da validade
- **THEN** o endpoint de token recebe um único pedido

#### Scenario: Margem de renovação
- **WHEN** o token tem `expires_in` 900, e uma resolução acontece 839 segundos
  depois da obtenção e outra 841 segundos depois
- **THEN** a primeira reaproveita o token, e a segunda pede um novo

#### Scenario: Margem de token curto
- **WHEN** o token tem `expires_in` 60, e uma resolução acontece 29 segundos
  depois da obtenção e outra 31 segundos depois
- **THEN** a primeira reaproveita o token, e a segunda pede um novo

#### Scenario: expires_in longo é usado como informado
- **WHEN** o token tem `expires_in` 86400, e uma resolução acontece 3601 segundos
  depois da obtenção e outra 86339 segundos depois
- **THEN** as duas reaproveitam o token, sem pedido novo

#### Scenario: Configuração editada não reaproveita o token
- **WHEN** um token está em cache para um servidor, e o `OAuthScope`, o
  `OAuthAudience`, o `OAuthSendResource` ou o `EncryptedCredential` da linha muda
  antes da próxima resolução
- **THEN** a próxima resolução pede um token novo, com a configuração nova

#### Scenario: Sem expires_in cada execução pede o seu
- **WHEN** o endpoint de token responde sem `expires_in`, e duas execuções
  seguidas resolvem as tools do mesmo servidor
- **THEN** o endpoint de token recebe dois pedidos

#### Scenario: Token sem expires_in vale até o primeiro 401 da sessão
- **WHEN** o endpoint de token responde sem `expires_in`, a execução faz a
  resolução e três `tools/call`, e o servidor MCP responde 401 só ao terceiro
  `tools/call`
- **THEN** as requisições da resolução e os dois primeiros `tools/call` saem com o
  mesmo token, sem pedido novo, e o terceiro `tools/call` é repetido uma vez com um
  token novo, pedido nesse momento

#### Scenario: Token renovado no meio de uma execução
- **WHEN** o token vence entre o `tools/list` da resolução e um `tools/call`
  posterior da mesma execução
- **THEN** o `tools/call` sai com um token novo, pedido nesse momento, na mesma
  sessão MCP

### Requirement: Pedido único de token por servidor sob concorrência

`apps/workers` SHALL fazer um único pedido ao endpoint de token para pedidos
simultâneos do token do **mesmo** `McpServer` quando o cache não servir. Esses
pedidos SHALL resultar num único pedido ao endpoint de token, e todos
SHALL receber o resultado dele. Pedidos de servidores **diferentes** SHALL NOT
esperar um pelo outro. O cancelamento de quem espera SHALL afetar só quem
espera.

#### Scenario: Dez execuções simultâneas, um pedido
- **WHEN** dez execuções simultâneas encontram o cache vazio para o mesmo
  servidor, e o endpoint de token segura a resposta até as dez estarem esperando
- **THEN** o endpoint recebe um único pedido, e as dez usam o mesmo token

#### Scenario: Dois servidores, dois pedidos sem espera
- **WHEN** duas execuções simultâneas encontram o cache vazio para dois
  servidores diferentes, e o endpoint de token do primeiro segura a resposta
- **THEN** o endpoint do segundo recebe o seu pedido e responde sem esperar a
  resposta do primeiro

### Requirement: Espera depois de falha do pedido de token

`apps/workers` SHALL suspender por 10 segundos, depois de uma falha do pedido de
token de um `McpServer`, os pedidos seguintes daquele servidor: todo pedido daquele servidor **com a mesma impressão de configuração** SHALL
falhar na hora, com o mesmo motivo, sem chamada HTTP. Uma impressão diferente
SHALL pedir na hora. A espera vale só em `apps/workers`.

#### Scenario: Pedido dentro e fora da espera
- **WHEN** um pedido de token falha, e outro do mesmo servidor sai 5 segundos
  depois e outro 11 segundos depois
- **THEN** o segundo falha sem pedido ao endpoint, e o terceiro faz o pedido

#### Scenario: Configuração corrigida não espera
- **WHEN** um pedido de token falha e o `EncryptedCredential` da linha muda
  antes de 10 segundos
- **THEN** o pedido seguinte é feito na hora

### Requirement: 401 e 403 do servidor MCP com token obtido em apps/workers

`apps/workers` SHALL tratar o `401` e o `403` do servidor MCP a uma requisição
feita com token obtido assim:

- num `401` com token vindo **do cache, ou guardado na sessão** (o token sem
  `expires_in`), SHALL descartar o token (a entrada do cache, se ainda for o dela,
  ou o guardado na sessão), pedir um token novo e repetir aquela requisição uma
  única vez;
- num `401` com token obtido para aquela mesma requisição, SHALL descartar o
  token, se ainda for o da entrada, e SHALL NOT repetir a requisição;
- num `403`, SHALL descartar o token, se ainda for o da entrada ou o guardado na
  sessão, e SHALL NOT repetir a requisição;
- num `401` ou `403` à repetição, SHALL descartar o token usado nela, que é
  recém-obtido, se ainda for o da entrada, e SHALL NOT repetir de novo.

Quando não houver repetição, a resposta SHALL seguir para o SDK.

#### Scenario: 401 com token de cache repete uma vez
- **WHEN** o servidor MCP responde 401 a um `tools/call` feito com o token do
  cache, e aceita o token seguinte
- **THEN** o servidor recebe aquele `tools/call` duas vezes, a segunda com o
  token novo, e a chamada de tool tem sucesso

#### Scenario: 401 com token recém-obtido não repete e descarta
- **WHEN** o cache está vazio, o token é pedido para a primeira requisição da
  resolução, e o servidor MCP responde 401 a ela
- **THEN** o servidor recebe essa requisição uma única vez, o servidor MCP é
  excluído do conjunto daquela execução, e a resolução seguinte pede um token novo
  em vez de reenviar o recusado

#### Scenario: Repetição recusada descarta o token novo e não repete de novo
- **WHEN** o servidor MCP responde 401 a uma requisição feita com o token do
  cache, e responde 401 ou 403 também à repetição, feita com o token novo
- **THEN** o servidor recebe a requisição duas vezes, a recusa segue para o SDK, e
  a requisição seguinte ao mesmo servidor sai com outro token, pedido nesse
  momento

#### Scenario: 401 atrasado não derruba o token novo
- **WHEN** um 401 chega para um token que já foi trocado no cache por outra
  execução
- **THEN** o token novo continua no cache

#### Scenario: 403 não repete e descarta
- **WHEN** o servidor MCP responde 403 com `insufficient_scope` a um `tools/call`
  feito com o token do cache
- **THEN** o servidor recebe a requisição uma única vez, e a requisição seguinte
  ao mesmo servidor sai com um token novo, pedido nesse momento

### Requirement: apps/api pede token novo a cada conexão

`apps/api` SHALL pedir um token novo ao endpoint de token em cada teste de
configuração não salva, re-teste de servidor salvo, descoberta de tools e
validação do vínculo de agente, sem cache, sem pedido único e sem espera depois
de falha.

#### Scenario: Dois re-testes, dois pedidos
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` duas vezes seguidas
  para um servidor `OAuthClientCredentials`
- **THEN** o endpoint de token recebe dois pedidos

#### Scenario: Falha seguida de correção não espera
- **WHEN** um re-teste falha com `TokenRequestRejected`, o operador grava um
  secret novo, e o re-teste seguinte sai 1 segundo depois
- **THEN** o segundo re-teste faz o pedido de token

### Requirement: Nenhum secret nem token em log ou resposta

`apps/api` e `apps/workers` SHALL manter o `client_secret` e o access token fora
de todo log e de toda resposta: nenhuma linha de log, nenhuma mensagem de
resultado de teste e nenhum corpo de resposta HTTP SHALL conter o
`client_secret`, decifrado ou cifrado, nem o access token obtido. Para um
`McpServer` `OAuthClientCredentials`, a mensagem de exceção que chega a uma
resposta de `apps/api` ou ao log de `apps/workers` SHALL ter o access token da
sessão substituído por `[redigido]`, e o log de `apps/workers` SHALL NOT receber
o objeto da exceção. A redação de valor de header no log do `HttpClient` SHALL
continuar ligada para o client `McpOAuthToken` nos dois apps.

#### Scenario: Falha do token na resolução não loga o secret
- **WHEN** o pedido de token de um servidor vinculado falha com `invalid_client`
  e um `error_description` que ecoa o secret e a sentinela `descricao-sentinela`
- **THEN** nenhuma linha de log produzida durante a resolução contém o secret
  decifrado nem `descricao-sentinela`

#### Scenario: Token ecoado pelo servidor MCP não chega ao log
- **WHEN** o servidor MCP responde 500 a `tools/list` com um corpo que contém o
  access token recebido
- **THEN** o servidor é excluído do conjunto, e nenhuma linha de log produzida
  durante a resolução contém o token

#### Scenario: Token ecoado pelo servidor MCP não chega à resposta
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor
  `OAuthClientCredentials` cujo servidor MCP responde 500 com um corpo que contém
  o access token recebido
- **THEN** o texto bruto da resposta não contém o token

#### Scenario: Redação no log do HttpClient
- **WHEN** as opções do client `McpOAuthToken` são resolvidas do container de
  produção de cada app
- **THEN** `ShouldRedactHeaderValue("Authorization")` é `true`

### Requirement: Access token não acompanha redirect do servidor MCP

`apps/api` e `apps/workers` SHALL NOT enviar o access token de um `McpServer`
`OAuthClientCredentials` ao destino de um redirect respondido pelo servidor MCP. Os
clientes MCP não seguem redirect (requisitos de redirect de `mcp-server-catalog` e de
`mcp-tool-execution`): toda resposta de 300 a 399 do servidor MCP SHALL resultar em
`RedirectRefused` no teste de conexão de `apps/api` e na exclusão do servidor em
`apps/workers`, sem nenhuma requisição ao endereço do redirect. A repetição depois de
um `401` (requisito "401 e 403 do servidor MCP com token obtido em apps/workers")
SHALL ir à mesma URL da requisição recusada.

#### Scenario: Redirect do servidor MCP não leva o token, em apps/workers
- **WHEN** o servidor MCP de um servidor `OAuthClientCredentials` responde 307 a
  uma requisição de `apps/workers`, com `Location` para outro host
- **THEN** o servidor fica de fora do conjunto, e o outro host não recebe nenhuma
  requisição

#### Scenario: Redirect do servidor MCP não leva o token, em apps/api
- **WHEN** o servidor MCP de um servidor `OAuthClientCredentials` responde 307 ao
  teste de conexão de `apps/api`, com `Location` para outro host
- **THEN** o resultado é `RedirectRefused`, e o outro host não recebe nenhuma
  requisição


## RENAMED Requirements

- FROM: `### Requirement: Validação do valor do token do header customizado`
- TO: `### Requirement: Validação do valor da credencial enviada em header`

## MODIFIED Requirements

### Requirement: Validação do valor da credencial enviada em header
Quando o tipo de autenticação for `CustomHeader` ou `BearerToken`, `apps/api` SHALL recusar
com HTTP 400 no campo `credential`, no cadastro, na atualização que informa
credencial nova e no teste de configuração não salva, uma credencial com
algum caractere fora do ASCII visível ou espaço (`0x20` a `0x7E`), ou com
espaço no início ou no fim, com as mesmas mensagens nos dois tipos. No
`BearerToken` a credencial vai no valor de `Authorization` depois de `Bearer `,
e um CR/LF nela é escrito cru na requisição, como no `CustomHeader` (#167). O
tipo `OAuthClientCredentials` segue a sua própria regra do secret (requisito
"Validação da configuração OAuth client credentials"). Na atualização, credencial
em branco continua significando "manter a atual" e SHALL NOT ser validada. No
teste de configuração não salva com
`CustomHeader`, credencial ausente ou vazia SHALL também ser recusada com
HTTP 400 no campo `credential`, sem nenhuma conexão à URL informada. A
mensagem de erro SHALL NOT conter o valor da credencial.

#### Scenario: Credencial com quebra de linha é rejeitada
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e uma credencial que
  contém `\r\n`
- **THEN** a API responde com HTTP 400 no campo `credential`, não cria
  nenhum registro, e o texto bruto da resposta não contém a credencial

#### Scenario: Credencial com caractere não ASCII é rejeitada
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e uma credencial com `ç`
- **THEN** a API responde com HTTP 400 no campo `credential`, sem conectar à
  URL informada

#### Scenario: Teste não salvo com CustomHeader sem credencial é rejeitado sem conectar
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e sem credencial (ou com
  credencial vazia)
- **THEN** a API responde com HTTP 400 no campo `credential`, e nenhuma
  requisição é feita à URL informada

#### Scenario: Credencial Bearer com quebra de linha é rejeitada
- **WHEN** um cliente envia `POST /mcp-servers` com `authType: "BearerToken"` e
  uma credencial que contém `\r\nX-Injetado: 1`
- **THEN** a API responde com HTTP 400 no campo `credential`, não cria nenhum
  registro, e o texto bruto da resposta não contém a credencial

#### Scenario: Credencial Bearer inválida na atualização mantém o registro
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken` com uma credencial nova que contém `\n`
- **THEN** a API responde com HTTP 400 no campo `credential`, e a credencial
  persistida, o nome e a `Url` do servidor ficam como estavam

#### Scenario: Teste não salvo com credencial Bearer inválida não conecta
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "BearerToken"` e uma credencial com `\u0000` ou com `ç`
- **THEN** a API responde com HTTP 400 no campo `credential`, e nenhuma
  requisição é feita à URL informada

#### Scenario: Credencial Bearer com espaço nas pontas é rejeitada
- **WHEN** um cliente envia `POST /mcp-servers` com `authType: "BearerToken"` e
  a credencial `" abc"`
- **THEN** a API responde com HTTP 400 no campo `credential`, com a mesma
  mensagem do `CustomHeader`

#### Scenario: Credencial Bearer válida continua aceita
- **WHEN** um cliente envia `POST /mcp-servers` com `authType: "BearerToken"` e
  a credencial `abc.DEF-123_~+/=`
- **THEN** a API responde com HTTP 201

#### Scenario: Atualização Bearer com credencial em branco não é validada
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken`, com o tipo e a `Url` mantidos e a credencial em branco
- **THEN** a API responde com HTTP 200 e a credencial persistida é mantida

### Requirement: Envio da credencial conforme o tipo de autenticação nas conexões de apps/api
`apps/api` SHALL enviar a credencial conforme o tipo de autenticação em toda
conexão a um servidor MCP (teste de configuração não salva, re-teste de
servidor salvo e descoberta de tools): em `BearerToken`, no header
`Authorization` com o valor `Bearer <credencial>`; em `CustomHeader`, no
header de nome `authHeaderName` com a credencial como valor, sem nenhum
prefixo e sem enviar `Authorization`; em `OAuthClientCredentials`, no header
`Authorization` com o valor `Bearer <access token>`, com o token obtido no
endpoint de token naquela conexão (capability `mcp-oauth-client-credentials`);
em `None`, sem nenhum dos dois.

Quando a conexão parte de um registro salvo (re-teste, descoberta de tools e
validação do vínculo de agente) e o tipo é `CustomHeader`, `apps/api` SHALL
recusar, antes de qualquer requisição à URL, um nome de header persistido
ausente ou que o .NET recuse como header de requisição. O resultado SHALL ser
uma falha com motivo `Unknown`, cuja mensagem cita o nome do header e SHALL
NOT conter o valor da credencial.

Quando a conexão parte de um registro salvo e o tipo é `BearerToken` ou
`CustomHeader`, `apps/api` SHALL recusar, antes de qualquer requisição à URL, uma
credencial decifrada com algum caractere fora de `0x20`–`0x7E`, qualquer que seja
a data em que foi gravada. O resultado SHALL ser uma falha com o motivo
`SavedCredentialInvalid`, e SHALL NOT ser `Unknown` nem `CredentialRejected`, porque a
causa é local e conhecida,
cuja mensagem diz que a credencial salva não pode ser enviada, que é preciso
editar o servidor e informá-la de novo, e que nenhuma requisição foi feita, e
SHALL NOT conter o valor da credencial. A mesma mensagem SHALL chegar ao operador
nos três caminhos, com o motivo `SavedCredentialInvalid`: no resultado do re-teste, no
da descoberta de tools, e no `detail` do 502 do vínculo de agente, cujo formato não
muda. Cada recusa SHALL deixar no log do `apps/api` uma
linha do evento `McpServerSavedCredentialRejected`, nível `Warning`, com o id do
servidor, o tipo de autenticação e o motivo `SavedCredentialInvalid`, e SHALL NOT pôr no
log o valor nem o nome do servidor. Espaço nas pontas SHALL NOT ser
reconferido na linha salva: ele não injeta header, e recusá-lo derrubaria um
servidor que funciona hoje.

Quando a conexão parte de um registro salvo e o tipo é `OAuthClientCredentials`,
`apps/api` SHALL recusar, antes de qualquer pedido ao endpoint de token, uma
linha cuja `OAuthTokenUrl` não seja URI absoluta `https` sem userinfo e sem
fragmento, cujo `OAuthClientId` esteja ausente ou cujo `OAuthClientAuthMethod`
não seja um método conhecido. O resultado SHALL ser uma falha com motivo
`Unknown`, cuja mensagem nomeia o campo, diz que nenhuma requisição foi feita e
SHALL NOT conter o valor da credencial. `TokenRequestRejected` SHALL NOT ser usado
nesse caso, porque nenhum pedido chegou ao servidor de autorização.

#### Scenario: Teste não salvo com header customizado envia o token no header configurado
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e a credencial `abc`,
  para um servidor MCP que só aceita requisições com `X-API-TOKEN: abc`
- **THEN** a API responde com HTTP 200 e um resultado indicando sucesso, e
  as requisições recebidas pelo servidor não têm header `Authorization`

#### Scenario: Header customizado recusado pelo servidor é credencial rejeitada
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e uma credencial que o
  servidor MCP recusa com HTTP 401
- **THEN** a API responde com HTTP 200 e um resultado indicando falha, com o
  motivo de credencial rejeitada

#### Scenario: Descoberta de tools de servidor salvo com header customizado
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um servidor
  salvo com `authType: "CustomHeader"`, cujo servidor MCP só aceita o header
  configurado com a credencial persistida
- **THEN** a API responde com HTTP 200 e a lista de tools do servidor

#### Scenario: Nome de header recusado em servidor salvo não vaza o segredo
- **WHEN** um servidor tem, gravado por SQL direto, `AuthType`
  `CustomHeader`, `AuthHeaderName` `Content-Type` e uma credencial cifrada que
  decifra para um valor conhecido, e um cliente envia `GET
  /mcp-servers/{id}/tools` e `POST /mcp-servers/{id}/test` para ele
- **THEN** as duas respostas indicam falha com motivo `Unknown`, nenhuma
  requisição é feita à URL do servidor, e o texto bruto de nenhuma das duas
  respostas contém a credencial

#### Scenario: BearerToken continua enviando Authorization Bearer
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "BearerToken"` e a credencial `abc`, para um servidor MCP que só aceita
  `Authorization: Bearer abc`
- **THEN** a API responde com HTTP 200 e um resultado indicando sucesso

#### Scenario: OAuth envia o token obtido como Bearer e não envia o secret ao servidor MCP
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "OAuthClientCredentials"` e a credencial `segredo`, cujo endpoint de token
  emite o token `abc`
- **THEN** toda requisição recebida pelo servidor MCP tem `Authorization: Bearer
  abc`, e nenhuma delas contém `segredo`

#### Scenario: Linha OAuth salva com URL de token http não pede token
- **WHEN** um servidor tem, gravado por SQL direto, `AuthType`
  `OAuthClientCredentials` e `OAuthTokenUrl` `http://auth.example.com/token`, e um
  cliente envia `POST /mcp-servers/{id}/test` para ele
- **THEN** a resposta indica falha com motivo `Unknown`, a mensagem cita
  `oauthTokenUrl`, e nenhum pedido é feito ao endpoint de token nem à URL do
  servidor MCP

#### Scenario: Credencial Bearer salva com quebra de linha não sai na requisição
- **WHEN** um servidor tem, gravado por SQL direto, `AuthType` `BearerToken` e
  uma credencial cifrada que decifra para `abc\r\nX-Injetado: 1`, e um cliente
  envia `POST /mcp-servers/{id}/test` e `GET /mcp-servers/{id}/tools` para ele
- **THEN** as duas respostas indicam falha com o motivo `SavedCredentialInvalid` e
  a mensagem fixa, nenhuma requisição chega ao servidor falso, o texto bruto de nenhuma das
  duas respostas contém a credencial, e o log do `apps/api` tem duas linhas do
  evento `McpServerSavedCredentialRejected` com o id do servidor, o tipo e o
  motivo `SavedCredentialInvalid`, nenhuma com a credencial

#### Scenario: Vínculo de agente com servidor de credencial salva inválida
- **WHEN** um cliente envia `PUT /agents/{id}/mcp-servers` com um servidor
  `CustomHeader` cuja credencial salva decifra para um valor com `\n`
- **THEN** a API responde com o 502 do vínculo, cujo `detail` traz a mensagem
  fixa, o vínculo do agente fica como estava, nenhuma requisição chega ao
  servidor falso, e nem o texto bruto da resposta nem o log do `apps/api` contêm
  a credencial

#### Scenario: Credencial Bearer salva com espaço na ponta não é recusada
- **WHEN** um servidor tem, gravado por SQL direto, `AuthType` `BearerToken` e
  uma credencial que decifra para `abc `, e um cliente envia
  `POST /mcp-servers/{id}/test`
- **THEN** a requisição chega ao servidor falso, e o resultado não é a falha de
  credencial salva inválida

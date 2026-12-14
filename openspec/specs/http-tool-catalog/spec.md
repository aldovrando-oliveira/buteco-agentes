# http-tool-catalog Specification

## Purpose
O catálogo de Ferramentas no `apps/api` (#342, fatia 1 da #340): APIs REST cadastradas para virar
funções dos agentes. Cadastro, edição, ativação e desativação, as quatro autenticações do MCP com a
credencial cifrada por chave própria e presa ao destino, a URL base e a URL de token só pelo Admin,
o teste de token OAuth e os motivos dele no fio, e a checagem de boot da chave. Introduzida pela
change `catalogo-de-ferramentas` (ver `openspec/changes/archive/2026-12-07-catalogo-de-ferramentas/`).
## Requirements
### Requirement: Cadastro de Ferramenta pelo Admin

O `apps/api` SHALL permitir cadastrar uma Ferramenta (`HttpTool`) por `POST /http-tools/`, só para o
Admin pelo papel gravado: o usuário do `sub` do token, ativo, com papel gravado Admin no momento da
requisição (o critério das rotas de Admin da capability `route-roles`). Quem não é Admin pelo papel
gravado SHALL receber `403`, e nada SHALL ser gravado. O motivo é a decisão V2 da #340, que cita o
advisory `GHSA-3j3v-pm5v-5jqv`: cadastrar é escolher o destino das chamadas.

O corpo SHALL ter:

- `name`, obrigatório; nomes repetidos são permitidos;
- `description`, opcional, gravada vazia quando ausente; é texto para o operador;
- `baseUrl`, obrigatória, aparada nas pontas pelos caracteres de `McpUrlRules.TrimEdges` e aceita só
  pela regra de `McpUrlRules.IsAccepted` (URL absoluta `http` ou `https`, sem usuário e senha), com a
  mensagem "Informe uma URL absoluta http ou https, sem usuário e senha." no campo `baseUrl`; a URL
  gravada é a aparada;
- `authType` e os campos do tipo, pelo requisito "Autenticação da Ferramenta";
- `credential`, obrigatória quando `authType` não é `None`;
- `defaultTimeoutSeconds` e `responseMaxCharacters`, pelo requisito "Limites da chamada".

Com o corpo válido, a API SHALL responder `201` com a Ferramenta criada, ativa, e o cabeçalho
`Location` `/http-tools/{id}`. Erros de validação SHALL responder `400` em `problem+json` com os
campos em `errors`, sem gravar nada.

#### Scenario: Admin cadastra uma Ferramenta sem autenticação
- **WHEN** um Admin pelo papel gravado envia `POST /http-tools/` com `name` "Pedidos", `baseUrl`
  " https://pedidos.exemplo.test/api " e `authType` `None`
- **THEN** a API responde `201` com `isActive` `true`, `baseUrl` "https://pedidos.exemplo.test/api",
  `description` vazia, `defaultTimeoutSeconds` 15 e `responseMaxCharacters` 8000

#### Scenario: Operador não cadastra Ferramenta
- **WHEN** um Operador envia `POST /http-tools/` com um corpo válido
- **THEN** a API responde `403`, e `GET /http-tools/` não lista nenhuma Ferramenta nova

#### Scenario: Admin rebaixado com o token ainda admin não cadastra
- **WHEN** um usuário rebaixado de Admin a Operador, com o access token emitido antes do
  rebaixamento ainda com `role` `admin`, envia `POST /http-tools/` com um corpo válido
- **THEN** a API responde `403`, e nada é gravado

#### Scenario: URL base fora do formato
- **WHEN** um Admin envia `POST /http-tools/` com `baseUrl` "ftp://pedidos.exemplo.test"
- **THEN** a API responde `400` com "Informe uma URL absoluta http ou https, sem usuário e senha." em
  `errors.baseUrl`, e nada é gravado

#### Scenario: Nome ausente
- **WHEN** um Admin envia `POST /http-tools/` sem `name`
- **THEN** a API responde `400` com "O nome da Ferramenta é obrigatório." em `errors.name`

#### Scenario: Credencial ausente com tipo que a exige
- **WHEN** um Admin envia `POST /http-tools/` com `authType` `BearerToken` e sem `credential`
- **THEN** a API responde `400` com "A credencial é obrigatória para o tipo de autenticação
  informado." em `errors.credential`, e nada é gravado

### Requirement: Listagem e consulta de Ferramentas

`GET /http-tools/` SHALL devolver todas as Ferramentas, ativas e inativas, ordenadas por `createdAt`
com desempate crescente por `id`. `GET /http-tools/{id}` SHALL devolver a Ferramenta, ou `404` quando
o id não existe. As duas SHALL abrir para Admin, Operador e Leitor.

A resposta SHALL ter `id`, `name`, `description`, `baseUrl`, `authType`, `authHeaderName`,
`oauthTokenUrl`, `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`, `oauthAudience`,
`oauthSendResource`, `defaultTimeoutSeconds`, `responseMaxCharacters`, `operationCount`, `isActive`,
`createdAt` e `updatedAt`. Os campos de um tipo SHALL ser nulos nos outros tipos. A resposta SHALL NOT
ter a credencial nem o client secret, em claro ou cifrados, nem campo que os contenha.

`operationCount` SHALL ser a quantidade de operações gravadas da Ferramenta no momento da resposta,
em toda resposta que devolve uma Ferramenta (lista, detalhe, cadastro, edição, ativação e
desativação). Na lista, a contagem SHALL sair da mesma consulta que lê as Ferramentas, sem uma consulta
por Ferramenta. É a fonte da coluna "Endpoints" da lista do painel (#347).

#### Scenario: Leitor lê a lista
- **WHEN** um Leitor chama `GET /http-tools/` com duas Ferramentas cadastradas, uma delas inativa
- **THEN** a API responde `200` com as duas

#### Scenario: Empate de criação desempata por id
- **WHEN** duas Ferramentas têm o mesmo `createdAt` e foram inseridas em ordem oposta à ordem
  crescente dos seus `id`
- **THEN** `GET /http-tools/` as devolve em ordem crescente de `id`

#### Scenario: Ferramenta inexistente
- **WHEN** um cliente chama `GET /http-tools/{id}` com um id que não existe
- **THEN** a API responde `404`

#### Scenario: Quantidade de operações na lista
- **WHEN** um Leitor chama `GET /http-tools/` com uma Ferramenta sem operação e outra com duas
- **THEN** a primeira vem com `operationCount` 0 e a segunda com 2

#### Scenario: A contagem acompanha a exclusão da operação
- **WHEN** uma das duas operações de uma Ferramenta é excluída e um Operador chama
  `GET /http-tools/{id}`
- **THEN** a resposta traz `operationCount` 1

#### Scenario: As respostas de escrita trazem a contagem
- **WHEN** um Operador edita o nome de uma Ferramenta com três operações, e depois a desativa
- **THEN** as duas respostas trazem `operationCount` 3

#### Scenario: A lista conta numa consulta só
- **WHEN** `GET /http-tools/` é chamado com cinco Ferramentas cadastradas, cada uma com operações
- **THEN** a API lê `http_tools` e `http_tool_operations` numa única consulta SQL para montar a lista

### Requirement: Atualização de Ferramenta

`PUT /http-tools/{id}` SHALL atualizar nome, descrição, URL base, autenticação, credencial e limites,
com a mesma validação do cadastro, para o Admin e o Operador, sujeito ao requisito "Destino da
Ferramenta só pelo Admin". `defaultTimeoutSeconds` e `responseMaxCharacters` ausentes SHALL manter
os valores gravados. Id inexistente SHALL responder `404`. A credencial em branco SHALL significar
"manter a atual", com as exceções do requisito "Credencial presa ao destino". A ordem das recusas
SHALL ser: forma (`400`), existência (`404`), destino (`403`), credencial (`400`); nenhuma delas
grava nada.

#### Scenario: Operador edita o que não é destino
- **WHEN** um Operador envia `PUT /http-tools/{id}` mudando `name`, `description`,
  `defaultTimeoutSeconds` e `oauthScope` de uma Ferramenta OAuth, com a mesma `baseUrl` e a mesma
  `oauthTokenUrl` e sem `credential`
- **THEN** a API responde `200` com os valores novos, e o client secret gravado continua o mesmo

#### Scenario: Limites ausentes mantêm os gravados
- **WHEN** um Operador envia `PUT /http-tools/{id}` sem `defaultTimeoutSeconds` nem
  `responseMaxCharacters` para uma Ferramenta gravada com 30 e 2000
- **THEN** a resposta traz `defaultTimeoutSeconds` 30 e `responseMaxCharacters` 2000

#### Scenario: Atualização de Ferramenta inexistente
- **WHEN** um Admin envia `PUT /http-tools/{id}` com um id que não existe e um corpo válido
- **THEN** a API responde `404`

### Requirement: Destino da Ferramenta só pelo Admin

Na atualização, alterar a URL base ou a URL de token do OAuth SHALL ser só do Admin pelo papel
gravado (decisão V2 da #340; advisory `GHSA-3j3v-pm5v-5jqv`). Alterar SHALL ser, comparando o valor
informado com o gravado, depois de aparar as pontas pelos caracteres de `McpUrlRules.TrimEdges`, em
comparação ordinal:

- a `baseUrl` informada diferente da gravada;
- com o tipo informado `OAuthClientCredentials`, a `oauthTokenUrl` informada diferente da gravada,
  sendo a gravada nula quando o tipo gravado não é `OAuthClientCredentials`. Entrar no tipo
  `OAuthClientCredentials` e trocar a `oauthTokenUrl` mantendo-o são alterações.

Sair do tipo `OAuthClientCredentials` SHALL NOT ser alteração de destino: a URL de token sai, e o
destino continua a URL base gravada. A credencial segue o requisito "Credencial presa ao destino".

Quem não é Admin pelo papel gravado SHALL receber `403` em `problem+json` com o `title` "Só o Admin
altera a URL base e a URL de token de uma Ferramenta.", e a Ferramenta gravada SHALL continuar igual,
inclusive nos campos que o pedido também mudava. Um token cujo `sub` não é usuário ativo SHALL seguir
a regra de quem não é Admin.

#### Scenario: Operador troca a URL base
- **WHEN** um Operador envia `PUT /http-tools/{id}` com `baseUrl` "https://outro.exemplo.test/api" e
  `name` novo, numa Ferramenta gravada com "https://pedidos.exemplo.test/api"
- **THEN** a API responde `403` com o `title` "Só o Admin altera a URL base e a URL de token de uma
  Ferramenta.", e `GET /http-tools/{id}` devolve a URL base e o nome anteriores

#### Scenario: Operador troca a URL de token
- **WHEN** um Operador envia `PUT /http-tools/{id}` numa Ferramenta OAuth com `oauthTokenUrl`
  "https://auth2.exemplo.test/token", diferente da gravada, e a mesma `baseUrl`
- **THEN** a API responde `403`, e a URL de token e o client secret gravados continuam os mesmos

#### Scenario: Operador troca o tipo para OAuth
- **WHEN** um Operador envia `PUT /http-tools/{id}` numa Ferramenta `BearerToken` com `authType`
  `OAuthClientCredentials`, os campos OAuth válidos e o client secret
- **THEN** a API responde `403`, e nada é gravado: a Ferramenta continua `BearerToken`, com a mesma
  credencial e os campos OAuth nulos

#### Scenario: Operador tira a Ferramenta do OAuth
- **WHEN** um Operador envia `PUT /http-tools/{id}` numa Ferramenta OAuth com `authType`
  `BearerToken`, uma credencial nova e a mesma `baseUrl`
- **THEN** a API responde `200` com `authType` `BearerToken` e os campos OAuth nulos, e a credencial
  gravada é a nova

#### Scenario: Operador tira a Ferramenta do OAuth sem credencial nova
- **WHEN** um Operador envia `PUT /http-tools/{id}` numa Ferramenta OAuth com `authType`
  `BearerToken`, a mesma `baseUrl` e sem `credential`
- **THEN** a API responde `400` em `errors.credential`, e a Ferramenta continua OAuth com o secret
  gravado

#### Scenario: Operador põe a Ferramenta no OAuth com a URL de token igual à que existia antes
- **WHEN** um Operador envia `PUT /http-tools/{id}` numa Ferramenta `BearerToken`, que já foi OAuth
  com a URL de token "https://auth.exemplo.test/token", com `authType` `OAuthClientCredentials` e
  essa mesma `oauthTokenUrl`
- **THEN** a API responde `403`, e nada é gravado

#### Scenario: Só espaço nas pontas não é alteração
- **WHEN** um Operador envia `PUT /http-tools/{id}` com a `baseUrl` gravada cercada de espaços
- **THEN** a API responde `200`, e a URL base gravada continua a mesma

#### Scenario: Admin troca a URL base
- **WHEN** um Admin pelo papel gravado envia `PUT /http-tools/{id}` com `baseUrl` nova
- **THEN** a API responde `200` com a URL base nova

#### Scenario: Admin rebaixado não troca a URL base
- **WHEN** um usuário rebaixado de Admin a Operador, com o access token ainda com `role` `admin`,
  envia `PUT /http-tools/{id}` com `baseUrl` nova
- **THEN** a API responde `403`, e nada é gravado

### Requirement: Credencial presa ao destino

A credencial gravada SHALL estar presa ao tipo e ao destino para os quais foi informada, pela regra
de `OutboundAuth/` que o servidor MCP usa (`OutboundCredentialBinding`), com o destino sendo a URL
base e, no tipo `OAuthClientCredentials`, também a `oauthTokenUrl` e o `oauthClientId`:

- tipo mantido, destino mantido e credencial em branco: a credencial SHALL ser mantida;
- tipo trocado entre dois tipos que exigem credencial: a atualização SHALL exigir credencial nova;
- tipo trocado para `None`: a credencial SHALL ser removida;
- tipo mantido, destino trocado e credencial em branco: a credencial SHALL ser mantida só quando quem
  chama é o Admin pelo papel gravado, e o `apps/api` SHALL registrar em log, com nível
  `Information`, o id da Ferramenta, o id do usuário e, para cada campo de destino que mudou, a
  origem (esquema, host e porta) anterior e a nova, ou o `oauthClientId` anterior e o novo, e SHALL
  NOT registrar caminho, query nem credencial. Para quem não é Admin, a atualização SHALL ser
  recusada com `400` no campo `credential`, sem gravar nada. No tipo OAuth a mensagem SHALL ser
  "Informe o client secret de novo: o secret salvo não é reaproveitado com outra URL base, outra URL
  de token ou outro cliente.".

#### Scenario: Operador troca o client id sem informar o secret
- **WHEN** um Operador envia `PUT /http-tools/{id}` numa Ferramenta OAuth com `oauthClientId` novo,
  as mesmas URLs e sem `credential`
- **THEN** a API responde `400` com "Informe o client secret de novo: o secret salvo não é
  reaproveitado com outra URL base, outra URL de token ou outro cliente." em `errors.credential`, e
  o client id gravado continua o anterior

#### Scenario: Admin troca a URL base mantendo a credencial
- **WHEN** um Admin pelo papel gravado envia `PUT /http-tools/{id}` numa Ferramenta `BearerToken` com
  `baseUrl` "https://novo.exemplo.test/v2?chave=x" e sem `credential`
- **THEN** a API responde `200`, a credencial gravada continua a mesma, e uma linha de log
  `Information` traz o id da Ferramenta, o id do Admin, `https://pedidos.exemplo.test` e
  `https://novo.exemplo.test`, sem `/v2`, sem `chave=x` e sem a credencial

#### Scenario: Troca de tipo exige credencial nova
- **WHEN** um Admin envia `PUT /http-tools/{id}` numa Ferramenta `BearerToken` com `authType`
  `CustomHeader`, o nome do header e sem `credential`
- **THEN** a API responde `400` em `errors.credential`, e a Ferramenta continua `BearerToken`

#### Scenario: Tipo None remove a credencial
- **WHEN** um Operador envia `PUT /http-tools/{id}` numa Ferramenta `BearerToken` com `authType`
  `None` e a mesma `baseUrl`
- **THEN** a API responde `200`, e a linha gravada não tem credencial

### Requirement: Autenticação da Ferramenta

A Ferramenta SHALL aceitar os quatro tipos de autenticação do servidor MCP, por nome de membro sem
diferenciar caixa: `None`, `BearerToken`, `CustomHeader` e `OAuthClientCredentials`, com as mesmas
regras, chaves de erro e mensagens de validação de `OutboundAuth/` que o servidor MCP usa: nome do
header, valor da credencial em header (só `0x20`–`0x7E`, sem espaço nas pontas), e os campos do
OAuth (`oauthTokenUrl`, `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`, `oauthAudience`,
`oauthSendResource`). Duas diferenças, e só elas:

- `oauthSendResource` ausente ou nulo SHALL valer `false`, e o valor efetivo SHALL ser gravado;
- o nome do header do `CustomHeader` SHALL aceitar o prefixo `Mcp-`. Os outros nomes reservados do
  servidor MCP (`Accept`, `Last-Event-ID`, `Host` e os de conexão) SHALL continuar recusados.

#### Scenario: resource desligado por padrão
- **WHEN** um Admin cadastra uma Ferramenta `OAuthClientCredentials` sem `oauthSendResource`
- **THEN** a resposta traz `oauthSendResource` `false`

#### Scenario: Header com prefixo Mcp- aceito na Ferramenta
- **WHEN** um Admin cadastra uma Ferramenta `CustomHeader` com `authHeaderName` "Mcp-Chave"
- **THEN** a API responde `201`

#### Scenario: O servidor MCP continua recusando o prefixo Mcp-
- **WHEN** um cliente envia `POST /mcp-servers/` com `authType` `CustomHeader` e `authHeaderName`
  "Mcp-Chave"
- **THEN** a API responde `400` com "Headers com prefixo Mcp- são do protocolo MCP e não podem levar
  a credencial." em `errors.authHeaderName`

#### Scenario: Header Host recusado na Ferramenta
- **WHEN** um Admin cadastra uma Ferramenta `CustomHeader` com `authHeaderName` "Host"
- **THEN** a API responde `400` em `errors.authHeaderName`, e nada é gravado

#### Scenario: Credencial com quebra de linha
- **WHEN** um Admin cadastra uma Ferramenta `BearerToken` com uma credencial que contém CR/LF
- **THEN** a API responde `400` em `errors.credential`, e a mensagem não contém a credencial

### Requirement: Limites da chamada

`defaultTimeoutSeconds` SHALL ser um inteiro de 1 a 30, com padrão 15. `responseMaxCharacters` SHALL
ser um inteiro de 1000 a 20000, com padrão 8000. Ausentes no cadastro, SHALL valer o padrão. Fora da
faixa, ou com valor que não é inteiro, a API SHALL responder `400` no campo, sem gravar nada.

#### Scenario: Timeout acima do teto
- **WHEN** um Admin cadastra uma Ferramenta com `defaultTimeoutSeconds` 31
- **THEN** a API responde `400` em `errors.defaultTimeoutSeconds`, e nada é gravado

#### Scenario: Os extremos das faixas são aceitos
- **WHEN** um Admin cadastra uma Ferramenta com `defaultTimeoutSeconds` 1 e `responseMaxCharacters`
  20000, e outra com 30 e 1000
- **THEN** as duas respostas são `201` com os valores enviados

#### Scenario: Limite da resposta abaixo do piso
- **WHEN** um Operador envia `PUT /http-tools/{id}` com `responseMaxCharacters` 999
- **THEN** a API responde `400` em `errors.responseMaxCharacters`, e o valor gravado continua o
  anterior

### Requirement: Ativação e desativação de Ferramenta

`POST /http-tools/{id}/activate` e `POST /http-tools/{id}/deactivate` SHALL mudar `isActive` e
responder `200` com a Ferramenta, ou `404` quando o id não existe, para o Admin e o Operador. A
Ferramenta inativa SHALL continuar listada, consultável, editável e testável. A Ferramenta SHALL
NOT ter exclusão: `DELETE /http-tools/{id}` SHALL responder `405`.

#### Scenario: Desativar e reativar
- **WHEN** um Operador desativa uma Ferramenta e depois a reativa
- **THEN** a primeira resposta traz `isActive` `false`, a segunda `true`, e os outros campos e a
  credencial continuam os mesmos

#### Scenario: Ferramenta inativa continua editável
- **WHEN** um Operador envia `PUT /http-tools/{id}` mudando o `name` de uma Ferramenta inativa
- **THEN** a API responde `200` com o nome novo e `isActive` `false`

#### Scenario: Sem exclusão
- **WHEN** um Admin envia `DELETE /http-tools/{id}` de uma Ferramenta existente
- **THEN** a API responde `405`, e a Ferramenta continua listada

### Requirement: Teste de token OAuth da Ferramenta

O `apps/api` SHALL oferecer o teste de token só para o tipo `OAuthClientCredentials`, em duas rotas:

- `POST /http-tools/token-test`, com a configuração no corpo (`baseUrl`, `authType`, os campos OAuth e
  o client secret em `credential`, obrigatório), só para o Admin pelo papel gravado, com a mesma
  validação do cadastro;
- `POST /http-tools/{id}/token-test`, com a configuração e o secret gravados, para o Admin e o
  Operador, inclusive com a Ferramenta inativa; `404` quando o id não existe.

Com tipo diferente de `OAuthClientCredentials`, as duas SHALL responder `400` com "O teste de token
existe só para o tipo de autenticação OAuthClientCredentials." em `errors.authType`, sem nenhuma
conexão. O teste SHALL pedir um token novo a cada chamada, sem cache, pelo mesmo pedido da capability
`mcp-oauth-client-credentials` ("Pedido de token ao endpoint configurado"), com o `resource` igual à
URL base na forma `scheme://host[:porta]/path` só quando `oauthSendResource` é `true`. O teste SHALL
NOT abrir nenhuma conexão à URL base.

O resultado SHALL ser `200` com `success`, `failureReason` e `message`. Com sucesso, `success` é
`true` e os outros dois são nulos; o resultado SHALL NOT trazer o token, o `expires_in` nem nada da
resposta do servidor de autorização. Com falha, a mensagem SHALL seguir a classificação de
"Leitura e classificação da resposta do endpoint de token" da capability
`mcp-oauth-client-credentials`, sem o fecho "Nenhuma requisição foi feita ao servidor MCP.", que lá
pertence ao servidor MCP.

#### Scenario: Token obtido
- **WHEN** um Operador chama `POST /http-tools/{id}/token-test` numa Ferramenta OAuth cujo endpoint de
  token responde 200 com um `access_token` Bearer
- **THEN** a API responde `200` com `success` `true`, e o texto bruto da resposta não contém o token

#### Scenario: resource fora do pedido por padrão
- **WHEN** o teste de token sai para uma Ferramenta gravada com `oauthSendResource` `false`
- **THEN** o corpo recebido pelo endpoint de token não tem `resource`

#### Scenario: Cliente recusado
- **WHEN** um Operador chama `POST /http-tools/{id}/token-test` e o endpoint de token responde 401 com
  `invalid_client`
- **THEN** a API responde `200` com `failureReason` `OAuthClientRejected` e a mensagem "O servidor de
  autorização auth.exemplo.test recusou o cliente (401, invalid_client)."

#### Scenario: Teste de Ferramenta sem OAuth
- **WHEN** um Operador chama `POST /http-tools/{id}/token-test` numa Ferramenta `BearerToken`
- **THEN** a API responde `400` em `errors.authType`, e nenhuma conexão é aberta

#### Scenario: Operador não testa configuração não salva
- **WHEN** um Operador envia `POST /http-tools/token-test` com uma configuração OAuth válida
- **THEN** a API responde `403`, e o endpoint de token não recebe nenhuma conexão

#### Scenario: Dois testes, dois pedidos
- **WHEN** um Operador chama `POST /http-tools/{id}/token-test` duas vezes seguidas
- **THEN** o endpoint de token recebe dois pedidos

#### Scenario: Credencial gravada que não decifra
- **WHEN** um Operador chama `POST /http-tools/{id}/token-test` e o secret gravado não decifra com a
  chave configurada
- **THEN** a API responde `200` com `failureReason` `CredentialDecryptionFailed`, e nenhuma conexão é
  aberta

### Requirement: Motivos do teste de token no fio

`failureReason` do teste de token SHALL trafegar como string com o nome do membro, de um enum próprio
da Ferramenta com exatamente estes membros: `TokenEndpointBlocked`, `TokenEndpointUnavailable`,
`OAuthClientRejected`, `TokenRequestRejected`, `TokenResponseInvalid`, com o significado que eles têm
no servidor MCP; `CredentialDecryptionFailed`, quando o secret gravado não decifra; e `Unknown`,
quando a configuração OAuth gravada está incompleta. O conjunto de nomes escritos SHALL ser exatamente
esse. Os motivos do servidor MCP SHALL continuar os mesmos, com as mesmas mensagens.

O `apps/frontend` SHALL manter a lista de motivos da tela da Ferramenta (a união
`HttpToolTokenTestFailureReason` e as chaves do `Record` de orientações do resultado do teste de
token) igual ao conjunto de nomes que o `apps/api` serializa para esse enum. Um teste do `apps/api`
SHALL ler os dois arquivos reais do frontend e comparar com o texto JSON produzido pela serialização de
cada membro com as opções da API, sem desserializar para o mesmo tipo, e sem ler a lista de motivos do
servidor MCP.

#### Scenario: Os nomes no fio
- **WHEN** cada membro do enum de motivos da Ferramenta é serializado como a resposta HTTP o
  serializa
- **THEN** os textos escritos são exatamente `TokenEndpointBlocked`, `TokenEndpointUnavailable`,
  `OAuthClientRejected`, `TokenRequestRejected`, `TokenResponseInvalid`,
  `CredentialDecryptionFailed` e `Unknown`

#### Scenario: Motivo como string na resposta real
- **WHEN** um Operador testa o token de uma Ferramenta cujo endpoint de token responde 400 com
  `invalid_scope`
- **THEN** o JSON bruto da resposta traz `"failureReason":"TokenRequestRejected"`

#### Scenario: Os motivos do MCP não mudam
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor OAuth cujo endpoint de
  token responde 401 com `invalid_client`
- **THEN** a API responde com `failureReason` `OAuthClientRejected`, e a mensagem termina com
  "Nenhuma requisição foi feita ao servidor MCP."

#### Scenario: Motivo acrescentado só na API reprova o acordo
- **WHEN** um membro novo é acrescentado ao enum de motivos da Ferramenta e não à união nem ao
  `Record` da tela da Ferramenta
- **THEN** o teste de acordo reprova, nomeando o motivo ausente

#### Scenario: As três listas iguais passam
- **WHEN** a união da tela, as chaves do `Record` e os nomes serializados pela API têm os mesmos sete
  membros
- **THEN** o teste de acordo passa

### Requirement: Destino do pedido de token da Ferramenta

O pedido de token da Ferramenta SHALL sair por um `HttpClient` nomeado próprio, `HttpToolOAuthToken`,
com a guarda de destino `GuardedConnect` e as opções de `Mcp:Destinations`, sem proxy do ambiente,
sem seguir redirect, com prazo total de 5 segundos, e com a redação de valor de header no log do
`HttpClient` ligada. Destino recusado pela guarda SHALL dar `TokenEndpointBlocked`, com a mensagem
"O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita.", sem o
endereço.

#### Scenario: URL de token bloqueada
- **WHEN** um Operador testa o token de uma Ferramenta cuja URL de token resolve para
  `169.254.169.254`
- **THEN** a API responde `200` com `failureReason` `TokenEndpointBlocked`, nenhuma conexão é aberta
  ao endereço, e o texto bruto da resposta não contém `169.254.169.254`

#### Scenario: Redirect do endpoint de token
- **WHEN** o endpoint de token responde 307 para outra URL
- **THEN** o teste falha com `TokenResponseInvalid`, e a outra URL não recebe nenhum pedido

#### Scenario: Client próprio com redação
- **WHEN** as opções do client `HttpToolOAuthToken` são resolvidas do container de produção
- **THEN** o client existe, e `ShouldRedactHeaderValue("Authorization")` é `true`

### Requirement: Credencial da Ferramenta fora de resposta, log e erro

O `apps/api` SHALL manter fora de toda saída a credencial e o client secret da Ferramenta, em claro
ou cifrados, e o access token obtido no teste: eles SHALL NOT aparecer em nenhuma resposta HTTP, em nenhuma linha de log, nem em nenhuma mensagem de
erro de validação ou de resultado de teste, inclusive quando o servidor de autorização ecoa o secret
no corpo da resposta.

#### Scenario: Sentinela no cadastro, na edição e no teste
- **WHEN** uma credencial e um client secret com a marca `sentinela-342` são usados no cadastro, na
  edição, num `400` de validação e nos dois testes de token, com o endpoint de token respondendo 400
  com um `error_description` que contém o secret
- **THEN** nenhum corpo de resposta e nenhuma linha de log capturada contém `sentinela-342`, nem o
  valor cifrado gravado

### Requirement: Cifra da credencial da Ferramenta e checagem de boot da chave

A credencial da Ferramenta SHALL ser cifrada com AES-GCM pelo envelope do `apps/api` (base64 de
`nonce (12 bytes) || ciphertext || tag (16 bytes)`, sem dado associado, texto em UTF-8), com a chave
própria `HttpTools:CredentialEncryptionKey`. No boot, o `apps/api` SHALL conferir que a chave existe,
é base64 de 32 bytes e é diferente de `Mcp:CredentialEncryptionKey`, de
`Identity:SigningKeyEncryptionKey` e de `Identity:TwoFactorEncryptionKey`. Qualquer divergência SHALL
derrubar o boot com uma mensagem que nomeia a chave e não contém o valor de nenhuma delas.

#### Scenario: Chave ausente
- **WHEN** o `apps/api` sobe sem `HttpTools:CredentialEncryptionKey`
- **THEN** o boot falha com uma mensagem que nomeia `HttpTools:CredentialEncryptionKey`

#### Scenario: Chave com tamanho errado
- **WHEN** o `apps/api` sobe com `HttpTools:CredentialEncryptionKey` em base64 de 16 bytes
- **THEN** o boot falha nomeando a chave

#### Scenario: Chave igual à do MCP
- **WHEN** o `apps/api` sobe com `HttpTools:CredentialEncryptionKey` igual a
  `Mcp:CredentialEncryptionKey`
- **THEN** o boot falha nomeando as duas chaves, e a mensagem não contém o valor

#### Scenario: Composição real sobe
- **WHEN** o host de produção do `apps/api` é construído com as chaves de desenvolvimento
- **THEN** a checagem passa

#### Scenario: A credencial gravada não está em claro
- **WHEN** um Admin cadastra uma Ferramenta `BearerToken` com a credencial "segredo-de-teste"
- **THEN** a coluna da credencial na linha gravada não contém "segredo-de-teste", e a cifra com a
  chave configurada a decifra de volta

### Requirement: Persistência durável do catálogo de Ferramentas

As Ferramentas SHALL ser gravadas no PostgreSQL do `apps/api`, na tabela `http_tools`, criada por
migração, com o tipo de autenticação e o método do OAuth gravados como o nome do membro.

#### Scenario: Os enums gravados por nome
- **WHEN** um Admin cadastra uma Ferramenta `OAuthClientCredentials` com `oauthClientAuthMethod`
  `ClientSecretPost`
- **THEN** a linha de `http_tools` tem `OAuthClientCredentials` no tipo e `ClientSecretPost` no
  método, como texto

#### Scenario: Sem migração pendente
- **WHEN** `dotnet ef migrations has-pending-model-changes` roda no `apps/api` depois da migração
- **THEN** não há mudança pendente


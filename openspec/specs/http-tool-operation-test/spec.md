# http-tool-operation-test Specification

## Purpose
TBD - created by archiving change testar-operacao. Update Purpose after archive.
## Requirements
### Requirement: Teste de uma operação com a Ferramenta salva
O `apps/api` SHALL oferecer o teste de uma operação de Ferramenta em `POST /http-tools/{id}/operations/test` (rascunho
de uma operação nova) e em `POST /http-tools/{id}/operations/{operationId}/test` (rascunho sobre uma operação salva da
mesma Ferramenta). O pedido SHALL trazer o rascunho da operação no contrato do cadastro, os argumentos como o modelo
mandaria e a confirmação de efeito colateral. O rascunho SHALL ser validado pelas regras do cadastro da operação
contra a Ferramenta salva, e o inválido SHALL ser recusado com `400` sem nenhuma requisição. A URL base, a
autenticação e a credencial SHALL vir sempre da Ferramenta salva. O pedido SHALL NOT ter campo de destino, e um campo
desconhecido SHALL ser recusado com `400` para qualquer papel, sem nenhuma requisição. No rascunho sobre uma operação
salva, o valor fixo secreto não reenviado SHALL usar o valor gravado. Ferramenta inexistente, ou operação inexistente
ou de outra Ferramenta, SHALL responder `404`.

#### Scenario: Teste de um GET com a Ferramenta salva
- **WHEN** um Operador testa o rascunho de um `GET /pedidos/{id}` com `id` igual a `42`, numa Ferramenta cuja URL base
  salva aponta para um servidor falso
- **THEN** o servidor falso recebe `GET /pedidos/42` no host da URL base, e a resposta é `200` com a requisição
  enviada, a resposta da API e o texto ao modelo

#### Scenario: Pedido de teste tentando mudar o destino
- **WHEN** um Operador envia um pedido de teste com `baseUrl` apontando para outro servidor falso, e outro com
  `oauthTokenUrl`
- **THEN** os dois respondem `400`, e nenhum dos servidores falsos recebe requisição

#### Scenario: Rascunho inválido
- **WHEN** o rascunho tem um path que as regras da operação recusam
- **THEN** a resposta é `400` com o campo em `operation.path`, e nenhuma requisição é feita

#### Scenario: Segredo mantido no rascunho de uma operação salva
- **WHEN** o rascunho sobre uma operação salva não reenvia o valor do parâmetro fixo secreto `api_key`
- **THEN** a requisição enviada leva o valor gravado, e a requisição mostrada o mascara

### Requirement: A mesma montagem e o mesmo texto ao modelo da execução
O teste SHALL conferir os argumentos, montar a requisição, ler a resposta e compor o texto ao modelo pelas funções de
`libs/HttpToolContract` que a execução do `apps/workers` usa (`http-tool-execution`). Para a mesma operação, os
mesmos argumentos e a mesma resposta, a requisição enviada SHALL ser a mesma da execução, e o texto ao modelo SHALL
ser idêntico ao que a execução entrega ao modelo, em todos os casos do V1: corpo entregue, cortado ou vazio,
não-JSON, binário, redirect, erro, destino recusado, falha de autenticação, falha de rede e prazo.

#### Scenario: O teste e a execução contra o mesmo servidor
- **WHEN** a mesma operação, com os mesmos argumentos, é chamada pelo teste do `apps/api` e pela execução do
  `apps/workers` contra um servidor falso que lê a linha de requisição bruta e responde, um caso por vez, cada linha
  da tabela do V1
- **THEN** a linha de requisição bruta e os headers, fora o valor da autenticação, são iguais nos dois caminhos, e o
  texto ao modelo é idêntico em cada caso

### Requirement: Rede e prazo do teste
A conexão do teste SHALL passar pela guarda de destino de `libs/OutboundDestinations`, com as opções
`Mcp:Destinations`, SHALL NOT usar o proxy do ambiente e SHALL NOT seguir redirect, com prazo de conexão de 5 s. O
teste SHALL ter um prazo único, o `timeoutSeconds` do rascunho ou, nulo, o `defaultTimeoutSeconds` da Ferramenta, de
1 a 30 s, cobrindo o pedido de token, a conexão, a espera da resposta e a leitura do corpo.

#### Scenario: Destino recusado
- **WHEN** a URL base salva da Ferramenta resolve para `169.254.169.254`
- **THEN** nenhuma conexão é aberta ao endereço, e o resultado tem o desfecho de destino recusado e o texto fixo de
  destino ao modelo

#### Scenario: Redirect não seguido
- **WHEN** a API responde `307` com `Location` para outro servidor falso
- **THEN** o outro servidor não recebe nada, e o texto ao modelo é o texto fixo de redirecionamento

#### Scenario: Corpo que chega devagar
- **WHEN** a API responde `200` JSON e envia um byte a cada 500 ms, com timeout de 2 s
- **THEN** o teste termina no prazo, com o texto fixo de prazo ao modelo

### Requirement: O que o operador recebe
O corpo SHALL ser lido do stream pela mesma leitura limitada da execução, com o mesmo teto (o limite efetivo da
operação), também quando o texto ao modelo é fixo, e a leitura SHALL parar ao atingir o limite ou no primeiro byte que
não é UTF-8 válido. O resultado do teste SHALL trazer a requisição enviada (método, URL, headers e body), com a credencial, o access token
e os valores fixos secretos trocados por `********`; a resposta da API (status, duração, tipo do conteúdo, tamanho e
o corpo, com o limite efetivo da operação e a omissão de segredo da execução); e o texto ao modelo. Corpo binário
SHALL NOT ser mostrado. O corpo SHALL ser mostrado ao operador também quando o texto ao modelo é um texto fixo (3xx,
5xx, não-JSON), e o texto ao modelo SHALL continuar o da execução.

#### Scenario: 5xx com corpo
- **WHEN** a API responde `500` com `application/json` e o corpo `{"erro": "interno"}`
- **THEN** a resposta mostrada traz `500` e esse corpo, e o texto ao modelo é exatamente o texto fixo de erro com
  `HTTP 500`

#### Scenario: Corpo binário
- **WHEN** a API responde `200` com `application/json` e bytes que não são UTF-8 válido
- **THEN** a resposta mostrada não traz corpo e indica binário, e o texto ao modelo é o texto fixo de não-JSON

#### Scenario: Corpo infinito é cortado no stream, também no 5xx
- **WHEN** a API responde `200` JSON, e depois `500` JSON, com um corpo sem fim enviado o mais rápido possível, e o
  limite da operação é 1.000
- **THEN** cada teste termina bem antes do prazo; o corpo mostrado tem exatamente 1.000 caracteres e a marca de corte;
  no `200`, o texto ao modelo tem `HTTP 200`, os mesmos 1.000 caracteres e o aviso de corte; no `500`, o texto ao
  modelo é o texto fixo de erro

#### Scenario: Corpo binário sem fim é descartado sem ser lido
- **WHEN** a API responde `200` com `application/json`, um byte inválido em UTF-8 e depois bytes sem fim
- **THEN** o teste termina bem antes do prazo, sem corpo mostrado e com a marca de binário

#### Scenario: Sentinelas mascaradas e omitidas
- **WHEN** uma Ferramenta `BearerToken` com credencial `sentinela-cred` tem um parâmetro fixo secreto de query
  `api_key` com `sentinela-segredo`, e a API ecoa a requisição no corpo JSON
- **THEN** a requisição mostrada traz `Bearer ********` e `api_key=********`, o corpo mostrado e o texto ao modelo
  trazem `[segredo omitido]` no lugar das duas, e nem a resposta do teste nem o log contêm `sentinela-cred` ou
  `sentinela-segredo`

### Requirement: Argumentos conferidos antes de qualquer requisição
Os argumentos SHALL ser conferidos contra a função projetada do rascunho, pela conferência da execução. Argumento
inválido SHALL NOT gerar requisição, e o resultado SHALL ser `200` com o desfecho de argumento inválido, o texto ao
modelo da execução e a lista de problemas (caminho e regra) para a tela apontar os campos.

#### Scenario: Argumento acima do tamanho máximo
- **WHEN** o modelo mandaria `body.nome` com 11 caracteres para um `maxLength` 10
- **THEN** o servidor falso não recebe conexão, e o resultado traz o desfecho de argumento inválido, o texto da
  execução com a linha de `body.nome` e o problema `body.nome` com "no máximo 10 caracteres"

### Requirement: Confirmação explícita de efeito colateral
O teste de uma operação `POST`, `PUT` ou `PATCH` SHALL exigir `confirmSideEffects` verdadeiro no pedido. Sem ele, a
resposta SHALL ser `400` em `confirmSideEffects`, e nada SHALL ser enviado nem decifrado. O teste de um `GET` SHALL
NOT exigir a confirmação.

#### Scenario: POST sem a confirmação
- **WHEN** um Operador testa um `POST /pedidos` sem `confirmSideEffects`, e depois com `confirmSideEffects` falso
- **THEN** as duas respostas são `400` em `confirmSideEffects`, e o servidor falso não recebe nada

#### Scenario: POST com a confirmação
- **WHEN** o mesmo teste vem com `confirmSideEffects` verdadeiro
- **THEN** o servidor falso recebe o `POST` com o body, e a resposta é `200` com as três partes

### Requirement: Token OAuth do teste sem cache
Na Ferramenta `OAuthClientCredentials`, o teste SHALL pedir um access token novo a cada teste, pelo cliente de token
do `apps/api` e pelo client de token das Ferramentas, sem cache. O `apps/api` SHALL NOT ter cache de token. A falha
do token SHALL dar o desfecho de falha de autenticação, com o texto fixo de autenticação ao modelo e nenhuma
requisição à API. O `client_secret` SHALL NOT ir à API.

#### Scenario: Dois testes seguidos pedem dois tokens
- **WHEN** a mesma operação de uma Ferramenta OAuth é testada duas vezes seguidas
- **THEN** o endpoint de token recebe dois pedidos, e cada requisição à API leva o token do próprio teste

#### Scenario: Falha do token
- **WHEN** o endpoint de token responde `invalid_client`
- **THEN** o servidor da API não recebe nada, e o texto ao modelo é o texto fixo de autenticação

### Requirement: Fora do histórico, com registro de quem testou
O teste SHALL NOT gravar sessão, task, métrica nem qualquer dado de agente. Cada teste SHALL deixar uma linha de log
com evento fixo, com o usuário que testou, o id e o nome da Ferramenta, o nome da função, o método, o status quando
houver, a duração e o desfecho. O log SHALL NOT conter o id da operação, a URL montada, headers, corpo, argumentos
com valor, credencial, token, segredo nem a exceção.

#### Scenario: Linha de log do teste
- **WHEN** um Operador testa uma operação salva e a API responde `200` JSON
- **THEN** há uma linha do evento `HttpToolOperationTested` com o id do usuário, a Ferramenta, o nome da função, `200`
  e o desfecho, nenhuma linha de log contém o id da operação, e nenhuma task foi criada

### Requirement: Desfecho do teste pelo nome
O desfecho SHALL ser um enum serializado pelo nome do membro: `Delivered`, `DeliveredTruncated`, `NotJson`,
`Redirect`, `ServerError`, `InvalidArguments`, `DestinationBlocked`, `AuthenticationFailed`, `NetworkFailure`,
`Timeout` e `SavedConfigurationInvalid` (a Ferramenta salva não pode ser usada: credencial ausente ou que não decifra,
ou configuração OAuth inutilizável; sem texto ao modelo, porque a execução tira a Ferramenta do conjunto).

#### Scenario: Os nomes no fio
- **WHEN** cada membro do desfecho é serializado na resposta do teste
- **THEN** o JSON traz exatamente o nome do membro, para cada um dos onze


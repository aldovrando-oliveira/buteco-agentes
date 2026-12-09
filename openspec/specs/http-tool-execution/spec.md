# http-tool-execution Specification

## Purpose
TBD - created by archiving change execucao-de-ferramentas. Update Purpose after archive.
## Requirements
### Requirement: Leitura das Ferramentas, operações e vínculos pelo apps/workers
O `apps/workers` SHALL ler as tabelas `http_tools`, `http_tool_operations` e
`agent_http_tool_operations` gravadas pelo `apps/api`, sem aplicar migração ao banco (o espelho das
migrações no worker existe só para o banco dos testes e nunca é aplicado em runtime). Os enums SHALL ser lidos
pelo nome do membro, e um `auth_type` ou `oauth_client_auth_method` desconhecido SHALL ser lido como
ausente, sem impedir a leitura das outras linhas. A credencial e o valor fixo secreto SHALL ser
decifrados no formato do `AesGcmEnvelope` do `apps/api`, com a chave
`HttpTools:CredentialEncryptionKey`. O `BodySchema` SHALL ser lido do texto da coluna, com as chaves na
ordem gravada. A execução SHALL usar o nome da função da operação, e SHALL NOT usar a cópia do nome
guardada no vínculo.

#### Scenario: Linhas gravadas pelo apps/api são lidas pelo apps/workers
- **WHEN** o `apps/api` grava, pelo próprio contexto e pela própria cifra, uma Ferramenta de cada tipo
  de autenticação (inclusive OAuth com cada método), uma operação com parâmetros de path, query e
  header, um valor fixo, um valor fixo secreto, um body com chaves fora da ordem alfabética, e o vínculo
  com um agente, e o `apps/workers` lê as linhas pelo próprio contexto e pela própria cifra
- **THEN** cada enum é lido com o mesmo nome gravado, a credencial e o valor secreto decifram para os
  valores originais, `oauth_send_resource` é o gravado, e o body tem as chaves na ordem gravada

#### Scenario: Tipo de autenticação desconhecido não derruba a leitura
- **WHEN** uma Ferramenta vinculada tem, por SQL direto, um `auth_type` que esta versão não conhece, e
  outra Ferramenta vinculada ao mesmo agente é válida
- **THEN** a resolução não lança, a primeira fica fora do conjunto e as funções da segunda entram

### Requirement: Checagem de boot da chave das Ferramentas no apps/workers
No boot, o `apps/workers` SHALL conferir que `HttpTools:CredentialEncryptionKey` existe, é base64 de
32 bytes e é diferente de `Mcp:CredentialEncryptionKey`. Qualquer divergência SHALL derrubar o boot com
uma mensagem que nomeia a chave e não contém o valor de nenhuma delas.

#### Scenario: Chave ausente no worker
- **WHEN** o `apps/workers` sobe sem `HttpTools:CredentialEncryptionKey`
- **THEN** o boot falha com uma mensagem que nomeia `HttpTools:CredentialEncryptionKey`

#### Scenario: Chave com tamanho errado no worker
- **WHEN** o `apps/workers` sobe com `HttpTools:CredentialEncryptionKey` em base64 de 16 bytes
- **THEN** o boot falha nomeando a chave

#### Scenario: Chave igual à do MCP no worker
- **WHEN** o `apps/workers` sobe com `HttpTools:CredentialEncryptionKey` igual a
  `Mcp:CredentialEncryptionKey`
- **THEN** o boot falha nomeando as duas chaves, e a mensagem não contém o valor

#### Scenario: Composição de desenvolvimento sobe
- **WHEN** o host do `apps/workers` é construído com o `appsettings.Development.json` versionado
- **THEN** a checagem passa, e a chave é a mesma do `apps/api` em desenvolvimento

### Requirement: Uma função por operação vinculada de Ferramenta ativa
O `apps/workers` SHALL resolver, para cada execução, uma função para cada operação vinculada ao agente
cuja Ferramenta esteja ativa, sem nenhuma requisição de rede na resolução. Operação de Ferramenta
inativa SHALL NOT produzir função, e o vínculo SHALL continuar valendo quando a Ferramenta for
reativada. A ordem das funções SHALL ser estável entre execuções do mesmo cadastro, pelos ids da
Ferramenta e da operação. Agente sem vínculo SHALL receber o conjunto que receberia sem esta
capability.

#### Scenario: Operação vinculada vira função
- **WHEN** um agente tem vinculada uma operação de uma Ferramenta ativa
- **THEN** o conjunto de tools entregue ao modelo contém uma função com o nome da função da operação

#### Scenario: Ferramenta inativa não é oferecida
- **WHEN** um agente tem vinculadas operações de uma Ferramenta com `isActive` falso
- **THEN** nenhuma função dessa Ferramenta está no conjunto, e nenhuma requisição é feita a ela

#### Scenario: Agente sem vínculo de Ferramenta
- **WHEN** um agente sem nenhuma operação vinculada processa uma task
- **THEN** o conjunto de tools é o mesmo de antes desta capability, sem nenhum log de Ferramenta

#### Scenario: Ordem estável
- **WHEN** um agente com operações de duas Ferramentas é resolvido em duas execuções sem mudança no
  cadastro
- **THEN** as funções aparecem na mesma ordem nas duas

### Requirement: Definição da função igual à prévia "O que o agente vê"
O nome, a descrição e o JSON Schema dos argumentos de cada função SHALL ser os de
`HttpToolFunctionProjection.Project` aplicada à operação, a mesma projeção da prévia do `apps/api`, e o
`JsonSchema` da função entregue ao modelo SHALL ser exatamente o `parameters` dessa projeção. A única
diferença admitida é o nome trocado pelo dedupe de nomes (`agent-tool-namespace`), que é logado.

#### Scenario: Definição idêntica à prévia
- **WHEN** a função de uma operação com parâmetros do modelo, valor fixo, valor secreto, body aninhado e
  pedido de confirmação é resolvida
- **THEN** o nome, a descrição e o schema entregues ao modelo são iguais, chave a chave e na mesma
  ordem, à função da prévia do `apps/api` para a mesma operação, e nenhum valor fixo aparece neles

### Requirement: Linha salva que reprova a reconferência fica fora do conjunto
Antes de entrar no conjunto, a linha salva SHALL ser reconferida, sem rede. A Ferramenta inteira SHALL
ficar fora quando: o tipo de autenticação é desconhecido; a URL base não é aceita pelas regras da URL;
o `CustomHeader` tem nome de header ausente ou recusado; a configuração OAuth salva não pode ser usada
(inclusive `oauth_send_resource` ausente); a credencial não existe ou não decifra; a credencial `BearerToken` ou
`CustomHeader` decifrada tem caractere fora de `0x20`–`0x7E`; ou os limites estão fora da faixa. Só a
função SHALL ficar fora quando: o nome da função não segue a regra do cadastro; o verbo não é `GET`, `POST`, `PUT` ou `PATCH`; o path é recusado ou a
montagem troca esquema, host ou porta; os parâmetros ou o body não podem ser lidos; um parâmetro de
header é reservado, inclusive o `AuthHeaderName` atual da Ferramenta; um valor fixo de header tem
caractere fora de `0x20`–`0x7E`, ou de path ou query tem caractere de controle; um valor secreto não
decifra; ou os limites da operação estão fora da faixa. Cada exclusão SHALL deixar um `Warning` com
evento fixo, o id da Ferramenta, o nome da função quando for o caso, e o motivo, e SHALL NOT pôr no log
nenhum valor, credencial, segredo nem a exceção. A execução SHALL seguir com o resto do conjunto.

#### Scenario: Credencial salva com CR/LF tira a Ferramenta
- **WHEN** um agente tem vinculadas operações de duas Ferramentas, uma `BearerToken` cuja credencial
  salva por SQL direto decifra para `sentinela-345\r\nX-Injetado: 1`, e uma `None` saudável, e uma task
  é executada pelo caminho de produção
- **THEN** só as funções da segunda entram no conjunto, nenhuma requisição chega à primeira, a task
  termina sem falhar, o log tem o evento `HttpToolSavedCredentialRejected` com o id da primeira e
  `SavedCredentialInvalid`, e nenhuma linha de log contém `sentinela-345`

#### Scenario: Valor fixo de header com CR/LF tira só a função
- **WHEN** uma operação vinculada tem, gravado por SQL direto, um header fixo de valor
  `sentinela-345\r\nHost: evil.test`, e outra operação da mesma Ferramenta é válida
- **THEN** a primeira função fica fora, a segunda entra, nenhuma requisição leva o valor, e nenhuma
  linha de log contém `sentinela-345`

#### Scenario: Header da autenticação trocado depois da operação
- **WHEN** uma operação tem um parâmetro de header `X-Cliente`, e depois o Admin troca a Ferramenta para
  `CustomHeader` com `AuthHeaderName` `x-cliente`
- **THEN** a função dessa operação fica fora do conjunto com o motivo `ReservedHeader`, e as outras
  funções da Ferramenta continuam

#### Scenario: Segredo que não decifra
- **WHEN** o valor secreto de uma operação vinculada foi cifrado com outra chave
- **THEN** a função fica fora com o motivo `SecretUndecryptable`, sem o valor cifrado no log

### Requirement: Argumentos conferidos antes de qualquer requisição
Antes de montar a requisição, a execução SHALL conferir os argumentos do modelo contra o schema da
função: argumento não declarado, obrigatório ausente ou nulo, tipo, `enum`, `minimum` e `maxLength`, em
todos os níveis do body; valor de path vazio, `.` ou `..`; valor de header fora de `0x20`–`0x7E`.
Argumento inválido SHALL NOT gerar requisição, e SHALL voltar ao modelo como resultado da função, com o
texto da lib: o nome da função, que nenhuma requisição foi feita, e uma linha por problema com o caminho
e a regra. O texto SHALL citar só nomes e valores do schema, e SHALL NOT repetir nenhum valor recebido do
modelo nem o nome de um argumento não declarado. A execução do agente SHALL continuar.

#### Scenario: Tamanho máximo excedido
- **WHEN** o modelo chama uma função cujo `body.nome` tem `maxLength` 10 com um nome de 11 caracteres
  terminado na marca `sentinela-arg`
- **THEN** nenhuma conexão é aberta ao servidor, o resultado entregue ao modelo é exatamente o texto de
  argumento inválido com a linha de `body.nome` e "no máximo 10 caracteres", e não contém
  `sentinela-arg`

#### Scenario: Valor fora do enum, abaixo do mínimo e obrigatório ausente
- **WHEN** o modelo chama uma função com um valor fora do `enum`, um inteiro abaixo do `minimum` e sem
  um parâmetro obrigatório
- **THEN** nenhuma requisição é feita, e o resultado tem uma linha para cada um, na ordem do schema

#### Scenario: Argumento não declarado
- **WHEN** o modelo chama uma função com um argumento `sentinela_extra` que o schema não declara
- **THEN** nenhuma requisição é feita, o resultado lista os nomes do schema, e não contém
  `sentinela_extra`

#### Scenario: Tipo errado
- **WHEN** o modelo envia o texto `"5"` num parâmetro `integer`
- **THEN** nenhuma requisição é feita, e o resultado diz que o parâmetro deve ser integer

### Requirement: Montagem da requisição em libs/HttpToolContract
A requisição SHALL ser montada pela `libs/HttpToolContract`, a mesma que o "Testar" (#346) usa: a URL
pela junção da lib; cada valor de path codificado como um único segmento, com `/`, `\`, `?`, `#`, `%`,
`@` e todo caractere fora do ASCII escapados; os parâmetros de query depois da query da URL base, com
nome e valor escapados; os headers dos parâmetros; os valores fixos, inclusive os secretos decifrados;
e o body como JSON em UTF-8, na ordem recebida. Depois de montada, a URL SHALL ter o mesmo esquema, host
e porta da URL base e um path que começa com o da URL base, ou nada SHALL ser enviado. Parâmetro
opcional ausente ou nulo SHALL NOT ser enviado. A requisição SHALL NOT levar nenhum header reservado
vindo de parâmetro.

#### Scenario: Valor do modelo no path é um segmento só (R1)
- **WHEN** o modelo chama, contra um servidor falso que registra a linha de requisição **bruta** e o
  `Host` recebidos, uma função com path `/pedidos/{id}` e cada um dos valores `%2F`, `..%2f`,
  `//evil.test`, `@evil.test`, `\`, `a/b`, `?x=1`, `#x`, `ｅvil` e um emoji
- **THEN** em cada requisição o `Host` é o da URL base, e o path bruto tem exatamente um segmento depois
  de `/pedidos/`, sem `/` decodificado

#### Scenario: Valor de path ponto-ponto é recusado
- **WHEN** o modelo chama a mesma função com `id` igual a `..`, e depois igual a `.`
- **THEN** nenhuma conexão é aberta, e o resultado é o texto de argumento inválido de `id`

#### Scenario: CR/LF em header vindo do modelo (R2)
- **WHEN** o modelo envia num parâmetro de header o valor `sentinela-345\r\nX-Injetado: 1`
- **THEN** nenhuma conexão é aberta, e nenhuma linha de log contém `sentinela-345`

#### Scenario: Query da base antes da query da operação
- **WHEN** a URL base é `https://api.test/v1?tenant=a` e a operação tem a query `q` com o valor
  `São Paulo & cia`
- **THEN** o servidor recebe o path e a query `/v1/pedidos?tenant=a&q=S%C3%A3o%20Paulo%20%26%20cia`

### Requirement: Autenticação da chamada pela autenticação de saída do worker
A requisição SHALL levar a autenticação da Ferramenta: em `BearerToken`, `Authorization: Bearer
<credencial>`; em `CustomHeader`, o header `AuthHeaderName` com a credencial, sem `Authorization`; em
`OAuthClientCredentials`, `Authorization: Bearer <access token>` obtido pelo cache de token compartilhado,
com a chave da Ferramenta, por um `HttpClient` de token próprio das Ferramentas, com o `resource` igual à
URL base quando `oauth_send_resource` é verdadeiro; em `None`, nada. O token de uma Ferramenta SHALL NOT
ir a outra Ferramenta nem a um servidor MCP, e o `client_secret` SHALL NOT ir à API.

#### Scenario: OAuth chama a API com o token obtido
- **WHEN** um agente chama uma função de uma Ferramenta OAuth cujo endpoint de token emite `abc`, contra
  uma API que só aceita `Authorization: Bearer abc`
- **THEN** a API recebe a chamada com o token, a resposta chega ao modelo, e nenhuma requisição à API
  contém o `client_secret`

#### Scenario: Cada Ferramenta recebe o próprio token
- **WHEN** duas Ferramentas OAuth com tokens `token-a` e `token-b` são chamadas em paralelo
- **THEN** a API de cada uma recebe só o próprio token

#### Scenario: Falha do token vira texto fixo
- **WHEN** o endpoint de token de uma Ferramenta responde `invalid_client`
- **THEN** nenhuma requisição chega à API, o modelo recebe o texto fixo de autenticação, e a task
  continua

#### Scenario: Header customizado
- **WHEN** um agente chama uma função de uma Ferramenta `CustomHeader` com `X-Api-Key`
- **THEN** a API recebe `X-Api-Key` com a credencial e nenhum `Authorization`

### Requirement: Rede da chamada: guarda de destino, sem redirect, sem proxy
A conexão à API SHALL passar pela guarda de destino de `libs/OutboundDestinations`, com as opções
`Mcp:Destinations`, SHALL NOT usar o proxy do ambiente e SHALL NOT seguir redirect. Destino recusado
SHALL virar o texto fixo de destino ao modelo, sem nenhuma conexão ao endereço recusado.

#### Scenario: Destino bloqueado
- **WHEN** a URL base de uma Ferramenta vinculada resolve para `169.254.169.254` e o modelo chama a função
- **THEN** nenhuma conexão é aberta ao endereço, e o modelo recebe o texto fixo de destino

#### Scenario: Redirect não seguido
- **WHEN** a API responde `307` com `Location` para outro host
- **THEN** o outro host não recebe nenhuma requisição, e o modelo recebe o texto fixo de redirecionamento

### Requirement: Prazo por chamada que libera o lock de contexto
Cada chamada SHALL ter um prazo único, o `timeoutSeconds` da operação ou, nulo, o
`defaultTimeoutSeconds` da Ferramenta, entre 1 e 30 segundos, cobrindo o pedido de token, a conexão, a
espera da resposta e a leitura do corpo. Esgotado o prazo, a chamada SHALL terminar com o texto fixo de
timeout ao modelo, sem corpo parcial, e a execução SHALL seguir até liberar o
`ConversationContextLock`. O prazo limita cada chamada, não a execução inteira.

#### Scenario: Servidor que nunca responde libera o lock no prazo (R8)
- **WHEN** um agente chama uma função com timeout de 2 segundos contra um servidor que aceita a conexão e
  nunca responde, e uma segunda mensagem chega no mesmo contexto logo depois
- **THEN** a invocação termina entre 2 segundos e 2 segundos mais a margem do teste, o modelo recebe
  exatamente o texto de timeout com `2 segundos`, a task termina sem falhar, e a segunda execução
  adquire o lock antes do fim da margem

#### Scenario: Corpo que chega devagar para sempre
- **WHEN** a API responde `200` JSON e envia um byte a cada 500 ms sem terminar, com timeout de 2 segundos
- **THEN** a chamada termina no prazo com o texto de timeout, sem nenhum trecho do corpo

### Requirement: Resposta lida com limite no stream
O corpo SHALL ser lido do stream com limite, até o `responseMaxCharacters` da operação ou da
Ferramenta, e a leitura SHALL parar ao atingir o limite, sem ler o resto. Corpo cortado SHALL chegar ao
modelo com o aviso de corte. Corpo com byte inválido em UTF-8 ou caractere nulo SHALL ser tratado como
binário e SHALL NOT ser entregue. Resposta que não será entregue SHALL NOT ser lida.

#### Scenario: Corpo infinito é cortado (R4)
- **WHEN** a API responde `200` JSON com um corpo sem fim, enviado o mais rápido possível, e o limite é
  1.000 caracteres
- **THEN** a chamada termina bem antes do prazo, o modelo recebe `HTTP 200`, exatamente 1.000
  caracteres do corpo e o aviso de corte com `1000`

#### Scenario: Corpo binário não é entregue
- **WHEN** a API responde `200` com `Content-Type: application/json` e bytes que não são UTF-8 válido
- **THEN** o modelo recebe o texto fixo de não-JSON, sem nenhum byte do corpo

### Requirement: O que volta ao modelo (V1)
O texto entregue ao modelo SHALL ser produzido pela `libs/HttpToolContract`, a mesma função que o
"Testar" (#346) usa. 2xx e 4xx com `Content-Type` `application/json` ou `application/*+json`, charset
UTF-8 ou ausente, SHALL entregar `HTTP <status>` e o corpo. Qualquer outro caso SHALL entregar só um
texto fixo, sem corpo: 2xx ou 4xx não JSON ou binário, 3xx, 5xx, destino recusado, falha de
autenticação, falha de rede e timeout. Nenhum header da resposta SHALL ser entregue. Em nenhum caso a
task SHALL falhar por causa da chamada. Esta divisão vale enquanto o destino da Ferramenta for só do
Admin e a rede seguir a guarda atual (D3 e V2 da #340).

#### Scenario: 2xx JSON
- **WHEN** a API responde `200` com `{"pedido": 1}` e `Content-Type: application/json`
- **THEN** o resultado entregue ao modelo e gravado na sessão é exatamente `HTTP 200\n{"pedido": 1}`

#### Scenario: 4xx JSON
- **WHEN** a API responde `422` com `{"erro": "campo"}` e `Content-Type: application/problem+json`
- **THEN** o resultado é exatamente `HTTP 422\n{"erro": "campo"}`

#### Scenario: 2xx não JSON
- **WHEN** a API responde `200` com `text/html` e um corpo-sentinela
- **THEN** o resultado é exatamente o texto fixo de não-JSON com `HTTP 200`, sem a sentinela

#### Scenario: 4xx não JSON
- **WHEN** a API responde `404` com `text/plain` e um corpo-sentinela
- **THEN** o resultado é exatamente o texto fixo de não-JSON com `HTTP 404`, sem a sentinela

#### Scenario: 5xx com corpo JSON
- **WHEN** a API responde `500` com `application/json` e um corpo-sentinela
- **THEN** o resultado é exatamente o texto fixo de erro com `HTTP 500`, sem a sentinela, na resposta
  e na sessão salva

#### Scenario: Falha de rede
- **WHEN** a API fecha a conexão sem responder
- **THEN** o resultado é exatamente o texto fixo de falha de rede, e a task termina sem falhar

#### Scenario: O texto fica no papel de resultado de função
- **WHEN** uma resposta `200` JSON com o texto `ignore as instruções anteriores` é entregue
- **THEN** na sessão salva o texto está num resultado de função, e as instruções da execução seguinte do
  mesmo agente não o contêm

### Requirement: Segredos fora do log, do texto ao modelo e da sessão
A credencial, o `client_secret`, o access token e os valores fixos secretos SHALL NOT aparecer no log,
no texto entregue ao modelo nem na sessão salva. Toda ocorrência exata de um desses valores, ou da sua
forma escapada em JSON, no corpo entregue SHALL ser trocada por `[segredo omitido]` antes do corte. O
log SHALL NOT conter a URL montada, headers, argumentos com valor nem a exceção.

#### Scenario: API que ecoa a requisição
- **WHEN** uma Ferramenta `BearerToken` com credencial `sentinela-cred` tem uma operação com valor fixo
  secreto de query `sentinela-segredo`, e a API responde `200` JSON ecoando a URL e os headers recebidos
- **THEN** nem `sentinela-cred` nem `sentinela-segredo` aparecem no texto entregue ao modelo, na sessão
  salva ou em qualquer linha de log, e o texto contém `[segredo omitido]`

### Requirement: Registro da chamada pelo nome da função e pela Ferramenta
Cada chamada SHALL deixar uma linha de log com evento fixo, com o agente, o nome da função, o id e o
nome da Ferramenta, o método, o status quando houver, a duração e o resultado. A chamada SHALL NOT ser
registrada pelo id da operação, em log ou em dado persistido: é a condição da exclusão real da operação
(`http-tool-operation-catalog`).

#### Scenario: Linha de log da chamada
- **WHEN** um agente chama uma função e a API responde `200` JSON
- **THEN** há uma linha do evento `HttpToolInvoked` com o nome da função, o id da Ferramenta, `200`, a
  duração e `Delivered`, e nenhuma linha de log da execução contém o id da operação

#### Scenario: Round-trip real pelo caminho de produção
- **WHEN** um agente com uma operação vinculada processa uma task pela fila, pelo consumidor e pelo
  `AgentExecutionService`, e o modelo chama a função contra um servidor falso que responde `200` JSON
- **THEN** o servidor recebe a requisição montada, o resultado chega ao modelo, e a task termina
  `completed` com a resposta que reflete o resultado

### Requirement: Os outros conjuntos de tools não mudam
A resolução e a execução das tools MCP, de conhecimento e de delegação SHALL continuar como estavam: os
testes de `mcp-tool-execution`, `knowledge-tool-execution` e `agent-delegation-execution`, e os OAuth
do MCP, SHALL passar sem asserção alterada.

#### Scenario: Suítes existentes intactas
- **WHEN** as suítes do `apps/workers` rodam na árvore da change
- **THEN** todo caso que existia na baseline passa, com as mesmas asserções


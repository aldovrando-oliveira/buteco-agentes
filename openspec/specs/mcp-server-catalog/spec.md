# mcp-server-catalog Specification

## Purpose

TBD - defined by change backend-mcp-catalogo-vinculo. Update Purpose after archive.
## Requirements
### Requirement: Cadastro de servidor MCP
O sistema SHALL permitir, via `apps/api`, cadastrar um servidor MCP remoto
(HTTP) informando nome, descrição, URL, tipo de autenticação (`None`,
`BearerToken`, `CustomHeader` ou `OAuthClientCredentials`) e, quando o tipo de
autenticação não for `None`, uma credencial. Quando o tipo for `CustomHeader`, o cadastro SHALL
exigir também o nome do header em que a credencial é enviada
(`authHeaderName`). A credencial SHALL ser criptografada antes de ser
persistida e nunca SHALL ser incluída em nenhuma resposta da API. O nome do
header é configuração, não segredo: SHALL ser persistido em claro e devolvido
nas respostas.

Quando o tipo for `OAuthClientCredentials`, a credencial é o `client_secret`, e
o cadastro SHALL exigir também a URL do endpoint de token (`oauthTokenUrl`) e o
`client_id` (`oauthClientId`), e SHALL aceitar o escopo (`oauthScope`), o método
de autenticação do cliente (`oauthClientAuthMethod`, `ClientSecretBasic` quando
ausente), a audiência (`oauthAudience`) e o envio do `resource`
(`oauthSendResource`, `true` quando ausente). Esses seis campos são configuração,
não segredo: SHALL ser persistidos em claro e devolvidos nas respostas. Em qualquer outro tipo, eles
SHALL ser ignorados e ficar nulos.

#### Scenario: Criar servidor MCP sem autenticação
- **WHEN** um cliente envia `POST /mcp-servers` com nome, descrição, URL e
  `authType: "None"`, sem credencial
- **THEN** a API cria o registro e responde com o servidor criado, incluindo
  um identificador único gerado pelo sistema, sem nenhum campo de credencial
  na resposta e com `authHeaderName: null`

#### Scenario: Criar servidor MCP com autenticação por token
- **WHEN** um cliente envia `POST /mcp-servers` com nome, descrição, URL,
  `authType: "BearerToken"` e uma credencial não vazia
- **THEN** a API cria o registro, persiste a credencial de forma
  criptografada, e responde com o servidor criado sem incluir a credencial
  em nenhum campo da resposta, com `authHeaderName: null`

#### Scenario: Criar servidor MCP com token em header customizado
- **WHEN** um cliente envia `POST /mcp-servers` com nome, descrição, URL,
  `authType: "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e uma
  credencial não vazia
- **THEN** a API cria o registro, persiste a credencial de forma
  criptografada e o nome do header em claro, e responde com HTTP 201,
  `authType: "CustomHeader"` e `authHeaderName: "X-API-TOKEN"`, sem incluir a
  credencial em nenhum campo da resposta

#### Scenario: authHeaderName informado com tipo que não é CustomHeader é ignorado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "BearerToken"`, uma credencial não vazia e `authHeaderName: "X-API-TOKEN"`
- **THEN** a API cria o registro com `authHeaderName` nulo, e responde com
  `authHeaderName: null`

#### Scenario: Criar servidor MCP sem nome ou sem URL é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` sem nome ou sem URL
- **THEN** a API responde com erro de validação (HTTP 400) e não cria
  nenhum registro

#### Scenario: Criar servidor MCP com BearerToken sem credencial é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "BearerToken"` e sem credencial (ou credencial vazia)
- **THEN** a API responde com erro de validação (HTTP 400) e não cria
  nenhum registro

#### Scenario: Criar servidor MCP com CustomHeader sem credencial é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e sem credencial (ou
  credencial vazia)
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `credential` e não cria nenhum registro

#### Scenario: Criar servidor MCP com CustomHeader sem nome de header é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, uma credencial não vazia e sem `authHeaderName` (ou com
  ele vazio ou só com espaços)
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `authHeaderName` e não cria nenhum registro

#### Scenario: Criar servidor MCP com OAuth client credentials
- **WHEN** um cliente envia `POST /mcp-servers` com nome, descrição, URL,
  `authType: "OAuthClientCredentials"`, `oauthTokenUrl:
  "https://auth.example.com/oauth/token"`, `oauthClientId: "buteco"`,
  `oauthScope: "mcp:read"` e uma credencial não vazia
- **THEN** a API cria o registro com HTTP 201, persiste a credencial de forma
  criptografada e os seis campos em claro, e responde com os seis campos,
  `oauthClientAuthMethod: "ClientSecretBasic"`, `oauthAudience: null`,
  `oauthSendResource: true` e `authHeaderName: null`, sem incluir a credencial em
  nenhum campo da resposta

#### Scenario: Criar servidor MCP com OAuth sem scope
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl`, `oauthClientId`, uma credencial e
  sem `oauthScope`
- **THEN** a API cria o registro com HTTP 201 e responde com `oauthScope: null`

#### Scenario: Criar servidor MCP com OAuth sem credencial é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl`, `oauthClientId` e sem credencial
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `credential` e não cria nenhum registro

#### Scenario: Campos OAuth com outro tipo são ignorados
- **WHEN** um cliente envia `POST /mcp-servers` com `authType: "BearerToken"`,
  uma credencial e `oauthTokenUrl`, `oauthClientId` preenchidos
- **THEN** a API cria o registro e responde com os seis campos OAuth nulos

### Requirement: Listagem de servidores MCP
O sistema SHALL permitir, via `apps/api`, listar todos os servidores MCP
cadastrados, incluindo servidores inativos, sem incluir a credencial de
nenhum deles na resposta.

#### Scenario: Lista retorna todos os servidores cadastrados
- **WHEN** um cliente envia `GET /mcp-servers` e existem servidores MCP
  cadastrados
- **THEN** a API responde com a lista de todos os servidores, incluindo id,
  nome, descrição, URL, `authType`, `authHeaderName`, os seis campos OAuth
  (`oauthTokenUrl`, `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`,
  `oauthAudience`, `oauthSendResource`) e `isActive` de cada um,
  sem nenhum campo de credencial

#### Scenario: Lista inclui servidores inativos
- **WHEN** um cliente envia `GET /mcp-servers` e existe pelo menos um
  servidor desativado (`isActive = false`)
- **THEN** a API inclui esse servidor na resposta normalmente, com
  `isActive` refletindo `false`

### Requirement: Consulta de servidor MCP por id
O sistema SHALL permitir, via `apps/api`, consultar um servidor MCP
específico pelo seu identificador, incluindo servidores inativos, sem
incluir a credencial na resposta.

#### Scenario: Consulta de servidor existente retorna dados completos
- **WHEN** um cliente envia `GET /mcp-servers/{id}` para um id existente
- **THEN** a API responde com HTTP 200 e os dados completos do servidor
  (nome, descrição, URL, `authType`, `authHeaderName`, os seis campos OAuth,
  `isActive`), sem
  nenhum campo de credencial

#### Scenario: Consulta de servidor com header customizado devolve o nome do header
- **WHEN** um cliente envia `GET /mcp-servers/{id}` para um servidor
  cadastrado com `authType: "CustomHeader"` e `authHeaderName: "X-API-TOKEN"`
- **THEN** a API responde com `authHeaderName: "X-API-TOKEN"`, e o texto
  bruto da resposta não contém o valor da credencial

#### Scenario: Consulta de servidor inexistente retorna 404
- **WHEN** um cliente envia `GET /mcp-servers/{id}` para um id que não
  existe
- **THEN** a API responde com HTTP 404

#### Scenario: Consulta de servidor inativo retorna normalmente
- **WHEN** um cliente envia `GET /mcp-servers/{id}` para um id de servidor
  desativado
- **THEN** a API responde com HTTP 200 e `isActive: false`, sem tratar isso
  como não encontrado

#### Scenario: Consulta de servidor OAuth devolve a configuração sem o secret
- **WHEN** um cliente envia `GET /mcp-servers/{id}` para um servidor cadastrado
  com `authType: "OAuthClientCredentials"`
- **THEN** a API responde com os seis campos OAuth como foram gravados, e o texto
  bruto da resposta não contém o valor da credencial

### Requirement: Atualização de servidor MCP
O sistema SHALL permitir, via `apps/api`, atualizar nome, descrição, URL,
tipo de autenticação, nome do header, configuração OAuth e credencial de um
servidor MCP já cadastrado, com a mesma validação usada no cadastro. A credencial
persistida está vinculada ao tipo de autenticação para o qual foi informada:

- quando a atualização não incluir uma nova credencial e o tipo de
  autenticação **não mudar**, a credencial anteriormente persistida SHALL ser
  mantida, salvo nos casos dos dois itens seguintes;
- quando o tipo de autenticação não mudar, exigir credencial (`BearerToken` ou
  `CustomHeader`), a atualização não incluir uma nova credencial, e a URL informada
  for diferente da URL persistida, a credencial anteriormente persistida SHALL NOT
  ser reaproveitada, e a atualização SHALL ser recusada com HTTP 400 no campo
  `credential`, sem alterar o registro persistido, **salvo quando quem chama é um
  Admin pelo papel gravado**: o usuário do `sub` do token, ativo, com papel
  gravado Admin no momento da requisição (o critério das rotas de Admin da
  capability `route-roles`, e não o claim `role` do token). Nesse caso, a credencial
  anteriormente persistida SHALL ser mantida, a atualização SHALL ser aplicada, e
  o `apps/api` SHALL registrar em log, com nível `Information`, o id do servidor, o
  id do usuário e a origem (esquema, host e porta) da URL anterior e da nova, e
  SHALL NOT registrar o caminho, a query nem a credencial. Um token cujo `sub` não
  é usuário ativo SHALL seguir a regra de quem não é Admin. As duas URLs SHALL ser
  comparadas como texto, em comparação ordinal, depois de remover das pontas os
  caracteres U+0009 a U+000D, U+0020, U+00A0, U+1680, U+2000 a U+200A, U+2028,
  U+2029, U+202F, U+205F e U+3000, sem nenhuma outra normalização: caixa, porta,
  barra final, caminho e query contam. A mensagem de erro SHALL dizer que a Url do
  servidor MCP mudou. Quando o tipo também mudar, vale o item da troca de tipo, com
  a mensagem dele, para qualquer papel. A Url informada SHALL ser gravada sem esses mesmos caracteres das
  pontas, e é o valor gravado que a conexão usa;
- quando o tipo continuar `OAuthClientCredentials` e a `oauthTokenUrl` ou o
  `oauthClientId` informados forem diferentes dos persistidos, pela mesma comparação
  de texto do item anterior, ou quando a URL do servidor MCP for diferente da
  persistida, pela mesma comparação, a credencial anteriormente persistida SHALL NOT
  ser reaproveitada, e a atualização SHALL ser recusada com HTTP 400 no campo
  `credential`, com a mensagem "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente.", sem alterar o registro persistido, **salvo
  quando quem chama é um Admin pelo papel gravado**, pelo mesmo critério do item
  anterior. Nesse caso, a credencial SHALL ser mantida para os três campos, a
  atualização SHALL ser aplicada, e o `apps/api` SHALL registrar em log, com nível
  `Information`, o id do servidor, o id do usuário, quais dos três campos mudaram e,
  para cada um que mudou, a origem anterior e a nova (da URL do servidor MCP e da
  `oauthTokenUrl`) ou o `oauthClientId` anterior e o novo, e SHALL NOT registrar o
  caminho nem a query de nenhuma das duas URLs, nem a credencial. A
  `oauthTokenUrl` SHALL ser gravada sem os mesmos caracteres das pontas. Mudar só
  `oauthScope`, `oauthClientAuthMethod`, `oauthAudience` ou `oauthSendResource` SHALL
  manter a credencial;
- quando a atualização mudar o tipo de autenticação entre dois tipos que
  exigem credencial (`BearerToken`, `CustomHeader` e `OAuthClientCredentials`,
  em qualquer sentido), a
  credencial anteriormente persistida SHALL NOT ser reaproveitada, e a
  atualização SHALL exigir uma credencial nova;
- quando a atualização transicionar o tipo de autenticação para `None`, a
  credencial anteriormente persistida SHALL ser removida, não permanecendo
  armazenada de forma cifrada sem uso.

O nome do header SHALL ser persistido só quando o tipo resultante for
`CustomHeader`. Em qualquer outro tipo resultante, ele SHALL ficar nulo. Como
é configuração devolvida na resposta, o nome do header não segue a regra
"deixe em branco para manter": em `CustomHeader` ele é obrigatório em toda
atualização. Pelo mesmo motivo, os campos OAuth SHALL ser persistidos só quando
o tipo resultante for `OAuthClientCredentials`, ficam nulos em qualquer outro
tipo resultante, e `oauthTokenUrl` e `oauthClientId` são obrigatórios em toda
atualização desse tipo.

Quando a atualização for rejeitada por falta de credencial, o registro
persistido SHALL continuar exatamente como estava.

#### Scenario: Atualizar servidor MCP com sucesso
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com nome, descrição,
  URL e `authType` válidos para um id existente
- **THEN** a API atualiza o registro e responde com HTTP 200 e o servidor
  atualizado, sem incluir credencial na resposta

#### Scenario: Atualizar servidor MCP trocando a credencial
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com uma nova credencial
  para um servidor com `authType: "BearerToken"`
- **THEN** a API substitui a credencial criptografada persistida pela nova,
  e uma chamada subsequente ao teste de conexão desse servidor usa a nova
  credencial

#### Scenario: Atualizar servidor com header customizado sem credencial mantém o segredo
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "CustomHeader"`, `authHeaderName: "X-Outro-Token"` e sem credencial, para um
  servidor que já era `CustomHeader` com credencial persistida
- **THEN** a API responde com HTTP 200 e `authHeaderName: "X-Outro-Token"`,
  e uma chamada subsequente ao teste de conexão desse servidor envia a
  credencial anteriormente persistida no header `X-Outro-Token`

#### Scenario: Trocar de BearerToken para CustomHeader sem credencial nova é rejeitado
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e sem credencial, para um
  servidor com `authType: "BearerToken"` e credencial persistida
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `credential` e o registro persistido continua `BearerToken` com a
  credencial anterior

#### Scenario: Trocar de CustomHeader para BearerToken sem credencial nova é rejeitado
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "BearerToken"` e sem credencial, para um servidor com `authType:
  "CustomHeader"` e credencial persistida
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `credential` e o registro persistido continua `CustomHeader`, com o mesmo
  `authHeaderName` e a credencial anterior

#### Scenario: Trocar de BearerToken para CustomHeader com credencial nova
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e uma credencial nova,
  para um servidor com `authType: "BearerToken"`
- **THEN** a API responde com HTTP 200, `authType: "CustomHeader"` e
  `authHeaderName: "X-API-TOKEN"`, e a credencial persistida passa a ser a
  nova

#### Scenario: Trocar de CustomHeader para BearerToken com credencial nova limpa o nome do header
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "BearerToken"` e uma credencial nova, para um servidor com `authType:
  "CustomHeader"`
- **THEN** a API responde com HTTP 200, `authType: "BearerToken"` e
  `authHeaderName: null`

#### Scenario: Atualizar servidor MCP sem nome ou sem URL é rejeitado
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` sem nome ou sem URL
- **THEN** a API responde com erro de validação (HTTP 400) e não altera o
  registro existente

#### Scenario: Atualizar servidor MCP inexistente retorna 404
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um id que não
  existe
- **THEN** a API responde com HTTP 404 e não cria nenhum registro

#### Scenario: Atualizar servidor MCP transicionando para sem autenticação limpa a credencial
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType: "None"`
  para um servidor que tinha `authType: "BearerToken"` e uma credencial
  persistida
- **THEN** a API atualiza o registro e a credencial anteriormente
  persistida deixa de existir, não permanecendo armazenada de forma
  cifrada sem uso

#### Scenario: Transicionar de CustomHeader para sem autenticação limpa credencial e nome do header
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType: "None"`
  para um servidor que tinha `authType: "CustomHeader"`, nome de header e
  credencial persistidos
- **THEN** a API atualiza o registro, a credencial anteriormente persistida
  deixa de existir, e `authHeaderName` passa a ser nulo

#### Scenario: Trocar a URL sem credencial nova é rejeitado
- **WHEN** um Operador envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken` com URL `https://mcp.exemplo.com/mcp` e credencial persistida,
  com o mesmo `authType`, a URL `https://outro.exemplo.com/mcp` e sem credencial
- **THEN** a API responde com erro de validação (HTTP 400) no campo `credential`,
  com a mensagem "A Url do servidor MCP mudou. Informe a credencial de novo: a
  credencial salva não é reaproveitada com outra Url.", e o registro persistido
  continua com a URL e a credencial anteriores

#### Scenario: Trocar só o caminho sem credencial nova é rejeitado
- **WHEN** um Operador envia `PUT /mcp-servers/{id}` para um servidor
  `CustomHeader` com URL `https://mcp.exemplo.com/mcp`, com a URL
  `https://mcp.exemplo.com/v2/mcp` e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential`, e o registro persistido
  continua com a URL e a credencial anteriores

#### Scenario: Porta padrão explícita e caixa do host contam como mudança
- **WHEN** um Operador envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken` com URL `https://mcp.exemplo.com/mcp`, com a URL
  `https://MCP.Exemplo.com:443/mcp` e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential`

#### Scenario: URL igual com espaço nas pontas mantém a credencial
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken` com URL `https://mcp.exemplo.com/mcp`, com a URL
  ` https://mcp.exemplo.com/mcp ` e sem credencial
- **THEN** a API responde com HTTP 200, e uma chamada subsequente ao teste de
  conexão desse servidor usa a credencial anteriormente persistida

#### Scenario: Trocar a URL com credencial nova salva normalmente
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken`, com outra URL e uma credencial nova
- **THEN** a API responde com HTTP 200, e a credencial persistida passa a ser a
  nova

#### Scenario: Trocar o tipo e a URL juntos sem credencial
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken` com credencial persistida, com `authType: "CustomHeader"`,
  `authHeaderName: "X-API-TOKEN"`, outra URL e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential` com a mensagem da troca de
  tipo, "A credencial é obrigatória para o tipo de autenticação informado.", e o
  registro persistido continua `BearerToken` com a URL e a credencial anteriores

#### Scenario: Servidor sem autenticação troca de URL sem credencial
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor `None`, com
  outra URL e `authType: "None"`
- **THEN** a API responde com HTTP 200

#### Scenario: Url com espaço Unicode nas pontas mantém a credencial e é gravada aparada
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor `BearerToken` com
  URL `https://mcp.exemplo.com/mcp` e credencial persistida, com a mesma URL seguida de
  um U+00A0 e sem credencial
- **THEN** a API responde com HTTP 200, a credencial persistida é mantida, e a URL
  persistida é `https://mcp.exemplo.com/mcp`, sem o U+00A0

#### Scenario: U+FEFF no início da Url é recusado pelo formato
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com uma URL que começa com U+FEFF
- **THEN** a API responde com erro de validação (HTTP 400) no campo `url`, e o registro
  persistido não muda

#### Scenario: Admin troca a URL mantendo a credencial
- **WHEN** um Admin, pelo papel gravado, envia `PUT /mcp-servers/{id}` para um
  servidor `BearerToken` com URL `https://mcp.exemplo.com/mcp` e credencial
  persistida, com o mesmo `authType`, a URL `https://outro.exemplo.com/mcp` e sem
  credencial
- **THEN** a API responde com HTTP 200, a URL persistida passa a ser
  `https://outro.exemplo.com/mcp`, e uma chamada subsequente ao teste de conexão
  desse servidor usa a credencial anteriormente persistida nessa URL

#### Scenario: Admin troca a URL com header customizado mantendo o token
- **WHEN** um Admin, pelo papel gravado, envia `PUT /mcp-servers/{id}` para um
  servidor `CustomHeader` com outra URL, o mesmo `authHeaderName` e sem credencial
- **THEN** a API responde com HTTP 200, e o token anteriormente persistido é
  mantido

#### Scenario: A troca mantida deixa registro no log
- **WHEN** um Admin, pelo papel gravado, troca a URL de um servidor `BearerToken`
  de `https://mcp.exemplo.com/mcp` para `https://outro.exemplo.com/caminho-sentinela/mcp?k=sentinela`
  sem credencial
- **THEN** o log do `apps/api` tem uma linha `Information` com o id do servidor, o
  id do usuário, `https://mcp.exemplo.com` e `https://outro.exemplo.com`, e nenhuma
  linha contém `caminho-sentinela`, `k=sentinela` nem a credencial

#### Scenario: Admin rebaixado com o token ainda admin é recusado
- **WHEN** um usuário rebaixado de Admin a Operador, com o access token emitido
  antes do rebaixamento e ainda no prazo, envia `PUT /mcp-servers/{id}` com o mesmo
  `authType`, outra URL e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential`, com a mensagem de que a
  Url do servidor MCP mudou, e o registro persistido não muda

#### Scenario: Token sem usuário segue a regra de quem não é Admin
- **WHEN** um token do painel com `role` `admin` e um `sub` que não é usuário envia
  `PUT /mcp-servers/{id}` com o mesmo `authType`, outra URL e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential`, e o registro persistido
  não muda

#### Scenario: Admin trocando o tipo continua obrigado a informar a credencial
- **WHEN** um Admin, pelo papel gravado, envia `PUT /mcp-servers/{id}` para um
  servidor `BearerToken`, com `authType: "CustomHeader"`, `authHeaderName:
  "X-API-TOKEN"`, outra URL e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential` com a mensagem da troca de
  tipo, e o registro persistido continua `BearerToken` com a URL e a credencial
  anteriores

#### Scenario: Atualizar servidor OAuth trocando o scope sem secret mantém o segredo
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "OAuthClientCredentials"`, a mesma `oauthTokenUrl`, o mesmo `oauthClientId`,
  `oauthScope: "mcp:write"` e sem credencial, para um servidor OAuth com
  credencial persistida
- **THEN** a API responde com HTTP 200 e `oauthScope: "mcp:write"`, e um re-teste
  subsequente envia ao endpoint de token o secret anteriormente persistido

#### Scenario: Ligar a audience e desligar o resource sem secret mantém o segredo
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor OAuth, com a
  mesma `oauthTokenUrl` e o mesmo `oauthClientId`, `oauthAudience:
  "https://api.exemplo.com"`, `oauthSendResource: false` e sem credencial
- **THEN** a API responde com HTTP 200 com os dois campos novos, e um re-teste
  subsequente envia ao endpoint de token o secret anteriormente persistido, com
  `audience` e sem `resource`

#### Scenario: Trocar a URL de token sem secret novo é rejeitado
- **WHEN** um Operador envia `PUT /mcp-servers/{id}` com `authType:
  "OAuthClientCredentials"`, uma `oauthTokenUrl` diferente da persistida, o mesmo
  `oauthClientId` e sem credencial
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `credential`, e o registro persistido continua com a URL de token e a
  credencial anteriores

#### Scenario: Trocar o client id sem secret novo é rejeitado
- **WHEN** um Operador envia `PUT /mcp-servers/{id}` com `authType:
  "OAuthClientCredentials"`, a mesma `oauthTokenUrl`, um `oauthClientId`
  diferente do persistido e sem credencial
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `credential`, e o registro persistido continua com o `oauthClientId` e a
  credencial anteriores

#### Scenario: Trocar a URL do servidor MCP sem secret novo é rejeitado
- **WHEN** um Operador envia `PUT /mcp-servers/{id}` para um servidor OAuth com URL
  `https://mcp.exemplo.com/mcp`, com a mesma `oauthTokenUrl`, o mesmo
  `oauthClientId`, a URL `https://outro.exemplo.com/mcp` e sem credencial
- **THEN** a API responde com erro de validação (HTTP 400) no campo `credential`,
  e o registro persistido continua com a URL e a credencial anteriores

#### Scenario: Trocar só o caminho da URL do servidor MCP sem secret novo é rejeitado
- **WHEN** um Operador envia `PUT /mcp-servers/{id}` para um servidor OAuth com URL
  `https://mcp.exemplo.com/mcp`, com a URL `https://mcp.exemplo.com/v2/mcp`, a
  mesma configuração OAuth e sem credencial
- **THEN** a API responde com erro de validação (HTTP 400) no campo `credential`,
  com a mensagem "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente.", e o registro persistido
  continua com a URL e a credencial anteriores

#### Scenario: URL do servidor MCP igual com espaço nas pontas mantém o segredo
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor OAuth com URL
  `https://mcp.exemplo.com/mcp`, com a URL ` https://mcp.exemplo.com/mcp `, a mesma
  configuração OAuth e sem credencial
- **THEN** a API responde com HTTP 200, e um re-teste subsequente envia ao endpoint
  de token o secret anteriormente persistido

#### Scenario: Trocar a URL de token com secret novo
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "OAuthClientCredentials"`, uma `oauthTokenUrl` nova e uma credencial nova
- **THEN** a API responde com HTTP 200 e a `oauthTokenUrl` nova, e um re-teste
  subsequente envia a credencial nova ao endpoint de token novo

#### Scenario: Trocar de BearerToken para OAuth sem secret é rejeitado
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl`, `oauthClientId` e sem credencial,
  para um servidor `BearerToken` com credencial persistida
- **THEN** a API responde com erro de validação (HTTP 400) no campo
  `credential`, e o registro persistido continua `BearerToken` com a credencial
  anterior

#### Scenario: Trocar de OAuth para CustomHeader com credencial limpa os campos OAuth
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType:
  "CustomHeader"`, `authHeaderName: "X-API-TOKEN"` e uma credencial nova, para
  um servidor `OAuthClientCredentials`
- **THEN** a API responde com HTTP 200, `authType: "CustomHeader"` e os seis
  campos OAuth nulos

#### Scenario: Transicionar de OAuth para sem autenticação limpa credencial e configuração
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com `authType: "None"` para
  um servidor `OAuthClientCredentials`
- **THEN** a API atualiza o registro, a credencial deixa de existir, e os seis
  campos OAuth passam a ser nulos

#### Scenario: URL de token com espaço Unicode nas pontas é gravada aparada e mantém o secret
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor OAuth, com a
  mesma `oauthTokenUrl` seguida de um U+00A0, o mesmo `oauthClientId` e sem credencial
- **THEN** a API responde com HTTP 200, a credencial persistida é mantida, e a
  `oauthTokenUrl` persistida não tem o U+00A0

#### Scenario: Admin troca a URL de token mantendo o secret
- **WHEN** um Admin, pelo papel gravado, envia `PUT /mcp-servers/{id}` para um
  servidor OAuth com credencial persistida, com uma `oauthTokenUrl` diferente da
  persistida, o mesmo `oauthClientId`, a mesma URL e sem credencial
- **THEN** a API responde com HTTP 200 e a `oauthTokenUrl` nova, e um re-teste
  subsequente envia ao endpoint de token novo o secret anteriormente persistido

#### Scenario: Admin troca o client id e a URL do servidor MCP mantendo o secret
- **WHEN** um Admin, pelo papel gravado, envia `PUT /mcp-servers/{id}` para um
  servidor OAuth com credencial persistida, com um `oauthClientId` diferente, a URL
  `https://outro.exemplo.com/mcp`, a mesma `oauthTokenUrl` e sem credencial
- **THEN** a API responde com HTTP 200, e um re-teste subsequente pede o token com o
  `oauthClientId` novo e o secret anteriormente persistido, e conecta na URL nova

#### Scenario: A troca OAuth mantida deixa registro no log, campo a campo
- **WHEN** um Admin, pelo papel gravado, troca num servidor OAuth a `oauthTokenUrl`
  de `https://auth.exemplo.com/oauth/token` para
  `https://auth2.exemplo.com/caminho-sentinela/token?tenant=sentinela` e o
  `oauthClientId` de `cliente-a` para `cliente-b`, com a mesma URL e sem credencial
- **THEN** o log do `apps/api` tem uma linha `Information` com o id do servidor, o
  id do usuário, a URL de token e o client id entre os campos que mudaram,
  `https://auth.exemplo.com`, `https://auth2.exemplo.com`, `cliente-a` e
  `cliente-b`, e nenhuma linha contém `caminho-sentinela`, `tenant=sentinela` nem a
  credencial

#### Scenario: Troca mantida num servidor OAuth escreve uma linha só
- **WHEN** um Admin, pelo papel gravado, troca só a URL de um servidor OAuth, sem
  credencial
- **THEN** o log do `apps/api` tem exatamente uma linha da troca, a do evento
  `McpServerOAuthTargetChangedSecretKept`, e nenhuma linha
  `McpServerUrlChangedCredentialKept`

#### Scenario: Admin rebaixado trocando a URL de token de um servidor OAuth é recusado
- **WHEN** um usuário rebaixado de Admin a Operador, com o access token emitido
  antes do rebaixamento e ainda no prazo, envia `PUT /mcp-servers/{id}` para um
  servidor OAuth com outra `oauthTokenUrl` e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential`, e o registro persistido
  não muda

### Requirement: Ativação e desativação de servidor MCP
O sistema SHALL permitir, via `apps/api`, ativar e desativar um servidor MCP
cadastrado por meio de um campo de estado (`isActive`), sem excluir o
registro (nem exclusão definitiva, nem soft delete). As operações SHALL ser
idempotentes.

#### Scenario: Desativar servidor MCP ativo
- **WHEN** um cliente envia `POST /mcp-servers/{id}/deactivate` para um
  servidor atualmente ativo
- **THEN** a API responde com HTTP 200 e o servidor atualizado com
  `isActive: false`

#### Scenario: Desativar servidor MCP já inativo é idempotente
- **WHEN** um cliente envia `POST /mcp-servers/{id}/deactivate` para um
  servidor que já está `isActive: false`
- **THEN** a API responde com HTTP 200 e o servidor com `isActive: false`,
  sem erro

#### Scenario: Ativar servidor MCP inativo
- **WHEN** um cliente envia `POST /mcp-servers/{id}/activate` para um
  servidor atualmente inativo
- **THEN** a API responde com HTTP 200 e o servidor atualizado com
  `isActive: true`

#### Scenario: Ativar servidor MCP já ativo é idempotente
- **WHEN** um cliente envia `POST /mcp-servers/{id}/activate` para um
  servidor que já está `isActive: true`
- **THEN** a API responde com HTTP 200 e o servidor com `isActive: true`,
  sem erro

#### Scenario: Ativar ou desativar servidor MCP inexistente retorna 404
- **WHEN** um cliente envia `POST /mcp-servers/{id}/activate` ou
  `POST /mcp-servers/{id}/deactivate` para um id que não existe
- **THEN** a API responde com HTTP 404

### Requirement: Servidor MCP inativo permanece configurável
O sistema SHALL permitir consultar, atualizar e vincular a agentes um
servidor MCP desativado (`isActive: false`) sem nenhuma restrição adicional
em relação a um servidor ativo — o estado `isActive` nesta change afeta
apenas a exibição do campo, sem bloquear nenhuma operação de configuração.

#### Scenario: Servidor MCP inativo pode ser atualizado normalmente
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor com
  `isActive: false`
- **THEN** a API atualiza o registro normalmente, sem exigir reativação
  prévia

### Requirement: Teste de configuração de servidor MCP não salva
O sistema SHALL permitir, via `apps/api`, testar uma configuração de
servidor MCP ainda não persistida, executando um handshake real do
protocolo MCP (mensagem `initialize`) contra a URL informada, sem exigir
que um `McpServer` correspondente já exista.

#### Scenario: Teste de configuração não salva com handshake bem-sucedido
- **WHEN** um cliente envia `POST /mcp-servers/test` com uma URL, tipo de
  autenticação e credencial (quando aplicável) que apontam para um servidor
  MCP acessível e que aceita a credencial informada
- **THEN** a API responde com HTTP 200 e um resultado indicando sucesso,
  sem persistir nenhum registro novo em `McpServer`

#### Scenario: Teste de configuração não salva com host inalcançável
- **WHEN** um cliente envia `POST /mcp-servers/test` com uma URL que não
  responde (host inalcançável, conexão recusada ou timeout)
- **THEN** a API responde com HTTP 200 e um resultado indicando falha, com
  um motivo que identifica problema de conectividade, sem persistir nenhum
  registro novo em `McpServer`

#### Scenario: Teste de configuração não salva com credencial rejeitada
- **WHEN** um cliente envia `POST /mcp-servers/test` com uma URL alcançável
  cujo servidor MCP rejeita a credencial informada (HTTP 401 ou 403 durante
  o handshake)
- **THEN** a API responde com HTTP 200 e um resultado indicando falha, com
  um motivo que identifica rejeição de credencial, sem persistir nenhum
  registro novo em `McpServer`

#### Scenario: Teste não salvo com OAuth obtém o token e o envia como Bearer
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl`, `oauthClientId` e uma credencial,
  cujo endpoint de token emite o token `abc` e cujo servidor MCP só aceita
  `Authorization: Bearer abc`
- **THEN** a API responde com HTTP 200 e um resultado indicando sucesso, sem
  persistir nenhum registro novo em `McpServer`

#### Scenario: Teste não salvo com OAuth sem credencial é rejeitado sem conectar
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl`, `oauthClientId` e sem credencial
- **THEN** a API responde com HTTP 400 no campo `credential`, sem nenhum pedido
  ao endpoint de token nem requisição à URL do servidor MCP

### Requirement: Teste de conexão de servidor MCP salvo
O sistema SHALL permitir, via `apps/api`, re-testar a conexão de um
`McpServer` já cadastrado usando a URL, tipo de autenticação e credencial
atualmente persistidos, executando o mesmo handshake real do protocolo MCP.
Quando a credencial persistida não puder ser decifrada com a chave de
criptografia atualmente configurada, o sistema SHALL reportar isso como um
resultado de falha do teste, com um motivo distinto de credencial rejeitada
pelo próprio servidor MCP, sem tentar nenhuma conexão de rede.

#### Scenario: Re-teste de servidor MCP salvo com sucesso
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um
  `McpServer` cuja configuração persistida aponta para um servidor MCP
  acessível que aceita a credencial persistida
- **THEN** a API responde com HTTP 200 e um resultado indicando sucesso

#### Scenario: Re-teste de servidor MCP salvo inexistente retorna 404
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um id que
  não existe
- **THEN** a API responde com HTTP 404

#### Scenario: Re-teste de servidor MCP inativo é permitido
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um
  `McpServer` com `isActive: false`
- **THEN** a API executa o teste normalmente e responde com o resultado do
  handshake, sem bloquear a operação por causa do estado inativo

#### Scenario: Falha ao decifrar a credencial persistida é reportada como falha do teste
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um
  `McpServer` cuja credencial persistida não pode ser decifrada com a chave
  de criptografia atualmente configurada (ex.: a chave foi rotacionada
  desde que a credencial foi salva)
- **THEN** a API responde com HTTP 200 e um resultado indicando falha, com
  um motivo que identifica falha de decifragem local, distinto de
  credencial rejeitada pelo servidor MCP, sem tentar nenhuma conexão de
  rede e sem retornar erro 500

#### Scenario: Re-teste de servidor OAuth salvo usa a configuração persistida
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor
  `OAuthClientCredentials` salvo, cujo endpoint de token aceita o `client_id` e
  o secret persistidos e cujo servidor MCP aceita o token emitido
- **THEN** a API responde com HTTP 200 e um resultado indicando sucesso, e o
  endpoint de token recebeu o `client_id`, o secret, o `scope` e o `resource`
  persistidos

#### Scenario: Secret OAuth que não decifra não chega ao endpoint de token
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor
  `OAuthClientCredentials` cuja credencial persistida não decifra com a chave
  atual
- **THEN** a API responde com HTTP 200 e o motivo `CredentialDecryptionFailed`,
  sem nenhum pedido ao endpoint de token

### Requirement: Descoberta de tools de um servidor MCP cadastrado
O sistema SHALL permitir, via `apps/api`, consultar a lista atual de tools
oferecidas por um `McpServer` cadastrado, executando um handshake real do
protocolo MCP (`tools/list`) contra a URL, tipo de autenticação e credencial
persistidos do servidor. O resultado SHALL refletir o estado atual do
servidor no momento da chamada, sem nenhum catálogo de tools persistido ou
cacheado em `apps/api`.

#### Scenario: Descoberta de tools com handshake bem-sucedido
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um
  `McpServer` cadastrado, acessível, cujo servidor MCP responde ao
  `tools/list`
- **THEN** a API responde com HTTP 200 e a lista de tools atualmente
  oferecidas pelo servidor (nome e descrição de cada uma)

#### Scenario: Descoberta de tools de servidor MCP inexistente retorna 404
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um `id` que
  não corresponde a nenhum `McpServer` cadastrado
- **THEN** a API responde com HTTP 404

#### Scenario: Descoberta de tools com host inalcançável
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um
  `McpServer` cuja URL persistida não responde (host inalcançável, conexão
  recusada ou timeout)
- **THEN** a API responde com um resultado indicando falha, com um motivo
  que identifica problema de conectividade, sem expor nenhuma lista de
  tools

#### Scenario: Descoberta de tools com credencial rejeitada
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um
  `McpServer` cujo servidor MCP rejeita a credencial persistida (HTTP 401 ou
  403 durante o handshake)
- **THEN** a API responde com um resultado indicando falha, com um motivo
  que identifica rejeição de credencial, sem expor nenhuma lista de tools

#### Scenario: Descoberta de tools de servidor MCP inativo é permitida
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um
  `McpServer` com `isActive: false`
- **THEN** a API executa o handshake normalmente e responde com a lista de
  tools (ou o motivo de falha, conforme os cenários acima), sem bloquear a
  operação por causa do estado inativo

#### Scenario: Descoberta de tools de servidor OAuth salvo
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um servidor
  `OAuthClientCredentials` salvo, cujo servidor MCP só aceita o token emitido
  pelo endpoint de token configurado
- **THEN** a API responde com HTTP 200 e a lista de tools do servidor

#### Scenario: Descoberta de tools com falha do token
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um servidor
  `OAuthClientCredentials` cujo endpoint de token responde `invalid_client`
- **THEN** a API responde com um resultado indicando falha, com o motivo
  `TokenRequestRejected`, sem nenhuma requisição à URL do servidor MCP e sem
  expor nenhuma lista de tools

### Requirement: Resultado do teste de conexão não é persistido
O sistema SHALL tratar o resultado de qualquer teste de conexão (salvo ou
não salvo) como efêmero — nenhum dado sobre testes anteriores SHALL ser
armazenado ou refletido em respostas subsequentes de `GET /mcp-servers` ou
`GET /mcp-servers/{id}`.

#### Scenario: Resultado de teste não aparece em consultas subsequentes
- **WHEN** um cliente executa `POST /mcp-servers/{id}/test` e, em seguida,
  `GET /mcp-servers/{id}`
- **THEN** a resposta de `GET /mcp-servers/{id}` não contém nenhum campo
  relacionado ao resultado do teste executado anteriormente

### Requirement: Persistência durável do catálogo de servidores MCP
O sistema SHALL persistir o catálogo de servidores MCP em PostgreSQL, sem
uso de armazenamento em memória, garantindo que os dados sobrevivam a
reinícios da aplicação.

#### Scenario: Servidor MCP cadastrado sobrevive a restart da API
- **WHEN** um servidor MCP é cadastrado e o processo de `apps/api` é
  reiniciado
- **THEN** uma consulta subsequente a `GET /mcp-servers/{id}` continua
  retornando o servidor com os mesmos dados

### Requirement: Formato de fio do tipo de autenticação e do nome do header
O tipo de autenticação SHALL trafegar no JSON de `apps/api` e ser gravado na
coluna `AuthType` de `mcp_servers` como o nome do membro em string,
exatamente `"None"`, `"BearerToken"`, `"CustomHeader"` ou
`"OAuthClientCredentials"`, nunca como ordinal. O nome do header SHALL trafegar
no JSON como a propriedade `authHeaderName` (string ou `null`) e ser gravado na
coluna `AuthHeaderName`, exatamente como foi informado.

Os campos OAuth SHALL trafegar no JSON com estes nomes exatos, fixados e não
derivados de política de nomes: `oauthTokenUrl`, `oauthClientId`, `oauthScope`,
`oauthClientAuthMethod` e `oauthAudience` (string ou `null`) e
`oauthSendResource` (booleano ou `null`). Eles SHALL ser gravados nas colunas
`OAuthTokenUrl`, `OAuthClientId`, `OAuthScope`, `OAuthClientAuthMethod`,
`OAuthAudience` e `OAuthSendResource`. O
método de autenticação do cliente SHALL trafegar e ser gravado como o nome do
membro em string, exatamente `"ClientSecretBasic"` ou `"ClientSecretPost"`.

#### Scenario: O tipo novo vai para o fio e para o banco como string
- **WHEN** um servidor é cadastrado com `authType: "CustomHeader"` e
  `authHeaderName: "X-API-TOKEN"`
- **THEN** o texto bruto da resposta contém `"authType":"CustomHeader"` e
  `"authHeaderName":"X-API-TOKEN"`, e a coluna `AuthType` da linha gravada
  contém a string `CustomHeader`

#### Scenario: O tipo OAuth e os campos novos vão para o fio com o nome fixado
- **WHEN** um servidor é cadastrado com `authType: "OAuthClientCredentials"` e
  os campos OAuth
- **THEN** o texto bruto da resposta contém `"authType":"OAuthClientCredentials"`,
  `"oauthTokenUrl":`, `"oauthClientId":`, `"oauthScope":` e
  `"oauthClientAuthMethod":"ClientSecretBasic"`, `"oauthAudience":` e
  `"oauthSendResource":true`, e não contém `"oAuthTokenUrl"` nem
  `"oAuthClientId"`, e as colunas `AuthType` e `OAuthClientAuthMethod` da
  linha gravada contêm as strings `OAuthClientCredentials` e `ClientSecretBasic`

### Requirement: Validação do tipo de autenticação por nome de membro
`apps/api` SHALL aceitar em `authType` apenas o nome de um tipo definido
(`None`, `BearerToken`, `CustomHeader` ou `OAuthClientCredentials`), sem diferenciar maiúsculas de
minúsculas, no cadastro, na atualização e no teste de configuração não
salva. Valor numérico, combinação separada por vírgula ou nome não definido
SHALL ser recusado com HTTP 400 no campo `authType`. A mensagem de erro SHALL
listar os valores aceitos a partir dos tipos definidos, não de um texto fixo.

#### Scenario: authType numérico é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType: "2"`
- **THEN** a API responde com HTTP 400 no campo `authType` e não cria
  nenhum registro

#### Scenario: authType que é combinação de nomes é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "None,BearerToken"`
- **THEN** a API responde com HTTP 400 no campo `authType` e não cria
  nenhum registro

#### Scenario: A mensagem de valores aceitos inclui o tipo novo
- **WHEN** um cliente envia `POST /mcp-servers` com `authType: "Basic"`
- **THEN** a API responde com HTTP 400, e a mensagem do campo `authType`
  cita `None`, `BearerToken`, `CustomHeader` e `OAuthClientCredentials`

### Requirement: Validação do nome do header customizado
Quando o tipo de autenticação for `CustomHeader`, `apps/api` SHALL validar o
nome do header no cadastro, na atualização e no teste de configuração não
salva, **antes** de qualquer conexão ao servidor MCP, e SHALL recusar com
HTTP 400 no campo `authHeaderName` um nome que:

- não seja um token HTTP válido (RFC 9110, seção 5.6.2: um ou mais
  caracteres `tchar`, sem espaço, dois-pontos ou caractere de controle);
- o .NET recuse como header de requisição (por exemplo, `Content-Type` e os
  demais headers de conteúdo);
- coincida, sem diferenciar maiúsculas de minúsculas, com um header que o
  SDK MCP ou o próprio HTTP controlam: qualquer nome com prefixo `Mcp-`,
  `Accept`, `Last-Event-ID`, `Host`, `Connection`, `Keep-Alive`,
  `Proxy-Connection`, `Transfer-Encoding`, `TE`, `Trailer`, `Upgrade` e
  `Expect`.

`Authorization` SHALL ser aceito como nome de header customizado. A resposta
de erro SHALL NOT conter o valor da credencial em nenhum campo.

#### Scenario: Nome de header com caractere fora de token é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, `authHeaderName: "X API"` e uma credencial
- **THEN** a API responde com HTTP 400 no campo `authHeaderName` e não cria
  nenhum registro

#### Scenario: Header de conteúdo é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, `authHeaderName: "Content-Type"` e uma credencial
- **THEN** a API responde com HTTP 400 no campo `authHeaderName` e não cria
  nenhum registro

#### Scenario: Header reservado do protocolo MCP é rejeitado sem diferenciar caixa
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, `authHeaderName: "mcp-session-id"` e uma credencial
- **THEN** a API responde com HTTP 400 no campo `authHeaderName` e não cria
  nenhum registro

#### Scenario: Header Host é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, `authHeaderName: "Host"` e uma credencial
- **THEN** a API responde com HTTP 400 no campo `authHeaderName` e não cria
  nenhum registro

#### Scenario: Authorization é aceito como header customizado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "CustomHeader"`, `authHeaderName: "Authorization"` e a credencial
  `Token abc`
- **THEN** a API cria o registro com HTTP 201 e `authHeaderName:
  "Authorization"`

#### Scenario: Nome inválido no teste não salvo responde 400 sem o segredo e sem conectar
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "CustomHeader"`, `authHeaderName: "Content-Type"` e uma credencial
- **THEN** a API responde com HTTP 400 no campo `authHeaderName`, o texto
  bruto da resposta não contém o valor da credencial, e nenhuma requisição é
  feita à URL informada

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

### Requirement: Formato da URL de servidor MCP
O sistema SHALL aceitar, em `POST /mcp-servers`, `PUT /mcp-servers/{id}` e
`POST /mcp-servers/test`, só uma `url` que seja URI absoluta de esquema `http` ou
`https` e sem usuário e senha. Qualquer outro valor SHALL ser recusado com erro de
validação (HTTP 400) no campo `url`, com a mensagem "Informe uma URL absoluta http
ou https, sem usuário e senha.", sem persistir nada e sem nenhuma requisição ao
destino. A validação SHALL valer sobre a URL sem os caracteres de espaço das pontas
(a lista da regra de atualização), e o cadastro e a atualização SHALL gravar esse valor;
o teste não salvo SHALL usá-lo. Uma URL salva antes desta regra SHALL ser aparada na
leitura, antes de qualquer conexão. Uma URL salva fora dessa regra (linha anterior a
ela) SHALL ser reconferida antes de qualquer conexão do `apps/api`, e o resultado SHALL ser uma
falha com motivo `Unknown` e a mensagem "A Url salva deste servidor não é uma URL
http ou https válida, sem usuário e senha. Edite o servidor.", nunca um erro 500.

#### Scenario: Teste não salvo com valor que não é URI absoluta
- **WHEN** um cliente envia `POST /mcp-servers/test` com `url: "abc"`
- **THEN** a API responde com HTTP 400 no campo `url`, e não com 500

#### Scenario: Esquema diferente de http e https é recusado
- **WHEN** um cliente envia `POST /mcp-servers` com `url: "ftp://mcp.exemplo.com/mcp"`
- **THEN** a API responde com HTTP 400 no campo `url` e não cria o registro

#### Scenario: URL com usuário e senha é recusada na atualização
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` com
  `url: "https://usuario:senha@mcp.exemplo.com/mcp"`
- **THEN** a API responde com HTTP 400 no campo `url`, e o registro persistido não
  muda

#### Scenario: Cadastro grava a URL sem os espaços das pontas
- **WHEN** um cliente envia `POST /mcp-servers` com uma URL cercada de U+00A0 e U+3000
- **THEN** a API cria o registro com a URL sem esses caracteres

#### Scenario: Linha salva com espaço nas pontas é aparada na leitura
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor cuja URL
  persistida, de antes desta regra, começa com U+00A0
- **THEN** a conexão vai à URL sem o U+00A0, e o resultado reflete o servidor nela

#### Scenario: URL salva fora do formato no re-teste
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor cuja URL
  persistida é `ftp://mcp.exemplo.com/mcp`
- **THEN** a API responde com HTTP 200 e um resultado de falha com motivo `Unknown`
  e a mensagem da URL salva fora do formato, sem nenhuma requisição

### Requirement: Destino das conexões do apps/api a servidores MCP
O `apps/api` SHALL passar toda conexão a um servidor MCP (teste não salvo,
re-teste, descoberta de tools e vínculo de tools a um agente) por uma guarda
aplicada no momento de abrir a conexão, sobre cada endereço IP para o qual o nome
do servidor resolve, e SHALL conectar no endereço conferido. Endereços IPv4
mapeados em IPv6 (`::ffff:0:0/96`), de NAT64 (`64:ff9b::/96`) e 6to4
(`2002::/16`) SHALL ser classificados pelo IPv4 que carregam. As faixas
`0.0.0.0/8`, `169.254.0.0/16`, `192.0.0.0/24`, `100.100.100.200/32`,
`168.63.129.16/32`, `224.0.0.0/4`, `240.0.0.0/4`, `::/128`, `::/96` (exceto
`::1`), `2001::/32`, `fe80::/10`, `ff00::/8` e `fd00:ec2::254/128` SHALL ser sempre
recusadas, qualquer que seja a configuração. As faixas de loopback
(`127.0.0.0/8`, `::1/128`) SHALL ser recusadas quando
`Mcp:Destinations:AllowLoopback` for `false`, que é o padrão (no ambiente
`Development`, `true`). As faixas de rede privada (`10.0.0.0/8`, `172.16.0.0/12`,
`192.168.0.0/16`, `100.64.0.0/10`, `198.18.0.0/15`, `fc00::/7`, `fec0::/10`,
`64:ff9b:1::/48`) SHALL
ser recusadas quando `Mcp:Destinations:AllowPrivateNetwork` for `false`; o padrão é
`true`. Quando qualquer endereço da resolução for recusado, a conexão SHALL ser
recusada inteira. A recusa SHALL resultar em falha com motivo `DestinationBlocked`
e a mensagem "O destino do servidor MCP não é permitido nesta instalação. Nenhuma
requisição foi feita.", sem listar os endereços resolvidos. Os clientes HTTP dessas
conexões SHALL NOT usar o proxy do ambiente.

#### Scenario: Destino de metadados de nuvem é recusado
- **WHEN** um cliente envia `POST /mcp-servers/test` com uma URL cujo host resolve
  para `169.254.169.254`
- **THEN** a API responde com HTTP 200 e um resultado de falha com motivo
  `DestinationBlocked`, sem nenhuma conexão aberta ao endereço

#### Scenario: Endereço mapeado em IPv6 é classificado pelo IPv4
- **WHEN** a URL testada é `http://[::ffff:169.254.169.254]/mcp`
- **THEN** o resultado é falha com motivo `DestinationBlocked`

#### Scenario: Endereço 6to4 é classificado pelo IPv4 embutido
- **WHEN** o host da URL resolve para `2002:a9fe:a9fe::1`
- **THEN** o resultado é falha com motivo `DestinationBlocked`

#### Scenario: Multicast é recusado
- **WHEN** o host da URL resolve para `239.1.2.3`
- **THEN** o resultado é falha com motivo `DestinationBlocked`, e não um erro de rede

#### Scenario: Loopback é recusado por padrão
- **WHEN** um cliente testa uma URL em `localhost`, fora do ambiente `Development`
  e sem configurar `Mcp:Destinations:AllowLoopback`
- **THEN** o resultado é falha com motivo `DestinationBlocked`

#### Scenario: Loopback permitido pela opção
- **WHEN** `Mcp:Destinations:AllowLoopback` é `true` e um cliente testa uma URL em
  `127.0.0.1` que serve um servidor MCP
- **THEN** o resultado indica sucesso

#### Scenario: Rede privada é permitida por padrão
- **WHEN** o host da URL resolve para `10.0.0.5`, que serve um servidor MCP, sem
  configurar `Mcp:Destinations:AllowPrivateNetwork`
- **THEN** a guarda deixa conectar

#### Scenario: Rede privada restringida é recusada
- **WHEN** `Mcp:Destinations:AllowPrivateNetwork` é `false` e o host da URL resolve
  para `10.0.0.5`
- **THEN** o resultado é falha com motivo `DestinationBlocked`, sem conexão aberta

#### Scenario: Nome com um endereço bloqueado é recusado inteiro
- **WHEN** o host da URL resolve para um endereço público e para `169.254.169.254`
- **THEN** o resultado é falha com motivo `DestinationBlocked` e a mensagem de
  destino não permitido, sem os endereços e sem conexão ao endereço público

#### Scenario: Proxy do ambiente não é usado
- **WHEN** o processo tem `HTTP_PROXY` definido e um cliente testa uma URL cujo host
  resolve para `169.254.169.254`
- **THEN** o resultado é falha com motivo `DestinationBlocked`, e o proxy não recebe
  nenhuma requisição

#### Scenario: A guarda vale para a URL salva
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools` para um servidor salvo
  cuja URL resolve para `fe80::1`
- **THEN** a API responde com um resultado de falha com motivo `DestinationBlocked`

### Requirement: Redirect de servidor MCP não é seguido pelo apps/api
As conexões do `apps/api` a servidores MCP SHALL NOT seguir redirect, em nenhum
tipo de autenticação. Toda resposta com status de 300 a 399, com ou sem `Location`,
inclusive o 304, SHALL resultar em falha com motivo
`RedirectRefused` e a mensagem "O servidor MCP respondeu com HTTP {status}, um
redirecionamento, que não é seguido. Cadastre a URL final do servidor.", sem
nenhuma requisição ao endereço do redirect.

#### Scenario: Redirect não é seguido no teste
- **WHEN** o servidor na URL testada responde 307 com `Location` para outro host
- **THEN** o resultado é falha com motivo `RedirectRefused` e o status 307 na
  mensagem, e o outro host não recebe nenhuma requisição

#### Scenario: Status 3xx sem Location também é redirect recusado
- **WHEN** o servidor na URL testada responde 304, ou 307 sem `Location`
- **THEN** o resultado é falha com motivo `RedirectRefused` e o status recebido na
  mensagem

#### Scenario: Redirect não é seguido com header customizado
- **WHEN** um servidor `CustomHeader` salvo responde 308 no re-teste
- **THEN** o resultado é falha com motivo `RedirectRefused`, e nenhuma requisição
  com o header sai para o endereço do redirect

### Requirement: Resultado de conexão sem conteúdo da resposta do servidor MCP
O `apps/api` SHALL devolver no resultado do teste não salvo, do re-teste, da
descoberta de tools e no `detail` do 502 de `PUT /agents/{id}/mcp-servers` só o
motivo e um texto fixo por situação, com o status HTTP quando houver resposta, e
SHALL NOT devolver o corpo da resposta, a mensagem de erro do protocolo enviada pelo servidor, nem a mensagem da
exceção. Um status não 2xx diferente de 3xx, 401 e 403 SHALL resultar em motivo
`UnexpectedResponse` com "O servidor MCP respondeu com HTTP {status}."; um erro
JSON-RPC do servidor no handshake, em qualquer caminho, em `UnexpectedResponse` com "O
servidor MCP recusou o handshake do protocolo."; um erro JSON-RPC depois de o handshake
ter sido aceito, na descoberta de tools e no vínculo, em `UnexpectedResponse` com "O
servidor MCP aceitou a conexão, mas recusou a listagem de tools."; as falhas de rede, em `HostUnreachable` com o
texto da categoria (nome não encontrado, conexão não estabelecida, TLS, tempo
esgotado, outra).

#### Scenario: Corpo de erro não volta no teste
- **WHEN** o servidor na URL testada responde 500 com um corpo-sentinela
- **THEN** o resultado é falha com motivo `UnexpectedResponse` e a mensagem "O
  servidor MCP respondeu com HTTP 500.", sem a sentinela

#### Scenario: Erro de protocolo não volta no teste
- **WHEN** o servidor responde 400 com um erro JSON-RPC cuja mensagem é uma
  sentinela
- **THEN** o resultado é falha com motivo `UnexpectedResponse` e a mensagem do
  handshake recusado, sem a sentinela

#### Scenario: Erro de protocolo depois do handshake não é chamado de handshake recusado
- **WHEN** um cliente envia `GET /mcp-servers/{id}/tools`, ou `PUT
  /agents/{id}/mcp-servers` com tools permitidas desse servidor, e o servidor aceita o
  handshake e responde ao `tools/list` com um erro JSON-RPC cuja mensagem é uma sentinela
- **THEN** o resultado da descoberta, ou o `detail` do 502 do vínculo, traz o motivo
  `UnexpectedResponse` e a mensagem "O servidor MCP aceitou a conexão, mas recusou a
  listagem de tools.", sem a sentinela

#### Scenario: Corpo de erro não volta no vínculo de tools
- **WHEN** um cliente envia `PUT /agents/{id}/mcp-servers` com um servidor que
  responde 500 com uma sentinela
- **THEN** a API responde 502, e o `detail` não contém a sentinela

#### Scenario: Falha de DNS tem texto fixo
- **WHEN** o host da URL testada não existe
- **THEN** o resultado é falha com motivo `HostUnreachable` e a mensagem "O nome do
  servidor não foi encontrado (DNS)."

### Requirement: Validação da configuração OAuth client credentials

Quando o tipo de autenticação for `OAuthClientCredentials`, `apps/api` SHALL
validar, no cadastro, na atualização e no teste de configuração não salva,
**antes** de qualquer pedido ao endpoint de token e de qualquer conexão ao
servidor MCP, e SHALL recusar com HTTP 400 no campo indicado:

- `oauthTokenUrl` ausente, que não seja URI absoluta, cujo esquema não seja
  `https`, com userinfo ou com fragmento. Uma query SHALL ser aceita;
- `oauthClientId` ausente, vazio, com caractere fora de `0x20`–`0x7E`, ou com
  espaço no início ou no fim;
- `credential` com caractere fora de `0x20`–`0x7E` ou com espaço no início ou no
  fim; e `credential` ausente ou vazia no cadastro e no teste não salvo;
- `oauthScope` presente que não seja uma lista de um ou mais termos de
  caracteres `0x21`, `0x23`–`0x5B` ou `0x5D`–`0x7E`, separados por um único
  espaço, sem espaço nas pontas;
- `oauthClientAuthMethod` presente que não seja o nome de um método definido
  (`ClientSecretBasic` ou `ClientSecretPost`), sem diferenciar maiúsculas de
  minúsculas;
- `oauthAudience` presente vazio, com caractere fora de `0x20`–`0x7E`, ou com
  espaço no início ou no fim;
- `oauthSendResource` presente que não seja booleano JSON.

A resposta de erro SHALL NOT conter o valor da credencial em nenhum campo. As
mensagens de `oauthTokenUrl`, `oauthClientId`, `credential` e `oauthScope` SHALL
ser as do protótipo aprovado (`design/PROTOTIPO.md`), entre elas "A URL de token
precisa começar com https://." para esquema que não seja `https`.

#### Scenario: URL de token http é rejeitada
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl: "http://auth.example.com/token"`,
  `oauthClientId` e uma credencial
- **THEN** a API responde com HTTP 400 no campo `oauthTokenUrl` com a mensagem
  "A URL de token precisa começar com https://.", e não cria nenhum registro

#### Scenario: URL de token com userinfo é rejeitada sem ecoar o valor
- **WHEN** um cliente envia `POST /mcp-servers/test` com `authType:
  "OAuthClientCredentials"` e `oauthTokenUrl:
  "https://cliente:segredo@auth.example.com/token"`
- **THEN** a API responde com HTTP 400 no campo `oauthTokenUrl`, o texto bruto da
  resposta não contém `segredo`, e nenhum pedido é feito

#### Scenario: URL de token com fragmento é rejeitada
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"` e `oauthTokenUrl:
  "https://auth.example.com/token#x"`
- **THEN** a API responde com HTTP 400 no campo `oauthTokenUrl`

#### Scenario: URL de token com query é aceita
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl:
  "https://auth.example.com/token?tenant=t1"`, `oauthClientId` e uma credencial
- **THEN** a API cria o registro com HTTP 201 e `oauthTokenUrl` igual ao
  informado

#### Scenario: Sem client id é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, `oauthTokenUrl`, uma credencial e sem
  `oauthClientId`
- **THEN** a API responde com HTTP 400 no campo `oauthClientId`

#### Scenario: Secret com quebra de linha é rejeitado sem ecoar o valor
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, os campos OAuth e uma credencial que contém `\r\n`
- **THEN** a API responde com HTTP 400 no campo `credential`, e o texto bruto da
  resposta não contém a credencial

#### Scenario: Scope com espaço duplo é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, os campos obrigatórios e `oauthScope:
  "mcp:read  mcp:write"`
- **THEN** a API responde com HTTP 400 no campo `oauthScope`

#### Scenario: Método de autenticação desconhecido é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, os campos obrigatórios e `oauthClientAuthMethod:
  "PrivateKeyJwt"`
- **THEN** a API responde com HTTP 400 no campo `oauthClientAuthMethod`

#### Scenario: audience com espaço na ponta é rejeitada
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, os campos obrigatórios e `oauthAudience: " api"`
- **THEN** a API responde com HTTP 400 no campo `oauthAudience`

#### Scenario: Envio do resource que não é booleano é rejeitado
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, os campos obrigatórios e `oauthSendResource: "sim"`
- **THEN** a API responde com HTTP 400 no campo `oauthSendResource`

#### Scenario: Método de autenticação sem diferenciar caixa
- **WHEN** um cliente envia `POST /mcp-servers` com `authType:
  "OAuthClientCredentials"`, os campos obrigatórios e `oauthClientAuthMethod:
  "clientsecretpost"`
- **THEN** a API cria o registro com `oauthClientAuthMethod: "ClientSecretPost"`

### Requirement: Motivos de falha do teste de conexão com OAuth client credentials

`apps/api` SHALL reportar a falha de conexão de um servidor
`OAuthClientCredentials` no teste de configuração não salva, no re-teste de
servidor salvo, na descoberta de tools e na validação do vínculo de agente, e
SHALL usar um destes motivos, que trafegam como string em
`failureReason`:

- `TokenEndpointBlocked`: a guarda de destino recusou o endereço da URL de token,
  e nenhuma requisição foi feita;
- `TokenEndpointUnavailable`: o endpoint de token não respondeu, não respondeu
  em 5 segundos, ou respondeu 408, 429 ou 5xx;
- `OAuthClientRejected`: o endpoint de token respondeu 4xx (exceto 408 e 429)
  com `error` `invalid_client`, ou 401 sem `error`;
- `TokenRequestRejected`: o endpoint de token respondeu os demais 4xx (exceto 408
  e 429);
- `TokenResponseInvalid`: o endpoint de token respondeu 3xx, ou 2xx sem um token
  utilizável;
- `AccessTokenRejected`: o token foi obtido, e o servidor MCP respondeu 401 ou
  403.

Com falha do token, nenhuma requisição SHALL ser feita à URL do servidor MCP. A
mensagem de `TokenEndpointBlocked` SHALL ser "O destino da URL de token não é
permitido nesta instalação. Nenhuma requisição foi feita.", sem o endereço; a dos
outros quatro motivos do token SHALL terminar com "Nenhuma requisição foi feita ao
servidor MCP.". `DestinationBlocked` SHALL valer para o tipo novo só quando o
destino recusado é o da `Url` do servidor MCP.
`CredentialRejected` SHALL NOT ser usado para esse tipo. `HostUnreachable`,
`CredentialDecryptionFailed` e `Unknown` SHALL continuar valendo para ele com o
significado de hoje, referentes ao servidor MCP e à credencial persistida. A
mensagem de cada falha SHALL seguir a capability `mcp-oauth-client-credentials`
e SHALL NOT conter o secret nem o access token.

#### Scenario: Endpoint de token inalcançável
- **WHEN** um cliente envia `POST /mcp-servers/test` com a configuração OAuth
  cujo endpoint de token recusa a conexão
- **THEN** a API responde com HTTP 200, falha com motivo
  `TokenEndpointUnavailable`, e nenhuma requisição é feita à URL do servidor MCP

#### Scenario: URL de token bloqueada no teste de conexão
- **WHEN** um cliente envia `POST /mcp-servers/test` com a configuração OAuth cuja
  URL de token resolve para `169.254.169.254`
- **THEN** a API responde com HTTP 200, falha com motivo `TokenEndpointBlocked` e a
  mensagem "O destino da URL de token não é permitido nesta instalação. Nenhuma
  requisição foi feita.", nenhuma conexão é aberta ao endereço, nenhuma requisição é
  feita à URL do servidor MCP, e o texto bruto da resposta não contém
  `169.254.169.254` nem `DestinationBlocked`

#### Scenario: Cliente recusado pelo endpoint de token
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor OAuth
  cujo endpoint de token responde 401 com `invalid_client`
- **THEN** a API responde com HTTP 200, falha com motivo `OAuthClientRejected`,
  e a mensagem cita `invalid_client` e termina com "Nenhuma requisição foi feita
  ao servidor MCP."

#### Scenario: Pedido recusado pelo endpoint de token
- **WHEN** um cliente envia `POST /mcp-servers/test` com a configuração OAuth cujo
  endpoint de token responde 400 com `invalid_scope`
- **THEN** a API responde com HTTP 200 e falha com motivo `TokenRequestRejected`,
  com a mensagem citando `invalid_scope`

#### Scenario: Limite de emissão no teste de conexão
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor OAuth
  cujo endpoint de token responde 429
- **THEN** a API responde com HTTP 200 e falha com motivo
  `TokenEndpointUnavailable`, com a mensagem "Não foi possível obter o token em
  `<host>`: HTTP 429. Nenhuma requisição foi feita ao servidor MCP.", sem repetir
  o pedido

#### Scenario: Resposta de token inutilizável
- **WHEN** um cliente envia `POST /mcp-servers/test` com a configuração OAuth
  cujo endpoint de token responde 200 sem `access_token`
- **THEN** a API responde com HTTP 200 e falha com motivo `TokenResponseInvalid`

#### Scenario: Servidor MCP recusa o token obtido
- **WHEN** um cliente envia `POST /mcp-servers/test` com a configuração OAuth
  cujo endpoint de token emite um token e cujo servidor MCP responde 401 a ele
- **THEN** a API responde com HTTP 200 e falha com motivo `AccessTokenRejected`,
  com a mensagem "O servidor MCP recusou o token obtido (HTTP 401).", e não com
  `CredentialRejected`

#### Scenario: Servidor MCP inalcançável com token obtido
- **WHEN** um cliente envia `POST /mcp-servers/test` com a configuração OAuth
  cujo endpoint de token emite um token e cuja URL de servidor MCP recusa a
  conexão
- **THEN** a API responde com HTTP 200 e falha com motivo `HostUnreachable`

#### Scenario: Falha do token no vínculo de agente
- **WHEN** um cliente envia `PUT /agents/{id}/mcp-servers` vinculando um
  servidor OAuth cujo endpoint de token responde `invalid_client`
- **THEN** a API responde com HTTP 502, e o `detail` não contém o secret

## MODIFIED Requirements

### Requirement: Atualização de servidor MCP
O sistema SHALL permitir, via `apps/api`, atualizar nome, descrição, URL,
tipo de autenticação, nome do header e credencial de um servidor MCP já
cadastrado, com a mesma validação usada no cadastro. A credencial
persistida está vinculada ao tipo de autenticação para o qual foi informada:

- quando a atualização não incluir uma nova credencial e o tipo de
  autenticação **não mudar**, a credencial anteriormente persistida SHALL ser
  mantida, salvo no caso do item seguinte;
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
- quando a atualização mudar o tipo de autenticação entre dois tipos que
  exigem credencial (`BearerToken` e `CustomHeader`, nos dois sentidos), a
  credencial anteriormente persistida SHALL NOT ser reaproveitada, e a
  atualização SHALL exigir uma credencial nova;
- quando a atualização transicionar o tipo de autenticação para `None`, a
  credencial anteriormente persistida SHALL ser removida, não permanecendo
  armazenada de forma cifrada sem uso.

O nome do header SHALL ser persistido só quando o tipo resultante for
`CustomHeader`. Em qualquer outro tipo resultante, ele SHALL ficar nulo. Como
é configuração devolvida na resposta, o nome do header não segue a regra
"deixe em branco para manter": em `CustomHeader` ele é obrigatório em toda
atualização.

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

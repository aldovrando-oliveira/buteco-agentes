## ADDED Requirements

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
  `credential`, sem alterar o registro persistido. As duas URLs SHALL ser
  comparadas como texto, em comparação ordinal, depois de remover das pontas os
  caracteres U+0009 a U+000D, U+0020, U+00A0, U+1680, U+2000 a U+200A, U+2028,
  U+2029, U+202F, U+205F e U+3000, sem nenhuma outra normalização: caixa, porta,
  barra final, caminho e query contam. A mensagem de erro SHALL dizer que a Url do
  servidor MCP mudou. Quando o tipo também mudar, vale o item da troca de tipo, com
  a mensagem dele. A Url informada SHALL ser gravada sem esses mesmos caracteres das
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
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
  `BearerToken` com URL `https://mcp.exemplo.com/mcp` e credencial persistida,
  com o mesmo `authType`, a URL `https://outro.exemplo.com/mcp` e sem credencial
- **THEN** a API responde com erro de validação (HTTP 400) no campo `credential`,
  com a mensagem "A Url do servidor MCP mudou. Informe a credencial de novo: a
  credencial salva não é reaproveitada com outra Url.", e o registro persistido
  continua com a URL e a credencial anteriores

#### Scenario: Trocar só o caminho sem credencial nova é rejeitado
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
  `CustomHeader` com URL `https://mcp.exemplo.com/mcp`, com a URL
  `https://mcp.exemplo.com/v2/mcp` e sem credencial
- **THEN** a API responde HTTP 400 no campo `credential`, e o registro persistido
  continua com a URL e a credencial anteriores

#### Scenario: Porta padrão explícita e caixa do host contam como mudança
- **WHEN** um cliente envia `PUT /mcp-servers/{id}` para um servidor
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

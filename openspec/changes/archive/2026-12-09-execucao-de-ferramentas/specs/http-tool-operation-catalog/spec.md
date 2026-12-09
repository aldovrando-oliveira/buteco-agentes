## MODIFIED Requirements

### Requirement: Junção da URL base com o path da operação
A URL da operação SHALL ser montada assim: esquema, host, porta e query da URL base; o fragmento da
URL base descartado; o path da URL base sem a barra final, seguido do path da operação. A junção
SHALL ser concatenação, e SHALL NOT ser a resolução de referência da RFC 3986. A query da URL base
SHALL ser mantida como está e vir antes dos parâmetros de query da operação. A junção SHALL ser a de
`libs/HttpToolContract`, a mesma que a execução no `apps/workers` (`http-tool-execution`) e o
"Testar" usam; o `apps/api` SHALL NOT ter outra.

#### Scenario: Base com path, query e fragmento
- **WHEN** a URL base é `https://api.test/v1?tenant=a#topo` e o path é `/pedidos/{id}`
- **THEN** a URL montada é `https://api.test/v1/pedidos/{id}?tenant=a`

#### Scenario: A junção nunca cria barra dupla
- **WHEN** o path `/pedidos` é montado com as URLs base `https://api.test`, `https://api.test/`,
  `https://api.test/v1/` e `https://api.test?tenant=a`
- **THEN** as URLs montadas são `https://api.test/pedidos`, `https://api.test/pedidos`,
  `https://api.test/v1/pedidos` e `https://api.test/pedidos?tenant=a`, nenhuma com `//` depois do
  host

#### Scenario: Base sem barra final mantém o último segmento
- **WHEN** a URL base é `https://api.test/v1` e o path é `/pedidos`
- **THEN** a URL montada é `https://api.test/v1/pedidos`, e não `https://api.test/pedidos`

#### Scenario: A prévia e a execução usam a mesma junção
- **WHEN** a prévia de uma operação é pedida ao `apps/api` e a mesma operação é chamada pelo
  `apps/workers`
- **THEN** a URL da prévia e a URL da requisição, antes da troca das variáveis e da query da operação,
  são iguais

### Requirement: Headers reservados
O nome de um parâmetro `Header` SHALL passar pelas regras de forma do nome de header de
`OutboundAuthHeaderRules` (token HTTP e o critério do .NET, que recusa os headers de conteúdo) e
SHALL ser recusado com `400` quando for da lista reservada dos parâmetros de header, que é a de
`libs/HttpToolContract`: a lista reservada de `OutboundAuthHeaderRules`, mais `Authorization`,
`Proxy-Authorization`, `Cookie` e, numa Ferramenta `CustomHeader`, o `AuthHeaderName` gravado dela,
comparados sem caixa. A execução (`http-tool-execution`) SHALL usar a mesma lista. A recusa do header
reservado SHALL ter mensagem própria da operação. As regras e as mensagens do nome do header da
credencial SHALL continuar as mesmas.

#### Scenario: Um caso por header do R3
- **WHEN** alguém cria operações com um parâmetro de header chamado, um por vez, `Authorization`,
  `Host`, `Proxy-Authorization`, `Cookie`, `Content-Length` e `Transfer-Encoding`
- **THEN** cada uma responde `400` em `parameters[0].name`

#### Scenario: Header da autenticação customizada
- **WHEN** numa Ferramenta `CustomHeader` com `AuthHeaderName` `X-Api-Key`, alguém cria uma operação
  com um parâmetro de header `x-api-key`
- **THEN** a resposta é `400` em `parameters[0].name`

#### Scenario: Credencial inalterada
- **WHEN** a suíte existente do nome de header da credencial do MCP e da Ferramenta roda
- **THEN** nenhuma asserção mudou e todas passam

#### Scenario: O cadastro e a execução reservam os mesmos nomes
- **WHEN** cada nome da lista reservada dos parâmetros, e um nome livre, é conferido pelo cadastro da
  operação e pela execução
- **THEN** o cadastro recusa exatamente os nomes que a execução recusa

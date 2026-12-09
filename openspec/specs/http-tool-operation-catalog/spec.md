# http-tool-operation-catalog Specification

## Purpose
As operações de uma Ferramenta no `apps/api` (#343, fatia 2 da #340): cada endpoint de uma API REST
cadastrada vira uma função para o modelo. Verbo, path relativo que não troca o host e a junção com a URL
base, nome e descrição da função, parâmetros e as regras deles, valor fixo secreto e a regra dele na
troca da URL base, body no subconjunto de JSON Schema do editor, limites por operação, exclusão real e o
que a execução herda dela, e a prévia "O que o agente vê" pela projeção compartilhada em
`libs/HttpToolContract`. Introduzida pela change `operacoes-de-ferramenta` (ver
`openspec/changes/archive/2026-12-07-operacoes-de-ferramenta/`).
## Requirements
### Requirement: Operações de uma Ferramenta
O `apps/api` SHALL manter as operações de uma Ferramenta (`HttpToolOperation`, tabela
`http_tool_operations`; na tela, "Endpoint"; para o modelo, "Função") sob
`/http-tools/{id}/operations`: criar (`POST`), listar (`GET`), detalhar (`GET /{operationId}`),
editar (`PUT /{operationId}`) e excluir (`DELETE /{operationId}`). Cada operação SHALL ter verbo,
path, nome e descrição da função, a opção de pedir confirmação ao contato, timeout e limite da
resposta opcionais, parâmetros e body. A operação SHALL pertencer a uma Ferramenta por FK com
`DeleteBehavior.Restrict`. Ferramenta inexistente, operação inexistente ou operação de outra
Ferramenta SHALL responder `404`. A lista SHALL ordenar por `CreatedAt` e desempatar por `Id`.
Uma Ferramenta inativa SHALL continuar aceitando todas as rotas de operação.

#### Scenario: Operação completa cadastrada
- **WHEN** o Operador cria, numa Ferramenta existente, uma operação `POST /lojas/{lojaId}/pedidos`
  com um parâmetro de path, um de query e um de header preenchidos pelo modelo, um header fixo e um
  body válido
- **THEN** a resposta é `201` com a operação, e o `GET` da operação devolve os mesmos campos

#### Scenario: Operação de outra Ferramenta
- **WHEN** alguém chama `GET /http-tools/{A}/operations/{operationId}` com uma operação da
  Ferramenta `B`
- **THEN** a resposta é `404`

#### Scenario: Ferramenta inativa continua editável
- **WHEN** o Operador cria e edita uma operação numa Ferramenta desativada
- **THEN** as duas respostas são de sucesso e a Ferramenta continua inativa

#### Scenario: FK em Restrict
- **WHEN** o modelo do `AppDbContext` é lido
- **THEN** a FK de `http_tool_operations` para `http_tools` tem `DeleteBehavior.Restrict`

### Requirement: Verbos aceitos
O verbo SHALL ser `GET`, `POST`, `PUT` ou `PATCH`, aceito em qualquer caixa e gravado e devolvido
em maiúsculas. Qualquer outro verbo, inclusive `DELETE`, SHALL responder `400` em `method` com a
mensagem "O verbo precisa ser GET, POST, PUT ou PATCH.". Nenhuma mensagem, resposta ou texto desta
capacidade SHALL apresentar a ausência do `DELETE` como o que torna uma Ferramenta segura: `POST`,
`PUT` e `PATCH` também alteram e apagam dados.

#### Scenario: DELETE recusado sem promessa
- **WHEN** alguém cria uma operação com `method` `DELETE`
- **THEN** a resposta é `400` em `method` com "O verbo precisa ser GET, POST, PUT ou PATCH.", sem
  as palavras "segurança" ou "seguro"

#### Scenario: Verbo em minúsculas
- **WHEN** alguém cria uma operação com `method` `patch`
- **THEN** a operação é gravada e devolvida com `PATCH`

### Requirement: Path relativo que não troca o host
O path SHALL começar com `/`, SHALL NOT começar com `//`, e SHALL ter só ASCII: letras, dígitos,
`- . _ ~ ! $ & ' ( ) * + , ; = :`, a barra, e `{` `}` só como delimitador de variável. SHALL ser
recusado com `400` em `path`: `%` (toda forma codificada), `\`, `@`, `?`, `#`, espaço, caractere
de controle, caractere fora do ASCII, segmento vazio (inclusive `://`), segmento `.` ou `..`, chave
solta ou aninhada, e variável repetida. As pontas do path SHALL ser aparadas pela lista de
`McpUrlRules.TrimEdges`. O critério do R1 SHALL ser que, para todo path aceito, a URL montada
com a URL base tem o mesmo esquema, host e porta da URL base, e um path que começa com o path da URL
base.

#### Scenario: Casos adversariais recusados
- **WHEN** alguém cria uma operação com cada um dos paths `..`, `/a/../b`, `/./a`, `/%2e%2e/a`,
  `/a%2Fb`, `/..%2f`, `//evil.test/a`, `/@evil.test`, `/a@evil.test`, `\evil.test`, `/a\b`, `/a／b`,
  `/ａdmin`, `http://evil.test/a`, `/a?b=1`, `/a#b`, `/a b`, um path com CR/LF e um path sem `/`
  inicial
- **THEN** cada uma responde `400` em `path`, e nenhuma operação é gravada

#### Scenario: Ponto só é recusado como segmento inteiro
- **WHEN** alguém cria operações com os paths `/pedidos.json`, `/v1.2/clientes`,
  `/.well-known/config` e `/arquivos/{nome}.tar.gz`, e outras com `/.`, `/..`, `/a/.` e `/a/..`
- **THEN** as quatro primeiras são gravadas, e as quatro últimas respondem `400` em `path`

#### Scenario: Host montado inalterado
- **WHEN** cada path de uma lista de casos válidos (inclusive com `:`, `;`, `=` e `{nome}.json`) é
  montado com URLs base com e sem barra final, com query e com fragmento
- **THEN** o esquema, o host e a porta da URL montada são os da URL base, e o path montado começa
  com o path da URL base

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

### Requirement: Nome da função
O nome da função SHALL casar com `^[A-Za-z_][A-Za-z0-9_-]{0,63}$` e SHALL NOT conter `__`.
Fora disso, a resposta SHALL ser `400` em `functionName`. Os prefixos `search_` e `delegate_to_`
SHALL ser aceitos: a colisão com as tools de conhecimento e de delegação é resolvida pelo
`ToolNameDeduplicator`, que renomeia a função da Ferramenta.

#### Scenario: Nomes recusados
- **WHEN** alguém cria operações com os nomes `buscar__pedido`, `1_pedido`, `-pedido`,
  `buscar pedido`, `pedido!`, `pedído` e um nome de 65 caracteres
- **THEN** cada uma responde `400` em `functionName`

#### Scenario: Prefixos de conhecimento e delegação aceitos
- **WHEN** alguém cria operações com os nomes `search_orders` e `delegate_to_estoque`
- **THEN** as duas são gravadas

### Requirement: Unicidade na Ferramenta
A Ferramenta SHALL ter no máximo uma operação por `(Method, PathTemplate)` e uma por `FunctionName`,
por índices únicos `(HttpToolId, Method, PathTemplate)` e `(HttpToolId, FunctionName)`, com
comparação sensível a caixa. A violação SHALL responder `409` `problem+json` com título que nomeia o
campo, sem gravar nada. Ferramentas diferentes SHALL poder repetir verbo, path e nome.

#### Scenario: Nome repetido na mesma Ferramenta
- **WHEN** alguém cria uma segunda operação com o `functionName` de uma operação da mesma Ferramenta
- **THEN** a resposta é `409`, e a Ferramenta continua com uma operação desse nome

#### Scenario: Mesmo verbo e path em outra Ferramenta
- **WHEN** alguém cria em `B` uma operação com o verbo, o path e o nome de uma operação de `A`
- **THEN** a operação é gravada

### Requirement: Descrição da função e pedido de confirmação
A descrição da função SHALL ser obrigatória e não vazia depois de aparada, e SHALL ser gravada
aparada; vazia, a resposta SHALL ser `400` em `functionDescription`. A opção `askConfirmation`
("Incluir na descrição: pedir confirmação ao contato antes de chamar") SHALL acrescentar ao fim da
descrição que o modelo recebe um espaço e a frase fixa "Antes de chamar esta função, peça ao
contato que confirme a ação.". Nenhum texto desta capacidade SHALL apresentar a opção como trava: é
uma instrução que o modelo pode não seguir.

#### Scenario: Descrição vazia
- **WHEN** alguém cria uma operação com `functionDescription` só com espaços
- **THEN** a resposta é `400` em `functionDescription`

#### Scenario: Confirmação na descrição do modelo
- **WHEN** a prévia de uma operação com `askConfirmation` verdadeiro e descrição "Cria um pedido."
  é pedida
- **THEN** a descrição da função é "Cria um pedido. Antes de chamar esta função, peça ao contato que
  confirme a ação."

### Requirement: Timeout e limite da resposta por operação
`timeoutSeconds` e `responseMaxCharacters` SHALL ser opcionais. Nulos ou ausentes, valem os da
Ferramenta, e a operação SHALL devolvê-los nulos. Informados, SHALL ser inteiros de 1 a 30 e de
1.000 a 20.000, as faixas da Ferramenta; fora da faixa, fração ou texto SHALL responder `400` no
campo. No `PUT`, ausente SHALL significar nulo (volta a valer o da Ferramenta).

#### Scenario: Sem valor, herda
- **WHEN** alguém cria uma operação sem os dois limites numa Ferramenta com 20 s e 5.000
- **THEN** a operação devolve os dois nulos, e a prévia mostra 20 e 5000 como efetivos

#### Scenario: Fora da faixa
- **WHEN** alguém cria uma operação com `timeoutSeconds` 31 e `responseMaxCharacters` 999
- **THEN** a resposta é `400` nos dois campos

#### Scenario: PUT sem o limite volta a herdar
- **WHEN** alguém edita uma operação com `timeoutSeconds` 10 sem enviar `timeoutSeconds`
- **THEN** a operação passa a devolver `timeoutSeconds` nulo

### Requirement: Parâmetros
Cada parâmetro SHALL ter `name`, `location` (`Path`, `Query` ou `Header`), `type` (`String`,
`Integer`, `Number` ou `Boolean`), `source` (`Model` ou `Fixed`), `required` e `description`
opcional, gravados em `jsonb` na linha da operação, com os enums pelo nome do membro. O nome SHALL
casar com `^[A-Za-z0-9_.-]{1,64}$` e SHALL ser único na operação (sem caixa entre headers). Com
body, nenhum parâmetro SHALL se chamar `body`. Todo `{x}` do path SHALL ter parâmetro `Path` com o
mesmo nome, e todo parâmetro `Path` SHALL ter o seu `{x}`. Parâmetro de path SHALL ser obrigatório:
`required` falso num parâmetro de path SHALL responder `400`. Um parâmetro `Fixed` SHALL ter
`fixedValue` não vazio, compatível com o tipo (inteiro e número pela cultura invariante, booleano
`true` ou `false`), e é gravado com `required` verdadeiro. Os erros SHALL usar a chave
`parameters[i].<campo>`, e nenhuma mensagem SHALL citar o valor fixo.

#### Scenario: Variável sem parâmetro
- **WHEN** alguém cria uma operação com path `/pedidos/{id}` sem parâmetro de path `id`
- **THEN** a resposta é `400`, e a mensagem cita `id`

#### Scenario: Parâmetro de path sem variável
- **WHEN** alguém cria uma operação com path `/pedidos` e um parâmetro de path `id`
- **THEN** a resposta é `400` em `parameters[0].name`

#### Scenario: Path opcional recusado
- **WHEN** alguém cria uma operação com um parâmetro de path com `required` falso
- **THEN** a resposta é `400` em `parameters[0].required`

#### Scenario: Nomes repetidos
- **WHEN** alguém cria uma operação com um parâmetro de query `canal` e um de header `canal`, e outra
  com os headers `X-Canal` e `x-canal`
- **THEN** as duas respondem `400`

#### Scenario: Valor fixo fora do tipo
- **WHEN** alguém cria uma operação com um parâmetro fixo `Integer` de valor `dez`
- **THEN** a resposta é `400` em `parameters[0].fixedValue`, sem o texto `dez` na resposta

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

### Requirement: Valor fixo sem quebra de linha nem controle
O valor fixo de um header SHALL ter só ASCII visível ou espaço (`0x20`–`0x7E`), pela mesma regra da
credencial (#167). O valor fixo de path e de query SHALL NOT ter caractere de controle; fora do
ASCII é aceito. A recusa SHALL ser `400` em `parameters[i].fixedValue`, sem o valor na mensagem.

#### Scenario: CR/LF no header fixo
- **WHEN** alguém cria uma operação com um header fixo de valor `a\r\nHost: evil.test`
- **THEN** a resposta é `400` em `parameters[0].fixedValue`

#### Scenario: Controle na query fixa e texto acentuado aceito
- **WHEN** alguém cria uma operação com uma query fixa de valor com `\u0000`, e outra com a query
  fixa `São Paulo`
- **THEN** a primeira responde `400`, e a segunda é gravada

### Requirement: Valor fixo secreto
Um parâmetro `Fixed` SHALL poder ser marcado `secret`. O valor secreto SHALL ser cifrado com a
cifra da credencial da Ferramenta (`IHttpToolCredentialCipher`, chave
`HttpTools:CredentialEncryptionKey`) e gravado só cifrado. Nenhuma resposta SHALL devolver o valor
secreto, em claro ou cifrado: o parâmetro volta com `secret` verdadeiro e `fixedValue` nulo. Na
edição, um parâmetro secreto sem `fixedValue` SHALL manter o valor do parâmetro gravado com o mesmo
`location` e o mesmo `name`, se ele também era fixo e secreto; sem esse par, SHALL responder `400`
em `parameters[i].fixedValue`. O valor secreto SHALL NOT aparecer em prévia, log nem mensagem de
erro.

#### Scenario: Sentinela
- **WHEN** um valor secreto com a marca `sentinela-343` é usado no cadastro, na edição com e sem
  manter, nas duas prévias e em respostas `400` de validação da mesma operação
- **THEN** nenhuma resposta, nenhuma linha de log capturada e nenhuma mensagem contém a marca, em
  claro ou cifrada

#### Scenario: Manter o secreto na edição
- **WHEN** alguém edita uma operação mudando a descrição e reenviando o parâmetro secreto `api_key`
  de query sem `fixedValue`
- **THEN** a edição é gravada, e o valor cifrado gravado continua o mesmo

#### Scenario: Secreto renomeado exige o valor
- **WHEN** alguém edita uma operação renomeando o parâmetro secreto `api_key` para `key`, sem
  `fixedValue`
- **THEN** a resposta é `400` em `parameters[0].fixedValue`, e nada é gravado

### Requirement: Valor fixo secreto na troca da URL base
Na edição da Ferramenta (`PUT /http-tools/{id}`), o valor fixo secreto das operações SHALL seguir a
regra que prende a credencial ao destino, decidida em `OutboundCredentialBinding`: o destino do
segredo é a URL base, comparada pelo mesmo `OutboundCredentialBinding.Differs`, e manter o segredo
com a URL base trocada SHALL ser só do Admin pelo papel gravado, a exceção da #324. Com a URL base
trocada pelo Admin, os valores secretos SHALL ser mantidos, e o `apps/api` SHALL registrar em log,
com nível `Information` e o evento 3302, o id da Ferramenta, o id do Admin, a origem (esquema, host
e porta) anterior e a nova, e a quantidade de valores secretos mantidos, só quando houver ao menos
um. O log SHALL NOT conter caminho, query, nome nem valor de parâmetro. A troca da URL de token ou
do client id do OAuth SHALL NOT afetar os valores secretos. Uma troca da URL base que chegue ao
handler sem ser do Admin SHALL falhar sem gravar nada, e SHALL NOT manter nem limpar o segredo em
silêncio.

#### Scenario: Admin troca a URL base com segredo gravado
- **WHEN** o Admin troca a URL base de uma Ferramenta que tem uma operação com valor secreto de
  marca `sentinela-343`, sem informar credencial
- **THEN** a resposta é `200`, o valor cifrado gravado do segredo continua o mesmo, o evento 3302 é
  registrado com as duas origens e a quantidade 1, e nem a resposta nem nenhuma linha de log contém a
  marca, em claro ou cifrada

#### Scenario: Admin troca a URL base mantendo a credencial e o segredo no mesmo pedido
- **WHEN** o Admin troca a URL base de uma Ferramenta `BearerToken` com uma operação com valor
  secreto, deixando a credencial em branco
- **THEN** a resposta é `200`, a credencial salva e o valor cifrado do segredo continuam os mesmos, e
  os eventos 3300 e 3302 são registrados uma vez cada

#### Scenario: Admin troca a URL base informando credencial nova
- **WHEN** o Admin troca a URL base dessa Ferramenta informando uma credencial nova no mesmo pedido
- **THEN** a resposta é `200`, a credencial passa a ser a nova, sem o evento 3300, e o valor cifrado
  do segredo continua o mesmo, com o evento 3302

#### Scenario: URL de token e client id não afetam o segredo
- **WHEN** o Admin troca a URL de token e o client id de uma Ferramenta OAuth com uma operação com
  valor secreto, sem trocar a URL base
- **THEN** a resposta é `200`, o valor cifrado do segredo continua o mesmo, o evento 3301 é
  registrado e o 3302 não

#### Scenario: Operador não troca a URL base
- **WHEN** o Operador tenta trocar a URL base dessa Ferramenta
- **THEN** a resposta é `403`, e a Ferramenta e o segredo não mudam

#### Scenario: Sem segredo, sem log
- **WHEN** o Admin troca a URL base de uma Ferramenta sem nenhum valor secreto
- **THEN** o evento 3302 não é registrado

#### Scenario: A regra nos dois ramos
- **WHEN** `OutboundCredentialBinding.KeepsFixedSecrets` é chamada com a URL base trocada, com e sem a
  política de manter, e com a URL base igual
- **THEN** ela mantém com a política, não mantém sem ela, e mantém com a URL igual

### Requirement: Body em JSON Schema, no subconjunto do editor
O body SHALL ser aceito só em `POST`, `PUT` e `PATCH`, opcional neles; em `GET`, SHALL responder
`400` em `body`. Ele SHALL ser um JSON Schema guardado como veio, desde que esteja no subconjunto:
raiz `object` com ao menos uma propriedade; em cada nó, só `type`, `description`, `properties`,
`required`, `items`, `enum`, `minimum` e `maxLength`; `type` um de `string`, `integer`, `number`,
`boolean`, `object` e `array`; `properties` e `required` só em `object`, com `required` listando
propriedades existentes; `items` só em `array`, e só `string` ou `object`; `enum` só em `string`,
lista não vazia de textos únicos; `minimum` só em `integer` e `number`; `maxLength` só em `string`,
inteiro não negativo; nomes de propriedade pela regra do nome de parâmetro; até 5 níveis de `object`
e 100 propriedades. Fora disso, SHALL responder `400` em `body` com o caminho do nó e o motivo.

#### Scenario: Palavra-chave fora do subconjunto
- **WHEN** alguém cria uma operação com um campo `string` do body com `pattern`
- **THEN** a resposta é `400` em `body`, e a mensagem cita o caminho do campo e `pattern`

#### Scenario: Array de número recusado
- **WHEN** alguém cria uma operação com um campo `array` cujo `items` é `{"type": "integer"}`
- **THEN** a resposta é `400` em `body`

#### Scenario: Body em GET
- **WHEN** alguém cria uma operação `GET` com body
- **THEN** a resposta é `400` em `body`

#### Scenario: Body do editor aceito
- **WHEN** alguém cria uma operação `POST` com um body que tem `string` com `maxLength`, `integer`
  com `minimum`, `enum`, `boolean`, `object` aninhado, array de objeto e array de string, com
  descrições
- **THEN** a operação é gravada, e o `GET` devolve o body igual ao enviado

#### Scenario: A ordem das chaves do body sobrevive à ida e volta
- **WHEN** alguém salva uma operação com um body cujas chaves, em todos os níveis, estão fora da
  ordem alfabética e fora da ordem do `jsonb`, e depois o lê pelo texto da coluna, pelo `GET` e pela
  prévia salva, cada um em requisição nova
- **THEN** a coluna e o `GET` têm as chaves na ordem enviada, e a função da prévia é igual, chave a
  chave e na mesma ordem, à função esperada do caso de ouro

### Requirement: Restrição do schema não é garantia
As restrições `minimum` e `maxLength` do schema SHALL NOT ser tratadas como garantia de que o modelo
as respeita: o adaptador da Anthropic as move para a descrição e o Gemini descarta o `maxLength`.
A execução da operação (#345) SHALL conferir os argumentos do modelo contra o schema antes de montar
a requisição. Nenhum texto desta capacidade SHALL afirmar que o modelo respeita a restrição.

#### Scenario: Texto sem promessa
- **WHEN** os arquivos novos desta capacidade são varridos por "garant" e "respeit" junto de
  "minimum" ou "maxLength"
- **THEN** nenhuma ocorrência afirma que o modelo respeita a restrição

### Requirement: Projeção da operação na função do modelo, em libs/HttpToolContract
A definição da função que o modelo recebe SHALL ser produzida por uma função pura de
`libs/HttpToolContract`, sem rede, que recebe a operação (salva ou rascunho) sem nenhum valor fixo
e devolve `name`, `description` e `parameters`. `parameters` SHALL ser `{"type": "object",
"properties", "required", "additionalProperties": false}`, com só os parâmetros preenchidos pelo
modelo, na ordem cadastrada, path, query e header lado a lado no topo, cada um com `type` em
minúsculas e `description` quando houver; `required` com os de path e os obrigatórios, mais `body`
quando há body, sempre presente; o body sob `properties.body`, como guardado, com
`additionalProperties: false` acrescentado a todo `object`. A projeção SHALL NOT emitir `$schema`,
valor fixo nem a descrição da Ferramenta. A execução (#345) SHALL usar a mesma função.

#### Scenario: Casos de ouro
- **WHEN** os casos de ouro de `libs/HttpToolContract.Tests/Golden` são projetados: só parâmetros
  do modelo; fixos excluídos; path, query e header no topo; body aninhado com objeto dentro de
  array; confirmação na descrição; sem body; sem parâmetro do modelo
- **THEN** cada saída serializada é igual, texto a texto, à saída esperada do caso

#### Scenario: Valor fixo nunca no schema
- **WHEN** uma operação com um header fixo e uma query fixa secreta é projetada
- **THEN** nenhum dos dois nomes aparece em `parameters`

### Requirement: Prévia "O que o agente vê"
O `apps/api` SHALL servir a prévia da operação salva (`GET
/http-tools/{id}/operations/{operationId}/preview`) e do rascunho (`POST
/http-tools/{id}/operations/preview`, com o corpo e a validação do cadastro, sem conferir os índices
únicos e sem gravar). A resposta SHALL ter `function`, igual à saída da projeção de
`libs/HttpToolContract`, e `request`, com o verbo, a URL montada pela junção (com as variáveis do
path), os valores fixos com nome, lugar, valor e `secret`, e os limites efetivos. O valor fixo
secreto SHALL ser a máscara fixa `********`, que não depende do valor. A prévia SHALL NOT decifrar
valor secreto, e SHALL NOT incluir a descrição nem a autenticação da Ferramenta.

#### Scenario: Prévia igual à lib
- **WHEN** a prévia de uma operação salva é pedida
- **THEN** `function` é igual, texto a texto, ao resultado da projeção da lib chamada direto com a
  mesma operação

#### Scenario: O que fica no servidor
- **WHEN** a prévia de uma operação com um header fixo `X-Canal: whatsapp` e uma query fixa secreta
  é pedida, numa Ferramenta com URL base `https://api.test/v1?tenant=a`
- **THEN** `request.url` começa com `https://api.test/v1/` e termina com `?tenant=a`, o header fixo
  aparece com o valor, e a query secreta aparece com `********`

#### Scenario: Descrição da Ferramenta fora
- **WHEN** a prévia de uma operação de uma Ferramenta com descrição `descricao-so-do-operador` é
  pedida
- **THEN** o texto `descricao-so-do-operador` não aparece na resposta

#### Scenario: Rascunho inválido
- **WHEN** alguém pede a prévia de um rascunho com path `//evil.test`
- **THEN** a resposta é `400` em `path`, e nada é gravado

### Requirement: Exclusão real da operação
`DELETE /http-tools/{id}/operations/{operationId}` SHALL apagar a operação e responder `204`,
liberando o verbo e path e o nome da função para outra operação. A execução de operações (#345)
SHALL registrar a chamada pelo nome da função e pela Ferramenta, e SHALL NOT registrá-la por
referência ao id da operação, que é a condição da exclusão real. A exclusão SHALL apagar, pela FK em
`Cascade`, os vínculos de todos os agentes com a operação (`agent-http-tool-binding`), sem recusa por
haver agente vinculado e sem mexer nos outros vínculos desses agentes.

#### Scenario: Excluir libera o nome
- **WHEN** alguém exclui uma operação e cria outra com o mesmo verbo, path e nome de função
- **THEN** a exclusão responde `204` e a criação, `201`

#### Scenario: Excluir operação inexistente
- **WHEN** alguém exclui uma operação que não existe
- **THEN** a resposta é `404`

#### Scenario: Excluir operação vinculada
- **WHEN** alguém exclui uma operação vinculada a um agente
- **THEN** a resposta é `204`, e o agente perde só o vínculo com ela

### Requirement: Edição da operação recusa o renomeio que colide num agente
`PUT /http-tools/{id}/operations/{operationId}` SHALL recusar com `400` em `functionName`, sem gravar
nada, o `functionName` novo que colida, em algum agente que tem a operação vinculada, com a função de
outra Ferramenta vinculada a ele. A regra, a comparação e a mensagem são as de
`agent-http-tool-binding` ("Renomear função vinculada que passaria a colidir é recusado"). A criação
de operação SHALL NOT conferir colisão: operação nova não tem vínculo.

#### Scenario: Renomeio recusado mantém a operação
- **WHEN** alguém renomeia uma operação vinculada para o nome de função de outra Ferramenta do mesmo
  agente
- **THEN** a resposta é `400` em `functionName`, e `GET` da operação devolve o nome antigo

#### Scenario: Criar operação com nome de outra Ferramenta do agente
- **WHEN** alguém cria em `A` a operação `criar_pedido`, e um agente tem vinculadas operações de `A` e
  `criar_pedido` de `B`
- **THEN** a criação responde `201`, e o agente não ganha a operação nova


## Context

A #340 decidiu cadastrar APIs REST como **Ferramentas** e entregá-las aos agentes como funções.
A #342 (`587c785`, PR #360) criou o catálogo `HttpTool` no `apps/api`. Esta change é a fatia 2:
as **operações** da Ferramenta (`HttpToolOperation`; na tela, "Endpoint"; para o modelo,
"Função") e a projeção de cada uma na função que o modelo recebe.

O que a #342 deixou como herança (comentário de pós-merge na #343 e D6 do design arquivado em
`openspec/changes/archive/2026-12-07-catalogo-de-ferramentas/design.md`):

- **Exclusão da operação, releitura do V8 da #340.** A operação não é conteúdo sem referência (o
  vínculo da #344 vai apontar para ela), mas retém recurso exclusivo: os índices únicos
  `(HttpToolId, Method, PathTemplate)` e `(HttpToolId, FunctionName)`. Recomendação: exclusão
  real, com os vínculos pela cascata, **condicionada** a a #345 registrar a chamada pelo nome da
  função e pela Ferramenta, nunca pelo id da operação. FK da operação para a Ferramenta em
  `Restrict`.
- A descrição da Ferramenta é só do operador e fica **fora** da prévia.
- A URL base aceita query; a junção com o path da operação é decisão desta change.
- Uma Ferramenta inativa continua editável e com as operações gravadas; quem as ignora é a #345.

Estado lido em `587c785`:

| o quê | onde | observação |
|---|---|---|
| Ferramenta | `apps/api/src/Buteco.Api/HttpTools/` | entidade, endpoints, cifra `IHttpToolCredentialCipher` com a chave `HttpTools:CredentialEncryptionKey` (checagem de boot) |
| regras do nome de header | `OutboundAuth/OutboundAuthHeaderRules.cs` | `ValidateHeaderName(name, reserveMcpPrefix)`: token HTTP (RFC 9110), o critério do .NET (`TryAddWithoutValidation`, que recusa header de conteúdo), lista reservada (`Accept`, `Last-Event-ID`, `Host`, `Connection`, `Keep-Alive`, `Proxy-Connection`, `Transfer-Encoding`, `TE`, `Trailer`, `Upgrade`, `Expect`), com mensagem que fala de "credencial" |
| regra do valor no header (#167) | `OutboundAuthHeaderRules.HasOnlyHeaderSafeCharacters` | só `0x20`–`0x7E` |
| formato da URL base | `libs/OutboundDestinations/McpUrlRules.IsAccepted` | URI absoluta http(s), sem userinfo; **aceita query e fragmento** |
| nome de tool exposto ao modelo | `apps/workers/.../Mcp/ToolNameSanitizer.cs` | `[A-Za-z0-9_-]`, primeiro caractere letra ou `_` (senão prefixa `_`), até 64; fonte: `FunctionObject.name` da OpenAI |
| dedupe de nomes | `ToolNameDeduplicator` | `StringComparer.Ordinal` |
| clientes de LLM no worker | `Agents/ChatClientResolver.cs` | OpenAI Chat Completions (`GetChatClient().AsIChatClient()`), `Anthropic` 12.39.0 `AsIChatClient`, `Google.GenAI` 1.15.0 `AsIChatClient`; nenhum liga o modo strict |
| conflito de índice único | `ExternalApplications/ExternalApplicationFields.cs` | `409` `problem+json` pelo nome do índice (`PostgresErrorCodes.UniqueViolation`) |
| registro de chamada de tool | `AppDbContext` | nenhuma tabela registra chamada de tool MCP por FK; `provider_calls` é por tarefa |
| libs | `libs/ProviderCatalog`, `libs/OutboundDestinations` | referenciadas por `ProjectReference`; copiadas nos `Dockerfile` do `apps/api`, do `apps/workers` e do `deploy/migrate` |
| protótipo aprovado | Artifact "Buteco — Ferramentas de API (protótipo)", versão `1796577099-cdf4`, board 4 "Editor de endpoint" | o editor do body gera `string`, `integer`, `number`, `boolean`, `enum` (em string), `object`, `array<object>`, `array<string>`; restrição: `enum` por vírgula, `minimum` em integer e number, `maxLength` em string; `description` por campo; body aninhado em `body`, sempre em `required` |

### Verificações (convenção 6)

- **V1. R6, fonte primária de cada provedor e código dos adaptadores nas versões em uso**
  (lidos em 07/12/2026; commits citados):
  - **OpenAI** (Chat Completions, sem strict): `parameters` é "described as a JSON Schema object"
    (especificação `openai/openai-openapi` 2.3.0, `FunctionParameters`); sem lista de palavras-chave
    proibidas; o modo sem strict é "best-effort". O adaptador `Microsoft.Extensions.AI.OpenAI`
    10.8.1 reescreve só a raiz (`ToolJson`, `OpenAIClientExtensions.cs` L316–333): preenche `type`,
    `properties` e `required` ausentes e acrescenta `additionalProperties: false`; os sub-schemas
    passam intactos.
  - **OpenAI strict** (não usado hoje; guia "Structured Outputs", "Supported schemas"): exige
    `additionalProperties: false` em todo object e todo campo em `required`, com o opcional como
    união com `null`; aceita `enum`, `minimum`, `maximum`, `maxItems`; `minLength` e `maxLength` não
    aparecem na lista de suportados (não verificado se são recusados); até 10 níveis e 5.000
    propriedades. Com strict, o adaptador M.E.AI move `minimum`, `maxLength` e afins para
    `description` e põe todos os campos em `required` **sem** acrescentar o `null`.
  - **Anthropic** (`input_schema`, "JSON schema (draft 2020-12)"): sem lista de restrições fora do
    strict. Mas o adaptador `Anthropic` 12.39.0 (`AnthropicClientExtensions.cs` L124–288) **sempre**
    transforma o schema por lista de permitidos (`type`, `description`, `enum`, `properties`,
    `required`, `additionalProperties`, `items`, `minItems` 0 ou 1, e poucos outros): `minimum` e
    `maxLength` saem do schema e são acrescentados à `description`; `additionalProperties: false` é
    acrescentado.
  - **Gemini**: o adaptador `Google.GenAI` 1.15.0 preenche `ParametersJsonSchema`
    (`GoogleGenAIChatClient.cs` L279–286) e repassa o JSON sem transformação (`Models.cs`). Não há
    lista de palavras-chave específica do `parametersJsonSchema`; a mais próxima é a do structured
    output, que aceita `enum`, `minimum`, `required`, `items`, `description` e
    `additionalProperties`, e diz que `minLength` e `maxLength` "are not enforced … the API
    automatically strips and ignores them".

  - **Nome de propriedade**: nenhum dos três documenta padrão para as chaves de `properties`
    (Anthropic: `properties` é "map"; OpenAI: só o limite somado de 120.000 caracteres no strict;
    Gemini: "Parameter names are case sensitive"); os três adaptadores mantêm as chaves como chegam.

  **Conclusão:** os construtos do subconjunto (tipos, `object` aninhado, arrays, `enum`,
  `description`, `required`) passam pelos três caminhos. **As duas restrições não chegam garantidas
  ao modelo:** `minimum` e `maxLength` viram texto na descrição pelo adaptador da Anthropic, e o
  Gemini descarta `maxLength`. O que isso muda está no D7.
- **V2.** Nenhum código lê o passado por uma operação (ela não existe), e nenhuma tabela do
  `apps/api` registra chamada de tool por FK para o cadastro da tool. A condição da exclusão real
  depende só da #345 (D10).
- **V3.** `McpUrlRules.IsAccepted` aceita URL base com query **e com fragmento**
  (`Uri.TryCreate`). A junção (D3) precisa dizer o que acontece com os dois.

## Goals / Non-Goals

**Goals:**

- Uma operação com parâmetros de path, query e header e com body é cadastrada, editada e
  excluída pela API, por Admin ou Operador, dentro de uma Ferramenta existente.
- Nenhum path cadastrado troca o host da URL base (R1); os casos de nome e path inválidos
  respondem `400`.
- O valor fixo secreto nunca aparece em resposta, prévia, log nem mensagem de erro.
- A prévia devolve o JSON exato da função, pela mesma função pura que a #345 vai usar.

**Non-Goals:**

- Vínculo com agente (#344), execução e o espelho da operação no `apps/workers` (#345), "Testar"
  (#346), telas (#348), importação de OpenAPI (fase 2; o modelo de dados a comporta).
- Argumentos → requisição e resposta → texto para o modelo: nascem na #345, com consumidor
  (convenção 25). A lib desta change tem só a projeção.
- Validar no `apps/api` os argumentos que o modelo vai mandar: é da #345 (D7).
- O modo strict da OpenAI: o worker não o liga; a projeção é a do modo sem strict (D7).

## Decisions

### D1. A entidade e os campos

`HttpToolOperation` em `apps/api/src/Buteco.Api/HttpTools/Entities/`, tabela
`http_tool_operations`:

| campo | fio | regra |
|---|---|---|
| `Id` | `id` | |
| `HttpToolId` | `httpToolId` | FK para `http_tools`, **`Restrict`** (herança da #342) |
| `Method` | `method` | `GET`, `POST`, `PUT` ou `PATCH`, gravado e devolvido em maiúsculas; a entrada aceita qualquer caixa |
| `PathTemplate` | `path` | D3 |
| `FunctionName` | `functionName` | D4 |
| `FunctionDescription` | `functionDescription` | obrigatória, não vazia depois de aparar; gravada aparada |
| `AskConfirmation` | `askConfirmation` | booleano, padrão `false` (V6; D8) |
| `TimeoutSeconds` | `timeoutSeconds` | opcional; 1 a 30 |
| `ResponseMaxCharacters` | `responseMaxCharacters` | opcional; 1.000 a 20.000 |
| `Parameters` | `parameters` | `jsonb`, lista; D5 |
| `BodySchema` | `body` | `jsonb`, nulo quando não há body; D7 |
| `CreatedAt`, `UpdatedAt` | idem | |

- **Limites**: as faixas e as mensagens são as da Ferramenta (`HttpToolRules`, #342), com o texto
  dizendo "da operação". Nulo quer dizer "vale o da Ferramenta", e a resposta devolve o nulo (a
  tela da #348 mostra o herdado lendo a Ferramenta). **No `PUT` da operação, ausente é nulo**, e
  não "mantém o gravado" como no `PUT` da Ferramenta: a operação é sempre enviada inteira pelo
  editor, e não haveria outro jeito de voltar a herdar.
- **Índices únicos**: `(HttpToolId, Method, PathTemplate)` e `(HttpToolId, FunctionName)`,
  comparação do Postgres (sensível a caixa), a mesma do `ToolNameDeduplicator` (`Ordinal`). Violação:
  `409` `problem+json` com o título que nomeia o campo, no molde de
  `ExternalApplicationFields.IsNameUniqueViolation` (pelo nome do índice). O path entra no índice
  como foi gravado: `/pedidos/{id}` e `/pedidos/{pedidoId}` são linhas distintas (trade-off nos
  Riscos).
- **`Method` como texto**, e não `HasConversion<string>()` de um enum com membros `Get`/`Post`: o
  valor gravado é o mesmo do fio e o mesmo que vai na requisição da #345; o enum do código tem o
  conversor explícito.
- **Mensagem do verbo recusado**: "O verbo precisa ser GET, POST, PUT ou PATCH." Sem "por
  segurança" nem nada que apresente a ausência do `DELETE` como garantia (D4 da #340, convenção
  13): `POST`, `PUT` e `PATCH` também alteram e apagam dados. O mesmo vale para comentários no
  código e para a spec.

**Alternativa recusada:** tabelas filhas para parâmetros e campos do body. O D6 da #340 decidiu
`jsonb`, e nada consulta parâmetro isolado (convenção 2: tabela quando há FK ou consulta
relacional).

### D2. Rotas e papéis

| rota | papéis |
|---|---|
| `GET /http-tools/{id:guid}/operations` | A O L |
| `GET /http-tools/{id:guid}/operations/{operationId:guid}` | A O L |
| `GET /http-tools/{id:guid}/operations/{operationId:guid}/preview` | A O L |
| `POST /http-tools/{id:guid}/operations` | A O |
| `PUT /http-tools/{id:guid}/operations/{operationId:guid}` | A O |
| `DELETE /http-tools/{id:guid}/operations/{operationId:guid}` | A O |
| `POST /http-tools/{id:guid}/operations/preview` | A O |

- **O Operador cria, edita e exclui** (V2 da #340): o destino é a URL base, que só o Admin
  aprova; o path relativo (D3) é o que mantém o Operador dentro do host aprovado. Por isso nenhuma
  rota de operação relê o papel gravado: a decisão de destino não passa por elas.
- **A prévia do rascunho é `POST` e fica com A O**: é parte da edição, recebe a operação não salva
  no corpo, não grava nada. O Leitor vê a prévia da operação salva (`GET`).
- `operationId` de outra Ferramenta: `404`, como operação inexistente. Ferramenta inexistente:
  `404`.
- **Ferramenta inativa**: todas as rotas funcionam (herança da #342). Quem ignora a operação de
  Ferramenta inativa é a #345.
- **Lista**: ordena por `CreatedAt` e desempata por `Id` (`api-response-ordering`).
- As linhas entram na `RoleRoutes`; a checagem de boot (`RouteDeclarationValidation`) e o guarda da
  matriz (`RoleMatrixTests`) já existem. A lista de endpoints do host em
  `FederatedClientWithoutProviderTests` ganha as rotas (achado da #342 no fechamento). O prefixo
  `/http-tools` já é encaminhado pelo nginx do stack.

### D3. O path e a junção com a URL base (R1)

**Regra do path**, aplicada ao texto recebido, sem aparar o meio (as pontas são aparadas com a
lista de `McpUrlRules.TrimEdges`, como a URL base):

1. começa com `/` e não começa com `//`;
2. só caracteres ASCII do conjunto: letras, dígitos, `- . _ ~ ! $ & ' ( ) * + , ; = :`, a barra
   `/`, e `{` `}` só como delimitador de variável;
3. fora do conjunto, recusados com mensagem própria, para o operador entender: `%` (fecha toda forma
   codificada, inclusive `%2F`, `%5C`, `%40`, `%2e%2e`), `\`, `@`, `?`, `#`, espaço e controle, e
   qualquer caractere fora do ASCII (fecha os equivalentes Unicode, como `／` e `＠`);
4. sem segmento vazio (`//` em qualquer ponto, o que também fecha `://`) e sem segmento `.` ou
   `..`. **Só o segmento inteiro** (o texto entre duas barras, ou depois da última) é comparado com
   `.` e `..`: o ponto dentro de um segmento é aceito. `/pedidos.json`, `/v1.2/clientes`,
   `/.well-known/config` e `/arquivos/{nome}.tar.gz` são aceitos; `/.`, `/..`, `/a/.`, `/a/..`,
   `/./a` e `/a/../b` são recusados. Casos de teste em `HttpToolPathRulesTests`, nos dois sentidos;
5. variável `{nome}`: nome pela regra do nome de parâmetro (D5), sem chave aninhada, sem chave solta,
   sem o mesmo nome duas vezes; pode ocupar o segmento inteiro ou parte dele (`/arquivos/{nome}.json`).

**Por que lista de permitidos, e não de proibidos:** a lista do pedido ("sem `://`, `//`, `\`, `@`
nem forma codificada disso") é a dos ataques conhecidos; o conjunto permitido fecha também os que
não estão nela. O custo: um path com caractere codificado literal (`/a%20b`) não pode ser
cadastrado. É raro em template de API REST e fica registrado.

**Por que `..` também**, se ele não troca o host: com a URL base `https://api.test/v1`, o path
`/../admin` sai de `/v1`. O host é o critério da V2, mas o prefixo do path da URL base também foi
escolhido pelo Admin, e recusar o segmento custa nada.

**Junção** (decisão pedida pela herança da #342):

- da URL base, saem o esquema, o host, a porta, o path e a query; **o fragmento é descartado** (o
  HTTP não o envia);
- o path final é o path da URL base **sem as barras finais**, seguido do path da operação, que
  sempre começa com uma barra só (regras 1 e 4). Por isso a junção **nunca cria `//`**: a barra
  entre os dois vem só do path da operação. Casos de teste, com o resultado exato:

  | URL base | path | URL montada |
  |---|---|---|
  | `https://api.test` (sem path) | `/pedidos` | `https://api.test/pedidos` |
  | `https://api.test/` | `/pedidos` | `https://api.test/pedidos` |
  | `https://api.test/v1` | `/pedidos/{id}` | `https://api.test/v1/pedidos/{id}` |
  | `https://api.test/v1/` | `/pedidos/{id}` | `https://api.test/v1/pedidos/{id}` |
  | `https://api.test?tenant=a` | `/pedidos` | `https://api.test/pedidos?tenant=a` |
  | `https://api.test/v1/?tenant=a#topo` | `/pedidos` | `https://api.test/v1/pedidos?tenant=a` |
  | `https://api.test:8443/v1` | `/` | `https://api.test:8443/v1/` |

  E, sobre toda a lista de casos aceitos da prova do R1, a parte do path montado que vem depois do
  path da URL base não contém `//`;
- **é concatenação, não a resolução de referência da RFC 3986**: resolver `/pedidos` contra
  `https://api.test/v1` descartaria o `/v1` inteiro, e com base sem barra final (`.../v1`) mesmo um
  path relativo trocaria o último segmento. Nenhum dos dois é o que o Admin quis ao escrever a URL
  base;
- **a query da URL base é mantida como está**, antes de tudo; os parâmetros de query da operação
  são acrescentados depois dela pela #345. Nome repetido entre a query da URL base e um parâmetro de
  query não é recusado aqui: a URL base pode mudar depois, e a checagem seria só no cadastro.

**Onde mora a junção:** no `apps/api` (`HttpTools/Operations/HttpToolOperationUrl.cs`), com dois
consumidores nesta change: a URL da prévia (D9) e os testes do R1. Ela não vai para a lib agora
porque a lib desta change tem só a projeção, por pedido do dono; **a #345 a move para
`libs/HttpToolContract`** quando montar a requisição, e a prévia passa a usar a da lib (registrado
no comentário de pós-merge da #345). Até lá há uma junção só, no `apps/api`.

**Prova (R1):** casos adversariais na validação, cada um recusado com `400` no campo `path`:
`..`, `/a/../b`, `/./a`, `/%2e%2e/a`, `/a%2Fb`, `/..%2f`, `//evil.test/a`, `/@evil.test`,
`/a@evil.test`, `\evil.test`, `/a\b`, `/a／b`, `/ａdmin`, `http://evil.test/a`, `/a?b=1`, `/a#b`,
`/a b`, `/a\r\nHost: evil.test`, e um path sem `/` inicial. E, para **todo** path aceito de uma
lista de casos válidos (inclusive com `:`, `;`, `=`, `{x}.json`, `/pedidos.json` e
`/v1.2/clientes`), combinado com URLs base sem path, com `/v1`, com e sem barra final, com query e
com fragmento, o host e a porta da URL montada são iguais aos da URL base,
e o path montado começa com o path da URL base. Os hosts dos casos são `.test` ou `.invalid`. O
teste com servidor falso registrando o path bruto da requisição é da #345.

### D4. O nome da função (V3)

- `^[A-Za-z_][A-Za-z0-9_-]{0,63}$` e sem `__` em nenhum ponto.
- **O primeiro caractere** (letra ou `_`) não estava na lista do pedido, mas está nas "regras de
  tamanho e caractere de `ToolNameSanitizer`" que a #343 cita: o sanitizador prefixa `_` a um nome
  que começa com dígito ou `-`. Sem a regra, `1_pedido` seria cadastrado e o modelo receberia
  `_1_pedido`, e a prévia mentiria.
- **`__` proibido** elimina por construção a colisão com tool MCP (o worker compõe
  `servidor__tool`).
- **`search_` e `delegate_to_` são permitidos** (decisão do dono na #343, não recolocada): a
  colisão com conhecimento ou delegação é do `ToolNameDeduplicator`, que pelo D2 da #340 renomeia a
  função da Ferramenta.
- O nome não é aparado: espaço em qualquer ponto já é recusado pelo conjunto de caracteres.

### D5. Parâmetros

Lista em `jsonb` na linha da operação. Cada parâmetro:

| campo | fio | regra |
|---|---|---|
| nome | `name` | `^[A-Za-z0-9_.-]{1,64}$` (abaixo) |
| onde | `location` | `Path`, `Query` ou `Header` |
| tipo | `type` | `String`, `Integer`, `Number` ou `Boolean` |
| quem preenche | `source` | `Model` ou `Fixed` |
| obrigatório | `required` | booleano; sempre `true` no path; ignorado e gravado `true` no fixo |
| descrição | `description` | opcional; vai ao modelo só no parâmetro do modelo |
| valor fixo | `fixedValue` | só no `Fixed`; obrigatório e não vazio; nunca devolvido quando secreto |
| secreto | `secret` | só no `Fixed`; D6 |

Os enums vão pelo **nome do membro**, como `authType` na #342 (o que o worker lê pelo conversor
tolerante, #345).

**Regras de consistência:**

- **nome**: letras ASCII, dígitos, `_`, `.` e `-`, até 64. O nome do parâmetro do modelo é chave
  de `properties` no schema, e o nome do header é token HTTP. **Nenhum dos três provedores documenta
  padrão para chave de `properties`** (V1: só o nome da tool tem regex documentada), e nenhum dos três
  adaptadores reescreve as chaves. O conjunto é escolha conservadora desta change: cabe no token HTTP
  e no padrão do nome de tool dos provedores, e pode ser alargado depois sem migrar nada. Nome de
  query com colchete (`filter[status]`) fica de fora, registrado.
- **nome único na operação**, sensível a caixa, exceto entre headers, comparados sem caixa (como o
  HTTP); com body, nenhum parâmetro se chama `body` (é a chave do body no schema, D8);
- **path**: todo `{x}` do path tem parâmetro `Path` com o mesmo nome, e todo parâmetro `Path` tem
  o seu `{x}`; parâmetro de path é sempre obrigatório (`required: false` num path é recusado, e não
  corrigido em silêncio);
- **header** (R3): o nome passa pelas regras 1 e 2 do `OutboundAuthHeaderRules` (token HTTP e o
  critério do .NET, que já recusa `Content-Length` e os outros headers de conteúdo) e pela lista
  reservada de lá, **mais** `Authorization`, `Proxy-Authorization`, `Cookie` e, quando a Ferramenta
  é `CustomHeader`, o `AuthHeaderName` dela. Um caso de teste por header do R3.
  - **Reaproveitamento**: `OutboundAuthHeaderRules` passa a expor as regras 1 e 2 e a lista
    reservada como membros próprios (`ValidateHeaderNameFormat`, `IsReservedHeaderName`), e
    `ValidateHeaderName` passa a chamá-los, **sem mudar nenhuma mensagem nem resultado** da
    credencial. A mensagem do header reservado na operação é própria ("O header X é controlado pela
    requisição ou pela autenticação da Ferramenta e não pode ser parâmetro."), porque a de lá fala
    de "levar a credencial".
  - **`Accept` e `Last-Event-ID` continuam reservados** na operação, porque estão na lista que a
    #342 manteve para a Ferramenta. O `Accept` não tem a razão do SDK MCP aqui, mas quem escreve o
    `Accept` da requisição é a #345; liberar fica para quando houver pedido.
  - **O header da autenticação customizada é conferido no cadastro e na edição da operação**, contra
    o `AuthHeaderName` gravado nessa hora. Se o Admin trocar depois o header da Ferramenta para um
    nome que uma operação já usa, a operação não é revalidada: a #345 precisa recusar o parâmetro ou
    deixar o header da autenticação prevalecer. Registrado no comentário de pós-merge da #345 e nos
    Riscos.
- **valor fixo** (R2): no header, a regra da #167 sem mudança
  (`OutboundAuthHeaderRules.HasOnlyHeaderSafeCharacters`, só `0x20`–`0x7E`); no path e na query, sem
  caractere de controle (`char.IsControl`), porque a #345 vai codificar o valor e o texto fora do
  ASCII é legítimo ali (`São Paulo`). E o valor tem de casar com o tipo: inteiro e número pela
  cultura invariante, booleano `true` ou `false`. **Nenhuma mensagem cita o valor**, secreto ou
  não.
- **chave de erro**: `parameters[i].campo` (`parameters[2].name`), e a mensagem cita o nome do
  parâmetro, que não é segredo.

### D6. Valor fixo secreto (V7)

- **Cifra**: a mesma `IHttpToolCredentialCipher`, com a chave `HttpTools:CredentialEncryptionKey`.
  - **Por quê**: a convenção 3 pede chave **por domínio**, e o domínio é o mesmo. O valor secreto é
    credencial da mesma Ferramenta para o mesmo destino (cobre `?api_key=` sem um quinto tipo de
    autenticação, V7). Os dois são lidos pelo mesmo processo, e a #345 já vai carregar essa chave no
    worker.
  - **Alternativa recusada**: chave própria. Seria outra variável de implantação (**BREAKING** como o
    da #342) sem isolamento a mais: quem lê uma das chaves lê a outra no mesmo ambiente.
  - O envelope (`AesGcmEnvelope`) e o formato `nonce || ciphertext || tag` são os da credencial, que
    a #345 já vai decifrar.
- **No `jsonb`**: o parâmetro secreto grava `encryptedFixedValue` e nunca `fixedValue`; o não
  secreto grava `fixedValue` e nunca `encryptedFixedValue`.
- **Só de escrita**: a resposta devolve `secret: true` e `fixedValue: null`, para o parâmetro
  secreto, em toda rota.
- **Na edição**, "deixe em branco para manter" (convenção 3): um parâmetro secreto sem `fixedValue`
  mantém o valor cifrado do parâmetro gravado com o **mesmo `location` e o mesmo `name`**, se ele
  também era fixo e secreto. Sem esse par, `400` em `parameters[i].fixedValue` ("Informe o valor
  secreto."). Mudou o nome ou o lugar do parâmetro: o valor precisa ser informado de novo. Passar
  de secreto para não secreto exige o valor (o gravado nunca é decifrado para virar texto claro).
- **Na prévia**: o valor secreto é a máscara fixa `********`, que não depende do tamanho do valor.
  A prévia nunca decifra.
- **Em log**: nenhum caminho do `apps/api` loga parâmetro. A sentinela (D11) prova.

**Na troca da URL base, o segredo segue a regra da credencial** (dono, 07/12/2026, Open Question 1
da proposta). O valor fixo secreto é, na prática, credencial guardada num parâmetro (`?api_key=`),
e não pode escapar da regra que prende a credencial ao destino. A regra é a mesma, **inclusive a
exceção do Admin da #324**, e mora num lugar só:

- o destino do segredo é a **URL base** (é para ela que o parâmetro vai), comparada pelo mesmo
  `OutboundCredentialBinding.Differs`. URL de token e client id do OAuth não são destino do
  segredo: mudam para onde vai o client secret, não o parâmetro;
- a política é a mesma da credencial: manter na URL nova é só do Admin pelo papel gravado
  (`CurrentUser.FindAdminAsync`, o que o handler da Ferramenta já recebe como `CallerIsAdmin`);
- `OutboundCredentialBinding` ganha `KeepsFixedSecrets(previousUrl, informedUrl,
  keepWhenDestinationChanges)`, ao lado do `Decide`, e o `UpdateHttpToolCommandHandler` (#342)
  **entra no escopo** para chamá-la. Não há segunda comparação nem segunda política.

**O mecanismo é o da #324, no mesmo pedido** (conferido em 07/12/2026, a pedido do dono). Na #324
o Admin **não escolhe explicitamente** manter a credencial: não há campo nem confirmação. O "manter"
é implícito, decidido pelo `UrlChangeCredentialPolicyResolver` no endpoint, pelo papel **gravado**
relido do banco naquela requisição (`CurrentUser.FindAdminAsync`), e não pelo claim do token. O
segredo usa a mesma leitura do mesmo pedido (`CallerIsAdmin` vem do mesmo `FindAdminAsync`), a mesma
comparação (`Differs`) e a mesma função (`OutboundCredentialBinding`). Não há escolha separada para os
segredos nem um segundo pedido.

O segredo **não** lê o valor `Keep`/`Require` que o resolvedor devolve, e sim o papel que o produz.
O resolvedor devolve `Require` em dois casos em que não há credencial salva a manter: a credencial
informada no mesmo pedido, que substitui a salva, e o tipo `None`. Ali `Require` quer dizer "nada a
decidir", não "o Admin escolheu não manter". O segredo continua salvo nos dois casos e não é
substituído pela credencial nova. Ler o valor da política faria a troca da URL base pelo Admin, numa
Ferramenta `None` com `?api_key=` (o caso que o V7 existe para cobrir), cair no erro alto abaixo.
A guarda G35 troca `CallerIsAdmin` pelo valor da política e reprova os quatro cenários do Admin.

Um cenário para cada caminho da #324 no mesmo `PUT`:

| caminho | credencial | segredos das operações |
|---|---|---|
| Admin, URL base trocada, credencial em branco | mantida, 3300 | mantidos, 3302 |
| Admin, URL base trocada, credencial nova | trocada, sem 3300 | mantidos, 3302 |
| Admin, URL base trocada, tipo `None` | não há | mantidos, 3302 |
| Admin, só URL de token e client id (OAuth) | mantida, 3301 | não afetados, sem 3302 |
| Operador, URL base trocada | `403`, nada gravado | intactos |
| URL base igual, qualquer papel | regra de sempre | mantidos, sem 3302 |

**O que isso dá na Ferramenta, hoje:** só o Admin troca a URL base (o `403` do D3 da #342 vem antes
para o Operador), e o Admin mantém. Então **nenhum segredo é limpo por troca de URL base**, como
nenhuma credencial é limpa sem ser reinformada:

- o handler mantém os segredos e registra o evento **3302**
  (`HttpToolBaseUrlChangedFixedSecretsKept`, `Information`): id da Ferramenta, id do Admin, origem
  (esquema, host e porta) anterior e nova, e a quantidade de valores secretos mantidos. Nunca
  caminho, query, nome nem valor do parâmetro; o molde é o do 3300;
- o log só sai quando a Ferramenta tem ao menos um valor secreto gravado;
- se `KeepsFixedSecrets` disser "não manter" (URL base trocada por quem não é Admin), o handler
  **não grava e lança** `InvalidOperationException`, em vez de manter em silêncio ou de limpar sem
  o estado pendente existir. É inalcançável enquanto o `403` do D3 da #342 vier antes; se um dia
  não vier, o erro aparece no primeiro teste, e é o gatilho abaixo. Teste de unidade da função nos
  dois ramos, e o G33 (D11).

**O estado "segredo pendente" não nasce nesta change**, nem o requisito da #345 de deixar fora do
conjunto de tools a função com segredo pendente: nenhum caminho o produziria, e declarar o estado
seria declaração sem produtor (convenção 25). **Gatilho para nascer**: qualquer mudança que permita
limpar um segredo sem a operação ser editada (por exemplo, o Operador passar a trocar a URL base,
ou a exceção da #324 sair da Ferramenta). Aí o estado, a visibilidade na API e na prévia, e o
requisito da #345 (fora do conjunto de tools, log sem valor, no idioma do `SavedCredentialInvalid`
da #167) nascem juntos. Registrado no comentário de pós-merge da #345 e da #340.

**Alternativas recusadas pelo dono:**

- limpar credencial e segredos juntos, tirando a exceção da #324 da Ferramenta: mudaria o requisito
  da #342;
- limpar só os segredos, sempre: duas políticas para o mesmo destino, com a regra deixando de ser
  uma só.

### D7. Body: o subconjunto de JSON Schema (R6)

Só em `POST`, `PUT` e `PATCH`; opcional neles. Com `GET`, `400` em `body`. Guardado como veio
(D6 da #340), depois de validado contra o subconjunto que o editor do protótipo produz:

- a raiz é `{"type": "object", "properties": {...}}`, com ao menos uma propriedade, e
  `required` opcional;
- em todo nó, só as palavras-chave `type`, `description`, `properties`, `required`, `items`, `enum`,
  `minimum` e `maxLength`, e só onde fazem sentido:
  - `type`: `string`, `integer`, `number`, `boolean`, `object` ou `array`, sempre presente e
    sempre texto (sem lista de tipos);
  - `properties` e `required` só em `object`; `required` lista nomes únicos que existem em
    `properties`; nome de propriedade pela regra do nome de parâmetro (D5);
  - `items` só em `array`, e só `{"type": "string"}` (com `description` opcional) ou um `object`
    pelas mesmas regras: array de objeto e array de string. Array de array, de número ou de
    booleano é recusado;
  - `enum` só em `string`: lista não vazia de textos únicos;
  - `minimum` só em `integer` e `number`, um número;
  - `maxLength` só em `string`, inteiro não negativo;
  - `description`: texto;
- até 5 níveis de `object` (contando a raiz do body) e até 100 propriedades no total: abaixo dos
  limites do modo mais restrito verificado (OpenAI strict, 10 níveis e 5.000), para o schema não
  depender do modo;
- fora disso, `400` em `body`, com o caminho do nó e o motivo
  (`body.properties.itens.items: a palavra-chave "pattern" não é aceita.`).

**Registro do R6 (V1), o que não é aceito por todos:** os construtos passam pelos três caminhos,
mas **`minimum` e `maxLength` não chegam garantidos ao modelo**: o adaptador da Anthropic os move do
schema para a descrição, e o Gemini descarta o `maxLength`. Daí:

- o subconjunto **continua aceitando** as duas restrições: o editor aprovado as produz, e elas
  ainda informam o modelo (como schema na OpenAI, como texto na Anthropic);
- **a restrição não é garantia**: quem a impõe é a #345, conferindo os argumentos do modelo contra
  o schema antes de montar a requisição. Registrado como requisito no comentário de pós-merge da
  #345, e na spec como "não substitui a conferência dos argumentos";
- nenhum texto (spec, mensagem, comentário) diz que o modelo respeita a restrição (convenção 13).

**`additionalProperties: false`**: o editor não o produz, e o subconjunto guardado não o aceita.
**A projeção o acrescenta** em todo `object` (D8): a OpenAI strict e a Anthropic strict o exigem,
os dois adaptadores já o põem na raiz, e o Gemini o aceita. É o que o worker vai cobrar da
resposta do modelo.

**Modo strict da OpenAI:** não é ligado hoje. Para ligá-lo, a projeção teria de pôr todo campo em
`required` e marcar o opcional como união com `null`, porque o adaptador M.E.AI põe todos em
`required` sem o `null`, e um campo opcional viraria obrigatório. Fica registrado no código da
projeção e no comentário de pós-merge da #345. Não é Open Question: nenhuma change liga o strict.

**`$schema`**: nunca emitido (o adaptador da Anthropic o moveria para a descrição).

### D8. A projeção, em `libs/HttpToolContract` (R7)

**Por que em `libs/`**, contra a regra de esperar consumidores (convenção 2): a projeção é o
**contrato** entre o que a prévia promete e o que o worker entrega, no mesmo caso de
`libs/ProviderCatalog` ("único dado que precisa concordar entre `apps/api` e `apps/workers`"). Duas
cópias seriam a #94 da convenção 25: a prévia testaria uma cópia, e a divergência não produziria
sintoma nenhum. O segundo consumidor tem issue e data (#345). Nesta change a lib tem **só** a
projeção; o consumidor dela nesta change é a prévia (D9).

**Forma:**

- `HttpToolFunctionProjection.Project(HttpToolOperationShape) → HttpToolFunctionDefinition(Name,
  Description, JsonObject Parameters)`, pura, sem rede, sem relógio, sem configuração;
- a entrada (`HttpToolOperationShape`) é da lib: nome e descrição da função, `askConfirmation`, os
  parâmetros (nome, lugar, tipo, quem preenche, obrigatório, descrição) e o body (`JsonNode`).
  **Ela não tem campo de valor fixo**: nenhum valor fixo, secreto ou não, entra na lib, e por isso
  nenhum pode sair no schema;
- só BCL (`System.Text.Json.Nodes`), como `libs/OutboundDestinations`.

**Saída**, na ordem em que é serializada (a ordem é parte do caso de ouro):

```json
{
  "name": "criar_pedido",
  "description": "Cria um pedido. Antes de chamar esta função, peça ao contato que confirme a ação.",
  "parameters": {
    "type": "object",
    "properties": {
      "lojaId": { "type": "string", "description": "…" },
      "body": { "type": "object", "properties": { … }, "required": [ … ], "additionalProperties": false }
    },
    "required": ["lojaId", "body"],
    "additionalProperties": false
  }
}
```

- só os parâmetros com `source: Model`, na ordem cadastrada; path, query e header lado a lado no
  topo; cada um `{type, description?}`, com o tipo em minúsculas;
- `required` da raiz: os de path e os obrigatórios do modelo, na ordem cadastrada; e `body` quando
  há body (como no protótipo). Sempre presente, mesmo vazio;
- o body é o schema guardado, sob `properties.body`, com `additionalProperties: false` acrescentado
  a todo `object`; nada mais muda nele;
- **descrição**: a da operação; com `askConfirmation`, seguida de um espaço e da frase fixa
  **"Antes de chamar esta função, peça ao contato que confirme a ação."** A frase é instrução ao
  modelo; nenhum texto (frase, spec, comentário, mensagem) a apresenta como trava;
- a descrição da Ferramenta não é entrada da projeção: não há como ela chegar ao modelo por aqui.

**Casos de ouro** em `libs/HttpToolContract.Tests/Golden/*.json` (entrada e saída esperada), lidos
pela lib no teste e comparados texto a texto depois de serializar: só parâmetros do modelo; fixos
excluídos (com um fixo secreto no rascunho de entrada da API, D9); path, query e header no topo;
body aninhado com `object` dentro de `array`; confirmação na descrição; sem body; sem nenhum
parâmetro do modelo (`properties` vazio e `required` vazio).

**Alternativa recusada:** a projeção no `apps/api`, e a #345 copiando-a. É o que o R7 da #340
existe para impedir.

### D9. A prévia "O que o agente vê"

- `GET /http-tools/{id}/operations/{operationId}/preview`: a operação salva;
- `POST /http-tools/{id}/operations/preview`: o rascunho no corpo, **no mesmo formato e com a
  mesma validação do cadastro** (`400` com os mesmos campos). Não confere os índices únicos nem
  grava nada. Parâmetro secreto sem valor é aceito no rascunho (o editor de uma operação salva não
  tem o valor), e mostrado mascarado como os outros.

Resposta:

```json
{
  "function": { "name": "…", "description": "…", "parameters": { … } },
  "request": {
    "method": "POST",
    "url": "https://api.test/v1/pedidos/{lojaId}?tenant=a",
    "fixedValues": [
      { "name": "X-Canal", "location": "Header", "value": "whatsapp", "secret": false },
      { "name": "api_key", "location": "Query", "value": "********", "secret": true }
    ],
    "timeoutSeconds": 15,
    "responseMaxCharacters": 8000
  }
}
```

- `function` é a saída da lib, sem nenhuma transformação no `apps/api` (o teste compara com a
  lib chamada direto);
- `request` é o que fica no servidor: o verbo, a URL da junção do D3 com o path ainda com as
  variáveis, os valores fixos (o secreto mascarado), e os limites **efetivos** (o da operação ou,
  sem ele, o da Ferramenta);
- a autenticação da Ferramenta não entra (é da Ferramenta, e a credencial nunca sai).

### D10. Exclusão (V8 releido na #342)

- **`DELETE` real**, `204`; `404` para operação inexistente ou de outra Ferramenta.
- **Condição, requisito explícito na spec para a #345 herdar**: a execução registra a chamada pelo
  nome da função e pela Ferramenta, **nunca** por FK ou referência ao id da operação. Se a #345
  precisar ler o passado pelo id, a exclusão real cai e a operação passa a `IsActive` (decisão da
  #345, reabrindo esta).
- **Vínculos com agente**: não existem ainda. A cascata deles (`AgentHttpToolOperation` →
  operação, `Cascade`, como os vínculos de base) nasce na #344, junto com a tabela; registrado no
  comentário de pós-merge da #344.
- **FK para a Ferramenta em `Restrict`**: hoje a Ferramenta não tem `DELETE` (`405`); se um dia
  tiver, terá de decidir o destino das operações em vez de apagá-las em silêncio.

### D11. Provas: guardas, sentinela e medição

**Guardas novos (convenção 15)**, numerados depois dos G1–G20 do `guardas-342.py`, cada um
reintroduzindo só o defeito nomeado, restaurado de cópia com conferência de sha256, nunca ao
`HEAD`:

| guarda | defeito reintroduzido | o que reprova |
|---|---|---|
| G21 | a regra do path sem a recusa de `%` | os casos codificados do R1 (`%2F`, `%2e%2e`) |
| G22 | a regra do path sem a recusa de `@` e `\` | `/@evil.test`, `\evil.test`, `/a\b` |
| G23 | a junção resolvendo pela RFC 3986 (`new Uri(base, path)`) | o caso da base com path sem barra final e a asserção "o path montado começa com o da base" |
| G24 | o nome da função aceitando `__` | o cenário do `__` |
| G25 | a lista de headers da operação sem `Cookie` | o caso do `Cookie` |
| G26 | o header da autenticação customizada fora da conferência | o caso do header da Ferramenta `CustomHeader` |
| G27 | a resposta da operação com `encryptedFixedValue` | a sentinela no texto bruto da resposta |
| G28 | a prévia sem a máscara do secreto | a sentinela na prévia |
| G29 | a projeção incluindo os parâmetros fixos | o caso de ouro dos fixos excluídos |
| G30 | a projeção sem a frase de confirmação | o caso de ouro da confirmação |
| G31 | o subconjunto aceitando palavra-chave desconhecida | o cenário do `pattern` recusado |
| G32 | a FK da operação em `Cascade` | o teste de modelo que afirma `Restrict` |
| G33 | `KeepsFixedSecrets` mantendo sem olhar a política | o teste de unidade do ramo "não manter" |
| G34 | o handler da Ferramenta sem o log 3302 | o cenário do Admin trocando a URL base com segredo gravado |
| G35 | o segredo pelo valor da política da credencial (`Keep`), e não pelo papel | os cenários do Admin com tipo `None` e com credencial nova (4 reprovados) |
| G36 | a coluna do body em `jsonb` na migração | o caso de ouro da ordem do body (`BodyKeyOrder_…`), já na leitura da coluna |

**Os guardas das changes anteriores**: o `~/.cache/buteco-agents/bin/guardas-342.py` (G1–G20,
inclusive os G1–G11 da #167) copiado para `guardas-343.py`, com os caminhos que esta change toca (o
`OutboundAuthHeaderRules` muda de forma, D5). Os vinte reprovam contra o defeito reintroduzido, como
na #342.

**Sentinela (convenção 3)**: um valor fixo secreto com a marca `sentinela-343`, usado no cadastro,
na edição (com e sem manter), na prévia salva e na de rascunho, e em `400` de validação (o
parâmetro secreto com CR/LF, com o tipo errado, e a operação recusada por outro campo), e na troca
da URL base da Ferramenta pelo Admin com o segredo gravado (resposta do `PUT /http-tools/{id}` e o
log 3302). Nenhuma
resposta, nenhuma linha de log capturada e nenhuma mensagem de erro contém a marca, decifrada ou
cifrada.

**Medição (convenção 19)**: baseline em worktree limpo de `main` (`587c785`) antes de qualquer
código, e fechamento no mesmo formato, uma suíte de cada vez: `apps/api`,
`libs/HttpToolContract.Tests` (só no fechamento: não existe na baseline),
`libs/OutboundDestinations.Tests`, `tests/CrossAppTaskStoreCompatibility.Tests`,
`tests/InboxOrchestratorRoundTrip.Tests` e `tests/ApiConnectorsRoundTrip.Tests` (o plano do
`scripts/selecionar-testes.py` sobre o diff confirma a lista), mais o `check-docs.py` e os testes
de `scripts/`. O `apps/workers` não é tocado e entra só se o plano pedir. Saídas e `.trx` em
`~/.cache/buteco-agents/operacoes-de-ferramenta/{baseline,fechamento}/`, comparadas pelo
`compare-trx.py`.

### D12. O que o `apps/workers` vai ler (sem espelho nesta change)

Para o comentário de pós-merge da #345:

- a tabela `http_tool_operations` e o formato do `jsonb` de `parameters` (D5, enums pelo nome do
  membro, `encryptedFixedValue` só no secreto) e de `BodySchema` (D7);
- o valor secreto no formato da credencial da Ferramenta, com a mesma chave;
- a projeção é a da lib: o worker a referencia, e não a copia;
- a junção do D3 vai para a lib, com a prévia passando a usá-la;
- a conferência dos argumentos do modelo contra o schema (D7), inclusive `minimum` e `maxLength`;
- a execução registra pelo nome da função e pela Ferramenta (D10);
- o parâmetro de header que colide com o header de autenticação gravado depois (D5);
- o valor secreto nunca é limpo sem a operação ser editada, hoje (D6); se o gatilho do estado
  "segredo pendente" disparar, a função com segredo pendente fica fora do conjunto de tools, com log
  sem valor, no idioma do `SavedCredentialInvalid` da #167;
- o acordo entre apps (convenção 11): `HttpToolOperationCrossAppCompatibilityTests` em
  `tests/CrossAppTaskStoreCompatibility.Tests`, com a linha gravada pela entidade e pela cifra reais
  do `apps/api` e lida pelas do worker.

### D13. Specs

- **`http-tool-operation-catalog`** nasce com os requisitos desta change, inclusive o que a #345
  herda (registro pelo nome da função; restrição do schema não é garantia).
- **`route-roles`** muda o requisito "Matriz de papéis por rota nos três apps" (linhas das
  operações e um cenário).
- **`panel-roles` não muda**: descreve só o `apps/frontend`, e a tela é a #348 (mesma razão do D12
  da #342).
- **`http-tool-catalog` não muda**: o que a troca da URL base faz com o segredo é requisito da
  operação (está em `http-tool-operation-catalog`, que cita o `PUT /http-tools/{id}`), e a regra da
  credencial da Ferramenta não muda de texto nem de comportamento. A Ferramenta inativa
  editável e sem `DELETE` já está lá.

## Estrutura de pastas proposta

```
libs/
  HttpToolContract/                                 (novo; só BCL)
    Buteco.HttpToolContract.csproj
    HttpToolOperationShape.cs                       (entrada: sem valor fixo)
    HttpToolFunctionDefinition.cs                   (saída)
    HttpToolFunctionProjection.cs                   (a projeção; a frase da confirmação)
  HttpToolContract.Tests/                           (novo)
    Buteco.HttpToolContract.Tests.csproj
    HttpToolFunctionProjectionTests.cs
    Golden/*.json                                   (casos de ouro: entrada e saída)

apps/api/src/Buteco.Api/
  HttpTools/
    Entities/HttpToolOperation.cs
    Entities/HttpToolOperationParameter.cs          (o elemento do jsonb, com encryptedFixedValue)
    Operations/HttpToolOperationUrl.cs              (a junção do D3)
    Operations/HttpToolOperationShapes.cs           (entidade e rascunho → entrada da lib)
    Requests/HttpToolOperationRequests.cs
    Responses/HttpToolOperationResponse.cs          (secreto com fixedValue nulo)
    Responses/HttpToolOperationPreviewResponse.cs
    Validation/HttpToolOperationRules.cs            (verbo, nome, descrição, limites, parâmetros)
    Validation/HttpToolPathRules.cs                 (o D3)
    Validation/HttpToolBodySchemaRules.cs           (o D7)
    Commands/CreateHttpToolOperation/…
    Commands/UpdateHttpToolOperation/…              (manter o secreto pelo par lugar e nome)
    Commands/DeleteHttpToolOperation/…
    Queries/ListHttpToolOperations/…
    Queries/GetHttpToolOperationById/…
    Endpoints/HttpToolOperationEndpoints.cs         (inclusive as duas prévias e o 409)
  OutboundAuth/OutboundAuthHeaderRules.cs           (expõe ValidateHeaderNameFormat e IsReservedHeaderName)
  OutboundAuth/OutboundCredentialBinding.cs         (KeepsFixedSecrets, ao lado do Decide)
  HttpTools/Commands/UpdateHttpTool/UpdateHttpToolCommandHandler.cs  (#342: chama KeepsFixedSecrets; evento 3302)
  Auth/RoleRoutes.cs                                (linhas do D2)
  Infrastructure/AppDbContext.cs                    (http_tool_operations, jsonb, Restrict, índices)
  Infrastructure/Migrations/<data>_AddHttpToolOperations.cs
  Buteco.Api.csproj                                 (ProjectReference da lib)
  Program.cs                                        (MapHttpToolOperationEndpoints)

apps/api/Dockerfile, deploy/migrate/Dockerfile      (cópia de libs/HttpToolContract)

apps/api/tests/Buteco.Api.Tests/
  HttpTools/HttpToolOperationTests.*.cs             (parcial: cadastro e lista, edição, exclusão, prévia, sentinela)
  HttpTools/HttpToolPathRulesTests.cs               (R1: adversariais e o host montado)
  HttpTools/HttpToolOperationUnitTests.cs           (nome, parâmetros, headers do R3, valor fixo, body)
  OutboundAuthHeaderRules…                          (a credencial sem mudança de mensagem)
  RoleMatrixTests.cs                                (matriz à parte com as linhas novas)
  FederatedClientWithoutProviderTests.cs            (lista de endpoints do host)
```

**O que vai em `libs/` e por quê**: só a projeção (D8), porque é o contrato que a prévia mostra e
o worker vai entregar. A junção de URL fica no `apps/api` até a #345 (D3).

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10):

- **[Path cadastrado troca o host ou sai do path da base (R1)]** → os casos adversariais do D3
  recusados com `400`, a asserção do host montado sobre todos os casos aceitos, e os guardas G21,
  G22 e G23. **A montagem com o valor do modelo não é testável aqui** (não há requisição): é a
  #345, com o servidor falso registrando o path bruto.
- **[Header de parâmetro sobrescreve autenticação ou controle da requisição (R3)]** → um cenário por
  header do R3, inclusive o customizado da Ferramenta; G25 e G26. **O header customizado trocado
  depois na Ferramenta** não é testável aqui (a operação não é revalidada): o requisito vai para a
  #345 (D12).
- **[Valor fixo injeta header (R2)]** → cenário de CR/LF e de controle recusados no header, no path
  e na query; e os G1–G11 da #167 continuam reprovando.
- **[Segredo do parâmetro escapa da regra que prende a credencial ao destino]** → a mesma comparação
  e a mesma política em `OutboundCredentialBinding` (D6), o cenário do Admin trocando a URL base
  (mantido, com o 3302 e sem valor), o teste dos dois ramos de `KeepsFixedSecrets`, o G33 e o G34; o
  `403` do Operador continua provado pelo G12 da #342.
- **[Valor secreto vaza em resposta, prévia, log ou erro (V7)]** → a sentinela do D11, o G27 e o
  G28.
- **[A prévia e a execução divergem (R7)]** → a projeção na lib (D8), o teste da prévia comparando
  com a lib chamada direto, e os casos de ouro (G29, G30). **O lado do worker não é testável aqui**:
  ele passa a usar a lib na #345.
- **[Schema recusado por um provedor (R6)]** → o subconjunto do D7 dentro dos três caminhos
  verificados (V1), o G31, e nenhum `$schema` emitido (caso de ouro). **Uma chamada real aos três
  provedores não é feita nesta change**: é da homologação da #345, com a Ferramenta vinculada a um
  agente de cada provedor.
- **[Restrição do schema tratada como garantia]** → requisito na spec de que ela não substitui a
  conferência dos argumentos, e o requisito passado à #345 (D12). Não testável aqui: não há
  argumentos.
- **[Exclusão apaga o que alguém lê depois (V8)]** → o requisito do registro pelo nome da função
  na spec, para a #345; o G32 para o `Restrict` da Ferramenta.
- **[Nome de função que o modelo recebe diferente do cadastrado]** → a regra do primeiro caractere
  (D4) e o caso `1_pedido` recusado.
- **[A extração em `OutboundAuthHeaderRules` muda a credencial]** → os testes existentes da
  credencial sem nenhuma asserção mudada e os G1–G11 da #167 pelo `guardas-343.py`.
- **[Mensagem sugere que sem DELETE a Ferramenta é segura (D4 da #340)]** → a mensagem do verbo
  fixada no cenário da spec, sem "segurança" ou "seguro"; varredura de `seguran|segur` nos arquivos
  novos antes do archive (tarefa).

**Trade-offs aceitos:**

- O índice único compara o path cru: `/pedidos/{id}` e `/pedidos/{pedidoId}` são operações
  distintas e as duas podem existir. Normalizar os nomes das variáveis exigiria uma coluna
  derivada para um caso que só duplica uma função, sem risco.
- Path com caractere codificado literal e nome de query com colchete não são cadastráveis (D3, D5).
- `Accept` não pode ser parâmetro (D5).

## Migration Plan

1. A migração `AddHttpToolOperations` cria só `http_tool_operations` (com a FK `Restrict` e os
   dois índices); o `migrator` roda antes do `api`, como hoje. Nenhuma variável nova.
2. Rollback: reverter o merge e a migração. A tabela é nova e nenhuma outra aponta para ela nesta
   change (o vínculo é da #344).

## Divergências da implementação (convenção 9)

- **D1/D7, o body em `json`, e não em `jsonb`.** O `jsonb` do Postgres não preserva a ordem das chaves
  de objeto ("does not preserve the order of object keys", documentação do tipo), e a ordem das
  propriedades do body é a ordem dos campos que o editor mostra e que o modelo recebe. Gravado em
  `jsonb`, o `GET` devolveria o body reordenado e a prévia mudaria de ordem depois de salvar. A coluna
  `BodySchema` é `json` (texto JSON validado, ordem preservada); nada consulta dentro dela, e a
  importação de OpenAPI da fase 2 continua comportada. Os **parâmetros** continuam em `jsonb`: são uma
  lista, e a ordem de lista o `jsonb` preserva. Isso diverge do texto do D6 da #340 ("parâmetros e body
  em jsonb") só no tipo da coluna do body. Aceito pelo dono em 07/12/2026. O caso de ouro
  `BodyKeyOrder_SurvivesTheColumn_TheApi_AndThePreview` prova a ida e volta. O body tem chaves fora
  da ordem alfabética e fora da ordem do `jsonb` em todos os níveis. Depois de salvo, ele é lido
  em três pontos, e os três têm de sair na ordem do original:
  - o texto da coluna, lido direto do Postgres;
  - o `GET` da operação, em requisição nova, por EF/Npgsql;
  - a prévia salva, comparada com a função esperada por inteiro, depois da projeção.

  Com a coluna em `jsonb` na migração, o caso reprova já na leitura da coluna (G36).
- **D1, `Method` só como texto.** O design previa um enum no código com conversor explícito; o valor é
  um texto validado contra a lista `HttpToolOperationRules.Methods`, igual no banco, no fio e na
  requisição. Um enum não acrescentaria nada além de um conversor.
- **D5, as chaves do `jsonb` de parâmetros** são as propriedades do record em PascalCase (`Name`,
  `Location`, `Type`, `Source`, `Required`, `Description`, `FixedValue`, `Secret`,
  `EncryptedFixedValue`), como no `Skills` do agente (`JsonSerializer` sem opções). Os enums vão pelo
  nome do membro, pelo `JsonStringEnumConverter` declarado nos enums da lib. É o formato que a #345 lê.
- **D8, os enums do parâmetro moram na lib** (`HttpToolParameterLocation`, `HttpToolParameterType`,
  `HttpToolParameterSource`), porque são entrada da projeção; o `apps/api` os usa também no `jsonb` e
  no fio. Continuam sendo só a projeção: nenhum código de requisição ou resposta entrou na lib.
- **D11, as suítes da medição.** O plano do `selecionar-testes.py` pediu **tudo**: ele não reconhece a lib nova
  `libs/HttpToolContract` nem o `deploy/migrate/Dockerfile`, e caminho desconhecido vira o plano inteiro. A baseline
  foi completada em `587c785` com `apps/workers`, `apps/inbox`, `apps/connectors`, `apps/frontend`, `tsc -b` e
  `lint`, e o fechamento roda as quinze etapas. O seletor aprender a lib nova fica para quando ela ganhar o segundo
  consumidor (#345).
  A tabela esperada dos testes de `scripts/` (`scripts/tests/selecao-esperada.md`) ganhou o
  `Buteco.HttpToolContract.Tests` na definição de `TUDO`: o seletor descobre os projetos de teste pela árvore, e o
  fechamento reprovou 11 de 12 por esse caso que a change mudou; corrigido, 12/12.
- **Estrutura dos testes.** Os testes de integração das operações são arquivos novos da classe parcial
  `HttpToolCatalogTests` (`.Operations.cs` e `.OperationSecrets.cs`), para usar o mesmo contêiner do
  `HttpToolTestFixture` em vez de subir outro; os de unidade estão em `HttpToolOperationUnitTests` e
  `HttpToolPathRulesTests`.
- **D2, a ordem das recusas.** Ferramenta inexistente (`404`) vem antes da forma (`400`), e não depois
  como na edição da Ferramenta: a validação dos parâmetros precisa do `AuthHeaderName` da Ferramenta.
- **D6, o id do Admin no log 3302.** O `ActorUserId` da #324 só vem preenchido com a credencial em
  branco; o comando de edição da Ferramenta ganhou `AdminUserId` (o Admin pelo papel gravado), usado só
  no log dos valores secretos mantidos.

## Open Questions

Nenhuma. A única da proposta (a troca da URL base limpa ou não os valores fixos secretos) foi
respondida pelo dono em 07/12/2026: o segredo segue a regra da credencial, inclusive a exceção do
Admin da #324 (D6).

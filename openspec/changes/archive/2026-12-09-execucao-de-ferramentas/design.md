## Context

Fatia 4 da #340. A árvore do início é `a272713` (merge do PR #363, #344). O que já existe e esta change usa:

| peça | onde | estado em `a272713` |
|---|---|---|
| `http_tools` | `apps/api` (#342) | credencial em `AesGcmEnvelope` com `HttpTools:CredentialEncryptionKey`; `auth_type` e `oauth_client_auth_method` pelo nome; `oauth_send_resource` sempre gravado no tipo OAuth; `DefaultTimeoutSeconds` 1–30 e `ResponseMaxCharacters` 1.000–20.000, gravados e nunca usados |
| `http_tool_operations` | `apps/api` (#343) | `Method` maiúsculo, `PathTemplate`, `FunctionName`, `FunctionDescription`, `AskConfirmation`, limites nulos = os da Ferramenta, `Parameters` em `jsonb` (PascalCase, enums pelo nome, `FixedValue` só no fixo não secreto, `EncryptedFixedValue` só no secreto), `BodySchema` em `json` |
| `agent_http_tool_operations` | `apps/api` (#344) | PK `(AgentId, OperationId)`, FKs em `Cascade`, índice único `(AgentId, FunctionName)`; a coluna `FunctionName` é cópia para o índice, **a execução lê o nome da operação** |
| `HttpToolFunctionProjection.Project` | `libs/HttpToolContract` (#343) | a função que o modelo recebe, sem valor fixo na entrada (D8 da #343); usada pela prévia "O que o agente vê" |
| `HttpToolOperationUrl.Join` | `apps/api/.../HttpTools/Operations/` (#343) | concatenação, não RFC 3986; "mora aqui até a #345" |
| `OutboundAuthHeaderRules` | `apps/api/.../OutboundAuth/` (#341) | lista reservada do header da credencial; a operação acrescenta `Authorization`, `Proxy-Authorization`, `Cookie` e o `AuthHeaderName` da Ferramenta |
| `OAuthTokenCache`, `OAuthBearerHandler`, `OAuthTokenClient` | `apps/workers/.../OutboundAuth/` (#341) | cache por `OAuthTargetKey(Catalog, Id)`; o cliente de token usa o `HttpClient` nomeado `"McpOAuthToken"`, fixo; prazo de 5 s do pedido de token |
| `ToolNameDeduplicator` | `apps/workers/.../Mcp/` | três conjuntos, precedência MCP → delegação → conhecimento pela ordem dos parâmetros, `StringComparer.Ordinal`, renomeia com `RenamedAIFunction` |
| `GuardedConnect.CreateHandler` | `libs/OutboundDestinations` | `UseProxy = false`, `AllowAutoRedirect = false`, guarda de destino no connect; o worker põe `ConnectTimeout` de 5 s (`OutboundConnectTimeout`) |
| `ConversationContextLock` | `apps/workers/.../Agents/` | `pg_advisory_lock` por (agente, contexto), segurado da resolução de tools até persistir; a mensagem seguinte desiste em 30 s (`CommandTimeout`) |
| `FunctionInvokingChatClient` | M.E.AI | exceção da função vira o texto genérico de falha, sem a mensagem (`mcp-tool-execution`); resultado devolvido vai ao histórico e à sessão salva |

O `apps/workers` não referencia `libs/HttpToolContract` nem a copia no `Dockerfile`; o `Workers.sln` também não
a lista. O compose de produção passa a `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY` só ao `api`.

Restrições que vêm da linha (#340 e comentários na #345): D2 (precedência), D3 (rede privada aberta,
`Mcp:Destinations`, sem redirect e sem proxy), D4 (sem DELETE), V1 (divisão da resposta, que vale
enquanto D3 e V2 valerem), V6 (frase de confirmação na descrição, já na projeção), V7 (segredo fora do
log), a regra do "segredo pendente" (hoje não existe; gatilho registrado), e a condição da exclusão real
(registro pelo nome da função e pela Ferramenta).

## Goals / Non-Goals

**Goals:**

- Um agente com uma operação vinculada a chama num round-trip real contra um servidor falso e recebe o
  resultado pelo V1 (critério de pronto da #345).
- A definição que o modelo recebe é a da prévia, produzida pelo mesmo código (R7).
- A requisição montada não troca o host, não ganha segmento, não leva CR/LF nem header reservado (R1–R3),
  e a #346 a monta pelo mesmo código.
- A resposta é lida com limite e prazo, e o texto ao modelo sai de uma função da lib (R4, R8, V1).
- Nada da linha salva que reprove a reconferência chega à rede, e nenhum segredo chega ao log, ao modelo ou
  à sessão salva.
- MCP, conhecimento e delegação sem mudança observável.

**Non-Goals:**

- O "Testar" (#346), as telas (#347–#349) e a homologação com provedor real (R6 fica para ela, com uma função
  de cada tipo).
- Strict da OpenAI (continua desligado; D7 da #343).
- Estado "segredo pendente" (não existe; o gatilho da #343 continua registrado).
- Seção de configuração própria para os destinos das Ferramentas (dívida de nome do D3).
- Métrica persistida por chamada de Ferramenta. O registro da chamada é o log e a própria sessão; se um dia
  houver tabela, ela segue a mesma condição (nome da função e Ferramenta).
- Limite de chamadas por execução além do que o `FunctionInvokingChatClient` já tem (ver Riscos, R8).

## Decisions

### D1. Espelhos no `apps/workers`, sem migração

Pasta `HttpTools/Entities/`: `HttpTool`, `HttpToolOperation`, `AgentHttpToolOperation` e o parâmetro, só
com o que a execução lê. Mapeamento no `AppDbContext` do worker, no idioma de `McpServer`:

- `auth_type` e `oauth_client_auth_method` pelo nome, com o conversor que lê valor desconhecido como
  `null` (o `ParseKnownAuthType` do MCP), para um `apps/api` mais novo não derrubar a leitura das outras
  linhas;
- `OAuthSendResource` lido como `bool?` e usado **sem** `?? true`: o `apps/api` sempre o grava no tipo
  OAuth; nulo num OAuth é linha inutilizável (D5);
- `Parameters` (`jsonb`) lido como texto e desserializado na resolução, com as chaves em PascalCase e os
  enums da lib (`HttpToolParameterLocation`, `HttpToolParameterType`, `HttpToolParameterSource`), que já
  são pelo nome. Ler como texto, e não como owned JSON do EF, deixa a falha de um `jsonb` estranho cair na
  exclusão daquela função (D5), e não na consulta inteira;
- `BodySchema` (`json`) lido como `string` e parseado com `JsonNode.Parse`, que preserva a ordem das
  chaves: a ordem é a que o modelo recebe (comentário da #342 na #340);
- `agent_http_tool_operations` com PK `(AgentId, OperationId)` e a coluna `FunctionName` **não mapeada**:
  é cópia para o índice do `apps/api`, e a execução lê o nome da operação (comentário da #344). Mapear a
  cópia convidaria a usá-la.

Sem migração do banco: o banco é do `apps/api`. **Correção da tarefa 1.1:** o worker tem migrações
**espelho** (`Infrastructure/Migrations`), nunca aplicadas em runtime (`AppDbContext` nunca chama
`MigrateAsync`), que existem para o ferramental do EF e para o banco das fixtures de teste
(`WorkerPostgresFixture` e `WorkerInfrastructureFixture` chamam `MigrateAsync`). Precedentes:
`AddMcpServerAuthHeaderName` e `AddMcpServerOAuthClientCredentials`. Sem o espelho, as três tabelas não
existiriam no banco dos testes do worker. Então nasce **`AddHttpToolsMirror`** no worker, gerada pelo EF a
partir do mapeamento (pelo roteiro com lock), com as colunas, chaves, índices e FKs das três migrações do
`apps/api`; a coluna `FunctionName` do vínculo entra como **propriedade-sombra** (no modelo e no espelho, sem
propriedade na classe, para a execução não poder lê-la) e o índice único dela também, para o banco das
fixtures recusar o que o de produção recusa. O `MirroredModel_HasNoPendingModelChanges` continua passando.

**Cifra:** `HttpTools/Security/AesGcmHttpToolCredentialCipher`, cópia do `AesGcmMcpCredentialCipher` do
worker com a chave `HttpTools:CredentialEncryptionKey` e as próprias mensagens (convenção 3: chave por
domínio). Decifra a credencial e o `EncryptedFixedValue`. Copiar em vez de extrair para lib: o worker não
tem o `AesGcmEnvelope` do `apps/api`, e são dois consumidores no worker com chaves e mensagens distintas
(convenção 2); o acordo de formato é provado pelo teste cross-app (D13), não pelo código compartilhado.

### D2. Checagem de boot da chave no worker

`ValidateHttpToolCredentialKey` no `Program.cs` do worker, junto das outras: a chave existe, é base64 de
32 bytes e é diferente de `Mcp:CredentialEncryptionKey`. O worker não tem as chaves do emissor, então a
comparação é só com a do MCP. Mensagem nomeia as chaves, nunca o valor. Nasce aqui porque agora há
consumidor (convenção 25). Desenvolvimento: a chave do `appsettings.Development.json` do `apps/api` entra no
do worker, com o mesmo valor (a mesma chave, senão nada decifra). Produção:
`HttpTools__CredentialEncryptionKey: ${HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY:?...}` no serviço `workers`
(a #336 mostrou que o `.env.prod` sozinho não basta).

### D3. Resolução: `HttpToolSetResolver`, sem rede

```
agent_http_tool_operations (AgentId = agente)
  join http_tool_operations on OperationId
  join http_tools on HttpToolId, where IsActive
  orderby HttpToolId, OperationId
```

Uma consulta, `AsNoTracking`. Ferramenta inativa filtrada aqui (a #344 aceita e preserva o vínculo). A
ordem explícita é pela mesma razão do MCP (`mcp-tool-execution`, ordem determinística): ids, porque nome é
editável. Dentro das Ferramentas a colisão de nome já é impossível pelo índice da #344, então a ordem só
decide a ordem das tools entregues; contra os outros conjuntos, a precedência é do dedupe (D9).

Por Ferramenta, uma vez: reconferência da autenticação (D5), decifra da credencial. Por operação:
reconferência da operação (D5), decifra dos segredos, projeção pela lib, `HttpToolFunction` (D4). Tudo
sem rede; o token OAuth é pedido na invocação (texto da #345).

Agente sem vínculo: lista vazia, nenhuma consulta além da primeira, nenhum log.

### D4. `HttpToolFunction`, uma `AIFunction` por operação

Subclasse de `AIFunction` (não `AIFunctionFactory.Create`): `Name` e `Description` da definição da lib,
`JsonSchema` = `HttpToolFunctionDefinition.Parameters` serializado, `InvokeCoreAsync` chama o invocador
(D7). O `JsonSchema` sobrescrito é suportado no `Microsoft.Extensions.AI.Abstractions` em uso (a tarefa 1.1
reconferiu: a versão resolvida no worker é a **10.8.3**, com `AIFunctionDeclaration.JsonSchema` virtual; o
`FunctionInvokingChatClient` vem do `Microsoft.Extensions.AI` 10.6.0). Com isso a definição que vai ao
provedor é, campo a campo, `HttpToolFunctionProjection.Project(shape).ToJson()` — o mesmo que a prévia
mostra (R7). A única diferença possível é o nome, quando o dedupe renomeia (D9), e ela é logada.

A função guarda a credencial e os segredos decifrados em campos privados até o fim da execução. Ela não
sobrescreve `AdditionalProperties` nem `ToString` com nada que os exponha, e o `RenamedAIFunction` a
encapsula sem copiar estado.

O `InvokeCoreAsync` **não lança** por falha da chamada: toda falha vira um texto fixo (D11). Só a parada do
processo (o token da execução cancelado) propaga, pela mesma regra de `IsShutdownCancellation`. Lançar
entregaria ao modelo o texto genérico do `FunctionInvokingChatClient`, que não distingue timeout de recusa.

### D5. Reconferência da linha salva: o que tira a Ferramenta e o que tira a função

Regra da #167 e do `mcp-tool-execution`: o que não passa não chega à rede, sai do conjunto com um
`Warning` de evento fixo e só id, nome e motivo, e a execução segue (convenção 4). Nunca o valor, nunca a
exceção.

**Tira a Ferramenta inteira** (evento `HttpToolSavedConfigurationRejected`, motivo):

| motivo | condição |
|---|---|
| `UnknownAuthType` | `auth_type` desconhecido (lido nulo) |
| `BaseUrlInvalid` | `BaseUrl` (aparada pela `McpUrlRules.TrimEdges`) não aceita por `McpUrlRules.IsAccepted` |
| `AuthHeaderNameInvalid` | `CustomHeader` com nome ausente ou recusado pelo .NET como header de requisição |
| `OAuthConfigurationInvalid` | a regra de `SavedOAuthProblem` do MCP (URL de token https absoluta sem userinfo e sem fragmento, client id, método conhecido) e `OAuthSendResource` nulo |
| `CredentialMissing` | tipo com credencial e nenhuma gravada (a troca de destino a limpa, #324); acrescentado na implementação |
| `CredentialUndecryptable` | a credencial não decifra com a chave atual |
| `SavedCredentialInvalid` | `BearerToken`/`CustomHeader` com credencial decifrada fora de `0x20`–`0x7E` (evento próprio `HttpToolSavedCredentialRejected`, no idioma do `McpServerSavedCredentialRejected`) |
| `LimitsInvalid` | `DefaultTimeoutSeconds` fora de 1–30 ou `ResponseMaxCharacters` fora de 1.000–20.000 |

**Tira só a função** (evento `HttpToolOperationRejected`, com id da Ferramenta, **nome da função** e motivo):

| motivo | condição |
|---|---|
| `FunctionNameInvalid` | nome fora da regra do cadastro (`^[A-Za-z_][A-Za-z0-9_-]{0,63}$`): um nome inválido faria o provedor recusar o pedido inteiro; acrescentado na implementação |
| `MethodInvalid` | `Method` fora de `GET`, `POST`, `PUT`, `PATCH` (D4 da #340) |
| `PathInvalid` | path que a regra da lib (D6) recusa, ou cuja montagem troca esquema, host ou porta |
| `ParametersUnreadable` | `jsonb` que não desserializa, enum desconhecido, nome repetido, `{x}` sem parâmetro |
| `BodySchemaUnreadable` | `BodySchema` que não parseia ou não é objeto |
| `ReservedHeader` | parâmetro de header reservado pela lista da lib, **inclusive** o `AuthHeaderName` atual da Ferramenta |
| `SavedFixedValueInvalid` | valor fixo de header fora de `0x20`–`0x7E`, ou de path/query com controle |
| `SecretUndecryptable` | `EncryptedFixedValue` que não decifra |
| `LimitsInvalid` | limite da operação fora da faixa |

O `ReservedHeader` pelo `AuthHeaderName` é **rede de segurança**: o cadastro da operação já recusa o
parâmetro com o nome do header de autenticação, mas a edição da Ferramenta não recusa a troca do header
para um nome já usado como parâmetro. Essa recusa na edição, no `apps/api`, é a #365; até ela, e depois
dela para linhas antigas, a função sai do conjunto aqui em vez de a autenticação ou o parâmetro prevalecer.

`ReservedHeader` cobre o caso que a #343 deixou aberto: o Admin troca o header da autenticação depois de a
operação ser salva. Escolhido **tirar a função** em vez de deixar a autenticação prevalecer e omitir o
parâmetro: omitir manda uma requisição diferente da que o operador cadastrou, sem sinal; tirar deixa a
função fora, com log que diz por quê. Valor fixo secreto que reprova sai pelo mesmo caminho que o não
secreto, sem o valor no log (V7).

Os motivos são texto, como o `SavedCredentialInvalid` do MCP, para a busca da homologação.

### D6. `libs/HttpToolContract`: o que entra e por quê

Entram **funções puras que os dois lados precisam produzir igual**: o `apps/workers` (agora) e o
`apps/api` (a prévia já, o "Testar" na #346). É o caso da convenção 2 com dois consumidores reais e um
terceiro já sequenciado; e é o requisito R7 (mesmo texto na execução e no teste) e o D3 da #343 (uma
junção só). Nada de rede, relógio, configuração, cifra ou log na lib.

| arquivo novo | papel |
|---|---|
| `HttpToolOperationUrl.cs` | a junção, movida do `apps/api` sem mudança; o `apps/api` passa a chamá-la e a cópia sai |
| `HttpToolPathRules.cs` (só o que a execução precisa) | `IsDotSegment`, e a conferência pós-montagem "mesmo esquema, host e porta, path começa com o da base" |
| `HttpToolHeaderRules.cs` | a lista reservada dos **parâmetros** de header (`OutboundAuthHeaderRules` + `Authorization`, `Proxy-Authorization`, `Cookie`, + o `AuthHeaderName` da Ferramenta, sem caixa) e `IsHeaderSafeValue` (`0x20`–`0x7E`); o validador da operação no `apps/api` passa a consultá-la |
| `HttpToolArgumentValidator.cs` | conferência dos argumentos contra a definição (D8) |
| `HttpToolRequestBuilder.cs` | argumentos + operação + valores fixos → `HttpToolRequest` (método, `Uri`, headers, body) (D6a) |
| `HttpToolResponseReader.cs` | leitura limitada do stream e decisão do V1 → `HttpToolResponseText` (D10, D11) |
| `HttpToolModelText.cs` | os textos fixos ao modelo, como constantes e funções (D11, D8) |
| `HttpToolInvocationShape.cs` | a entrada do construtor: a operação com os valores fixos (separada do `HttpToolOperationShape`, que continua sem valor fixo, D8 da #343) |

A lista de headers reservados dos parâmetros **muda de casa** junto com a junção: se a execução tivesse a
sua e o cadastro outra, uma operação aceita no cadastro sairia do conjunto na execução sem ninguém ter
mexido nela. As regras do nome de header **da credencial** (`OutboundAuthHeaderRules`) ficam no `apps/api`
como estão. Regra de parada: um teste existente de header de parâmetro, de junção ou da prévia precisar
mudar asserção.

#### D6a. Montagem da requisição

- **URL:** `HttpToolOperationUrl.Join(baseUrl, pathTemplate)` com cada `{x}` trocado pelo valor do
  parâmetro de path (do modelo ou fixo) **codificado como um segmento**: `Uri.EscapeDataString` do texto
  (escapa `/`, `\`, `?`, `#`, `%`, `@`, espaço e todo não-ASCII em UTF-8). Valor de path vazio, `.` ou
  `..` é recusado: do modelo, como argumento inválido (D8); fixo, já saiu na resolução (D5). Codificar
  `.`/`..` como `%2E` não basta: servidores decodificam e normalizam. Depois vem a query: a da base como
  está, e cada parâmetro de query presente como `EscapeDataString(nome)=EscapeDataString(valor)`, na ordem
  cadastrada.
- **`Uri`:** proposta com `UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true }`, para o .NET
  não desfazer o escape; o G51 mostrou que a opção não é necessária, e ela saiu (divergência 9). Antes de enviar, a lib confere o
  critério do R1 sobre o resultado (mesmo esquema, host e porta da base; path começando com o da base); se
  falhar, nada é enviado e o motivo é `PathInvalid` (não deve acontecer com path aceito: é a rede de
  segurança do critério).
- **Valores:** `string` como está; `integer` e `number` pelo texto JSON do número (ASCII, cultura
  invariante); `boolean` como `true`/`false`. Valores fixos como gravados (já validados pelo tipo no
  cadastro).
- **Headers:** cada parâmetro de header presente, com o nome cadastrado. Valor fora de `0x20`–`0x7E` é
  recusado antes de existir requisição (R2): do modelo, argumento inválido; fixo, já saiu na resolução. Nome
  reservado nunca chega aqui (D5), e a lib reconfere mesmo assim (R3). `Accept: application/json` é posto
  pela lib. A autenticação não é da lib: o invocador a aplica (D7).
- **Body:** o argumento `body`, já conferido (D8), serializado com `System.Text.Json` em UTF-8, na ordem
  em que o modelo mandou, com `Content-Type: application/json; charset=utf-8`. Sem body na operação, nada.
- **Parâmetro opcional ausente ou `null`:** não é enviado.

### D7. Invocação no worker: `HttpToolInvoker`

1. Conferência dos argumentos (lib, D8). Inválido → texto ao modelo, log `InvalidArguments`, nenhuma
   requisição.
2. Montagem (lib, D6a).
3. Prazo: `CancellationTokenSource` ligado ao token da execução, com `CancelAfter(timeout efetivo)`. Um só,
   cobrindo o pedido de token, a conexão, a espera da resposta e a leitura do corpo (D10). O `HttpClient`
   tem `Timeout` infinito: quem manda é o prazo.
4. Envio por `HttpClient` nomeado `"HttpToolExecution"` (`GuardedConnect.CreateHandler`, `ConnectTimeout`
   5 s, `PooledConnectionLifetime` 30 s, `HttpCompletionOption.ResponseHeadersRead`):
   - `None`: nada;
   - `BearerToken`: `Authorization: Bearer <credencial>`;
   - `CustomHeader`: `<AuthHeaderName>: <credencial>`, sem `Authorization`;
   - `OAuthClientCredentials`: o `OAuthBearerHandler` sobre o handler do client nomeado (como o
     `BuildOAuthTransport` do MCP), com `OAuthTarget(Catalog "HttpTool", Id da Ferramenta)`, configuração
     com `resource` = URL base quando `OAuthSendResource`, e a impressão sobre URL base, URL de token,
     client id, escopo, método, audiência, `OAuthSendResource` e a credencial cifrada. O handler reenvia uma
     vez no 401 com token de cache (comportamento da #341); o corpo é `ByteArrayContent`, reenviável, e o
     reenvio cabe no mesmo prazo.
5. Resposta → texto pela lib (D10, D11), com os segredos da chamada omitidos (D12).
6. Log de fim (D14).

**Cliente de token próprio:** o `OAuthTokenClient` deixa de ler o nome fixo `"McpOAuthToken"` e passa a
usar o nome que o alvo traz (`OAuthTarget.TokenHttpClientName`): `"McpOAuthToken"` pelos alvos MCP,
`"HttpToolOAuthToken"` pelos da Ferramenta, os dois com `GuardedConnect` e o prazo de conexão. O cache
continua um só, separado pela chave `(Catalog, Id)`. Os testes OAuth do MCP passam sem asserção alterada.

### D8. Conferência dos argumentos e o texto do argumento inválido (pergunta 3)

Os argumentos chegam como `AIFunctionArguments` (valores `JsonElement` ou CLR, conforme o adaptador); a
função os normaliza para um `JsonObject` e a lib confere contra a definição, na ordem do schema:

- argumento não declarado na raiz ou em qualquer `object` do body (o schema é
  `additionalProperties: false`);
- obrigatório ausente ou `null`;
- tipo: `string`; `integer` (número JSON com valor inteiro); `number`; `boolean`; `object`; `array` (e o
  tipo de cada item);
- `enum` (comparação ordinal); `minimum` (≥); `maxLength` (em `string.Length`, a mesma medida que o editor
  usa);
- path: não vazio, nem `.` nem `..`; header: só `0x20`–`0x7E`.

O texto devolvido ao modelo, como **resultado** da função:

```
Argumentos inválidos para <nome da função>; nenhuma requisição foi feita. Corrija e chame de novo:
- <caminho>: <regra>
...
```

- `<caminho>` só com nomes **do schema** (`cliente_id`, `body.itens[2].quantidade`); argumento não
  declarado não é nomeado: a linha é "`<objeto>`: há argumento não declarado; use só: a, b, c", com os
  nomes do schema;
- `<regra>` sai de uma lista fechada: "obrigatório", "deve ser integer", "deve ser um de: x, y" (os
  valores do `enum` do schema), "deve ser no mínimo 1", "no máximo 80 caracteres", "não pode ser vazio,
  '.' nem '..'", "tem caractere não permitido em header";
- **nenhum valor** recebido do modelo é repetido, nem o nome de argumento não declarado: o modelo pode
  estar repetindo texto que veio de uma resposta de API, e devolvê-lo seria eco de conteúdo externo;
- no máximo 10 linhas, e "e mais N problemas" depois disso.

É o suficiente para corrigir: o modelo sabe qual campo e qual regra, e já tem o schema. Alternativa
descartada: lançar e deixar o texto genérico do `FunctionInvokingChatClient` — o modelo não saberia o que
corrigir e repetiria a chamada.

### D9. Quarto conjunto no `ToolNameDeduplicator`

`Deduplicate(agentId, mcp, delegation, knowledge, httpTools)` e `ToolOrigin.HttpTool` por último, no enum e
nos parâmetros. Quem chega depois é o renomeado, pelo critério já escrito (o conjunto mais novo, com menos
nome em uso). O aviso nomeia a origem como `HttpTool`. As Ferramentas são `AIFunction`, renomeadas pelo
`RenamedAIFunction`, que preserva o `JsonSchema` (V6 da change de dedupe).

**R10:** como as Ferramentas são as últimas, acrescentar uma função que colide nunca muda o nome de uma tool
MCP, de delegação ou de conhecimento: a função nova é a renomeada. É o cenário novo da spec, testado com
um conjunto já em uso (com colisão interna entre os três) antes e depois de vincular a função colidente.

### D10. Prazo, corte e leitura no stream (R4 e R8, pergunta 2)

Timeout efetivo = `operação.TimeoutSeconds ?? Ferramenta.DefaultTimeoutSeconds` (1–30, D5). Limite
efetivo = `operação.ResponseMaxCharacters ?? Ferramenta.ResponseMaxCharacters`.

`HttpToolResponseReader.ReadAsync(response, limite, segredos, token)` (lib):

- decide pelo status e pelo `Content-Type` **antes** de ler (D11): o que não é entregue não é lido; a
  resposta é descartada, o que fecha a conexão sem drenar;
- entregável: lê o stream com um `Decoder` UTF-8 estrito (`throwOnInvalidBytes`), em blocos, até ter
  `limite + L + 1` caracteres (L = maior segredo, D12) ou o fim; para de ler e descarta o resto. Nunca
  `ReadAsStringAsync`, nunca `LoadIntoBufferAsync`;
- byte inválido em UTF-8 ou `\u0000` → binário → texto fixo;
- tudo dentro do mesmo token com prazo: corpo que pinga devagar para sempre esgota o prazo e vira o texto
  de timeout, sem corpo parcial.

**R8 e o `ConversationContextLock`:** o lock fica com a execução até persistir, e a mensagem seguinte da
mesma conversa desiste em 30 s. O prazo da chamada é por chamada, com teto de 30 s cobrindo token +
conexão + resposta + corpo, e a liberação do lock depende de a chamada voltar dentro dele. **O teste**: um
servidor que aceita a conexão e nunca responde, operação com timeout de 2 s, agente que chama a função uma
vez; mede-se (a) a duração da invocação, entre 2 s e 2 s + margem, (b) que a task termina com o texto de
timeout entregue ao modelo, e (c) que uma segunda mensagem no mesmo contexto adquire o lock antes de
2 s + margem depois do início da primeira chamada, medido pelo instante em que a segunda execução começa.
Um segundo caso igual com corpo que pinga 1 byte a cada 500 ms prende o prazo sobre a leitura do corpo.

### D11. Resposta ao modelo (V1)

| caso | texto (constante da lib) |
|---|---|
| 2xx ou 4xx, `Content-Type` `application/json` ou `application/*+json`, charset UTF-8 ou ausente, corpo UTF-8 válido | `HTTP <status>` + `\n` + corpo |
| o mesmo, com corte | `HTTP <status>` + `\n` + corpo cortado + `\n[resposta cortada em <limite> caracteres]` |
| o mesmo, corpo vazio | `HTTP <status>` |
| 2xx ou 4xx com outro `Content-Type`, sem `Content-Type`, outro charset ou binário | `HTTP <status>. A resposta não é JSON em UTF-8 e não foi entregue.` |
| 3xx | `HTTP <status>. A API respondeu com redirecionamento, que não é seguido; a resposta não foi entregue.` |
| 5xx (e qualquer outro status) | `HTTP <status>. A API respondeu com erro; a resposta não foi entregue.` |
| destino recusado pela guarda | `A chamada não foi feita: o destino da API não é permitido.` |
| falha ao obter o token, ou 401/403 depois do reenvio no OAuth | `A chamada não foi concluída: não foi possível autenticar na API.` |
| falha de rede (conexão, TLS, DNS, conexão caída) | `A chamada não foi concluída: falha de rede ao falar com a API.` |
| prazo esgotado | `A chamada não foi concluída: a API não respondeu em <n> segundos.` |

O status (um inteiro de três dígitos) não é conteúdo externo, e ajuda o modelo a dizer o que houve. Nenhum
header da resposta é entregue. 401/403 fora do OAuth são 4xx comuns. A função "resposta → texto" é a da lib,
e o worker não monta texto: a #346 mostra exatamente o mesmo. A conversa segue em todos os casos
(convenção 4); a task não falha por causa da Ferramenta.

### D12. Segredos fora do texto, do log e da sessão

Segredos da chamada: a credencial (Bearer e CustomHeader), o `client_secret`, o access token obtido e os
valores fixos secretos. O valor fixo não secreto não é segredo.

- **Log:** nunca a URL montada (a query pode ter `?api_key=`), nunca headers, nunca a exceção nem a
  mensagem dela; os motivos são fechados (D14).
- **Modelo e sessão:** os segredos nunca estão no schema nem na descrição (a projeção não recebe valor fixo,
  D8 da #343). E uma API que **ecoa** a requisição, ou um 4xx JSON que repete a chave recusada
  (`"api_key 'xyz' inválida"`), é comum: por isso o texto entregue passa por **omissão de segredo** — cada
  ocorrência exata de um segredo da chamada, e da sua forma escapada em JSON, vira `[segredo omitido]`,
  antes do corte (a janela lida tem `L` caracteres a mais, D10, para um segredo na fronteira do corte nunca
  sair pela metade).
- **Limite da omissão:** pega o eco literal (e o escapado em JSON), não o segredo em base64, codificado
  para URL ou em trecho parcial.
- O teste do segredo usa um servidor falso que ecoa a requisição inteira no corpo JSON, com sentinelas na
  credencial e num valor fixo secreto de query, e confere log, texto ao modelo e sessão salva.

### D13. Acordo entre os apps (convenção 11)

`HttpToolCrossAppCompatibilityTests` em `tests/CrossAppTaskStoreCompatibility.Tests`, no molde do
`McpServerCrossAppCompatibilityTests`: as linhas gravadas pelo `AppDbContext` e pela cifra **reais** do
`apps/api` (as quatro autenticações, os dois métodos OAuth, uma operação com parâmetros dos três lugares,
fixo, fixo secreto, body com chaves fora da ordem alfabética, e o vínculo) são lidas pelo `AppDbContext` e
pela cifra **reais** do worker: enums iguais por nome, credencial e segredo decifrados iguais aos gravados,
`BodySchema` com a mesma ordem de chaves, `OAuthSendResource` igual ao gravado. E a função que o worker
resolve dessa linha tem a definição igual à da prévia do `apps/api` para a mesma operação (R7 pelo artefato
real, não por round-trip do mesmo tipo).

### D14. Registro da chamada e log

Uma linha por invocação, evento `HttpToolInvoked` (`Information`; `Warning` quando não houve resposta
entregável): agente, **nome da função**, id e nome da Ferramenta, método, status (quando houve), duração em
ms, resultado (`Delivered`, `DeliveredTruncated`, `NotJson`, `Redirect`, `ServerError`, `InvalidArguments`,
`DestinationBlocked`, `AuthenticationFailed`, `NetworkFailure`, `Timeout`) e categoria de rede (a do
`McpFailureClassifier`, quando houver). **Sem o id da operação**: é a condição da exclusão real
(`http-tool-operation-catalog`), e o nome da função mais a Ferramenta já identificam a chamada no tempo
(o nome é único na Ferramenta). Sem corpo, URL, argumentos, valores, credencial, token, segredo ou exceção.

EventIds na faixa 5200 do worker (o MCP usa 5100). Os nomes são contrato da homologação; o texto não.

### D15. Árvore de pastas

```
libs/HttpToolContract/
  HttpToolFunctionProjection.cs          (sem mudança)
  HttpToolOperationShape.cs              (sem mudança)
  HttpToolInvocationShape.cs             novo
  HttpToolOperationUrl.cs                movido do apps/api
  HttpToolPathRules.cs                   novo
  HttpToolHeaderRules.cs                 novo
  HttpToolArgumentValidator.cs           novo
  HttpToolRequestBuilder.cs              novo (+ HttpToolRequest)
  HttpToolResponseReader.cs              novo (+ HttpToolResponseText)
  HttpToolModelText.cs                   novo
libs/HttpToolContract.Tests/
  HttpToolOperationUrlTests.cs           movido do apps/api, mesmas asserções
  HttpToolArgumentValidatorTests.cs      novo
  HttpToolRequestBuilderTests.cs         novo
  HttpToolResponseReaderTests.cs         novo
  HttpToolHeaderRulesTests.cs            novo
apps/workers/src/Buteco.Workers/
  HttpTools/Entities/{HttpTool,HttpToolOperation,AgentHttpToolOperation}.cs
  HttpTools/Security/{IHttpToolCredentialCipher,AesGcmHttpToolCredentialCipher,HttpToolCryptoOptions}.cs
  HttpTools/Security/HttpToolCredentialKeyStartupValidation.cs
  HttpTools/{IHttpToolSetResolver,HttpToolSetResolver}.cs
  HttpTools/HttpToolFunction.cs
  HttpTools/HttpToolInvoker.cs
  HttpTools/HttpToolHttpClients.cs       (registro "HttpToolExecution" e "HttpToolOAuthToken")
  HttpTools/HttpToolOAuthTargets.cs
  HttpTools/HttpToolLog.cs               ([LoggerMessage] da faixa 5200)
  Infrastructure/AppDbContext.cs         (três mapeamentos)
  Mcp/ToolNameDeduplicator.cs, Mcp/ToolOrigin.cs
  OutboundAuth/OAuthTarget.cs, OutboundAuth/OAuthTokenClient.cs, Mcp/OAuth/McpOAuthTargets.cs
  Agents/AgentExecutionService.cs        (quarto resolvedor)
  Program.cs, appsettings.Development.json, Buteco.Workers.csproj
apps/workers/Dockerfile, apps/workers/Workers.sln  (a lib)
apps/workers/tests/Buteco.Workers.Tests/HttpTools/   (classes novas, D16)
apps/workers/tests/Buteco.Workers.Tests/Agents/AgentToolNamespaceTests.cs (casos novos, sem asserção alterada)
apps/api/src/Buteco.Api/HttpTools/Operations/HttpToolOperationUrl.cs  (sai)
apps/api/src/Buteco.Api/HttpTools/Validation/…  (consulta HttpToolHeaderRules)
tests/CrossAppTaskStoreCompatibility.Tests/HttpToolCrossAppCompatibilityTests.cs
docker-compose.prod.yml, docs/configuration.md, docs/deployment.md
```

### D16. Testes e servidores falsos

- **Unidade (lib):** validador, construtor, leitor e textos, caso a caso, sem rede.
- **Servidor falso com path bruto (R1, convenção 11):** um `TcpListener` que lê a linha de requisição
  **crua** (`GET /v1/pedidos/%2E%2E HTTP/1.1`) e o header `Host`, e responde. Não o `RequestUri` de quem
  envia, nem o `Request.Path` do Kestrel (que decodifica). Casos de valor do modelo: `..` (recusado, nenhuma
  conexão), `%2F`, `..%2f`, `//evil.test`, `@evil.test`, `\`, `a/b`, `?x=1`, `#x`, `ｅvil` e um emoji; para
  cada um, `Host` inalterado e o path bruto com **um** segmento no lugar da variável.
- **R2:** sentinela com `\r\n` em valor do modelo (argumento inválido, nenhuma conexão) e em valor fixo
  gravado por SQL direto (função fora do conjunto, nenhuma conexão); nenhuma linha de log contém a
  sentinela.
- **R4:** corpo infinito rápido (corta no limite, termina bem antes do prazo, aviso de corte); corpo
  binário (texto fixo, nenhum byte entregue); corpo que pinga (prazo).
- **V1:** um caso por linha da tabela do D11, afirmando o texto **exato** no resultado da função entregue ao
  modelo (por um `IChatClient` falso que registra as mensagens) e na sessão salva.
- **Ponta a ponta:** pela fila, consumidor e `AgentExecutionService`, com `IChatClient` falso que chama a
  função e um servidor falso, como o `McpToolExecutionEndToEndTests`.
- **Postgres real** para resolver e acordo (convenção 5): resolução e espelhos leem linhas gravadas por
  SQL direto e pelo `apps/api`. A tarefa 1.1 conferiu: em `a272713` o worker ainda não tem contêiner
  compartilhado (a #355 está no Backlog), e cada classe usa a `WorkerPostgresFixture`, que monta o banco
  pelas migrações espelho.

### D17. Guardas (convenção 15)

Os G1–G48 das fatias anteriores rodam de novo e continuam reprovando. Os novos, cada um reintroduzindo só o
defeito nomeado, com cópia e sha256, `os.utime` e build limpo depois da restauração:

| G | defeito reintroduzido | reprova em |
|---|---|---|
| G49 | valor de path concatenado sem `EscapeDataString` | R1 (path bruto) |
| G50 | valor de path `..` aceito | R1 |
| G51 | `Uri` criada sem `DangerousDisablePathAndQueryCanonicalization` | R1 (`%2F` e `..%2f`) — se não reprovar, a opção não é necessária e sai (registrar) |
| G52 | header do modelo sem conferir `0x20`–`0x7E` | R2 |
| G53 | valor fixo de header não reconferido na resolução | R2 fixo |
| G54 | header reservado não reconferido pela lib nem pelo resolvedor | R3 |
| G55 | corpo lido com `ReadAsStringAsync` | R4 corpo infinito |
| G56 | `Content-Type` não conferido | R4 binário e V1 não-JSON |
| G57 | 5xx entregue com corpo | V1 |
| G58 | prazo aplicado só ao `SendAsync` | R8 corpo que pinga |
| G59 | sem prazo (o `HttpClient` com o padrão de 100 s) | R8 lock |
| G60 | sem conferência de `maxLength` | argumentos |
| G61 | sem conferência de `enum` | argumentos |
| G62 | argumento inválido ecoando o valor | argumentos (texto exato) |
| G63 | Ferramenta inativa não filtrada | resolução |
| G64 | Ferramentas antes de conhecimento no dedupe | R10 |
| G65 | `JsonSchema` não sobrescrito (schema do `AIFunctionFactory`) | R7 |
| G66 | omissão de segredo removida | segredo ecoado |
| G67 | log com a URL montada | segredo no log |
| G68 | credencial com CR/LF não reconferida | `HttpToolSavedCredentialRejected` |
| G69 | checagem de boot da chave ausente | boot |
| G70 | handler sem `GuardedConnect` | destino recusado |
| G71 | `AllowAutoRedirect` verdadeiro | redirect seguido |
| G72 | log com o id da operação | registro pelo nome |
| G73 | `ConnectTimeout` ausente no client da Ferramenta | registro de DI |
| G74 | cliente de token da Ferramenta usando `"McpOAuthToken"` | registro do client |

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10).

- **R1 — valor do modelo troca o host ou ganha segmento** → D6a; cenários de path bruto (D16); G49–G51.
- **R2 — CR/LF em header** → recusa antes da requisição e reconferência do fixo; cenários com sentinela;
  G52, G53.
- **R3 — o modelo sobrescreve header reservado** → o modelo só preenche parâmetros cadastrados; a lista
  reservada é reconferida na resolução e na montagem; cenário com o `AuthHeaderName` trocado depois; G54.
- **R4 — resposta grande, sem fim ou binária** → leitura limitada no stream, prazo sobre o corpo, gate de
  tipo; cenários de corpo infinito, binário e lento; G55, G56, G58.
- **R5 — texto não confiável no prompt e na sessão salva (pergunta 1).** Não é testável como "impedido": o
  modelo pode seguir uma instrução escrita no corpo de qualquer resposta entregue, e nenhum código prova o
  contrário. **O que se faz:** reduzir o que entra (só 2xx/4xx JSON, nunca 3xx/5xx, nunca header, nunca
  binário; o limite da operação, até 20.000 caracteres; a Ferramenta e o host só pelo Admin, V2; segredos
  omitidos) e manter o texto no papel de **resultado de função**, nunca nas `Instructions` nem como mensagem
  do usuário. **O que não se faz: marcar o bloco** com delimitador ("início/fim do conteúdo da API"). Um
  delimitador fixo seria forjável pelo corpo, mas um valor aleatório gerado a cada chamada não seria, então
  o motivo não é esse: é **não haver ganho mensurável que justifique**. O texto já entra como resultado de
  função, fronteira estrutural que o provedor conhece; o único teste possível de uma marca aleatória prova
  que ela muda e aparece nas duas pontas, não que o modelo obedeça menos a uma instrução no corpo, e ela
  acrescenta texto a cada resultado e aos textos fixos do V1 que a #346 vai exibir. **O que se testa:** o limite (corte exato e aviso), o gate
  (5xx, não-JSON e binário sem corpo), o papel (na sessão salva o texto está num `FunctionResultContent`,
  e as `Instructions` da execução seguinte não o contêm) e a omissão de segredo. Se a homologação mostrar
  necessidade (um caso em que o modelo seguiu instrução de um corpo e uma marca teria evitado), a marcação
  aleatória por chamada entra em change própria.
- **R6 — schema aceito pelos três provedores** → homologação com uma função de cada tipo (string com
  `maxLength`, integer com `minimum`, enum, boolean, body com objeto aninhado e array), registrada na lista
  de homologação; a conferência de argumentos (D8) não depende de o provedor respeitar o schema.
- **R7 — o texto e a definição divergem da prévia/#346** → a lib é a única fonte da definição, da requisição
  e do texto; teste da `AIFunction` contra a projeção e o acordo cross-app contra a prévia real (D13); G65.
- **R8 — o timeout segura o lock** → prazo único por chamada, 1–30 s, cobrindo token, conexão, resposta e
  corpo; teste com servidor que nunca responde medindo a liberação do lock (D10); G58, G59. **Limite
  aceito:** o prazo é por chamada, não por execução. **Pior caso com os números reais:** o `apps/workers` não
  configura limite próprio; o `ChatClientAgent` montado em `AgentExecutionService.cs:403` (sem
  `UseProvidedChatClientAsIs`) insere o `FunctionInvokingChatClient` do `Microsoft.Extensions.AI` 10.6.0
  com os padrões: `MaximumIterationsPerRequest` = **40** (idas ao modelo, contando a primeira) e
  `AllowConcurrentInvocation` = `false`. Com uma chamada por rodada, o teto é **40 × 30 s = 1.200 s
  (20 min)** segurando o lock. E não há limite de chamadas por rodada: as N chamadas pedidas numa resposta
  rodam em série, então o pior caso é **40 × N × 30 s**, sem teto em N. A mensagem seguinte da conversa
  desiste do lock em 30 s, como já acontece com uma tool MCP lenta (que tem o mesmo recorte). É o mesmo recorte do
  `workers-outbound-connect-timeout` ("o prazo limita cada chamada, não a execução"); um teto por execução é
  decisão de produto, fora desta fatia: é a #366, para as quatro origens de tool (o risco já existia com o MCP).
- **R10 — a precedência nova renomeia tool existente** → Ferramentas por último; cenário antes/depois; G64.
- **V1 — divisão da resposta** → tabela do D11, um cenário por linha com o texto exato; G56, G57. **A
  divisão depende de D3 e V2**: se um dos dois cair, o 4xx volta a texto fixo (#340).
- **V7 — segredo no log, no modelo ou na sessão** → D12, servidor que ecoa; G66, G67.
- **Registro pelo id da operação quebraria a exclusão real** → D14; cenário que procura o id da operação no
  log; G72.
- **Token de uma Ferramenta indo a outra, ou do MCP à Ferramenta** → chave `(Catalog, Id)`; cenário com duas
  Ferramentas OAuth em paralelo, como o do MCP.
- **Mudança no `OAuthTokenClient` regredir o MCP** → os testes OAuth do MCP passam sem asserção alterada
  (parada); G74 prende o client da Ferramenta.
- **Mover a junção e a lista de headers para a lib mudar o `apps/api`** → os testes existentes da junção (que
  se movem com ela, com as mesmas asserções), dos headers de parâmetro e da prévia passam sem asserção
  alterada (parada).
- **Deploy sem a variável no worker** → o boot recusa (D2), de propósito; `docs/deployment.md` diz a ordem.
  Rollback só do worker para uma versão anterior volta a ignorar as tabelas, sem efeito no `apps/api`.
- **Valor fixo secreto mantido na troca da URL base** (decisão do dono, 07/12) → o segredo vai ao host novo
  que o Admin escolheu; é o comportamento da credencial (#324) e fica como está.

## Migration Plan

Sem migração de banco. Ordem do deploy: definir `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY` (já existe para o
`api` desde a #342) e subir o compose; o worker novo exige a variável. Rollback: voltar a imagem do worker;
as tabelas continuam do `apps/api`, e as Ferramentas simplesmente deixam de ser oferecidas.

## Divergências da implementação (convenção 9)

1. **Migração espelho no worker** (achado da 1.1, D1): `AddHttpToolsMirror`, gerada pelo EF pelo roteiro com
   lock, nunca aplicada em runtime; existe para o banco das fixtures, como as do MCP.
2. **`HttpToolPathGuard`, e não `HttpToolPathRules`, na lib** (D6, D15): o `apps/api` já tem um
   `HttpToolPathRules`, e um arquivo de teste que importa os dois namespaces não compilaria. O
   `HttpToolPathRules` do `apps/api` passa a usar a lista de caracteres permitidos e o segmento-ponto da lib.
3. **A sln não lista a lib** (3.1): nem o `Workers.sln` lista as duas libs que o worker já usa, nem o
   `Api.sln` lista a `HttpToolContract`; o precedente é a referência no `.csproj` e no `Dockerfile`.
4. **Dois motivos novos na reconferência** (D5): `CredentialMissing` (a troca de destino limpa a credencial,
   #324, e a linha fica sem uso até o Admin informar outra) e `FunctionNameInvalid` (um nome fora da regra
   faria o provedor recusar o pedido inteiro, e não só a função).
5. **Parâmetros opcionais em vez de assinatura nova**: o `Deduplicate` ganha `httpTools` opcional, o
   `OAuthTarget` ganha `TokenHttpClientName` com o padrão `"McpOAuthToken"`, e o
   `OAuthTokenClient.RequestAsync` ganha o nome do client opcional. Nenhum chamador nem teste existente do
   MCP, do conhecimento, da delegação ou do dedupe muda.
6. **Os harness existentes ganham só um registro**: os doze que montam o `AgentExecutionService` registram o
   `NullHttpToolSetResolver`, como fizeram com o `NullKnowledgeToolSetResolver`; o `AgentToolNamespaceTests`
   registra o resolvedor real das Ferramentas (os casos dele que não vinculam operação ficam iguais).
7. **A reconferência da montagem na resolução** (D5, `PathInvalid`): a resolução monta a requisição pela lib
   com um valor qualquer em cada variável do modelo, e a recusa da montagem vira o motivo correspondente;
   é a rede de segurança do critério do R1 sobre a linha salva.
8. **O acordo dos headers reservados** (D6): o `OutboundAuthHeaderRules` do `apps/api` expõe a lista dele
   (`ReservedNames`) só para o teste que confere que a da lib a contém.
9. **A `Uri` sem `DangerousDisablePathAndQueryCanonicalization`** (D6a, G51): o guarda que tirou a opção
   não reprovou. Em todos os valores do R1 a linha de requisição bruta ficou igual, porque o .NET mantém
   escapado o que a montagem escapou. Pela regra do D17, a opção saiu; a conferência pós-montagem do R1
   (mesmo esquema, host e porta, path sob o da base) continua.
10. **A chave de desenvolvimento igual à do `apps/api`** (D2, cenário "Composição de desenvolvimento sobe"): o
    teste do worker lê o `appsettings.Development.json` do worker e o do `apps/api` e compara as duas chaves. É
    leitura cruzada: o `scripts/selecionar-testes.py` ganhou o acréscimo A5 (mexer no `appsettings` do `apps/api`
    roda esse teste do worker, filtrado), com a linha na tabela esperada dos testes do seletor e no
    `docs/development.md`.
11. **O registro de produção das Ferramentas numa função** (`AddHttpTools`): o `Program.cs` e os hosts dos testes
    chamam a mesma função (a chave pela configuração, a cifra, os clients, o invocador e o resolvedor), e o ponta a
    ponta pela fila resolve o `AgentExecutionService` com o resolvedor de verdade por ela. O G75 tira o resolvedor
    dessa função e reprova os 2 casos de ponta a ponta. A linha do `Program.cs`, como as checagens de boot, segue
    sem teste que a prove (os testes montam o host à mão).
12. **Montagem recusada na invocação**: com argumentos conferidos e linha reconferida não acontece; se
   acontecer, o modelo recebe o texto de argumento inválido com a linha "argumentos: a requisição não pôde
   ser montada com estes argumentos", e o log registra `InvalidArguments`.

## Open Questions

Nenhuma de produto em aberto. Decisões tomadas aqui que o dono pode querer rever na proposta: tirar a função
(e não deixar a autenticação prevalecer) quando o header do parâmetro passa a ser o da autenticação (D5);
não marcar o bloco da resposta, por falta de ganho mensurável (R5); o status nos textos fixos (D11); a omissão de segredo no texto (D12).

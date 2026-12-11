## Context

Fatia 5 da #340. A árvore do início é `07e2792` (merge do PR #367, a #345). O que já existe e esta change usa:

| peça | onde | estado em `07e2792` |
|---|---|---|
| `HttpTool` salva | `apps/api` (#342) | URL base, autenticação e credencial cifrada; trocar a URL base ou a URL de token é só do Admin (V2) |
| `HttpToolOperationRules.Validate` | `apps/api` (#343) | valida o rascunho de uma operação contra a Ferramenta salva; o contrato (`HttpToolOperationRequest`) não tem campo de destino |
| `HttpToolOperationParameters.KeptEncryptedValue` | `apps/api` (#343) | na edição, o segredo não reenviado mantém o valor cifrado gravado |
| prévia "O que o agente vê" | `apps/api` (#343) | `POST /http-tools/{id}/operations/preview` (rascunho) e `GET .../{operationId}/preview`, Admin e Operador; mascara segredo com `********` |
| `libs/HttpToolContract` | #343, #345 | projeção, junção da URL, headers reservados, `HttpToolArgumentValidator`, `HttpToolRequestBuilder`, `HttpToolResponseReader` (decide por status e tipo antes de ler; não lê o que não entrega), `HttpToolModelText` |
| `HttpToolInvoker` | `apps/workers` (#345) | o prazo único, a autenticação, a classificação da falha (destino, autenticação, rede, prazo) e o log `HttpToolInvoked` |
| `OAuthTokenClient` | `apps/api` (#161, #342) | pede o token a cada chamada, **sem cache**, com prazo próprio de 5 s; o teste de token da Ferramenta usa o client `HttpToolOAuthToken` (guarda de destino, sem redirect, `ConnectTimeout` 5 s) |
| `RoleRoutes` | `apps/api` | as rotas de operação: leitura para os três papéis, escrita e prévia do rascunho para Admin e Operador |
| `RawHttpServer` | `apps/workers/tests` (#345) | servidor falso que lê a linha HTTP bruta |

O advisory `GHSA-3j3v-pm5v-5jqv` (rascunho) registra o problema que o V2 fecha: a requisição forjada pelo servidor era
**legível** por quem a disparava (a mensagem do teste de conexão devolvia parte do corpo de um destino qualquer). A
releitura de 06/12/2026 manteve o V1 e o V2: a resposta de uma Ferramenta pode chegar ao modelo e ao operador porque
o destino é só do Admin, o path não troca o host e a guarda de destino vale sem redirect.

## Goals / Non-Goals

**Goals:**

- O operador testa uma operação em edição contra a API real e vê a requisição enviada, a resposta e o texto ao
  modelo.
- O texto ao modelo do teste é o mesmo da execução para a mesma resposta (R7), provado comparando os dois caminhos.
- O teste nunca alcança um host que o Admin não aprovou (V2), e nenhum segredo aparece no que volta ao operador nem no
  log (V7).
- Nada vai ao histórico de nenhum agente.

**Non-Goals:**

- O modal "Testar" (#348).
- Testar com uma configuração de Ferramenta não salva (URL base, autenticação): isso é o teste de token do Admin
  (#342), e não muda aqui.
- Cache de token no `apps/api`.
- Mudar o que a execução entrega ao modelo.

## Decisions

### D1. Duas rotas, sempre com a Ferramenta salva

- `POST /http-tools/{id}/operations/test`: rascunho de uma operação nova. O segredo fixo precisa vir no rascunho
  (`allowSecretWithoutValue: false`, a regra do cadastro).
- `POST /http-tools/{id}/operations/{operationId}/test`: rascunho sobre uma operação salva da mesma Ferramenta. O
  segredo não reenviado usa o valor gravado (`KeptEncryptedValue`, a regra da edição). Operação de outra Ferramenta ou
  inexistente: `404`.

O corpo:

```json
{
  "operation": { /* HttpToolOperationRequest: o contrato do cadastro */ },
  "arguments": { /* como o modelo mandaria */ },
  "confirmSideEffects": true
}
```

O rascunho passa por `HttpToolOperationRules.Validate` contra a Ferramenta salva; erro é `400` com os campos em
`operation.*`, e nada é enviado. **A URL base, a autenticação e a credencial vêm sempre da linha salva.** O contrato
não tem campo de destino, e o pedido é lido com `JsonUnmappedMemberHandling.Disallow`: um campo desconhecido
(`baseUrl`, `oauthTokenUrl`, `authType`, ...) é `400` para qualquer papel, e nada é enviado. Recusar em vez de ignorar
deixa explícito, para quem chama a API direto, que o destino não é do teste.

Ferramenta inativa pode ser testada: o teste é do operador, e a inativa é justamente a que ainda não vai aos agentes.

Alternativa descartada: uma rota só, com o `operationId` opcional no corpo. Duas rotas deixam o `404` e o papel na
matriz por caminho, como as outras rotas de operação.

### D2. V2: por que o Operador pode testar, e por que mostrar o corpo de um 5xx não amplia o aceito

O Operador testa porque **não escolhe o host**: a URL base e a URL de token só mudam pelo `PUT` da Ferramenta, que é do
Admin (#342), o path do rascunho é relativo e validado pelas regras da #343 (não troca o host), cada valor de path é um
segmento escapado e a URL montada é reconferida contra a base (#345). Não há caminho em que o pedido de teste mude a
URL base ou a URL de token, e o pedido que tentar recebe `400` (D1).

**Mostrar ao operador o corpo de um 5xx (ou de um 3xx, ou de um não-JSON) não amplia o que o V2 aceitou.** O que o
advisory tornou grave foi a resposta legível de um destino **escolhido por quem dispara**. Aqui o host é o que o Admin
aprovou, e o mesmo host já entrega 2xx e 4xx JSON ao modelo e ao operador. O corpo de um 5xx desse host é conteúdo do
mesmo destino aprovado, lido com o mesmo limite, sem redirect e com a mesma guarda de conexão; não acrescenta destino
nem leitura de destino novo. O texto ao modelo continua o fixo (V1): mostrar ao operador não muda o que o modelo
recebe. Isso vale enquanto o D3 e o V2 valerem, como o próprio V1.

### D3. A lib: a leitura da resposta em três passos, e a mesma composição nos dois apps

Hoje `HttpToolResponseReader.ReadAsync` decide, lê e compõe num passo só, e não lê o que não entrega (D10 da #345).
O teste precisa do corpo mesmo quando ele não vai ao modelo. A leitura passa a ser três funções públicas da lib:

- `Decide(status, contentType)` → entregável ou o desfecho fixo (`NotJson`, `Redirect`, `ServerError`);
- `ReadWindowAsync(content, limite, segredos, token)` → o corpo lido no stream, com o decodificador UTF-8 estrito, até
  a janela `limite + L + 1`, os segredos omitidos e a marca de binário ou de corte;
- `Compose(status, decisão, corpoLido, limite)` → o `HttpToolResponseText` (desfecho e texto ao modelo).

`ReadAsync` (a execução) passa a ser `Decide` e, só se entregável, `ReadWindowAsync` e `Compose`: **o comportamento da
execução não muda** (não lê o que não entrega), e os testes dela passam sem asserção alterada. O teste (`apps/api`) lê
sempre (`ReadWindowAsync`), mostra o corpo ao operador, e compõe o texto ao modelo pela **mesma** `Compose`. O texto
ao modelo do teste e o da execução saem da mesma função com a mesma entrada.

O que fica fora da lib, em cada app: a autenticação, o prazo, o `HttpClient` e a classificação de exceção (destino
recusado, falha de token, rede, prazo) nos textos fixos de `HttpToolModelText`. Essa classificação é pequena e
depende de tipos de cada app (o `OAuthTokenException` do worker, o `OAuthTokenResult` do `apps/api`); o acordo dela
entre os dois apps é provado pelo teste de acordo (D11), e não por código compartilhado.

**O `RawHttpServer` em `tests/Shared` e o seletor de testes.** Hoje um arquivo de `tests/Shared` que o seletor não
conhece cai em "tudo". A regra 9 da #354 já existe para o caso exato de um arquivo de `tests/Shared` compilado por
`Compile Include`: mudar o `SharedPostgresServer.cs` roda a suíte completa de cada projeto que o vincula, e nenhuma
outra. Ela é estendida ao `RawHttpServer.cs` (os vinculados passam a ser uma lista): mudar o servidor falso roda as
suítes completas do `Buteco.Workers.Tests`, do `Buteco.Api.Tests` e do `CrossAppTaskStoreCompatibility.Tests`,
lidos dos `.csproj`. É a regra 9, e não um acréscimo como a A4 e a A5: os acréscimos são para um arquivo **lido** por
teste de outro projeto, e este é **compilado** por eles. O G5 dos testes do seletor passa a cobrir os dois arquivos,
com a linha na tabela esperada e no `docs/development.md`, conferida pelo próprio seletor. Guarda G93.

Alternativa descartada: o teste chamar o `HttpToolInvoker` do worker. O `apps/api` não referencia o `apps/workers`
(regra do projeto), e o invocador carrega o cache de token do processo do worker.

### D4. A requisição: a mesma montagem, e a exibição mascarada

A requisição é montada pelo `HttpToolRequestBuilder` com os argumentos conferidos e os valores fixos (os secretos
decifrados), exatamente como a execução. A autenticação é aplicada pelo serviço do teste como o `HttpToolInvoker`
faz: `Authorization: Bearer <credencial>`, o `AuthHeaderName` com a credencial, ou o `Bearer <access token>` no OAuth.

O operador recebe a requisição **enviada**, montada da mesma `HttpToolBuiltRequest`, com:

- método e URL completa, com cada valor fixo secreto (o texto e a forma escapada na URL) trocado por `********`;
- headers na ordem enviada: os de parâmetro (o secreto mascarado), `Accept`, e o da autenticação com o valor
  `********` (`Bearer ********` no Bearer e no OAuth); o `Content-Type` quando há body;
- o body enviado (nunca tem segredo: valor fixo não vai ao body).

A máscara é a `SecretMask` da prévia (`********`), a mesma em todo lugar do painel.

### D5. A resposta ao operador

- `status`, `durationMs` (do envio ao fim da leitura), `contentType`;
- `sizeBytes`: o `Content-Length` quando a API o manda; sem ele, os bytes lidos, com `sizeIsPartial` verdadeiro quando
  a leitura parou na janela;
- `body`: o corpo lido com o limite efetivo da operação e a omissão de segredo (D12 da #345: `[segredo omitido]`,
  forma literal e escapada em JSON), com `bodyTruncated`; **binário não é mostrado** (`body` nulo e `bodyIsBinary`
  verdadeiro). Sem resposta (destino recusado, rede, prazo, token), o bloco é nulo.

O corpo ao operador e o texto ao modelo saem da mesma leitura (D3): o operador vê o mesmo trecho que o modelo veria,
e, quando o modelo recebe o texto fixo, vê o corpo que motivou o texto fixo.

**O limite no stream (R4) vale igual, inclusive no 5xx e no não-JSON que a execução nem lê.** O teste lê sempre, mas
pela MESMA `ReadWindowAsync` da execução: o decodificador UTF-8 estrito, em blocos, até a janela `limite + L + 1`
(limite efetivo da operação, de 1.000 a 20.000; `L` o maior segredo), e para. Nunca `ReadAsStringAsync` nem
`LoadIntoBufferAsync`. O teto é o mesmo da execução, porque a função é a mesma. Corpo binário é descartado **sem ser
lido inteiro**: o primeiro byte inválido em UTF-8 (ou o `\0`) para a leitura e devolve só a marca de binário. Tudo
dentro do prazo único (D9): um corpo lento que nunca enche a janela termina no prazo. Cenários do `apps/api`: corpo
infinito `200` JSON e `500` JSON com limite 1.000 (termina bem antes do prazo, com o corte em 1.000 no corpo mostrado
e, no 200, no texto ao modelo); corpo binário infinito (um byte inválido e depois bytes sem fim: termina bem antes do
prazo, sem corpo mostrado). Guardas G91 e G92.

### D6. Confirmação de efeito colateral

`POST`, `PUT` e `PATCH` exigem `confirmSideEffects: true`. Sem ela (ausente ou falsa): `400` em `confirmSideEffects`,
e nada é enviado. `GET` não exige, e aceita o campo. A conferência vem antes da validação dos argumentos e antes de
qualquer decifra, para a recusa nunca depender de outra coisa.

### D7. Argumento inválido

Os argumentos são conferidos pelo `HttpToolArgumentValidator` contra a definição projetada do rascunho. Inválido:
**`200`**, sem nenhuma requisição, com o desfecho `InvalidArguments`, o texto ao modelo exatamente o da #345
(`HttpToolModelText.InvalidArguments`) e a lista `problems` (`path`, `rule`) para a tela apontar os campos. É `200`, e
não `400`, porque é o resultado do teste: é o que o modelo receberia. O `400` fica para o pedido malformado (rascunho
inválido, confirmação ausente, campo desconhecido).

### D8. OAuth: token novo a cada teste, sem cache

O teste pede o token pelo `OAuthTokenClient` do `apps/api`, com o caller `HttpToolTokenTester.Caller` (client
`HttpToolOAuthToken`), o mesmo do teste de token. **Não há cache no `apps/api`**, e o teste não cria um: um segundo
cache, com política de falha própria, era o que a #341 eliminou. Token novo também é o mais útil ao operador: o teste
mostra o que a configuração salva produz agora, e não um token de outro momento. O custo é um pedido de token por
teste, que é uma ação manual.

Diferença conhecida da execução: o worker reaproveita o token do cache dele e reenvia uma vez no 401 com token de
cache. Com token novo não há reenvio (o worker também não reenvia com token recém-obtido), e 401/403 no OAuth é o
texto fixo de autenticação nos dois.

### D9. Prazo e rede

Prazo efetivo = `TimeoutSeconds` do rascunho, ou o `DefaultTimeoutSeconds` da Ferramenta (1–30), num único
`CancellationTokenSource` cobrindo o pedido de token, a conexão, a espera da resposta e a leitura do corpo, como o D7
da #345. Client nomeado novo `HttpToolOperationTest`: `GuardedConnect.CreateHandler` (sem proxy, sem redirect, guarda
de destino com `Mcp:Destinations`), `ConnectTimeout` de 5 s, `Timeout` infinito, `ResponseHeadersRead`. Registro numa
função própria, que o teste de registro exercita.

### D10. Log e histórico

Nada vai a sessão de agente, task ou métrica. Uma linha por teste, evento `HttpToolOperationTested` (EventId 3310, a
faixa das Ferramentas no `apps/api`): o usuário que testou (claim `sub`, como o evento 3302), o id e o nome da
Ferramenta, o nome da função do rascunho, o método, o status (quando houve), a duração e o desfecho. **Sem o id da
operação** (a mesma condição da #345), sem URL, corpo, argumentos, headers, credencial, token, segredo ou exceção.

### D11. O acordo do R7: o teste e a execução contra o mesmo servidor

`HttpToolTestExecutionAgreementTests` em `tests/CrossAppTaskStoreCompatibility.Tests`, que referencia os dois apps:
a mesma operação, gravada pelo `apps/api`, é chamada pelo serviço de teste do `apps/api` e pelo `HttpToolInvoker` do
worker (resolvido pelo `HttpToolSetResolver` real), com os mesmos argumentos, contra o mesmo servidor falso de linha
bruta. Para cada linha da tabela do D11 da #345 (2xx JSON, 4xx JSON, corte, vazio, não-JSON, binário, 3xx, 5xx,
destino recusado, rede, prazo, falha de token), afirma: a mesma linha de requisição bruta, os mesmos headers (fora a
autenticação, mascarada só na exibição), e **o mesmo texto ao modelo**. O `RawHttpServer` sai de
`apps/workers/tests` para `tests/Shared` e é ligado por `Compile Include` nos projetos que o usam (o idioma do
`NginxRouting.cs`).

### D12. O resultado e o motivo que atravessa para o frontend

```json
{
  "outcome": "Delivered",
  "request": { "method": "GET", "url": "...", "headers": [{ "name": "...", "value": "..." }], "body": null },
  "response": { "status": 200, "durationMs": 120, "contentType": "application/json", "sizeBytes": 18,
                "sizeIsPartial": false, "body": "{...}", "bodyTruncated": false, "bodyIsBinary": false },
  "modelText": "HTTP 200\n{...}",
  "problems": []
}
```

`outcome` é o enum `HttpToolOperationTestOutcome`, pelo nome do membro: `Delivered`, `DeliveredTruncated`, `NotJson`,
`Redirect`, `ServerError`, `InvalidArguments`, `DestinationBlocked`, `AuthenticationFailed`, `NetworkFailure`,
`Timeout`, `SavedConfigurationInvalid` (a Ferramenta salva não pode ser usada: credencial ausente ou que não decifra,
configuração OAuth inutilizável; `modelText` nulo, porque nesse caso a execução tira a Ferramenta do conjunto e o
modelo não recebe nada). Atravessa para o frontend: **nesta change, só o teste de serialização** (os nomes, um a um,
como a #342 fez com o `HttpToolTokenTestFailureReason`); o acordo com a lista da tela nasce na #348. `request` é nulo
quando nada foi enviado; `response`, quando não houve resposta.

### D13. Papéis

As duas rotas são de Admin e Operador (`Operate`), como a prévia do rascunho; o Leitor recebe `403`. Linhas novas na
`RoleRoutes` e delta em `route-roles`.

### D14. Árvore de pastas

```
libs/HttpToolContract/
  HttpToolResponseReader.cs            (Decide, ReadWindowAsync, Compose; ReadAsync sobre os três)
libs/HttpToolContract.Tests/
  HttpToolResponseReaderTests.cs       (casos novos dos três passos; os existentes sem asserção alterada)
apps/api/src/Buteco.Api/HttpTools/Testing/
  HttpToolOperationTestEndpoints.cs    (as duas rotas)
  HttpToolOperationTestRequest.cs      (o corpo, com JsonUnmappedMemberHandling.Disallow)
  HttpToolOperationTestResponse.cs     (D12)
  HttpToolOperationTestOutcome.cs      (o enum)
  HttpToolOperationTester.cs           (o serviço: valida, decifra, monta, autentica, envia, lê, compõe, mascara)
  HttpToolOperationTestHttpClient.cs   (o registro do client HttpToolOperationTest)
  HttpToolOperationTestLog.cs          ([LoggerMessage] 3310)
apps/api/src/Buteco.Api/Auth/RoleRoutes.cs   (duas linhas)
apps/api/src/Buteco.Api/Program.cs           (o registro)
apps/api/tests/Buteco.Api.Tests/HttpTools/
  HttpToolOperationTestTests.cs (+ parciais)   (contra o servidor falso; ApiFactoryFixture, banco do template)
  HttpToolOperationTestOutcomeWireTests.cs     (U)
tests/Shared/RawHttpServer.cs                  (movido de apps/workers/tests)
tests/CrossAppTaskStoreCompatibility.Tests/HttpToolTestExecutionAgreementTests.cs
docs/inventario-testes.md, 01, 02, CHANGELOG
```

### D15. Testes e guardas

**Baseline (convenção 19)** num worktree limpo em `07e2792`, todas as suítes, uma de cada vez pelo lock. **Guardas
G1–G75** de novo na árvore do início e na da change (os que miram arquivo que esta change move ou muda são
reapontados e registrados). **Guardas novos**, cada um com só o defeito nomeado, cópia com sha256, `os.utime` e build
limpo depois:

| G | defeito reintroduzido | reprova em |
|---|---|---|
| G76 | o destino lido do pedido (`baseUrl` aceito e usado) | destino alterado: recusado e nada enviado |
| G77 | campo desconhecido ignorado | destino alterado |
| G78 | `confirmSideEffects` não conferido | POST sem confirmação |
| G79 | argumento inválido enviado mesmo assim | argumento inválido, nenhuma conexão |
| G80 | credencial exibida sem máscara | sentinela na requisição mostrada |
| G81 | valor fixo secreto exibido sem máscara | sentinela na URL mostrada |
| G82 | corpo ao operador sem a omissão de segredo | servidor que ecoa |
| G83 | texto ao modelo composto fora da `Compose` da lib (5xx com corpo) | acordo do R7 |
| G84 | `ReadAsync` lendo antes de decidir | os testes de não-leitura da lib |
| G85 | client sem `GuardedConnect` | destino recusado |
| G86 | `AllowAutoRedirect` verdadeiro | redirect seguido |
| G87 | prazo só no envio | corpo lento |
| G88 | log com o id da operação | registro pelo nome |
| G89 | rota aberta ao Leitor | matriz de papéis |
| G90 | token de cache (um cache novo no `apps/api`) | dois testes seguidos pedem dois tokens |
| G91 | o teste lendo o corpo por `ReadAsStringAsync` | corpo infinito no teste (tempo e corte) |
| G92 | a leitura seguindo depois do primeiro byte inválido | corpo binário infinito no teste |
| G93 | o `RawHttpServer.cs` fora da regra 9 do seletor | os testes do seletor (G5 e a tabela esperada) |

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10).

- **V2 — o teste alcança outro host** → o destino só da linha salva, o contrato sem campo de destino e campo
  desconhecido recusado (D1); o path validado e a URL reconferida (#343, #345); cenário com `baseUrl` e
  `oauthTokenUrl` no pedido de um Operador: `400` e o servidor falso não recebe nada; G76, G77.
- **R7 — o teste mostra outro texto ao modelo** → a mesma `Compose` (D3) e o acordo contra o mesmo servidor (D11),
  um caso por linha do D11; G83, G84.
- **V7 — segredo na exibição ou no log** → máscara na requisição mostrada (D4), omissão no corpo (D5), log sem valor
  (D10); sentinelas na credencial e num valor fixo secreto de query, com servidor que ecoa; G80–G82, G88.
- **R4 — resposta grande, agora também no 5xx e no não-JSON** → o teste lê pela mesma `ReadWindowAsync` da execução,
  com o mesmo teto, e descarta o binário no primeiro byte inválido (D5); corpos infinitos 200, 500 e binário no teste
  do `apps/api`, afirmando o tempo e o corte; G91, G92.
- **Mudar o servidor falso compartilhado sem rodar quem o usa** → a regra 9 do seletor estendida ao `RawHttpServer.cs`
  (D3); G93.
- **Efeito colateral sem querer** → `confirmSideEffects` obrigatório (D6), antes de qualquer outra coisa; POST sem a
  confirmação: `400` e o servidor falso não recebe nada; G78.
- **Mostrar o corpo de 5xx ao operador** → mesmo host aprovado, mesmo limite e omissão (D2, D5); o texto ao modelo
  continua o fixo, afirmado no mesmo caso.
- **Token pedido a cada teste** → ação manual; um teste que dispare muitos pedidos de token é o mesmo custo do teste de
  token que já existe. G90 prende a ausência de cache.
- **Mudar a lib regredir a execução** → `ReadAsync` sobre os três passos, sem ler o que não entrega; os testes da
  #345 na lib e no worker passam sem asserção alterada (parada); G84.
- **O teste roda contra uma API real com efeito** → a confirmação, e o texto da tela (#348) dizendo que a chamada é
  real. O `apps/api` não tem como desfazer o efeito.

## Divergências da implementação (convenção 9)

1. **O pedido é lido como JSON cru** (D1; achado da 1.1): com o `JsonUnmappedMemberHandling.Disallow` no tipo, o
   leitor do framework responderia `400` sem nomear o campo. A rota recebe o corpo como `JsonElement`, aceita só
   `operation`, `arguments` e `confirmSideEffects`, e devolve o campo recusado no `ValidationProblem`.
2. **Campo desconhecido também dentro de `operation`**: o rascunho é desserializado com
   `UnmappedMemberHandling.Disallow`, então `operation.baseUrl` é `400` como `baseUrl` na raiz.
3. **A resposta ganhou `message`** (D12): a explicação do `SavedConfigurationInvalid` (credencial ausente ou que não
   decifra, configuração OAuth inutilizável), sem valor; nula nos outros desfechos.
4. **O servidor falso em `tests/Shared`** ganhou o namespace `Buteco.Tests.Shared`, o dos outros dois arquivos de lá.
5. **No acordo do R7, o caso de rede**: com a conexão que cai sem resposta, o `HttpClient` reenvia sozinho, igual nos
   dois caminhos (8 requisições, 4 de cada). O acordo afirma que todas as requisições recebidas são a mesma, e não
   que são duas.
6. **Os guardas como foram montados**: o G76 é o rascunho aceitando campo desconhecido (o defeito que deixaria um
   destino entrar no pedido; o serviço não tem onde usá-lo, e o pedido precisa reprovar antes); o G88 é uma linha de
   log com o id da operação na rota (o serviço não conhece o id); o G90 é um token guardado em campo estático do
   serviço. O G55 e o G56 da #345 foram reapontados para a leitura em três passos.

## Migration Plan

Sem migração, sem variável nova. O client `HttpToolOperationTest` usa as opções de destino que o `apps/api` já tem
(`Mcp:Destinations`). Rollback: voltar a imagem do `api`; as rotas somem e nada persistido depende delas.

## Open Questions

Nenhuma de produto em aberto. Decisões tomadas aqui que o dono pode querer rever: a Ferramenta inativa pode ser
testada (D1); argumento inválido é `200` com o desfecho, e não `400` (D7); token novo a cada teste (D8); campo
desconhecido no pedido é `400` para todos os papéis (D1).

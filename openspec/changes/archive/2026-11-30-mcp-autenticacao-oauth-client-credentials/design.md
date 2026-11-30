## Context

`McpServerAuthType { None, BearerToken, CustomHeader }` existe duplicado em
`apps/api/src/Buteco.Api/McpServers/Entities/McpServerAuthType.cs` e
`apps/workers/src/Buteco.Workers/Mcp/Entities/McpServerAuthType.cs`. O nome do
membro é o contrato no JSON (`JsonStringEnumConverter`) e na coluna `AuthType`
(`HasConversion<string>()` em `apps/api`; conversor tolerante
`ParseKnownAuthType` em `apps/workers`, D5 da #160).

A credencial dos dois tipos atuais é estática: `apps/api` a cifra em
`EncryptedCredential` (AES-GCM) e as duas pontas a mandam em
`HttpClientTransportOptions.AdditionalHeaders`, montado uma vez por transporte:

- `McpConnectionTester.BuildTransport`
  (`apps/api/.../McpServers/Connectivity/McpConnectionTester.cs:113-144`). É o
  ponto único de quatro caminhos: `POST /mcp-servers/test`, `POST
  /mcp-servers/{id}/test`, `GET /mcp-servers/{id}/tools` e o handshake do `PUT
  /agents/{id}/mcp-servers`, que põe a mensagem no `detail` de um 502;
- `McpTransportFactory.BuildTransport`
  (`apps/workers/.../Mcp/McpTransportFactory.cs:59-86`), chamado por
  `McpToolSetResolver.ResolveAsync`. O `HttpClient` nomeado `McpToolExecution`
  (`PooledConnectionLifetime` 30 s, `ConnectTimeout` 5 s) é **um só para todos
  os servidores**. O resolver é singleton (`Program.cs:57`) e roda com o lock de
  contexto em posse (`AgentExecutionService.cs:345`).

A #161 pede um quarto tipo, em que o operador informa o `client_id`, o
`client_secret` e a URL do endpoint de token. A plataforma obtém o access token
pelo grant `client_credentials`, guarda em cache, renova e o envia ao servidor
MCP nos dois apps. A issue já fixou: token em memória, por processo e por
`McpServer`, nunca persistido; renovação single-flight por `McpServer`, com
teste que reprova sem a coordenação; motivo de falha novo que separe "o
endpoint de token recusou o cliente" de "o servidor MCP recusou o token"; e
authorization code fora do escopo.

O dono confirmou (pergunta antes do design, 24/11/2026) que **a URL é só a do
endpoint de token**. A discovery fica como alternativa avaliada (D2).

Três gatilhos pendurados disparam aqui e têm resposta explícita: o D2 da #160
(onde moram os parâmetros não secretos), respondido no D4; o D6 da #160 (os dois
`BuildTransport` duplicados), respondido no D14; e o comentário com gatilho em
`McpServerForm.tsx:441-454`, respondido no D13.

### Verificações (convenção 6)

Feitas antes de qualquer decisão, sobre `main` em `4e44dd3`. Os programas de
medição ficaram fora do repositório, no espaço de trabalho da sessão, e não são
artefato desta change. Cada item cita a fonte da leitura
ou o resultado medido.

**V1. O OAuth do SDK não serve para `client_credentials`.** Fonte: `ilspycmd`
sobre `ModelContextProtocol.Core.dll` 2.0.0 (`lib/net10.0`), mais um servidor MCP
Streamable HTTP falso num `HttpMessageHandler`.

- Existe `HttpClientTransportOptions.OAuth` (`ClientOAuthOptions`), e com ele o
  transporte passa a usar `ClientOAuthProvider` (`HttpClientTransport.cs:61-69`),
  que é `internal sealed`.
- `ClientOAuthOptions.RedirectUri` é `required`. Sem ela o construtor lança
  ("ClientOAuthOptions.RedirectUri must configured.", linha 173).
- As únicas concessões são `authorization_code` (linha 725) e `refresh_token`
  (linha 636). `token-exchange` e `jwt-bearer` existem em
  `IdentityAssertionGrant`, fora do transporte. **Não há
  `grant_type=client_credentials`.** `BindClientCredentialsToAuthorizationServer`
  (linha 1307) é privado e trata de amarrar id e secret ao servidor de
  autorização, não da concessão. **Refuta a leitura de strings da issue.**
- **Medido:** com `ClientId` e `ClientSecret` configurados, e o servidor de
  autorização anunciando `grant_types_supported: ["client_credentials"]`, o SDK
  chamou o callback interativo com uma URL de `response_type=code` e PKCE. O
  handler padrão faz `Console.ReadLine()`.
- A discovery é obrigatória: no 401, o SDK usa o `resource_metadata` do
  `WWW-Authenticate` ou `/.well-known/oauth-protected-resource`. Depois busca
  `/.well-known/oauth-authorization-server` ou `openid-configuration`, e na falta
  dos dois usa `{autoridade}/token` (`BuildDefaultAuthServerMetadata`, linha 571).
  **Não há como informar o endpoint de token.**
- O método de autenticação do cliente é o primeiro de
  `token_endpoint_auth_methods_supported` (linha 449), sem opção pública. O
  `InMemoryTokenCache` é `internal`, e `TokenContainer.IsExpired` não tem
  margem.
- Pré-carregar um `ITokenCache` próprio com um token obtido fora do SDK
  funciona (todas as requisições saíram com o Bearer, medido). Mas exige um
  `RedirectUri` fictício, e num 401 com o mesmo token o SDK volta à discovery e
  ao callback interativo.
- `OAuth` combinado com `Authorization` em `AdditionalHeaders`: **toda**
  requisição saiu duas vezes, a primeira com o header estático (401) e a
  segunda com o token do OAuth (medido). Os dois nunca se combinam.

**V2. Onde injetar o token.** Fonte: o mesmo decompilado e duas medições.

- `AdditionalHeaders` é lido **a cada requisição**. `CopyAdditionalHeaders` roda
  no POST (`StreamableHttpClientSessionTransport.cs:170`), no GET de stream
  (`:327`) e no DELETE (`:439`), e o transporte guarda a referência das opções,
  sem cópia. **Medido:** mutar o valor, trocar a referência por um `Dictionary`
  novo ou usar um `ConcurrentDictionary`, tudo valeu na requisição seguinte, na
  mesma sessão (`TOKEN-1` a `TOKEN-4` com o mesmo `Mcp-Session-Id`). Mutar um
  `Dictionary` comum durante uma requisição concorrente não foi medido.
- O SDK não tem gancho público por requisição. `McpHttpClient.SendAsync` é
  `internal virtual`, e o `HttpRequestMessage` nasce dentro do SDK (`:163`),
  então `HttpRequestMessage.Options` não é alcançável. `HttpClientTransport`
  aceita um `HttpClient` no construtor (`:54`).
- **Medido, `DelegatingHandler` por servidor:** um handler interno compartilhado
  e um `HttpClient` por servidor com um handler que anexa o Bearer. Chamadas
  paralelas a dois servidores não misturaram tokens, e um token vencido foi
  renovado e a requisição repetida reaproveitando `request.Content`.
- **Medido com o `IHttpClientFactory` real** (`Microsoft.Extensions.Http`
  10.0.10, o registro de `McpTransportFactory.AddHttpClient` reproduzido):
  `IHttpMessageHandlerFactory.CreateHandler("McpToolExecution")` embrulhado num
  `DelegatingHandler` por servidor. Dois embrulhos concorrentes receberam
  `TOKEN-A` e `TOKEN-B`, cada um o seu. Descartar os dois embrulhos com
  `disposeHandler: true` **não** derrubou o handler do factory, e o embrulho
  seguinte e o client nomeado continuaram funcionando. O `ConnectTimeout`
  chegou pelo embrulho: IP sem rota falhou em 5,0 s com "A connection could not
  be established within the configured ConnectTimeout".

**V3. Especificação MCP lida na fonte.**

- Revisão vigente: `2026-07-28`, segundo
  https://modelcontextprotocol.io/specification/versioning ("The current
  protocol version is 2026-07-28"), lida em 24/11/2026.
- https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization:
  - "Authorization is OPTIONAL for MCP implementations";
  - o cliente "MUST use OAuth 2.0 Protected Resource Metadata for authorization
    server discovery" e "MUST support both discovery mechanisms" (RFC 8414 e
    OIDC Discovery);
  - `resource` (RFC 8707) "MUST be included in both authorization requests and
    token requests", "MUST identify the MCP server", "MUST use the canonical
    URI", e "MCP clients MUST send this parameter regardless of whether
    authorization servers support it". A RFC 8707 §2.2 diz que o parâmetro vale
    "for all grant types" no endpoint de token. O MUST do MCP é mais forte que o
    MAY da RFC 8707 §2;
  - o token vai em "Authorization: Bearer" e "MUST be included in every HTTP
    request from client to server". "Access tokens MUST NOT be included in the
    URI query string";
  - o servidor responde 401 a token inválido ou vencido. Para 403
    `insufficient_scope`, o cliente `client_credentials` "MAY attempt the
    step-up authorization flow or abort the request immediately", com "retry
    limits" (SHOULD);
  - nada sobre cache, `expires_in` ou repetição depois de um 401 por token
    vencido.
- Extensão `io.modelcontextprotocol/oauth-client-credentials`. **Corrigida na
  revisão do dono (24/11/2026):** a primeira redação dizia que "a URL de
  rascunho dá 404" e que a extensão "está publicada como estável", sem dizer que
  o texto é um só. Relida no repositório `modelcontextprotocol/ext-auth` (`main`
  em `15ca394`), pelo `raw.githubusercontent.com` e pela API do GitHub:
  - `specification/draft/oauth-client-credentials.mdx`, a URL do prompt, dá
    **404** hoje no `main`, tanto em `raw.githubusercontent.com` quanto em
    `github.com/.../blob/main/...`. Foi essa a URL que respondeu 404 na primeira
    leitura. O arquivo **existiu** nesse caminho até o commit `a90221ae`, de
    23/10/2026, "Move OAuth Client Credentials to stable", que o renomeou para
    `specification/stable/oauth-client-credentials/draft/oauth-client-credentials.mdx`
    e criou ao lado `specification/stable/oauth-client-credentials/2026-07-28/oauth-client-credentials.mdx`,
    de onde saiu o "estável" da primeira leitura. A mensagem do commit diz: "SEP-3392
    classifies both ext-auth extensions as Stable. The text is unchanged apart
    from the protocol revision in the Info line." Medido: o arquivo anterior à
    mudança (`a90221ae~1:specification/draft/...`) e a cópia `stable/.../draft/`
    são **idênticos** (163 linhas, `Protocol Revision: draft`). A cópia
    `2026-07-28` difere deles **só** na linha 7 (`Protocol Revision: 2026-07-28`).
    A versão de 163 linhas marcada `draft` que o dono abriu é esse texto, e um
    `blob/main` no caminho antigo não a serve mais no `main` atual. Fica a
    suspeita de cache ou de outra ref no navegador, sem conferência;
  - **status:** estável na revisão `2026-07-28` (SEP-3392, pelo commit acima), com
    uma cópia de trabalho `draft` para a próxima revisão, de texto igual hoje;
  - é "OPTIONAL". O cliente "MUST authenticate using one of these methods": JWT
    (RFC 7523, "RECOMMENDED") ou "a Client Secret transmitted in the request
    content as defined in OAuth 2.1 Section 2.4.1". **Lido o OAuth 2.1
    (`draft-ietf-oauth-v2-1-13`, §2.4.1):** o servidor de autorização "MUST
    support the client including the client credentials in the request body
    content" e "MAY support the HTTP Basic authentication scheme". **É o inverso
    do RFC 6749 §2.3.1** (V4), onde o Basic é MUST e o corpo NOT RECOMMENDED;
  - **inconsistência dentro da extensão:** o metadado do servidor de
    autorização "MUST include at least one of" `private_key_jwt` ou
    `client_secret_basic` em `token_endpoint_auth_methods_supported`. O cliente
    com secret manda no corpo, e o servidor é obrigado a anunciar `basic`;
  - o exemplo de pedido com secret é `grant_type=client_credentials`,
    `client_id`, `client_secret`, `resource` e `scope`;
  - o fluxo descrito descobre o servidor de autorização. O texto não diz que o
    endpoint de token pode ser configurado;
  - não define cache, `expires_in`, renovação, refresh nem 401 no meio da sessão.
    O único texto sobre token é "MUST follow OAuth 2.1 security best practices"
    com atenção a "Token storage and handling".
  - **O que a correção muda:** nada no D2 nem no D3. O texto normativo é o mesmo
    nas duas cópias, e as duas decisões se apoiam no conteúdo, não no status. O
    D2 recusa a discovery que o fluxo descreve, e o D3 já tratava o secret no
    corpo como opção real. Nenhum requisito ou cenário dos deltas cita o status
    ou a revisão da extensão (conferido por busca nos três deltas). A leitura do
    OAuth 2.1 acrescenta um ponto ao D3: a tensão com o padrão Basic que o dono
    fixou no protótipo, decidida pelo dono no fechamento (D3).

**V4. Pedido e resposta do endpoint de token.** Fontes: RFC 6749 lida no texto
(https://www.rfc-editor.org/rfc/rfc6749.txt), RFC 6750 e RFC 8707 lidas na fonte,
e três medições.

- §2.2: "The client identifier is not a secret".
- §2.3.1: o id e a senha são "encoded using the
  application/x-www-form-urlencoded encoding algorithm per Appendix B" antes de
  virar usuário e senha do Basic. "The authorization server MUST support the HTTP
  Basic authentication scheme". No corpo, "is NOT RECOMMENDED".
- §3.2: "MAY include an application/x-www-form-urlencoded formatted ... query
  component, which MUST be retained"; "MUST NOT include a fragment component";
  e o servidor "MUST require the use of TLS".
- §5.1: `access_token` e `token_type` são REQUIRED, e `token_type` "Value is case
  insensitive". `expires_in` é RECOMMENDED: "If omitted, the authorization server
  SHOULD provide the expiration time via other means or document the default
  value". §4.4.3: "A refresh token SHOULD NOT be included".
- §5.2: erro é 400 "unless specified otherwise", com `error` REQUIRED. Para
  `invalid_client` com o cliente autenticado pelo header, "MUST respond with an
  HTTP 401". Apêndice A.7/A.8: `error` e `error_description` são `1*NQSCHAR`.
- §7.1: "The client MUST NOT use an access token if it does not understand the
  token type".
- Apêndice A.1/A.2: `client-id` e `client-secret` são `*VSCHAR` (`%x20-7E`).
  A.4: `scope-token = 1*NQCHAR`, separados por um espaço.
- RFC 6750 §2.1: `b64token = 1*( ALPHA / DIGIT / "-" / "." / "_" / "~" / "+" / "/" ) *"="`.
- RFC 8707 §2: `resource` "MUST be an absolute URI", "MUST NOT include a
  fragment component", "SHOULD NOT include a query component". O servidor
  recusa com `invalid_target` (em minúscula, não normativo).
- **Medido, codificação do `client_secret_basic`** com o id `cliente:1 é` e o
  secret `s3+cr/et=%&: ç~`. A codificação de formulário antes do Base64 dá
  `cliente%3A1+%C3%A9:s3%2Bcr%2Fet%3D%25%26%3A+%C3%A7%7E`. O Base64 ingênuo do
  id cru faz o servidor separar o usuário no primeiro `:` e ler `cliente`. O
  `FormUrlEncodedContent` codifica `~` cru, e `WebUtility.UrlEncode` como `%7E`.
  As duas são decodificadas igual.
- **Medido, redirect do endpoint de token:** com `AllowAutoRedirect` no default,
  um **307** para outro host fez o .NET reenviar o POST **com o corpo**. O segundo
  host recebeu `grant_type=client_credentials&client_secret=SEGREDO-POST`. O
  header `Authorization: Basic` não foi reenviado. Um 302 virou GET sem corpo.
  Com `AllowAutoRedirect = false`, o 307 voltou como resposta e nada saiu.
- **Medido, token com CR/LF:** `new AuthenticationHeaderValue("Bearer",
  "tok\r\nX-Injetado: 1")` lança `FormatException` ("New-line or NUL characters
  are not allowed in header values"). Pelo `AdditionalHeaders`
  (`TryAddWithoutValidation`), o mesmo valor sai cru e injeta header (V4 da
  #160).

**V5. 401 no meio da execução.** Fonte: o mesmo servidor falso do V1.

- `tools/call` com sessão aberta respondendo 401, com ou sem `WWW-Authenticate:
  Bearer error="invalid_token"`, vira `HttpRequestException` com `StatusCode =
  Unauthorized` e a mensagem `Response status code does not indicate success:
  401 (Unauthorized).` A sessão continua utilizável depois.
- **Com corpo, o corpo entra na mensagem:** `... 401 (Unauthorized). Response
  body: token TOKEN-1 rejected for tenant x` (até 1024 caracteres,
  `HttpResponseMessageExtensions.CreateHttpRequestException`). Vale para
  qualquer status de erro, e para corpo JSON-RPC também.
- 401 no `CreateAsync`: com `ProtocolVersion` nulo, como no repositório, o
  primeiro POST é `server/discover`. O 401 nele **não** cai para `initialize`,
  porque só `McpProtocolException` dispara o fallback (`McpClientImpl.cs:474`). No
  modo AutoDetect, o SDK ainda tenta SSE por GET, com o mesmo header, e embrulha
  as duas falhas. A mais externa mantém `StatusCode = Unauthorized`.
- **Token novo com o mesmo `Mcp-Session-Id`: o SDK não se importa** (V2). Se a
  sessão sobrevive à troca é decisão do servidor. O SDK só dá a sessão por
  expirada com 404.
- Duração de execução frente a token de vida curta: não medida. O D5 tira essa
  dependência, porque o token é conferido a cada requisição, e não só na
  resolução.

**V6. Caminhos de vazamento.** Fontes: o código de cada app e medições.

- O que **já protege**:
  - `HttpRequestException` de conexão traz só `host:porta`, sem userinfo nem
    query. Medido com `http://user:pa55@127.0.0.1:1/token?client_secret=QS`:
    `Connection refused (127.0.0.1:1)`. O mesmo vale para DNS;
  - o 500 do SDK não leva a URL (medido);
  - os headers estão redigidos no log do `HttpClient` pelo default do .NET 9+.
    Os guardas `HttpClientHeaderRedactionTests` existem nos dois apps, para os
    clients nomeados atuais.
- O que **vaza hoje** e alcança o tipo novo:
  - o corpo da resposta de erro do servidor MCP (V5) entra em `exception.Message`.
    Ele vai para o `LogWarning(exception, …)` de `McpToolSetResolver.cs:116-121` e
    `:146-151`. Em `apps/api`, vai para a resposta HTTP no ramo `HostUnreachable`
    e `Unknown` de `McpConnectionTester.cs:39,43,69,73`. O ramo 401/403 já usa
    texto fixo. Um servidor que ecoe o token o grava no log;
  - o redirect do endpoint de token (V4) reenvia o secret;
  - sem `Name` explícito, `transport.Name` vira `Endpoint.ToString()`, com
    userinfo e query (medido). Os dois apps já definem `Name`;
  - `CopyAdditionalHeaders` lança com o **valor** do header quando o nome é
    recusado (V2 da #160). Não alcança `Authorization`, que é aceito.
- O que **o tipo novo acrescenta**:
  - `error_description` é texto livre do servidor de autorização;
  - a URL de token pode ter userinfo ou query;
  - o access token vem de terceiro, sem garantia de forma (CR/LF, V4).

**V7. Latência sob o lock de contexto.** Medido com um listener TCP que aceita a
conexão e nunca responde:

- `HttpClient.Timeout` default: 100 s;
- só com `ConnectTimeout` de 5 s, o POST continuou pendente depois de 8 s. A
  conexão se estabeleceu, e o prazo de conexão não limita a resposta;
- com `CancelAfter(5 s)`: `TaskCanceledException` em 5,0 s.

O orçamento é o da spec `workers-outbound-connect-timeout`: a mensagem seguinte
da conversa desiste do lock em 30 s, e o limite vale **por chamada**. Hoje um
servidor MCP cujo TLS não completa custa ~15 s (sonda `server/discover` e
`initialize`, 5 s de conexão cada, medido na #46). Com um pedido de token
pendurado antes, seriam 100 s. Com 5 s de prazo total, o servidor OAuth no pior
caso custa ~20 s.

**V8. Destino do segredo ao editar.** Lido em
`UpdateMcpServerCommandHandler.cs:26-36` e `McpServer.UpdateDetails`: a
credencial só é limpa quando o `AuthType` muda ou vai para `None`. A `Url` não
entra na regra. **Confirmado:** nos tipos existentes, a credencial salva
continua sendo usada depois que a URL muda. É **achado de segurança dos tipos
existentes, fora do escopo**, tratado pela regra de achados de segurança desta
change (seção "Achados fora do escopo"). O detalhe fica fora deste documento, que
vai para o repositório público no PR. Para o tipo novo, a regra equivalente
nasce na própria change (D6).

**V9. URL de saída controlada pelo operador.** Lido em
`McpServerEndpoints.cs:182-218`: a `Url` só é conferida como não vazia. Medido:
`new Uri("abc")` lança `UriFormatException`, e `McpConnectionTester.TestAsync`
chama `BuildTransport` fora do `try` (`:28`). `POST /mcp-servers/test` com
`"abc"` responde 500. Também não há regra de esquema nem de destino para a URL
do servidor MCP, o que é **achado de segurança fora do escopo**, tratado como o
da V8 e sem detalhe aqui. **O 500 é defeito comum, fora do escopo** (ver "Achados
fora do escopo"). O mínimo para a URL de token entra aqui (D7).

**V10. O caminho de migração do D2 da #160 quebra o rollback.** O D2 da #160 diz
que migrar `AuthHeaderName` para um jsonb `AuthSettings` "é um `UPDATE` e um
`DROP`, sem perda". Sem perda de dado, sim. Mas o `apps/workers` da v1.0.0
(publicada em 19/11/2026, tag `v1.0.0`) mapeia a coluna `AuthHeaderName` no
modelo espelho, conferido com `git show v1.0.0:apps/workers/...`. O EF Core
projeta toda coluna mapeada, e a consulta dos vínculos em `McpToolSetResolver`
está fora do `try` por servidor (V6 da #160). Um `DROP` da coluna faria o
rollback do `apps/workers` falhar em **toda** resolução de tools com servidor
vinculado, não só nas do tipo novo. Isso foi lido no mapeamento, não medido.

**V11. A tolerância do D5 da #160 está implantada.** `f505114` (commit da #160)
é ancestral de `v1.0.0` (`git merge-base --is-ancestor`), e
`ParseKnownAuthType` está no `AppDbContext` do `apps/workers` da tag. Um
`apps/workers` v1.0.0 que leia `"OAuthClientCredentials"` exclui só aquele
servidor.

**V12. Precedente de client credentials.** Lido em
`apps/inbox/src/Buteco.Inbox/Auth/ServiceAccessTokenSource.cs` (cópia deliberada
em `apps/connectors`) e na spec `service-client-credentials`. A forma serve e é
reaproveitada como forma, não como código:

- cache até a margem;
- `SemaphoreSlim` com reconferência do cache depois de entrar;
- espera de 10 s depois da falha, conferida dentro do semáforo;
- `Invalidate(token)` que só descarta se o token ainda for o do cache;
- `TimeProvider` e um `Schedule` para os testes;
- log sem segredo.

O que **não** serve aqui:

- um cliente só com configuração estática. Aqui é um por `McpServer`, com
  configuração editável em runtime, então o cache precisa de chave e de
  invalidação por configuração;
- `scope` constante e `BaseAddress` fixo;
- nem `resource` nem Basic;
- toda falha vira uma `HttpRequestException` genérica. Aqui a classificação é
  contrato (D12);
- `expires_in` ausente é falha. Aqui é resposta válida pela RFC (D8).

**V13. O que os servidores de autorização fazem com `resource` e `audience`**
(revisão do dono, A3). O dono respondeu que **cada serviço MCP pode usar um
servidor de autorização diferente**, então o tipo precisa funcionar com mais de
um. Lido na documentação oficial, e no código-fonte no caso do Keycloak:

| servidor | `resource` no `client_credentials` | audiência | fonte |
|---|---|---|---|
| Microsoft Entra ID v2.0 | a página do fluxo **não lista** `resource` entre os parâmetros; o catálogo de erros tem "AADSTS901002: The 'resource' request parameter isn't supported." A página não liga o erro a um endpoint, então a recusa pelo v2 é **inferência forte, não leitura literal** | no `scope`: "the resource identifier (application ID URI) of the resource you want, suffixed with `.default`", "Required" | learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-client-creds-grant-flow e .../reference-error-codes |
| Auth0 | aceito **só** como "alternative to `audience` when the tenant's Resource Parameter Compatibility Profile is set to `compatibility`"; fora disso, não documentado | `audience`, marcado "required": "The unique identifier of the target API you want to access." | auth0.com/docs/api/authentication/client-credential-flow/get-token |
| Keycloak 26.8.2 | tratado por `ResourceIndicatorsPostProcessor`, ativo só com `Profile.Feature.RESOURCE_INDICATORS`, que é `Type.EXPERIMENTAL` (desligado por padrão). Desligado, o `TokenEndpoint.checkParameters` só confere tamanho, e o `resource` é ignorado. **Ligado, um `resource` que não bate com a audiência do token responde `invalid_target`** (`ResourceIndicatorsPostProcessor.java:66-67`) | por mapper de audiência no realm; o `resource`, ligado o recurso, precisa bater com ela | `services/.../resourceindicators/ResourceIndicatorsPostProcessor*.java` e `common/.../Profile.java:208`, tag `26.8.2` |
| Okta (custom AS) | `resource` aparece no schema do `/token`, mas o texto o liga ao `/authorize` original; nada o descreve para `client_credentials`. **Não confirmado** | `scope` customizado, obrigatório no fluxo ("Must be at least one custom scope") | developer.okta.com/docs/guides/implement-grant-type/clientcreds/main/ e a referência `tokencustomas` |

Não confirmado em nenhuma fonte: o erro exato do Auth0 sem `audience`, e se
algum dos quatro recusa parâmetro desconhecido em geral. **Consequência:** com
`resource` sempre enviado e sem `audience`, o tipo não atende ao Entra (recusa
provável) nem ao Auth0 (audiência obrigatória ausente), e no Keycloak depende de
um recurso experimental estar desligado. Decide o D3 revisado.

**V14. A sessão MCP sobrevive à troca de token** (revisão do dono, B3). Medido
com o servidor real `ModelContextProtocol.AspNetCore` 2.0.0, autenticação JWT
Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.0), e o cliente
`ModelContextProtocol.Core` 2.0.0 com um `DelegatingHandler` que troca o token
(programa e saídas fora do repositório, no espaço de trabalho da sessão).

- O servidor não guarda o token. Ele grava, no `initialize`, um
  `UserIdClaim(Type, Value, Issuer)` tirado de `NameIdentifier`, `sub` ou `Upn`,
  nessa ordem (`StreamableHttpHandler.GetUserIdClaim`, linhas 604–616). Depois
  compara esse valor em toda requisição da sessão (`StreamableHttpSession.HasSameUserId`,
  linhas 132–135; `GetSessionAsync`, linhas 359–361).
- **Token novo com o mesmo `sub` e o mesmo `iss`: 200, na mesma sessão**, mesmo
  com o primeiro token já vencido. `sub` ou `iss` diferente: **403** com o corpo
  JSON-RPC "Forbidden: The currently authenticated user does not match the user
  who initiated the session.", sem `WWW-Authenticate`.
- **Repetição depois de 401 (a forma do D11):** com o primeiro token vencido, o
  JwtBearer respondeu 401 (`WWW-Authenticate: Bearer error="invalid_token"`) antes
  de o pedido chegar ao handler MCP. O mesmo corpo, com o mesmo `id` JSON-RPC,
  reenviado com o token novo, respondeu **200**, e não houve processamento
  duplicado.
- **O padrão da 2.0.0 é `Stateless = true`** (`HttpServerTransportOptions.cs:77`),
  e o modo com sessão está `[Obsolete]` (MCP9006). Sem sessão, o cliente negocia
  `2026-07-28`, não há `Mcp-Session-Id`, e cada requisição vale pelo token que
  leva.
- Achado lateral: sem `sub`, `NameIdentifier` nem `Upn` no token, o
  `UserIdClaim` é `null` dos dois lados e a sessão não fica amarrada a ninguém.
  É comportamento do servidor de terceiro e não afeta o cliente.

**Resultado para o D11:** a repetição na mesma sessão funciona, e o D11 não
muda. No `client_credentials`, o token novo é do mesmo cliente, então o `sub` é o
mesmo. Um servidor que derive a identidade de outra claim que varie por token é
o limite declarado nos Risks.

**V15. O protótipo aprovado** (revisões do dono, A5 e fechamento). Lido pelo
`Artifact` (`read` com `paths`) no canvas
https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK. A versão aprovada é a
**`1796015944-5763`** (30/11/2026), que substituiu a `1796010478-7690` com a edição por
papel da D-1 (D6, #324); a leitura informou a versão `1796015983-04ff`, com os mesmos
sha256 que o dono aprovou (`design/PROTOTIPO.md`). A `1796010478-7690` tinha
substituído a `1795581104-4050` com os textos das três decisões do dono sobre a revisão
contra o S2 (D8, D12). A `1795581104-4050`
(25/11/2026) tinha substituído a `1795574848-e59e` quando a
regra da D-1 passou da origem para a URL inteira. A `1795574848-e59e` tinha
substituído a `1795571781-0783`, cuja conferência levantou a divergência P10,
decidida pelo dono como D-1, e esta tinha substituído a `1795569546-6977`, depois da
primeira conferência (divergências P1 a P9). Os cinco sha256 da versão nova
conferem com os informados pelo dono, e a cópia sem edição em `design/` foi
substituída. O registro está em `design/PROTOTIPO.md`, e a conferência frase a
frase na seção "Divergências do protótipo".

**V16. Redirect do servidor MCP e o header `Authorization`** (pedido do dono,
25/11/2026). Medido com os handlers configurados como em produção (o client
nomeado `McpConnectionTester` do `apps/api`, com o handler default do
`IHttpClientFactory`, e o `McpToolExecution` do `apps/workers`, com o
`SocketsHttpHandler` de `McpTransportFactory.AddHttpClient`; `Microsoft.Extensions.Http`
10.0.10), e confirmado com o cliente `ModelContextProtocol.Core` 2.0.0 real
(programas fora do repositório, no espaço de trabalho da sessão). **Medição de antes
do S2:** desde a correção do S2 (`e364d75`, mesclada em `17f4d84`), nenhum cliente MCP
segue redirect, e toda resposta de 300 a 399 sai como `RedirectRefused` (D16). O que
foi medido, e deixou de valer nos itens sobre seguir o redirect:

- os dois clientes seguiam redirect de servidor MCP (301, 302, 307 e 308), também
  para outro host. Redirect de https para http não era seguido;
- **no salto, o header `Authorization` é removido** pelo handler, nos dois apps
  e nos quatro códigos, tanto com o `Authorization` posto direto na requisição
  quanto pelo `AdditionalHeaders` do SDK. O destino do redirect não recebe o
  Bearer;
- os demais efeitos do redirect sobre os tipos existentes são achado de segurança
  fora do escopo e estão no advisory GHSA-3j3v-pm5v-5jqv (S2, #320).

**Mesma origem e repetição do D11 (medido em 25/11/2026, a pedido do dono):**

- num 307 de `/mcp` para `/mcp/` **na mesma origem**, o `Authorization` também é
  removido no salto, e o destino recebe a requisição sem ele. O handler devolve o
  401 do destino, e `response.RequestMessage.RequestUri` passa a ser a URI final
  (`/mcp/`);
- **o .NET reescreve o `RequestUri` da própria `HttpRequestMessage` para o destino
  do redirect.** Um `DelegatingHandler` que monte a repetição do D11 com
  `request.RequestUri`, depois do envio, manda a repetição **direto ao destino do
  redirect, com o token novo**. Medido entre origens: o outro host recebeu
  `Authorization: Bearer TOKEN-NOVO`. Com a URI original capturada **antes** do
  envio, a repetição voltou ao servidor MCP, que redirecionou de novo, e o outro
  host recebeu as duas requisições sem `Authorization`;
- com o SDK real, o 401 do destino do redirect no `server/discover` (token
  recém-obtido) não é repetido. O GET de fallback do modo AutoDetect sai com o
  token do cache, recebe 401 do destino e é repetido uma vez, e a conexão falha com
  `HttpRequestException` (401). São dois pedidos de token para uma falha que não
  vem do token.

**Consequência para o tipo novo:** o access token vai em `Authorization: Bearer`,
então não acompanha um redirect do servidor MCP. No `apps/workers`, o
`McpOAuthBearerHandler` (D5) fica **acima** do handler primário, onde o redirect
é seguido, e não vê o salto: ele não reapõe o token no destino. O D5, o D8 e o
D10 tratam o pedido de token e não diziam isso das requisições ao servidor MCP. A
proposta D16 fecha o ponto.

Verificações que **mudaram premissa** do prompt ou da issue: V1 (o SDK não tem
`client_credentials`), V3 (a extensão é estável com o texto do rascunho, manda o
secret no corpo, e o OAuth 2.1 inverte o RFC 6749 no Basic), V4 (redirect vaza o
secret), V5 e V6 (o corpo de erro entra na mensagem), V8 (a edição de URL já
expõe o segredo dos tipos atuais), V10 (o jsonb do D2 da #160 quebra o rollback)
e V13 (`resource` sempre enviado e sem `audience` não atende ao Entra nem ao
Auth0).

## Goals / Non-Goals

**Goals:**

- Cadastrar, testar e executar um `McpServer` que autentica por OAuth2
  `client_credentials` contra um endpoint de token explícito.
- Token obtido sob demanda, em cache por servidor em `apps/workers`, renovado
  antes de vencer e também no meio de uma execução, com um pedido só por
  servidor sob concorrência.
- Distinguir no teste de conexão "endpoint de token indisponível", "cliente
  recusado", "pedido de token recusado", "resposta de token inutilizável" e
  "servidor MCP recusou o token" (D12).
- Funcionar com servidores de autorização diferentes por servidor MCP (Entra ID,
  Auth0, Keycloak e outros), pelos campos opcionais do D3.
- Nenhum caminho de log ou de resposta com o `client_secret` ou o access token.
- Falha do token degrada só aquele servidor na execução.
- Provar o acordo api ↔ workers com a linha gravada de verdade.

**Non-Goals:**

- Frontend (D13, #310).
- Authorization code, PKCE, consentimento de usuário e rota de callback.
- Refresh token. A RFC 6749 §4.4.3 diz que ele "SHOULD NOT be included", e
  renovar é pedir de novo.
- Token persistido em banco. `apps/workers` continua read-only em
  `mcp_servers`.
- Dynamic Client Registration e Client ID Metadata Documents. A extensão MCP
  diz que "Dynamic Client Registration is not used in this flow".
- `private_key_jwt` (JWT assertion, RFC 7523). A extensão o recomenda, mas não
  há servidor concreto que o exija. Fica como Open Question 2.
- Discovery (RFC 9728/8414), por decisão do dono (D2).
- Step-up de escopo em 403 (D11).
- Os achados fora do escopo S1, S2 e S3 e a validação da URL do MCP (seção
  "Achados fora do escopo").

## Decisions

### D1. Nomes: `OAuthClientCredentials` no enum, e o nome de fio fixado

O membro novo se chama `OAuthClientCredentials` nos dois enums. Ele vai assim
para o JSON (`JsonStringEnumConverter`, sem naming policy para valores) e para a
coluna `AuthType`. O método de autenticação do cliente é um enum próprio,
`McpOAuthClientAuthMethod { ClientSecretBasic, ClientSecretPost }`, com o
mesmo `JsonStringEnumConverter` e `HasConversion<string>()`.

As seis propriedades novas têm sigla, e a política camelCase **medida** gera
`oAuthTokenUrl` e `oAuthClientId`, que é a forma da convenção 12 (`a2A`). O nome
no fio é fixado com `[JsonPropertyName]` em requests e response: `oauthTokenUrl`,
`oauthClientId`, `oauthScope`, `oauthClientAuthMethod`, `oauthAudience` e
`oauthSendResource`. As colunas seguem o PascalCase da tabela: `OAuthTokenUrl`,
`OAuthClientId`, `OAuthScope`, `OAuthClientAuthMethod`, `OAuthAudience` e
`OAuthSendResource`. O rótulo de tela "OAuth (client credentials)" é decisão do
dono no protótipo (`design/PROTOTIPO.md`) e não muda o nome no fio.

A fixação vem de testes que leem o **texto bruto**:

- o JSON contém `"authType":"OAuthClientCredentials"` e `"oauthTokenUrl":`, e
  **não** contém `"oAuthTokenUrl"`;
- a coluna `AuthType` contém `OAuthClientCredentials`, e a coluna
  `OAuthClientAuthMethod` contém `ClientSecretBasic`.

**Alternativas recusadas:**

- `OAuth2` ou `OAuth`: amplos demais. O authorization code é um tipo futuro
  possível (Non-Goals), e o nome genérico teria de ser renomeado, o que quebra
  as linhas gravadas.
- `ClientCredentials`: correto pela RFC, mas lido fora do contexto parece
  "credencial do cliente" genérica, que os três tipos têm.
- Valores RFC 7591 (`client_secret_basic`) como membros do enum: fogem do estilo
  dos outros enums do catálogo. O rótulo da tela é decisão da #310.
- Deixar a política gerar `oAuthTokenUrl`: é o defeito da convenção 12 com
  outro nome. Um cliente que escreva `oauthTokenUrl` mandaria campo ausente.

### D2. Endpoint de token explícito, pedido pela plataforma, sem o OAuth do SDK

O operador informa a URL do endpoint de token. A plataforma faz o POST
`client_credentials` por conta própria (D8) e anexa o token (D5). O OAuth do
SDK não é usado.

Isso **contraria** o "MUST use OAuth 2.0 Protected Resource Metadata for
authorization server discovery" da especificação de autorização MCP (V3), e o
desvio é deliberado:

- a autorização é "OPTIONAL" na própria especificação;
- o dono confirmou que o caso é a URL de token explícita;
- muitos serviços publicam só um endpoint de token OAuth comum, sem metadado de
  recurso protegido;
- a URL explícita é **mais restritiva** que a discovery: o secret só vai ao host
  que o operador escreveu, nunca a um anunciado por um servidor MCP.

O que a especificação exige e cabe na URL explícita é cumprido: `resource` em
todo pedido (D3), Bearer no header em toda requisição, e nunca token na query.

**Alternativas recusadas:**

- **O OAuth do SDK (`HttpClientTransportOptions.OAuth`).** Não tem
  `client_credentials`, exige `RedirectUri`, exige discovery, cai num callback
  interativo e não aceita o endpoint de token (V1). Com um `ITokenCache`
  pré-carregado, a primeira requisição funciona, mas um 401 com o mesmo token
  leva o SDK ao fluxo interativo (V1, medido).
- **Discovery pela extensão MCP** (RFC 9728 e depois RFC 8414): é o fluxo da
  extensão estável (V3). Ela exige que o servidor MCP publique o metadado de
  recurso protegido, e o dono confirmou que o caso é o endpoint explícito. Sem
  servidor concreto que só funcione por discovery, é configuração sem cenário
  (convenção 2). **Gatilho para reavaliar:** um servidor que precise ser
  cadastrado e não publique o endpoint de token na documentação.
- **As duas**: dois caminhos de configuração e de teste para o mesmo tipo, com
  um deles sem consumidor.

### D3. Parâmetros: URL de token, `client_id`, `scope`, método, `audience` opcional, e `resource` ligado por padrão e desligável

**Revisado na revisão do dono (24/11/2026).** A primeira redação enviava
`resource` sempre, sem opção, e deixava `audience` fora até haver um servidor
concreto. O dono respondeu que **cada serviço MCP pode usar um servidor de
autorização diferente** (A3), e a V13 mostrou que, assim, o tipo não atende ao
Entra ID v2 (recusa provável de `resource`, AADSTS901002) nem ao Auth0
(`audience` obrigatório). A causa da mudança é essa: a primeira redação supunha um
servidor de autorização conforme ao MCP, e o cenário real é "qualquer um".

| campo | obrigatório | cenário real que o sustenta |
|---|---|---|
| `oauthTokenUrl` | sim | o pedido do dono |
| `oauthClientId` | sim | RFC 6749 §4.4.2: o cliente "MUST authenticate" |
| `credential` (o `client_secret`) | sim no cadastro | idem |
| `oauthScope` | não | o Entra põe a audiência no `scope` (`<app id uri>/.default`, "Required"); o Okta exige escopo customizado (V13); o exemplo da extensão MCP usa `scope=mcp:read`. Ausente, o parâmetro não vai |
| `oauthClientAuthMethod` | não, default `ClientSecretBasic` | o RFC 6749 §2.3.1 obriga o servidor a aceitar o Basic; o OAuth 2.1 §2.4.1 e a extensão MCP obrigam a aceitar o corpo (V3). São fontes com escolhas opostas, então há servidor real de cada lado. O padrão Basic é **decisão do dono, fechada em 24/11/2026** (abaixo) |
| `oauthAudience` | não | o Auth0 marca `audience` como "required" (V13). Presente, vai como `audience=<valor>`; ausente, não vai |
| `oauthSendResource` | não, default `true` | a especificação MCP diz "MUST send this parameter regardless of whether authorization servers support it" (V3); o Entra v2 o recusa e o Keycloak com o recurso experimental ligado o recusa quando não bate com a audiência (V13) |

**`resource`, quando ligado,** tem valor derivado da URL do servidor MCP:
`scheme://host[:porta]/path`, com esquema e host em minúsculas, sem query e sem
fragmento. A RFC 8707 §2 proíbe fragmento e desaconselha query, e a query de uma
URL de MCP pode carregar chave. **Desligado,** o parâmetro não vai. O valor não é
editável: o único valor que a especificação MCP aceita é a URL do servidor, e um
valor livre seria um segundo campo de audiência sem cenário (o Auth0 tem o
`audience`, e o Keycloak exige que o `resource` bata com a audiência, que se
configura no realm).

**Por que ligado por padrão:** é o comportamento conforme à especificação MCP, e o
único caso em que ele quebra (o servidor de autorização recusa o parâmetro) é
diagnosticável no teste de conexão. O pedido falha com `TokenRequestRejected`, e a
mensagem cita o `error` devolvido quando ele é um código registrado (D8). Quando o
`error` é `invalid_target`, ou o `error_description` (lido só para isso, e nunca
exibido, D8) cita `resource`, e o pedido levou o parâmetro, a mensagem
acrescenta "Se o servidor de autorização não aceita o parâmetro resource, desligue
o envio dele.", a frase do protótipo aprovado (quadro `Testes`). Fora desses
dois sinais, ela **não** sugere a causa, porque afirmaria o que o sistema não sabe
(convenção 13). Cenário: "Servidor de autorização recusa o resource"
(`mcp-oauth-client-credentials`).

**Padrão "Header Authorization: Basic" (decisão do dono, 24/11/2026; era a Open
Question 3).** O motivo do dono: o custo de um padrão errado para um serviço é
baixo, porque o teste de conexão devolve `OAuthClientRejected` e a orientação
aprovada já manda conferir "a forma de autenticação do cliente". Contexto lido,
que não muda a decisão: o RFC 6749 §2.3.1 obriga o servidor de autorização a
aceitar o Basic e chama o corpo de "NOT RECOMMENDED"; o OAuth 2.1 §2.4.1, em que a
extensão MCP se apoia, inverte, com o corpo "MUST support" e o Basic "MAY support"
(V3). Um servidor que siga só o OAuth 2.1 recusa o padrão, e o operador troca para
"Corpo do pedido".

**`audience` é campo próprio, e não "parâmetro extra livre":** é o nome que o
Auth0 documenta, com valor de identificador e sem efeito em quem não o lê. Uma
lista genérica de pares chave e valor no pedido seria configuração sem cenário além
deste, e abriria a porta a sobrescrever `grant_type` ou `client_id` (convenção 2).

**Alternativas recusadas:**

- **`resource` sempre, sem opção** (a primeira redação): não atende ao Entra v2
  (V13). A recusa pelo v2 é inferência forte sobre o catálogo de erros, mas
  enviar sempre deixaria o tipo dependendo de ela estar errada.
- **`resource` só quando configurado (desligado por padrão):** contraria o MUST da
  especificação MCP para todo servidor que a segue. Pela V13, a recusa é do Entra
  e não de quem segue o MCP.
- **`resource` com valor livre:** acima.
- **`audience` fora até haver um servidor concreto** (a primeira redação): o dono
  confirmou que os servidores variam, e o Auth0 o exige.
- **Pares chave e valor livres no pedido:** acima.

### D4. Armazenamento: seis colunas anuláveis, `client_id` em claro, secret em `EncryptedCredential`

Colunas `OAuthTokenUrl text NULL`, `OAuthClientId text NULL`, `OAuthScope text
NULL`, `OAuthClientAuthMethod text NULL`, `OAuthAudience text NULL` e
`OAuthSendResource boolean NULL` em `mcp_servers`. Ficam nulas em todo tipo que
não seja `OAuthClientCredentials`. No tipo novo, `OAuthSendResource` é sempre
gravado (`true` quando o pedido não o informa), e `OAuthClientAuthMethod` também
(`ClientSecretBasic`). Eram quatro colunas na primeira redação; as duas novas vêm
do D3 revisado. O `client_secret` vai em
`EncryptedCredential`, a mesma coluna dos outros tipos.

**Resposta ao D2 da #160 (colunas × jsonb `AuthSettings`):** colunas.

1. **O caminho de migração do jsonb não é o que o D2 descreveu (V10).** Levar
   `AuthHeaderName` para dentro do jsonb exige dropar a coluna, e o `DROP`
   derruba o rollback do `apps/workers` v1.0.0 em toda resolução. Sem o `DROP`,
   o jsonb conviveria com a coluna `AuthHeaderName`: dois mecanismos de
   configuração de autenticação na mesma tabela, que é pior que qualquer um dos
   dois sozinho.
2. **A régua da convenção 2.** jsonb quando não há necessidade relacional **e**
   há estrutura variável a guardar. Aqui são escalares conhecidos, todos de um
   tipo só, que os dois apps leem por EF. Um jsonb levaria um segundo formato de
   fio entre os apps, com as chaves dentro do documento, sem o tipo da coluna e
   sem teste de acordo pronto.
3. **O custo das colunas é previsível.** São anuláveis, aditivas e ignoradas
   pelo modelo antigo. Um quinto tipo com estrutura realmente variável é o
   gatilho para reabrir o jsonb. Seis colunas de um tipo só ainda são escalares
   conhecidos, lidos por EF nos dois apps: a régua não muda com o número.

**`client_id` é configuração devolvida em claro.** A RFC 6749 §2.2 diz "The
client identifier is not a secret". Devolvê-lo é o que deixa o formulário
pré-preenchê-lo na edição sem estender o "deixe em branco para manter" a um
campo que não é segredo, que é o mesmo raciocínio do `AuthHeaderName` (D2 da
#160).

**O secret em `EncryptedCredential`, e não numa coluna própria,** mantém o
vínculo credencial ↔ tipo do D4 da #160: `UpdateDetails` limpa a credencial
quando o tipo muda, sem regra nova. Os dois caminhos de decifragem também ficam
intactos, com o mesmo `CredentialDecryptionFailed` no `apps/api` e a mesma
exclusão por servidor no `apps/workers`. Nenhuma chave de cifra nova.

**Alternativas recusadas:**

- jsonb `AuthSettings`: itens 1 a 3 acima.
- `client_id` write-only: obrigaria o operador a redigitar um valor público a
  cada edição, e o formulário não teria como mostrar com qual cliente o servidor
  autentica.
- Coluna `EncryptedClientSecret` própria: duplica o vínculo credencial ↔ tipo e
  os dois caminhos de decifragem para guardar a mesma coisa.

### D5. Como o token chega à requisição: `AdditionalHeaders` em `apps/api`, `DelegatingHandler` por servidor em `apps/workers`

**`apps/api`.** `McpConnectionTester` pede um token **novo** (D9) antes de montar
o transporte, e o envia em `AdditionalHeaders["Authorization"] = "Bearer
<token>"`, como o `BearerToken` de hoje. A sessão vive um teste só, então um
token fixo por transporte basta. O token passou pela validação de forma (D8,
VCHAR), o que fecha a injeção pelo `TryAddWithoutValidation` (V4).

**`apps/workers`.** `McpTransportFactory` monta, para cada servidor
`OAuthClientCredentials`:

```
var inner = handlerFactory.CreateHandler(McpTransportFactory.HttpClientName);
var httpClient = new HttpClient(new McpOAuthBearerHandler(server, tokenCache) { InnerHandler = inner });
new HttpClientTransport(options, httpClient, ownsHttpClient: true);
```

O `McpOAuthBearerHandler` pede o token ao cache (D9) em **cada** requisição e o
anexa com `request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
token)`. O `AdditionalHeaders` desse servidor fica sem `Authorization`, porque
combinar os dois duplica toda requisição (V1).

Por que funciona com o `HttpClient` compartilhado, medido (V2):

- o handler do factory é o mesmo de todos os servidores, com o pool, o
  `PooledConnectionLifetime` e o `ConnectTimeout` de hoje;
- o embrulho é de cada transporte, então o token de um servidor não alcança a
  requisição de outro;
- o descarte do embrulho no fim da sessão (`ownsHttpClient: true`, chamado por
  `McpToolSet.DisposeAsync`) não derruba o handler do factory.

O ganho sobre trocar `AdditionalHeaders` é que o token é conferido a cada
requisição: uma execução mais longa que o token o renova sem ninguém agendar a
troca, e um 401 pode ser tratado na requisição que o recebeu (D11).

Os tipos `None`, `BearerToken` e `CustomHeader` continuam exatamente como hoje,
com `CreateClient(HttpClientName)` e `AdditionalHeaders`.

**Alternativas recusadas:**

- **Trocar a referência de `AdditionalHeaders` a cada renovação (V2, medido):**
  funciona requisição a requisição, mas alguém precisa fazer a troca. Isso
  exigiria um timer por sessão ou uma reconferência antes de cada chamada de
  tool que o código da plataforma não intercepta, e um 401 não teria onde ser
  tratado.
- **`DelegatingHandler` no client nomeado (`AddHttpMessageHandler`):** o handler
  seria um só para todos os servidores, sem saber a qual servidor a requisição
  pertence. `HttpRequestMessage.Options` não é alcançável, porque o SDK cria a
  mensagem (V2), e a URL não identifica o servidor (dois `McpServer` podem ter a
  mesma URL com clientes diferentes).
- **`ITokenCache` pré-carregado no OAuth do SDK:** V1 e D2.
- **`DelegatingHandler` também em `apps/api`:** uma sessão de teste não vive o
  bastante para o token vencer, e a primeira resposta é a que o operador quer
  ver. Faria a mesma garantia com mais peças.

### D6. Edição: quando o secret em branco significa "manter"

O `client_secret` vai ao **endpoint de token**, não ao servidor MCP. A regra
protege o destino do secret, que é a URL de token. É a mesma pergunta da V8,
feita para o tipo novo.

| de → para | secret em branco | secret informado |
|---|---|---|
| qualquer → `OAuthClientCredentials`, tipo mudou | 400 `credential` (D4 da #160, como hoje) | cifra o novo |
| `OAuthClientCredentials` → `OAuthClientCredentials`, **mesma** `oauthTokenUrl` e **mesmo** `oauthClientId` | **mantém** | substitui |
| `OAuthClientCredentials` → `OAuthClientCredentials`, `oauthTokenUrl` **ou** `oauthClientId` **mudou** | Admin pelo papel gravado: **mantém**, com a linha de log; os demais: **400 `credential`**, e o registro persistido não muda (D-1) | cifra o novo |
| `OAuthClientCredentials` → `OAuthClientCredentials`, a `Url` do servidor MCP **mudou** (qualquer mudança, comparada como texto, só sem os espaços das pontas) | Admin pelo papel gravado: **mantém**, com a linha de log; os demais: **400 `credential`**, e o registro persistido não muda (D-1) | cifra o novo |
| `OAuthClientCredentials` → `OAuthClientCredentials`, a `Url` do servidor MCP igual depois do `trim` | **mantém** | substitui |
| `OAuthClientCredentials` → outro tipo | regra do tipo de destino (o tipo mudou, a credencial é limpa) | idem |

"Mudou" é comparação **ordinal** da string informada com a persistida, depois do
`Trim`. Uma diferença só de caixa no host exige secret novo, o que erra para o
lado seguro.

Mudar `oauthScope`, `oauthClientAuthMethod`, `oauthAudience` ou
`oauthSendResource` **mantém** o secret: nenhum deles muda o destino dele.
**Confirmado pelo protótipo aprovado** (decisão 5 do dono, `design/PROTOTIPO.md`):
o aviso e o secret obrigatório aparecem só quando a URL de token ou o client id
mudam, com comparação depois do `trim`, que é a mesma do D6.

**D-1: a `Url` do servidor MCP, a URL de token e o client id no tipo novo, por papel
(reescrita em 30/11/2026, sobre a regra da #324; aprovada pelo dono em 30/11/2026,
com a #324 mesclada em `960cbe0`, portão 0.11).** A versão de 25/11/2026 exigia o secret de novo, para
todos, quando qualquer um dos três mudava. Passa a ser a regra da #324
(`mcp-url-credencial-por-papel`, D1 a D6), estendida aos três campos:

| quem chama (com escrita na rota) | `Url`, `oauthTokenUrl` ou `oauthClientId` mudou, tipo mantido, secret em branco |
|---|---|
| Admin pelo papel gravado, ativo (`CurrentUser.FindAdminAsync`) | **mantém** o secret, 200, linha de log (abaixo) |
| Operador, Admin rebaixado com o token ainda `admin`, token sem usuário, usuário inativo | **400 `credential`**, registro intacto (como hoje) |

A troca de **tipo** para `OAuthClientCredentials` continua exigindo o secret, para
qualquer papel. Mudar só escopo, audiência, envio do `resource` ou forma de
autenticação continua mantendo o secret, para qualquer papel.

- **Comparação:** a mesma de hoje, ordinal, sem os espaços das pontas
  (`McpServer.UrlChanged` para as duas URLs, e a mesma comparação para o client id).
  Nenhuma comparação nova.
- **A política vem da #324, sem decisão nova.** O endpoint já resolve
  `UrlChangeCredentialPolicy` quando o tipo não é `None` e a credencial vem em branco,
  e isso inclui o tipo OAuth. A entidade recebe o mesmo `keepCredentialWhenUrlChanges`,
  e o ramo `OAuthClientCredentials` do `UpdateDetails` o aplica às três comparações. O
  nome da política continua o da #324 (ela cobre também o client id, que não é URL);
  o comentário do tipo passa a dizer isso. O motivo devolvido é o `UrlChangedKept` da
  #324, e o handler lê da própria entidade quais campos mudaram.
- **A mensagem do 400** (Operador e os demais do lado de quem não é Admin), a mesma
  para os três campos: "Informe o client secret de novo: o secret salvo não é
  reaproveitado com outra Url de servidor, outra URL de token ou outro cliente.". A
  API não monta a lista do que mudou: a tela já a mostra no aviso (abaixo).
- **A linha de log** do tipo novo é um evento próprio,
  `McpServerOAuthTargetChangedSecretKept`, em `Information`: o id do servidor, o id
  do usuário, a lista dos campos que mudaram e, para cada um que mudou, a origem
  anterior e a nova (`Url` do servidor e `oauthTokenUrl`, por
  `GetLeftPart(UriPartial.Authority)`) ou o `oauthClientId` anterior e o novo. Nunca
  o caminho nem a query das duas URLs, nem o secret. O client id entra inteiro porque
  é configuração, devolvida pela API e exibida em claro no detalhe (D4).
- **Uma linha só por troca mantida.** Num servidor `OAuthClientCredentials`, a troca
  com o secret mantido escreve **só** o evento `McpServerOAuthTargetChangedSecretKept`,
  inclusive quando o único campo mudado é a `Url` do servidor: o
  `McpServerUrlChangedCredentialKept` da #324 não é escrito para o tipo novo. Nos tipos
  `BearerToken` e `CustomHeader`, o evento da #324 continua igual, e o novo nunca é
  escrito.

**Decisão: a regra do Admin vale igual para os três campos.** O secret é enviado à
URL de token, então mantê-lo com outra URL de token é o caso de maior alcance dos
três. Mesmo assim, a #324 já aceita, para o Admin, o caso equivalente nos tipos que
existem: a credencial `BearerToken` ou `CustomHeader` é enviada diretamente à `Url`
nova. Tratar a URL de token de outro jeito criaria, para o mesmo papel, uma regra
mais estrita só no tipo novo, sem diferença de confiança que a justifique, e um
terceiro texto de aviso. A contraparte é a mesma da #324: o aviso antes de salvar e a
linha de log, que aqui registra a origem da URL de token anterior e da nova.

**Alternativas recusadas:**

- **A URL de token sempre exige o secret, para qualquer papel; o Admin mantém só na
  `Url` do servidor e no client id** (a alternativa mais forte). Isola o caso de maior
  alcance, mas contradiz a #324 para o mesmo papel e o mesmo tipo de exposição, e o
  Admin que muda o endereço do servidor de autorização (migração de tenant, troca de
  domínio) teria de redigitar um secret que muitas vezes não está com ele.
- **Reaproveitar o evento de log da #324** (`McpServerUrlChangedCredentialKept`) com
  campos opcionais: muda a forma de um evento que quem lê o log da #324 já conhece, e
  esconderia, no mesmo nome, uma troca de URL de token.
- **Logar o client id só como "mudou"**, sem os valores: perde o "para qual cliente",
  que é a pergunta de quem administra, sem ganho, porque o valor já é público na API.

**Aviso da tela, por papel** (aprovados pelo dono em 30/11/2026, e iguais aos da versão
aprovada `1796015944-5763` do protótipo; conferência em "Divergências do protótipo"). A lista do que mudou é a de hoje: "a Url
do servidor MCP", "a URL de token" e "o client id", dois itens unidos por "e", três
por vírgula e "e".

- **Admin**, com o secret em branco: "Mudou <lista>. Ao salvar, o client secret salvo
  passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo." O
  aviso some quando o secret é digitado; o secret fica opcional, com "Deixe em branco
  para manter o client secret atual".
- **Operador**: "Mudou <lista>. Informe o client secret de novo: o secret salvo não é
  reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o
  secret, um Admin pode fazer esta troca mantendo o salvo." O aviso continua depois de
  digitar; o secret é obrigatório.
- **"Testar conexão" desabilitado** com o secret em branco:
  - Admin: "Com o client secret salvo, estas alterações só são testadas depois de
    salvar. Para testar agora, informe o client secret." (o teste salvo usa a
    configuração salva, e o não salvo não usa o secret salvo);
  - Operador: "Para testar esta alteração, informe o client secret." (como hoje).
- **Erro ao salvar em branco** (só o Operador): "Informe o client secret de novo para
  salvar esta alteração." (como hoje).

**Histórico da D-1:** aprovada em 24/11/2026 pela origem do servidor MCP; revista em
25/11/2026 para a URL inteira (protótipo `1795581104-4050`); reescrita por papel em
30/11/2026 (esta redação).

Mecanismo: `UpdateDetails`, com o tipo mantido `OAuthClientCredentials`, compara a
URL de token, o `client_id` e a `Url` do servidor MCP; com algum mudado e
`keepCredentialWhenUrlChanges` falso, limpa `EncryptedCredential`, e a checagem
`AuthType != None && EncryptedCredential is null → CredentialMissing` do handler
produz o 400 antes do `SaveChanges`. Com o parâmetro verdadeiro, mantém e devolve
`UrlChangedKept`, e o handler escreve a linha de log depois do `SaveChanges`. É o
mecanismo da #324, sem caminho novo de decisão.

**Alternativas recusadas (da regra de 24/11/2026, continuam):**

- Manter o secret em qualquer edição do mesmo tipo, para qualquer papel: desfaz a
  regra da #316 para o Operador.
- Exigir secret novo em toda edição do tipo: obriga a redigitar o secret para trocar
  um escopo, e o "deixe em branco para manter" da convenção 3 deixaria de existir para
  este tipo.
- Comparar URLs normalizadas (`Uri.Equals`): obriga a escolher quais componentes
  normalizar, e cada escolha é uma regra a testar. A ordinal é uma regra só, que erra
  para o lado seguro.

### D7. Validação, com 400 antes de qualquer conexão

Nos três pontos de entrada (`POST /mcp-servers`, `PUT /mcp-servers/{id}` e `POST
/mcp-servers/test`), quando `authType == OAuthClientCredentials`, cada regra
responde 400 no campo indicado. Nenhuma mensagem carrega o valor do secret.

| campo | regra | fonte |
|---|---|---|
| `oauthTokenUrl` | obrigatória; URI absoluta; esquema `https`; sem userinfo; sem fragmento. A query é aceita e preservada | RFC 6749 §3.2 (TLS, fragmento e query); V6 (userinfo é credencial na URL) |
| `oauthClientId` | obrigatório; só `VSCHAR` (`0x20`–`0x7E`); sem espaço no início ou no fim | RFC 6749 A.1 |
| `credential` | obrigatória no cadastro e no teste não salvo; na atualização, regra do D6; só `VSCHAR`; sem espaço nas pontas | RFC 6749 A.2; V4 da #160 (injeção por CR/LF) |
| `oauthScope` | opcional; se presente, `scope-token`s de `NQCHAR` separados por **um** espaço, sem espaço nas pontas | RFC 6749 §3.3 e A.4 |
| `oauthClientAuthMethod` | opcional; se presente, nome de membro de `McpOAuthClientAuthMethod`, sem caixa, pela mesma regra do D9 da #160 | convenção 12 |
| `oauthAudience` | opcional; se presente, só `VSCHAR`, sem espaço nas pontas, não vazio | RFC 6749 A.1 (mesma classe do `client_id`, que é o que vai no mesmo corpo); V13 |
| `oauthSendResource` | opcional; booleano JSON. Ausente vale `true` | D3 |

`https` é obrigatório **sem exceção para desenvolvimento**. O secret vai em claro
nesse pedido, e a RFC exige TLS do servidor. Os testes usam handlers falsos e não
precisam de `http`. Os campos OAuth enviados com outro `authType` são **ignorados
e gravados nulos**, como o `authHeaderName` (D3 da #160).

**Limite conhecido, confirmado pelo dono (B2):** um servidor de autorização
interno servido só em `http`, como um Keycloak na rede do compose de um deploy
self-hosted, **não é atendido**, e não há exceção. O operador vê, ao salvar ou
testar, 400 no campo `oauthTokenUrl` com "A URL de token precisa começar com
https://.", e nenhuma requisição é feita. Uma linha gravada por SQL com `http`
falha na revalidação (abaixo), com `Unknown` no teste e exclusão na execução. O caminho para esse operador é pôr TLS na frente do servidor de
autorização. Cenário: "URL de token http é rejeitada" (`mcp-server-catalog`).

**Mensagens de erro: as do protótipo aprovado** (quadro `Erros` e
`checkTokenUrl` do `Main`), que viram o texto do 400 da API:

| regra | mensagem |
|---|---|
| `oauthTokenUrl` ausente | "Informe a URL de token do servidor de autorização." |
| esquema diferente de `https` (inclui URI não absoluta) | "A URL de token precisa começar com https://." |
| fragmento | "A URL de token não pode ter fragmento (#)." |
| userinfo | "A URL de token não pode ter usuário e senha. Informe o client id e o secret nos campos abaixo." |
| `oauthClientId` ausente | "Informe o client id emitido pelo serviço." |
| `oauthClientId` fora de `VSCHAR` ou com espaço nas pontas | "O client id só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim." (o protótipo não tem este caso) |
| `credential` ausente no cadastro e no teste não salvo | "O client secret é obrigatório para o tipo de autenticação informado." |
| `credential` ausente na edição pelo D6 (quem não é Admin; D-1) | "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente." (aprovada pelo dono em 30/11/2026; antes, "Informe o client secret de novo para salvar esta alteração.", que continua como o erro do campo na tela, sem requisição) |
| `credential` fora de `VSCHAR` | a mensagem existente do `CustomHeader` (`McpAuthHeaderRules.ValidateTokenValue`), com "credencial" trocado por "client secret" |
| `oauthScope` | "O escopo só pode ter caracteres visíveis, sem aspas nem barra invertida, separados por um espaço." |
| `oauthClientAuthMethod` | "A forma de autenticação do cliente é inválida. Valores aceitos: ClientSecretBasic, ClientSecretPost." (gerada do enum, D9 da #160) |
| `oauthAudience` | "A audience só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim." (o protótipo não tem o campo) |
| `oauthSendResource` que não é booleano JSON | "O envio do parâmetro resource precisa ser true ou false." (divergência 1, aprovada pelo dono em 30/11/2026; a tela não produz o caso, porque é caixa de seleção, e não pede versão nova do protótipo) |

**Gravado como comparado** (conferido no fechamento, 30/11/2026, a pedido do dono). A
comparação dos três campos de destino (D6) apara as pontas dos dois lados, e o que é
gravado não pode divergir dela:

- `oauthTokenUrl`: aparada pela lista `McpUrlRules.EdgeSpaceCharacters` antes de validar
  e gravada aparada, no cadastro e na edição;
- `oauthClientId`: não é aparado; um valor com espaço (ou outro caractere de espaço) nas
  pontas é recusado com 400 pela regra `VSCHAR` sem espaço nas pontas, e nunca chega à
  coluna. O Admin, que manteria o secret, recebe o mesmo 400;
- `oauthScope`: recusado com espaço nas pontas (um `scope-token` vazio);
- `oauthAudience`: recusada com espaço nas pontas, pela regra do client id.

Testes pelo texto bruto da coluna (`McpServerOAuthEndpointsTests`); guarda 13.30.

A regra do escopo do protótipo ("caracteres visíveis, sem aspas nem barra
invertida, separados por um espaço") **é a mesma** do D7 (`NQCHAR`, RFC 6749 §3.3):
`%x21 / %x23-5B / %x5D-7E` é o ASCII visível menos `"` e `\`.

**Revalidação fora da entrada.** Os três caminhos que conectam a partir da linha
salva (V9 da #160) e o `apps/workers` conferem antes de pedir o token:

- `OAuthTokenUrl` absoluta `https`, sem userinfo e sem fragmento;
- `OAuthClientId` presente;
- `OAuthClientAuthMethod` conhecido.

Se a linha não passar, nada é pedido. Em `apps/api` a falha é **`Unknown`**, com
a mensagem "A configuração OAuth salva para este servidor não pode ser usada
(`<campo>`). Edite o servidor e salve a configuração de novo. Nenhuma requisição
foi feita.", que nomeia o campo e não o valor. Em `apps/workers` o servidor é
excluído com `Warning`. É a mesma forma da revalidação do D3 da #160, inclusive o
motivo: o banco é fonte que nenhum dos dois apps controla, e o estado só se
alcança fora da validação de entrada.

**Por que `Unknown` e não `TokenRequestRejected` (mudou no fechamento,
24/11/2026):** a orientação aprovada de `TokenRequestRejected` é "Pedido de token
recusado pelo servidor de autorização", e aqui nenhum pedido saiu. Usar o motivo
afirmaria uma recusa que não aconteceu (convenção 13). A conferência do protótipo
pegou isso.

**Alternativas recusadas:**

- Aceitar `http`: a RFC exige TLS, e o único cenário seria um servidor de
  autorização local sem TLS, que não foi identificado.
- Recusar URL de token com query: a RFC 6749 §3.2 a permite.
- Validar `scope` contra uma lista: o vocabulário é do servidor de autorização.

### D8. O pedido de token e a leitura da resposta

**Pedido.** `POST <oauthTokenUrl>` com `Content-Type:
application/x-www-form-urlencoded` e `Accept: application/json`. O corpo é
codificado por `FormUrlEncodedContent` e leva:

- `grant_type=client_credentials`;
- `scope`, se houver;
- `audience`, se houver (D3);
- `resource`, se `oauthSendResource` for `true` (D3);
- em `ClientSecretPost`, `client_id` e `client_secret`.

Em `ClientSecretBasic`, o header `Authorization: Basic base64(enc(id) ":"
enc(secret))`, com `enc` pela mesma codificação de formulário (RFC 6749 §2.3.1,
medido em V4), e sem `client_id` no corpo.

**Cliente HTTP.** Um client nomeado próprio, `McpOAuthToken`, em cada app:

- o handler do `GuardedConnect.CreateHandler` de `libs/OutboundDestinations`
  (herdado da correção do S2, `e364d75`), com as mesmas opções `Mcp:Destinations:*`
  dos clientes MCP: a guarda de destino sobre o IP resolvido, `UseProxy = false` e
  `AllowAutoRedirect = false`, porque um 307 reenvia o secret do corpo (V4, medido).
  Um destino recusado pela guarda falha antes de qualquer socket, e o secret não sai:
  o resultado é `TokenEndpointBlocked`, com texto fixo (D12; decisão do dono de
  30/11/2026). A regra "só https" do D7
  continua, mais estrita que o formato do S2, e a URL de token é aparada nas pontas
  pela mesma lista da `Url` do servidor (D15 do S2) antes de validar e gravar;
- `ConnectTimeout` de 5 s. Em `apps/workers`, o `OutboundConnectTimeout.Value`
  que já existe;
- `HttpClient.Timeout` infinito, e prazo **total** de 5 s por `CancelAfter`
  (V7). O cancelamento do próprio chamador continua `OperationCanceledException`,
  como no precedente;
- nunca `RedactLoggedHeaders` (D10).

**Resposta** (RFC 6749 §5.1, §5.2 e §7.1):

| o que chegou | resultado |
|---|---|
| 2xx, JSON objeto, `access_token` string não vazia e só `VCHAR` (`0x21`–`0x7E`), `token_type` igual a `Bearer` sem diferenciar caixa, `expires_in` ausente ou inteiro positivo (número JSON ou string só de dígitos) | **token** |
| 2xx com `token_type` ausente ou diferente de `Bearer` | `TokenResponseInvalid`: a RFC diz "MUST NOT use" |
| 2xx sem JSON, sem `access_token`, `access_token` com caractere fora de `VCHAR`, ou `expires_in` zero, negativo, fracionário, não numérico ou maior que `2^31 - 1` | `TokenResponseInvalid` |
| 3xx (redirect não seguido) | `TokenResponseInvalid` |
| 400–499, exceto 408 e 429, com `error` igual a `invalid_client`; ou 401 sem `error` | `OAuthClientRejected` |
| 400–499, exceto 408 e 429, nos demais casos | `TokenRequestRejected`, com o `error` da resposta só quando for um código registrado (abaixo) |
| 408, 429, 5xx, falha de conexão, de DNS ou de TLS, prazo de 5 s | `TokenEndpointUnavailable` |
| destino da URL de token recusado pela guarda, antes de qualquer socket | `TokenEndpointBlocked` (D12) |

**Validade do token: `expires_in` (revisado nas revisões do dono, A4 e fechamento).**
A primeira redação aceitava `expires_in` ausente e não dizia por quanto tempo o
token ficava em uso dentro da sessão. A segunda pôs um teto de 3600 s, justificado
pela RFC 6750 §5.3, e o dono apontou que aquele trecho recomenda a quem **emite** o
token ("Token servers SHOULD issue short-lived …"), e não é regra para o cliente.
Sem motivo próprio que se sustente (abaixo), **o teto saiu**. Agora:

| `expires_in` | validade que a plataforma usa |
|---|---|
| inteiro de 1 a `2^31 - 1` | o próprio valor |
| ausente | **sem cache compartilhado**: o token fica só no `McpOAuthBearerHandler` da sessão que o pediu, até o primeiro `401` (D11) ou até o fim da sessão, o que vier antes. Nunca passa a outra execução |
| zero, negativo, fracionário, não numérico, maior que `2^31 - 1` | `TokenResponseInvalid`: o token não é usado |

- **Ausente é token válido**, e não falha como no precedente (V12). A RFC o chama
  de RECOMMENDED ("If omitted, the authorization server SHOULD provide the
  expiration time via other means or document the default value"), e quem cadastra
  o servidor não escolhe o servidor de autorização. **"Até o primeiro 401" e não
  um teto fixo**, porque o 401 é o único sinal que existe nesse caso. Um teto
  inventado (5 min, 1 h) renovaria cedo demais um token longo, ou tarde demais um
  curto, sem fonte para o número. O custo é um 401 por expiração, absorvido pela
  repetição do D11 sem perder a chamada. O limite da sessão vem do D9: cada
  execução começa com um token recém-emitido, e a sessão de uma execução não
  sobrevive a ela;
- **sem teto:** o motivo próprio candidato era limitar quanto tempo a plataforma
  confia numa validade informada pelo servidor de autorização. Ele não se sustenta,
  porque os dois casos em que essa confiança erra já têm saída: o token revogado,
  ou com validade informada maior que a real, recebe 401 do servidor MCP, e o D11
  o descarta e repete; e a permissão do cliente alterada no servidor de autorização
  recebe 403, que o D11 também descarta. O teto teria custo real: um token de 24 h
  seria renovado a cada hora, 24 pedidos por dia por servidor e por réplica, contra
  servidores de autorização que contam ou limitam a emissão de tokens de máquina.
  O limite de emissão de nenhum servidor foi lido em fonte, então o custo foi
  estimado, não medido. Sem o teto, a plataforma pede o que o servidor de
  autorização informou;
- **acima de `2^31 - 1`:** `TimeSpan.FromSeconds` de um valor arbitrário pode
  estourar, e um número desse tamanho (mais de 68 anos) não é uma validade, é um
  defeito do servidor. É limite de representação, não teto de confiança;
- **string só de dígitos** é aceita como inteiro: o RFC 6749 A.14 define
  `expires-in = 1*DIGIT` sem fixar o tipo JSON. Aceitar as duas formas não tem
  custo, e recusar a string recusaria um servidor por uma leitura possível da
  gramática;
- **zero e negativo** não são validade, e um token com validade zero seria
  descartado antes de usar.

Cenários na capability `mcp-oauth-client-credentials`, requisito "Token em cache
por servidor em apps/workers", e na leitura da resposta.

**O que vai na mensagem ou no log** (D10; Proposta 1, aprovada pelo dono em
30/11/2026). Da resposta do endpoint de token, só três dados:

- o host da URL de token (`Uri.Authority`, sem userinfo porque o D7 a recusa; nunca
  o caminho nem a query);
- o status HTTP;
- o `error`, **só quando for um dos códigos registrados**: os seis da RFC 6749 §5.2
  (`invalid_request`, `invalid_client`, `invalid_grant`, `unauthorized_client`,
  `unsupported_grant_type`, `invalid_scope`) e o `invalid_target` da RFC 8707 §2. A
  comparação é ordinal, sobre o valor inteiro, e o texto exibido é a constante da
  lista, não o valor recebido. Um `error` fora da lista não aparece, e a mensagem
  fica com o host e o status.

**Não entram**, na mensagem nem no log: a `error_description`, o `error_uri`, o
corpo e qualquer outro campo. A `error_description` é lida **só** para decidir a
frase fixa do `resource` (D3: o pedido levou `resource` e ela cita `resource` sem
diferenciar maiúsculas), e nunca é exibida nem logada.

**A redação do secret na `error_description` saiu** (a redação anterior a mostrava
filtrada por `NQSCHAR`, truncada em 200 caracteres e com o secret substituído por
`[redigido]`). Causa: com a regra acima, nenhum texto do servidor de autorização
chega à mensagem ou ao log. O `error` exibido é uma constante da plataforma, e a
`error_description` não sai. Não sobra caminho por onde o secret ecoado volte, e a
substituição seria código sem entrada. A substituição do **access token** na
mensagem de exceção do servidor MCP continua (D10): é outro caminho.

**`VCHAR` e não `b64token` para o access token:** a RFC 6750 §2.1 define
`b64token`, mas tokens opacos de servidores reais nem sempre cabem nele, e o que
precisa ser fechado é a injeção (CR/LF, NUL, espaço), que `VCHAR` fecha. Se o
servidor MCP recusar um token fora de `b64token`, o resultado é
`AccessTokenRejected`, um diagnóstico correto.

**Alternativas recusadas:**

- Seguir redirect: V4.
- `expires_in` ausente como falha, como no precedente: recusaria servidores de
  autorização conformes à RFC. O precedente fala com o próprio `apps/api`, que
  sempre manda `expires_in`.
- Validade default inventada (5 min, 1 h) para `expires_in` ausente: o número
  não teria fonte, e com token vencido na resolução o servidor sairia da
  execução inteira (D11).
- Mostrar o corpo da resposta de erro: é texto livre do servidor e pode ecoar o
  que recebeu.
- **Frase do `resource` só com `invalid_target`** (a alternativa estrita, recusada
  pelo dono em 30/11/2026): a `error_description` não seria lida para nada. Recusada
  porque o caso que motivou o envio desligável não vem como `invalid_target`: a
  única pista lida em fonte para o Entra ID v2 é o texto "AADSTS901002: The
  'resource' request parameter isn't supported." (V13), que é `error_description`,
  e nenhuma fonte lida diz que ele responde `invalid_target`. Sem a leitura, o
  operador do caso mais provável ficaria sem a frase. Ler a `error_description`
  para decidir uma frase fixa não leva texto dela a lugar nenhum.
- **Mostrar a `error_description` filtrada, truncada e com o secret redigido** (a
  redação anterior): é texto livre do servidor de autorização, e a substituição só
  reconhece o secret inteiro; ecoado em parte ou codificado, ele escapa. É a régua
  do D8 do S2: nenhum texto da resposta.
- **Mostrar todo `error` que seja `NQSCHAR`:** o campo é do servidor, e um valor
  fora do vocabulário registrado é texto livre com outro nome.

### D9. Cache: em `apps/workers`, por servidor e invalidado pela configuração; em `apps/api`, nenhum

**`apps/workers`: `McpOAuthTokenCache`, singleton.**

- **Chave:** o `McpServer.Id`, com **uma** entrada por servidor. A entrada guarda
  uma **impressão da configuração**: SHA-256 de `Url`, `OAuthTokenUrl`,
  `OAuthClientId`, `OAuthScope`, `OAuthClientAuthMethod`, `OAuthAudience`,
  `OAuthSendResource` e `EncryptedCredential` (o cifrado, sem decifrar). Se a impressão da linha lida for diferente da
  guardada, a entrada é descartada antes de qualquer uso. Isso inclui o secret
  regravado com o mesmo valor, porque o nonce do AES-GCM muda o cifrado. O
  número de entradas é limitado pelo número de servidores.
- **Validade:** o token é servido enquanto faltar mais que `min(60 s,
  validade / 2)` para vencer, com a validade do D8 (o `expires_in` informado). A conta usa o `TimeProvider` na chegada da
  resposta. Os 60 s vêm do precedente (V12). A metade cobre tokens de vida curta
  (um `expires_in` de 60 s seria sempre "vencido" com margem fixa de 60 s).
- **Sem `expires_in`** (D8): o token fica só no `McpOAuthBearerHandler` daquela
  sessão, até o primeiro 401 ou o fim da sessão. Não entra no cache e não é
  servido a outra execução.
- **Pedido único por servidor:** um `SemaphoreSlim` por `McpServer.Id`, com a
  reconferência do cache depois de entrar (forma do V12). Dez execuções
  simultâneas do mesmo agente fazem um pedido só. Servidores diferentes não
  esperam um pelo outro.
- **Espera depois de falha:** durante 10 s depois de uma falha de pedido, todo
  pedido **daquele servidor e daquela impressão** falha na hora, sem chamada
  HTTP, com o mesmo motivo da falha original. Editar a configuração (impressão
  nova) libera na hora, porque o caso comum é o operador corrigir o secret e
  testar.
- O cancelamento de quem espera no semáforo é o dele. Uma execução cancelada não
  cancela o pedido da outra.

**`apps/api`: nenhum cache, nenhum pedido único e nenhuma espera.** Cada teste
salvo, teste não salvo, descoberta de tools e handshake do `PUT
/agents/{id}/mcp-servers` pede um token novo.

- O teste existe para responder "esta configuração funciona **agora**". Um token
  em cache responderia sobre o secret de meia hora atrás.
- Os quatro caminhos são iniciados pelo operador, em baixa frequência.
- Cada réplica de `apps/api` com o seu cache seria só mais um estado para
  explicar.

**Quantos pedidos de token o `apps/api` faz (revisão do dono, B4).** Lido no
código do painel e dos handlers. Todo caminho passa pelo `McpConnectionTester`, e
cada chamada a ele é **um** pedido de token:

| caminho | o que o dispara no painel | pedidos de token |
|---|---|---|
| `POST /mcp-servers/test` | "Testar conexão" no formulário, com o que está digitado | 1 por clique |
| `POST /mcp-servers/{id}/test` | "Testar conexão" na edição com o secret em branco (modo `saved`, `connectionTestMode.ts`) | 1 por clique |
| `GET /mcp-servers/{id}/tools` | catálogo de tools no detalhe do servidor (`McpServerToolsCatalog`, sob pedido) e a linha expandida de um servidor na aba MCP do agente (`AgentMcpServerRow`, `enabled: expanded`). O `useQuery` tem `staleTime: Infinity`, então reabrir não repete; só o "tentar de novo" repete | 1 por servidor aberto pela primeira vez na sessão do painel, e 1 por "tentar de novo" |
| `PUT /agents/{id}/mcp-servers` | salvar os vínculos MCP de um agente | 1 por servidor vinculado com tools selecionadas (`ReplaceAgentMcpServersCommandHandler`, que pula vínculo sem tools e para na primeira falha) |

Uma ação comum, editar um agente com três servidores OAuth e salvar, faz até
**seis** pedidos: três ao expandir as linhas e três ao salvar. Isso está muito
abaixo de qualquer limite de emissão razoável, e é o preço de o teste responder
sobre o agora. **Com o servidor de autorização limitando a emissão (429),** o
resultado é `TokenEndpointUnavailable`, com "Não foi possível obter o token em
`<host>`: HTTP 429. Nenhuma requisição foi feita ao servidor MCP.", sem repetição
automática. No `PUT` de vínculo, vira o 502 de handshake que existe hoje, com essa
mensagem no `detail`. Cenários: "Muitas requisições" (`mcp-oauth-client-credentials`)
e "Limite de emissão no teste de conexão" (`mcp-server-catalog`). Um `Retry-After`
não é lido: o operador é quem repete.

**Alternativas recusadas:**

- Chave `(Id, UpdatedAt)`: depende de o `apps/api` atualizar `UpdatedAt` em toda
  mudança que importa, invariante de outro app sem teste de acordo. Também
  invalida sem motivo em ativar e desativar. A impressão depende só das colunas
  que fazem o token.
- Margem fixa de 60 s: V12 e o caso de `expires_in` curto acima.
- Cache em `apps/api`: acima.
- Espera depois de falha sem a impressão: o operador que corrige o secret
  esperaria 10 s por nada.
- Cache distribuído entre réplicas: a issue aceita um token por réplica, e o
  `apps/workers` não escreve no banco.

### D10. Nada de secret nem de token em log ou resposta

Cada caminho da V6, com a sua proteção:

| caminho | proteção |
|---|---|
| redirect do endpoint de token reenvia o corpo | `AllowAutoRedirect = false` (D8) |
| `error_description` ecoa o secret | a `error_description` não entra na mensagem nem no log, e o `error` exibido é a constante da lista registrada (D8): nenhum texto do servidor de autorização sai, e não há onde o secret ecoe |
| URL de token com userinfo ou query na mensagem | userinfo recusada (D7); mensagem e log com `Uri.Authority`, nunca a URL inteira |
| header `Authorization` (Basic e Bearer) no log do `HttpClient` | o default redige. Guarda nos dois apps para o client novo `McpOAuthToken`, além dos que já existem |
| token com CR/LF injetando header | `VCHAR` na resposta (D8); em `apps/workers`, também o setter tipado, que lança (V4) |
| corpo de erro do servidor MCP com o token (V5) | para o tipo novo, toda mensagem de exceção que vai para a resposta de `apps/api` ou para o log de `apps/workers` passa por uma substituição do access token **daquela sessão** por `[redigido]`. Em `apps/workers`, o log de um servidor `OAuthClientCredentials` leva tipo da exceção, `StatusCode` e a mensagem já substituída, e **não** passa a exceção ao logger |
| exceção do próprio cliente de token | as mensagens são escritas pelo código (D8, D12), sem `exception.Message` de terceiro: a causa de rede é o texto de categoria do S2, e o status é o único número da resposta |

**Duas camadas** (decisão do dono, 30/11/2026, divergência 10): a primeira é a regra
do S2, pela qual nenhuma mensagem leva o texto da exceção; a substituição do token é a
segunda, e só passa a ser observável se a primeira cair. O guarda dela (13.7) é o do
defeito composto.

A substituição do token tem um limite declarado: ela só reconhece o token
inteiro, e um servidor que o ecoe parcial ou codificado escapa. A alternativa
completa é não logar a mensagem, e isso tira o único diagnóstico de um 500 do
servidor MCP. Para os tipos existentes, o mesmo mecanismo da V5 continua: é o
achado S3.

**Alternativas recusadas:**

- Não logar a mensagem para nenhum tipo: muda o diagnóstico dos tipos existentes
  (achado S3).
- Logar sem `exception` só o status: perde o "Connection refused" e o "Name or
  service not known", que distinguem rede de recusa (Decision 3 de
  `2026-09-05-frontend-mcp-servidor-uso-e-diagnostico`).

### D11. 401 e 403 do servidor MCP, e a degradação em `apps/workers`

**401 em `apps/workers`.** O `McpOAuthBearerHandler`:

- **com token vindo do cache, ou guardado na própria sessão** (o caso de
  `expires_in` ausente, D8): descarta a entrada, se o token ainda for o dela
  (`Invalidate(token)`, forma do V12), ou o token guardado no handler, pede um
  token novo pelo mesmo caminho de pedido único e **repete a requisição uma
  vez**, com uma mensagem nova que copia o método, a URI da requisição, os headers
  (menos `Authorization`) e o mesmo `Content` (medido no V2). **A captura da URI antes
  do envio deixou de ter caso** (revisão contra o S2, 30/11/2026): o .NET só reescreve
  o `request.RequestUri` quando o handler segue um redirect, e os clientes MCP não
  seguem mais (D16). O 401 vem da própria URI da requisição. **A sessão sobrevive à
  troca** (V14, medido com o servidor real do SDK): com o mesmo `sub` e o mesmo
  `iss`, a requisição repetida responde 200 na mesma sessão, e a que levou 401 não
  chegou a ser processada;
- **com token recém-obtido nesta mesma requisição:** descarta-o do cache (se
  ainda for o da entrada), mas **não repete**. Um token que acabou de sair do
  endpoint e foi recusado é problema de configuração (`scope`, `resource`,
  audiência), e repetir só dobraria a carga. O 401 segue para o SDK. O descarte
  foi acrescentado no fechamento (24/11/2026): sem ele, o token recusado ficaria
  no cache e as requisições seguintes o reenviariam até ele vencer.
- **401 ou 403 à repetição** (acrescentado em 30/11/2026, no fechamento, pedido
  pelo dono): o token da repetição é recém-obtido, então vale a regra do item
  anterior: descarta-o do cache, se ainda for o da entrada, e **não repete de
  novo**. A resposta segue para o SDK. Antes, a resposta da repetição seguia sem o
  descarte, e o token recusado ficava no cache até vencer. Cenário "Repetição
  recusada descarta o token novo e não repete de novo"; guarda 13.29.

O motivo de repetir, contra o precedente que não repete (V12): no precedente o
destino é o próprio `apps/api`, e um 401 com token em cache é praticamente
impossível. Aqui o servidor é de terceiro, que revoga e rotaciona tokens, e na
resolução um 401 **tira o servidor da execução inteira**. A repetição é segura:
um 401 é a autenticação recusando a requisição antes de processá-la, e o limite
de uma tentativa atende ao "retry limits" da especificação MCP.

**403 em `apps/workers`:** **descarta** o token do cache (se ainda for o da
entrada) ou o guardado na sessão, **não repete** e não faz step-up. O 403 segue
para o SDK.

- **Por que descarta (mudou no fechamento, 24/11/2026; a redação anterior não
  descartava):** um 403 diz que o token não tem a permissão pedida, e a correção
  comum fica do lado do servidor de autorização (conceder o escopo, liberar o
  cliente). Essa mudança não altera a configuração do `McpServer`, então a
  impressão do D9 não a percebe, e o token antigo, emitido sem a permissão,
  ficaria no cache até vencer. Sem o teto do D8, isso pode ser horas. Descartado,
  a próxima requisição pede um token novo e a correção vale na hora. O custo é um
  pedido de token por 403, sob o pedido único por servidor. A conferência do
  protótipo levantou o ponto: a caixa aprovada diz que o token é "trocado quando o
  servidor MCP o recusa", e a redação anterior tornava a frase falsa para o 403.
- **Por que não repete:** com o mesmo token não adianta, e com um token novo só
  adianta se a permissão já tiver sido corrigida, o que o cliente não sabe. A
  especificação permite ao cliente `client_credentials` "abort the request
  immediately" (V3).
- Isso inclui o 403 de identidade da V14 ("the currently authenticated user does
  not match the user who initiated the session"), que só aparece se o servidor
  derivar a identidade de uma claim que muda entre tokens do mesmo cliente.

**Degradação por servidor (convenção 4).** No `try` por servidor de
`McpToolSetResolver.ResolveAsync`, todas as chamadas que podem falhar antes do
resultado estão dentro dele:

- a decifragem do secret;
- a construção do transporte;
- o pedido de token, que acontece na **primeira requisição** do `McpClient.CreateAsync`;
- o próprio `CreateAsync`.

A falha do token chega como `McpOAuthTokenException` (deriva de
`HttpRequestException`, com o motivo). O servidor sai do conjunto, com um
`Warning` que cita id, nome, motivo e host da URL de token, sem secret e sem
token (D10). A revalidação do D7 fica **fora** do `try`, antes, como a do nome de
header da #160, porque não conecta.

**Durante `tools/call`:** a falha do token ou o 401 que sobra depois da repetição
viram falha da chamada de tool, pelo caminho que qualquer falha de tool já tem
hoje. A task continua.

**401 e 403 em `apps/api`:** sem repetição, porque o token é sempre recém-obtido
(D9). A falha é `AccessTokenRejected` (D12).

**Alternativas recusadas:**

- Não repetir nunca: o primeiro 401 por token revogado na resolução tira o
  servidor da execução, quando um pedido a mais o recuperaria.
- Repetir também com token recém-obtido: dobra os pedidos para um erro que não
  se resolve repetindo.
- Step-up em 403: exige escolher escopos fora da configuração do operador, e a
  especificação dispensa.

### D12. Seis motivos novos em `McpConnectionTestFailureReason`

**Revisado na revisão do dono (24/11/2026).** A primeira redação tinha quatro
motivos, com `invalid_client` dentro de `TokenRequestRejected`. O protótipo
aprovado separa "o servidor de autorização recusou o cliente" de "recusou o
pedido", com orientações diferentes ao operador ("confira o client id, o secret e
a forma de autenticação" e "confira o escopo"). A separação está certa: são duas
ações diferentes, e é a régua que o próprio D12 usava. O design adota a separação
e mantém o motivo `TokenResponseInvalid`, que o protótipo não tem.

**Revisado de novo em 30/11/2026** (decisões do dono sobre as três propostas da
revisão contra o S2): o sexto motivo, `TokenEndpointBlocked`, para a URL de token
recusada pela guarda de destino (Proposta 2, opção (iii)); as mensagens sem a
`error_description` e com o `error` só da lista registrada (Proposta 1, D8); e a
`<causa>` de rede de `TokenEndpointUnavailable` com os textos de categoria do S2
(Proposta 3). Protótipo `1796010478-7690`.

| motivo | quando | mensagem da API (`message`, sem segredo) |
|---|---|---|
| `TokenEndpointBlocked` | a guarda de destino recusou o endereço resolvido da URL de token, antes de qualquer socket (D8) | "O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita." (texto fixo: sem host e sem o endereço recusado) |
| `TokenEndpointUnavailable` | conexão, DNS, TLS, prazo de 5 s, 408, 429, 5xx | "Não foi possível obter o token em `<host>`: `<causa>`.", com a `<causa>` da tabela abaixo |
| `OAuthClientRejected` | 4xx do endpoint de token com `error` `invalid_client`, ou 401 sem `error` | "O servidor de autorização `<host>` recusou o cliente (`<status>`[, `invalid_client`])." |
| `TokenRequestRejected` | os demais 4xx do endpoint de token | "O servidor de autorização `<host>` recusou o pedido de token (`<status>`[, `<error>`])." e, nos dois sinais do D3, " Se o servidor de autorização não aceita o parâmetro resource, desligue o envio dele." |
| `TokenResponseInvalid` | 2xx inutilizável, 3xx | "A resposta do endpoint de token `<host>` não pode ser usada: `<o que faltou>`." com `<o que faltou>` entre "resposta sem access_token", "token_type diferente de Bearer", "resposta que não é JSON", "expires_in inválido", "access_token com caractere não permitido" e "redirect para outro endereço, que não é seguido" |
| `AccessTokenRejected` | 401 ou 403 do servidor MCP com o token obtido | "O servidor MCP recusou o token obtido (HTTP `<status>`)." |

Entre colchetes, o que só aparece quando a resposta trouxe o `error` **e ele é um
dos sete códigos registrados** (D8); o texto exibido é a constante da lista, nunca
o valor recebido. Um `error` fora da lista não aparece: a mensagem fica com o host e
o status. `<host>` é o `Uri.Authority` da URL de token. A `error_description` não
aparece em nenhuma mensagem (D8).

**A `<causa>` de `TokenEndpointUnavailable`** (Proposta 3):

| o que aconteceu | `<causa>` | fonte |
|---|---|---|
| status 408, 429 ou 5xx | "HTTP `<status>`" | aprovado |
| prazo total de 5 s (o `CancelAfter`, não o chamador) | "tempo esgotado (5 s)" | aprovado; o "O servidor não respondeu no tempo limite." do S2 não diz o prazo, que aqui é fixo e citado |
| `HttpRequestError.NameResolutionError` | "o nome do servidor não foi encontrado (DNS)" | `McpFailureClassification.NameResolutionMessage` (S2) |
| `HttpRequestError.ConnectionError` | "a conexão com o servidor não foi estabelecida" | `ConnectionMessage` (S2) |
| `HttpRequestError.SecureConnectionError` | "a conexão segura (TLS) com o servidor falhou" | `SecureConnectionMessage` (S2) |
| outro erro de rede | "não foi possível conectar ao servidor" | `OtherNetworkMessage` (S2) **sem** "MCP": aqui o servidor é o de autorização, e "servidor MCP" afirmaria o destino errado (convenção 13) |

O texto do S2 entra com a inicial minúscula e sem o ponto final, porque vem depois
de dois-pontos. A causa não lê `exception.Message` nem o nome do `HttpRequestError`
(a redação anterior citava `ConnectionError` e `NameResolutionError`), pela mesma
régua do D8 do S2. Em `apps/api`, a causa é montada a partir das constantes de
`McpFailureClassification`, com a conversão acima, e não por cópia literal; um
teste compara cada causa com a constante, para que uma mudança no texto do S2 mude
também esta. Em `apps/workers`, o log da falha do token segue o requisito do S2 (o
motivo, o tipo da exceção, o status quando houver e a categoria de rede), sem frase.

**Nenhuma requisição ao servidor MCP** nos cinco motivos do token
(`TokenEndpointBlocked` e os quatro seguintes), o que é verdade por construção: a
falha do token acontece antes de montar o transporte (D5, D11). A mensagem dos
quatro termina com " Nenhuma requisição foi feita ao servidor MCP."; a de
`TokenEndpointBlocked` termina com "Nenhuma requisição foi feita.", porque ali
nenhuma requisição saiu para lugar nenhum, nem ao endpoint de token, e a forma é a
do `DestinationBlocked` do S2. **Nomes:** `TokenEndpointUnavailable`, e não o
`TokenEndpointUnreachable` do protótipo, porque o motivo cobre também 5xx e 429, em
que o endpoint respondeu, e "inalcançável" afirmaria o que não aconteceu
(convenção 13). `OAuthClientRejected` é o nome do protótipo, adotado.
`TokenEndpointBlocked` é o do dono.

**Como a recusa da guarda vira `TokenEndpointBlocked`, e não `DestinationBlocked`.**
A guarda é a mesma do S2: o `ConnectCallback` do `GuardedConnect` lança
`DestinationBlockedException`, que chega embrulhada numa `HttpRequestException` com
`HttpRequestError.ConnectionError`. O cliente de token a reconhece com
`DestinationBlockedException.FindIn` **antes** de classificar a falha como rede
(a ordem do `Classify` do S2), e devolve `TokenEndpointBlocked` como resultado, sem
lançar. Dois defeitos possíveis, os dois com guarda (13.23): a exceção escapar do
cliente de token e chegar ao `McpFailureClassification.Classify` do tester, que a
classifica como `DestinationBlocked` com o texto do servidor MCP; ou o cliente
checar rede antes da guarda, e a recusa sair `TokenEndpointUnavailable` com "a
conexão com o servidor não foi estabelecida", que afirma uma tentativa que não
houve.

**Os seis entram depois dos três do S2** (`DestinationBlocked`, `RedirectRefused`,
`UnexpectedResponse`), no mesmo enum e no mesmo `Record` do frontend. Onde dois
coincidem (revisão contra o S2, 30/11/2026):

| situação | candidatos | vence | motivo |
|---|---|---|---|
| o endpoint de token responde 3xx | `TokenResponseInvalid` (#161) e `RedirectRefused` (S2) | `TokenResponseInvalid` | a orientação do `RedirectRefused` manda cadastrar a URL final do **servidor MCP**, e aqui é a URL de token |
| a URL de token resolve para destino recusado | `DestinationBlocked` (S2), `TokenEndpointBlocked` ou `TokenEndpointUnavailable` (#161) | `TokenEndpointBlocked` (decisão do dono, 30/11/2026) | a orientação aprovada do `DestinationBlocked` fala do endereço do **servidor MCP**, e aqui é a URL de token; `TokenEndpointUnavailable` afirmaria que o endpoint não respondeu, e nenhuma conexão foi tentada |
| o servidor MCP de um servidor OAuth resolve para destino recusado | `DestinationBlocked` (S2) | `DestinationBlocked` | o token já foi obtido, e o destino recusado é o do servidor MCP: o texto do S2 serve sem mudança |
| o servidor MCP de um servidor OAuth responde 3xx | `RedirectRefused` (S2) | `RedirectRefused` | o texto do S2 serve sem mudança |
| o servidor MCP de um servidor OAuth responde 401 ou 403 | `AccessTokenRejected` (#161) e `CredentialRejected` | `AccessTokenRejected` | abaixo |
| erro JSON-RPC ou outro status do servidor MCP | `UnexpectedResponse` (S2) | `UnexpectedResponse` | o tipo de autenticação não muda a resposta do servidor MCP |

`CredentialRejected` **não** é reaproveitado para o 401 do servidor MCP no tipo
novo. A explicação dele no painel é "Gere um novo token e salve a credencial
novamente" (`ConnectionTestResultAlert.tsx:26-27`), e aqui o token é gerado
sozinho. A causa provável é `scope`, `audience`, `resource` ou permissão do
cliente no servidor MCP, e reaproveitar a explicação afirmaria uma ação que não
resolve (convenção 13). `CredentialDecryptionFailed`, `HostUnreachable` e `Unknown`
valem para o tipo novo sem mudança. **O detalhe de `HostUnreachable` com o tipo
novo é o texto fixo por categoria do S2** (D8 dele): nome não encontrado, conexão
não estabelecida, TLS, tempo esgotado ou outra falha de rede, sem a mensagem da
exceção (revisão contra o S2, 30/11/2026; antes era a mensagem da
`HttpRequestException`). O quadro `HostUnreachable` da versão `1796010478-7690`
traz esse texto como detalhe ("A conexão com o servidor não foi estabelecida.").

**É contrato com o frontend** (convenção 12, V10 da #160). A união
`McpConnectionTestFailureReason` (`types/mcpServer.ts:37-44`, depois do S2) e o `Record`
exaustivo `failureExplanations` (`ConnectionTestResultAlert.tsx:23-38`) não
conhecem os valores novos. Até a #310, um resultado com motivo novo mostra o
código no `<Code>` e a mensagem da API como detalhe, com a frase de explicação
vazia (`failureExplanations[reason]` é `undefined`). Só um servidor do tipo novo
produz esses motivos, e ele só existe criado pela API até a #310 (D13).

**Alternativas recusadas:**

- Os quatro da primeira redação, com `invalid_client` em `TokenRequestRejected`:
  junta duas ações do operador.
- Um motivo por código de erro OAuth (`InvalidScope`, `UnauthorizedClient`,
  `InvalidTarget`…): o vocabulário é do servidor de autorização, e o código já vai
  na mensagem.
- `CredentialRejected` para o 401 do servidor MCP: convenção 13, acima.
- `Unknown` para tudo e o detalhe na mensagem: é a forma do D3 da #160, mas lá o
  estado era inalcançável em operação normal. Aqui são o caminho comum de
  diagnóstico do tipo.
- **Proposta 2, opção (i): reaproveitar o motivo `DestinationBlocked` do S2**
  (recusada pelo dono em 30/11/2026): a orientação aprovada dele ("…Use o endereço do
  servidor MCP…") fica errada para a URL de token (convenção 13).
- **Proposta 2, opção (ii): generalizar a orientação do `DestinationBlocked` para
  servir aos dois casos** (recusada pelo dono em 30/11/2026): exigiria nova versão do
  protótipo do S2, que já estava mesclado.
- `TokenEndpointUnavailable` para a recusa da guarda: afirmaria que o endpoint não
  respondeu, e nenhuma conexão foi tentada.

### D13. Sequenciamento: protótipo aprovado, depois esta change, depois a tela (#310)

**Os portões (decisões do dono, 24 e 25/11/2026):** nenhum desenvolvimento desta
change começa antes de três portões.

- **Protótipo aprovado.** Nenhum desenvolvimento começa sem ele, nem o backend
  desta change nem a tela da #310. O motivo de segurar também o backend: o
  protótipo fixa quais campos existem, quais são obrigatórios e os textos, e isso
  é contrato do `apps/api` (D3, D6, D7, D12). **Cumprido:** canvas
  https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK, versão `1796015944-5763`
  (30/11/2026), copiado em `design/` (`design/PROTOTIPO.md`). A conferência frase a frase não
  deixou divergência que exija outra versão.
- **Correção do achado S1 mesclada** (#316, change `mcp-edicao-servidor-url`).
  **Cumprido em 30/11/2026:** PR #321, merge `1a343c4`. A regra é a da D-1 (URL
  inteira, comparação de texto), e o delta de `mcp-server-catalog` foi refeito sobre
  a spec viva (tarefa 0.6). A exceção da convenção 23 está no
  `01-ARQUITETURA_E_CONVENCOES.md`.
- **Correção do achado S2 mesclada** (#320, advisory GHSA-3j3v-pm5v-5jqv), decisão
  do dono de 25/11/2026. **Cumprido em 30/11/2026:** PR #323, merge `17f4d84` (commit
  da change `e364d75`). Ela fixa a política de redirect e de destino para os quatro
  tipos, e esta change a herda (D16).
- **Regra da `Url` por papel mesclada** (#324, change `mcp-url-credencial-por-papel`),
  decisão do dono de 30/11/2026. **Cumprido em 30/11/2026:** PR #325, merge `960cbe0`
  (commit da change `b008a7a`). Ela muda o requisito "Atualização de servidor MCP" e a
  regra que a D-1 segue; a D-1 foi reescrita por papel e aprovada (D6), e o delta foi
  reconferido contra a spec viva de `960cbe0` (tarefa 0.6).

A ordem é (decisão do dono, 25/11/2026):

1. Protótipo aprovado (cumprido).
2. **Correção do S1** (#316), mesclada.
3. **Correção do S2** (#320), mesclada.
3a. **Regra da `Url` por papel** (#324), antes do apply desta change (decisão do
   dono, 30/11/2026).
4. **Backend (esta change),** em `apps/api` e `apps/workers`, **numa change só**
   (decisão do dono no B1: o teste de acordo e o cliente de token só se provam
   juntos).
5. **Tela (#310),** com o protótipo aprovado como requisito de entrada.

**O que esta change reaproveita da correção do S1** (regra revista para a URL
inteira; não há mais comparador a reaproveitar):

- **a regra**, aplicada à `Url` do MCP no tipo novo (D-1 do D6);
- **o método `UrlChanged` e a lista do `trim`** no `McpServer`, no mesmo app, e o
  motivo `UrlChanged` do resultado do update, com a mensagem do 400. A D-1 acrescenta
  o ramo `OAuthClientCredentials` no mesmo `UpdateDetails`;
- **o padrão da tela:** o `urlChanged` do frontend e o aviso dentro do campo, que a
  #310 usa com o aviso composto.

A regra da **URL de token** e do **client id** do D6 também é comparação da string
inteira, então as três regras do tipo OAuth passam a ser da mesma forma.

**O que esta change herda da correção do S2,** e precisa ser revisto quando ela
fixar a política (o portão 0.8 lista). **Revisado contra o commit `e364d75` em
30/11/2026, antes do merge:** a guarda e o redirect no D8 e no D16, a repetição no D11,
os motivos no D12, a lista de espaços no D6; os textos das mensagens do endpoint de
token e do destino recusado foram decididos pelo dono no mesmo dia (D8, D12; "Open
Questions", item 8). **Portão 0.8 cumprido no merge `17f4d84`**, que não mudou as
specs nem o código em relação a `e364d75`; os pontos revistos foram:

- o texto de `AccessTokenRejected` e a orientação ao operador, se a política mudar o
  que acontece num redirect (D12, protótipo);
- o `McpOAuthBearerHandler` (D5, D11): a repetição pela URI da requisição e o que ele faz
  com uma resposta 3xx, se o redirect deixar de ser seguido;
- os cenários do requisito "Access token não acompanha redirect do servidor MCP" e o
  guarda 13.20, que passam a valer contra a política do S2;
- o cliente do endpoint de token (D8), que já não segue redirect, e a guarda de
  destino que o S2 definir para a URL de token.

A convenção 1 (catálogo → execução → UI) continua: a tela vem por último no
**código**. O protótipo vem antes de tudo porque é especificação, não código.

**Janela entre esta change e a #310** (requisito de entrada da #310):

- um servidor `OAuthClientCredentials` criado pela API aparece com rótulo vazio
  na tabela (`McpServerTable.tsx:83`) e no card (`McpServerConfigCard.tsx:33`),
  porque `authTypeLabels` é um `Record` exaustivo sem a chave nova;
- o formulário de edição não o salva sem os campos novos (400 nos campos OAuth);
- os seis motivos novos aparecem sem explicação (D12);
- nada é perdido e a execução não é afetada.

**O gatilho do comentário de `McpServerForm.tsx:441-454`:** o comentário diz que
a caixa "Como a credencial sai em cada requisição" fica falsa se "a #161 trocar a
forma (token obtido e renovado)". Ela **continua verdadeira**: a caixa só
aparece com `CustomHeader`, e esta change não muda a montagem do `CustomHeader`
em nenhum dos dois apps (D5). O que fica errado é a cláusula do gatilho, que
supunha que a #161 mudaria a forma do tipo existente. A #310 reescreve o
comentário. O tipo novo ganha a caixa própria do protótipo (decisão 8 do dono),
cujas frases estão conferidas em "Divergências do protótipo".

**Ordem em relação ao achado S1 (revisão do dono, B5; registro histórico de
24/11/2026).** **Estado em 30/11/2026:** a ordem foi seguida; S1 em `1a343c4`, S2 em
`17f4d84` e #324 em `960cbe0`, todos antes desta change. Recomendação da época: **a
correção do S1 primeiro, depois esta change, depois a #310.**

- O S1 está **em produção** nos dois tipos existentes, e esta change não o toca:
  o D6 protege só o tipo novo. Cada semana de espera é exposição real; esta
  change entrega capacidade nova, que não tem usuário até a #310.
- A correção do S1 é pequena (`UpdateDetails` e o handler, mais o aviso do
  formulário). Ela fixa a regra de "URL mudou" para os três tipos. Esta change
  depois a aplica também à `Url` do MCP no tipo novo, em vez de nascer com uma
  regra que a correção mudaria.
- A #310 depois de as duas mudarem o formulário evita conferir a tela duas vezes
  (convenção 14).
- A alternativa (esta change primeiro, que já está desenhada) deixa a exposição
  mais tempo em produção para ganhar uma ordem de trabalho mais cômoda.

**Alternativas recusadas:**

- **Prototipar só antes da #310:** o backend fixaria campos, obrigatoriedade e
  textos de erro sem a tela que os mostra, e a #310 descobriria o que falta quando
  o contrato já estivesse implantado (o caso de `audience`, achado nesta revisão,
  é o exemplo).
- Uma change só com a tela: inverte a ordem segura de deploy e acopla o archive à
  conferência visual.
- Segunda change da mesma #161: a #161 fecha no merge desta, e a de tela
  nasceria sem issue aberta (convenção 23).

### D14. Duplicação: continua duplicada, e o gatilho do D6 da #160 é respondido

**O gatilho disparou** ("a #161 entregar a terceira variante, quando a forma
final da montagem for conhecida"). A forma final é conhecida, e ela **desfaz** a
duplicação que o gatilho vigiava em vez de completá-la:

- em `apps/api`, a montagem continua um `switch` sobre `AdditionalHeaders`, com
  um terceiro ramo `Bearer <token novo>`;
- em `apps/workers`, o tipo novo sai do `AdditionalHeaders` e passa por um
  `HttpClient` próprio com `DelegatingHandler` e cache (D5, D9).

Não há mais uma função igual nos dois lados para extrair. O que ficou parecido
são os três ramos estáticos, e eles têm três linhas.

**A duplicação nova** é o cliente do endpoint de token (pedido, leitura e
classificação da resposta, D8), que nasce igual nos dois apps, com cerca de 150
linhas. Fica duplicado, cada cópia com comentário apontando a outra. A régua de
`libs/` do `config.yaml` e a convenção 2 pedem consumidores com código idêntico
**e estável**, e o precedente da casa para o par api ↔ workers é a cópia com
teste de acordo:

- o cifrador de MCP é copiado, e `McpServerCrossAppCompatibilityTests` é o
  acordo (convenção 3);
- o `ServiceAccessTokenSource` é copiado de propósito entre `apps/inbox` e
  `apps/connectors` (V12).

Aqui o acordo é o teste de compatibilidade com um endpoint de token falso que
confere o pedido recebido, rodado contra o `apps/api` real e o `apps/workers`
real (tarefas do grupo 9), mais a mesma lista de cenários de spec para os dois
apps (`mcp-oauth-client-credentials`).

O `ServiceAccessTokenSource` do `apps/inbox` não é consumidor do mesmo código.
Configuração estática, `scope` constante, sem `resource`, sem Basic e com outra
classificação de falha (V12). Somá-lo aos dois daria "quatro consumidores" de
coisas diferentes.

**Gatilho para reavaliar (convenção 22):** um terceiro app precisar obter token
de um cliente OAuth configurado pelo operador, ou uma divergência entre as duas
cópias aparecer no teste de acordo ou num defeito.

**Alternativas recusadas:**

- `libs/McpOAuth` com o cliente de token: dois consumidores, em código que
  nasce nesta change e ainda não provou estabilidade. A primeira correção
  precisaria de versão nova da lib e da atualização dos dois apps.
- Extrair os ramos estáticos de `BuildTransport`: três linhas, e as diferenças
  deliberadas do D6 da #160 (`OwnsSession`, client nomeado) continuam.

### D15. Deploy, migração e rollback

- Migração aditiva em `apps/api`, `<ts>_AddMcpServerOAuthClientCredentials`:
  cinco colunas `text NULL` e uma `boolean NULL`, sem default e sem backfill. As
  linhas existentes não são do tipo novo.
- Migração espelho em `apps/workers`, nunca aplicada em runtime (V8 da #160).
- `apps/api` e `apps/workers` no mesmo `docker compose up` (`docs/deployment.md`,
  passo 4).
- **Rollback só do `apps/workers` para a v1.0.0: seguro.** A tolerância do D5 da
  #160 está na tag (V11). Um servidor `OAuthClientCredentials` sai da execução
  com `Warning`, os demais continuam, e as colunas novas são ignoradas pelo
  modelo antigo.
- **Rollback só do `apps/api`:** o `apps/api` antigo lê `"OAuthClientCredentials"`
  com `HasConversion<string>()` estrito e falha em toda consulta que materialize
  aquela linha, inclusive `GET /mcp-servers`. **Antes, converter ou remover os
  servidores do tipo novo.** Mesma providência da #160.
- O `Down` da migração remove as colunas, e os dois apps desta change passam a
  falhar em `mcp_servers`. Só roda junto com o rollback dos dois, depois da
  conversão.
- **Nenhuma variável de ambiente nova.** O secret usa a chave
  `Mcp:CredentialEncryptionKey` que já existe. Os prazos (5 s, 10 s, 60 s) são
  constantes (convenção 2: não há cenário de outro valor por ambiente), num
  `McpOAuthTokenSchedule` injetável para os testes.

### D16. Redirect do servidor MCP no tipo novo (aprovado pelo dono em 25/11/2026; refeito contra o S2 em 30/11/2026)

**Herdado da correção do S2 (`e364d75`):** os clientes MCP dos dois apps não seguem
redirect, em nenhum tipo de autenticação. Para o tipo novo, isso resolve o que este D16
tratava:

- **o access token não acompanha um redirect** porque nenhuma requisição sai para o
  endereço do redirect: toda resposta de 300 a 399 do servidor MCP é `RedirectRefused`
  no `apps/api` e exclui o servidor no `apps/workers`;
- **a repetição do D11 vai à URI da própria requisição**, e a captura da URI antes do
  envio deixou de ter caso (D11);
- **a D16-a** (o 401 que vinha do destino de um redirect na mesma origem) deixou de
  existir: o redirect não é seguido, e o operador cadastra a URL final.

Requisito "Access token não acompanha redirect do servidor MCP"
(`mcp-oauth-client-credentials`), refeito sobre um cliente que não segue redirect, e
guarda 13.20 refeito (`tasks.md`).

## Estrutura de pastas proposta

```
openspec/changes/mcp-autenticacao-oauth-client-credentials/
  design/
    PROTOTIPO.md                         # novo: fonte, versão, decisões do dono, regras de uso (D13)
    Main.dc.html, Erros.dc.html,         # novos: cópia sem edição do protótipo aprovado,
    Testes.dc.html, Detalhe.dc.html,     #   versão 1796015944-5763, sha256 conferidos (V15)
    canvas.json

apps/api/src/Buteco.Api/
  McpServers/
    Entities/
      McpServerAuthType.cs                 # alterado: membro OAuthClientCredentials (D1)
      McpOAuthClientAuthMethod.cs          # novo: ClientSecretBasic | ClientSecretPost (D1)
      McpServer.cs                         # alterado: seis propriedades OAuth; UpdateDetails limpa
                                           #   a credencial quando a URL de token ou o client id muda (D6)
    Validation/
      McpAuthHeaderRules.cs                # sem mudança de regra; a mensagem de authType já sai do enum
      McpOAuthRules.cs                     # novo: regras do D7, e a revalidação da linha salva
    OAuth/
      McpOAuthTokenClient.cs               # novo: pedido e leitura da resposta (D8), sem cache (D9);
                                           #   cópia de apps/workers registrada (D14)
      McpOAuthTokenResult.cs               # novo: token | falha classificada (D12)
      McpOAuthResource.cs                  # novo: resource canônico da URL do MCP (D3)
      McpOAuthRedaction.cs                 # novo: substituição do access token (D10)
    Endpoints/McpServerEndpoints.cs        # alterado: McpOAuthRules nos três pontos de entrada
    Requests/
      CreateMcpServerRequest.cs            # alterado: seis campos com [JsonPropertyName] (D1)
      UpdateMcpServerRequest.cs            # idem
      TestMcpServerConfigRequest.cs        # idem
    Responses/McpServerResponse.cs         # alterado: seis campos com [JsonPropertyName]
    Commands/
      CreateMcpServer/                     # alterados: command e handler levam a configuração OAuth
      UpdateMcpServer/                     # alterados: idem, e a regra do D6
      TestUnsavedMcpServerConnection/      # alterados: idem
      TestSavedMcpServerConnection/        # alterado: passa a configuração OAuth persistida
    Queries/ListMcpServerTools/            # alterado: idem
    Connectivity/
      McpAuthConfiguration.cs              # novo: record com AuthType, credencial, AuthHeaderName e os
                                           #   campos OAuth, para a assinatura do tester não crescer a
                                           #   cada tipo
      IMcpConnectionTester.cs              # alterado: TestAsync/ListToolsAsync recebem McpAuthConfiguration
      McpConnectionTester.cs               # alterado: pede o token antes de montar o transporte (D5),
                                           #   revalida a linha (D7), redige o token das mensagens (D10)
      McpConnectionTestFailureReason.cs    # alterado: seis motivos (D12)
  AgentMcpBindings/Commands/ReplaceAgentMcpServers/
    ReplaceAgentMcpServersCommandHandler.cs  # alterado: repassa McpAuthConfiguration
  Infrastructure/
    AppDbContext.cs                        # alterado: mapeia as seis colunas
    Migrations/
      <ts>_AddMcpServerOAuthClientCredentials.cs (+ .Designer.cs, snapshot)  # novo: 4 colunas text NULL
  Program.cs                               # alterado: client nomeado McpOAuthToken (D8)

apps/api/tests/Buteco.Api.Tests/
  Support/FakeMcpServerHttpMessageHandler.cs     # alterado: exige um Bearer configurável e registra o recebido
  Support/FakeOAuthTokenEndpointHandler.cs       # novo: confere o pedido recebido, responde por cenário,
                                                 #   segura a resposta, conta pedidos
  McpOAuthValidationTests.cs                     # novo: D7 pelos endpoints
  McpServerOAuthEndpointsTests.cs                # novo: criação, consulta, formato de fio bruto (D1), transições (D6)
  McpServerOAuthConnectionTests.cs               # novo: teste não salvo e salvo, descoberta, PUT de vínculo,
                                                 #   os seis motivos, linha salva inválida, sem segredo (D10)
  McpOAuthTokenClientTests.cs                    # novo: pedido e resposta (D8), unidade, com handler falso
  McpServerOAuthMigrationTests.cs                # novo: linha anterior à migração lê as colunas nulas
  HttpClientHeaderRedactionTests.cs              # alterado: guarda para McpOAuthToken
  McpConnectionTesterListToolsTests.cs           # alterado: só a assinatura nova

apps/workers/src/Buteco.Workers/
  Mcp/
    Entities/
      McpServerAuthType.cs                 # alterado: membro OAuthClientCredentials
      McpOAuthClientAuthMethod.cs          # novo: espelho
      McpServer.cs                         # alterado: seis propriedades
    OAuth/
      McpOAuthTokenClient.cs               # novo: cópia de apps/api (D14)
      McpOAuthTokenCache.cs                # novo: cache, impressão, pedido único, espera (D9)
      McpOAuthTokenSchedule.cs             # novo: margem, espera, prazo (D15)
      McpOAuthBearerHandler.cs             # novo: anexa o token, 401 com repetição (D5, D11)
      McpOAuthResource.cs                  # novo: cópia
      McpOAuthRedaction.cs                 # novo: cópia
      McpOAuthTokenException.cs            # novo: HttpRequestException com o motivo (D11)
    McpTransportFactory.cs                 # alterado: HttpClient por servidor para o tipo novo (D5);
                                           #   AddHttpClient registra também McpOAuthToken (D8)
    McpToolSetResolver.cs                  # alterado: revalidação (D7), log sem exceção para o tipo
                                           #   novo (D10)
  Infrastructure/
    AppDbContext.cs                        # alterado: seis colunas
    Migrations/
      <ts>_AddMcpServerOAuthClientCredentials.cs (+ .Designer.cs, snapshot)  # novo: espelho
  Program.cs                               # alterado: McpOAuthTokenCache e Schedule singletons

apps/workers/tests/Buteco.Workers.Tests/
  Mcp/Support/FakeMcpServerHttpMessageHandler.cs  # alterado: Bearer configurável, 401 programável
  Mcp/Support/FakeOAuthTokenEndpointHandler.cs    # novo: cópia do fake de apps/api
  Mcp/McpOAuthTokenClientTests.cs                 # novo: pedido e resposta (D8)
  Mcp/McpOAuthTokenCacheTests.cs                  # novo: margem, impressão, sem expires_in, pedido único,
                                                  #   espera (D9), com FakeTimeProvider
  Mcp/McpOAuthBearerHandlerTests.cs               # novo: um token por servidor, renovação no meio, 401 (D11)
  Mcp/McpToolSetResolverTests.cs                  # alterado: degradação do tipo novo, sem segredo no log
  Mcp/McpToolExecutionEndToEndTests.cs            # alterado: ponta a ponta com token obtido
  Mcp/HttpClientHeaderRedactionTests.cs           # alterado: guarda para McpOAuthToken

tests/CrossAppTaskStoreCompatibility.Tests/
  McpServerCrossAppCompatibilityTests.cs          # alterado: OAuthClientCredentials no acordo por nome, e a
                                                  #   linha gravada pelo apps/api usada pelo apps/workers
  Support/CrossAppFakeOAuthTokenEndpoint.cs       # novo: endpoint de token falso que confere o pedido
  Support/CrossAppFakeMcpServerHandler.cs         # alterado: exige o Bearer emitido pelo fake de token
```

Nada em `libs/` (D14). Nenhum `ProjectReference` novo entre apps.

## Divergências da implementação (convenção 9)

Registradas durante o apply (30/11/2026). Nenhuma muda contrato (nome de fio, motivo, texto das
mensagens do D7, do D8 ou do D12, regra do D6) nem texto de tela.

**Decisões do dono, 30/11/2026:** a 1 aprovada, e a mensagem entrou na tabela do D7; da 2 à 9
aceitas como estão; a 10 fica, como segunda camada, com o guarda do defeito composto (D10).

1. **`oauthSendResource` que não é booleano.** O D7 manda recusar com 400 no campo, mas a tabela de
   mensagens não tinha texto para ele (o protótipo só tem a caixa de seleção, que não produz o
   caso). A mensagem é "O envio do parâmetro resource precisa ser true ou false." Para o 400 sair no
   campo, e não como 400 genérico de leitura do corpo, o campo chega aos requests como
   `JsonElement?` e é lido no endpoint (cenário "Envio do resource que não é booleano é rejeitado").
2. **A configuração OAuth validada** viaja do endpoint à entidade num record próprio,
   `McpOAuthSettings` (`McpServers/Entities`), com os defaults do método e do envio do `resource` já
   aplicados; o do pedido de token é `McpOAuthConfiguration` (`McpServers/OAuth`). A estrutura de
   pastas não os listava.
3. **A comparação dos três campos de destino** é a do `UrlChanged`, exposta como
   `McpServer.Differs` (pública) para o handler descrever na linha de log quais campos mudaram, sem
   uma segunda regra (D-1).
4. **O log do `apps/workers` para o tipo novo não leva mensagem nenhuma**, nem redigida: depois do S2
   (D11 dele, #318), o log de falha de conexão MCP não leva a mensagem da exceção para nenhum tipo.
   O tipo novo segue essa regra, mais estrita que a do D10 ("mensagem redigida"), e acrescenta o
   host da URL de token. A substituição do token continua nas mensagens que vão à resposta do
   `apps/api` (D10).
5. **O cliente de token do `apps/workers` não lê a `error_description`**: ela só serve à frase do
   `resource`, que é texto da tela do `apps/api`. A cópia do D14 é a mesma no pedido e na
   classificação dos motivos.
6. **Testes existentes que mudaram, só de assinatura** (5.6): `McpConnectionTesterListToolsTests`
   (três chamadas de `ListToolsAsync` com `McpAuthConfiguration`) e `McpConnectionTesterDnsTests` (o
   construtor recebe o `McpOAuthTokenClient`, e a chamada de `TestAsync`). Nenhuma asserção mudou.
7. **`McpTransportFactory` do `apps/workers`** recebe o `IHttpMessageHandlerFactory` e o cache como
   parâmetros opcionais, para os testes que montam a fábrica só com o client nomeado continuarem
   sem edição; o DI de produção injeta os dois.
8. **Cenário "expires_in longo é usado como informado" corrigido** (delta
   `mcp-oauth-client-credentials`): com `expires_in` 86400, a regra da margem (`min(60 s, validade /
   2)` = 60 s) reaproveita o token até 86340 s, e o cenário pedia reaproveitar aos 86341 s, o que
   contradiz a regra. O número do cenário passou a 86339 s; a regra não mudou.
9. **Fake do servidor MCP do workers** ganhou `Authorize` por método e Bearer, valendo também para o
   GET do stream e o DELETE da sessão: sem isso, o fallback do SDK para SSE recebia 202 e a conexão
   com token recusado esperava 30 s no teste. Não é comportamento de produção.
10. **Substituição do token na resposta do teste de conexão** (D10, guarda 13.7): desde o S2 nenhuma
    mensagem do teste leva o texto da exceção, e as mensagens do tipo novo não citam o token; sem a
    substituição, o token não tem por onde chegar à resposta, e o guarda só reprova com o defeito
    composto (sem a substituição e com a mensagem da exceção de volta). A substituição fica como
    segunda camada.

## Risks / Trade-offs

Cada risco tem contraparte verificável (convenção 10).

- **[Secret reenviado por redirect (V4)]** → `AllowAutoRedirect = false` no
  client `McpOAuthToken` (D8). Contraparte: cenário "Redirect do endpoint de
  token não é seguido" (`mcp-oauth-client-credentials`), em teste unitário dos
  dois apps com um handler que responde 307 e afirma o pedido único, e um teste
  de composição que afirma `AllowAutoRedirect == false` no handler primário do
  registro de produção. O handler falso sozinho não prova o registro, porque
  quem segue o redirect é o `SocketsHttpHandler`.
- **[Pedido de token pendurado segurando o lock (V7)]** → prazo total de 5 s
  (D8). Contraparte: cenário "Endpoint de token que não responde falha no
  prazo", com handler que nunca completa e `FakeTimeProvider`.
- **[Corrida na renovação]** → pedido único por servidor (D9). Contraparte:
  cenário "Dez execuções simultâneas, um pedido", com o fake de token segurando
  a resposta até as dez estarem esperando, e o par "dois servidores, dois
  pedidos". Demonstração de reprovação no grupo 13.
- **[Token de um servidor enviado a outro]** → embrulho por transporte (D5).
  Contraparte: cenário "Cada servidor recebe o próprio token", com dois
  servidores do tipo novo em paralelo e o fake de cada um conferindo o token.
- **[Token velho depois de editar a configuração]** → impressão da configuração
  (D9). Contraparte: cenário "Configuração editada não reaproveita o token".
- **[Execução mais longa que o token]** → token conferido por requisição (D5).
  Contraparte: cenário "Token renovado no meio de uma execução", com
  `FakeTimeProvider` avançando entre `tools/list` e `tools/call`.
- **[Secret ou token em log ou resposta (V5, V6)]** → D10. Contraparte:
  cenários "Nenhum log nem resposta com o secret" e "Token ecoado pelo servidor
  MCP não chega ao log" (os dois apps). Os testes capturam as linhas reais do
  logger e o texto bruto das respostas. **Limite declarado:** o eco parcial ou
  codificado do token não é coberto (D10), e não há teste porque não há forma
  finita de enumerar codificações.
- **[`invalid_client` contra Basic por codificação errada (V4)]** → codificação
  de formulário antes do Base64. Contraparte: cenário "Basic com caracteres
  especiais", em que o fake **decodifica** como um servidor faria e compara com
  o id e o secret originais. Comparar o Base64 com o que o teste montou seria
  circular (convenção 15, sexta forma).
- **[Desvio da discovery da especificação MCP (D2)]** → decisão do dono, sem
  contraparte de teste: é escolha de escopo, não comportamento. Fica registrada
  em D2 com o gatilho de reavaliação.
- **[Servidor de autorização que recusa `resource` (D3, V13)]** → `resource`
  desligável por servidor, e a mensagem de `TokenRequestRejected` sugere
  desligá-lo nos dois sinais do D3. Contraparte: cenários "Servidor de autorização
  recusa o resource" (com e sem os sinais), "resource desligado não vai" e "audience
  presente vai no corpo" (`mcp-oauth-client-credentials`).
- **[Servidor de autorização que exige `audience` (V13)]** → campo
  `oauthAudience`. Contraparte: o par "audience presente vai no corpo" e "sem
  audience o parâmetro não vai".
- **[Padrão Basic contra o OAuth 2.1 (V3)]** → o padrão é decisão do dono, e o
  corpo é selecionável. Um servidor só-OAuth-2.1 que não aceite Basic responde
  `invalid_client`, que vira `OAuthClientRejected`, e a orientação aprovada manda
  conferir "a forma de autenticação do cliente". Contraparte: o cenário "Cliente
  recusado pelo endpoint de token".
- **[Sessão MCP amarrada a uma claim que muda entre tokens (V14)]** → não
  testável contra servidores reais. O servidor do SDK amarra por `sub`, `iss`, e
  o token de `client_credentials` do mesmo cliente mantém os dois. Um servidor que
  amarre por outra claim responde 403 na repetição. O D11 não repete 403, e a
  chamada falha como qualquer falha de tool. Justificativa registrada aqui.
- **[`expires_in` absurdo ou validade longa demais (A4)]** → recusa fora de 1 a
  `2^31 - 1` (D8). Uma validade longa é usada como informada, e o 401 ou o 403
  descartam o token (D11). Contraparte: cenários "expires_in fora de intervalo",
  "expires_in longo é usado como informado" e "403 não repete e descarta".
- **[Permissão corrigida no servidor de autorização sem efeito até o token vencer]**
  → descarte no 403 (D11). Contraparte: cenário "403 não repete e descarta".
- **[Edição do tipo OAuth que mantém o secret com outra Url, URL de token ou client
  id (D-1)]** → regra por papel (D6): só o Admin pelo papel gravado, com aviso e linha
  de log; os demais, 400.
  Contraparte: cenários "Trocar a URL do servidor MCP sem secret novo é rejeitado",
  "Trocar só o caminho da URL do servidor MCP sem secret novo é rejeitado" e o par
  "URL do servidor MCP igual com espaço nas pontas mantém o segredo".
- **[Secret mantido indo a um endpoint de token novo (V8)]** → D6. Contraparte:
  cenários "Trocar a URL de token sem secret novo é rejeitado" e "Trocar o
  client id sem secret novo é rejeitado", que afirmam também o registro
  persistido intacto, e o par "Trocar o scope sem secret mantém o segredo".
- **[Ordem de deploy e rollback (V10, V11)]** → D15. Contraparte: o cenário de
  acordo "Todo tipo gravado pelo apps/api é conhecido pelo apps/workers", que
  passa a cobrir `OAuthClientCredentials`. O rollback para a v1.0.0 é
  procedimento, coberto pela tolerância já testada da #160. Não ganha teste
  novo, porque o código que o protege não muda.
- **[Janela de UI até a #310 (D13)]** → não testável nesta change: o código
  afetado é o da #310. Requisito de entrada escrito na issue.
- **[Repetição de `tools/call` depois de um 401 (D11)]** → só uma vez, só com
  token de cache. Contraparte: cenários "401 com token de cache repete uma vez"
  e "401 com token recém-obtido não repete", que contam as requisições recebidas
  pelo fake.

- **[Resposta do endpoint de token sem tamanho máximo]** (conferido no fechamento,
  30/11/2026): os dois clientes de token leem o corpo inteiro, e nenhum limite vale além
  do prazo de 5 s (`MaxResponseContentBufferSize` não é definido no client
  `McpOAuthToken`). Não é corrigido nesta change, porque um limite novo cria motivo e
  mensagem, que são contrato. Pela régua da convenção 23 é robustez, não achado
  explorável: quem escolhe o endpoint é quem configura o servidor no painel, e não há
  segredo, acesso nem destino a ganhar. Contraparte: a issue pública #330.

## Demonstração de que cada guarda reprova (convenção 15)

Cada guarda novo roda contra o defeito reintroduzido de propósito antes de a
correção valer. O resultado vai para o `tasks.md`, inline na tarefa (grupo 13).

| guarda | defeito reintroduzido | componente onde precisa reprovar |
|---|---|---|
| pedido único | tirar o `SemaphoreSlim` do cache | `McpOAuthTokenCache`: o fake conta 10 pedidos |
| pedido único, par "dois servidores" | trocar o semáforo por servidor por um global | `McpOAuthTokenCache`: o segundo servidor espera o primeiro (o fake segura a resposta e o segundo pedido não chega) |
| redirect | `AllowAutoRedirect` default no registro | teste de composição: `AllowAutoRedirect` vira `true` |
| prazo | tirar o `CancelAfter` | `McpOAuthTokenClient`: o pedido não termina em 5 s simulados |
| Basic codificado | Base64 do id e secret crus | fake de token: o id decodificado é `cliente`, não `cliente:1 é` |
| `error_description` fora da saída (D8) | pôr a `error_description` na mensagem e no log | `McpOAuthTokenClient`: a mensagem contém a sentinela da `error_description`; `McpToolSetResolver`: a linha de log capturada contém a sentinela |
| `error` só da lista registrada (D8) | exibir todo `error` recebido | `McpOAuthTokenClient`: o `error` `sentinela_fora_da_lista` aparece na mensagem |
| URL de token bloqueada com motivo próprio (D12) | deixar a `DestinationBlockedException` escapar do cliente de token | `McpConnectionTester`, pelo handler de produção: o resultado sai `DestinationBlocked`; `McpToolSetResolver`: o log traz `DestinationBlocked` |
| causa de rede com o texto do S2 (D12) | voltar ao nome do `HttpRequestError` | `McpOAuthTokenClient`: a causa de um nome inexistente sai `NameResolutionError` |
| token ecoado no log (workers) | voltar ao `LogWarning(exception, …)` para o tipo novo | `McpToolSetResolver`: a linha capturada contém o token |
| token ecoado na resposta (api) | tirar a substituição no tester | `McpConnectionTester`: o texto bruto da resposta contém o token |
| impressão | chave só por `Id` | `McpOAuthTokenCache`: o token antigo é servido depois da edição |
| sem `expires_in` | pôr no cache com validade qualquer | `McpOAuthTokenCache`: a segunda sessão não pede token |
| 401 repete com cache | tirar a repetição | `McpOAuthBearerHandler`: a resolução exclui o servidor |
| 401 não repete com token novo | repetir sempre | fake MCP: conta duas requisições |
| um token por servidor | um embrulho compartilhado entre transportes | fake MCP: o servidor B recebe o token de A |
| edição exige secret (D6) | `UpdateDetails` sem a regra da URL de token | endpoint: o PUT responde 200 e o re-teste manda o secret ao endpoint novo |
| nome de fio (D1) | tirar o `[JsonPropertyName]` | texto bruto: `"oAuthTokenUrl"` |
| acordo por nome | apagar `OAuthClientCredentials` do enum de `apps/workers` | teste de compatibilidade: reprova pelo nome lido, não por exceção |
| `resource` desligável | ignorar `OAuthSendResource` no pedido | fake de token: recebe `resource` com o envio desligado |
| 403 descarta | não descartar no 403 | `McpOAuthBearerHandler`: a requisição seguinte ao 403 sai com o mesmo token, sem pedido novo |
| token recém-obtido e recusado sai do cache | não descartar no 401 sem repetição | `McpOAuthBearerHandler`: a resolução seguinte reenvia o token recusado |
| revalidação como `Unknown` | voltar a `TokenRequestRejected` | `McpConnectionTester`: a linha com URL de token `http` sai como `TokenRequestRejected` |
| D-1 (`Url` do MCP), Operador | `UpdateDetails` sem a regra da `Url` no tipo OAuth | endpoint, com um Operador real: o PUT com outra `Url` (inclusive só outro caminho) e secret em branco responde 200 |
| D-1, papel gravado no tipo OAuth | o ramo OAuth do `UpdateDetails` ignorando `keepCredentialWhenUrlChanges` | endpoint, com um Admin real: o PUT com outra URL de token e secret em branco responde 400 |
| D-1, Admin rebaixado | política pelo claim do token | endpoint: o Admin rebaixado com token `admin` troca a URL de token com 200 |
| D-1, log OAuth sem caminho | logar a `oauthTokenUrl` inteira | a sentinela do caminho e da query aparece na linha `McpServerOAuthTargetChangedSecretKept` |
| D-1, uma linha só por troca mantida (13.28) | escrever os dois eventos no tipo OAuth (o da #324 e o novo) | endpoint: a troca só da `Url` de um servidor OAuth por um Admin produz duas linhas, e uma delas é `McpServerUrlChangedCredentialKept` |
| D16, sem redirect (refeito contra o S2, 30/11/2026) | `AllowAutoRedirect = true` no handler dos clientes MCP do tipo novo | o outro host recebe uma requisição (nos dois apps) |
| guarda da URL de token (herdada do S2) | o client `McpOAuthToken` sem o `ConnectCallback` da guarda | o endpoint de token num destino recusado recebe o pedido |
| `invalid_client` separado | classificar todo 4xx como `TokenRequestRejected` | `McpOAuthTokenClient`: o 401 `invalid_client` sai como `TokenRequestRejected` |
| repetição recusada sai do cache (13.29) | não descartar o token da repetição no 401 ou 403 | `McpOAuthBearerHandler`: a requisição seguinte reenvia o token recusado, sem pedido novo |
| gravado como comparado (13.30) | aceitar espaço nas pontas do client id; gravar a URL de token sem aparar | endpoint: o PUT do Admin com o client id e um espaço responde 200 e grava o espaço; a coluna da URL de token guarda o espaço |

## Migration Plan

0. **Portões (D13):** protótipo aprovado, versão `1796015944-5763`
   (https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK), copiado em `design/`, que
   está cumprido; a correção do achado S1 (#316) mesclada, cumprida em `1a343c4`;
   a do S2 (#320) mesclada, cumprida em `17f4d84`; e a regra da `Url` por papel
   (#324) mesclada, cumprida em `960cbe0`. Antes dos quatro, nenhuma tarefa de código.
1. **Migração de `apps/api`** `<ts>_AddMcpServerOAuthClientCredentials`: `ALTER
   TABLE mcp_servers ADD "OAuthTokenUrl" text NULL, ADD "OAuthClientId" text
   NULL, ADD "OAuthScope" text NULL, ADD "OAuthClientAuthMethod" text NULL, ADD
   "OAuthAudience" text NULL, ADD "OAuthSendResource" boolean NULL`. Aditiva, sem
   default, sem backfill. O `migrator` aplica antes de o `apps/api` subir.
2. **Migração espelho de `apps/workers`**: mesmo conteúdo, só para o ferramental
   do EF, nunca aplicada em runtime.
3. **Deploy:** `apps/api` e `apps/workers` no mesmo `docker compose up`. O valor
   novo só existe depois que um operador grava um servidor do tipo, o que até a
   #310 só acontece pela API.
4. **Rollback:** D15.

## Open Questions


1. ~~Qual servidor de autorização o serviço avaliado usa?~~ **Respondida em
   24/11/2026:** cada serviço MCP pode usar um diferente. O D3 foi revisado para
   isso (V13).
2. **`private_key_jwt` (JWT assertion) entra?** A extensão MCP a marca como
   "RECOMMENDED" e diz que "Client secrets are long-lived credentials" (V3). Esta
   change entrega só secret, que é o pedido da #161. Se o dono quiser a
   assertion, ela vira issue própria: exige chave privada cifrada, rotação e
   escolha de algoritmo, que é outra change.
3. ~~O padrão "Header Authorization: Basic" fica?~~ **Fechada em 24/11/2026:**
   fica, com o motivo do dono registrado no D3.
4. ~~Nova versão do protótipo.~~ **Fechada:** aprovada a `1795581104-4050` (D13),
   substituída pela `1796010478-7690` em 30/11/2026 (item 8).
5. ~~D-1 (D6): a mudança da `Url` do servidor MCP no tipo novo exige o secret de
   novo?~~ **Fechada em 24/11/2026, regra revista em 25/11/2026:** sim, em qualquer
   mudança da `Url`, pela comparação de texto do S1; protótipo `1795581104-4050`.
   **Reaberta em 30/11/2026** pela regra por papel da #324: ver o item 9.
6. ~~D16 (redirect do servidor MCP no tipo novo)~~ **Aprovado em 25/11/2026.**
7. ~~D16-a: o que fazer com o 401 que vem de um redirect na mesma origem.~~
   **Fechada em 25/11/2026:** a política de redirect é da correção do S2 (#320), para
   os quatro tipos, e esta change a herda (D16, D13).
8. ~~Textos da revisão contra o S2 (30/11/2026).~~ **Fechada pelo dono em
   30/11/2026:** a Proposta 1 (mensagens do endpoint de token sem a
   `error_description`, com o `error` só da lista registrada) no D8; a Proposta 2,
   opção (iii), o sexto motivo `TokenEndpointBlocked`, no D12; e a Proposta 3 (causa
   de rede com os textos do S2) no D12. O protótipo `1796010478-7690` traz os textos.

9. ~~D-1 por papel.~~ **Fechada pelo dono em 30/11/2026:** aprovada a regra por papel
   (Admin pelo papel gravado mantém o secret ao mudar a `Url` do servidor, a URL de
   token ou o client id; os demais, 400 com o registro intacto), a mesma regra para os
   três campos, o evento de log próprio `McpServerOAuthTargetChangedSecretKept`, a
   mensagem do 400 e os textos da tela (D6). Protótipo `1796015944-5763`. A #324 está
   mesclada em `960cbe0`.

10. ~~Desvio da regra de parada na linha de base do apply.~~ **Fechada pelo dono em
    30/11/2026:** aceito. As 17 falhas do `apps/workers` na linha de base eram de
    infraestrutura de teste (conexão do Postgres do Testcontainers encerrada, 57P01), a
    classe sozinha passou e a suíte final deu 482 de 482. Não é a #232; o defeito ficou
    registrado na #329.

## Divergências do protótipo (convenção 17)

**Versão aprovada: `1796015944-5763`** (30/11/2026), conferida abaixo, em
"Conferência da versão `1796015944-5763`". O que vem antes é o registro das
conferências anteriores.

Conferência frase a frase do design contra a versão `1795581104-4050`
(`design/`, V15). A conferência da `1795569546-6977` levantou P1 a P9, tratados
na `1795571781-0783`; a conferência desta levantou a P10, tratada na
`1795574848-e59e`, e a revisão da regra da D-1 (da origem para a URL inteira) deu a
`1795581104-4050`. Da `1795571781-0783` para a aprovada, só `Main.dc.html` e
`Erros.dc.html` mudaram; `Testes.dc.html`, `Detalhe.dc.html` e `canvas.json` têm o
mesmo sha256 nas três.

**P1 a P9, na versão nova:**

| # | ponto | estado na versão nova |
|---|---|---|
| P1 | nome e orientação do motivo de indisponibilidade | `TokenEndpointUnavailable`, "não respondeu ou respondeu com erro do servidor": cobre prazo, conexão, 5xx e o 429, em que o servidor de autorização respondeu recusando por limite. **Resolvido** |
| P2 | quadro de `TokenResponseInvalid` | presente. **Resolvido** |
| P3 | orientação de `TokenRequestRejected` | "Pedido de token recusado pelo servidor de autorização. Confira o escopo, a audiência e o envio do parâmetro resource.", sem afirmar que o cliente foi aceito, e um segundo quadro para o erro que aponta o `resource`. **Resolvido**, com a correção do design de levar a revalidação local para `Unknown` (D7), porque a orientação afirma uma recusa do servidor de autorização |
| P4 | detalhe de `HostUnreachable` | "Não foi possível conectar ao servidor MCP: Connection refused (mcp.exemplo.com:443)" é o formato real (`McpConnectionTester.cs:39` mais a mensagem do `HttpRequestException`, medida na V6). Ilustração que bate |
| P5 | nota do `resource` | "O parâmetro resource é a Url do servidor MCP, sem a query." ou "O parâmetro resource não é enviado.", conforme a caixa. **Resolvido.** A frase não cita a retirada do fragmento nem a caixa do host (D3); é omissão de detalhe, e não afirmação falsa |
| P6 | renovação | "é renovado antes de vencer quando o servidor de autorização informa a validade, e trocado quando o servidor MCP o recusa." **Resolvido**, com a correção do design de descartar o token também no 403 (D11), sem o que "trocado quando o servidor MCP o recusa" seria falso para o 403 |
| P7 | campos novos | "Audiência" (opcional, monoespaçado, depois do Escopo), a caixa "Enviar o parâmetro resource no pedido de token" (ligada, depois da forma de autenticação) e, no detalhe, "Audiência" e "Parâmetro resource" ("Enviado"/"Não enviado"). **Resolvido** |
| P8 | orientação de `AccessTokenRejected` | cita escopo, audiência e acesso do cliente. **Resolvido** |
| P9 | nota do teste salvo | cita escopo, audiência, envio do `resource` e forma de autenticação. **Resolvido** |

**Frases da tela conferidas contra o design (convenção 13):**

| frase do protótipo | fonte |
|---|---|
| cartão: "Obtém o token com client id e secret e o envia em Authorization: Bearer." | D5, D8 |
| URL de token: "como está na documentação do serviço. Só https." | D2, D7 |
| Client ID: "Não é segredo: aparece no detalhe do servidor." | D4; RFC 6749 §2.2 |
| Escopo: "Em branco, o pedido de token vai sem escopo." | D8 |
| Audiência: "Vai no parâmetro audience do pedido de token. Preencha se o servidor de autorização exigir." | D3, D8 |
| forma de autenticação: "Padrão. O client id e o secret vão no header do pedido de token." / "vão como campos do formulário" | D3, D8 |
| resource: "Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o parâmetro." | D3; V3 |
| caixa, passo 1: `POST <url de token>`, `Authorization: Basic ••••••••`, corpo com `grant_type`, `client_id`/`client_secret` no modo corpo, `scope`, `audience` e `resource` condicionais | D8 |
| caixa, passo 2: "Authorization: Bearer <token obtido>" em cada requisição | D5 |
| "O parâmetro resource é a Url do servidor MCP, sem a query." / "não é enviado" | D3 (ver P5) |
| "O token não é digitado nem gravado no banco." | D9 |
| "renovado antes de vencer quando o servidor de autorização informa a validade, e trocado quando o servidor MCP o recusa" | D8, D9, D11 (401 e 403 descartam) |
| "Cada teste de conexão pede um token novo." | D9 |
| aviso de edição: "o secret salvo não é enviado a outro endpoint nem usado com outro cliente" | D6 |
| "Enviado cifrado (AES-GCM) e nunca retorna na API." | D4; frase dos tipos existentes (o secret é guardado cifrado e trafega por TLS; imprecisão anterior a esta change) |
| nota do teste salvo: "o teste usa a configuração salva deste servidor, inclusive o escopo, a audiência, o envio do resource e a forma de autenticação" | D9; `POST /mcp-servers/{id}/test` |
| mensagens de erro de URL de token, client id, secret e escopo | D7 (são as mensagens da API) |
| orientação `TokenEndpointUnavailable` | D12 |
| orientação `OAuthClientRejected`: "não aceitou o client id e o secret. Confira os dois e a forma de autenticação do cliente." | D12; RFC 6749 §5.2 (`invalid_client`, "unsupported authentication method") |
| orientação `TokenRequestRejected` | D12, e D7 (revalidação local fora deste motivo) |
| orientação `TokenResponseInvalid`: "respondeu, mas sem um token que a plataforma possa usar. Confira se a URL de token é mesmo o endpoint de token do serviço." | D8, D12 (inclui o 3xx: o servidor respondeu, e o redirect não é seguido) |
| orientação `AccessTokenRejected`: "o token foi obtido, e o servidor MCP não o aceitou" | D12 |
| "Nenhuma requisição foi feita ao servidor MCP." nas falhas do token | D12 |
| detalhe: "Audiência: Nenhuma (o pedido de token vai sem audience)", "Parâmetro resource: Enviado / Não enviado" | D3, D8 |

**Mensagem real da API por quadro de `Testes`, na `1795581104-4050`:** as linhas de
detalhe eram exemplos, e divergiam da `message` em todos os motivos do token. A
tabela que valia foi substituída pela conferência da `1796010478-7690`, em que as
linhas de detalhe são texto de produto.

**P10, na versão aprovada:** resolvida. O secret volta a ser obrigatório quando
muda a `Url` do servidor MCP (qualquer mudança), a URL de token ou o client id,
com o aviso composto e o "Testar conexão" desabilitado (D6, D-1).

**Frases da versão `1795581104-4050`, conferidas:**

| frase | fonte |
|---|---|
| "Mudou a Url do servidor MCP / a URL de token / o client id." | D6: as três condições, todas por comparação de texto, só sem os espaços das pontas (`UrlChanged` do S1 para a `Url` do servidor) |
| "o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente" | D6 e D-1 |
| quadro `Erros`: "Mudou a URL de token e o client id. Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente." | D6 |

**Divergência que sobrou na `1795581104-4050`:** nenhuma que exigisse versão. As
linhas de detalhe do quadro `Testes` eram exemplos.

### Conferência da versão `1796010478-7690` (30/11/2026)

Substitui a `1795581104-4050`. Mudaram `Main.dc.html`, `Testes.dc.html` (720 × 2120)
e `canvas.json` (só a altura do quadro de testes); `Erros.dc.html` e
`Detalhe.dc.html` têm o mesmo sha256. Os cinco sha256 conferem com os informados pelo
dono (`design/PROTOTIPO.md`). **As linhas de detalhe passaram a ser texto de produto**
e são conferidas aqui contra a `message` real (D12, e D8 do S2 para os motivos que
já existiam).

| quadro | orientação (texto da tela, #310) | linha de detalhe do protótipo | `message` real | confere |
|---|---|---|---|---|
| Sucesso | "O token foi obtido e a conexão com o servidor MCP foi estabelecida." | — | `null` (`success: true`) | sim; a frase é da tela, e é verdade: o sucesso exige o token e o handshake (D5) |
| `TokenEndpointBlocked` | "URL de token bloqueada — a URL de token aponta para um endereço que esta instalação não acessa. Use o endereço do servidor de autorização que a plataforma pode alcançar." | "O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita." | a mesma (D12) | sim; orientação e `message` são as do dono |
| `TokenEndpointUnavailable`, status | "Endpoint de token indisponível: a URL de token não respondeu ou respondeu com erro do servidor. Verifique o endereço e se o servidor de autorização está no ar." | "Não foi possível obter o token em auth.exemplo.com: HTTP 429. Nenhuma requisição foi feita ao servidor MCP." | a mesma (D12, causa "HTTP `<status>`") | sim |
| `TokenEndpointUnavailable`, rede | a mesma | "Não foi possível obter o token em auth.exemplo.com: o nome do servidor não foi encontrado (DNS). Nenhuma requisição foi feita ao servidor MCP." | a mesma (D12, causa de `NameResolutionError`) | sim |
| `OAuthClientRejected` | "Cliente recusado: o servidor de autorização não aceitou o client id e o secret. Confira os dois e a forma de autenticação do cliente." | "O servidor de autorização auth.exemplo.com recusou o cliente (401, invalid_client). Nenhuma requisição foi feita ao servidor MCP." | a mesma, sem `error_description` (D8) | sim |
| `TokenRequestRejected` | "Pedido de token recusado pelo servidor de autorização. Confira o escopo, a audiência e o envio do parâmetro resource." | "O servidor de autorização auth.exemplo.com recusou o pedido de token (400, invalid_scope). Nenhuma requisição foi feita ao servidor MCP." | a mesma (`invalid_scope` está na lista registrada) | sim |
| `TokenRequestRejected`, `resource` | a mesma | "… recusou o pedido de token (400, invalid_target). Se o servidor de autorização não aceita o parâmetro resource, desligue o envio dele. Nenhuma requisição foi feita ao servidor MCP." | a mesma (D3, D12) | sim |
| `TokenResponseInvalid` | "Resposta de token inválida: o servidor de autorização respondeu, mas sem um token que a plataforma possa usar. Confira se a URL de token é mesmo o endpoint de token do serviço." | "A resposta do endpoint de token auth.exemplo.com não pode ser usada: resposta sem access_token. Nenhuma requisição foi feita ao servidor MCP." | a mesma | sim |
| `AccessTokenRejected` | "Token recusado pelo servidor MCP: o token foi obtido, e o servidor MCP não o aceitou. Confira o escopo, a audiência e se o cliente tem acesso a este servidor." | "O servidor MCP recusou o token obtido (HTTP 401)." | a mesma | sim |
| `HostUnreachable` | "Host inalcançável — a URL não respondeu. Verifique o endereço e se o servidor está no ar." | "A conexão com o servidor não foi estabelecida." | a mesma (`McpFailureClassification.ConnectionMessage`) | sim; orientação igual à de `ConnectionTestResultAlert.tsx` |
| `RedirectRefused` | "Redirecionamento recusado — o servidor respondeu com um redirecionamento, que não é seguido. Cadastre a URL final do servidor MCP." | "O servidor MCP respondeu com HTTP 307, um redirecionamento, que não é seguido. Cadastre a URL final do servidor." | a mesma (`RedirectMessage(307)`) | sim; orientação igual à do S2 |

**`Main.dc.html`:** o ajuste `resultadoDoTeste` ganhou "URL de token bloqueada", com a
orientação e a `message` do quadro acima. As linhas simuladas seguem o formato da
tabela, com o host tirado da URL de token digitada por `new URL(endpoint).host`, que
para `https` tem a mesma forma do `Uri.Authority` (sem porta padrão, com porta não
padrão). O host de reserva `auth.exemplo.com`, usado quando a URL digitada não é
válida, é simulação (regra 5 do `PROTOTIPO.md`). Nada mais mudou no quadro.

**Frases que só existem na tela e dependem do comportamento:** "Nenhuma requisição
foi feita." (`TokenEndpointBlocked`) é verdade por construção: a guarda recusa no
`ConnectCallback`, antes de qualquer socket (D8 e D2 do S2). "Nenhuma requisição foi
feita ao servidor MCP." nos outros quatro do token, idem (D12).

**Divergência que sobra:** nenhuma. Não é preciso outra versão.

### Conferência da versão `1796015944-5763` (30/11/2026)

Substitui a `1796010478-7690`, pela D-1 por papel (D6). Mudaram `Main.dc.html`,
`Erros.dc.html` (856 × 1760) e `canvas.json` (só a altura do quadro de erros);
`Testes.dc.html` e `Detalhe.dc.html` têm o mesmo sha256. A leitura informou a versão
`1796015983-04ff`, com os cinco sha256 iguais aos que o dono aprovou na
`1796015944-5763` (`design/PROTOTIPO.md`).

| frase ou comportamento | onde | fonte | confere |
|---|---|---|---|
| ajuste `papel` (Admin, padrão, e Operador), com efeito em `Editar` de servidor OAuth salvo | `Main` | D6, D-1 | sim |
| Admin, secret em branco: "Mudou <lista>. Ao salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo." | `Main`, `Erros` | D-1 | sim |
| o aviso do Admin só com o secret em branco (`secretRebind && isAdmin && !credential.trim()`) | `Main` | D-1 | sim |
| Admin: secret opcional, "Deixe em branco para manter o client secret atual"; salvar em branco funciona | `Main`, `Erros` | D6, D-1 | sim |
| Admin, teste desabilitado: "Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret." | `Main` | D-1 (o teste salvo usa a configuração salva; o não salvo não usa o secret salvo) | sim |
| Operador: "Mudou <lista>. Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.", que continua depois de digitar | `Main`, `Erros` | D-1 | sim |
| Operador: secret obrigatório, erro "Informe o client secret de novo para salvar esta alteração." e "Para testar esta alteração, informe o client secret." | `Main`, `Erros` | D6, D7 | sim |
| `Erros`, "Admin — a API recusou a troca": aviso do Admin, campo sem asterisco, a mensagem do 400 no campo ("Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente.") | `Erros` | D-1, D7 | sim |
| troca de tipo: "Para testar o tipo novo, informe a credencial nova.", secret obrigatório, para os dois papéis | `Main` | D6 | sim (sem mudança) |
| os demais erros do `Erros` (URL de token sem https, client id vazio, escopo com aspas) | `Erros` | D7 | sim (sem mudança) |

**Divergência que sobra:** nenhuma.

## Achados fora do escopo

### Regra desta change para achado de segurança (decisão do dono, 24/11/2026)

**Achado de segurança explorável não vira issue pública: vira rascunho de
advisory privado (GitHub Security Advisory) para a aprovação do dono.** É o que o
`SECURITY.md` pede de quem reporta de fora ("Please do not open a public issue for
a security vulnerability"), e vale também para quem acha de dentro. A convenção 23
("issue na hora") continua valendo para os demais achados. O artefato da change
(este `design.md`) também é público depois do PR, e por isso cita o achado de
segurança só pelo rótulo, sem o mecanismo de exploração.

**Onde a regra fica escrita (decisão do dono, 24/11/2026):** a regra está
**aplicada nesta change** (este `design.md` e as issues novas), mas **não** é
escrita no `01-ARQUITETURA_E_CONVENCOES.md` por ela. Quem a escreve é a change de
correção do S1, que arquiva antes e é a primeira a precisar dela. O texto aprovado
vai como requisito da issue do S1. É este:

> **Exceção da 23: achado de segurança explorável não vira issue pública.** O
> repositório é público, e uma issue com o mecanismo é um roteiro de exploração
> enquanto a correção não chega, que é exatamente o que o `SECURITY.md` pede a quem
> reporta de fora que não faça. O achado vira **rascunho de advisory privado**
> (GitHub Security Advisory), com o mesmo conteúdo que a issue teria, aprovado pelo
> dono antes da criação. O registro que sobrevive ao archive é o advisory. O
> `design.md` e o `02` citam só o identificador e o componente, nunca o passo a
> passo. O título também é conteúdo: a issue pública nasce com título neutro,
> porque renomear deixa o título antigo na linha do tempo. A régua de
> "explorável": alguém com o acesso que o sistema concede (ou sem nenhum) obtém o
> que o sistema promete não dar (segredo, acesso, rota). Defeito de robustez sem
> esse ganho para quem ataca continua issue pública.
>
> **A correção nasce de uma issue pública neutra**, que diz que o achado existe e
> está registrado em canal privado, sem o mecanismo nem a reprodução. A change abre
> com essa issue e o PR a fecha. O diff da correção torna o problema inferível, por
> isso o advisory é publicado depois da correção implantada, com a versão corrigida.
> Medido na #161: três achados foram abertos como issue pública antes desta regra
> existir, e um deles trazia o passo a passo no corpo e o mecanismo no título.

### Achados

Na primeira redação, os três achados foram abertos como issues públicas, **antes**
da regra acima, e os títulos já descreviam o mecanismo. Em 24/11/2026 o dono
decidiu que essas issues saem (ele as apaga à mão) e que nascem issues novas e
neutras. A parte da antiga issue de risco sobre a resposta do teste de conexão é o
canal de leitura do S2 e foi para o advisory dele.

- **S1:** achado de segurança nos tipos `BearerToken` e `CustomHeader`, na edição
  da URL (V8). Advisory privado **GHSA-42ww-gjh2-q7x8** (rascunho). Referência
  pública neutra: **#316**, origem da change de correção e portão do D13.
- **S2:** achado de segurança na URL do servidor MCP, sobre o destino das
  requisições e a leitura da resposta pelo teste de conexão (V5, V6, V9). Advisory
  privado **GHSA-3j3v-pm5v-5jqv** (rascunho). Referência pública neutra: **#320**,
  origem da change de correção e portão do D13.
- **Validação da URL do MCP:** `"abc"` responde 500 no teste não salvo (V9). Issue
  pública **#317**.
- **S3:** o corpo da resposta de erro do servidor MCP entra no log de
  `apps/workers` nos tipos existentes (V5, V6). Issue pública **#318**, com texto
  neutro.
- **#310**: a tela do tipo novo (D13), com o protótipo aprovado e a janela como
  requisitos de entrada. Não é achado: é a camada de UI sequenciada.

### Como nasce a change de correção do S1 (registro histórico de 24/11/2026)

**Estado em 30/11/2026:** a correção do S1 foi aberta e mesclada (#316, change
`mcp-edicao-servidor-url`, merge `1a343c4`); a do S2 em `17f4d84` (#320); a regra por
papel em `960cbe0` (#324). O texto abaixo é o plano de 24/11/2026, mantido como
registro.

A convenção 23 pede issue antes da change, e a 24 pede `Closes` no PR. Com o
achado em advisory privado:

- **A issue de origem é a #316**, criada com título e texto neutros (sem mecanismo
  nem reprodução). A change abre com `**Issue:** #316`, e o PR leva `Closes #316`.
- **O detalhe técnico mora no advisory** GHSA-42ww-gjh2-q7x8, que o `proposal.md`
  e o `design.md` da change citam só pelo identificador, com o componente afetado.
- **Os artefatos da change descrevem a regra nova em termos de comportamento, não
  de ataque.** Por exemplo: "a credencial salva não é reaproveitada quando a
  URL muda". O cenário de spec é o da regra, não o da exploração.
- **O PR torna o problema inferível** pelo diff, como qualquer correção de
  segurança. Por isso a ordem é: correção mesclada e implantada, e depois o
  advisory publicado (com a versão corrigida e o crédito), pelo fluxo de
  disclosure do `SECURITY.md`. A publicação é decisão do dono.
- O texto da #316 já diz isso de forma neutra: o problema existe, está registrado
  em canal privado, e a correção sai por ela.
- **Requisito dela:** escrever no `01-ARQUITETURA_E_CONVENCOES.md` a exceção da
  convenção 23 aprovada acima.

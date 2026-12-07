## Context

A #340 decidiu cadastrar APIs REST como **Ferramentas** e entregá-las aos agentes como funções.
Esta change é a fatia 1: o cadastro da `HttpTool` no `apps/api`. A #341 (`41c0d09`, PR #351)
deixou as regras de autenticação de saída fora do domínio MCP e três pontos prontos para esta
change, listados no comentário dela na #342:

- `OutboundAuthConfiguration.TargetId`, o id do alvo no evento do tester;
- `OutboundAuthValidation.Validate(..., defaultSendResource, ...)`: o MCP passa `true`, a
  Ferramenta passará `false`;
- no `apps/workers`, `OAuthTargetKey(Catalog, Id)` e a impressão calculada pelo dono do cadastro
  (usados só pela #345).

E deixou três decisões para cá: o cliente de token do `apps/api` (D7 da #341), o prefixo `Mcp-`
reservado no `OutboundAuthHeaderRules`, e o nome `"McpOAuthToken"` do `HttpClient` do token.

Estado lido em `41c0d09`:

| o quê | onde | observação |
|---|---|---|
| regras de credencial (tipo, header, valor, OAuth, limpeza, política do Admin, montagem de header) | `apps/api/src/Buteco.Api/OutboundAuth/` | sem dependência do MCP |
| cliente de token e o resultado dele | `McpServers/OAuth/McpOAuthTokenClient.cs`, `McpOAuthTokenResult.cs` | o resultado usa `McpConnectionTestFailureReason`; quatro das cinco mensagens de falha terminam com "Nenhuma requisição foi feita ao servidor MCP." |
| `resource` e redação do token | `McpServers/OAuth/McpOAuthResource.cs`, `McpOAuthRedaction.cs` | cópias deliberadas no `apps/workers` (`OutboundAuth/OAuthResource.cs`, `OAuthRedaction.cs`) |
| `HttpClient` do token | `Program.cs`: `"McpOAuthToken"`, `GuardedConnect`, `ConnectTimeout` 5 s, `Timeout` infinito | o nome é a categoria de log do `IHttpClientFactory` |
| cifra da credencial MCP | `McpServers/Security/AesGcmMcpCredentialCipher.cs` sobre `Infrastructure/AesGcmEnvelope.cs`, chave `Mcp:CredentialEncryptionKey` | **sem checagem de boot**: a chave só é lida quando o cifrador é resolvido pela primeira vez; o `IdentityIssuerStartupValidation` só a compara com a do TOTP quando ela existe |
| papel gravado | `CurrentUser.FindAdminAsync` | usado pela curadoria de modelos, por `/identity` e pela política da #324 |
| matriz de papéis | `Auth/RoleRoutes.cs`, conferida no boot por `RouteDeclarationValidation` e por `RoleMatrixTests` | a checagem de boot (convenção 8) já existe; as linhas novas entram nela sem código novo |
| formato da URL | `libs/OutboundDestinations/McpUrlRules` | mensagem neutra ("Informe uma URL absoluta http ou https, sem usuário e senha.") |

### Verificações (convenção 6)

- **V1.** `McpUrlRules.InvalidUrlMessage` não cita MCP: serve à URL base sem mudança.
- **V2.** O `McpConnectionTester` só usa do cliente de token o `RequestAsync` e o resultado; os
  testes que citam o cliente são `McpOAuthTokenClientTests`, `HttpClientHeaderRedactionTests`,
  `McpServerOAuthDestinationTests`, `McpSavedCredentialRawSocketTests`,
  `McpConnectionTesterDnsTests` e os fixtures `McpConnectionTestFixture` e
  `McpDestinationFixture`. O `tests/CrossAppTaskStoreCompatibility.Tests` não cita o cliente
  nem o `McpOAuthResource`.
- **V3.** EventIds em uso no `apps/api`: 1198–1203 e 3240–3242. Os eventos novos usam 3300 e
  3301.
- **V4.** O `scripts/selecionar-testes.py` conhece o `McpFailureReasonWireAgreementTests` como
  "leitor" do `apps/frontend` (`LEITOR_MOTIVOS_TESTE`). Esta change não cria teste que leia arquivo
  do frontend (D5), então o script não muda; a #347 o atualiza quando o acordo nascer.
- **V5.** `tests/InboxOrchestratorRoundTrip.Tests` configura `Mcp:CredentialEncryptionKey` no
  `RoundTripFixture`; com a checagem de boot nova, ele e o `tests/ApiConnectorsRoundTrip.Tests`
  precisam da chave nova para o `apps/api` subir. A tarefa 1.3 confere todo host que constrói o
  `apps/api`.

## Goals / Non-Goals

**Goals:**

- Uma Ferramenta é cadastrada (pelo Admin), editada, desativada e reativada pela API com as
  quatro autenticações; a credencial nunca volta em resposta, log ou mensagem de erro.
- O Operador não cadastra Ferramenta nem altera a URL base ou a URL de token: `403`, nada gravado.
- O teste de token OAuth responde sem expor o conteúdo da resposta do servidor de autorização.
- O MCP sem nenhuma mudança observável depois de o cliente de token sair do domínio dele.

**Non-Goals:**

- Operações, parâmetros, body e prévia (#343); vínculo com agente (#344); execução no
  `apps/workers`, espelho da entidade e cifra do worker (#345); teste de chamada (#346); telas
  (#347, #348, #349).
- O teste de **conexão** da URL base para os tipos sem OAuth: não existe. O teste da chamada é
  por operação (#346).
- A garantia de que a descrição da Ferramenta nunca chega ao modelo: nesta change nada sai do
  `apps/api` além do pedido de token. Quem monta o que o modelo vê é a #343 (prévia) e a #345
  (execução); o requisito é passado a elas (tarefa 9.2).
- Renomear `Mcp:Destinations`, `McpUrlRules`, `IMcpCredentialCipher` ou o `HttpClient`
  `"McpOAuthToken"` do `apps/workers`.

## Decisions

### D1. A entidade e os campos

`HttpTool` em `apps/api/src/Buteco.Api/HttpTools/Entities/`, tabela `http_tools`, com o mesmo
molde do `McpServer`:

| campo | fio | regra |
|---|---|---|
| `Name` | `name` | obrigatório; não é único (como todo catálogo do `apps/api`) |
| `Description` | `description` | opcional, vazio quando ausente; só para o operador |
| `BaseUrl` | `baseUrl` | obrigatório; aparado e validado por `McpUrlRules`, gravado aparado |
| `AuthType` | `authType` | `OutboundAuthType`, por nome de membro |
| `AuthHeaderName` | `authHeaderName` | só no `CustomHeader` |
| `EncryptedCredential` | nunca | cifrada pela cifra própria (D8) |
| `OAuthTokenUrl`, `OAuthClientId`, `OAuthScope`, `OAuthClientAuthMethod`, `OAuthAudience`, `OAuthSendResource` | `oauth*` | só no `OAuthClientCredentials`, pelas regras de `OutboundAuth/` |
| `DefaultTimeoutSeconds` | `defaultTimeoutSeconds` | inteiro de 1 a 30; padrão 15 |
| `ResponseMaxCharacters` | `responseMaxCharacters` | inteiro de 1.000 a 20.000; padrão 8.000 |
| `IsActive`, `CreatedAt`, `UpdatedAt` | idem | como no MCP |

- **Os dois limites**: padrões do protótipo aprovado (15 s, 8.000). As faixas foram decididas pelo
  dono em 06/12/2026 (Open Question 1 da proposta, que propunha 1–60 s e 500–50.000):
  - **timeout de 1 a 30 s**: pelo R8 da #340, a chamada segura o `ConversationContextLock` da
    conversa enquanto espera, e com 60 s a conversa do contato ficaria travada por um minuto;
  - **resposta de 1.000 a 20.000 caracteres**: 50.000 caracteres põem cerca de 12 mil tokens no
    contexto a cada chamada; 500 cortam até um objeto JSON simples.

  Fora da faixa, ou valor que não é inteiro: `400` no campo. Ausente no `POST`: o padrão. Ausente no
  `PUT`: mantém o gravado. Quem usa os dois é a #345; aqui são só gravados e devolvidos.
- **`OAuthSendResource`**: gravado sempre no tipo OAuth, como no MCP; ausente vale `false`
  (`defaultSendResource: false`).
- **Lista**: `GET /http-tools` ordena por `CreatedAt` e desempata por `Id`, como a lista de
  servidores MCP (`api-response-ordering`).
- **Alternativa recusada**: um registro de autenticação embutido (owned type) compartilhado com
  o `McpServer`. Mudaria a tabela do MCP, que a #341 deixou intacta, para economizar seis
  colunas.

### D2. Rotas e papéis

| rota | papéis | observação |
|---|---|---|
| `GET /http-tools/`, `GET /http-tools/{id:guid}` | A O L | |
| `POST /http-tools/` | A | e o papel gravado (D3) |
| `PUT /http-tools/{id:guid}` | A O | o Operador recebe `403` quando muda um destino (D3) |
| `POST /http-tools/{id:guid}/activate`, `/deactivate` | A O | |
| `POST /http-tools/token-test` | A | configuração não salva; e o papel gravado (D3) |
| `POST /http-tools/{id:guid}/token-test` | A O | usa só o que está gravado |

As linhas entram na `RoleRoutes`. A checagem de boot (`RouteDeclarationValidation`) e o guarda da
matriz (`RoleMatrixTests`) já existem e passam a cobri-las sem código novo; o guarda da matriz
ganha as linhas na matriz escrita à parte.

**`token-test`, e não `test`**: o teste da chamada (#346) também será sob `/http-tools/{id}`; o
nome diz que este obtém só o token.

### D3. V2: destino é decisão do Admin

**Regra.** Só o Admin pelo papel gravado (`CurrentUser.FindAdminAsync`: usuário do `sub`, ativo,
papel gravado Admin nesta requisição) SHALL:

1. cadastrar uma Ferramenta (`POST /http-tools/`), porque cadastrar é escolher a URL base;
2. alterar a URL base, ou a URL de token do OAuth, numa edição;
3. testar o token de uma configuração não salva (`POST /http-tools/token-test`), que é um pedido
   de saída para uma URL de token escolhida no corpo.

**Motivo**, registrado no código e na spec só pelo identificador: advisory
`GHSA-3j3v-pm5v-5jqv`, relido na #340 em 06/12/2026 (V2 confirmada).

**A regra é "o Operador não cria nem altera destino"** (dono, 06/12/2026, Open Question 2).
Comparando o informado com o gravado pela comparação da #324 (`OutboundCredentialBinding.Differs`:
aparagem por `McpUrlRules.TrimEdges`, comparação ordinal), é troca de destino:

- a URL base informada diferente da gravada;
- com o tipo informado `OAuthClientCredentials`, a `oauthTokenUrl` informada diferente da gravada,
  sendo a gravada nula quando o tipo gravado não é OAuth. Então **entrar** no OAuth e trocar a URL
  de token mantendo o OAuth são troca de destino.

**Sair do OAuth não é**: remove a URL de token, e o destino continua a URL base que o Admin aprovou.
O Operador pode, e a credencial segue a regra da troca de tipo (D4): o secret é limpo e a
atualização exige a credencial do tipo novo.

**Ordem na edição**: forma (`400`) → existência (`404`) → destino (`403`) → credencial (`400` da
regra de credencial) → gravação. O `403` vem antes da regra de credencial e antes de qualquer
escrita: nada é gravado. O corpo é `problem+json` com `title` "Só o Admin altera a URL base e a
URL de token de uma Ferramenta.", que o painel mostra (`panel-roles`, "O 403 na carga e na ação").

**Por que o papel gravado também no `POST` e no teste não salvo**, se a `RoleRoutes` já recusa o
Operador: o token vale até 15 min depois de um rebaixamento, e a regra da casa para rota de Admin
que importa é reler o papel (como `/applications` e a curadoria de modelos).

**Alternativas recusadas:**

- **Só a `RoleRoutes`, com uma rota separada para trocar a URL** (`PUT /http-tools/{id}/base-url`).
  A rota ficaria simples, mas a URL de token está no mesmo corpo da autenticação; separar exigiria
  duas rotas de destino e um `PUT` que recusa os campos que hoje aceita.
- **Teste não salvo aberto ao Operador.** O pedido sai para a URL de token do corpo: seria o
  Operador escolhendo destino, que é o que a V2 fecha. O Operador testa a Ferramenta salva.

### D4. A credencial presa ao destino: as regras da #341, sem cópia

- Validação: `OutboundAuthValidation.Validate(..., defaultSendResource: false, ...)`.
- Limpeza: `OutboundCredentialBinding.Decide` na `HttpTool.UpdateDetails`, como no `McpServer`.
  O "destino" da regra é a URL base, e no OAuth também a URL de token e o client id.
- Política do Admin (#324): `UrlChangeCredentialPolicyResolver.ResolveAsync`, sem mudança. Como
  só o Admin muda a URL base e a URL de token (D3), a política `Keep` só é alcançada por ele; o
  Operador que muda o **client id** cai na regra de quem não é Admin: credencial limpa e `400` em
  `credential`, nada gravado.
- Log da credencial mantida com o destino trocado: eventos próprios, com os mesmos campos dos do
  MCP e nunca caminho, query nem credencial: `HttpToolBaseUrlChangedCredentialKept` (3300) e
  `HttpToolOAuthTargetChangedSecretKept` (3301), no handler de atualização da Ferramenta.
- Mensagens que citam o cadastro: as da Ferramenta dizem "URL base" e "Ferramenta", nunca
  "servidor MCP". As mensagens das regras de `OutboundAuth/` já são neutras, exceto a do prefixo
  `Mcp-` (D7).

### D5. D7 da #341: o cliente de token sai do MCP, com motivos neutros

**O cliente vai para `OutboundAuth/`**, com o nome que o `apps/workers` já usa para as cópias:

| hoje (`McpServers/OAuth/`) | depois (`OutboundAuth/`) |
|---|---|
| `McpOAuthTokenClient` | `OAuthTokenClient` |
| `McpOAuthConfiguration` (campo `McpServerUrl`) | `OAuthClientCredentialsConfiguration` (campo `TargetUrl`) |
| `McpOAuthTokenResult` (motivo `McpConnectionTestFailureReason`) | `OAuthTokenResult` (motivo `OAuthTokenFailureReason`) |
| `McpOAuthResource`, `McpOAuthRedaction` | `OAuthResource`, `OAuthRedaction` |

**`OAuthTokenFailureReason`** tem os cinco motivos do token, com os **mesmos nomes** dos membros
do MCP: `TokenEndpointBlocked`, `TokenEndpointUnavailable`, `OAuthClientRejected`,
`TokenRequestRejected`, `TokenResponseInvalid`. Ele **não vai para o fio**: é o vocabulário
interno do cliente, e cada cadastro o traduz para o seu enum de resposta.

**Quem chama diz o nome do client e o fecho da mensagem.** `RequestAsync(configuration,
clientSecret, OAuthTokenCaller caller, ct)`, com
`OAuthTokenCaller(string HttpClientName, string AfterFailure)`:

- MCP: `("McpOAuthToken", " Nenhuma requisição foi feita ao servidor MCP.")`. As mensagens do MCP
  ficam **byte a byte** as de hoje, e o client continua o mesmo.
- Ferramenta: `("HttpToolOAuthToken", "")`. "Nenhuma requisição foi feita ao servidor MCP." seria
  falso aqui; o teste de token não faz outra requisição, e a mensagem termina no fato.

A mensagem de `TokenEndpointBlocked` ("O destino da URL de token não é permitido nesta
instalação. Nenhuma requisição foi feita.") não leva fecho, como hoje.

**O MCP traduz por nome**: `McpConnectionTester` mapeia `OAuthTokenFailureReason` para
`McpConnectionTestFailureReason` com um `switch` exaustivo. Nenhum motivo, mensagem ou status do
MCP muda; o `McpFailureReasonWireAgreementTests` continua igual.

**A Ferramenta tem enum de fio próprio**, `HttpToolTokenTestFailureReason`, com sete membros, cada
um com produtor nesta change (convenção 25):

- os cinco do token;
- `CredentialDecryptionFailed`: a credencial gravada não decifra (chave trocada);
- `Unknown`: a configuração OAuth gravada está incompleta
  (`OAuthClientCredentialsRules.SavedConfigurationProblem`), com a mensagem de hoje.

O resultado é `HttpToolTokenTestResult(success, failureReason, message)`, a mesma forma de
`McpConnectionTestResult`, sem token, sem `expires_in` e sem nada da resposta do servidor de
autorização além do que o cliente já põe na mensagem (host, status e código registrado).

**Por que um enum novo, e não o do MCP:** sete dos catorze motivos do MCP (`HostUnreachable`,
`CredentialRejected`, `AccessTokenRejected`, `DestinationBlocked`, `RedirectRefused`,
`UnexpectedResponse`, `SavedCredentialInvalid`) não têm produtor no teste de token; a tela da #347
teria de tratar motivos que nunca chegam, e o domínio da Ferramenta dependeria de
`Buteco.Api.McpServers`.

**Por que os mesmos nomes de membro:** o operador lê o mesmo motivo para a mesma falha nos dois
cadastros. Se a tela da #347 vai ter texto próprio ou compartilhado é decisão dela.

**Acordo de fio** (convenção 11 e 12): **sem teste contra o frontend nesta change.** Não existe
lista da Ferramenta no `apps/frontend` para ler. A proposta anterior lia a união e o `Record`
`failureExplanations` da tela do MCP (`types/mcpServer.ts` e `ConnectionTestResultAlert.tsx`); o
dono recusou em 06/12/2026, porque prenderia a Ferramenta à tela do MCP e o teste cobriria uma
cópia (convenção 25, #94). O acordo nasce na #347, junto com a tela, e fica registrado lá como
pendência (tarefa 9.2). Nesta change, dois testes do lado do `apps/api`:

- `HttpToolTokenTestFailureReasonWireTests`: o texto que a serialização da resposta escreve para
  cada membro (o JSON bruto, `JsonSerializerOptions.Web` como a Minimal API usa) é exatamente o
  conjunto dos sete nomes, escritos à parte no teste; e uma resposta real de
  `POST /http-tools/{id}/token-test` traz `failureReason` como string;
- `OAuthTokenFailureReasonMappingTests`: todo membro de `OAuthTokenFailureReason` tem membro de
  mesmo nome em `McpConnectionTestFailureReason` e em `HttpToolTokenTestFailureReason`, e as duas
  traduções o devolvem.

**Alternativa recusada:** deixar o cliente no MCP e criar outro para a Ferramenta. Duas cópias da
leitura da resposta de token no mesmo app, que é o que a #341 adiou para não fazer.

**O que pode mudar nos testes do cliente movido**, e só isto (o D9 da #341 aplicado de novo):
nome de tipo e `using` pelo mapa acima, os membros `McpConnectionTestFailureReason.Token*`
nos testes que chamam o cliente direto viram `OAuthTokenFailureReason.Token*`, e a chamada ganha o
`OAuthTokenCaller` do MCP. Nenhuma asserção de mensagem muda. A prova é o
`~/.cache/buteco-agents/bin/asserts-341.py` copiado para `asserts-342.py` com esse mapa.

### D6. Exclusão: a Ferramenta só se desativa; a operação, pela releitura do V8

**A Ferramenta não tem `DELETE`** (`405` na rota, como as outras entidades de catálogo). Pelo
critério da #108 ("Exclusão: catálogo × conteúdo" em `01-ARQUITETURA_E_CONVENCOES.md`):

- é **catálogo referenciado**: as operações (#343) apontam para ela, e por elas os vínculos de
  agente (#344);
- nas duas perguntas da exceção da #108: o passado pode ser lido por ela (a execução da #345
  registrará qual Ferramenta foi chamada, como o MCP), e ela **não retém recurso exclusivo** (o
  nome não é único, e a URL base pode ser repetida em outra Ferramenta). Sem recurso preso, não há
  o fluxo de recuperação que justificou a exclusão da base.

Desativada, a Ferramenta continua editável e testável (como o MCP, "Servidor MCP inativo
permanece configurável"), e as operações dela continuam gravadas; quem as ignora é a execução
(#345).

**V8 da #340, reconferido** ("pelo critério da #108 a operação parece conteúdo da ferramenta, com
exclusão de verdade"). **Em parte não se sustenta, e a conclusão se mantém por outro motivo:**

- a operação **não** é "conteúdo sem referência": o `AgentHttpToolOperation` (#344) aponta para
  ela. Pela primeira pergunta do critério, seria `IsActive`;
- mas ela **retém recurso exclusivo**, a pergunta que decidiu a #108: os índices únicos do D6 da
  #340, `(HttpToolId, Method, PathTemplate)` e `(HttpToolId, FunctionName)`. Sem exclusão, uma
  operação criada errada prende o nome da função e o par verbo-caminho para sempre;
- e o passado **não** precisa ser lido por ela, **se** a #345 registrar a chamada pelo nome da
  função e pela Ferramenta, e não por FK para a operação.

Recomendação para a #343, registrada no comentário de pós-merge (tarefa 9.2): exclusão real da
operação, vínculos pela cascata (como os da base), **condicionada** a a #345 não ler o passado
pelo id da operação; e a FK da operação para a Ferramenta em `Restrict`, para que uma exclusão de
Ferramenta, se um dia existir, tenha de decidir o destino das operações em vez de apagá-las em
silêncio (a razão do `Restrict` de `KnowledgeDocument`).

### D7. Dívidas de nome: corrigido só o que a Ferramenta usa

**Corrigido aqui:**

- **O `HttpClient` do token da Ferramenta é `"HttpToolOAuthToken"`** (D5), registrado como o do
  MCP: `GuardedConnect.CreateHandler` com as opções de `Mcp:Destinations`, sem proxy, sem
  redirect, `ConnectTimeout` de 5 s e `Timeout` infinito. Usar `"McpOAuthToken"` poria o pedido de
  token da Ferramenta na categoria de log do MCP. A redação de header no log do `HttpClient` é
  conferida para o client novo como já é para o do MCP.
- **O prefixo `Mcp-` deixa de ser reservado no header da Ferramenta.**
  `OutboundAuthHeaderRules.ValidateHeaderName(name, reserveMcpPrefix)`: o MCP passa `true` e
  continua recusando com a mensagem de hoje; a Ferramenta passa `false`. A reserva existe porque
  o SDK MCP escreve uma família aberta de headers `Mcp-*`; o pedido da Ferramenta (#345) não passa
  pelo SDK, e a mensagem "são do protocolo MCP" seria falsa num erro da Ferramenta. **O resto da
  lista reservada continua valendo para a Ferramenta**, `Host` principalmente: ele trocaria o
  destino lógico do pedido, que é exatamente o que a V2 reserva ao Admin.

**Fica como dívida registrada** (no `02`, com as da #341): a seção `Mcp:Destinations` governando
as Ferramentas (D3 da #340); `McpUrlRules` validando a URL base; o `HttpClient` `"McpOAuthToken"`
do `apps/workers`, que a #345 decide quando a Ferramenta passar a pedir token por lá. Nenhum dos
três aparece em log ou mensagem de erro da Ferramenta nesta change.

### D8. Cifra e chave: própria, com checagem de boot

**Chave nova, `HttpTools:CredentialEncryptionKey`**, pela convenção 3 ("chave por domínio") e
pelo R9 da #342, que já a previa. A cifra é `AesGcmHttpToolCredentialCipher :
IHttpToolCredentialCipher` sobre o `AesGcmEnvelope`, com as próprias mensagens: o quarto cifrador
do `apps/api` no mesmo envelope, como a convenção 3 descreve os três de hoje.

**Checagem de boot** (`ValidateHttpToolCredentialKey`, sobre o host construído, ao lado das
outras): a chave presente, base64, 32 bytes, e **diferente** de `Mcp:CredentialEncryptionKey`, de
`Identity:SigningKeyEncryptionKey` e de `Identity:TwoFactorEncryptionKey`. Falha derruba o boot
nomeando a chave, sem o valor. Hoje a chave do MCP não tem checagem de boot (Context); a da
Ferramenta tem, porque é a que esta change cria, e porque uma chave esquecida só apareceria no
primeiro cadastro.

**Só no `apps/api`.** O R9 da #342 pede a checagem "nos dois apps"; o `apps/workers` não lê a
chave nesta change, e uma checagem lá seria declaração sem consumidor (convenção 25). Ela nasce na
#345, junto com a cifra do worker (tarefa 9.2).

**A variável precisa chegar ao contêiner** (dono, 06/12/2026): a #336 mostrou que o
`docker-compose.prod.yml` só repassa ao `api` o que está listado em `environment:`, e pôr a variável
no `.env.prod` não basta. Por isso a change inclui a linha no compose de produção (com `:?`, que
recusa subir o compose sem ela), a variável no ambiente local (`.env.example` e
`appsettings.Development.json`), a documentação de implantação, a entrada **BREAKING** no
`CHANGELOG.md`, uma conferência antes do archive (`docker compose -f docker-compose.prod.yml
config` com um `.env` de teste mostra a variável no serviço `api`) e um item de homologação: a
variável presente no contêiner do `api` em produção, conferida sem imprimir o valor.

**Alternativa recusada: reaproveitar `Mcp:CredentialEncryptionKey`.** Nenhuma variável nova na
implantação, mas contra a convenção 3, e com uma chave do MCP decifrando credencial de outro
domínio. O custo da escolha é o **BREAKING** de implantação da proposta.

### D9. Destino das conexões

Nesta change a única conexão de saída da Ferramenta é o pedido de token, pelo client do D7, com o
`GuardedConnect` e as opções de `Mcp:Destinations` (D3 da #340): o mesmo bloqueio de endereço, sem
proxy do ambiente, sem redirect. **Nenhuma conexão é aberta à URL base** nesta change; a primeira é
o teste de operação (#346) ou a execução (#345). Destino recusado no pedido de token:
`TokenEndpointBlocked`, com a mensagem fixa sem o endereço.

### D10. O que o `apps/workers` vai ler (sem espelho nesta change)

- **Cifra**: o formato do `AesGcmEnvelope`, base64 de `nonce (12) || ciphertext || tag (16)`, sem
  dado associado, texto UTF-8: o mesmo que o `AesGcmMcpCredentialCipher` do worker já lê. A #345
  cria a cifra do worker com a chave `HttpTools:CredentialEncryptionKey`.
- **Enums**: `auth_type` e `oauth_client_auth_method` gravados como o **nome do membro**
  (`HasConversion<string>()`): `None`, `BearerToken`, `CustomHeader`, `OAuthClientCredentials`;
  `ClientSecretBasic`, `ClientSecretPost`. São os nomes que o conversor tolerante do worker já lê
  para o MCP.
- **`oauth_send_resource`**: sempre gravado no tipo OAuth; a linha da Ferramenta nunca tem nulo
  ali, então a #345 não precisa de um padrão para linha antiga (o `?? true` é do MCP).
- **Onde fica o acordo quando o espelho nascer**: em `tests/CrossAppTaskStoreCompatibility.Tests`,
  num `HttpToolCrossAppCompatibilityTests` no molde do `McpServerCrossAppCompatibilityTests`: a
  linha gravada pela entidade e pela cifra **reais** do `apps/api`, lida e decifrada pelo
  `AppDbContext` e pela cifra **reais** do worker, com os quatro tipos e os dois métodos
  (convenção 11). É tarefa da #345, registrada no comentário de pós-merge.

### D11. Provas: guardas, sentinela e medição

**Guardas novos (convenção 15)**, cada um reintroduzindo só o defeito nomeado, restaurado de cópia
com conferência de sha256, nunca ao `HEAD`:

| guarda | defeito reintroduzido | o que reprova |
|---|---|---|
| G12 | o `PUT` sem a checagem de destino | os cenários do Operador trocando a URL base e a URL de token: `403` vira `200`, e a linha muda |
| G13 | a checagem de destino pelo claim do token, e não pelo papel gravado | o Admin rebaixado com token ainda `admin` passa |
| G14 | o `POST /http-tools/` sem o papel gravado | o Admin rebaixado cria |
| G15 | a resposta com `encryptedCredential` | a sentinela no texto bruto da resposta |
| G16 | o tester da Ferramenta com o client `"McpOAuthToken"` | o teste que afirma o pedido no client `"HttpToolOAuthToken"` |
| G17 | a checagem de boot sem a comparação com a chave do MCP | o boot com as duas chaves iguais sobe |
| G18 | um membro a mais em `HttpToolTokenTestFailureReason` | o teste de serialização do fio (conjunto exato dos sete nomes) |
| G19 | a Ferramenta passando `reserveMcpPrefix: true` | o cenário do header `Mcp-Chave` aceito |
| G20 | o MCP traduzindo um motivo do token para outro membro | os cenários de motivo do MCP (`McpServerOAuthEndpointsTests`) |

**Sentinela (convenção 3)**: um valor de credencial e de client secret com a marca
`sentinela-342`, usado no cadastro, na edição, nos dois testes de token (inclusive com o servidor
de autorização ecoando o secret no corpo) e nos 400 de validação. Nenhuma resposta, nenhuma linha
de log capturada e nenhuma mensagem de erro contém a marca, decifrada ou cifrada.

**G1–G11 da #167**: o roteiro `~/.cache/buteco-agents/bin/guardas-341.py` copiado para
`guardas-342.py`, com os caminhos que esta change move (o G8 e o G10 passam pelo tester, que chama
o cliente movido). Os onze reprovam contra o defeito reintroduzido, como na #341.

**Medição (convenção 19)**: baseline em worktree limpo de `main` (`41c0d09`) antes de qualquer
código, e fechamento no mesmo formato, uma suíte de cada vez: `apps/api`,
`tests/CrossAppTaskStoreCompatibility.Tests`, `tests/InboxOrchestratorRoundTrip.Tests` e
`tests/ApiConnectorsRoundTrip.Tests` (o plano do `scripts/selecionar-testes.py` sobre o diff
confirma a lista), mais o `check-docs.py` e os testes de `scripts/`. O `apps/workers` não é tocado
e entra só se o plano pedir. O `apps/frontend` roda só os arquivos dos guardas G7 e G11. Saídas e
`.trx` em `~/.cache/buteco-agents/catalogo-de-ferramentas/{baseline,fechamento}/`, comparadas pelo
`compare-trx.py`.

### D12. Specs

- **`http-tool-catalog`** nasce com os requisitos do cadastro.
- **`route-roles`** muda o requisito "Matriz de papéis por rota nos três apps" (linhas novas e dois
  cenários). Os requisitos da checagem de boot e do guarda da matriz não mudam de texto: já valem
  para toda linha.
- **`panel-roles` não muda.** O pedido citava a spec, mas ela descreve só o `apps/frontend` (guarda
  de rota, o que cada papel vê nas telas), e esta change não tem tela. Uma linha de `/http-tools`
  lá seria requisito sem implementação depois do archive. A #347 a muda, com as rotas do painel e
  o que o Operador e o Leitor não veem (inclusive a URL base só editável pelo Admin). Registrado
  no comentário de pós-merge da #347 (tarefa 9.2).
- **`server-deployment`** muda o requisito "Nginx do stack roteia por prefixo": `/http-tools` na lista
  do cenário de roteamento e um cenário próprio do prefixo novo (achado no fechamento; ver
  Divergências).
- `mcp-server-catalog` e `mcp-oauth-client-credentials` **não mudam**: motivos, mensagens e o
  client do MCP ficam iguais (D5), e o MCP continua reservando `Mcp-` (D7).

## Estrutura de pastas proposta

```
apps/api/src/Buteco.Api/
  HttpTools/                                        (novo)
    Entities/HttpTool.cs
    Requests/CreateHttpToolRequest.cs
    Requests/UpdateHttpToolRequest.cs
    Requests/TestHttpToolTokenRequest.cs
    Responses/HttpToolResponse.cs                   (sem credencial)
    Commands/CreateHttpTool/…                       (comando e handler)
    Commands/UpdateHttpTool/…                       (comando, handler, resultado; eventos 3300 e 3301)
    Commands/ActivateHttpTool/…
    Commands/DeactivateHttpTool/…
    Queries/ListHttpTools/…
    Queries/GetHttpToolById/…
    Connectivity/HttpToolTokenTester.cs             (traduz OAuthTokenFailureReason; decifra; SavedConfigurationProblem)
    Connectivity/HttpToolTokenTestResult.cs
    Connectivity/HttpToolTokenTestFailureReason.cs  (enum de fio, JsonStringEnumConverter)
    Validation/HttpToolRules.cs                     (nome, URL base, limites; mensagens da Ferramenta)
    Validation/HttpToolDestinationChange.cs         (o que é "alterar destino" do D3)
    Security/IHttpToolCredentialCipher.cs
    Security/AesGcmHttpToolCredentialCipher.cs
    Security/HttpToolCryptoOptions.cs               (seção HttpTools)
    Security/HttpToolCredentialKeyStartupValidation.cs
    Endpoints/HttpToolEndpoints.cs
  OutboundAuth/
    OAuthTokenClient.cs                             (era McpServers/OAuth/McpOAuthTokenClient.cs)
    OAuthTokenCaller.cs                             (novo)
    OAuthTokenResult.cs                             (era McpServers/OAuth/McpOAuthTokenResult.cs)
    OAuthTokenFailureReason.cs                      (novo)
    OAuthClientCredentialsConfiguration.cs          (era McpServers/OAuth/McpOAuthConfiguration.cs)
    OAuthResource.cs, OAuthRedaction.cs             (eram McpServers/OAuth/McpOAuth*.cs)
    OutboundAuthHeaderRules.cs                      (ValidateHeaderName ganha reserveMcpPrefix)
  McpServers/
    Connectivity/McpConnectionTester.cs             (OAuthTokenCaller do MCP; tradução por nome)
    Connectivity/McpOAuthTokenCaller.cs             (novo: nome "McpOAuthToken" e o fecho de hoje)
    Endpoints/McpServerEndpoints.cs                 (reserveMcpPrefix: true, via OutboundAuthValidation)
    OAuth/                                          (some)
  Auth/RoleRoutes.cs                                (linhas do D2)
  Infrastructure/AppDbContext.cs                    (DbSet e mapeamento de http_tools)
  Infrastructure/Migrations/<data>_AddHttpTools.cs
  Program.cs                                        (cifra, opções, client "HttpToolOAuthToken", checagem de boot)
  appsettings.Development.json                      (chave de desenvolvimento)

apps/api/tests/Buteco.Api.Tests/
  HttpToolEndpointsTests.cs                         (cadastro, edição, ativar/desativar, lista, 404, 405)
  HttpToolDestinationRoleTests.cs                   (V2: Operador 403 e nada gravado; Admin passa; rebaixado)
  HttpToolCredentialTests.cs                        (presa ao destino; exceção do Admin; sentinela)
  HttpToolTokenTestEndpointsTests.cs                (motivos, destino bloqueado, só OAuth, resource desligado)
  HttpToolTokenTestFailureReasonWireTests.cs
  OAuthTokenFailureReasonMappingTests.cs
  HttpToolCredentialKeyStartupValidationTests.cs
  AesGcmHttpToolCredentialCipherTests.cs
  OutboundAuthHeaderRulesMcpPrefixTests.cs
  McpOAuthTokenClientTests.cs …                     (mesmos arquivos; só o mapa do D5)
  RoleMatrixTests.cs                                (matriz à parte com as linhas novas)
  HttpClientHeaderRedactionTests.cs                 (client "HttpToolOAuthToken")

configuração: docker-compose.prod.yml (api), .env.prod.example, .env.example,
  docs/configuration.md, docs/deployment.md, CHANGELOG.md (BREAKING)
```

Nada em `libs/`: nenhum código desta change é executado igual pelos dois apps (convenção 2).

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10):

- **[Operador troca o destino pela edição]** → cenários da URL base, da URL de token e da entrada
  no OAuth, com `403` e a linha relida igual; e o da saída do OAuth, que passa (`http-tool-catalog`);
  e o G12.
- **[Admin rebaixado mantém o poder até o token vencer]** → cenários do papel gravado no `POST`, no
  `PUT` e no teste não salvo, e os guardas G13 e G14.
- **[O teste de token não salvo usado como saída para destino escolhido]** → só o Admin (D3);
  cenário do Operador recebendo `403` sem nenhuma conexão aberta ao servidor de autorização falso.
- **[Credencial vaza em resposta, log ou erro]** → a sentinela do D11 e o G15.
- **[O MCP muda ao mover o cliente de token]** → as suítes contra a baseline, o `asserts-342.py`
  (nenhuma asserção de mensagem muda) e o G20.
- **[Motivo novo só na API, sem texto no painel]** → nesta change, só o lado da API: o teste de
  serialização com o conjunto exato e o G18. **O lado do painel não é testável aqui**: não há tela
  da Ferramenta; o acordo nasce na #347 (tarefa 9.2).
- **[A Ferramenta usa o client do MCP e loga na categoria dele]** → o teste do client nomeado e o
  G16.
- **[Chave de cifra esquecida (R9)]** → a checagem de boot e os cenários de chave ausente,
  inválida e igual a outra; o G17. **No `apps/workers` não é testável nesta change**: o worker não
  lê a chave ainda; a checagem nasce na #345.
- **[A variável fica no `.env.prod` e não chega ao contêiner (#336)]** → a linha com `:?` no
  compose, a conferência do `compose config` antes do archive e o item de homologação no contêiner
  (D8).
- **[Implantação existente não sobe depois do merge]** → é o efeito pedido da checagem; a mensagem
  do boot nomeia a variável, e `docs/configuration.md` e `.env.prod.example` trazem a chave. O
  cenário da chave ausente prova a mensagem.
- **[URL de token com `Host` no header customizado]** → o resto da lista reservada continua para a
  Ferramenta (D7); cenário do header `Host` recusado.
- **[O limite da resposta e o timeout gravados sem uso]** → não testável como comportamento aqui:
  só a faixa e o padrão têm cenário. O uso é da #345, com o consumidor nomeado na tarefa 9.2
  (convenção 25).
- **[A descrição chegar ao modelo]** → não testável nesta change: nada a envia. O requisito vai
  para a #343 e a #345 (tarefa 9.2).

**Trade-off aceito**: o `403` da troca de destino vem depois da validação de forma, então um
Operador com URL fora do formato recebe `400`, não `403`. Nenhum dos dois grava, e o `400` não diz
nada que o Operador não saiba.

## Migration Plan

1. Antes do deploy: gerar a chave (`openssl rand -base64 32`), diferente das outras, e pôr
   `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY` no `.env.prod`. Sem ela o `apps/api` não sobe, com a
   mensagem nomeando `HttpTools:CredentialEncryptionKey`.
2. A migração `AddHttpTools` cria a tabela vazia; o `migrator` roda antes do `api`, como hoje.
3. Rollback: reverter o merge e a migração (a tabela é nova e não tem FK de outra tabela nesta
   change). A variável a mais no `.env.prod` é inofensiva.

## Divergências da implementação (convenção 9)

- **D5, frases de rede:** o cliente de token usava as frases de rede de `McpFailureClassification`
  (`NameResolutionMessage` e as outras), o que faria `OutboundAuth/` depender do MCP. As frases foram
  para `OutboundAuth/OutboundNetworkMessages`, e `McpFailureClassification` aponta para elas pelos
  mesmos nomes de constante, com o mesmo texto. A de "outro erro" do cliente é a frase sem "MCP",
  como antes (era um `Replace(" MCP", "")` sobre a do MCP).
- **D5, o caller do MCP:** `McpOAuthTokenCaller` (em `McpServers/Connectivity/`) é uma classe estática
  com o nome do client, o fecho e a tradução `ToMcp`; o `McpConnectionTester` guarda o resultado num
  record privado com o motivo já no enum do MCP, porque o `Unknown` da linha salva incompleta não é
  motivo do cliente. Nos testes do cliente, o auxiliar `Client()` passa o caller do MCP (montagem de
  argumento); nenhuma das trinta chamadas nem nenhuma asserção mudou.
- **D7, `reserveMcpPrefix`:** em `OutboundAuthValidation.Validate` é o último parâmetro, opcional, com
  padrão `true`; as chamadas do MCP não mudaram e continuam reservando o prefixo. Em
  `OutboundAuthHeaderRules.ValidateHeaderName` ele é obrigatório. A Ferramenta passa `false`.
- **D2, o teste de token:** os dois `token-test` chamam o `HttpToolTokenTester` direto do endpoint, sem
  comando do Mediator; ativar e desativar têm comando e handler num arquivo só cada.
- **Estrutura dos testes:** em vez dos quatro arquivos da árvore, uma classe parcial
  `HttpTools/HttpToolCatalogTests` em cinco arquivos (cadastro e lista, destino e papéis, credencial,
  teste de token, sentinela), com um contêiner só (`Support/HttpToolTestFixture`); o arranjo de
  usuário gravado e token do emissor da #324 virou `Support/RecordedRoleClients`. Os testes de unidade
  (cifra, fio, mapeamento, prefixo) estão em `HttpTools/HttpToolUnitTests.cs`; os de destino do token
  pela guarda real, em `HttpTools/HttpToolTokenDestinationTests.cs`, sobre o `McpDestinationFixture`.
- **Achado no fechamento: o prefixo `/http-tools` no nginx do stack.** A primeira rodada completa do
  `apps/api` reprovou em dois casos que a change mudou (regra da casa: reprovação por caso mudado não
  é inconclusiva, mesmo com a CPU baixa): `NginxRouteCoverageTests` (o `apps/frontend/deploy/nginx.conf`
  não encaminhava `/http-tools`; a rota cairia no fallback do SPA, com 200 e HTML, o defeito da #268)
  e `FederatedClientWithoutProviderTests` (a lista dos endpoints do host, que ganha as oito rotas como
  ganhou as da #296). O design não previa nenhum dos dois: o nginx ganha `http-tools` no bloco do
  `apps/api`, a lista ganha as rotas, e a `server-deployment` entra com um delta. Quando a #347 criar a
  página `/http-tools`, o desvio de navegação do mesmo bloco já entrega o shell do SPA.
- **D8, `.env.example`:** a linha de `HttpTools__CredentialEncryptionKey` fica comentada. O `.env` local
  só é lido pelo serviço WAHA do `docker-compose.yml`; os apps leem o `appsettings.Development.json`,
  que traz a chave de desenvolvimento, e um `changeme` exportado seria recusado pelo boot.

## Open Questions

Nenhuma. As duas da proposta foram respondidas pelo dono em 06/12/2026 e estão no D1 (faixas) e no
D3 (saída do OAuth liberada ao Operador).

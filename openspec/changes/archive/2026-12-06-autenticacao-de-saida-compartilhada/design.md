## Context

A #340 (Ferramentas: APIs REST como funções dos agentes) decidiu no D5 que a autenticação de
saída sai do domínio MCP antes da `HttpTool` existir. A #167 corrigiu as regras antes desta
change (`main` em `8d20ca1`), e esta só as muda de lugar.

Estado lido em `8d20ca1`:

**`apps/api`**

| regra | onde está hoje | depende de |
|---|---|---|
| tipo, nome do header, valor do token, conjunto seguro de header | `McpServers/Validation/McpAuthHeaderRules` | `McpServerAuthType` |
| campos do OAuth client credentials, linha salva do OAuth | `McpServers/Validation/McpOAuthRules` | `McpOAuthClientAuthMethod` |
| orquestração da validação (qual regra para qual tipo, padrão do `resource`) | `ValidateAuthentication` e `ValidateOAuth`, **privados** de `McpServerEndpoints` | os dois acima, `McpOAuthSettings` |
| limpar a credencial (tipo, Url, URL de token e client id; exceção do Admin) | `McpServer.UpdateDetails` e `McpServer.Differs`; `CredentialClearReason` | a entidade |
| política do Admin pelo papel gravado (#324) | 6 linhas em `McpServerEndpoints.UpdateMcpServerAsync` | `CurrentUser`, `AppDbContext` |
| montagem dos headers de autenticação | `McpConnectionTester.BuildTransport`, **privado** | `McpAuthConfiguration` |
| reconferência da linha salva (#167) e evento 3242 | `McpConnectionTester.RejectsSavedCredential` | `McpAuthConfiguration.McpServerId` |

**`apps/workers`**

- `McpOAuthTokenCache.GetAsync(McpServer, McpOAuthConfiguration, secret)` usa do `McpServer`
  o `Id` (chave do cache, do semáforo e da falha recente) e oito campos crus para a impressão
  (`Url`, `OAuthTokenUrl`, `OAuthClientId`, `OAuthScope`, `OAuthClientAuthMethod`,
  `OAuthAudience`, `OAuthSendResource`, `EncryptedCredential`). A configuração do pedido vem
  à parte, já aparada e com o `?? true` do `resource` aplicado pelo `McpToolSetResolver`.
- `McpOAuthBearerHandler(McpServer, McpOAuthConfiguration, secret, cache)` usa do `McpServer`
  só o que repassa ao cache e o `Id` do `Invalidate`.
- Os dois são usados por `McpTransportFactory.BuildOAuthTransport`, chamado pelo
  `McpToolSetResolver`. O cache é singleton (`Program.cs`), com cliente de token e prazos
  também singletons.

### Verificações (convenção 6)

- **V1.** Nenhum dos tipos que mudam de nome recebe `ILogger<T>` (lido em `8d20ca1`): o
  `McpConnectionTester`, o `UpdateMcpServerCommandHandler` e o `McpToolSetResolver`, que
  logam, **não** mudam de nome, e a categoria de log fica igual. A tarefa 1.1 reconfere.
- **V2.** O único texto de configuração com nome de tipo que vai para fora do processo é o
  nome do `HttpClient` nomeado (`"McpOAuthToken"` nos dois apps, `"McpToolExecution"` e
  `"McpConnectionTester"`), que entra na categoria de log do `IHttpClientFactory`. Os valores
  **não** mudam (D8).
- **V3.** O `AppDbContext` dos dois apps converte o enum por `HasConversion<string>()`, que
  grava o **nome do membro**. Trocar o tipo do CLR sem trocar membros não muda a coluna; a
  tarefa 4.6 prova com `dotnet ef migrations has-pending-model-changes`.
- **V4.** O `apps/api` não publica OpenAPI (nenhum `AddOpenApi`, `Swashbuckle` ou `NSwag`):
  o nome do tipo do enum não aparece em contrato nenhum. O JSON usa
  `JsonStringEnumConverter<T>`, que escreve o nome do membro.
- **V5.** Nenhum teste chama `McpServer.Differs`; o único chamador é o
  `UpdateMcpServerCommandHandler`.

## Goals / Non-Goals

**Goals:**

- As regras de credencial do `apps/api` (validação, limpeza e montagem do header) numa pasta
  sem dependência de `McpServer` nem do domínio MCP, prontas para a #342 chamar.
- O cache de token e o handler de Bearer do `apps/workers` sobre um record de alvo: um cache
  singleton só, uma política só de espera depois de falha.
- Nenhuma mudança observável. Os testes atuais passam com as mesmas asserções.

**Non-Goals:**

- `apps/frontend`: o bloco de autenticação do formulário é da #347.
- A `HttpTool` e tudo dela: entidade, rotas, a regra de só o Admin editar a URL base e a de
  token (V2 da #340), e decidir se o prefixo `Mcp-` continua reservado num header de
  Ferramenta. Esta change não cria membro, parâmetro nem caminho que só a #342 usaria, salvo
  os três do D10, que a #340 já descreve.
- O cliente de token do `apps/api` (D7).
- A montagem de header do `apps/workers` (`McpTransportFactory.BuildTransport`) e a cópia de
  `HasOnlyHeaderSafeCharacters` no `McpToolSetResolver`: o pedido para o `apps/workers` é o
  cache e o handler. A execução da `HttpTool` (#345) decide o que precisa.
- O nome da seção `Mcp:Destinations`, a `McpUrlRules` da lib e a #336.

## Decisions

### D1. Uma pasta por app, nenhuma em `libs/`

`apps/api/src/Buteco.Api/OutboundAuth/` e `apps/workers/src/Buteco.Workers/OutboundAuth/`, cada
uma no próprio app. **Nada vai para `libs/`.**

- O que cada app extrai é diferente: no `apps/api`, validação de entrada e decisão de limpar;
  no `apps/workers`, cache e handler. Não há código que os dois executem igual, que é o
  critério de `libs/` (convenção 2; `libs/OutboundDestinations` nasceu com os dois apps
  usando a mesma guarda).
- As cópias deliberadas que já existem entre os apps (`McpOAuthResource`, `McpOAuthRedaction`,
  o conjunto seguro de header) continuam cópias, com o acordo nos testes de
  `tests/CrossAppTaskStoreCompatibility.Tests`. Juntá-las é decisão própria, não desta
  reorganização.
- **Alternativa recusada:** uma pasta `Shared/` dentro de `McpServers/`. Continuaria dentro do
  domínio MCP, e a #342 teria de importar `Buteco.Api.McpServers.*`.

### D2. Os tipos saem com nome neutro; os membros não mudam

| hoje | depois | onde |
|---|---|---|
| `McpServerAuthType` | `OutboundAuthType` | `apps/api` |
| `McpOAuthClientAuthMethod` | `OAuthClientAuthMethod` | `apps/api` e `apps/workers` |
| `McpOAuthSettings` | `OAuthClientCredentialsSettings` | `apps/api` |
| `McpAuthConfiguration` | `OutboundAuthConfiguration` | `apps/api` |
| `McpAuthHeaderRules` | `OutboundAuthHeaderRules` | `apps/api` |
| `McpOAuthRules` | `OAuthClientCredentialsRules` | `apps/api` |
| `CredentialClearReason`, `UrlChangeCredentialPolicy` | mesmo nome, namespace novo | `apps/api` |
| `McpOAuthTokenCache`, `McpOAuthBearerHandler`, `McpOAuthTokenClient`, `McpOAuthTokenException`, `McpOAuthTokenSchedule`, `McpOAuthConfiguration`, `McpOAuthToken`, `McpOAuthTokenLease`, `McpOAuthResource`, `McpOAuthRedaction` | sem o prefixo `Mcp` (`OAuthClientCredentialsConfiguration` para a configuração) | `apps/workers` |

**Os nomes dos membros dos enums são o contrato** (JSON, coluna, espelho no `apps/workers`,
`InvalidAuthTypeMessage` gerada deles) e não mudam. O enum `McpServerAuthType` do
`apps/workers` **fica**: só o espelho da entidade o usa, e o cache não precisa dele. O teste de
acordo entre os dois apps continua comparando os nomes dos membros.

**Alternativas recusadas:**

- **Manter `McpServerAuthType` e fazer a pasta nova depender dele.** A pasta não dependeria da
  entidade, mas o critério de pronto da #341 é "os tipos generalizados não citam
  `McpServer`", e a `HttpTool.AuthType` da #342 teria o nome do outro domínio.
- **Um enum neutro novo ao lado do `McpServerAuthType`, com conversão na fronteira.** Dois
  enums com os mesmos membros e um `switch` que pode divergir, para evitar um rename que o
  compilador confere sozinho.

**Custo:** linhas de asserção que citam esses tipos mudam de texto (por exemplo
`Assert.Equal(McpServerAuthType.BearerToken, …)`), sem mudar o que afirmam. Isso é o Open
Question 1, e o D9 diz como provar que só o nome mudou.

### D3. A validação da autenticação vira função da pasta nova

`OutboundAuthValidation.Validate(authTypeRaw, authHeaderName, credential, OAuthInput, errors,
defaultSendResource, out authType, out oauth)` recebe o corpo de `ValidateAuthentication` e
`ValidateOAuth` **sem mudar ordem, chave de erro nem mensagem**. O `OAuthInput` (hoje record
privado do endpoint) vai junto.

O que fica no endpoint, por ser do MCP: as mensagens da Url do servidor, a exigência de
credencial no teste não salvo do `CustomHeader` e do OAuth, e as mensagens de credencial
ausente ou de Url mudada, que citam "servidor MCP".

**O padrão do envio do `resource` é parâmetro.** Hoje `ValidateOAuth` começa com
`var sendResource = true;`. Passa a começar com `var sendResource = defaultSendResource;`, e o
MCP passa `true` nos três endpoints. A #342 passará `false` (#340: o OAuth das Ferramentas tem
o `resource` desligado por padrão). É parâmetro, e não segunda cópia da função, pelo pedido da
#341. A leitura da linha salva (`OAuthSendResource ?? true` no tester e no `apps/workers`)
continua no código do MCP, porque é o padrão **do MCP** para linha anterior à coluna.

### D4. A decisão de limpar a credencial sai da entidade

`OutboundCredentialBinding.Decide(previous, informed, keepWhenDestinationChanges)` devolve o
`CredentialClearReason`, com a regra de hoje, na mesma precedência:

1. tipo mudou → `TypeChanged`; tipo `None` → `None`. A credencial é limpa nos dois.
2. destino mudou → `UrlChangedKept` com a política `Keep`, senão `UrlChanged` (limpa).
   "Destino" é a Url; no `OAuthClientCredentials` mantido, também a URL de token e o client id.
   Escopo, audiência, método e `resource` não entram.
3. senão → `None`, credencial mantida.

`previous` e `informed` são um record com os quatro campos que a regra lê (tipo, Url, URL de
token, client id). `Differs` vai junto, com a mesma aparagem pela `McpUrlRules.TrimEdges`.

`McpServer.UpdateDetails` continua com a mesma assinatura e o mesmo retorno: monta os dois
records, chama `Decide`, e aplica (`EncryptedCredential = null` nos três casos que limpam).
Quem decide é a função; quem guarda o estado é a entidade. `McpServer.Differs` sai: o handler
passa a chamar a função da pasta nova (V5).

A **política do Admin** (#324) também sai do endpoint:
`UrlChangeCredentialPolicyResolver.ResolveAsync(authType, credential, user, dbContext, ct)`
devolve `(policy, actorUserId)` pela mesma condição (tipo diferente de `None`, credencial em
branco, `CurrentUser.FindAdminAsync` achando o Admin gravado). O endpoint do MCP chama; a
#342 chamará.

**A URL de token é destino para a regra, e isso não impede a #342.** A regra só decide se a
credencial fica. Quem pode editar a URL de token é decisão anterior, de rota (o 403 do V2 da
#340), e a função não recebe papel nem tipo de cadastro. A #342 põe a recusa do Operador no
endpoint dela, antes de chegar aqui.

### D5. A montagem dos headers vira função da pasta nova

`OutboundAuthHeaders.For(OutboundAuthConfiguration auth, string? accessToken)` devolve o
dicionário de hoje (`Authorization: Bearer <credencial>`, `Authorization: Bearer <token>`, o
header customizado com o valor cru, ou `null`). O `McpConnectionTester.BuildTransport` atribui
o retorno a `AdditionalHeaders`; o resto do transporte (nome, `OwnsSession = false`, client
nomeado) fica no tester, porque é do MCP.

A `RejectedCustomHeaderMessage` e a `RejectsSavedCredential` ficam no tester: a regra que elas
usam (`IsAcceptedAsRequestHeader`, `HasOnlyHeaderSafeCharacters`) já está na classe de regras;
o que é do tester é o motivo, a mensagem que cita "servidor" e o evento.

### D6. O id do alvo no `apps/api`: `TargetId`, e o evento não muda

O `McpAuthConfiguration.McpServerId` (#167) vira `OutboundAuthConfiguration.TargetId`
(`Guid?`, último parâmetro, padrão `null`):

- **nome neutro**, porque a configuração serve a qualquer cadastro com credencial salva;
- **nulo antes de salvar**, como hoje: o teste não salvo não tem linha;
- **sem campo de catálogo.** No `apps/api` quem loga é o tester do cadastro, e o tester sabe de
  que catálogo é. O `McpConnectionTester` grava `auth.TargetId` no placeholder
  `{McpServerId}` do evento 3242. **O evento fica idêntico:** nome
  `McpServerSavedCredentialRejected`, EventId 3242, template e nomes de propriedade. A
  homologação da #167 procurava o nome do evento, e ele não muda. O tester da `HttpTool`
  (#346) terá evento próprio.

O `FromSaved(McpServer, credential)` não pode ficar no record neutro, porque recebe a entidade.
Ele vira `McpServerAuth.FromSaved` em `McpServers/Connectivity/`, com o mesmo corpo. O
`From(authType, credential, headerName, oauth)` fica no record.

### D7. O cliente de token do `apps/api` fica no MCP nesta change

`McpOAuthTokenClient`, `McpOAuthConfiguration`, `McpOAuthResource` e `McpOAuthRedaction` do
`apps/api` **não** se movem. O resultado do cliente é `McpOAuthTokenResult`, com motivos do
`McpConnectionTestFailureReason`, o enum que o `McpFailureReasonWireAgreementTests` amarra ao
`apps/frontend`. Generalizar o cliente obrigaria a decidir agora o vocabulário do resultado do
teste de token da Ferramenta, que é contrato da #342 (fatia 1: "teste de token OAuth (só
OAuth)") e da tela da #347. Movê-lo com o enum do MCP dentro seria a pasta nova dependendo do
domínio MCP. **A #342 decide e move.** A pasta nova não depende dele; ele passa a depender da
pasta nova (`OAuthClientAuthMethod`).

### D8. O alvo no `apps/workers`

```csharp
public readonly record struct OAuthTargetKey(string Catalog, Guid Id);

public sealed record OAuthTarget(
    OAuthTargetKey Key,
    OAuthClientCredentialsConfiguration Configuration,
    string Fingerprint);
```

- **A chave tem o catálogo** (risco da #341: dois alvos de catálogos diferentes com o mesmo id
  lógico). Os três dicionários do cache (entradas, semáforos, falhas) passam de `Guid` para
  `OAuthTargetKey`, e `Invalidate` recebe a chave. **O catálogo é `string`, não enum:** um
  enum com `McpServer` e `HttpTool` teria hoje um membro sem produtor (convenção 25), e um enum
  de um membro só não deixa escrever o teste de dois catálogos. O MCP usa a constante
  `McpOAuthTargets.Catalog = "McpServer"`.
- **A impressão vem pronta, calculada pelo dono do cadastro.** `McpOAuthTargets.From(McpServer,
  configuration)` hasheia os **mesmos oito campos crus, na mesma ordem e com o mesmo
  separador** de `McpOAuthTokenCache.Fingerprint` hoje. Calcular sobre a configuração já
  aparada seria mais simples e mudaria o comportamento num caso: editar só espaço nas pontas
  da URL de token, ou gravar `true` onde havia `null` no `resource`, hoje pede token novo e
  passaria a reaproveitar. Para a `HttpTool`, a #342 escreve a sua impressão com os campos
  dela.
- **O `resource` é parâmetro do alvo**: `Configuration.SendResource` já é `bool`, resolvido
  por quem monta o alvo (`?? true` no MCP). O campo `McpServerUrl` da configuração vira
  `TargetUrl`: é a URL de onde sai o `resource`, a do servidor no MCP e a URL base na
  Ferramenta.
- **O secret não entra no record.** `GetAsync(target, clientSecret, ct)` e o construtor do
  handler continuam com o secret em parâmetro próprio. O `ToString` gerado de um record lista
  todas as propriedades, e um alvo logado levaria o segredo.
- **A URL de token é destino**, e o alvo não impede a #342 de restringir quem a edita: o alvo
  só carrega a configuração já validada e salva.
- **Um singleton só**: `OAuthTokenCache`, `OAuthTokenClient` e `OAuthTokenSchedule` continuam
  registrados uma vez no `Program.cs`. A espera de 10 s depois de falha é por chave e
  impressão, como hoje por servidor e impressão.
- **Nome do `HttpClient` do token não muda.** `OAuthTokenClient.HttpClientName` continua
  `"McpOAuthToken"` (V2): mudar o valor mudaria a categoria de log do `IHttpClientFactory`. É
  dívida de nome da mesma família do `Mcp:Destinations`, registrada no `02`.

O `McpTransportFactory.BuildOAuthTransport` passa a receber o `OAuthTarget` no lugar do
`McpServer` e da configuração. O `McpToolSetResolver` monta o alvo onde hoje monta a
configuração, com o mesmo `serverUrl`, e o log continua com o `server.Id` e o nome.

### D9. O que pode mudar nos testes, e como provar que nada mais mudou

Pode mudar, e só isto:

1. `using`, alias e nome de tipo, pelo mapa do D2 (fechado);
2. montagem de argumento: um auxiliar que hoje passa `McpServer` e configuração ao cache ou ao
   handler passa a montar o alvo com `McpOAuthTargets.From`; `Invalidate(server.Id, …)` passa
   a receber a chave; o argumento nomeado `McpServerId:` vira `TargetId:`; chamadas a
   `McpAuthConfiguration.FromSaved` passam a `McpServerAuth.FromSaved`.

**Não mudam:** nome de arquivo de teste, namespace e nome de classe de teste, nome de método
de teste, e o conteúdo de qualquer linha de asserção além do mapa do D2.

**Duas provas mecânicas**, na tarefa de fechamento (script em
`~/.cache/buteco-agents/bin/asserts-341.py`, saída guardada):

- **asserções:** para cada arquivo de teste alterado, aplicar o mapa do D2 à versão de `main`
  e comparar as linhas com `Assert`, `Throws` ou `Should` com as da branch. Diferença zero, ou
  a implementação para e avisa o dono;
- **nomes de teste:** a lista de nomes totalmente qualificados do `.trx` da baseline é
  subconjunto exato da do fechamento, e o que sobra é só a lista de testes novos do D10.

### D10. Testes novos

Acrescentar teste não muda asserção existente. Cada um diz o que guarda:

| teste | app | guarda |
|---|---|---|
| dois alvos com o mesmo `Guid` e catálogos diferentes recebem tokens distintos, e o `Invalidate` de um não derruba o outro | workers | a chave com catálogo (risco da #341) |
| editar só o espaço nas pontas da URL de token não reaproveita o token; `resource` de `null` para `true` também não | workers | a impressão sobre os campos crus (D8). **Escrito e rodado na baseline antes da extração**, verde lá: descreve o comportamento de hoje |
| `OutboundAuthValidation` com `defaultSendResource: false` e `resource` ausente devolve `false`; com `true`, `true` | api | o parâmetro do D3 |
| `OutboundCredentialBinding.Decide`: a matriz tipo × destino × política, incluindo escopo, audiência, método e `resource` mudando sem limpar | api | o D4 como unidade, além da cobertura de ponta a ponta que já existe |
| `OutboundAuthHeaders.For`, um caso por tipo | api | o D5 como unidade |

O parâmetro `defaultSendResource`, o catálogo do alvo e o `TargetId` existem com um só
consumidor real (o MCP) e um planejado (a #342), que é o que a convenção 2 aceita aqui. O
comentário de pós-merge na #342 lista os três (tarefa 9.2).

### D11. Os guardas da #167 contra o código extraído (convenção 15)

| guarda | onde o defeito é reintroduzido agora | o que reprova |
|---|---|---|
| G1 escrita Bearer | `OutboundAuthValidation.Validate` volta a sair antes da regra para o Bearer | os cenários de escrita e de teste não salvo do Bearer |
| G2 linha salva no `apps/api` | sem a chamada a `RejectsSavedCredential` no `McpConnectionTester` | `McpSavedCredentialRawSocketTests`: a linha `X-Injetado` chega ao socket |
| G3 espaço não reconferido | `RejectsSavedCredential` chama `OutboundAuthHeaderRules.ValidateTokenValue` inteiro | o Bearer salvo com espaço na ponta é recusado |
| G4 linha salva no `apps/workers` | sem a checagem no `McpToolSetResolver` (código não movido) | resolvedor e ponta a ponta |
| G5 não lança | a checagem do `apps/workers` lança | `Assert.Single` do evento |
| G6 sem valor no log (`apps/workers`) | o aviso com o valor | a sentinela numa linha capturada |
| G7 campo no frontend | `fieldErrorsFrom` sem `credential` (código não tocado) | o teste do Bearer no frontend |
| G8 evento sem valor no `apps/api` | o evento do tester com o valor | a sentinela na linha capturada |
| G9 acordo do enum | o motivo só na API | `McpFailureReasonWireAgreementTests` |
| G10 motivo próprio | a reconferência devolvendo `Unknown` | os cenários de linha salva |
| G11 orientação na tela | sem a entrada no `Record` (código não tocado) | `ConnectionTestResultAlert.test` |

G1 e G3 apontam para código que mudou de lugar; G2, G8 e G10 para o tester, que passa a
chamar a classe de regras renomeada. G4 a G7, G9 e G11 apontam para código que esta change
não toca, e rodam de novo porque o pedido é que os onze continuem reprovando. O roteiro é o
`~/.cache/buteco-agents/bin/guardas-167.sh`, copiado para `guardas-341.sh` com os caminhos
novos. Cada guarda reintroduz só o defeito nomeado e restaura de cópia com conferência de
sha256, nunca ao `HEAD`.

### D12. Medição: baseline e fechamento completos (convenção 19)

- **Baseline** em worktree limpo de `main` (`8d20ca1`), antes de qualquer código: suíte
  completa do `apps/api`, do `apps/workers` e de `tests/CrossAppTaskStoreCompatibility.Tests`,
  uma rodada de cada, uma de cada vez, saída inteira e `.trx` em
  `~/.cache/buteco-agents/autenticacao-de-saida-compartilhada/baseline/`. No `apps/api`,
  threads efetivas lidas do `.trx`, veredito da regra assimétrica, duração e
  `CPU_Speed_Limit` mínimo e mediano.
- **Fechamento**, as mesmas três, no mesmo formato, em `.../fechamento/`.
- **Comparação** pelo `compare-trx.py`: mesmos nomes de teste mais os novos do D10, e nenhum
  que passava na baseline reprovando no fechamento.
- O `apps/frontend` não é tocado e não roda a suíte; roda só os arquivos dos guardas G7 e
  G11.

### D13. Specs: um delta só de texto

A #341 previa nenhuma spec mudando. A leitura das specs vivas achou um nome de tipo que esta
change troca: o cenário "Todo tipo gravado pelo apps/api é conhecido pelo apps/workers", do
requisito "Autenticação da conexão MCP na execução" (`mcp-tool-execution`), diz "cada valor do
seu `McpServerAuthType`". O delta troca por "cada valor do seu tipo de autenticação", sem
nome de tipo, para não envelhecer de novo, e não muda nenhum WHEN nem THEN. O requisito vai
inteiro no delta (regra do MODIFIED), com essa linha como a única diferença.

As outras citações conferidas não mudam: `McpOAuthToken` em `mcp-oauth-client-credentials` é
o nome do `HttpClient`, que fica (D8); o `McpServerAuthType` do `apps/workers` fica (D2).

## Estrutura de pastas proposta

```
apps/api/src/Buteco.Api/
  OutboundAuth/                                   (novo; nada aqui importa Buteco.Api.McpServers)
    OutboundAuthType.cs                           (era McpServers/Entities/McpServerAuthType.cs)
    OAuthClientAuthMethod.cs                      (era McpServers/Entities/McpOAuthClientAuthMethod.cs)
    OAuthClientCredentialsSettings.cs             (era McpServers/Entities/McpOAuthSettings.cs)
    OutboundAuthConfiguration.cs                  (era McpServers/Connectivity/McpAuthConfiguration.cs, sem FromSaved)
    OutboundAuthHeaderRules.cs                    (era McpServers/Validation/McpAuthHeaderRules.cs)
    OAuthClientCredentialsRules.cs                (era McpServers/Validation/McpOAuthRules.cs)
    OutboundAuthValidation.cs                     (novo: ValidateAuthentication, ValidateOAuth e OAuthInput do endpoint)
    OutboundAuthHeaders.cs                        (novo: o switch do McpConnectionTester.BuildTransport)
    OutboundCredentialBinding.cs                  (novo: a decisão de McpServer.UpdateDetails e o Differs)
    CredentialClearReason.cs                      (era McpServers/Entities/CredentialClearReason.cs)
    UrlChangeCredentialPolicy.cs                  (era McpServers/Commands/UpdateMcpServer/UrlChangeCredentialPolicy.cs)
    UrlChangeCredentialPolicyResolver.cs          (novo: a condição do Admin do endpoint de atualização)
  McpServers/
    Entities/McpServer.cs                         (fica; UpdateDetails chama OutboundCredentialBinding; sai o Differs)
    Endpoints/McpServerEndpoints.cs               (fica; chama OutboundAuthValidation e o resolver da política)
    Connectivity/McpConnectionTester.cs           (fica; chama OutboundAuthHeaders; evento 3242 igual)
    Connectivity/McpServerAuth.cs                 (novo: FromSaved(McpServer, credential))
    Commands/UpdateMcpServer/UpdateMcpServerCommandHandler.cs  (fica; Differs da pasta nova)
    OAuth/McpOAuthTokenClient.cs …                (ficam, D7)
  Infrastructure/AppDbContext.cs                  (só o tipo do CLR; sem migração)

apps/workers/src/Buteco.Workers/
  OutboundAuth/                                   (novo; nada aqui importa Buteco.Workers.Mcp)
    OAuthTarget.cs                                (novo: OAuthTarget e OAuthTargetKey)
    OAuthTokenCache.cs                            (era Mcp/OAuth/McpOAuthTokenCache.cs; chave OAuthTargetKey)
    OAuthBearerHandler.cs                         (era Mcp/OAuth/McpOAuthBearerHandler.cs; recebe OAuthTarget)
    OAuthTokenClient.cs                           (era Mcp/OAuth/McpOAuthTokenClient.cs; HttpClientName "McpOAuthToken")
    OAuthTokenException.cs                        (era Mcp/OAuth/McpOAuthTokenException.cs)
    OAuthTokenSchedule.cs                         (era Mcp/OAuth/McpOAuthTokenSchedule.cs)
    OAuthResource.cs                              (era Mcp/OAuth/McpOAuthResource.cs)
    OAuthRedaction.cs                             (era Mcp/OAuth/McpOAuthRedaction.cs)
    OAuthClientAuthMethod.cs                      (era Mcp/Entities/McpOAuthClientAuthMethod.cs)
  Mcp/
    OAuth/McpOAuthTargets.cs                      (novo: Catalog e From(McpServer, configuration), com a impressão de hoje)
    McpTransportFactory.cs                        (fica; BuildOAuthTransport recebe OAuthTarget)
    McpToolSetResolver.cs                         (fica; monta o alvo; log e evento 5100 iguais)
    Entities/McpServerAuthType.cs                 (fica)
  Program.cs                                      (os três singletons com os nomes novos)

testes: arquivos, classes e métodos com o mesmo nome; mudam using, tipo e montagem de
argumento (D9). Novos do D10 em arquivos novos:
  apps/api/tests/Buteco.Api.Tests/OutboundAuthValidationTests.cs
  apps/api/tests/Buteco.Api.Tests/OutboundCredentialBindingTests.cs
  apps/api/tests/Buteco.Api.Tests/OutboundAuthHeadersTests.cs
  apps/workers/tests/Buteco.Workers.Tests/OutboundAuth/OAuthTokenCacheTargetTests.cs
```

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10):

- **[Mudança de comportamento escondida no refactor]** → as suítes completas dos três projetos
  contra a baseline (D12) e as duas provas mecânicas do D9 (asserções iguais depois do mapa;
  nomes de teste da baseline todos presentes).
- **[Cache compartilhado entre catálogos com o mesmo id]** → teste novo de dois alvos com o
  mesmo `Guid` e catálogos diferentes (D10).
- **[A impressão muda e um token passa a ser reaproveitado onde hoje não é]** → os dois testes
  de caracterização do D10, rodados verdes na baseline **antes** de qualquer código, e verdes
  de novo no fechamento.
- **[O enum renomeado muda a coluna ou o JSON]** → `dotnet ef migrations
  has-pending-model-changes` no `apps/api` sem mudança (V3); os testes que leem o JSON bruto
  e os de migração do `AuthType` e do método, que já existem e não mudam de asserção (V4).
- **[Evento de log ou categoria muda e a homologação deixa de achar]** → a varredura da
  tarefa 8.3 confere, no diff, que nenhuma linha com `EventId`, `EventName`, template de
  `LoggerMessage` ou `HttpClientName` mudou; e os testes que leem o evento 3242 e o 5100
  (`McpServerSavedCredentialRecheckTests`, `McpToolSetResolverTests`,
  `McpToolExecutionEndToEndTests`) passam sem mudar asserção. As categorias dos que logam não
  mudam porque as classes não mudam de nome (V1).
- **[O padrão do `resource` errado num consumidor]** → o teste unitário dos dois valores (D10)
  e os testes de endpoint do MCP que já cobrem o `resource` ausente como `true`.
- **[O secret no `ToString` de um record novo]** → não é testável como comportamento:
  nenhum record novo tem campo de secret (D8), o que a revisão do `OAuthTarget` confere. O
  secret continua só em parâmetro, como hoje.
- **[A regra comum impedir a #342 de restringir a URL de token ao Admin]** → não testável
  nesta change, porque a restrição não existe ainda. A justificativa é estrutural (D4): a
  função não recebe papel nem catálogo, e a decisão de rota acontece antes dela.
- **[Declaração com um consumidor só (convenção 25)]** → o `TargetId`, o catálogo e o
  `defaultSendResource` têm teste que os exercita e o consumidor planejado nomeado no
  comentário de pós-merge na #342 (tarefa 9.2). Se a #342 não usar um deles, ela o remove.

**Trade-off aceito:** um diff grande de rename nos testes. O compilador garante a troca de
nome, e o D9 garante que só o nome mudou.

## Migration Plan

Nenhum passo de deploy: sem migração, sem configuração, sem mudança de contrato. Reverter é
reverter o merge.

## Divergências da implementação (convenção 9)

- **V3, texto:** o `AppDbContext` do `apps/workers` não usa `HasConversion<string>()`; usa um
  conversor próprio que escreve `ToString()` (o nome do membro) e lê por
  `ParseKnownAuthType`/`ParseKnownAuthMethod`, tolerante a nome desconhecido. O efeito para
  esta change é o mesmo: a coluna guarda o nome do membro, e trocar o tipo do CLR sem trocar
  membros não a muda. O `apps/workers` também tem migrações próprias, e a tarefa 4.6 passa a
  conferir o `has-pending-model-changes` nos dois apps.
- **D4, retorno do `Decide`:** devolve `CredentialBindingDecision(Reason, ClearsCredential)` e não
  só o `CredentialClearReason`. Com o tipo `None` a credencial é limpa e o motivo é `None`, o
  mesmo motivo de "nada a limpar"; só o motivo não diria à entidade se limpa. Assim a regra
  inteira fica na função, e a entidade só aplica. O record de entrada chama-se
  `CredentialDestination`.
- **D12, suítes a mais:** o plano do `scripts/selecionar-testes.py` sobre o diff pede também
  `tests/InboxOrchestratorRoundTrip.Tests` e `tests/ApiConnectorsRoundTrip.Tests`, que compilam
  contra o `apps/api`. Entraram na baseline (no mesmo worktree limpo) e no fechamento, uma rodada
  cada. Rodaram também o `check-docs.py` e os testes de `scripts/`.
- **D11, G9:** o `guardas-167.sh` não tinha o G9. O `guardas-341.py` o acrescenta: tira o
  `'SavedCredentialInvalid'` da união do `apps/frontend` e roda o filtro do `apps/api`, que inclui
  o `McpFailureReasonWireAgreementTests`.
- **D10, caracterização:** os dois testes estão em
  `apps/workers/tests/Buteco.Workers.Tests/OutboundAuth/OAuthFingerprintCharacterizationTests.cs`,
  com o mesmo namespace e nome de classe na baseline e no fechamento, para o nome qualificado
  coincidir.

## Open Questions

1. **Fechado pelo dono (06/12):** o rename do D2 pode mudar o texto de linhas de asserção que
   citam os tipos (por exemplo `Assert.Equal(McpServerAuthType.BearerToken, …)` →
   `Assert.Equal(OutboundAuthType.BearerToken, …)`). Troca de nome aplicada só pelo mapa
   declarado e conferida pelo script do D9 não muda o que a asserção afirma. Deixar o rename
   para a #342 misturaria renomeação com funcionalidade. Vale com três condições, cada uma com
   a sua verificação no `tasks.md`:
   - **C1. Membros e valores dos enums não mudam, só o nome do tipo.** Verificação: para
     `OutboundAuthType` e `OAuthClientAuthMethod` nos dois apps, a lista de membros, na ordem
     e com o valor numérico implícito, é igual à do tipo de origem em `main` (tarefa 8.7); e o
     teste de acordo entre os apps continua comparando os mesmos nomes de membro.
   - **C2. O modelo do EF não fica com migração pendente.** Verificação:
     `dotnet ef migrations has-pending-model-changes` no `apps/api` depois da troca (tarefa
     4.6). Migração pendente é **parada**: avisar o dono antes de seguir.
   - **C3. Contrato intacto.** Verificação: o JSON das rotas de servidor MCP mantém os mesmos
     valores de `authType` e `oauthClientAuthMethod`, provado pelos testes que leem o corpo
     bruto (`McpServerOAuthEndpointsTests`, `McpServerEndpointsTests`, `McpOAuthValidationTests`)
     verdes sem asserção alterada; os testes de `tests/CrossAppTaskStoreCompatibility.Tests`
     (cifra e enums) passam sem alterar asserção, só com os `using` de alias; e o espelho no
     `apps/workers` segue o mesmo mapa: o `McpOAuthClientAuthMethod` vira
     `OAuthClientAuthMethod` lá também, o `McpServerAuthType` do `apps/workers` fica (D2), e os
     membros dos dois lados continuam iguais (tarefa 8.8).

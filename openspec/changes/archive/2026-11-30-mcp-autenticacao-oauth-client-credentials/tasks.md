Cada tarefa indica o app em que roda. Nenhuma referência de projeto entre
`apps/api`, `apps/workers` e `apps/frontend`; o único projeto que referencia dois
apps é o de compatibilidade em `tests/`, que já existe. Nada **novo** em `libs/` (D14): as tarefas 4.4 e 7.4 usam `libs/OutboundDestinations`,
que já existe.
`apps/frontend` não muda nesta change (D13, #310), então não há teste de
frontend novo. A tarefa 12.4 confirma que a suíte dele continua verde.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
Testcontainers precisa do Podman (`DOCKER_HOST`); `apps/api` precisa de
`TZ=America/Sao_Paulo`; uma suíte de cada vez, nunca build junto (a VM do Podman
derruba containers por OOM).

## 0. Portões (D13)

Nenhuma tarefa de código começa antes deste grupo inteiro estar marcado.

- [x] 0.1 [docs] Protótipo aprovado pelo dono em 24/11/2026: canvas
  https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK, versão `1795569546-6977`.
  Copiado sem edição em `design/`, sha256 conferidos. **Substituída** pela versão
  da 0.2.
- [x] 0.2 [docs] Nova versão do protótipo aprovada pelo dono em 24/11/2026:
  versão `1795571781-0783`, no mesmo canvas, com P1 a P9 tratados, copiada e
  conferida. **Substituída** pela versão da 0.4, depois de a conferência levantar
  a P10.
- [x] 0.3 [docs] Decisão do dono sobre o padrão de autenticação do cliente:
  continua "Header Authorization: Basic" (D3).
- [x] 0.4 [docs] D-1 aprovada pelo dono em 24/11/2026 e revista em 25/11/2026:
  mudar a `Url` do servidor MCP no tipo OAuth (qualquer mudança, comparada como
  texto) exige o secret de novo (D6). **Reescrita por papel em 30/11/2026** (0.11,
  #324): a regra "para todos" deixou de valer. A versão do protótipo da D-1 foi a
  `1795574848-e59e`, **substituída** pela `1795581104-4050` (0.9). Registro da
  versão de 24/11/2026: **`1795574848-e59e`**, no mesmo canvas, copiada sem edição para
  `design/`, com os sha256 conferidos contra os informados pelo dono
  (`Main.dc.html` `30819b0d…`, `Erros.dc.html` `b9c86f13…`, `Testes.dc.html`
  `963484f1…`, `Detalhe.dc.html` `0022b1e9…`, `canvas.json` `9c16239a…`;
  completos em `design/PROTOTIPO.md`). A conferência frase a frase não deixou
  divergência.
- [x] 0.5 [apps/api, apps/frontend] **Correção do achado S1 mesclada** em `main`
  (change própria, origem na #316, advisory GHSA-42ww-gjh2-q7x8; ver `design.md`, "Achados fora do escopo"). Ao
  marcar, registrar aqui o commit e a forma da regra de "URL mudou" que ela fixou,
  e ajustar o D6 e o D13 se a forma for outra que a proposta. A change é a
  `mcp-edicao-servidor-url`, e a D-1 usa o mesmo `UrlChanged` do
  `McpServer.UpdateDetails`, no `apps/api`. A cópia do requisito é a tarefa 0.6, separada para
  não ser marcada junto.
  **Cumprida em 30/11/2026:** PR #321, commit do merge `1a343c4` (commit da change
  `7f6b3c6`). A regra fixada é a que a D-1 já usa: a URL inteira, comparada como
  texto, ordinal, depois de remover das pontas a lista explícita de espaços
  (`McpServer.UrlChanged`, `UrlTrimCharacters`); o motivo `UrlChanged` e a mensagem
  "A Url do servidor MCP mudou…" do 400. O D6 e o D13 não mudam de forma.
  **Nota de 30/11/2026:** desde o S2 (`e364d75`, mesclado em `17f4d84`), a lista de
  espaços das pontas mora em `libs/OutboundDestinations` (`McpUrlRules.EdgeSpaceCharacters`,
  aplicada por `McpUrlRules.TrimEdges`), e o `McpServer.UrlChanged` a usa de lá.
- [x] 0.6 [docs] **Delta refeito sobre a spec viva**, depois da 0.5: refazer a
  cópia de "Atualização de servidor MCP" no delta `mcp-server-catalog` desta change
  a partir de `openspec/specs/mcp-server-catalog/spec.md` da `main` com a correção
  do S1, e reaplicar a D-1 e as transições OAuth sobre ela. Para marcar: um `diff`
  entre o texto do requisito na spec viva e no delta mostra **só** as linhas que
  esta change acrescenta (registrar o diff aqui), e `openspec validate --strict`
  passa. Sem isso, o archive desta change apagaria a regra da URL dos tipos
  existentes.
  **Feita em 30/11/2026, sobre `1a343c4`.** A cópia antiga, anterior ao S1, tirava
  54 linhas da spec viva (a regra da URL e os seus seis cenários). A nova parte do
  requisito vivo inteiro. `diff <vivo> <delta>`: 5 linhas trocadas, todas para
  incluir o tipo OAuth, e nenhuma da regra do S1 removida:

  ```
  < tipo de autenticação, nome do header e credencial de um servidor MCP já
  < cadastrado, com a mesma validação usada no cadastro. A credencial
  > tipo de autenticação, nome do header, configuração OAuth e credencial de um
  > servidor MCP já cadastrado, com a mesma validação usada no cadastro. A credencial
  < mantida, salvo no caso do item seguinte;
  > mantida, salvo nos casos dos dois itens seguintes;
  < exigem credencial (`BearerToken` e `CustomHeader`, nos dois sentidos), a
  > exigem credencial (`BearerToken`, `CustomHeader` e `OAuthClientCredentials`,
  > em qualquer sentido), a
  < atualização.
  > atualização. Pelo mesmo motivo, os campos OAuth SHALL ser persistidos só quando
  ```

  Acrescentadas, além dessas: o item do tipo OAuth (URL de token, client id e a
  `Url` do servidor pela comparação do item anterior), o fim do parágrafo dos campos
  OAuth, o parágrafo do registro intacto e os 11 cenários OAuth. `openspec validate
  --strict` passa; o delta `mcp-server-catalog` tem 97 cenários.
  **Refeito de novo em 30/11/2026 sobre a spec que o S2 deixa** (`e364d75`, antes do
  merge): o requisito "Atualização de servidor MCP" parte da cópia do S2 (a Url gravada
  aparada e os dois cenários dele), com as adições OAuth; `diff`: 5 linhas trocadas,
  todas para incluir o tipo OAuth, e 108 acrescentadas, entre elas o cenário da URL de
  token aparada. Os demais requisitos `MODIFIED` não mudaram entre `1a343c4` e
  `e364d75`. **A cópia é reconferida contra a spec viva da `main` depois do merge do S2**
  (portão 0.8), pelo mesmo critério do `diff`.
  **Refeita em 30/11/2026 sobre a spec que a #324 deixa** (commit local `b008a7a`, PR
  #325, antes do merge), por merge de três vias do requisito "Atualização de servidor
  MCP" (base `17f4d84`, esta change e a #324): o único conflito foi o fim da lista de
  cenários, resolvido com os seis da #324 seguidos dos da #161. `diff <b008a7a>
  <delta>`: as mesmas 5 linhas trocadas para incluir o tipo OAuth, nenhuma regra da
  #324 removida, 147 acrescentadas (o item OAuth por papel, com o log campo a campo, e
  quatro cenários novos). **A cópia é reconferida contra a spec viva da `main` depois
  do merge da #324** (portão 0.11), pelo mesmo critério.
  **Reconferida em 30/11/2026 sobre `960cbe0`** (merge da #324): `git diff b008a7a
  960cbe0 -- openspec/specs` vazio, e o `diff` requisito a requisito contra as specs
  vivas dá, nos outros onze `MODIFIED`, os números da tabela abaixo, e em "Atualização
  de servidor MCP" -5 +147 (as mesmas 5 linhas trocadas para incluir o tipo OAuth,
  nenhuma regra da #316, do S2 ou da #324 removida).
  **Reconferida no fechamento, 30/11/2026, sobre `48d0a5b`** (merges do #327 e do #328,
  branch trazida por rebase): `git diff 960cbe0 48d0a5b -- openspec/specs` vazio; nenhum
  requisito `MODIFIED` mudou na spec viva. Requisito a requisito, os mesmos números da
  tabela abaixo, salvo "Atualização de servidor MCP", -5 +154: os 7 a mais são o cenário
  "Troca mantida num servidor OAuth escreve uma linha só" (item 8 da D.1).
  **Reconferida em 30/11/2026 sobre `17f4d84`**, requisito a requisito, para os doze
  `MODIFIED` dos dois deltas contra `openspec/specs/` (linhas da spec viva que somem
  do delta / linhas acrescentadas):

  ```
  mcp-server-catalog
    Cadastro de servidor MCP                                   -2  +39
    Listagem de servidores MCP                                 -1   +3
    Consulta de servidor MCP por id                            -1   +8
    Atualização de servidor MCP                                -5 +108
    Teste de configuração de servidor MCP não salva            -0  +14
    Teste de conexão de servidor MCP salvo                     -0  +15
    Descoberta de tools de um servidor MCP cadastrado          -0  +13
    Formato de fio do tipo de autenticação e do nome do header -4  +23
    Validação do tipo de autenticação por nome de membro       -2   +2
    Envio da credencial conforme o tipo … de apps/api          -1  +28
  mcp-tool-execution
    Degradação por servidor MCP inacessível …                  -4  +43
    Autenticação da conexão MCP na execução                    -5  +38
  ```

  Toda linha que some é reescrita para incluir o tipo OAuth (a lista de tipos, a
  frase do `None`, o fim de parágrafo), e nenhuma regra do S1 nem do S2 sai; em
  "Atualização de servidor MCP", são as mesmas 5 trocadas e 108 acrescentadas do
  registro acima. Os requisitos que o S2 criou ("Resultado de conexão sem conteúdo da
  resposta do servidor MCP", "Destino e redirect…", "Log da falha de conexão MCP…")
  não são `MODIFIED` aqui e ficam como estão. `openspec validate --strict` passa.
- [x] 0.7 [docs] D16-a fechada pelo dono em 25/11/2026 sem decisão nesta change:
  a política de redirect é da correção do S2 (#320), e esta change a herda.
- [x] 0.8 [apps/api, apps/workers] **Correção do achado S2 mesclada** em `main`
  (#320, advisory GHSA-3j3v-pm5v-5jqv), depois da 0.5. Ao marcar, rever o que o D13
  lista em "O que esta change herda da correção do S2" (texto de
  `AccessTokenRejected`, `McpOAuthBearerHandler`, cenários e guarda de redirect, a
  guarda de destino da URL de token), corrigir o design (convenção 9) e, se mudar
  texto de tela, pedir nova versão do protótipo.
  **Cumprida em 30/11/2026:** PR #323, commit do merge `17f4d84` (commit da change
  `e364d75`). `git diff e364d75 17f4d84 -- openspec/specs` vazio: a revisão do D13
  feita sobre `e364d75` vale. Os textos que mudaram tela foram decididos pelo dono
  (D8, D12) e entraram no protótipo `1796010478-7690` (0.10). A branch foi trazida a
  `17f4d84` por fast-forward, com os artefatos (não rastreados) intactos.
- [x] 0.9 [docs] Protótipo `1795581104-4050`, aprovado pelo dono em 25/11/2026,
  copiado sem edição para `design/`, com os sha256 conferidos contra os informados
  (`Main.dc.html` `3c8cd2ff…`, `Erros.dc.html` `100d87f3…`, `Testes.dc.html`
  `963484f1…`, `Detalhe.dc.html` `0022b1e9…`, `canvas.json` `9c16239a…`; completos em
  `design/PROTOTIPO.md`). Conferência frase a frase sem divergência. **Substituída**
  pela versão da 0.10.
- [x] 0.10 [docs] Protótipo `1796010478-7690`, aprovado pelo dono em 30/11/2026
  com os textos das decisões sobre a revisão contra o S2 (D8, D12), copiado sem
  edição para `design/`, com os sha256 conferidos contra os informados
  (`Main.dc.html` `7cb334f4…`, `Erros.dc.html` `100d87f3…`, `Testes.dc.html`
  `6ddca9ad…`, `Detalhe.dc.html` `0022b1e9…`, `canvas.json` `1ff3064d…`; completos em
  `design/PROTOTIPO.md`). Conferência frase a frase e linha de detalhe contra a
  `message` real sem divergência (`design.md`, "Divergências do protótipo").
  **Substituída** pela versão da 0.12.
- [x] 0.11 [apps/api, apps/frontend] **Regra da `Url` por papel mesclada** em `main`
  (#324, change `mcp-url-credencial-por-papel`), decisão do dono de 30/11/2026: ela
  muda o requisito "Atualização de servidor MCP" e a regra que a D-1 segue (D6). Ao
  marcar: registrar o commit do merge; refazer a cópia de "Atualização de servidor
  MCP" no delta `mcp-server-catalog` sobre a spec viva, pelo critério da 0.6;
  reescrever a D-1 (Url do servidor, URL de token e client id) pela regra por papel;
  e pedir ao dono a nova versão do protótipo desta change, que a regra altera
  (aviso composto e "Testar conexão" na edição).
  **Andamento em 30/11/2026:** a D-1 foi reescrita (D6, proposta), o delta refeito
  sobre o commit local da #324 (`b008a7a`, 0.6) e o briefing do protótipo escrito
  (`design/BRIEFING-PROTOTIPO.md`).
  **Cumprida em 30/11/2026:** PR #325, commit do merge `960cbe0` (commit da change
  `b008a7a`). A branch desta change foi trazida a `960cbe0` por fast-forward, com os
  artefatos (não rastreados) intactos. A D-1 por papel, o evento de log, a mensagem
  do 400 e os textos da tela foram aprovados pelo dono; o protótipo é o da 0.12; a
  cópia do requisito foi reconferida na 0.6. É também o aviso da tarefa 8.3 da change
  arquivada `2026-11-30-mcp-url-credencial-por-papel`.

- [x] 0.12 [docs] Protótipo `1796015944-5763`, aprovado pelo dono em 30/11/2026 com a
  edição por papel da D-1 (D6), copiado sem edição para `design/`, com os sha256
  conferidos contra os informados (`Main.dc.html` `55efc475…`, `Erros.dc.html`
  `70f274fc…`, `Testes.dc.html` `6ddca9ad…`, `Detalhe.dc.html` `0022b1e9…`,
  `canvas.json` `7222f471…`; completos em `design/PROTOTIPO.md`). A leitura informou a
  versão `1796015983-04ff`, com os mesmos cinco sha256. Conferência frase a frase sem
  divergência (`design.md`, "Divergências do protótipo").

## 1. Verificações que a implementação reconfere antes de codificar

- [x] 1.1 [apps/workers] Reler `McpToolSet.DisposeAsync` e confirmar que o
  descarte do `HttpClientTransport` com `ownsHttpClient: true` descarta o
  `HttpClient` por servidor e, com ele, só o embrulho (V2 mediu o embrulho com
  `disposeHandler: true` sobre o handler do factory). Registrar aqui o resultado.
  **Feita em 30/11/2026** (programa descartável fora do repositório, SDK
  `ModelContextProtocol.Core` 2.0.0, `Microsoft.Extensions.Http` 10.0.10):
  `McpToolSet.DisposeAsync` descarta o cliente e o transporte de cada conexão; com
  `ownsHttpClient: true`, `HttpClientTransport.DisposeAsync` descarta o `HttpClient`
  e o embrulho (`DelegatingHandler`), e **não** o handler primário: o que o
  `IHttpMessageHandlerFactory.CreateHandler` devolve é um
  `LifetimeTrackingHttpMessageHandler`, e o client nomeado continuou enviando depois
  do descarte. Confere com o V2.
- [x] 1.2 [apps/api] Confirmar, com um teste descartável fora do repositório, que
  o `JsonStringEnumConverter<McpOAuthClientAuthMethod>` grava o nome do membro, e
  que `[JsonPropertyName("oauthTokenUrl")]` vence a política camelCase do
  `apps/api` (V2 mediu a política gerando `oAuthTokenUrl`).
  **Feita em 30/11/2026:** com `JsonSerializerDefaults.Web` (camelCase) e o conversor,
  o registro serializa `{"oauthTokenUrl":"…","oauthClientAuthMethod":"ClientSecretPost"}`:
  o nome do membro, e o `JsonPropertyName` vence a política. Confere com o D1.
- [x] 1.3 [apps/workers] Confirmar no decompilado do SDK que o `Content` da
  requisição POST é reenviável (é o que a repetição do D11 usa; o spike reenviou
  com sucesso, mas não identificou o tipo do `HttpContent`). Se não for, a
  repetição copia o corpo antes do envio, e o D11 é corrigido (convenção 9).
  **Feita em 30/11/2026, por medição em vez de decompilação:** o `Content` do POST do
  SDK 2.0.0 é `System.Net.Http.Json.JsonContent`, que serializa o valor a cada
  leitura; lido duas vezes no handler, deu o mesmo corpo (249 bytes), e uma mensagem
  nova com o mesmo `Content` foi enviada de novo ao handler primário. O D11 não muda.
  O GET da sessão não tem `Content`.

## 2. apps/api — domínio, mapeamento e migração

- [x] 2.1 [apps/api] Membro `OAuthClientCredentials` em `McpServerAuthType`, com o
  comentário de contrato (D1), e o enum novo `McpOAuthClientAuthMethod {
  ClientSecretBasic, ClientSecretPost }` com `JsonStringEnumConverter`.
- [x] 2.2 [apps/api] `McpServer`: propriedades `OAuthTokenUrl`, `OAuthClientId`,
  `OAuthScope`, `OAuthClientAuthMethod`, `OAuthAudience` e `OAuthSendResource`,
  nulas fora do tipo novo no construtor e em `UpdateDetails`; no tipo novo,
  método e envio do `resource` sempre gravados (defaults `ClientSecretBasic` e
  `true`, D4). Com o tipo mantido `OAuthClientCredentials`, `UpdateDetails`
  compara os três campos do D6 (a `Url` do servidor MCP, a URL de token e o client
  id) pela comparação que o código já usa para a `Url`: `McpServer.UrlChanged`,
  ordinal sobre `McpUrlRules.TrimEdges` de `libs/OutboundDestinations` (a lista
  `McpUrlRules.EdgeSpaceCharacters`) nos dois lados. Com algum mudado e
  `keepCredentialWhenUrlChanges` falso, limpa `EncryptedCredential` e devolve
  `UrlChanged`; com o parâmetro verdadeiro (a `UrlChangeCredentialPolicy.Keep` da
  #324), mantém e devolve `UrlChangedKept` (D6, D-1).
- [x] 2.3 [apps/api] `AppDbContext`: seis colunas (`OAuthSendResource` `boolean`),
  `OAuthClientAuthMethod` com `HasConversion<string>()`.
- [x] 2.4 [apps/api] Migração `<ts>_AddMcpServerOAuthClientCredentials`. Conferir
  que o arquivo gerado tem só os seis `AddColumn`/`DropColumn`.
  **Feita:** `20261130062027_AddMcpServerOAuthClientCredentials`, com exatamente seis
  `AddColumn` e seis `DropColumn` (`dotnet ef migrations add`, ferramenta 10.0.10).
- [x] 2.5 [apps/api] Teste `McpServerOAuthMigrationTests`: linha gravada antes da
  migração lê os seis campos nulos (molde: `McpServerAuthHeaderNameMigrationTests`,
  `MigrationPostgresCollection`).

## 3. apps/api — validação, requests, response e handlers

- [x] 3.1 [apps/api] `McpOAuthRules`: regras do D7, cada uma devolvendo a
  mensagem da tabela do D7 (as do protótipo aprovado), sem o valor do secret; a revalidação da linha salva (URL de token, client id e
  método) numa função separada, usada pelo tester.
- [x] 3.2 [apps/api] Requests (`Create`, `Update`, `TestMcpServerConfig`) e
  `McpServerResponse` com os seis campos e `[JsonPropertyName]` explícito (D1).
  Campos como últimos parâmetros opcionais, para os testes existentes compilarem
  sem edição (precedente da #160).
- [x] 3.3 [apps/api] `McpServerEndpoints`: `ValidateAuthentication` aplica
  `McpOAuthRules` com o tipo novo nos três pontos de entrada; o teste não salvo
  exige credencial com o tipo novo. Campos OAuth com outro tipo são ignorados.
- [x] 3.4 [apps/api] Commands e handlers de create, update e teste não salvo
  levam a configuração OAuth. O update produz o 400 pelo caminho
  `CredentialMissing` que já existe (D6), também quando muda a `Url` do servidor
  MCP (D-1), com o `UrlChanged` da correção do S1, para quem não é Admin. Com a
  `UrlChangeCredentialPolicy.Keep` da #324, o ramo OAuth do `UpdateDetails` mantém o
  secret nos três campos e devolve `UrlChangedKept`; o handler escreve o evento
  `McpServerOAuthTargetChangedSecretKept` (D-1) depois do `SaveChanges`. A mensagem do
  400 do tipo OAuth é a única da D-1.
- [x] 3.5 [apps/api] Testes `McpOAuthValidationTests`: todos os cenários de
  "Validação da configuração OAuth client credentials", com o texto bruto da
  resposta conferido contra o secret nos de credencial e userinfo.
- [x] 3.6 [apps/api] Testes `McpServerOAuthEndpointsTests`: criação (com e sem
  scope, sem credencial, campos com outro tipo), consulta, listagem, formato de
  fio **pelo texto bruto** do JSON e da coluna (D1), e as transições do D6, cada
  rejeição afirmando também o registro persistido intacto, inclusive os pares da
  D-1 (URL mudou: host, porta, caminho, caixa do host e porta padrão explícita;
  URL igual com espaço nas pontas: mantém). Os casos por papel com usuários reais,
  como na #324 (usuário gravado e token do emissor para o `sub` dele): Admin mantém
  nos três campos, Operador recusado, Admin rebaixado recusado, token sem usuário
  recusado, e a linha de log campo a campo, com as sentinelas no caminho e na query.
  E a contagem de linhas: num servidor OAuth, a troca mantida (inclusive só da `Url`)
  escreve exatamente uma linha, a do `McpServerOAuthTargetChangedSecretKept`, e nenhuma
  `McpServerUrlChangedCredentialKept`; os testes da #324 (`BearerToken`,
  `CustomHeader`) continuam verdes sem edição.

- [x] 3.7 [apps/api] Gravado como comparado (fechamento, Parte 2, item 2): conferir o
  que é gravado em `OAuthClientId`, `OAuthScope`, `OAuthAudience` e `OAuthTokenUrl`
  contra a comparação do D6, pelo texto bruto da coluna.
  **Feita em 30/11/2026:** o client id, o escopo e a audiência com espaço nas pontas
  (inclusive tab e NBSP) são recusados com 400 no campo, no cadastro e na edição pelo
  Admin, e a coluna fica com o valor de antes; a URL de token é gravada aparada pela
  lista da lib (`AValueWithEdgeSpaces_IsRefused_AndTheColumnKeepsTheTrimmedValue`,
  `TheTokenUrl_IsWrittenTrimmed_OnCreateAndUpdate`). Nada mudou no código; o D7
  registra o que cada campo faz.

## 4. apps/api — cliente do endpoint de token

- [x] 4.1 [apps/api] `McpOAuthResource`: `resource` canônico da URL do MCP (D3),
  com teste unitário de caixa, porta, query e fragmento; o cliente de token só o
  envia com `OAuthSendResource` `true`.
- [x] 4.2 [apps/api] `McpOAuthRedaction`: substituição do access token por
  `[redigido]` (D10), com teste unitário. Sem substituição do secret nem filtro
  `NQSCHAR`: a `error_description` não sai (D8, decisão do dono de 30/11/2026).
- [x] 4.3 [apps/api] `McpOAuthTokenClient` e `McpOAuthTokenResult`: pedido (com
  `audience` e `resource` condicionais) e leitura da resposta pelo D8, com a
  classificação em seis motivos (D12), a tabela de `expires_in` (sem teto, string
  de dígitos aceita, fora de 1 a `2^31 - 1` recusado) e a frase do `resource`
  ("Se o servidor de autorização não aceita o parâmetro resource, desligue o envio
  dele.") nos dois sinais do D3. O comentário aponta a cópia de `apps/workers` (D14).
  Mais, pelas decisões do dono de 30/11/2026:
  - a `DestinationBlockedException` reconhecida por `FindIn` **antes** da
    classificação de rede, devolvida como `TokenEndpointBlocked` com o texto fixo,
    sem lançar (D12);
  - o `error` exibido só da lista registrada (os seis da RFC 6749 §5.2 e o
    `invalid_target`), como constante; a `error_description` lida só para a frase do
    `resource`, nunca na descrição (D8);
  - a `<causa>` de rede a partir das constantes de `McpFailureClassification` (D12).
- [x] 4.4 [apps/api] `Program.cs`: client nomeado `McpOAuthToken` com o handler do
  `GuardedConnect.CreateHandler` de `libs/OutboundDestinations` (guarda de destino,
  `UseProxy = false`, `AllowAutoRedirect = false`), as opções `Mcp:Destinations:*`,
  `ConnectTimeout = 5 s` e `Timeout` infinito (D8, herdado do S2).
- [x] 4.5 [apps/api] `FakeOAuthTokenEndpointHandler` em `Support/`: registra cada
  pedido (método, URL, headers, corpo decodificado, e o Basic **decodificado
  como um servidor faria**), responde por cenário, conta pedidos e pode segurar a
  resposta.
- [x] 4.6 [apps/api] Testes `McpOAuthTokenClientTests`: todos os cenários de
  "Pedido de token ao endpoint configurado", "Cliente HTTP… sem redirect e com
  prazo total" (o 307 e o prazo, com `FakeTimeProvider` onde couber) e "Leitura e
  classificação da resposta". Os pares com/sem: com e sem `scope`, com e sem
  `audience`, `resource` ligado e desligado, com e sem `expires_in`, Basic e post,
  `invalid_client` e `invalid_scope`, a frase do `resource` com e sem os sinais,
  `error` dentro e fora da lista registrada, `error_description` com sentinela e com
  o secret (ausentes da descrição), e a causa de rede por categoria (DNS, conexão,
  TLS, outra), comparada com a constante do S2.

## 5. apps/api — teste de conexão, descoberta e vínculo

- [x] 5.1 [apps/api] `McpAuthConfiguration` (record) e a assinatura nova de
  `IMcpConnectionTester`. Atualizar os chamadores: os dois handlers salvos, o
  não salvo e `ReplaceAgentMcpServersCommandHandler`.
- [x] 5.2 [apps/api] `McpConnectionTester`, com o tipo novo:
  - revalida a linha (D7) e devolve `Unknown`, com a mensagem do D7, sem pedir
    nada;
  - pede o token, e na falha devolve o motivo do D12 sem conectar;
  - monta o transporte com `Authorization: Bearer <token>` em
    `AdditionalHeaders` (D5);
  - mapeia 401/403 para `AccessTokenRejected`;
  - substitui o token em toda `exception.Message` que vai para a resposta (D10).

  Os outros tipos não mudam.
- [x] 5.3 [apps/api] `McpConnectionTestFailureReason`: os seis membros (D12), com
  as mensagens da tabela do D12: "O destino da URL de token não é permitido nesta
  instalação. Nenhuma requisição foi feita." em `TokenEndpointBlocked`, e terminando
  em "Nenhuma requisição foi feita ao servidor MCP." nas outras quatro falhas do
  token.
- [x] 5.4 [apps/api] `FakeMcpServerHttpMessageHandler`: Bearer exigido
  configurável, registro dos headers recebidos, e resposta de erro com corpo
  programável (para o eco do token).
  **Já existia** na `main` (`RequiredBearerToken`, `ReceivedHeaders`, `RespondWith`, das changes
  anteriores); nenhuma mudança no arquivo.
- [x] 5.5 [apps/api] Testes `McpServerOAuthConnectionTests`:
  - teste não salvo e re-teste com sucesso, conferindo o que o endpoint de token
    recebeu;
  - descoberta de tools;
  - `PUT /agents/{id}/mcp-servers` com falha do token (502 sem o secret);
  - os seis motivos, "URL de token bloqueada no teste de conexão" (pelo handler de
    produção, sem `DestinationBlocked` no texto bruto), "Limite de emissão no teste
    de conexão" (429) e
    `HostUnreachable` com token obtido;
  - `CredentialDecryptionFailed` sem pedido de token;
  - linha gravada por SQL com URL `http`, sem pedido;
  - "Dois re-testes, dois pedidos" e "Falha seguida de correção não espera";
  - token ecoado no 500 do servidor MCP, ausente do texto bruto;
  - o secret ausente de toda requisição ao servidor MCP.
- [x] 5.6 [apps/api] `McpConnectionTesterListToolsTests`: só a assinatura nova,
  sem tocar asserção.
  **Feita**, e também no `McpConnectionTesterDnsTests` (construtor e chamada); nenhuma asserção
  mudou (`design.md`, "Divergências da implementação", 6).
- [x] 5.7 [apps/api] D16: teste com o handler primário do registro de produção
  (client `McpConnectionTester`) e um servidor MCP local que responde 307 para outro
  host: o resultado é `RedirectRefused`, e o outro host não recebe nenhuma requisição
  ("Redirect do servidor MCP não leva o token, em apps/api").
- [x] 5.8 [apps/api] A URL de token pela guarda: com um nome que resolve para
  `169.254.169.254`, o resultado é `TokenEndpointBlocked`, com o texto fixo do D12, e o
  endpoint não recebe nada
  ("URL de token com destino recusado não recebe o secret"). A URL de token gravada aparada, no cadastro e na edição
  ("URL de token com espaço Unicode nas pontas é gravada aparada e mantém o secret").

**Medido ao fim dos grupos 2 a 5 (30/11/2026):** `dotnet test apps/api/tests/Buteco.Api.Tests --filter
'FullyQualifiedName~McpOAuth|FullyQualifiedName~McpServer|FullyQualifiedName~McpConnection|FullyQualifiedName~HttpClientHeaderRedaction|FullyQualifiedName~AgentMcpBinding'`:
266/266, entre eles os 93 casos novos (`McpOAuthTokenClientTests`, `McpOAuthValidationTests`,
`McpServerOAuthEndpointsTests`, `McpServerOAuthConnectionTests`, `McpServerOAuthDestinationTests`,
`McpServerOAuthMigrationTests` e o caso novo de `HttpClientHeaderRedactionTests`). A suíte inteira
fica para o grupo 12.

## 6. apps/workers — espelho e migração

- [x] 6.1 [apps/workers] Membro `OAuthClientCredentials` no enum espelho, enum
  `McpOAuthClientAuthMethod` espelho, e as seis propriedades no `McpServer`
  espelho. `OAuthClientAuthMethod` lido com conversor tolerante: valor
  desconhecido vira `null`, no molde de `ParseKnownAuthType`, para a revalidação
  do D7 excluir o servidor em vez de lançar.
- [x] 6.2 [apps/workers] `AppDbContext` e a migração espelho (nunca aplicada em
  runtime; comentário como o da #160). Conferir que o arquivo gerado tem só as
  seis colunas.

## 7. apps/workers — cliente de token, cache e prazos

  **Feita:** `20261130062311_AddMcpServerOAuthClientCredentials`, com seis `AddColumn` e seis
  `DropColumn` e o comentário de espelho nunca aplicado.
- [x] 7.1 [apps/workers] `McpOAuthResource`, `McpOAuthRedaction` e
  `McpOAuthTokenClient`: cópias de `apps/api`, com o comentário que aponta a
  outra cópia (D14), e os testes unitários equivalentes aos de 4.1, 4.2 e 4.6.
- [x] 7.2 [apps/workers] `McpOAuthTokenSchedule` (margem `min(60 s, validade/2)`,
  espera de 10 s, prazo de 5 s; validade sem teto, D8) e `McpOAuthTokenException` (deriva de
  `HttpRequestException`, carrega o motivo).
- [x] 7.3 [apps/workers] `McpOAuthTokenCache` (D9): uma entrada por `McpServer.Id`
  com a impressão da configuração; `SemaphoreSlim` por servidor com reconferência;
  espera por servidor e impressão; `Invalidate(serverId, token)` que só descarta
  se o token ainda for o da entrada; token sem `expires_in` devolvido sem entrar
  no cache.
- [x] 7.4 [apps/workers] `McpTransportFactory.AddHttpClient` registra também o
  client `McpOAuthToken` com o handler do `GuardedConnect.CreateHandler`, as opções
  `Mcp:Destinations:*`, `OutboundConnectTimeout.Value` e `Timeout` infinito (D8,
  herdado do S2).
- [x] 7.5 [apps/workers] `FakeOAuthTokenEndpointHandler` em `Mcp/Support/`
  (cópia do de `apps/api`).
- [x] 7.6 [apps/workers] Testes `McpOAuthTokenCacheTests`, com `FakeTimeProvider`:
  todos os cenários de "Token em cache por servidor", "Pedido único de token por
  servidor sob concorrência" (o de dez segura a resposta até as dez estarem
  esperando, e o de dois servidores afirma que o segundo responde enquanto o
  primeiro está preso) e "Espera depois de falha".

## 8. apps/workers — handler, transporte e resolução

- [x] 8.1 [apps/workers] `McpOAuthBearerHandler` (D5, D11):
  - token do cache a cada requisição, posto por `AuthenticationHeaderValue`;
  - o token sem `expires_in` guardado só no próprio handler, até o primeiro 401;
  - num 401 com token de cache ou guardado na sessão, `Invalidate` (ou descarte do
    guardado) e uma repetição com mensagem nova, para a URI da própria requisição
    (D11; a captura antes do envio deixou de ter caso sem redirect, D16);
  - num 401 com token recém-obtido, `Invalidate` sem repetição;
  - num 403, `Invalidate` (ou descarte do guardado) sem repetição.
- [x] 8.2 [apps/workers] `McpTransportFactory.BuildTransport`: com o tipo novo,
  `HttpClient` próprio sobre `IHttpMessageHandlerFactory.CreateHandler(HttpClientName)`
  com o handler, `ownsHttpClient: true` e `AdditionalHeaders` sem `Authorization`.
  Os outros tipos não mudam. Substituir o comentário de duplicação do D6 da #160
  pelo resultado do D14.
- [x] 8.3 [apps/workers] `McpToolSetResolver`:
  - revalidação do D7 fora do `try`, com `Warning` e sem pedido;
  - no `try` por servidor, decifragem, transporte e `CreateAsync`, com o pedido
    de token acontecendo na primeira requisição;
  - para o tipo novo, log com tipo da exceção, `StatusCode`, motivo, host da URL
    de token e mensagem redigida, **sem** passar a exceção ao logger (D10), e sem o
    endereço resolvido nem a `error_description`; a URL de token recusada pela
    guarda sai com `TokenEndpointBlocked` (D12).

  Conferir pela convenção 4 que nenhuma chamada capaz de falhar ficou fora do
  `try`.
- [x] 8.4 [apps/workers] `Program.cs`: `McpOAuthTokenCache` e
  `McpOAuthTokenSchedule` singletons; `McpTransportFactory` passa a receber
  `IHttpMessageHandlerFactory` e o cache.
- [x] 8.5 [apps/workers] `FakeMcpServerHttpMessageHandler`: Bearer exigido
  configurável, 401 e 403 programáveis por método JSON-RPC, contagem de
  requisições por método, corpo de erro programável.
  **Feita** com `Authorize` (por método e Bearer, valendo também para o GET do stream e o DELETE da
  sessão) e `BearersReceivedBy`. Medido no caminho: sem o `Authorize` no GET, o fallback do SDK para
  o transporte SSE recebia 202 e a conexão esperava 30 s; um servidor real que recusa o token
  recusa o GET, e com isso o caso sai em milissegundos.
- [x] 8.6 [apps/workers] Testes `McpOAuthBearerHandlerTests`: "Cada servidor
  recebe o próprio token" (paralelo), "Token renovado no meio de uma execução"
  (`FakeTimeProvider` avançando entre `tools/list` e `tools/call`), "Token sem
  expires_in vale até o primeiro 401 da sessão", e os quatro cenários de 401 e
  403.
- [x] 8.7 [apps/workers] `McpToolSetResolverTests`:
  - "Falha ao obter o token degrada apenas aquele servidor";
  - "Endpoint de token sem resposta degrada no prazo";
  - "Configuração OAuth inválida no banco degrada sem pedir token";
  - "URL de token bloqueada degrada com o motivo próprio";
  - "Falha do token na resolução não loga o secret" (com a sentinela da
    `error_description`);
  - "Token ecoado pelo servidor MCP não chega ao log".

  Todos capturam as linhas reais do logger.
  **Feita** numa classe nova, `McpToolSetResolverOAuthTests`, com o mesmo fixture, mais o caso "URL
  de token bloqueada degrada com o motivo próprio" (guarda de produção e DNS de teste) e o eco do
  token no log. O `McpToolSetResolverTests` existente não muda.
- [x] 8.9 [apps/workers] D16: teste com o handler primário de
  `McpTransportFactory.AddHttpClient` embrulhado pelo `McpOAuthBearerHandler`: "Redirect
  do servidor MCP não leva o token, em apps/workers" (o servidor sai do conjunto, e o
  outro host não recebe nada).
- [x] 8.8 [apps/workers] `McpToolExecutionEndToEndTests`: "Execução com OAuth chama
  a tool com o token obtido", até `completed`, com o secret ausente de toda
  requisição ao servidor MCP.

**Medido ao fim dos grupos 6 a 8 (30/11/2026):** `McpOAuthTokenClientTests` 19/19,
`McpOAuthTokenCacheTests` e `McpOAuthBearerHandlerTests` 20/20, `McpToolSetResolverOAuthTests` 8/8,
`McpToolExecutionEndToEndTests` 7/7 (com o caso novo). A suíte inteira fica para o grupo 12.

- [x] 8.10 [apps/workers] Repetição recusada (fechamento, Parte 2, item 1): depois da
  repetição do 401, um 401 ou 403 descarta o token usado nela, sem segunda repetição
  (D11, cenário "Repetição recusada descarta o token novo e não repete de novo").
  **Feita em 30/11/2026:** `McpOAuthBearerHandler` e o caso de unidade
  `ARefusedRetry_DiscardsTheNewToken_AndDoesNotRepeatAgain` (401 e 403): duas
  requisições ao servidor, a recusa segue para o SDK, e a requisição seguinte sai com
  outro token, pedido ao endpoint nesse momento.

## 9. tests/ — acordo api ↔ workers

- [x] 9.1 [tests] `CrossAppFakeOAuthTokenEndpoint`: decodifica o Basic e o
  formulário como um servidor faria, confere `client_id`, secret, `scope` e
  `resource`, e emite um token gerado por pedido.
- [x] 9.2 [tests] `CrossAppFakeMcpServerHandler`: exige o Bearer emitido pelo fake
  de token.
- [x] 9.3 [tests] `McpServerCrossAppCompatibilityTests`: "Todo tipo gravado pelo
  apps/api é conhecido pelo apps/workers" passa a cobrir `OAuthClientCredentials`
  com os campos OAuth comparados por valor e o método por nome; e "Linha OAuth
  gravada pelo apps/api é lida e usada pelo apps/workers", com a linha gravada
  pelo `AppDbContext` e pela cifra de `apps/api` e resolvida pelo
  `McpToolSetResolver` real com a cifra de `apps/workers` (convenção 11).

**Medido ao fim do grupo 9 (30/11/2026):** `tests/CrossAppTaskStoreCompatibility.Tests` 10/10 (os 8
de antes e os dois casos novos de OAuth). O caso que percorre todos os tipos não mudou: ele já
cobre o nome `OAuthClientCredentials` pelo laço do enum.

## 10. Guardas de composição

- [x] 10.1 [apps/api] `HttpClientHeaderRedactionTests`: o client `McpOAuthToken`
  resolvido do `WebApplicationFactory` tem `ShouldRedactHeaderValue("Authorization")`
  igual a `true`.
- [x] 10.2 [apps/workers] O mesmo sobre `McpTransportFactory.AddHttpClient`.
- [x] 10.3 [apps/api] O handler primário do client `McpOAuthToken` no
  `WebApplicationFactory` é `SocketsHttpHandler` com `AllowAutoRedirect == false`,
  `UseProxy == false`, o `ConnectCallback` da guarda e `ConnectTimeout` de 5 s ("O
  registro de produção não segue redirect").
- [x] 10.4 [apps/workers] O mesmo sobre `McpTransportFactory.AddHttpClient`, e o
  `HttpClient` por servidor do tipo novo continua aplicando o `ConnectTimeout` de
  5 s ("O prazo vale para o registro usado em produção", spec
  `workers-outbound-connect-timeout`).

## 11. Documentação

- [x] 11.1 [docs] `01-ARQUITETURA_E_CONVENCOES.md`, modelo de domínio do
  `McpServer`: o tipo novo, as seis colunas, o secret em `EncryptedCredential`
  e a regra do D6.
- [x] 11.2 [docs] `docs/configuration.md`: nenhuma variável nova. Registrar que o
  secret do tipo novo usa `Mcp:CredentialEncryptionKey`, e que os prazos são
  constantes.
- [x] 11.3 [docs] `docs/deployment.md`: ordem de deploy e rollback do D15
  (converter os servidores do tipo novo antes de voltar o `apps/api`).
- [x] 11.4 [docs] `CHANGELOG.md`, `[Unreleased]`: o tipo novo, os seis motivos de
  falha (contrato com o frontend, janela até a #310), e a regra de secret na
  edição.

## 12. Regressão e suítes

- [x] 12.1 [apps/api] Testes de `BearerToken` e `CustomHeader` existentes verdes
  **sem edição de asserção**. Se algum precisar mudar de asserção, é regressão a
  investigar, não ajuste.
- [x] 12.2 [apps/api] Suíte completa de `apps/api`, com o número medido (nunca de
  memória).
- [x] 12.3 [apps/workers] Suíte completa de `apps/workers` e a de
  `tests/CrossAppTaskStoreCompatibility.Tests`, uma de cada vez, com o número
  medido.
- [x] 12.4 [apps/frontend] Suíte do frontend verde e sem mudança de arquivo (a
  união de motivos no frontend não muda nesta change; D13).
- [x] 12.5 [todos] `openspec validate mcp-autenticacao-oauth-client-credentials
  --strict`.

**Medido no grupo 12 (30/11/2026)**, uma suíte de cada vez, com `dotnet test <projeto>`: `apps/api` 2124
(2123 aprovados, 1 ignorado; linha de base 2015); `apps/workers` 482 de 482 (linha de base 432, com as 17 falhas
de infraestrutura da `AgentDelegationExecutionTests`); `tests/CrossAppTaskStoreCompatibility.Tests` 10 de 10
(linha de base 8). `npx vitest run` em `apps/frontend`: 208 arquivos, 2865 testes, como na linha de base, e
`git status` sem arquivo de `apps/frontend`. `python3 -B -m unittest discover -s scripts/tests`: as mesmas 11
falhas da linha de base (#326, conserto no PR #328). Nos testes existentes, só mudanças de assinatura e do fake;
nenhuma asserção. `openspec validate --strict` passa.

**Medido no fechamento (30/11/2026, sobre `48d0a5b`):** `apps/api` 2133 (2132 aprovados,
1 ignorado); `apps/workers` 484 de 484; cross-app 10 de 10; `apps/frontend` 2865 de 2865 em
208 arquivos, sem arquivo alterado; `scripts/tests` 12 de 12 (com o #328 na `main`).
`git diff --stat origin/main -- apps/frontend scripts libs` vazio.

## 13. Demonstração de que cada guarda reprova (convenção 15)

Para cada linha da tabela "Demonstração de que cada guarda reprova" do
`design.md`: reintroduzir o defeito, rodar o guarda, registrar aqui se reprovou,
com a mensagem, e **no componente indicado**. Só depois manter a correção.

- [x] 13.1 [apps/workers] Pedido único: sem o `SemaphoreSlim`, e com semáforo
  global no lugar do por servidor.
  **Demonstrado (30/11/2026):** `13.1a`: reprova `TenSimultaneousExecutions_OneRequest` com "Assert.Equal() Failure: Values differ"; `13.1b`: reprova `TwoServers_DoNotWaitForEachOther` com "System.TimeoutException : The operation has timed out.". Restaurado, sem defeito no `git diff`.
- [x] 13.2 [apps/api, apps/workers] Redirect: `AllowAutoRedirect` default no
  registro.
  **Demonstrado (30/11/2026):** `13.2-api`: reprova `TheTokenClientsPrimaryHandler_HasTheGuard_NoProxy_NoRedirect_AndTheConnectTimeout` com "Assert.False() Failure"; `13.2-wrk`: reprova `TheTokenClient_InTheProductionRegistration_HasTheGuard_NoProxy_NoRedirect_TheTimeout_AndRedaction` com "Assert.False() Failure". Restaurado, sem defeito no `git diff`.
- [x] 13.3 [apps/api, apps/workers] Prazo: sem o `CancelAfter`.
  **Demonstrado (30/11/2026):** `13.3-api`: reprova `AnEndpointThatNeverAnswers_FailsAtTheDeadline` com "System.TimeoutException : The operation has timed out."; `13.3-wrk`: reprova `AnEndpointThatNeverAnswers_FailsAtTheDeadline` com "Assert.Throws() Failure: Exception type was not an exact match". Restaurado, sem defeito no `git diff`.
- [x] 13.4 [apps/api, apps/workers] Basic: Base64 do id e do secret crus.
  **Demonstrado (30/11/2026):** `13.4-api`: reprova `Basic_WithSpecialCharacters_ArrivesIntact_AndTheBodyHasNoCredentials` com "Assert.Equal() Failure: Strings differ"; `13.4-wrk`: reprova `Basic_WithSpecialCharacters_ArrivesIntact` com "Assert.Equal() Failure: Strings differ". Restaurado, sem defeito no `git diff`.
- [x] 13.5 [apps/api, apps/workers] `error_description` fora da saída: pô-la na
  descrição e no log; o `McpOAuthTokenClient` (a sentinela na mensagem) e o
  `McpToolSetResolver` (a sentinela na linha de log) reprovam.
  **Demonstrado (30/11/2026):** `13.5-api`: reprova `TheDescription_NeverAppears_EvenWithTheSecret` com "Assert.DoesNotContain() Failure: Sub-string found"; `13.5-wrk`: reprova `ATokenFailure_DegradesOnlyThatServer_WithAWarningWithoutTheSecret` com "Assert.All() Failure: 1 out of 1 items in the collection did not pass.". A primeira rodada do lado do `apps/api` passou: o teste só cobria `invalid_client`, cuja mensagem não passa pela linha mutada. Virou `Theory` com `invalid_scope`, e com isso reprova. Restaurado, sem defeito no `git diff`.
- [x] 13.22 [apps/api, apps/workers] `error` só da lista: exibir todo `error`
  recebido; o `McpOAuthTokenClient` reprova com `sentinela_fora_da_lista` na mensagem.
  **Demonstrado (30/11/2026):** `13.22`: reprova `AnErrorOutsideTheRegisteredList_IsNotShown` com "Assert.Equal() Failure: Strings differ". Restaurado, sem defeito no `git diff`.
- [x] 13.23 [apps/api, apps/workers] URL de token bloqueada com motivo próprio:
  deixar a `DestinationBlockedException` escapar do cliente de token; o teste de
  `McpConnectionTester` pelo handler de produção reprova com `DestinationBlocked`, e o
  `McpToolSetResolver`, com `DestinationBlocked` no log. Também checar rede antes da
  guarda: o mesmo teste reprova com `TokenEndpointUnavailable`.
  **Demonstrado (30/11/2026):** `13.23-api-escapa`: reprova `ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent` com "System.Text.Json.JsonException : 'S' is an invalid start of a value. Path: $ | LineNumber:"; `13.23-api-rede`: reprova `ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent` com "Assert.Equal() Failure: Values differ"; `13.23-wrk-escapa`: reprova `ABlockedTokenUrl_DegradesWithItsOwnReason` com "Assert.Contains() Failure: Sub-string not found". Restaurado, sem defeito no `git diff`.
- [x] 13.24 [apps/api] Causa de rede com o texto do S2: voltar ao nome do
  `HttpRequestError`; o `McpOAuthTokenClient` reprova com `NameResolutionError`.
  **Demonstrado (30/11/2026):** `13.24`: reprova `NetworkFailures_UseTheCategoryTextOfTheS2` com "Assert.Equal() Failure: Strings differ". Restaurado, sem defeito no `git diff`.
- [x] 13.6 [apps/workers] Token ecoado no log: `LogWarning(exception, …)` de volta
  para o tipo novo.
  **Demonstrado (30/11/2026):** `13.6`: reprova `ATokenEchoedByTheMcpServer_DoesNotReachTheLog` com "Assert.All() Failure: 1 out of 1 items in the collection did not pass.". Restaurado, sem defeito no `git diff`.
- [x] 13.7 [apps/api] Token ecoado na resposta: sem a substituição no tester.
  **Demonstrado (30/11/2026):** `13.7`: reprova `ATokenEchoedByTheMcpServer_IsAbsentFromTheRawResponse` com "Assert.DoesNotContain() Failure: Sub-string found". Só tirar a substituição passa: desde o S2 a mensagem não carrega o texto da exceção, então o token não tem por onde chegar. A substituição fica como segunda camada, e o guarda que reprova é o defeito composto (sem a substituição e com a mensagem da exceção de volta). Restaurado, sem defeito no `git diff`.
- [x] 13.8 [apps/workers] Impressão: chave só por `Id`.
  **Demonstrado (30/11/2026):** `13.8`: reprova `AnEditedConfiguration_DoesNotReuseTheToken` com "Assert.False() Failure". Restaurado, sem defeito no `git diff`.
- [x] 13.9 [apps/workers] Sem `expires_in`: token posto no cache com validade
  qualquer.
  **Demonstrado (30/11/2026):** `13.9`: reprova `WithoutExpiresIn_EachExecutionAsksForItsOwn` com "Assert.False() Failure". Restaurado, sem defeito no `git diff`.
- [x] 13.10 [apps/workers] 401 com cache: sem a repetição. 401 com token novo:
  repetição sempre.
  **Demonstrado (30/11/2026):** `13.10a`: reprova `A401WithACachedToken_IsRepeatedOnce_WithANewToken` com "System.Net.Http.HttpRequestException : Response status code does not indicate success: 401"; `13.10b`: reprova `TheHandler_DoesNotRepeatARequestMadeWithAFreshToken` com "Assert.Single() Failure: The collection contained 2 items". O caso do token novo foi para a unidade do handler (`TheHandler_DoesNotRepeatARequestMadeWithAFreshToken`): o SDK repete o `initialize` por conta própria, e pelo cliente não dá para separar o que é do handler. Restaurado, sem defeito no `git diff`.
- [x] 13.11 [apps/workers] Um token por servidor: embrulho compartilhado entre
  transportes.
  **Demonstrado (30/11/2026):** `13.11`: reprova `EachServer_ReceivesItsOwnToken` com "Assert.All() Failure: 2 out of 3 items in the collection did not pass.". Defeito equivalente: a entrada do cache comum a todos os servidores (o embrulho já é criado por servidor e não tem como ser compartilhado sem mudar a assinatura). Restaurado, sem defeito no `git diff`.
- [x] 13.20 [apps/api, apps/workers] D16, refeito contra o S2: `AllowAutoRedirect =
  true` no handler dos clientes MCP do tipo novo; o outro host precisa receber uma
  requisição, e os testes 5.7 e 8.9 reprovam.
  **Demonstrado (30/11/2026):** `13.20-api`: reprova `TheMcpServerRedirecting_IsRedirectRefused_AndTheOtherHostReceivesNothing` com "Assert.Equal() Failure: Values differ"; `13.20-wrk`: reprova `ARedirectOfTheMcpServer_DoesNotCarryTheToken` com "Assert.Equal() Failure: Values differ". Refeito contra o S2. Restaurado, sem defeito no `git diff`.
- [x] 13.21 [apps/api, apps/workers] Guarda da URL de token: o client `McpOAuthToken`
  sem o `ConnectCallback` da guarda; o teste 5.8 reprova (o endpoint recebe o pedido).
  (A antiga 13.21, repetição pela URL original, saiu: sem redirect, não há caso, D11.)
  **Demonstrado (30/11/2026):** `13.21`: reprova `ATokenUrlResolvingToABlockedAddress_IsTokenEndpointBlocked_AndNothingIsSent` com "Assert.Equal() Failure: Values differ". Restaurado, sem defeito no `git diff`.
- [x] 13.19 [apps/api] D-1: `UpdateDetails` sem a regra da `Url` do MCP no tipo
  OAuth; o PUT de um Operador com outra `Url` (inclusive só outro caminho) deve
  responder 200.
  **Demonstrado (30/11/2026):** `13.19`: reprova `Operator_ChangingATarget_WithBlankSecret_Gets400_AndTheRecordIsUntouched` com "Assert.Equal() Failure: Values differ". Restaurado, sem defeito no `git diff`.
- [x] 13.25 [apps/api] D-1, papel gravado: o ramo OAuth ignorando
  `keepCredentialWhenUrlChanges`; o Admin trocando a URL de token deve receber 400.
  **Demonstrado (30/11/2026):** `13.25`: reprova `Admin_ChangesTheTokenUrl_KeepingTheSecret_AndTheRetestSendsItThere` com "Assert.Equal() Failure: Values differ". Restaurado, sem defeito no `git diff`.
- [x] 13.26 [apps/api] D-1, Admin rebaixado: política pelo claim do token; o Admin
  rebaixado com token `admin` deve trocar a URL de token com 200.
  **Demonstrado (30/11/2026):** `13.26`: reprova `DemotedAdminAndInactiveAdmin_AreRefused` com "Assert.Equal() Failure: Values differ". Restaurado, sem defeito no `git diff`.
- [x] 13.27 [apps/api] D-1, log sem caminho: a `oauthTokenUrl` inteira na linha; a
  sentinela do caminho e da query deve aparecer.
  **Demonstrado (30/11/2026):** `13.27`: reprova `TheKeptChange_IsLoggedFieldByField` com "Assert.Contains() Failure: Sub-string not found". Restaurado, sem defeito no `git diff`.
- [x] 13.28 [apps/api] D-1, uma linha só: escrever os dois eventos no tipo OAuth; a
  troca só da `Url` de um servidor OAuth deve produzir duas linhas, uma delas
  `McpServerUrlChangedCredentialKept`.
  **Demonstrado (30/11/2026):** `13.28`: reprova `AKeptChangeOfOnlyTheUrl_WritesOneLine_TheOAuthEvent` com "Assert.Single() Failure: The collection contained 2 matching items". Restaurado, sem defeito no `git diff`.
- [x] 13.12 [apps/api] Edição: `UpdateDetails` sem a regra da URL de token e do
  client id.
  **Demonstrado (30/11/2026):** `13.12`: reprova `Operator_ChangingATarget_WithBlankSecret_Gets400_AndTheRecordIsUntouched` com "Assert.Equal() Failure: Values differ". Restaurado, sem defeito no `git diff`.
- [x] 13.13 [apps/api] Nome de fio: sem o `[JsonPropertyName]`.
  **Demonstrado (30/11/2026):** `13.13`: reprova `Create_WithScope_ReturnsTheConfigurationInClear_AndNeverTheSecret` com "Assert.Contains() Failure: Sub-string not found". Restaurado, sem defeito no `git diff`.
- [x] 13.14 [tests] Acordo por nome: `OAuthClientCredentials` apagado do enum de
  `apps/workers`; deve reprovar pelo nome lido, não por exceção.
  **Demonstrado (30/11/2026):** `13.14`: reprova `EveryAuthTypeWrittenByApi_IsReadByWorkersWithTheSameName` com "Assert.Equal() Failure: Strings differ". Renomeado em vez de apagado: apagar o membro não compila o resolver, e o que o guarda precisa mostrar é o nome lido. Restaurado, sem defeito no `git diff`.
- [x] 13.15 [apps/api, apps/workers] `resource` desligável: `OAuthSendResource`
  ignorado no pedido.
  **Demonstrado (30/11/2026):** `13.15-api`: reprova `Resource_IsTheMcpUrl_WithoutQueryAndFragment_AndOffWhenDisabled` com "Assert.False() Failure"; `13.15-wrk`: reprova `ClientSecretPost_AndTheConditionalParameters` com "Assert.False() Failure". Restaurado, sem defeito no `git diff`.
- [x] 13.16 [apps/workers] 403 descarta: sem o `Invalidate` no 403; e o token
  recém-obtido recusado sai do cache: sem o `Invalidate` no 401 sem repetição.
  **Demonstrado (30/11/2026):** `13.16a`: reprova `A403_IsNotRepeated_AndTheNextRequestGetsANewToken` com "Assert.NotEqual() Failure: Strings are equal"; `13.16b`: reprova `ARefusedFreshToken_LeavesTheCache` com "Assert.NotEqual() Failure: Strings are equal". O segundo defeito (token recém-obtido recusado sem sair do cache) reprova na unidade do handler (`ARefusedFreshToken_LeavesTheCache`). Restaurado, sem defeito no `git diff`.
- [x] 13.18 [apps/api] Revalidação como `Unknown`: devolver `TokenRequestRejected`.
  **Demonstrado (30/11/2026):** `13.18`: reprova `ASavedRowWithAnHttpTokenUrl_IsUnknown_AndAsksForNothing` com "Assert.Equal() Failure: Values differ". Restaurado, sem defeito no `git diff`.
- [x] 13.17 [apps/api, apps/workers] `invalid_client` separado: todo 4xx como
  `TokenRequestRejected`.
  **Demonstrado (30/11/2026):** `13.17-api`: reprova `InvalidClient_IsOAuthClientRejected_WithoutTheDescription` com "Assert.Equal() Failure: Values differ"; `13.17-wrk`: reprova `Failures_HaveTheReasonOfTheApi` com "Assert.Equal() Failure: Strings differ". Restaurado, sem defeito no `git diff`.

- [x] 13.29 [apps/workers] Repetição recusada sai do cache: sem o descarte depois da
  repetição.
  **Demonstrado (30/11/2026):** `13.29`: reprova `ARefusedRetry_DiscardsTheNewToken_AndDoesNotRepeatAgain`
  (os dois casos, 401 e 403) com "Assert.Equal() Failure: Values differ" (a requisição
  seguinte não pede token ao endpoint). Restaurado, sem defeito no `git diff`.
- [x] 13.30 [apps/api] Gravado como comparado: aceitar espaço nas pontas do client id;
  gravar a URL de token sem aparar.
  **Demonstrado (30/11/2026):** `13.30a` (client id sem a regra das pontas): reprova
  `AValueWithEdgeSpaces_IsRefused_AndTheColumnKeepsTheTrimmedValue` nos 4 casos do client
  id, com "Assert.Equal() Failure: Values differ"; `13.30b` (URL de token sem aparar):
  reprova `TheTokenUrl_IsWrittenTrimmed_OnCreateAndUpdate` com "Sequence contains no
  elements" (o cadastro com a URL não aparada recebe 400, e não há linha). Restaurado,
  sem defeito no `git diff`.

## 14. Fechamento

- [x] 14.1 [docs] `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` escritos **antes** do
  archive, com o que a implementação mediu (convenção 9: divergência do design
  corrigida no `design.md`, não só no resumo).
- [x] 14.2 [todos] Archive com sync das specs; depois, push e PR com `Closes #161` e
  `Refs #310`. As issues #316, #317 e #318 já foram fechadas pelos PRs #321 e #323 e
  não entram. O advisory privado não é citado no PR. Nenhuma etapa de versão no
  fechamento. Só com a autorização do dono.
  **Autorizada pelo dono em 30/11/2026 e feita:** archive com sync, push da branch e
  PR com `Closes #161` e `Refs #310`; issues abertas na rodada: #329 e #330.

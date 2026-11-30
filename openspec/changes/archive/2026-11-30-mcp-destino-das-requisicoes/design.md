## Context

`apps/api` e `apps/workers` conectam a servidores MCP pela `Url` cadastrada, sem
política de destino. O comportamento está registrado no advisory privado
**GHSA-3j3v-pm5v-5jqv** (componentes: `apps/api`, cadastro e teste de servidor MCP;
`apps/workers`, execução), e esta change o corrige, com origem na issue pública
neutra #320. Pela exceção de segurança da convenção 23, este documento descreve as
regras como comportamento e não traz reprodução.

Ordem (decisão do dono, 25/11/2026): #316 → **#320 (esta)** → #161 → #310. A #161
herda daqui a política de destino e de redirect (D13).

Direção de produto do dono, ponto de partida: metadados e link-local sempre
bloqueados; rede privada e `localhost` permitidos por padrão, com configuração
para restringir; guarda na hora da conexão, sobre o IP resolvido, para a URL do
MCP e a de token; nenhum redirect seguido; o teste devolve só o status e um texto
fixo. As verificações abaixo não contestaram nenhum desses pontos; mudaram a forma
de três (V4, V6, V7).

**Revisão do dono (29/11/2026):** a #317 e a #318 entram (D1); o `CHANGELOG` é
explícito sobre o comportamento (D12); **`AllowLoopback` passa a `false` por
padrão**, `true` só em desenvolvimento, e `AllowPrivateNetwork` continua `true`,
com a recomendação de desligar (D10); o proxy do ambiente ignorado é BREAKING (D6).
As listas do D4 foram completadas, e a V11 foi medida.

### Verificações (convenção 6)

Feitas sobre a `main` em `00e5afc`. Os programas de medição ficaram fora do
repositório (scratchpad da sessão), com .NET SDK 10.0.301,
`ModelContextProtocol.Core` 2.0.0 e `Microsoft.Extensions.Http` 10.0.0, em macOS.

**V1. Os caminhos que conectam, lidos.**

| app | caminho | cliente HTTP | o que volta a quem pediu |
|---|---|---|---|
| `apps/api` | `POST /mcp-servers/test` (`TestUnsavedMcpServerConnectionCommandHandler`) | `McpConnectionTester`, cliente nomeado sem handler primário configurado (`Program.cs:125`): padrão do `IHttpClientFactory`, com redirect seguido e proxy do ambiente | `failureReason` e `message` com `exception.Message` |
| `apps/api` | `POST /mcp-servers/{id}/test` (`TestSavedMcpServerConnectionCommandHandler`) | o mesmo | o mesmo |
| `apps/api` | `GET /mcp-servers/{id}/tools` (`ListMcpServerToolsQueryHandler`) | o mesmo, `ListToolsAsync` | o mesmo |
| `apps/api` | `PUT /agents/{id}/mcp-servers` (`ReplaceAgentMcpServersCommandHandler:121-125`) | o mesmo, `ListToolsAsync` | a `message` no `detail` do 502 |
| `apps/workers` | resolução de tools da execução (`McpToolSetResolver`) e as chamadas de tool da sessão | `McpTransportFactory`: `SocketsHttpHandler` com `PooledConnectionLifetime` 30 s e `ConnectTimeout`; redirect seguido e proxy do ambiente | `LogWarning(exception, …)` nas duas falhas (conexão e `tools/list`) |

Em `McpConnectionTester.TestAsync` e `ListToolsAsync`, `BuildTransport` (com
`new Uri(url)`) está **fora** do `try`: uma URL que não é URI absoluta lança
`UriFormatException` e vira 500 (#317).

**V2. O que o SDK põe na exceção, medido** (servidor local com corpo-sentinela):

| resposta do destino | exceção | a mensagem traz o corpo? |
|---|---|---|
| 307 com redirect desligado | `HttpRequestException`, `StatusCode` 307 | sim ("Response body: …") |
| 500 | `HttpRequestException`, `StatusCode` 500 | sim |
| 400 com erro JSON-RPC em `application/json` | `McpProtocolException`, "Request failed (remote): <message do corpo>" | sim |

Com o redirect desligado, o 3xx chega ao chamador como `HttpRequestException` com o
status, e é por ele que o motivo `RedirectRefused` é decidido (D7).

**V3. A guarda pelo `ConnectCallback`, medida.** Um `SocketsHttpHandler` com
`ConnectCallback` que resolve o nome, classifica cada endereço e abre o socket no
endereço classificado:

| URL | resultado |
|---|---|
| `http://localhost:p/` | resolve `::1, 127.0.0.1`; conecta em `[::1]` |
| `http://169.254.169.254/` | recusado antes de qualquer socket, em 0 ms |
| `http://2852039166/` (decimal) | a `Uri` normaliza para `169.254.169.254`; recusado |
| `http://[::ffff:169.254.169.254]/` | recusado (com a normalização da V4) |
| `http://[64:ff9b::a9fe:a9fe]/` (NAT64) | recusado pelo IPv4 embutido |
| `http://0.0.0.0:p/`, `http://[fe80::1]:p/`, `http://[fd00:ec2::254]/` | recusados |
| `https://api.github.com/` | conecta no IP conferido; o TLS completa (SNI pelo nome) |

A recusa chega ao chamador como `HttpRequestException` com `HttpRequestError =
ConnectionError` e a exceção da guarda em `InnerException`: o motivo
`DestinationBlocked` sai do tipo da exceção interna, sem ler mensagem. A `Uri`
normaliza as formas decimal, hexadecimal e octal de IPv4 (`2130706433`, `0x7f.1` e
`0177.0.0.1` dão `127.0.0.1`); um IP com ponto final (`169.254.169.254.`) fica como
nome e vai ao DNS. Como a guarda age no endereço resolvido, nenhuma dessas formas
importa.

**V4. IPv4 mapeado em IPv6 (premissa mudou).** `IPAddress.IsLoopback(::ffff:127.0.0.1)`
é `true`, mas `IsIPv6LinkLocal(::ffff:169.254.169.254)` é `false`: as funções do
.NET não tratam o mapeado de forma uniforme. E conectar um socket IPv6 a
`::ffff:127.0.0.1` falhou com "Address family not supported". Por isso o endereço é
**normalizado** (`MapToIPv4`) antes de classificar **e** antes de conectar (D4).

**V5. Nome com vários endereços.** `localhost` resolveu para dois, e a conexão
foi no primeiro. O `SocketsHttpHandler` sem callback também tenta os endereços em
ordem; o callback não muda isso. A regra para resposta mista está no D5.

**V6. Pool de conexões (premissa mudou: a guarda é por conexão, não por
requisição).** Com keep-alive, três requisições seguidas chamaram o callback **uma
vez**; depois do `PooledConnectionLifetime` (1 s na medição), a requisição seguinte
o chamou de novo. Uma conexão reaproveitada continua no IP que foi conferido: uma
resposta de DNS diferente só vale numa conexão nova, e essa passa pela guarda. No
`apps/workers` o tempo de vida é 30 s; no `apps/api`, o padrão (infinito, com a
rotação de handler do `IHttpClientFactory`). A configuração é lida no boot, então
não há conexão aberta sob uma política antiga.

**V7. Proxy do ambiente (premissa mudou).** O `SocketsHttpHandler` padrão tem
`UseProxy = true` e usa `HttpClient.DefaultProxy`, que lê `HTTP_PROXY`. Com proxy, o
callback vê **o proxy**, não o destino, e uma requisição a `169.254.169.254` passou
com 200 pelo proxy de teste. Os dois clientes MCP passam a ter `UseProxy = false`
(D6). Nenhum compose define proxy hoje (`docker-compose*.yml` e `docs/` lidos).

**V8. Fontes dos endereços de metadados** (consultadas em 25/11/2026):

- AWS EC2 IMDS: `169.254.169.254` e, em IPv6, `fd00:ec2::254` (documentação do
  EC2, "Access instance metadata" e "Configure the Instance Metadata Service
  options");
- Alibaba Cloud ECS: `100.100.100.200` (documentação do ECS, "Instance metadata");
- Azure: o IMDS usa `169.254.169.254`; `168.63.129.16` é o endereço virtual da
  plataforma, "WireServer" (Microsoft Learn, "What is IP address 168.63.129.16?");
- GCP e Oracle Cloud usam `169.254.169.254`, coberto pela faixa link-local. Não
  reconferido nesta sessão; a faixa o cobre de qualquer jeito.

**V9. Desenvolvimento local.** Nenhum compose sobe servidor MCP, e nenhum doc
manda cadastrar um em `localhost`. O advisory diz que "o compose de
desenvolvimento usa servidores MCP em localhost"; o que existe é o desenvolvedor
rodar o próprio servidor MCP na máquina. Isso é coberto por `AllowLoopback = true`
no `appsettings.Development.json` dos dois apps, e não pelo padrão, que é `false`
(D10, decisão do dono de 29/11/2026). O compose de desenvolvimento não muda.

**V10. O contrato com o frontend, lido.** `McpConnectionTestFailureReason` é uma
união de quatro valores em `types/mcpServer.ts`, e `ConnectionTestResultAlert`
tem um `Record` exaustivo de explicações: um motivo novo sem chave quebra o `tsc`.
A `message` da API aparece como linha secundária
(`data-testid="connection-test-api-message"`). Consumidores do motivo:
`ConnectionTestResultAlert`, `McpServerForm`, `McpServerDetailPage`,
`McpServerToolsCatalog` e a aba de tools do agente (`AgentToolsTab`,
`AgentMcpServerRow`).

**V11. A falha de chamada de tool na execução, medida (29/11/2026).** Com a
montagem da execução (`ChatClientAgent` do `Microsoft.Agents.AI` 1.15.0, sem
`IncludeDetailedErrors`, tools do `ListToolsAsync` do SDK MCP 2.0.0) e um servidor
MCP falso no lugar do handler, uma chamada de tool cujo `tools/call` falha:

| o servidor responde ao `tools/call` | o que chega ao modelo | a sentinela chega? | e na sessão serializada? |
|---|---|---|---|
| HTTP 500 com corpo-sentinela | "Error: Function failed." (`HttpRequestException` só no objeto, não no texto) | não | não |
| erro JSON-RPC com a sentinela na `message` | "Error: Function failed." (`McpProtocolException`) | não | não |
| exceção de rede | "Error: Function failed." | não | não |
| resultado com `isError: true` e a sentinela no conteúdo | o resultado inteiro | sim | sim |

O corpo de uma resposta de erro **não** chega ao modelo, porque o
`FunctionInvokingChatClient` só põe o detalhe da exceção com
`IncludeDetailedErrors = true`, e a execução não liga isso. O último caso é o
resultado da tool, que o protocolo entrega ao modelo de propósito, vindo do
servidor cadastrado (que a guarda e a recusa de redirect garantem). Não é escopo
desta change. Como o comportamento é um padrão da biblioteca, ganha guarda (D11,
G12).

**V12. A #161, lida.** O cliente do endpoint de token já nasce sem redirect (D8 de
lá) e restrito a `https` sem usuário e senha. O D16 de lá mede que o `Authorization`
é removido num redirect, e a D16-a foi fechada pelo dono: a política é desta change.

**V13. O que constrói e testa uma `lib` nova, lido (29/11/2026).**

- **Dockerfiles:** `apps/api/Dockerfile`, `apps/workers/Dockerfile` e
  `deploy/migrate/Dockerfile` (que compila o `Buteco.Api` para as migrations) copiam
  `libs/ProviderCatalog` em dois passos (o `.csproj` antes do `restore`, o código
  depois). Uma `lib` nova pede as mesmas duas linhas em cada um dos três.
- **Compose:** os `build.context` de `docker-compose.prod.yml` já são a raiz do
  repositório. Nada muda.
- **CI:** o repositório não tem workflow de GitHub Actions (`.github/` só tem os
  modelos de issue e de PR). Nada a mudar; as suítes são as locais.
- **Seleção de testes por diff** (`scripts/selecionar-testes.py`): um arquivo de
  `libs/` não reconhecido seleciona TUDO (`scripts/tests/selecao-esperada.md`). Uma
  regra própria para `libs/OutboundDestinations` (os testes da lib, do `apps/api` e
  do `apps/workers`) é opcional; sem ela, roda tudo.
- **Docs:** `docs/conventions.md` diz que `libs/ProviderCatalog` é o "único caso"
  de `lib`, e mostra a árvore; `docs/architecture.md` lista as `libs`;
  `docs/development.md` tem o comando de teste de cada `lib` e a nota de que elas
  vivem fora dos apps.
- Não existe `libs/Messaging`: a única `lib` hoje é `libs/ProviderCatalog`.

**V14. Os testes existentes não abrem socket.** As suítes do `apps/api`
(`McpConnectionTestFixture`) e do `apps/workers` (`FakeMcpServerHttpMessageHandler`)
trocam o handler primário do cliente MCP por um falso. A guarda, a recusa de
redirect e as opções ficam fora do caminho delas, e o `AllowLoopback = false` por
padrão não as afeta. Os testes novos usam o handler real, com resolvedor falso e um
servidor local, e ligam `AllowLoopback` explicitamente.

**V15. A faixa do redirect, medida (30/11/2026).** Com `AllowAutoRedirect = false` e
o SDK MCP 2.0.0 contra um servidor local, cada status de 300 a 399 chega ao chamador
como `HttpRequestException` com `StatusCode` igual ao recebido, com ou sem
`Location`: 300, 301 (com e sem `Location`), 302, 303, 304 (sem corpo), 305, 306,
307 (com e sem `Location`), 308 e 399. O SDK manda o `POST` e, ao falhar, tenta o
`GET` do transporte antigo na mesma URL (detecção automática do transporte); as
duas tentativas ficam na mesma URL, e nenhuma vai ao `Location`.

**V16. HTTP/3 e o `ConnectCallback`, medido (30/11/2026).**

- **O que o SDK pede:** todas as requisições do `HttpClientTransport` (o `POST` e o
  `GET`) saem com `Version = 1.1` e `VersionPolicy = RequestVersionOrLower`, o
  padrão do `HttpClient`. Com essa política, o `SocketsHttpHandler` não sobe de
  versão: contra um servidor real com HTTP/3 (`cloudflare-quic.com`, que anuncia
  `Alt-Svc: h3`), a primeira e a segunda resposta vieram em 1.1, e o
  `ConnectCallback` foi chamado.
- **O que escaparia:** pedir `Version = 3.0` com `RequestVersionExact` não chama o
  `ConnectCallback` (zero chamadas) e falha aqui porque não há QUIC. Com `2.0` e
  `RequestVersionOrHigher`, a resposta veio em 2.0, pelo callback. Ou seja, o QUIC
  não passa pelo `ConnectCallback`, e só um pedido de versão 3, ou de versão maior
  com `Alt-Svc`, chegaria a ele.
- **Onde o QUIC existe:** `QuicConnection.IsSupported` é `false` no macOS, e as
  imagens de produção (`mcr.microsoft.com/dotnet/aspnet:10.0` do `apps/api` e
  `mcr.microsoft.com/dotnet/runtime:10.0` do `apps/workers`) não trazem a
  `libmsquic`.

Não há caminho que escape hoje: a versão pedida é 1.1 sem subida, e as imagens não
têm QUIC. Os dois fatos podem mudar (uma versão nova do SDK, uma imagem com
`libmsquic`), por isso o D2 registra a medição e ganha um guarda que reprova se a
versão ou a política pedida mudar (G15).

## Goals / Non-Goals

**Goals:**

- Uma política de destino, aplicada na hora da conexão, igual nos dois apps.
- Nenhum redirect seguido.
- Resultado do teste e log sem conteúdo da resposta do destino.
- Formato da URL validado no cadastro, na atualização e no teste.

**Non-Goals:**

- A URL de token e a autenticação OAuth (#161, D13).
- Lista de destinos configurável por endereço ou por domínio (só as duas opções do
  D10).
- A #314.

## Decisions

### D1. Escopo: #320 com a #317 e a #318 juntas

Esta change fecha as três. A #317 (formato da URL) mexe no mesmo
`McpConnectionTester` (o `BuildTransport` fora do `try`) e na mesma validação de
`McpServerEndpoints`, e a "Correção proposta" do advisory inclui o formato. A #318
(log do `apps/workers`) é o mesmo dado, o corpo da resposta, no outro app, nos
mesmos dois `catch` que esta change já reescreve.

**Alternativa mais forte, recusada:** a #317 em change própria, antes. Seria menor
e entraria antes, mas tocaria os mesmos arquivos duas vezes, e o advisory descreveria
uma correção feita em duas entregas. Se o dono preferir separar, sai o requisito "Formato da URL de servidor MCP"
e o grupo 2.1; nada mais muda.

**O que sobra da #318:** nada para `BearerToken` e `CustomHeader`. O tipo OAuth é da
#161 (D10 de lá). A V11 pode achar outro ponto, que vira issue própria.

### D2. A guarda age no `ConnectCallback`, sobre o IP resolvido

O handler primário dos dois clientes MCP é um `SocketsHttpHandler` cujo
`ConnectCallback` resolve o nome, classifica **todos** os endereços (D4, D5) e abre
o socket num endereço classificado, com `IPEndPoint`. Não há segunda resolução
entre conferir e conectar, então não há janela (V3). Cada conexão nova passa pela
guarda (V6).

**HTTP/3 (V16).** O `ConnectCallback` não vale para HTTP/3, mas nenhum caminho de
hoje chega a ele: o SDK pede 1.1 com `RequestVersionOrLower`, e as imagens não têm
QUIC. Nada é fixado no código. Um teste de acordo, nos dois apps, registra a versão
e a política das requisições que o transporte do SDK entrega ao handler primário
real e reprova se elas deixarem de ser `1.1` e `RequestVersionOrLower` (G15). Se o
guarda reprovar numa atualização, a decisão de fixar a versão volta a este D2.

**Alternativa mais forte, recusada:** validar a URL (e resolver o nome) ao salvar e
antes de enviar. O socket resolve de novo ao conectar, e uma resposta de DNS
diferente entre as duas resoluções conecta num destino que não foi conferido; e a
linha salva antes da regra não passaria por ela.

### D3. A guarda mora em `libs/OutboundDestinations`, uma só para os dois apps

`libs/OutboundDestinations` (`Buteco.OutboundDestinations`) tem:

- `DestinationPolicy`: a classificação de um `IPAddress` em `Allowed`,
  `AlwaysBlocked`, `Loopback` ou `PrivateNetwork`, com as listas do D4;
- `GuardedConnect.Create(policyOptions, resolver)`: a fábrica do `ConnectCallback`,
  com o resolvedor injetável para teste;
- `DestinationBlockedException` e `McpUrlRules.IsAccepted(string)` (o formato da
  #317, reconferido na conexão).

**Por que em `libs/`:** é uma lista de segurança que tem de ser **uma**. Os dois
apps a aplicam a cada conexão, e a #161 a aplica ao cliente do endpoint de token.
Duas cópias divergiriam sem teste que as amarrasse. Nenhum app referencia outro
(regra do `config.yaml`); os dois referenciam a lib, como já fazem com
`libs/ProviderCatalog`. A lib não conhece MCP nem options do ASP.NET: recebe um
`DestinationPolicyOptions` simples, e cada app o liga à própria configuração.

**A relação com a regra do `01` sobre `libs/` de segurança** (achada no apply, em
30/11/2026; convenção 9). O `01`, na validação do token do emissor, recusa uma
`libs/` de autenticação: "uma `libs/` de fronteira de segurança abriria os três
apps a um mesmo defeito", porque o núcleo comum é pequeno e o que difere entre os
apps é o valor (`aud`, tabelas de clientes e de subjects). O gatilho que ele
registra para voltar à pergunta é "uma correção que precise ser aplicada idêntica
nos três". Aqui é o caso: a lista de faixas é a mesma em todos os consumidores, e
uma diferença entre eles seria o defeito. O risco de "um mesmo defeito em todos" é
o preço de uma lista única, e a contraparte é a tabela de casos da
`DestinationPolicyTests`, uma por faixa, com os limites. O D3 não muda; a
justificativa passa a citar a regra.

**O que precisa mudar para a `lib` nova (V13):** duas linhas `COPY` em cada um dos
três Dockerfiles (`apps/api`, `apps/workers`, `deploy/migrate`); a árvore e o
"único caso" de `docs/conventions.md`; `docs/architecture.md`; o comando de teste e
a nota de `docs/development.md`; opcionalmente uma regra em
`scripts/selecionar-testes.py`. Compose e CI não mudam.

**Como a #161 a consome:** o cliente nomeado do endpoint de token (`McpOAuthToken`,
nos dois apps) recebe o mesmo handler primário: `SocketsHttpHandler` com
`ConnectCallback = GuardedConnect.Create(options, resolver)`, `UseProxy = false` e
`AllowAutoRedirect = false`, com as mesmas `Mcp:Destinations:*`. O formato da URL de
token continua o da #161 (só `https`, sem usuário e senha), mais estrito que o
`McpUrlRules` daqui.

**Alternativa mais forte, recusada:** duplicar nos dois apps, como o
`BuildTransport` ("duplicação registrada"). Lá as duas cópias têm diferenças
deliberadas; aqui uma diferença seria um defeito.

### D4. As listas, com a fonte de cada faixa

**Normalização antes de classificar.** O socket conecta no endereço normalizado
(V4).

| forma | o que vira | fonte |
|---|---|---|
| IPv4 mapeado, `::ffff:0:0/96` | o IPv4 | RFC 4291 §2.5.5.2 |
| NAT64 de prefixo conhecido, `64:ff9b::/96` | o IPv4 dos últimos 32 bits | RFC 6052 |
| 6to4, `2002::/16` | o IPv4 dos bits 16 a 47 | RFC 3056 |
| IPv4 compatível (obsoleto), `::/96` exceto `::` e `::1` | sempre bloqueado | RFC 4291 §2.5.5.1 |
| Teredo, `2001::/32` | sempre bloqueado | RFC 4380 |

Um endereço 6to4 conecta pelo IPv6, mas o IPv4 embutido é o destino real do
túnel, por isso é classificado por ele. O Teredo embute o IPv4 do cliente
ofuscado (com os bits invertidos) e o do servidor Teredo. Nenhum servidor MCP
legítimo é publicado num endereço Teredo, e classificá-lo pelos dois IPv4 seria
código para um caso que não existe, então ele é recusado. O IPv4 compatível foi
descontinuado pela própria RFC 4291.

**Sempre bloqueados:**

| faixa | o que é | fonte |
|---|---|---|
| `0.0.0.0/8` | "this network", não é destino | RFC 6890 (registro IANA de endereços especiais, `Destination: False`) |
| `169.254.0.0/16` | link-local IPv4, com os metadados de AWS, Azure, GCP e OCI (`169.254.169.254`) | RFC 3927; V8 |
| `192.0.0.0/24` | atribuições de protocolo da IETF; inclui `192.0.0.192`, metadados do Oracle Compute Classic | RFC 6890; documentação da Oracle, "Retrieving Instance Metadata" (Compute Classic) |
| `100.100.100.200/32` | metadados do Alibaba Cloud | V8 |
| `168.63.129.16/32` | endereço virtual da plataforma Azure | V8 |
| `224.0.0.0/4` | multicast IPv4 | RFC 5771 |
| `240.0.0.0/4` | reservado, com `255.255.255.255` (broadcast limitado) | RFC 1112; RFC 919; RFC 6890 |
| `::/128` | não especificado | RFC 4291 |
| `::/96` (exceto `::1`) | IPv4 compatível, obsoleto | RFC 4291 §2.5.5.1 |
| `2001::/32` | Teredo | RFC 4380 |
| `fe80::/10` | link-local IPv6 | RFC 4291 |
| `ff00::/8` | multicast IPv6 | RFC 4291 |
| `fd00:ec2::254/128` | metadados da AWS em IPv6 | V8 |

**Multicast e broadcast** ficam em "sempre": não são destino de uma conexão TCP, e
recusá-los na guarda dá o motivo `DestinationBlocked` em vez de um erro de rede que
depende do sistema operacional. **`192.0.0.0/24` inteira** também: as duas `/32`
dela que a RFC 6890 marca como alcançáveis globalmente (`192.0.0.9`, anycast do
Port Control Protocol, e `192.0.0.10`, anycast de TURN) não são servidor MCP.

**Bloqueados quando a opção é `false`** (D10):

| opção (padrão) | faixas | fonte |
|---|---|---|
| `AllowLoopback` (`false`) | `127.0.0.0/8`, `::1/128` | RFC 1122; RFC 4291 |
| `AllowPrivateNetwork` (`true`) | `10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16` | RFC 1918 |
| | `100.64.0.0/10`, espaço compartilhado (CGNAT) | RFC 6598 |
| | `198.18.0.0/15`, testes de desempenho, usada em laboratório interno | RFC 2544 |
| | `fc00::/7`, unique local | RFC 4193 |
| | `fec0::/10`, site-local, obsoleto | RFC 3879 |
| | `64:ff9b:1::/48`, NAT64 de uso local | RFC 8215 |

**CGNAT** fica em "rede privada", e não em "sempre": é endereço de rede de operadora
e de alguns provedores de nuvem para tráfego interno, alcançável de dentro da
instalação, sem ser público. O `100.100.100.200` que está dentro dela fica em
"sempre", e a lista "sempre" vence a opção (o mesmo vale para `fd00:ec2::254`,
dentro de `fc00::/7`). **Unique local** e **site-local** ficam em "rede privada"
pelo mesmo motivo: são o equivalente IPv6 da RFC 1918, e o site-local, mesmo
obsoleto, ainda pode existir numa rede antiga.

**NAT64 de uso local** (`64:ff9b:1::/48`, RFC 8215) entra em **rede privada** (decisão
do dono, 30/11/2026). O prefixo existe para tradução dentro de uma rede, e o IPv4 embutido
não pode ser lido com segurança sem conhecer o tradutor: a posição dele depende do tamanho
de prefixo que o tradutor usa (RFC 6052). A categoria que descreve isso é a de rede
interna: permitido por padrão, recusado com `AllowPrivateNetwork = false`. **Alternativa
recusada:** recusar sempre, que quebraria uma instalação só IPv6 que usa esse prefixo para
alcançar um servidor MCP interno.

**Permitidos:** todo o resto, inclusive as faixas de documentação (`192.0.2.0/24`,
`198.51.100.0/24`, `203.0.113.0/24`, `2001:db8::/32`, RFC 5737 e RFC 3849). Elas não
são roteadas e falham como erro de rede; uma instalação que as use internamente as
alcança como qualquer endereço público.

**Alternativa mais forte, recusada:** bloquear também a rede privada por padrão.
Quebraria servidor MCP interno do compose. O dono decidiu loopback desligado e rede
privada ligada (D10).

### D5. Nome que resolve para vários endereços: um recusado recusa todos

Se **qualquer** endereço da resposta for recusado pela política, a conexão é
recusada, sem tentar os outros. Se todos forem aceitos, conecta na ordem da
resposta (V5).

**O que o operador vê:** o motivo `DestinationBlocked`, com a mesma mensagem de um
nome com um endereço só ("O destino do servidor MCP não é permitido nesta
instalação. Nenhuma requisição foi feita."). A mensagem não lista os endereços
resolvidos: devolvê-los faria do teste uma consulta ao DNS interno da instalação. O
log do `apps/workers` registra o servidor e a categoria do endereço recusado
(`AlwaysBlocked`, `Loopback`, `PrivateNetwork`), sem o endereço.

**Alternativa mais forte, recusada:** filtrar e conectar nos aceitos. Uma resposta
que mistura destino interno e público não é o caso normal de um servidor MCP, e o
resultado passaria a depender da ordem da resposta.

### D6. Sem proxy do ambiente nos clientes MCP (BREAKING)

`UseProxy = false` nos dois clientes MCP. Com proxy, a guarda veria o proxy (V7).

**É mudança incompatível** para uma instalação que só alcança a internet por proxy
de saída (`HTTP_PROXY`/`HTTPS_PROXY`): os servidores MCP externos passam a falhar
com `HostUnreachable`. O dono não conhece instalação nessa situação e aceitou com
três condições, que esta change cumpre: BREAKING no proposal e no `CHANGELOG`; o
limite registrado em `docs/deployment.md`; e o caminho futuro abaixo.

**Caminho futuro para suportar proxy sem perder a guarda** (não é tarefa):

- **Túnel `CONNECT` para o IP conferido.** O `ConnectCallback` resolveria e
  classificaria o destino como hoje, abriria o socket ao proxy, mandaria `CONNECT
  <ip conferido>:<porta>` e devolveria o stream depois do `200`; o TLS seguiria com
  o SNI do nome. O proxy não resolve nada, e a guarda continua sobre o IP. Pede
  medir antes: o `SocketsHttpHandler` com `UseProxy = false` e esse callback, o
  comportamento com `http` (sem TLS, o proxy recebe a requisição em claro com o
  host) e a autenticação no proxy.
- **Ou a política no proxy.** A instalação declara, por opção, que o proxy de saída
  aplica a própria lista de destinos, e a guarda local passa a valer só para a
  resolução que ela consegue ver. É mais simples e transfere a garantia para fora
  do código.

**Alternativa recusada:** manter o proxy e conferir o host da URL antes. É a
validação por nome que o D2 recusa.

### D7. Nenhum redirect é seguido

`AllowAutoRedirect = false` nos dois clientes, para os quatro tipos de autenticação.
**Toda resposta com status de 300 a 399** vira o motivo `RedirectRefused`, com o
status, tenha ou não `Location`, inclusive o 304, e a orientação é cadastrar a URL
final. O SDK entrega todas como `HttpRequestException` com o status (V15), e a
classificação olha só o número. Um 304 a um `POST` não é resposta que um servidor
MCP dê; tratá-lo como os outros 3xx evita uma regra à parte para um caso que não
acontece.

**Alternativa mais forte, recusada:** seguir só o redirect na mesma origem (opção
(b) da D16-a da #161), que manteria um `/mcp` → `/mcp/` funcionando. Precisaria
reaplicar a autenticação e a guarda a cada salto e definir "mesma origem", e o
ganho é poupar o operador de corrigir a URL uma vez.

### D8. O resultado não traz conteúdo da resposta

Nenhum caminho devolve `exception.Message` nem o corpo. O texto é fixo por motivo, e
o status HTTP é o único dado da resposta que entra:

| situação | motivo | `message` |
|---|---|---|
| guarda recusou (D2) | `DestinationBlocked` | "O destino do servidor MCP não é permitido nesta instalação. Nenhuma requisição foi feita." |
| 3xx | `RedirectRefused` | "O servidor MCP respondeu com HTTP {status}, um redirecionamento, que não é seguido. Cadastre a URL final do servidor." |
| 401 ou 403 | `CredentialRejected` | "O servidor MCP rejeitou a credencial informada." (sem mudança) |
| outro status não 2xx | `UnexpectedResponse` | "O servidor MCP respondeu com HTTP {status}." |
| erro JSON-RPC do servidor no handshake (em todos os caminhos) | `UnexpectedResponse` | "O servidor MCP recusou o handshake do protocolo." |
| erro JSON-RPC do servidor depois de o handshake ter sido aceito (descoberta e vínculo, no `tools/list`) | `UnexpectedResponse` | "O servidor MCP aceitou a conexão, mas recusou a listagem de tools." (decisão do dono, 30/11/2026; convenção 13) |
| `HttpRequestError.NameResolutionError` | `HostUnreachable` | "O nome do servidor não foi encontrado (DNS)." |
| `ConnectionError` (fora da guarda) | `HostUnreachable` | "A conexão com o servidor não foi estabelecida." |
| `SecureConnectionError` | `HostUnreachable` | "A conexão segura (TLS) com o servidor falhou." |
| tempo esgotado (não cancelado por quem pediu) | `HostUnreachable` | "O servidor não respondeu no tempo limite." |
| outro erro de rede | `HostUnreachable` | "Não foi possível conectar ao servidor MCP." |
| Url salva fora do formato (D9) | `Unknown` | "A Url salva deste servidor não é uma URL http ou https válida, sem usuário e senha. Edite o servidor." |
| qualquer outra exceção | `Unknown` | "Falha inesperada ao testar o servidor MCP." / "…ao listar as tools do servidor MCP." |

O mesmo texto vai ao `detail` do 502 do `PUT /agents/{id}/mcp-servers`, que lê a
`message` da descoberta. Cada texto se basta: o catálogo de tools, a linha do
servidor na aba de tools do agente e o 502 do vínculo mostram **só** a `message`,
sem a orientação por motivo (lido em `McpServerToolsCatalog.tsx:74-83`,
`AgentMcpServerRow.tsx:114-118` e `AgentToolsTab.tsx:118-125,162-165`). Por isso o
texto do redirect diz o que fazer. A mensagem da guarda do `CustomHeader`
(`RejectedCustomHeaderMessage`) não muda: ela é local e não lê a resposta.

**Alternativa mais forte, recusada:** manter a mensagem e cortar ou sanitizar o
corpo. Qualquer pedaço do corpo é leitura da resposta de um destino, e o operador
resolve o caso com o status e a categoria de rede.

### D9. Três motivos novos

`DestinationBlocked`, `RedirectRefused` e `UnexpectedResponse` entram em
`McpConnectionTestFailureReason` (`apps/api`) e na união do frontend, com a
orientação de cada um no `ConnectionTestResultAlert` (protótipo, portão 0.3).
`UnexpectedResponse` existe porque hoje um 500 do servidor sai como
`HostUnreachable`, explicado na tela como "a URL não respondeu", o que a convenção
13 não aceita depois que a mensagem deixa de mostrar o status cru.

Uma Url salva fora do formato sai como `Unknown`, com texto próprio: o estado só se
alcança fora da validação (linha antiga ou SQL direto), o mesmo critério do motivo
da guarda do `CustomHeader`.

**Alternativa mais forte, recusada:** manter os quatro motivos e mudar só a
`message`. A explicação da tela contradiria a mensagem nos três casos novos.

### D10. Configuração

| chave | padrão | em desenvolvimento | app | efeito |
|---|---|---|---|---|
| `Mcp:Destinations:AllowLoopback` | **`false`** | `true` (`appsettings.Development.json`) | `apps/api` e `apps/workers` | `false` recusa as faixas de loopback |
| `Mcp:Destinations:AllowPrivateNetwork` | `true` | `true` | `apps/api` e `apps/workers` | `false` recusa as faixas privadas |

**Por quê (decisão do dono, 29/11/2026):** num contêiner, `localhost` é o próprio
app, e não há servidor MCP legítimo ali. Em desenvolvimento, o desenvolvedor roda o
servidor MCP na máquina (V9). A rede privada continua permitida, com a recomendação
escrita em `docs/deployment.md` e em `docs/configuration.md` de desligar quando a
instalação não usa servidor MCP em rede privada.

Lidas no boot, documentadas em `docs/configuration.md` nas tabelas de cada app, com
a nota de que os dois apps devem ter o mesmo valor.

**O que muda com o `false` por padrão:**

- **Testes existentes:** nada. Eles trocam o handler primário e não abrem socket
  (V14). Os testes novos que usam servidor local em `127.0.0.1` ligam
  `AllowLoopback` na própria configuração, e um teste afirma o padrão `false` lendo
  a configuração sem o `Development`.
- **Compose de desenvolvimento:** nada. Ele sobe só a infraestrutura; os apps rodam
  com `dotnet run` no ambiente `Development`, com `AllowLoopback = true`.
- **Homologação e produção:** usam o `docker-compose.prod.yml`, no ambiente
  `Production`, com `AllowLoopback = false`. Um servidor MCP cadastrado em
  `localhost` ou `127.0.0.1` passa a falhar com `DestinationBlocked`; o censo da
  tarefa 9.1 o encontra antes.
- **Quem desenvolve contra o compose de produção na própria máquina** precisa ligar
  `Mcp__Destinations__AllowLoopback=true` no `.env`; `docs/configuration.md` diz.

**Alternativa recusada:** os dois `true` por padrão (a redação de 25/11/2026).
Deixaria o próprio contêiner alcançável pelo teste de conexão em toda instalação
que não mudasse a configuração, e o único uso legítimo de loopback é o de
desenvolvimento, que tem configuração própria.

**Também recusada:** uma lista configurável de faixas ou domínios. Não há pedido, e
abriria configuração errada como meio de liberar o que o D4 bloqueia sempre.

### D11. O log do `apps/workers` sem conteúdo da resposta (#318)

Os dois `LogWarning(exception, …)` do `McpToolSetResolver` passam a logar, sem a
exceção, o tipo da exceção, o motivo do D8 (mesma classificação, num
`McpFailureClassifier` do `apps/workers`), o status HTTP quando houver e a
categoria de rede. O diagnóstico de rede ("o nome não foi encontrado", "a conexão
não foi estabelecida") continua.

**A falha de chamada de tool (V11)** já não leva o corpo ao modelo, porque a
execução não liga `IncludeDetailedErrors`. Esta change não muda isso e põe um
guarda: um teste do `apps/workers` com a montagem real da execução afirma que a
sentinela de uma resposta de erro do `tools/call` não chega ao modelo nem à sessão
(G12). Se uma atualização do `Microsoft.Agents.AI` mudar o padrão, o teste reprova.

**Alternativa recusada:** logar a exceção com a credencial substituída. O corpo
continua indo ao log, e a credencial é só um dos valores que ele pode trazer.

### D12. Dados existentes e divulgação

- **Dados:** nenhuma migração. Quatro grupos de servidores salvos mudam de
  comportamento: a Url fora do formato (teste com `Unknown` e o texto do D8; a
  execução o exclui com log), a Url em `localhost` ou loopback
  (`DestinationBlocked`, pelo novo padrão do D10), a Url que resolve para destino
  bloqueado (`DestinationBlocked`) e o servidor que só funciona por redirect
  (`RedirectRefused`). O operador descobre pelo re-teste e pela aba de tools do
  agente.
- **Censo antes de o dono fechar a versão que leva esta correção (tarefa 9.1),** por
  SQL de leitura no banco do
  `apps/api`:

  ```sql
  SELECT "Id", "Name", "IsActive", "Url",
         CASE
           WHEN "Url" ~ '^[\s\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]|[\s\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]$'
                                                                        THEN 'espaço nas pontas (aparado na leitura, D15)'
           WHEN "Url" !~* '^https?://[^/?#]'                          THEN 'fora do formato: esquema'
           WHEN "Url" ~* '^https?://[^/?#]*@'                          THEN 'fora do formato: usuário e senha'
           WHEN lower(host) IN ('localhost', '[::1]')
             OR host ~ '^127\.'                                        THEN 'loopback (recusado por padrão)'
           WHEN host ~ '^(0\.|169\.254\.|192\.0\.0\.|22[4-9]\.|2[3-5][0-9]\.)'
             OR host IN ('100.100.100.200', '168.63.129.16')
             OR lower(host) ~ '^\[(fe[89ab]|ff|fd00:ec2::254|2001:0?:|::ffff:|64:ff9b::|2002:)'
                                                                        THEN 'host literal em faixa sempre bloqueada (ou IPv6 a classificar à mão)'
           WHEN host ~ '^(10\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.|100\.(6[4-9]|[7-9][0-9]|1[01][0-9]|12[0-7])\.)'
             OR lower(host) ~ '^\[(f[cd]|fe[c-f]|64:ff9b:1:)'          THEN 'rede privada (permitida por padrão)'
           ELSE 'nome ou IP público'
         END AS categoria
  FROM (
    SELECT *, substring("Url" from '^[A-Za-z][A-Za-z0-9+.-]*://(?:[^@/?#]*@)?(\[[^]]*\]|[^:/?#]*)') AS host
    FROM mcp_servers
  ) s
  ORDER BY categoria, "Name";
  ```

  **O que ela detecta:** Url com espaço nas pontas (aparada na leitura, D15), URL fora
  do formato (esquema, usuário e senha), host
  `localhost` ou literal em loopback, IPv4 literal nas faixas "sempre" do D4, IPv6
  literal com prefixo de faixa bloqueada ou que embute IPv4 (marcado para
  classificar à mão), e IPv4 ou IPv6 literal de rede privada.
  **O que ela não detecta:** um **nome** que resolve para endereço bloqueado ou
  privado (`mcp.interno.exemplo`, ou um nome público que aponte para
  `169.254.169.254`); as formas decimal, hexadecimal e octal de IPv4, que a `Uri`
  normaliza mas a consulta não; um servidor que só funciona por redirect; e uma
  resposta de DNS que muda depois. Esses só aparecem no re-teste de cada servidor
  ativo na homologação com a build nova, que é a segunda metade da 9.1.
- **Versão:** a correção entra na `main` com a entrada em `[Unreleased]` do
  `CHANGELOG` e sai na versão que o dono decidir fechar, quando ele pedir (decisão do
  dono de 30/11/2026, que retirou a premissa anterior de uma versão de correção logo
  depois do merge). Esta change não prepara nem planeja release.
- **Textos públicos:** PR, commits, `CHANGELOG` e `02` citam o achado só pelo
  identificador e pelo componente, e descrevem o comportamento sem o ganho de quem
  ataca. `CHANGELOG` (`Changed`, decisão do dono: explícito):

  > - **Conexões a servidores MCP seguem uma política de destino** (#320, #317,
  >   #318). **BREAKING** para quem opera. Em `apps/api` (teste de conexão,
  >   descoberta de tools, vínculo de tools) e em `apps/workers` (execução):
  >   - endereços de metadados de nuvem, link-local, multicast e reservados são
  >     sempre recusados, conferidos no endereço resolvido, na hora da conexão;
  >   - `localhost` e loopback passam a ser recusados por padrão
  >     (`Mcp:Destinations:AllowLoopback`, `true` só em desenvolvimento), e a rede
  >     privada continua permitida (`Mcp:Destinations:AllowPrivateNetwork`, com a
  >     recomendação de desligar quando não houver servidor MCP interno);
  >   - redirecionamentos não são seguidos: um servidor que dependia deles precisa
  >     da URL final;
  >   - o proxy do ambiente (`HTTP_PROXY`, `HTTPS_PROXY`) é ignorado nessas
  >     conexões; uma instalação que só sai à internet por proxy deixa de alcançar
  >     servidores MCP externos (`docs/deployment.md`);
  >   - o teste de conexão devolve o motivo e o status, sem o conteúdo da resposta
  >     do servidor, com três motivos novos (`DestinationBlocked`,
  >     `RedirectRefused`, `UnexpectedResponse`), e o log do `apps/workers` não
  >     traz mais a mensagem da exceção;
  >   - a Url é validada como http ou https, sem usuário e senha.
- **Advisories:** os dois ficam em rascunho até existir uma versão com a correção. O
  dono publica cada um depois da versão que o contém estar implantada; o
  `GHSA-42ww-gjh2-q7x8` (S1) já tem a "Correção proposta" revista para não citar este, e
  a referência entre os dois pode voltar depois que este for publicado.

### D13. O que a #161 herda, e revisa depois do merge

- **A guarda de destino na URL de token:** o cliente do endpoint de token usa o
  mesmo `GuardedConnect` da lib, com `UseProxy = false` e as mesmas opções.
- **A política de redirect:** os clientes MCP já não seguem redirect, então o
  `McpOAuthBearerHandler` não vê mais o salto. Os cenários do requisito "Access
  token não acompanha redirect do servidor MCP" passam a ser "3xx → `RedirectRefused`",
  e o guarda 13.20 de lá é refeito sobre o handler sem redirect.
- **O texto de `AccessTokenRejected`:** não cita mais redirect como causa possível.
- **Os motivos:** os cinco motivos novos da #161 entram depois dos três daqui, no
  mesmo enum e no mesmo `Record`.
- **A mensagem sem conteúdo da resposta (D8)** vale para as falhas do endpoint de
  token.

A #161 revê isso no portão 0.8 dela, corrige o design (convenção 9) e, se um texto
de tela mudar, pede nova versão do protótipo dela.

### D14. Portões

- **S1 mesclado e a branch refeita sobre a `main` com ele (0.1, 0.2).** O S1 muda o
  requisito "Atualização de servidor MCP" de `mcp-server-catalog`, dois requisitos
  de `mcp-server-catalog-ui` e o `McpServerEndpoints`. Esta change não modifica
  requisito vivo, só acrescenta (`## ADDED`), e o `McpServerEndpoints` recebe a regra
  do formato ao lado da do S1.
- **Protótipo aprovado (0.3). Cumprido em 30/11/2026** (versão `1795996961-3745`,
  sem divergência). Os motivos novos e os textos mudam a tela. O apply
  do frontend esperava o protótipo aprovado pelo dono, a partir de
  `design/BRIEFING-PROTOTIPO.md` (com as duas respostas do dono de 29/11/2026: sem
  orientação própria para a Url salva fora do formato, sem atalho no redirect
  recusado). O backend pode começar antes, porque os textos da
  `message` são da API; se o protótipo mudar um texto, o D8 e as specs são
  corrigidos antes do grupo 4.

### D15. A Url é gravada e usada sem os espaços das pontas (decisão do dono, 30/11/2026)

A regra do S1 compara a Url sem os caracteres de espaço das pontas, com uma lista
explícita. O formato (D1) passou a valer sobre a Url, e os dois tinham de concordar no
mesmo valor. A decisão:

- **a lista vive na lib** (`McpUrlRules.EdgeSpaceCharacters`), uma só para a regra do S1
  (`McpServer.UrlChanged`) e para o formato. O `apps/frontend` mantém a cópia dele
  (`utils/urlChanged.ts`), e um teste de acordo da lib lê o arquivo do frontend e reprova
  se as duas divergirem (convenção 11);
- **o cadastro e a atualização gravam a Url aparada**, e o teste não salvo usa a Url
  aparada. O formato é validado sobre esse valor;
- **uma linha salva antes desta regra, com espaço nas pontas, é aparada na leitura**: o
  re-teste, a descoberta, o vínculo e a execução conectam na Url aparada, e o formato é
  reconferido sobre ela. Nada é migrado; a linha só muda de valor gravado quando for
  editada. O censo do D12 passa a listar essas linhas;
- **U+FEFF e U+0085 não estão na lista** (V10 do S1: o `Trim()` do .NET e o `trim()` do
  navegador discordam neles) e não saem das pontas. No **início** da Url, a `Uri` os
  recusa, e a Url responde 400 em `url` pelo formato. No **fim**, a `Uri` os aceita, o
  formato passa, e vale a regra do S1: contam como mudança da Url, e sem credencial nova
  a atualização responde 400 em `credential`.

**O que muda no S1:** um caso da tabela do `McpServerUrlChangeTests` troca de expectativa
(U+FEFF no início: de 400 em `credential` para 400 em `url`; `tasks.md`, 2.7). Os casos de
espaço nas pontas continuam 200, com a credencial mantida.

**Alternativa recusada (b):** validar o formato no valor como veio, sem aparar. Recusaria
Urls que a regra do S1 trata como iguais à salva, e o valor gravado continuaria diferente
do valor comparado: a Url que a conexão usa não seria a que a comparação considerou.

## Estrutura de pastas

```
libs/OutboundDestinations/                         # novo (D3)
  Buteco.OutboundDestinations.csproj
  DestinationPolicy.cs                             # classificação, listas do D4, normalização
  DestinationPolicyOptions.cs                      # AllowLoopback, AllowPrivateNetwork
  GuardedConnect.cs                                # fábrica do ConnectCallback (D2, D5)
  DestinationBlockedException.cs
  McpUrlRules.cs                                   # formato da URL (#317)
libs/OutboundDestinations.Tests/                   # novo
  DestinationPolicyTests.cs                        # cada faixa, mapeado, NAT64, limites
  GuardedConnectTests.cs                           # resolvedor falso: misto, todos aceitos, recusado
  McpUrlRulesTests.cs
apps/api/src/Buteco.Api/
  Program.cs                                       # handler primário do McpConnectionTester (D2, D6, D7)
  McpServers/Connectivity/McpConnectionTester.cs   # classificação e textos do D8; BuildTransport no try
  McpServers/Connectivity/McpConnectionTestFailureReason.cs  # três motivos (D9)
  McpServers/Connectivity/McpDestinationsOptions.cs          # liga Mcp:Destinations à lib
  McpServers/Endpoints/McpServerEndpoints.cs       # 400 em url (#317)
apps/api/tests/Buteco.Api.Tests/
  McpServerDestinationTests.cs                     # guarda, redirect, sentinela de corpo, opções
  McpServerUrlFormatTests.cs                       # #317 nas três rotas
apps/workers/src/Buteco.Workers/
  Mcp/McpTransportFactory.cs                       # handler com a guarda, sem proxy, sem redirect
  Mcp/McpToolSetResolver.cs                        # log sem a exceção (D11)
  Mcp/McpFailureClassifier.cs                      # novo: motivo e categoria para o log
  Mcp/McpDestinationsOptions.cs
apps/workers/tests/Buteco.Workers.Tests/
  McpToolSetResolverDestinationTests.cs            # guarda, redirect, log sem sentinela
apps/frontend/src/features/mcp-servers/
  types/mcpServer.ts                               # união com os três motivos
  components/ConnectionTestResultAlert.tsx         # orientações (protótipo)
  components/ConnectionTestResultAlert.test.tsx
apps/api/src/Buteco.Api/appsettings.Development.json         # AllowLoopback = true (D10)
apps/workers/src/Buteco.Workers/appsettings.Development.json # AllowLoopback = true (D10)
apps/api/Dockerfile, apps/workers/Dockerfile, deploy/migrate/Dockerfile  # COPY da lib (V13)
docs/configuration.md                              # Mcp:Destinations:* nos dois apps
docs/deployment.md                                 # proxy (D6), loopback e rede privada (D10)
docs/conventions.md, docs/architecture.md, docs/development.md  # a lib nova (V13)
openspec/changes/mcp-destino-das-requisicoes/design/BRIEFING-PROTOTIPO.md
```

## Risks / Trade-offs

- **[Rede privada permitida por padrão: o teste distingue "recusada" de "tempo
  esgotado" num destino interno]** → aceito pela direção do dono, porque o texto é
  só a categoria e nenhum conteúdo volta, com a recomendação de desligar em
  `docs/deployment.md`. Contraparte: `AllowPrivateNetwork = false`
  recusa antes de qualquer socket, com o cenário "Rede privada restringida é
  recusada" e o guarda G8. Quem desliga a opção deixa de expor qualquer diferença
  de resposta entre endereços da rede privada: todos saem com o mesmo motivo e a
  mesma mensagem, sem tentativa de conexão.
- **[Servidor que funcionava por redirect para de funcionar]** → `RedirectRefused`
  com a orientação, o censo da tarefa 9.1 e a entrada do `CHANGELOG`. Contraparte: cenário
  "Redirect não é seguido" e guarda G5.
- **[Resposta de DNS mista recusa um servidor legítimo]** → raro (D5). Contraparte:
  cenário "Nome com um endereço bloqueado é recusado inteiro" e guarda G3; o texto
  diz que nenhuma requisição foi feita.
- **[Proxy do ambiente contornaria a guarda]** → `UseProxy = false` (D6).
  Contraparte: teste de acordo com o registro real dos dois apps (convenção 11),
  guarda G4.
- **[Instalação que só sai à internet por proxy perde os servidores MCP externos]**
  → BREAKING aceito pelo dono (D6), no `CHANGELOG` e em `docs/deployment.md`, com o
  caminho futuro no D6. Contraparte: o cenário "Proxy do ambiente não é usado" e o
  G4 provam o comportamento que a nota descreve.
- **[Servidor MCP cadastrado em `localhost` para de funcionar em produção]** → o
  padrão `false` do D10 e o censo da 9.1. Contraparte: o cenário "Loopback é recusado
  por padrão", o teste do padrão sem `Development`, e o G13.
- **[Uma atualização do `Microsoft.Agents.AI` passaria o corpo de erro ao modelo]**
  (V11) → o padrão `IncludeDetailedErrors = false`. Contraparte: os cenários
  "Resposta HTTP de erro do tools/call não chega ao modelo" e "Erro JSON-RPC do
  tools/call não chega ao modelo", e o G12.
- **[Os dois apps com valores de opção diferentes]** → documentado. Contraparte:
  cada app tem o próprio cenário de opção; a divergência é de configuração, não de
  código.
- **[A lista do D4 envelhece]** (provedor novo de metadados) → a lista tem fonte por
  linha e vive num lugar só (D3). Contraparte: `DestinationPolicyTests` com um caso
  por faixa.
- **[Diagnóstico pior para o operador sem a mensagem do servidor]** → o status e a
  categoria ficam, e o operador que administra o servidor MCP lê o log dele.
  Contraparte: cenários de cada linha do D8.

## Guardas (convenção 15)

| guarda | defeito reintroduzido | teste que reprova |
|---|---|---|
| G1 | sem `ConnectCallback` nos clientes | `apps/api` e `apps/workers`: o destino de metadados por resolvedor falso não sai `DestinationBlocked` |
| G2 | sem a normalização do mapeado | lib: `::ffff:169.254.169.254` aceito |
| G3 | filtrar em vez de recusar todos | lib: resposta mista conecta |
| G4 | `UseProxy = true` | acordo com o registro real: o handler dos dois apps |
| G5 | `AllowAutoRedirect = true` | `apps/api` e `apps/workers`: o 307 chega ao destino final |
| G6 | `message` com `exception.Message` | `apps/api`: a sentinela do corpo aparece no resultado e no 502 |
| G7 | `LogWarning(exception, …)` | `apps/workers`: a sentinela aparece no log |
| G8 | opção ignorada | `apps/api` e `apps/workers`: loopback e privada aceitos com `false`, e loopback recusado com `true` |
| G9 | motivo novo sem orientação | `apps/frontend`: `tsc` e o teste do alerta |
| G10 | sem a regra do formato | `apps/api`: as três rotas aceitam `ftp:` e userinfo |
| G11 | sem a reconferência do formato na conexão **e** com o `BuildTransport` fora do `try` (o defeito da #317) | `apps/api`: o 500 volta com URL salva fora do formato |
| G12 | `IncludeDetailedErrors = true` na montagem da execução | `apps/workers`: a sentinela do `tools/call` chega ao modelo e à sessão |
| G13 | `AllowLoopback` com padrão `true` | `apps/api` e `apps/workers`: o teste do padrão sem `Development` |
| G14 | 6to4 sem a classificação pelo IPv4 embutido, e Teredo aceito | lib: `2002:a9fe:a9fe::1` e `2001:0:…` aceitos |
| G15 | o transporte entregando a requisição em `2.0` com `RequestVersionOrHigher` (simulado por um handler de teste antes do primário) | `apps/api` e `apps/workers`: o acordo com o handler real vê outra versão ou política |
| G16 | `RedirectRefused` só para os 3xx com `Location` | `apps/api`: o 304 e o 307 sem `Location` saem com outro motivo |
| G17 | gravar a Url como veio, no cadastro e na atualização (D15) | `apps/api`: o valor persistido tem o espaço das pontas |
| G18 | validar o formato antes de aparar (D15) | `apps/api`: Url com espaço Unicode nas pontas recebe 400 em `url` |
| G20 | o texto do handshake no erro depois do handshake (a classificação ignora que o handshake foi aceito) | `apps/api`: a descoberta e o 502 do vínculo dizem "recusou o handshake" quando foi o `tools/list` |
| G19 | a guarda perde a causa da falha de DNS (lança uma exceção genérica no lugar da `SocketException`) | `apps/api` e `apps/workers`: um nome inexistente, pelo caminho de produção, sai com outra categoria que não a de DNS |

## Migration Plan

0. Portões do D14.
1. `libs/OutboundDestinations` e testes.
2. `apps/api`: handler, formato, classificação e textos, motivos.
3. `apps/workers`: a V11 medida, handler, log.
4. `apps/frontend`: motivos e orientações, depois do protótipo aprovado.
5. Docs, guardas, suítes, `02` e `CHANGELOG` (`[Unreleased]`), archive, PR com
   autorização do dono.

A versão que leva a correção e a publicação do advisory são decisões do dono, tomadas
depois (D12).

Rollback: reverter o PR. Nada é migrado.

## Open Questions

Nenhuma aberta. A Open Question 1 (o formato da Url contra o `trim` do S1) foi fechada
pelo dono em 30/11/2026 pela opção (a): D15.

## Divergências da implementação (convenção 9)

Nenhuma muda uma decisão, um requisito ou a tabela de guardas. São de forma:

- **As opções.** O design previa um `McpDestinationsOptions` em cada app. Os dois apps
  ligam a seção `Mcp:Destinations` direto ao `DestinationPolicyOptions` da lib: as duas
  propriedades são as mesmas, e uma classe por app só copiaria os campos.
- **A lib ganhou `GuardedConnect.CreateHandler`**, que devolve o `SocketsHttpHandler`
  com a guarda, `UseProxy = false` e `AllowAutoRedirect = false`. Os dois apps e a
  #161 montam o handler pelo mesmo ponto; o `apps/workers` acrescenta o
  `PooledConnectionLifetime` e o `ConnectTimeout` que já tinha.
- **Os pontos de teste da lib:** `DestinationResolver` (o DNS) e `DestinationConnector`
  (a abertura do socket) são delegates injetáveis. Em produção ficam nulos e valem o
  `Dns.GetHostAddressesAsync` e o `Socket.ConnectAsync`; um `DestinationResolver`
  registrado no contêiner (só nos testes) troca o DNS.
- **A classificação do `apps/api`** ficou num arquivo próprio,
  `McpServers/Connectivity/McpFailureClassification.cs`, com os textos do D8 como
  constantes; o `McpConnectionTester` só a chama.
- **O log do `apps/workers`** registra também a categoria do destino recusado
  (`AlwaysBlocked`, `Loopback`, `PrivateNetwork`), sem o endereço, como o D5 previa para
  o log.
- **O cenário "Proxy do ambiente não é usado"** é provado pelo acordo com o registro real
  dos dois apps (`UseProxy = false`, convenção 11) e pela V7, e não por um teste com
  `HTTP_PROXY` no processo: o `HttpClient.DefaultProxy` é lido uma vez por processo, e
  mudá-lo num teste afetaria os outros.
- **"Rede privada é permitida por padrão"** é provado na lib (`GuardedConnectTests`: o
  conector recebe `10.0.0.5`), e não ponta a ponta no `apps/api`: um endereço privado que
  não responde deixaria o teste esperando o timeout do sistema operacional, porque o
  cliente do `apps/api` não tem `ConnectTimeout`.
- **O G11 estava descrito errado** (achado na demonstração, 30/11/2026). Só com o
  `BuildTransport` fora do `try`, os 7 testes do formato passam: a reconferência do
  formato roda antes e devolve o `Unknown` com o texto fixo, então o transporte nunca vê
  a URL inválida. O defeito da #317 é o par, a falta da reconferência e o transporte
  fora do `try`; com os dois, o 500 volta e o teste reprova. Sem a reconferência e com o
  transporte dentro do `try`, a falha sai como `Unknown` com o texto genérico, e o teste
  também reprova (a mensagem muda). O `try` passa a ser defesa em profundidade, sem
  guarda própria. A tabela de guardas foi corrigida.
- **A regra da lib em `scripts/selecionar-testes.py` (tarefa 1.7, opcional) não foi
  escrita.** O script não trata nenhuma `lib`: a `libs/ProviderCatalog` também cai em
  "não reconhecido" e seleciona tudo (`scripts/tests/selecao-esperada.md`). A
  `libs/OutboundDestinations` fica no mesmo critério.
- **"Loopback é recusado por padrão" no `apps/api`** é provado em duas partes: a
  configuração sem o `appsettings.Development.json` deixa `AllowLoopback = false`
  (teste que lê os arquivos do app), e o app com a opção desligada recusa o loopback
  (`McpServerRestrictedDestinationTests`). O `WebApplicationFactory` roda no ambiente
  `Development`.

- **A falha de DNS pela guarda, medida (30/11/2026, a pedido do dono).** A resolução do
  nome acontece dentro do `ConnectCallback`, e a suspeita era a falha chegar à
  classificação como `ConnectionError`. Não chega: com o handler da lib e o resolvedor
  padrão, um nome inexistente sai como `HttpRequestException` com `NameResolutionError`,
  direto e pelo SDK MCP, no macOS e no Linux (contêiner do SDK do .NET 10), igual a um
  `SocketsHttpHandler` sem guarda: o handler classifica pela `SocketException` que o
  callback deixa subir. O texto do D8 está certo. O teste que cobria o cenário, porém,
  lançava a exceção já classificada por um handler falso (convenção 11): entraram dois
  testes pelo caminho de produção inteiro, sem o resolvedor de teste
  (`McpConnectionTesterDnsTests` no `apps/api`, e o do log no `apps/workers`), e o guarda
  G19. Uma primeira forma do G19 (a `SocketException` dentro de uma `IOException`) passou
  verde, porque o handler acha a causa na cadeia; o defeito que produz o sintoma é perder
  a causa.

## Divergências do protótipo

Protótipo aprovado pelo dono em 30/11/2026: canvas
https://claude.ai/artifact/2ZZxw4t8QWD8xn4LfehU1t, versão `1795996961-3745`, copiado
em `design/` (`design/PROTOTIPO.md`). Conferência frase a frase contra o D8 e as
specs (convenção 13), em 30/11/2026: os textos de produto dos quatro quadros (as
sete orientações, as dez mensagens da API que eles mostram e o erro do campo Url)
são, letra por letra, os do D8, do D9 e dos deltas, com o status de exemplo (307,
500) no lugar de `{status}`. O que não está no D8 é das telas de hoje e confere com
os componentes reais: "Falha na conexão", "testado às … · resultado não é
persistido" (`ConnectionTestResultAlert`), "Atualizar" e "Tentar novamente"
(`McpServerToolsCatalog`), "N selecionadas", "Ocultar tools" e "N servidor
vinculado · …" (`AgentMcpServerRow`, `AgentToolsTab`), e o título do 502 ("Não foi
possível validar as tools do servidor MCP {id}.", `AgentMcpBindingEndpoints`).

| # | quadro | o que difere | decisão |
|---|---|---|---|
| — | — | nenhuma divergência de texto nem de comportamento | — |

O que é ilustração e não vira produto: as legendas de cada estado, o cabeçalho do
detalhe e a linha do servidor como composições simplificadas, a Url de exemplo
`http://localhost:8080/mcp` e o id de exemplo no título do 502.

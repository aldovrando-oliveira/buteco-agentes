Os artefatos, os commits e o PR citam o achado só pelo identificador
(`GHSA-3j3v-pm5v-5jqv`) e pelo componente (`apps/api`, `apps/workers`), e descrevem
cada regra como comportamento, sem reprodução (convenção 23, exceção de segurança).

## 0. Portões (D14)

- [x] 0.1 [todos] **S1 mesclado** (#316, change `mcp-edicao-servidor-url`) e esta
  branch refeita sobre a `main` que o contém. Critério: `git merge-base
  --is-ancestor <commit do merge do S1> HEAD` sai 0.
  **Cumprido em 30/11/2026:** merge do PR #321 em `1a343c4`; branch trazida por
  fast-forward (artefatos com os sha256 iguais antes e depois), e o critério sai 0.
- [x] 0.2 [docs, apps/api, apps/workers] **Deltas e arquivos refeitos sobre a `main`
  com o S1.** Critério, as três coisas:
  - `openspec validate mcp-destino-das-requisicoes --strict` passa. O único
    `## MODIFIED` é o requisito "Atualização de servidor MCP" de `mcp-server-catalog`,
    copiado da spec viva da `main` com o S1 (D15, decisão do dono de 30/11/2026), e o
    `diff` entre os dois mostra só a frase da Url gravada aparada e os dois cenários
    novos (medido em 30/11/2026: 1 linha trocada, 14 acrescentadas);
  - nenhum requisito ADDED repete o nome de um requisito vivo de
    `mcp-server-catalog`, `mcp-server-catalog-ui` ou `mcp-tool-execution`
    (`grep "^### Requirement"` nos dois lados);
  - `git diff 00e5afc <merge do S1> -- apps/api/src/Buteco.Api/McpServers/Endpoints/McpServerEndpoints.cs
    apps/api/src/Buteco.Api/McpServers/Connectivity/McpConnectionTester.cs
    apps/workers/src/Buteco.Workers/Mcp/` é relido, e a V1 do design é corrigida
    (convenção 9) se o S1 mudou algo além da regra da URL na edição.
  **Cumprido em 30/11/2026, sobre `1a343c4`:** o `validate --strict` passa (na época,
  sem `## MODIFIED`; o `MODIFIED` do D15 entrou depois, pelo critério acima); nenhum nome ADDED repete requisito vivo (0 nas
  três capabilities); o `diff` do S1 nos três caminhos toca só o
  `McpServerEndpoints` (o 400 com a mensagem de URL mudada na edição, mais 10
  linhas), e o `McpConnectionTester` e `apps/workers/…/Mcp/` não mudaram. A V1 não
  muda.
- [x] 0.3 [apps/frontend] **Protótipo aprovado pelo dono**, a partir de
  `design/BRIEFING-PROTOTIPO.md`, copiado sem edição para `design/` com os sha256
  conferidos e `design/PROTOTIPO.md`. Antes dele, nenhuma tarefa do grupo 4. Se um
  texto mudar, o D8 e as specs são corrigidos antes.
  **Cumprido em 30/11/2026:** versão `1795996961-3745`, os cinco arquivos copiados
  sem edição com os sha256 conferidos (`design/PROTOTIPO.md`), e a conferência frase
  a frase sem divergência (`design.md`, "Divergências do protótipo").
- [x] 0.4 [docs] Decisões do dono nas Open Questions 1 a 3 do design (29/11/2026):
  #317 e #318 juntas; `CHANGELOG` explícito; `AllowLoopback = false` por padrão e
  `AllowPrivateNetwork = true` (D10).

## 1. libs/OutboundDestinations

- [x] 1.1 [libs] Projeto `libs/OutboundDestinations` (`Buteco.OutboundDestinations`),
  `net10.0`, sem dependência fora do BCL, e `libs/OutboundDestinations.Tests`,
  referenciado por `apps/api` e `apps/workers`.
- [x] 1.2 [libs] `DestinationPolicy`: normalização (mapeado, NAT64, 6to4) e as
  listas do D4, com a fonte de cada faixa no comentário. `DestinationPolicyOptions`,
  com `AllowLoopback = false` e `AllowPrivateNetwork = true` por padrão.
- [x] 1.3 [libs] `GuardedConnect.Create(options, resolver)`: resolve, classifica
  todos, recusa inteiro (D5), conecta no `IPEndPoint` normalizado;
  `DestinationBlockedException`.
- [x] 1.4 [libs] `McpUrlRules.IsAccepted`: URI absoluta, `http`/`https`, sem userinfo.
- [x] 1.5 [libs] Testes: um caso por faixa do D4, os limites de cada faixa (primeiro
  e último endereço, e o vizinho de fora), mapeado, NAT64, 6to4, IPv4 compatível,
  Teredo, as formas decimal, hexa e octal pela `Uri`, resolução mista, todos
  aceitos, as duas opções e os padrões; formato da URL.
  **Medido em 30/11/2026:** `libs/OutboundDestinations.Tests` 109 de 109.
- [x] 1.6 [deploy] As duas linhas `COPY` da lib (o `.csproj` antes do `restore`, o
  código depois) em `apps/api/Dockerfile`, `apps/workers/Dockerfile` e
  `deploy/migrate/Dockerfile`; build das três imagens (V13).
  **Medido em 30/11/2026:** as três imagens construídas (`api` 65 s, `workers` 53 s, migrator 162 s; depois da D15, 33 s, 19 s e 128 s; no fechamento, 29 s, 18 s e 107 s); a `Buteco.OutboundDestinations.dll` está em `/app` nas do `api` e do `workers`.
- [ ] 1.7 [scripts] Regra de `libs/OutboundDestinations` em
  `scripts/selecionar-testes.py` (os testes da lib, do `apps/api` e do
  `apps/workers`), com o caso em `scripts/tests/selecao-esperada.md` e o
  `test_selecionar_testes.py` verde. Opcional: sem ela, um diff na lib seleciona
  tudo.
  **Não feita (opcional), 30/11/2026:** o script não trata nenhuma `lib` (a `libs/ProviderCatalog` também cai em "não reconhecido"); a nova fica no mesmo critério (design, "Divergências da implementação").

- [x] 1.8 [libs] NAT64 de uso local (`64:ff9b:1::/48`, RFC 8215) em rede privada (decisão do
  dono, 30/11/2026), com o caso dentro, os limites e os vizinhos de fora em
  `DestinationPolicyTests`. Lib: 126 de 126.

## 2. apps/api

- [x] 2.1 [apps/api] `McpServerEndpoints`: 400 em `url` nas três rotas, com a mensagem
  da spec (#317), ao lado da regra do S1.
- [x] 2.2 [apps/api] `Program.cs`: handler primário do cliente `McpConnectionTester`
  como `SocketsHttpHandler` com `GuardedConnect`, `UseProxy = false`,
  `AllowAutoRedirect = false`; `McpDestinationsOptions` ligado a
  `Mcp:Destinations`; `AllowLoopback: true` em `appsettings.Development.json`.
- [x] 2.3 [apps/api] `McpConnectionTester`: `McpUrlRules` reconferido e
  `BuildTransport` dentro do `try`; classificação e textos do D8 nos dois métodos;
  nenhum `exception.Message` no resultado.
- [x] 2.4 [apps/api] `McpConnectionTestFailureReason`: `DestinationBlocked`,
  `RedirectRefused`, `UnexpectedResponse`.
- [x] 2.5 [apps/api] Testes `McpServerUrlFormatTests`: as três rotas com `abc`,
  `ftp:`, userinfo; a URL salva fora do formato no re-teste e na descoberta (200 com
  `Unknown`, nunca 500).
- [x] 2.6 [apps/api] Testes `McpServerDestinationTests`, com resolvedor falso e o
  servidor MCP falso: cada cenário de "Destino", "Redirect" e "Resultado" da spec,
  inclusive o 502 do vínculo com a sentinela e o proxy do ambiente; teste de acordo
  que lê o handler do cliente nomeado registrado pelo `Program.cs` real (convenção
  11); teste do padrão `AllowLoopback = false` com a configuração sem
  `Development`; a faixa 300 a 399 do `RedirectRefused` (V15), com o 304 e o 307 sem
  `Location`; o acordo da versão HTTP: as requisições do SDK chegam ao handler
  primário real em `1.1` com `RequestVersionOrLower` (V16).

- [x] 2.7 [apps/api] **D15:** a lista de espaços das pontas na lib
  (`McpUrlRules.EdgeSpaceCharacters`, `TrimEdges`), usada pela regra do S1
  (`McpServer.UrlChanged`) e pelo formato; o cadastro, a atualização e o teste não salvo
  aparam a Url antes de validar e gravam ou usam a aparada; o `McpConnectionTester` apara
  a linha salva na leitura. **Uma expectativa do S1 trocou** (`McpServerUrlChangeTests`):
  - U+FEFF no início da Url, credencial em branco. **Antes:** caso da tabela
    `Update_BearerToken_WithBlankCredential_KeepsOnlyWhenTheUrlIsTheSame`, 400 em
    `credential` com "A Url do servidor MCP mudou…" e o registro intacto. **Depois:** o
    caso sai da tabela e vira `Update_WithFeffAtTheStart_IsRejectedByTheUrlFormat_AndKeepsTheRecord`,
    400 em `url` com "Informe uma URL absoluta http ou https, sem usuário e senha." e o
    registro intacto.
  - Os dois casos de espaço Unicode nas pontas (U+00A0 com U+3000, U+2028 com U+205F),
    que reprovavam com o formato antes de aparar, voltam a 200 com a credencial mantida,
    sem mudar a asserção. Nenhum outro teste do S1 mudou.
- [x] 2.8 [apps/api] Testes da D15 em `McpServerUrlFormatTests`: o cadastro e a edição
  gravam a Url aparada (o valor persistido, e não só o status), o teste não salvo conecta
  na Url aparada, e a linha salva com espaço nas pontas é aparada na leitura.
- [x] 2.9 [libs] Teste de acordo `EdgeSpaceListAgreementTests`: lê o
  `apps/frontend/.../utils/urlChanged.ts` e compara a lista com a da lib; U+0085 e U+FEFF
  fora das duas. Testes de `TrimEdges` e da posição de U+FEFF e U+0085 em
  `McpUrlRulesTests`. Lib: 121 de 121.

- [x] 2.10 [apps/api] Falha de DNS pelo caminho de produção (convenção 11): teste
  `McpConnectionTesterDnsTests`, com o handler da lib, o resolvedor padrão e a
  classificação real; um nome `.invalid` sai `HostUnreachable` com "O nome do servidor
  não foi encontrado (DNS)." (medido: `NameResolutionError` no macOS e no Linux).

- [x] 2.11 [apps/api] Erro JSON-RPC depois do handshake aceito (decisão do dono,
  30/11/2026): a descoberta e o 502 do vínculo dizem "O servidor MCP aceitou a conexão, mas
  recusou a listagem de tools."; erro no handshake continua com o texto de hoje, em todos
  os caminhos. Testes em `McpServerResultMessageTests` (descoberta, 502 do vínculo, e o
  handshake recusado na descoberta), 24 de 24.

## 3. apps/workers

- [x] 3.1 [apps/workers] **Medir a V11** (29/11/2026, na proposta): o corpo de uma
  resposta de erro do `tools/call` não chega ao modelo nem à sessão ("Error:
  Function failed."). Não é escopo novo; ganha o guarda da 3.5.
- [x] 3.2 [apps/workers] `McpTransportFactory.AddHttpClient`: `GuardedConnect`,
  `UseProxy = false`, `AllowAutoRedirect = false`, mantidos o
  `PooledConnectionLifetime` e o `ConnectTimeout`; `McpDestinationsOptions`;
  `AllowLoopback: true` em `appsettings.Development.json`.
- [x] 3.3 [apps/workers] `McpFailureClassifier` e os dois `LogWarning` do
  `McpToolSetResolver` sem a exceção (D11); `McpUrlRules` reconferido antes de montar
  o transporte.
- [x] 3.4 [apps/workers] Testes `McpToolSetResolverDestinationTests`: os cenários de
  destino, redirect e log do `apps/workers`, com o coletor de log, o acordo com o
  registro real do `AddHttpClient`, o padrão `AllowLoopback = false` e o acordo da
  versão HTTP (V16).
- [x] 3.6 [apps/workers] D15 na execução: o `McpToolSetResolver` apara a linha salva antes
  de reconferir o formato e de montar o transporte; teste
  `ResolveAsync_SavedUrlWithEdgeSpaces_IsTrimmedOnRead`.
- [x] 3.7 [apps/workers] Falha de DNS pelo registro real com o resolvedor padrão: o log
  traz `HostUnreachable` e `NameResolutionError`
  (`ResolveAsync_NameThatDoesNotExist_ThroughTheRealGuard_LogsNameResolutionError`).
- [x] 3.8 [apps/workers] O log do erro JSON-RPC no `tools/list` não afirma handshake: a linha
  é "Não foi possível listar as tools do McpServer …", com o motivo `UnexpectedResponse` e a
  exceção `McpProtocolException` (teste
  `ResolveAsync_ToolsListJsonRpcError_LogsWithoutTheServerMessage`). Nada a ajustar.
- [x] 3.5 [apps/workers] Teste da falha de chamada de tool com a montagem real do
  `AgentExecutionService` e o servidor MCP falso: HTTP 500 e erro JSON-RPC no
  `tools/call` com sentinela; a sentinela não chega ao modelo nem à sessão
  persistida.

## 4. apps/frontend (depois do portão 0.3)

- [x] 4.1 [apps/frontend] `McpConnectionTestFailureReason` com os três motivos, e as
  orientações no `ConnectionTestResultAlert`, com os textos do protótipo aprovado.
- [x] 4.2 [apps/frontend] Conferir os consumidores da V10 (`McpServerForm`,
  `McpServerDetailPage`, `McpServerToolsCatalog`, `AgentToolsTab`,
  `AgentMcpServerRow`) e o erro do campo Url vindo do 400.
- [x] 4.3 [apps/frontend] Testes: uma orientação por motivo novo; o erro do formato no
  campo Url.
- [ ] 4.4 [apps/frontend] Conferência visual na homologação depois do merge (como no
  S1, decisão do dono de 25/11/2026); ajuste vira bug, por issue própria.

## 5. Documentação

- [x] 5.1 [docs] `docs/configuration.md`: `Mcp:Destinations:AllowLoopback` e
  `AllowPrivateNetwork` nas tabelas do `apps/api` e do `apps/workers`, com o padrão,
  o valor de desenvolvimento, o efeito, a nota de valor igual nos dois, a
  recomendação de desligar a rede privada e o `Mcp__Destinations__AllowLoopback` de
  quem roda o compose de produção na própria máquina.
- [x] 5.2 [docs] `01-ARQUITETURA_E_CONVENCOES.md`, `docs/conventions.md` (árvore e o
  "único caso" de `lib`), `docs/architecture.md` e `docs/development.md` (comando de
  teste da lib): `libs/OutboundDestinations`, com a justificativa do D3.
- [x] 5.3 [docs] `docs/deployment.md`: o limite do proxy de saída (D6), o loopback
  recusado por padrão e a recomendação de desligar a rede privada (D10), e o censo
  da 9.1.

## 6. Guardas (convenção 15)

Cada guarda é demonstrado reprovando com o defeito reintroduzido e restaurado, com o
resultado registrado aqui.

- [x] 6.1 G1: sem `ConnectCallback` nos dois clientes.
  **Reprovou:** `apps/api` 9 de 13 (refeito com a saída inteira em arquivo, 30/11/2026), `apps/workers` 4 de 36.
- [x] 6.2 G2: sem a normalização do mapeado.
  **Reprovou:** lib, 4 (`::ffff:10.0.0.5`, `::ffff:127.0.0.1`, `::ffff:169.254.169.254` e o literal mapeado no `GuardedConnect`).
- [x] 6.3 G3: filtrar a resolução mista em vez de recusar.
  **Reprovou:** lib, 2 (resolução mista e loopback com dois endereços).
- [x] 6.4 G4: `UseProxy = true` nos dois registros.
  **Reprovou:** o acordo do handler nos dois apps.
- [x] 6.5 G5: `AllowAutoRedirect = true` nos dois clientes.
  **Reprovou:** o acordo do handler e o redirect nos dois apps (o destino final recebeu a requisição).
- [x] 6.6 G6: `message` com `exception.Message` no `McpConnectionTester`.
  **Reprovou:** `apps/api`, 18 de 21 de `McpServerResultMessageTests` (a sentinela aparece no resultado; refeito com a saída inteira em arquivo, 30/11/2026).
- [x] 6.7 G7: `LogWarning(exception, …)` no `McpToolSetResolver`.
  **Reprovou:** `apps/workers`, 2 (a sentinela do corpo e a do DNS aparecem no log).
- [x] 6.8 G8: as opções ignoradas nos dois apps.
  **Reprovou:** `apps/api` 3 (loopback permitido no Development, redirect, rede privada restrita); `apps/workers` 3 (rede privada restrita, redirect, o timeout de conexão).
- [x] 6.9 G9: um motivo novo sem orientação no frontend.
  **Reprovou:** `tsc -b` (TS2741) e 1 teste do alerta.
- [x] 6.10 G10: sem a regra do formato no `McpServerEndpoints`.
  **Reprovou:** `apps/api`, 3 (`abc`, `ftp:`, userinfo no teste não salvo).
- [x] 6.11 G11: `BuildTransport` fora do `try`.
  **Descrito errado, corrigido (design, "Divergências da implementação"):** só o `BuildTransport` fora do `try` passou verde (7 de 7), porque a reconferência roda antes. Sem a reconferência, 1 reprovou; com os dois defeitos (a #317), o 500 volta e 1 reprovou.
- [x] 6.12 G12: `IncludeDetailedErrors = true` na montagem da execução.
  **Reprovou:** `apps/workers`, os 2 casos da 3.5; a sentinela chegou ao modelo ("Response body: …" e "Request failed (remote): …").
- [x] 6.13 G13: `AllowLoopback` com padrão `true`.
  **Reprovou:** `apps/api` (a configuração fora do Development) e `apps/workers` (o loopback com as opções padrão); a lib também (o teste dos padrões).
- [x] 6.14 G14: 6to4 sem a classificação pelo IPv4 embutido, e Teredo aceito.
  **Reprovou:** lib, 3 com o 6to4 sem classificação e 3 com o Teredo aceito.
- [x] 6.15 G15: a requisição entregue ao handler primário em `2.0` com
  `RequestVersionOrHigher` (handler de teste), nos dois apps.
  **Reprovou:** `apps/api` e `apps/workers`, 1 cada (`Expected: 1.1`, `Actual: 2.0`), com um handler temporário antes do espião, removido depois.
- [x] 6.17 G17: gravar a Url como veio. **Reprovou:** na atualização, 1 de 32
  (`Update_AddingOnlyAnEdgeSpace_KeepsTheCredential_AndStoresTheTrimmedUrl`); no
  cadastro, 1 de 32 (`Create_WithSpacesAtTheEdges_StoresTheTrimmedUrl`).
- [x] 6.18 G18: validar o formato antes de aparar (cadastro e atualização). **Reprovou:**
  3 de 32 (os dois casos de espaço Unicode da tabela do S1 e o cadastro aparado).
- [x] 6.20 G20: o texto do handshake no erro depois do handshake. **Reprovou:** `apps/api`,
  2 de 24 (a descoberta e o 502 do vínculo).
- [x] 6.19 G19: a guarda perde a causa da falha de DNS. **Reprovou:** `apps/api` 1 de 1
  e `apps/workers` 1 de 1. A primeira forma (a `SocketException` como causa de uma
  `IOException`) passou verde, e a reprova ficou registrada só com a causa perdida
  (design, "Divergências da implementação").
- [x] 6.16 G16: `RedirectRefused` só para os 3xx com `Location`.
  **Reprovou:** `apps/api`, 5 (300, 304, 305, 306 e 399).

## 7. Suítes e validação

- [x] 7.1 [libs] `libs/OutboundDestinations.Tests`, com o número medido.
  **Medido:** 109 de 109; depois da D15, 121 de 121; no fechamento (30/11/2026), 126 de 126.
- [x] 7.2 [apps/api] Suíte completa, com o número medido.
  **Rodada 1 (30/11/2026), descartada pela decisão pendente:** 1992 aprovados, 4
  reprovados, 1 ignorado, 1997. Uma foi a intermitente da #232
  (`KnowledgeBaseIndexingSummaryTests.SummaryQuery_CostDoesNotGrowWithNumberOfBases`,
  `Expected: 6`, `Actual: 4`; 2 de 2 sozinha; comentada na #232); as outras 3 eram o
  conflito com o `trim` do S1, fechado pela D15.
  **Rodada 2 (30/11/2026, depois da D15):** 2000 aprovados, 1 ignorado (a medição fora da
  suíte padrão), 2001 no total, em 481 s.
  **Rodada do fechamento (30/11/2026):** 2004 aprovados, 1 ignorado, 2005 no total, em
  495 s.
- [x] 7.3 [apps/workers] Suíte completa, com o número medido.
  **Medido em 30/11/2026:** 430 de 430, em 344 s; depois da D15, 431 de 431, em 343 s; no fechamento, 432 de 432, em 338 s.
- [x] 7.4 [apps/frontend] Suíte completa, `tsc -b`, `eslint`, com o número medido.
  **Medido em 30/11/2026:** 2855 de 2855 em 208 arquivos; `tsc -b`, `lint` e `build` verdes. Depois da D15 (só comentário no `urlChanged.ts`): 2855 de 2855, `lint`, `tsc -b` e `build` verdes. No fechamento: 2855 de 2855 em 208 arquivos, os três verdes.
- [x] 7.5 [docs] `openspec validate mcp-destino-das-requisicoes --strict` e
  `scripts/check-docs.py`.

## 8. Fechamento

- [x] 8.1 [docs] `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` antes do archive, com o
  que a implementação mediu, sem reprodução, com o texto do D12.
  Na entrada do `02`, uma linha que corrige o que a `main` afirma: a versão de correção
  isolada do S1, prevista no D8 e no grupo 8 da change arquivada
  `2026-11-25-mcp-edicao-servidor-url` e na entrada dela no `02`, não foi feita, porque o
  dono decidiu em 30/11/2026 que versão só se fecha a pedido dele; a correção do S1 sai na
  versão que ele fechar. A change arquivada não é editada.
- [ ] 8.2 [todos] Archive com sync das specs; commit local; push e PR com `Closes
  #320`, `Closes #317` e `Closes #318` só com a autorização do dono.
  **Em 30/11/2026:** archive com sync e commit local feitos; push e PR esperam a autorização do dono.
- [ ] 8.3 [docs] No worktree da #161, marcar o portão 0.8 dela com o commit do merge.

## 9. Antes da versão e advisory (do dono; D12)

A correção termina no grupo 8: entra na `main` com a entrada em `[Unreleased]`. A versão
que a leva é decisão do dono, pedida por ele; esta change não prepara release.

- [ ] 9.1 [todos] Pré-requisito de quando o dono pedir a versão que leva esta correção:
  o censo dos servidores do piloto pela consulta do D12 (SQL de leitura), e o re-teste de
  cada servidor ativo na homologação com a build da `main`, que pega o que a consulta não
  vê (nome que resolve para endereço bloqueado, dependência de redirect). O resultado
  decide o aviso dessa versão.
- [ ] 9.2 [docs] Publicação do advisory GHSA-3j3v-pm5v-5jqv, depois de a versão com a
  correção estar implantada (dono).

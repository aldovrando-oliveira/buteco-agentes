Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. A tela não muda:
não há portão de protótipo. O Open Question 1 do `design.md` foi fechado pelo dono em 06/12,
com as condições C1 a C3 verificadas nas tarefas 4.6, 8.7 e 8.8.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo;
- uma suíte de cada vez, nunca build junto; regra assimétrica de validade da rodada.

Regra de parada desta change (`design.md`, D9): se um teste existente precisar mudar além do
mapa de nomes do D2 e da montagem de argumento, **parar e avisar o dono**. Spec que precisar
mudar além do delta do D13 também é parada.

## 1. Verificações que a implementação reconfere antes de codificar

- [x] 1.1 [apps/api, apps/workers] Reconferir V1 a V5 do `design.md` na árvore do início da
  implementação: nenhum tipo renomeado recebe `ILogger<T>`; os nomes de `HttpClient`
  nomeados; `HasConversion<string>()` dos dois enums nos dois `AppDbContext`; ausência de
  OpenAPI; chamadores de `McpServer.Differs`. Se algo tiver mudado, corrigir o design antes
  (convenção 9).
  **Feito em 06/12, árvore `8d20ca1`:** V1, V2, V4 e V5 confirmados sem diferença (nenhum
  `ILogger<T>` de tipo renomeado; `HttpClientName` `"McpOAuthToken"` nos dois apps,
  `"McpToolExecution"` e `"McpConnectionTester"`; nenhum OpenAPI; `McpServer.Differs` chamado
  só pelo `UpdateMcpServerCommandHandler`, três vezes). V3 com uma correção de texto: o
  `apps/workers` não usa `HasConversion<string>()`, usa conversor próprio
  (`ToString()` na escrita, `ParseKnownAuthType`/`ParseKnownAuthMethod` na leitura), que
  também grava o nome do membro. A conclusão do V3 não muda; registrado nas divergências do
  `design.md`.
- [x] 1.2 [docs] Open Question 1 respondido pelo dono e registrado aqui: **sim, pode
  renomear pelo mapa do D2**, com as condições C1 (membros iguais), C2 (sem migração
  pendente) e C3 (contrato intacto) do `design.md`.

## 2. Baseline (antes de qualquer código; `design.md`, D12)

- [x] 2.1 [todos] Worktree limpo de `main` em `8d20ca1` para a baseline. Conferir carga
  (`uptime`, `podman ps`) antes de cada suíte.
  **Feito:** worktree `.claude/worktrees/341-baseline`, destacado em `8d20ca1`, limpo antes e depois de cada suíte. Carga conferida pelo `suite-341.sh` (cópia do `suite-167.sh`, só o cabeçalho muda) antes de cada suíte.
- [x] 2.2 [apps/workers] Escrever no worktree da change os dois testes de caracterização da
  impressão (D10: espaço nas pontas da URL de token; `resource` de `null` para `true`)
  **contra os tipos de hoje** e rodá-los na árvore da baseline: verdes, com a saída guardada.
  Eles descrevem o comportamento atual; só depois disso vão para o nome novo no grupo 5.
  **Feito:** os dois verdes na árvore da baseline, 2/2 em 126 ms (`caracterizacao.log` e `.trx` em `~/.cache/buteco-agents/autenticacao-de-saida-compartilhada/baseline/`); a cópia rodada saiu do worktree da baseline depois.
- [x] 2.3 [apps/api] Suíte completa do `apps/api` na baseline, saída inteira e `.trx` em
  `~/.cache/buteco-agents/autenticacao-de-saida-compartilhada/baseline/`, com threads
  efetivas lidas do `.trx`, veredito, duração e `CPU_Speed_Limit` mínimo e mediano.
  **Feito:** APROVADA, 2164 aprovados e 1 ignorado de 2165, 630 s, 6 threads (`.trx`), `CPU_Speed_Limit` mínimo 51 e mediano 58 (verde conta com a queda, regra assimétrica).
- [x] 2.4 [apps/workers] Suíte completa do `apps/workers` na baseline, mesmo formato.
  **Feito:** APROVADA, 488/488, 318 s, `CPU_Speed_Limit` mínimo e mediano 100.
- [x] 2.5 [tests] Suíte completa de `tests/CrossAppTaskStoreCompatibility.Tests` na
  baseline, mesmo formato.
  **Feito:** APROVADA, 10/10, 20 s, `CPU_Speed_Limit` mínimo e mediano 100.

## 3. apps/api — os tipos e as regras na pasta nova

- [x] 3.1 [apps/api] Criar `OutboundAuth/` e mover, com o mapa do D2: `OutboundAuthType`,
  `OAuthClientAuthMethod`, `OAuthClientCredentialsSettings`, `OutboundAuthHeaderRules`,
  `OAuthClientCredentialsRules`, `CredentialClearReason`, `UrlChangeCredentialPolicy`. Texto
  de mensagem, membros e atributos de JSON iguais.
- [x] 3.2 [apps/api] `OutboundAuthConfiguration` com `TargetId` no lugar de `McpServerId`
  (D6); `McpServers/Connectivity/McpServerAuth.FromSaved` com o corpo de hoje; os três
  handlers que chamam `FromSaved` passam a chamá-lo.
- [x] 3.3 [apps/api] `OutboundAuthValidation.Validate`, com o corpo de `ValidateAuthentication`
  e `ValidateOAuth` e o `OAuthInput`, e o parâmetro `defaultSendResource` (D3). Os três
  endpoints do MCP passam `true`.
- [x] 3.4 [apps/api] `OutboundCredentialBinding.Decide` e `Differs` (D4); `McpServer.UpdateDetails`
  com a mesma assinatura chama `Decide` e aplica; `McpServer.Differs` sai; o
  `UpdateMcpServerCommandHandler` usa o `Differs` novo.
- [x] 3.5 [apps/api] `UrlChangeCredentialPolicyResolver.ResolveAsync` com a condição do Admin
  de hoje (D4); o endpoint de atualização chama.
- [x] 3.6 [apps/api] `OutboundAuthHeaders.For` (D5); `McpConnectionTester.BuildTransport`
  atribui o retorno. `RejectsSavedCredential`, `RejectedCustomHeaderMessage` e o
  `LoggerMessage` do evento 3242 ficam no tester, iguais, com `auth.TargetId` no
  `{McpServerId}`.
- [x] 3.7 [apps/api] `McpOAuthTokenClient` e vizinhos ficam no MCP (D7), só com o tipo do
  método trocado. Nenhum arquivo de `OutboundAuth/` importa `Buteco.Api.McpServers`: conferir
  por `grep` e registrar aqui.
  **Feito:** `grep` de `Buteco.Api.McpServers` e `McpServer` em `apps/api/src/Buteco.Api/OutboundAuth`: nenhuma ocorrência (`fechamento/imports-outboundauth.txt`).

## 4. apps/api — testes

- [x] 4.1 [apps/api] Ajustar os testes existentes só pelo D9 (nome de tipo, `using`, argumento
  nomeado `TargetId:`, `McpServerAuth.FromSaved`). Arquivos, classes e métodos de teste com o
  mesmo nome.
- [x] 4.2 [apps/api] `OutboundAuthValidationTests`: `resource` ausente com
  `defaultSendResource` `false` e `true` (D10).
- [x] 4.3 [apps/api] `OutboundCredentialBindingTests`: a matriz do D4, incluindo escopo,
  audiência, método e `resource` mudando sem limpar, e os três motivos com a política `Keep`
  e `Require`.
- [x] 4.4 [apps/api] `OutboundAuthHeadersTests`: um caso por tipo, com o nome e o valor do
  header.
- [x] 4.5 [apps/api] Rodar os testes de MCP do `apps/api` pelo plano do
  `scripts/selecionar-testes.py` (`--passos` e SHA da base guardados junto da saída).
  **Feito:** o plano (base `8d20ca1`, `fechamento/plano.txt`) pede o `Buteco.Api.Tests` inteiro, além do `check-docs` (OK) e dos testes de `scripts/` (12 OK); rodou completo na 8.1.
- [x] 4.6 [apps/api, apps/workers] **C2:** `dotnet ef migrations has-pending-model-changes` sem mudança (V3), nos dois apps,
  com a saída registrada aqui. Migração pendente é parada: avisar o dono.
  **Feito:** nos dois apps, "No changes have been made to the model since the last migration.", saída 0 (`fechamento/has-pending-api.txt` e `has-pending-workers.txt`).

## 5. apps/workers — o alvo e o cache

- [x] 5.1 [apps/workers] Criar `OutboundAuth/` e mover com o mapa do D2: cliente de token,
  exceção, prazos, `resource`, redação, configuração (`McpServerUrl` → `TargetUrl`), token,
  lease e `OAuthClientAuthMethod`. `HttpClientName` continua `"McpOAuthToken"` (D8).
- [x] 5.2 [apps/workers] `OAuthTarget` e `OAuthTargetKey` (D8); `OAuthTokenCache` com os três
  dicionários por chave, `GetAsync(target, clientSecret, ct)` e `Invalidate(key, token)`;
  `OAuthBearerHandler(target, clientSecret, cache)`.
- [x] 5.3 [apps/workers] `Mcp/OAuth/McpOAuthTargets` com `Catalog = "McpServer"` e
  `From(McpServer, configuration)`, com a impressão dos mesmos oito campos crus, na mesma
  ordem e separador de hoje.
- [x] 5.4 [apps/workers] `McpTransportFactory.BuildOAuthTransport(target, url, clientSecret,
  transportName)`; `McpToolSetResolver` monta o alvo onde monta a configuração; logs e evento
  5100 iguais; `Program.cs` com os três singletons renomeados.
- [x] 5.5 [apps/workers] Nenhum arquivo de `OutboundAuth/` importa `Buteco.Workers.Mcp`:
  conferir por `grep` e registrar aqui.
  **Feito:** `grep` de `Buteco.Workers.Mcp` e `McpServer` em `apps/workers/src/Buteco.Workers/OutboundAuth`: nenhuma ocorrência.

## 6. apps/workers e tests — testes

- [x] 6.1 [apps/workers] Ajustar os testes existentes só pelo D9: os auxiliares de
  `McpOAuthTokenCacheTests` e `McpOAuthBearerHandlerTests` montam o alvo com
  `McpOAuthTargets.From`; `Invalidate` recebe a chave.
- [x] 6.2 [apps/workers] `OAuthTokenCacheTargetTests`: dois alvos com o mesmo `Guid` e
  catálogos diferentes recebem tokens distintos, e o `Invalidate` de um não derruba o outro.
- [x] 6.3 [apps/workers] Os dois testes de caracterização da 2.2 passam para os nomes novos,
  sem mudar asserção, e continuam verdes.
- [x] 6.4 [tests] `tests/CrossAppTaskStoreCompatibility.Tests`: só os aliases de `using`.
- [x] 6.5 [apps/workers, tests] Rodar os testes de MCP do `apps/workers` e o projeto de
  compatibilidade pelo plano do `scripts/selecionar-testes.py`, com o plano guardado.
  **Feito:** o plano (base `8d20ca1`, `fechamento/plano.txt`) pede `Buteco.Workers.Tests`, `CrossAppTaskStoreCompatibility.Tests`, `InboxOrchestratorRoundTrip.Tests` e `ApiConnectorsRoundTrip.Tests` inteiros; rodaram completos na 8.2.

## 7. Documentação

- [x] 7.1 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: a seção de autenticação e o modelo de
  domínio do `McpServer` apontam para `OutboundAuth/` nos dois apps; a citação de
  `McpServerAuthType` na linha do padrão de enum passa ao nome novo.
- [x] 7.2 [docs] Conferir as citações dos nomes antigos no `02-HISTORICO_E_STATUS.md`: as
  entradas históricas ficam como estão; os itens em aberto que apontam para código vivo são
  atualizados.
  **Feito:** todas as citações dos nomes antigos no `02` são entradas históricas; nenhum item em aberto aponta para o código vivo. Nada mudou no `02` nesta tarefa.

## 8. Fechamento: provas (antes do archive)

- [x] 8.1 [apps/api] Suíte completa do `apps/api`, no formato da 2.3, em
  `.../fechamento/`.
  **Feito:** 2 rodadas, 0 inconclusivas, 6 threads. A 1ª **reprovou por um caso do teste novo** `OutboundCredentialBindingTests.Differs_TrimsTheEdgesAndComparesOrdinal`: esperava que U+0085 saísse da ponta, e ele está fora da lista `McpUrlRules.EdgeSpaceCharacters` de propósito (V10 da change mcp-edicao-servidor-url). O código é o de `main`; a expectativa estava errada. Corrigida para `true`, com um caso U+3000 (que está na lista) para a ponta aparada; nenhuma asserção existente mudou (rodada guardada em `fechamento/r1-*`). A 2ª: 2197 aprovados, 1 ignorado (o mesmo da baseline), 2198 no total, 387 s, CPU mínima 62, mediana 72. Baseline: 2164 + 1 de 2165.
- [x] 8.2 [apps/workers, tests] Suíte completa do `apps/workers` e de
  `tests/CrossAppTaskStoreCompatibility.Tests`, no mesmo formato.
  **Feito:** `apps/workers` 493/493 (488 da baseline + 5 novos do D10), 328 s, CPU 100 do início ao fim; CrossApp 10/10, 28 s, CPU 100. Pelo D12, também `InboxOrchestratorRoundTrip` 16/16 e `ApiConnectorsRoundTrip` 12/12, CPU 100, iguais à baseline (16/16 e 12/12 em `8d20ca1`). Todas de uma vez cada, pelo lock.
- [x] 8.3 [apps/api, apps/workers] Varredura do diff contra `main`: nenhuma linha com
  `EventId`, `EventName`, template de `LoggerMessage` ou `HttpClientName` mudou. Saída
  guardada.
  **Feito:** uma linha só aparece, `services.AddHttpClient(OAuthTokenClient.HttpClientName, …)` no `McpTransportFactory`, que cita a constante pelo tipo novo; o valor dela continua `"McpOAuthToken"`. Nenhum `EventId`, `EventName`, atributo `LoggerMessage` ou template mudou (`fechamento/varredura-eventos.txt`).
- [x] 8.4 [todos] `~/.cache/buteco-agents/bin/asserts-341.py` (D9): asserções iguais depois
  do mapa do D2, e nomes de teste da baseline todos presentes no fechamento, com a sobra igual
  à lista do D10. Diferença diferente de zero é parada.
  **Feito:** zero diferença. 22 arquivos de teste alterados, todos com as linhas de asserção iguais depois do mapa; nenhum renomeado. Nomes: `apps/api` 2165 → 2198, nenhum ausente, os 33 novos todos de `OutboundAuthValidationTests`, `OutboundCredentialBindingTests` e `OutboundAuthHeadersTests`; `apps/workers` 488 → 493, os 5 novos em `Buteco.Workers.Tests.OutboundAuth.`; CrossApp 10, Inbox 16 e Connectors 12 sem sobra (`fechamento/asserts-api.txt` e `asserts-parcial.txt`).
- [x] 8.5 [todos] Guardas G1 a G11 pelo `guardas-341.sh` (D11): para cada um, reintroduzir
  só o defeito nomeado, rodar, registrar aqui se reprovou e com qual mensagem, restaurar de
  cópia com sha256 conferido e listar o que voltou.
  **Feito:** os onze reprovaram, cada um só com o defeito nomeado, e todo arquivo voltou com o sha256 igual ao de antes (só ele voltou; `fechamento/guardas/resultado.json` e `G*.log`). G1 escrita Bearer, 12 de 56; G2 linha salva no `apps/api`, 3 de 56; G3 espaço não reconferido, 1 de 56; G4 linha salva no `apps/workers`, 3 de 49; G5 não lança, 3 de 49; G6 valor no log do `apps/workers`, 3 de 49; G7 campo no frontend, 4 de 23; G8 valor no evento do `apps/api`, 2 de 56; G9 acordo do enum, 3 de 56; G10 motivo próprio, 2 de 56; G11 orientação na tela, 1 de 23. Os números da #167 se repetem nos dez que ela tinha.
- [x] 8.6 [todos] `openspec validate autenticacao-de-saida-compartilhada --strict`.
  **Feito:** "Change 'autenticacao-de-saida-compartilhada' is valid".
- [x] 8.7 [apps/api, apps/workers] **C1:** a lista de membros de `OutboundAuthType` e de
  `OAuthClientAuthMethod` nos dois apps, na ordem, igual à do tipo de origem em `main`
  (`git show main:<arquivo>` contra o arquivo novo, só as linhas de membro). Saída guardada.
  **Feito (C1):** iguais, na ordem, sem valor explícito: `OutboundAuthType` = `None BearerToken CustomHeader OAuthClientCredentials`; `OAuthClientAuthMethod` = `ClientSecretBasic ClientSecretPost` nos dois apps. O `McpServerAuthType` do `apps/workers` sem diff (`fechamento/membros-enum.txt`).
- [x] 8.8 [apps/api, tests] **C3:** os testes que leem o JSON bruto das rotas de servidor MCP
  (`"authType":"…"`, `"oauthClientAuthMethod":"…"`) e os de
  `tests/CrossAppTaskStoreCompatibility.Tests` verdes no fechamento, com o `asserts-341.py`
  mostrando zero linha de asserção alterada nesses arquivos; o `McpServerAuthType` do
  `apps/workers` sem diff, e o `OAuthClientAuthMethod` do `apps/workers` com os mesmos membros
  do `apps/api`. Registrar aqui.
  **Feito (C3):** os três arquivos que leem o JSON bruto (`McpServerEndpointsTests`, `McpServerOAuthEndpointsTests`, `McpOAuthValidationTests`) e o `McpServerCrossAppCompatibilityTests` com as asserções iguais (70, 92, 41 e 19 linhas) e verdes no fechamento (api 2197 + 1 ignorado; CrossApp 10/10, cifra e enums). `McpServerAuthType` do `apps/workers` sem diff contra `8d20ca1`; o `OAuthClientAuthMethod` dos dois apps com `ClientSecretBasic ClientSecretPost` (8.7).

## 9. Fechamento: registro

- [x] 9.1 [docs] `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` escritos **antes** do archive,
  com o que a implementação mediu, a linha "`apps/api`: N rodadas, M inconclusivas, K
  threads" e a dívida de nome do `HttpClient` `McpOAuthToken` (D8).
  **Feito:** entrada `autenticacao-de-saida-compartilhada` no fim do `02` e item em `[Unreleased] → Changed` do `CHANGELOG.md`; `check-docs.py` OK.
- [ ] 9.2 [todos] Archive com sync das specs; depois push e PR com `Closes #341`, só com a
  autorização do dono. **Pós-merge, fora do PR:** comentar na #342 com o commit do merge e os
  três pontos que ela consome (`TargetId`, catálogo do alvo, `defaultSendResource: false`) e
  o que ela decide (cliente de token do `apps/api`, D7; prefixo `Mcp-` no header da
  Ferramenta).
  **Archive feito (06/12), com sync:** `mcp-tool-execution` com 1 requisito modificado, diff de uma linha (`McpServerAuthType` → "tipo de autenticação"), na mesma posição. Push e PR aguardam a autorização do dono.

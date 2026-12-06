Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. A tela não
muda: não há portão de protótipo (`design.md`, D5).

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- uma suíte de cada vez, nunca build junto;
- conferir a carga da VM antes da suíte do frontend.

## 1. Verificações que a implementação reconfere antes de codificar

- [x] 1.1 [apps/api, apps/workers, apps/frontend] Reconferir V1 a V5 e D12 do
  `design.md` na árvore do início
  da implementação. Inclui:
  - o `CopyAdditionalHeaders` do `ModelContextProtocol.Core` resolvido, por decompilação
    (V3);
  - que nenhum `switch` sobre `McpConnectionTestFailureReason` exige um braço novo;
  - que o teste de acordo do D12 passa com a lista atual antes de acrescentar o motivo. Se algo tiver mudado, corrigir o design antes
  (convenção 9).
  **Feita em 06/12/2026 sobre `49d3d66`:**
  - V1, V2, V4 e V5 como no design; V3 conferido por decompilação do
    `ModelContextProtocol.Core` 2.0.0: `CopyAdditionalHeaders` usa
    `TryAddWithoutValidation` e, quando ele recusa, lança `InvalidOperationException` com o
    **valor** na mensagem;
  - nenhum `switch` sobre `McpConnectionTestFailureReason` no `apps/api`;
  - D12: com o motivo novo só na API, o acordo reprovou nomeando **só**
    `SavedCredentialInvalid` nas duas listas ("Sobrando no frontend: []"), então os 13
    motivos que já existiam batiam. É também a demonstração do G9 (9.9).
- [x] 1.2 [docs] Open Question 1 resolvida pelo dono em 06/12/2026: a regra inteira do
  `CustomHeader` no Bearer, com espaço nas pontas (`design.md`, D1, com a nota do
  token68 conferida na RFC 9110).

## 2. apps/api — escrita

- [x] 2.1 [apps/api] `McpAuthHeaderRules`: isolar a regra de caractere (`0x20`–`0x7E`) numa
  função pública, e fazer `ValidateTokenValue` usá-la, sem mudar as mensagens (D2).
- [x] 2.2 [apps/api] `McpServerEndpoints.ValidateAuthentication`: o `BearerToken` com
  credencial não vazia passa por `ValidateTokenValue` (D1), nas três rotas (cadastro,
  atualização, teste não salvo). Credencial em branco continua sem validação.

## 3. apps/api — linha salva

- [x] 3.1 [apps/api] `McpConnectionTester`: ao lado de `RejectedCustomHeaderMessage`, em
  `TestAsync` e `ListToolsAsync` e antes de montar o transporte, recusar a credencial
  `BearerToken` ou `CustomHeader` com caractere fora de `0x20`–`0x7E`. Motivo novo
  `SavedCredentialInvalid` (acrescentado em `McpConnectionTestFailureReason`, com o
  comentário da causa local, como o `CredentialDecryptionFailed`), mensagem fixa do D3,
  sem o valor. Espaço nas pontas não é reconferido.
- [x] 3.2 [apps/api] O evento `McpServerSavedCredentialRejected` (`[LoggerMessage]`,
  `EventId` 3242 se ainda livre, `Warning`) a cada recusa do 3.1, com o id do servidor,
  o tipo e `SavedCredentialInvalid`. Sem o valor e sem o nome (D3, D10).

## 4. apps/api — testes

- [x] 4.1 [apps/api] Unitários da regra isolada em `McpAuthHeaderValidationTests.cs`: CR,
  LF, `\0`, `0x7F` e não ASCII recusados, e o par válido aceito. Com a régua da convenção
  5, cada caso "com item" tem o seu par vazio.
- [x] 4.2 [apps/api] Integração (Postgres real), cenários de escrita do requisito
  "Validação do valor da credencial enviada em header": Bearer com quebra de linha
  (resposta bruta sem a credencial, nenhum registro criado), atualização inválida
  mantendo o registro, teste não salvo sem conexão (servidor falso sem requisição),
  espaço nas pontas, Bearer válido aceito, atualização em branco mantida.
- [x] 4.3 [apps/api] Integração, cenários de linha salva (`McpServerSavedCredentialRecheckTests.cs`):
  - linha gravada por SQL direto com a credencial cifrada pelo cifrador real;
  - re-teste e descoberta: motivo `SavedCredentialInvalid` e a mensagem fixa, servidor falso sem
    requisição, resposta bruta sem a sentinela, e uma linha do evento por chamada, com id,
    tipo e motivo e sem a sentinela (log capturado do `apps/api`);
  - vínculo de agente: 502 com o `detail` fixo, o vínculo intacto, e nem a resposta nem o
    log com a sentinela;
  - Bearer salvo com `abc `: a requisição chega ao servidor.
- [x] 4.4 [apps/api] `McpFailureReasonWireAgreementTests` (D12):
  - serializa cada membro com as opções JSON da API e lê o texto;
  - lê `apps/frontend/src/features/mcp-servers/types/mcpServer.ts` (a união) e
    `components/ConnectionTestResultAlert.tsx` (as chaves de `failureExplanations`);
  - afirma os três conjuntos iguais, nomeando o membro ausente na falha.
  **Achado na implementação:** a primeira versão casava a união até o primeiro `;`, e um
  `;` no comentário do motivo novo (`#167; change`) escondeu dez membros. O teste agora
  tira os comentários de linha antes de casar (`design.md`, divergência 3).
- [x] 4.5 [apps/api] O servidor falso do 4.3 registra as linhas de header **brutas**
  recebidas, para a demonstração do G2 mostrar a injeção de verdade (convenção 11).
  **Feita:** em arquivo próprio, `McpSavedCredentialRawSocketTests.cs`. O
  `McpConnectionTestFixture` troca o handler primário por um falso em memória, que registra
  o `HttpRequestMessage` e não os bytes do socket, então não mostraria a injeção. O teste
  usa o tester de produção sobre o `GuardedConnect` (loopback liberado) contra um
  `TcpListener` que grava o texto bruto, com um controle positivo (o Bearer válido chega
  como linha `Authorization`) contra a vacuidade.

## 5. apps/workers — linha salva

- [x] 5.1 [apps/workers] `McpToolSetResolver`: logo depois do `Decrypt`, dentro do `try`,
  para `BearerToken` e `CustomHeader`, credencial com caractere fora de `0x20`–`0x7E` →
  o evento `McpServerSavedCredentialRejected` (`[LoggerMessage]`, `Warning`, `EventId`
  próprio do app; o primeiro uso desse idioma no `apps/workers`, com o comentário do
  porquê, D4) com só o servidor e o motivo (id, tipo, `SavedCredentialInvalid`), sem o
  valor e sem exceção, e depois `continue` (D4). A checagem não lança. A regra é replicada
  ao lado do `IsAcceptedAsRequestHeader`, com o comentário da replicação.
- [x] 5.2 [apps/workers] Teste de ponta a ponta pelo caminho de produção, em
  `Mcp/McpToolExecutionEndToEndTests.cs`, para o cenário "Servidor com credencial salva
  inválida sai do conjunto e a execução termina" (convenção 4):
  - credencial salva por SQL direto, cifrada pelo cifrador real, com a sentinela
    `sentinela-167\r\nX-Injetado: 1`;
  - um segundo servidor `None` saudável;
  - afirmar que o servidor saiu do conjunto entregue ao modelo e o saudável entrou;
  - que o servidor falso dele não recebeu requisição;
  - que a task terminou em estado terminal de sucesso;
  - que há uma linha do evento com id, tipo e motivo;
  - e que **nenhuma** linha de log capturada contém `sentinela-167`.
- [x] 5.3 [apps/workers] Testes em `Mcp/McpToolSetResolverTests.cs`:
  - Bearer inválido mais um servidor `None` saudável: só as tools do saudável entram;
  - o servidor falso do inválido não recebe requisição;
  - nenhuma linha de log capturada contém a sentinela;
  - `CustomHeader` com `\0` fica fora, e a task termina sem falhar;
  - Bearer salvo com `abc ` continua no conjunto.

## 6. apps/frontend

- [x] 6.1 [apps/frontend] `types/mcpServer.ts`: `SavedCredentialInvalid` na união
  `McpConnectionTestFailureReason`. `ConnectionTestResultAlert.tsx`: a entrada em
  `failureExplanations` com o texto *"A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo."* (D5).
- [x] 6.2 [apps/frontend] `ConnectionTestResultAlert.test.tsx`: o motivo novo mostra a
  orientação e o rótulo; e a asserção negativa de que o texto não é o de
  `CredentialRejected` nem o de `CredentialDecryptionFailed` (convenção 13).
- [x] 6.3 [apps/frontend] `McpServerDetailPage.test.tsx`: o re-teste que devolve
  `SavedCredentialInvalid` mostra a orientação no detalhe.
- [x] 6.4 [apps/frontend] `McpServerEditPage.test.tsx`: 400 da API em `credential` para um
  servidor `BearerToken` aparece no campo da credencial e não navega, ao lado do caso do
  `CustomHeader` (D5).

## 7. Documentação

- [x] 7.1 [docs] `01-ARQUITETURA_E_CONVENCOES.md`, modelo de domínio do `McpServer`: a
  credencial de header (Bearer e CustomHeader) só com `0x20`–`0x7E` na escrita, e
  reconferida no uso.
- [x] 7.2 [docs] `CHANGELOG.md`, `[Unreleased]`: a recusa do Bearer inválido (BREAKING
  para clientes da API), a reconferência da linha salva nos dois apps, o motivo novo
  `SavedCredentialInvalid`.

## 8. Regressão e suítes

- [x] 8.1 [apps/api] Suíte completa do `apps/api`, com o número medido.
  **06/12/2026, sobre `49d3d66` com a árvore da change:** 2164 aprovados, 1 ignorado
  (`IdentityTokenPruneQueryPlanTests.FourQueries_With150kTokens_StayUnder100Ms`, `[SKIP]`, já
  era), 0 falhas, de 2165, em 7 min 4 s, numa rodada só. CPU mínima 55 (verde vale com a CPU
  caindo, convenção 19).
- [x] 8.2 [apps/workers] Suíte completa do `apps/workers`, com o número medido.
  **06/12/2026:** 488 de 488, em 5 min 20 s, numa rodada só, CPU em 100 do início ao fim.
- [x] 8.3 [apps/frontend] Suíte completa do frontend com `tsc -b` e `eslint` dos arquivos
  tocados, conferindo a carga da VM antes.
  **06/12/2026:** 3125 de 3125 em 221 arquivos, em 200 s, numa rodada só (CPU mínima 62).
  `tsc -b`, `eslint` e `prettier --check` dos cinco arquivos tocados sem erro. O worktree
  precisou de `npm ci` em `apps/frontend`.
- [x] 8.4 [todos] `openspec validate mcp-credencial-valor-validado --strict`.
  **06/12/2026:** válida, rodada de novo depois da entrada do `02`.

## 9. Demonstração de que cada guarda reprova (convenção 15)

Rodado em 06/12/2026 pelo `~/.cache/buteco-agents/bin/guardas-167.sh`. Cada guarda restaurou
o arquivo de uma cópia e conferiu o sha256 contra o original (todos iguais). Nada foi
restaurado ao `HEAD`. Resultados em `~/.cache/buteco-agents/167-guardas/`.

Para cada linha da tabela do `design.md`:
1. reintroduzir o defeito;
2. rodar o guarda e registrar aqui se reprovou, com a mensagem;
3. restaurar o arquivo, conferir o hash e listar o que voltou (só o defeito nomeado).

- [x] 9.1 [apps/api] G1 escrita Bearer.
  **Reprovou**, 12 de 56: os casos de escrita e de teste não salvo do Bearer (`CreateBearer_InvalidCredentialValue…`, `TestUnsavedBearer_InvalidCredential…`).
- [x] 9.2 [apps/api] G2 linha salva no `apps/api`: a linha `X-Injetado` chega ao servidor
  falso com a checagem removida.
  **Reprovou**, 3 de 56. O `McpSavedCredentialRawSocketTests` mostrou o que chegou ao socket:
  `Authorization: Bearer sentinela-167` e, **na linha seguinte, `X-Injetado: 1` como header
  próprio** (convenção 11). Também reprovaram os dois cenários de linha salva do fixture.
- [x] 9.3 [apps/api] G3 espaço não reconferido.
  **Reprovou**, 1 de 56: `SavedBearerWithEdgeSpace_IsNotRejected_AndTheRequestIsMade`.
- [x] 9.4 [apps/workers] G4 linha salva no `apps/workers`.
  **Reprovou**, 3 de 49: os dois do resolvedor e o de ponta a ponta.
- [x] 9.5 [apps/workers] G5 não lança.
  **Reprovou**, 3 de 49: o servidor sai do conjunto pelo `catch`, mas sem o evento, e o
  `Assert.Single` do evento reprova.
- [x] 9.6 [apps/workers] G6 sem valor no log.
  **Reprovou**, 3 de 49: a sentinela aparece numa linha capturada.
- [x] 9.7 [apps/frontend] G7 campo no frontend.
  **Reprovou**, 4 de 23: o caso novo do Bearer e os três que já passavam pelo
  `fieldErrorsFrom` (CustomHeader, troca de Url por papel e OAuth por papel).
- [x] 9.8 [apps/api] G8 evento sem valor no `apps/api`.
  **Reprovou**, 2 de 56: os dois cenários de linha salva que leem o log do `apps/api`.
- [x] 9.9 [apps/api] G9 acordo do enum: o motivo novo só na API reprova o
  `McpFailureReasonWireAgreementTests`.
  **Reprovou na ordem natural** (tarefa 1.1): com o motivo só na API, o acordo nomeou
  `SavedCredentialInvalid` como ausente nas duas listas do frontend.
- [x] 9.10 [apps/api] G10 motivo próprio: com `Unknown`, os cenários de linha salva
  reprovam.
  **Reprovou**, 2 de 56: o teste do socket e o cenário de re-teste e descoberta.
- [x] 9.11 [apps/frontend] G11 orientação na tela: sem a entrada no `Record`, cai no texto
  neutro e o teste reprova.
  **Reprovou**, 1 de 23: o caso novo do `ConnectionTestResultAlert.test`, que caiu no
  texto neutro.

## 10. Fechamento (antes da homologação)

- [x] 10.1 [docs] `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` escritos **antes** do
  archive, com o que a implementação mediu.
- [ ] 10.2 [todos] Archive com sync das specs; depois push e PR com `Closes #167`, só com a
  autorização do dono. O PR descreve a regra, sem passo a passo (D9).
  **Archive com sync feito em 06/12/2026.** O commit, o push e o PR aguardam a autorização
  explícita do dono.
  O CLI pôs o requisito renomeado no fim de `mcp-server-catalog`; ele foi devolvido à posição
  original (entre o nome do header e o envio da credencial), e `openspec validate --specs
  --strict` passou, 106 de 106.
- [ ] 10.3 [docs] **Pós-merge, fora do PR:** avisar a #341 com o commit do merge (D7).

## 11. Homologação (pós-merge, fora do PR; `design.md`, D10)

A lista vai em `rascunhos/HOMOLOGACAO-167.md`, escrita antes do archive e levada para a
issue depois do merge.

- [ ] 11.1 [homologação] Listar os servidores `BearerToken` e `CustomHeader`
  (`GET /mcp-servers`, campo `authType`), rodar o "Testar conexão" de cada um e
  registrar quais devolvem o motivo `SavedCredentialInvalid`. Sem o valor da
  credencial em nenhum registro.
- [ ] 11.2 [homologação] Buscar `McpServerSavedCredentialRejected` nos logs do `api` e do
  `workers` desde o deploy, e cruzar os ids com o 11.1. Ressalva: os logs ainda saem sem
  horário (#243).
- [ ] 11.3 [homologação] Conferência visual (convenção 14): o "Testar conexão" de um
  servidor reprovado mostra o rótulo `SavedCredentialInvalid` e a orientação do D5, no
  tema claro e no escuro.
- [ ] 11.4 [homologação] Para cada servidor reprovado: o operador edita e informa a
  credencial de novo, e o "Testar conexão" passa a não devolver a mensagem fixa.

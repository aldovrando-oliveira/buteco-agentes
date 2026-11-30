Cada tarefa indica o app em que roda. `apps/workers` não muda (`design.md`, V4).
Nenhum passo de versão nesta change.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
Testcontainers precisa do Podman (`DOCKER_HOST`); `apps/api` precisa de
`TZ=America/Sao_Paulo`; uma suíte de cada vez, nunca build junto.

## 0. Portão: protótipo de tela aprovado (D11)

Nenhuma tarefa de código começa antes deste grupo inteiro estar marcado.

- [x] 0.1 [docs] Nova versão do protótipo da #316 aprovada pelo dono (canvas
  https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK; hoje `1795581103-b5ce`), feita a
  partir de `design/BRIEFING-PROTOTIPO.md`. Ao marcar: copiar os quadros sem edição
  para `design/`, conferir os sha256 contra os informados, escrever
  `design/PROTOTIPO.md` (versão aprovada, a substituída e o motivo) e conferir frase a
  frase contra o D4 e o D5 (convenção 17). Divergência que exija outra versão: listar
  e parar.
  **Cumprida em 30/11/2026:** versão `1796012808-76e5`, copiada sem edição, sha256
  conferidos (`Main.dc.html` `82068855…`, `Erros.dc.html` `c4a3c8f6…`, `Testes.dc.html`
  `52af43cb…`, `canvas.json` `b9cd3098…`; completos em `design/PROTOTIPO.md`).
  Conferência frase a frase sem divergência (`design.md`, "Divergências do protótipo").
- [x] 0.2 [docs] O ok do dono à atualização do advisory GHSA-42ww-gjh2-q7x8 (D8).
  **Cumprida em 30/11/2026:** atualizado em privado.

## 1. Verificações que a implementação reconfere antes de codificar

- [x] 1.1 [apps/api] `McpServer.UpdateDetails`, `UrlChanged` e o handler como no V2;
  `CurrentUser.FindAdminAsync` como no V1. Se algum tiver mudado, corrigir o design
  antes (convenção 9). **Feita em 30/11/2026 sobre `17f4d84`:** como no V1 e no V2.
- [x] 1.2 [apps/api] O token padrão das fixtures (`TestIssuerTokens.Panel`) continua
  com `sub` que não é usuário; registrar aqui o que foi lido. **Lido:** `PanelSubject =
  "fixture-sem-usuario"` (`TestIssuerTokens.cs:47`), `role` `admin` por padrão
  (`:63-64`).

## 2. apps/api — a regra

- [x] 2.1 [apps/api] `UrlChangeCredentialPolicy` (`Keep` | `Require`) e os campos novos
  do `UpdateMcpServerCommand` (política e `ActorUserId`).
- [x] 2.2 [apps/api] `McpServer.UpdateDetails(..., bool keepCredentialWhenUrlChanges)` e
  o motivo `CredentialClearReason.UrlChangedKept`, sem segunda comparação de `Url`. A
  troca de tipo e a ida para `None` não leem o parâmetro. Comentário que aponta o D1 e
  atualiza o da #316.
- [x] 2.3 [apps/api] `UpdateMcpServerAsync`: `HttpContext` e `AppDbContext`; com
  credencial em branco e tipo diferente de `None`, `CurrentUser.FindAdminAsync` decide
  a política (D2, D3). Nenhuma consulta nos outros casos.
- [x] 2.4 [apps/api] Handler: repassa a política; com `UrlChangedKept`, depois do
  `SaveChanges`, o log `Information` do D6 (evento `McpServerUrlChangedCredentialKept`,
  id do servidor, id do usuário, origem anterior e nova por
  `GetLeftPart(UriPartial.Authority)`), sem caminho, query nem credencial.

## 3. apps/api — testes

- [x] 3.1 [apps/api] `McpServerUrlChangeByRoleTests`, com usuários reais (gravados no
  banco, com o token do emissor real para o `sub` de cada um; "Divergências da
  implementação", 1): todos os cenários novos de "Atualização de
  servidor MCP" (Admin mantém, com `BearerToken` e `CustomHeader`, conferindo pelo
  re-teste que a credencial salva chega à URL nova; Operador recusado com registro
  intacto; Admin rebaixado com o token ainda `admin`; token sem usuário; Admin com
  troca de tipo). Mais o Admin inativo com token `admin`, e "nenhuma linha de log"
  na recusa do Operador e na troca com credencial nova. 10 casos, verdes.
- [x] 3.2 [apps/api] "A troca mantida deixa registro no log", com as linhas reais do
  logger e as sentinelas no caminho e na query.
- [x] 3.3 [apps/api] `McpServerUrlChangeTests` (da #316) verdes **sem edição de
  asserção**; os cenários que ela cobre com o token sem usuário passam a ter o
  equivalente com um Operador real em 3.1. **Medido:** as 21 da #316 verdes, arquivo
  sem nenhuma linha alterada; com as 10 novas, 31/31.

## 4. apps/frontend — tela

- [x] 4.1 [apps/frontend] `auth/roles.ts`: `manterCredencialAoMudarUrl` em
  `Permissoes` (Admin `true`; Operador e Leitor `false`), com o teste da tabela.
- [x] 4.2 [apps/frontend] `McpServerEditPage`: passa a permissão ao `McpServerForm`.
- [x] 4.3 [apps/frontend] `McpServerForm`: com a permissão, a `Url` mudada e o tipo
  mantido, credencial opcional, o aviso do Admin só com a credencial em branco, e a nota
  do teste desabilitado do Admin; sem a permissão, o comportamento de hoje com a frase
  nova do aviso (D4, D5). `connectionTestMode` não muda. Atualizar o comentário de
  gatilho de `McpServerForm.tsx:128-134`, que cita o `UpdateDetails`.
- [x] 4.4 [apps/frontend] Testes do formulário: todos os cenários novos e alterados de
  "Edição de servidor MCP pela interface" e de "Teste de conexão exibido inline na
  interface", para os dois papéis e os dois tipos, mais o 400 da API exibido no campo
  para quem a tela tratou como Admin. **Feito:** 7 casos novos no `McpServerForm.test`
  (textos inteiros), 3 no `McpServerEditPage.test` (Admin salva sem credencial; 400 da
  API no campo; Operador barrado) e a tabela de `roles.test`. Os casos da #316 nos dois
  arquivos sem nenhuma linha removida nem alterada (eles comparam o aviso por trecho, e
  o texto de hoje continua contido no novo). 88/88 nos três arquivos.

## 5. Documentação

- [x] 5.1 [docs] `01-ARQUITETURA_E_CONVENCOES.md`, modelo de domínio do `McpServer`: a
  regra da `Url` por papel, com o papel gravado.
- [x] 5.2 [docs] `CHANGELOG.md`, `[Unreleased]`: a mudança de comportamento do `PUT
  /mcp-servers/{id}` para o Admin e a tela. **Adiada para o fechamento** (decisão do
  dono, 30/11/2026).

## 6. Regressão e suítes

- [x] 6.1 [apps/api] Suíte completa do `apps/api`, com o número medido. **30/11/2026:**
  2014 aprovados, 1 ignorado, 0 falhas, de 2015, em 7 min 23 s, numa rodada só. O ignorado
  é `IdentityTokenPruneQueryPlanTests.FourQueries_With150kTokens_StayUnder100Ms` (`[SKIP]`, já era).
- [x] 6.2 [apps/frontend] Suíte completa do frontend, com o número medido, conferindo
  a carga da VM antes. **30/11/2026:** 2865/2865 em 208 arquivos, numa rodada só, com a
  carga da máquina em ~10 (verde vale com a carga alta). `tsc -b` e `eslint` dos arquivos
  tocados sem erro; `prettier` aplicado só ao `McpServerForm.test.tsx`.
- [x] 6.3 [todos] `openspec validate mcp-url-credencial-por-papel --strict`.

## 7. Demonstração de que cada guarda reprova (convenção 15)

Para cada linha da tabela do `design.md`: reintroduzir o defeito, rodar o guarda,
registrar aqui se reprovou, com a mensagem, e no componente indicado. Só depois manter
a correção.

- [x] 7.1 [apps/api] G1 Operador recusado. Defeito: política `Keep` para todos no
  endpoint. **Reprovou**, 18 de 31 ("Expected: BadRequest / Actual: OK"): Operador
  (Bearer e caminho do Token), Admin rebaixado, Admin inativo, token sem usuário, o
  "nenhuma linha de log", a linha de log (o ator sai nulo, e falta o id do Admin) e os casos de
  "não mantém" da #316 (`Update_BearerToken_…KeepsOnlyWhenTheUrlIsTheSame`, 9 linhas da
  tabela, e `Update_CustomHeader_OnlyThePathChanges…`).
- [x] 7.2 [apps/api] G2 papel gravado. Defeito: política pelo claim `role` do token.
  **Reprovou**, 15 de 31 (BadRequest esperado, OK recebido): Admin rebaixado, Admin
  inativo, token sem usuário, a linha de log (sem ator) e os de "não mantém" da #316,
  que usam o token sem usuário com `role` `admin`. Os do Operador não reprovam, como
  esperado: o token dele diz `operator`.
- [x] 7.3 [apps/api] G3 Admin mantém. Defeito: política sempre `Require`.
  **Reprovou**, 3 de 31 ("Expected: OK / Actual: BadRequest"): Admin Bearer, Admin
  Token e a linha de log.
- [x] 7.4 [apps/api] G4 tipo não muda. Defeito: a troca de tipo ignorada com a
  política `Keep` (`UpdateDetails`). **Reprovou**, 1 de 31:
  `Admin_ChangingTheTypeAndTheUrl_WithBlankCredential_StillGetsTheTypeMessage`
  (BadRequest esperado, OK recebido).
- [x] 7.5 [apps/api] G5 registro. Defeito: sem a linha de log. **Reprovou**, 1 de 31:
  `TheKeptChange_IsLogged_WithTheOriginsOnly` ("Assert.Single() Failure: The collection
  did not contain any matching items").
- [x] 7.6 [apps/api] G6 log sem caminho. Defeito: a `Url` inteira na linha.
  **Reprovou**, 1 de 31: `TheKeptChange_IsLogged_WithTheOriginsOnly`
  ("Assert.DoesNotContain() Failure: Sub-string found", na linha
  `McpServerUrlChangedCredentialKept`).
- [x] 7.7 [apps/frontend] G7 aviso do Admin some ao digitar. Defeito: o aviso do Admin
  sem a condição da credencial em branco. **Reprovou**, 1 de 82: "Admin: o aviso some
  quando a credencial é digitada, e o teste fica habilitado".
- [x] 7.8 [apps/frontend] G8 Operador continua obrigado. Defeito: a validação sem a
  regra da Url mudada. **Reprovou**, 3 de 82: "Operador: o aviso traz a frase…",
  "Operador troca a Url com a credencial em branco…" (página) e "mudar a Url avisa,
  exige a credencial e não envia em branco" (#316).
- [x] 7.9 [apps/api] G9 token sem usuário. Defeito: `FindAdminAsync` nulo tratado
  como Admin quando o claim é `admin`. **Reprovou**, 14 de 31 (BadRequest esperado, OK
  recebido): token sem usuário, Admin inativo, Admin rebaixado e os de "não mantém" da
  #316.

## 8. Fechamento

- [x] 8.1 [docs] `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` escritos **antes** do
  archive, com o que a implementação mediu.
- [x] 8.2 [todos] Archive com sync das specs; depois, push e PR com `Closes #324`. O
  advisory privado não é citado no PR. Só com a autorização do dono.
- [x] 8.3 [docs] **Pós-merge, fora do PR:** avisar a #161 (portão 0.11) com o commit do merge.
  **Feita em 30/11/2026:** merge `960cbe0` (PR #325); comentário https://github.com/aldovrando-oliveira/buteco-agentes/issues/161#issuecomment-7270097149.

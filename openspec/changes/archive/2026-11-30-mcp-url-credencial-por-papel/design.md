## Context

A #316 (change `mcp-edicao-servidor-url`, arquivada em
`openspec/changes/archive/2026-11-25-mcp-edicao-servidor-url/`) vinculou a
credencial salva de um servidor MCP à `Url` para a qual foi informada: com o tipo
mantido, qualquer mudança da `Url` sem credencial nova responde 400 em `credential`,
e a tela avisa, exige a credencial e bloqueia o teste. O motivo está no advisory
privado GHSA-42ww-gjh2-q7x8 (`apps/api`, `McpServers`); este documento descreve a
regra como comportamento, sem reprodução (convenção 23).

O dono decidiu em 30/11/2026 (#324) que a regra passa a depender do papel: o Admin
troca a `Url` mantendo a credencial salva, com o aviso de que ela passa a ser usada no
endereço novo; o Operador continua como hoje. A regra da troca de tipo não muda. O
tipo OAuth da #161 seguirá a mesma regra, tratado lá depois desta change (portão 0.11
da #161).

Base: `main` em `17f4d84` (merge do S2, #323).

### Verificações (convenção 6)

**V1. Como os papéis chegam ao `PUT /mcp-servers/{id}`.** A rota está na
`RoleRoutes` com `Operate` (Admin e Operador), `RoleRoutes.cs:62`; o Leitor recebe 403
antes de qualquer lógica (spec `route-roles`, "Matriz de papéis por rota"). O endpoint
(`McpServerEndpoints.UpdateMcpServerAsync`, `McpServerEndpoints.cs:98-129`) **não
recebe** o `ClaimsPrincipal` nem o `HttpContext` hoje, e o comando
(`UpdateMcpServerCommand`) não carrega nada de quem chama. A distinção Admin ×
Operador **não existe** nesse ponto: só a tabela de rota a conhece, e ela decide
"passa ou 403", não um comportamento dentro da rota.

- O papel do token é o claim `role` (`IssuerTokenAuthentication.RoleClaim`), que vale
  até 15 min 30 s depois de um rebaixamento (spec `route-roles`, "Prazos da mudança de
  papel").
- As rotas de Admin que precisam do rebaixamento na requisição seguinte releem o
  papel **gravado**: `CurrentUser.FindAdminAsync` (`CurrentUser.cs:37-38`), usado em
  `/applications/*`, na curadoria de modelos (`ProviderCurationEndpoints.cs:54`) e em
  `/users/*`. Ele devolve o usuário do `sub` do token, ativo e com `Role == Admin`, ou
  `null`.
- **Muda premissa (testes):** o token padrão das fixtures do `apps/api`
  (`TestIssuerTokens.Panel`, `TestIssuerTokens.cs:63-64`) tem `role` `admin` e o `sub`
  do cliente do painel, que **não é usuário**. Pela regra do papel gravado, esse token
  cai do lado do Operador. Os testes da #316 (`McpServerUrlChangeTests`) continuam
  verdes sem mudança, mas por esse caminho, e não por um Operador. Os cenários desta
  change precisam de usuários reais Admin e Operador, e um teste a mais fixa o
  comportamento do token sem usuário (D3, guarda G9). Como foram montados está em
  "Divergências da implementação".

**V2. Onde a regra mora hoje.** Na entidade: `McpServer.UpdateDetails`
(`McpServer.cs:77-102`) compara a `Url` (`UrlChanged`, `McpServer.cs:109-110`, a
única comparação, com `McpUrlRules.TrimEdges`), limpa a credencial e devolve
`CredentialClearReason.UrlChanged`. O handler
(`UpdateMcpServerCommandHandler.cs:26-46`) só lê o motivo para escolher a mensagem do
400 e recusa antes do `SaveChanges`, o que mantém o registro intacto. A entidade não
conhece papel.

**V3. Como o frontend sabe o papel.** `auth/roles.ts` é o único lugar que conhece os
papéis: `papelDoClaim` lê o claim `role` do **id token** da sessão, e
`permissoes(papel)` devolve as permissões da tela (`gerirAcesso`, `escrever`,
`verHistorico`, `usarConectores`); `null` vale Leitor. As páginas de servidor MCP usam
`usePermissoes()` (`McpServerListPage.tsx:14`, `McpServerDetailPage.tsx:29`) só para
mostrar ou esconder escritas; o `McpServerEditPage` trata o 403 como acesso negado
(`McpServerEditPage.tsx:71-72`). **O `McpServerForm` não decide nada por papel hoje:**
a regra da `Url` (`urlMovedFor`, `McpServerForm.tsx:135-136`), o aviso
(`McpServerForm.tsx:363-370`), a obrigatoriedade (`McpServerForm.tsx:188-192`) e o
modo de teste (`connectionTestMode.ts`) valem igual para todos. O papel da tela vem do
token, e o da API (D2) do banco: os dois divergem até a renovação (D4, Risks).

**V4. Todo caminho que usa a credencial salva depois da edição.** Os quatro leem a
`Url` e a `EncryptedCredential` da linha no momento do uso, sem cópia nem cache:

| caminho | onde | lê |
|---|---|---|
| re-teste (`POST /mcp-servers/{id}/test`) | `TestSavedMcpServerConnectionCommandHandler.cs:32,44` | `mcpServer.Url`, `mcpServer.EncryptedCredential` |
| descoberta (`GET /mcp-servers/{id}/tools`) | `ListMcpServerToolsQueryHandler.cs:33,45` | idem |
| vínculo (`PUT /agents/{id}/mcp-servers`) | `ReplaceAgentMcpServersCommandHandler.cs:108,121` | idem |
| execução (`apps/workers`) | `McpToolSetResolver.cs:99-118` | `server.Url` aparada, `server.EncryptedCredential` |

Com a credencial mantida, todos passam a usá-la na `Url` nova a partir do
`SaveChanges`, que é o comportamento pedido. **Nenhum precisa mudar.**

**V5. Outros papéis e subjects na rota.** Os papéis são três (`UserRole`: Admin,
Operator, Reader). O Leitor não escreve (403 pela tabela). Os subjects de serviço
(`service:inbox`, os de sincronização) têm tabela própria
(`ServiceScopeAuthorizationHandler.ServiceRoutes`) sem nenhuma rota de
`/mcp-servers`, e o token de aplicação externa só tem a rota A2A (spec `route-roles`).
Um token do painel sem `role` válido recebe 401. Sobram, com escrita na rota: o
Admin, o Operador e o token do painel cujo `sub` não é usuário ativo (V1). O lado de
cada um está no D3.

**V6. Auditoria existente.** Não há trilha de auditoria de escrita no `apps/api`: a
única entidade de histórico é `KnowledgeDocumentEvent` (eventos de documento), e nem
a troca de papel (`UserRoleEndpoint.cs`) deixa registro além do `UpdatedAt`. O
`apps/api` loga por `ILogger`.

**V7. A `Url` pode trazer segredo no caminho ou na query.** É texto livre do serviço
(alguns servidores MCP põem a chave no caminho ou na query). Por isso o log do D6
registra só a origem, e por isso a #161 cita só o `Uri.Authority` da URL de token.

## Goals / Non-Goals

**Goals:**

- Admin, pelo papel gravado, troca a `Url` mantendo a credencial salva, com aviso na
  tela e registro no log.
- Operador e qualquer chamada que não seja de um Admin ativo: exatamente como hoje.
- A comparação de `Url` continua uma só (`McpServer.UrlChanged`), e a da tela continua
  a de `utils/urlChanged.ts`.

**Non-Goals:**

- O tipo OAuth (#161).
- A troca de tipo, para qualquer papel.
- Trilha de auditoria persistida ou tela de histórico (Open Questions, 1).
- Testar a `Url` nova com a credencial salva **antes** de salvar (D4).
- Versão ou release.

## Decisions

### D1. A regra no `apps/api`: o endpoint resolve quem chama, a entidade aplica

- **Endpoint** (`UpdateMcpServerAsync`): passa a receber o `HttpContext` e o
  `AppDbContext`. Quando a credencial vem em branco e o tipo não é `None`, resolve
  `CurrentUser.FindAdminAsync`; o resultado vira `UrlChangeCredentialPolicy.Keep`
  (com o id do usuário) ou `Require`. Com a credencial informada, ou `None`, a
  política não é lida (nenhuma consulta a mais).
- **Comando:** ganha `UrlChangeCredentialPolicy CredentialOnUrlChange` e
  `Guid? ActorUserId`.
- **Entidade:** `UpdateDetails(..., bool keepCredentialWhenUrlChanges)`. Com o tipo
  mantido e `UrlChanged`, limpa a credencial só se o parâmetro for `false`; se for
  `true`, mantém e devolve o motivo novo `CredentialClearReason.UrlChangedKept`. A
  troca de tipo e a ida para `None` não leem o parâmetro.
- **Handler:** repassa a política; depois do `SaveChanges` bem-sucedido, com
  `UrlChangedKept`, escreve a linha de log do D6. Com `UrlChanged` (política
  `Require`), o 400 e a mensagem são os de hoje.

A comparação continua só em `McpServer.UrlChanged`. A entidade recebe uma decisão
(um booleano), não um papel: ela continua sem conhecer identidade.

**Alternativa mais forte, recusada: o handler decide, comparando a `Url` antes de
chamar a entidade.** Duplicaria a comparação que a #316 pôs num lugar só, com o `trim`
da lista de `libs/OutboundDestinations`; duas cópias divergem na primeira mudança de
uma. Também recusadas: o papel dentro da entidade (o domínio de catálogo passaria a
depender de identidade); a regra na `RoleRoutes` (a tabela decide "passa ou 403" por
rota, e aqui é um comportamento dentro de uma rota que os dois papéis usam); o
handler ler o `IHttpContextAccessor` (o handler é neutro de HTTP, como
`UpdateMcpServerResult` registra).

### D2. O papel é o gravado no banco, não o do token

O Admin mantém a credencial só se `CurrentUser.FindAdminAsync` o encontrar: usuário
do `sub`, ativo, com papel gravado Admin. É o critério que o `apps/api` já usa nas
rotas em que o rebaixamento precisa valer na requisição seguinte.

**Alternativa mais forte, recusada: o claim `role` do token.** Não custa consulta, mas
um Admin rebaixado a Operador manteria, por até 15 min 30 s, a única capacidade que
distingue os dois papéis nesta regra. O custo do gravado é uma leitura por chave
primária, só quando a credencial vem em branco.

### D3. Quem fica de cada lado

| quem chama (com escrita na rota, V5) | troca de `Url`, tipo mantido, credencial em branco |
|---|---|
| Admin gravado, ativo | **mantém** a credencial, 200, linha de log (D6) |
| Operador | 400 em `credential`, registro intacto (como hoje) |
| Admin rebaixado, com o token ainda `admin` | 400 (D2) |
| token do painel cujo `sub` não é usuário, ou usuário inativo | 400 (`FindAdminAsync` devolve `null`) |
| Leitor, subjects de serviço, aplicação externa | não chegam à regra (403 pela tabela) |

Na dúvida, o lado é o do Operador: é o que erra para o lado seguro.

### D4. O que o Admin vê no formulário

A tela usa uma permissão nova em `auth/roles.ts`,
`manterCredencialAoMudarUrl` (só o Admin), passada pelo `McpServerEditPage` ao
`McpServerForm`. Com o tipo salvo mantido e exigindo credencial, a `Url` mudada e o
papel Admin:

- **aviso** (amarelo, no mesmo lugar do de hoje, dentro do campo de credencial):
  - `BearerToken`: "Mudou a Url do servidor MCP. Ao salvar, a credencial salva passa a
    ser usada na Url nova. Para usar outra credencial, informe-a abaixo."
  - `CustomHeader`: "Mudou a Url do servidor MCP. Ao salvar, o token salvo passa a ser
    usado na Url nova. Para usar outro token, informe-o abaixo."
- **o aviso some quando a credencial é digitada**: a frase "a credencial salva passa a
  ser usada" deixa de ser verdade (convenção 13). É o oposto do Operador, cujo aviso
  fica, porque lá a causa continua verdadeira (D6 da #316).
- **credencial opcional**, com a descrição de hoje ("Deixe em branco para manter a
  credencial atual"); salvar em branco envia o `PUT` sem credencial.
- **"Testar conexão" desabilitado** enquanto a credencial estiver em branco
  (`connectionTestMode` continua devolvendo `blocked`), com a nota:
  - `BearerToken`: "Com a credencial salva, a Url nova só é testada depois de salvar.
    Para testar agora, informe a credencial."
  - `CustomHeader`: "Com o token salvo, a Url nova só é testada depois de salvar. Para
    testar agora, informe o token."

  O que a nota afirma, conferido: o teste salvo (`POST /mcp-servers/{id}/test`) usa a
  `Url` **salva** (`TestSavedMcpServerConnectionCommandHandler.cs:44`), então antes de
  salvar ele testaria o endereço antigo; o teste não salvo (`POST /mcp-servers/test`)
  não usa a credencial salva. Depois de salvar, a página navega para o detalhe
  (`McpServerEditPage.tsx:41`), cujo "Testar conexão" usa a configuração salva, agora
  com a `Url` nova: "só é testada depois de salvar" é verdade.
- com a credencial digitada: o teste não salvo, com os valores atuais, como hoje.

**Divergência de papel entre tela e API** (V3): a tela lê o papel do id token, e a API
o gravado. Um Admin rebaixado vê a tela do Admin até renovar; ao salvar em branco, a
API responde o 400 de hoje, e a mensagem dele ("A Url do servidor MCP mudou. Informe a
credencial de novo…") aparece no campo, como qualquer 400. Um Operador promovido vê a
tela do Operador até renovar, o que só pede mais do que precisa. Os dois casos erram
para o lado seguro, e a autoridade é a API.

**Alternativas recusadas:**

- **Teste salvo com a `Url` antiga e uma nota**: mostraria um resultado sobre outro
  endereço como se fosse o da tela (convenção 13; é o caso que a #168 corrigiu).
- **Um parâmetro novo no teste salvo, para testar a `Url` digitada com a credencial
  salva** (a alternativa mais forte): resolveria o teste antes de salvar, mas usaria a
  credencial salva com uma `Url` que não foi gravada, fora do ponto em que o log do D6
  registra a troca. Fica para issue própria, se o dono quiser.
- **O aviso do Admin fixo depois de digitar**: afirmaria o uso da credencial salva com
  outra digitada.

### D5. O que o Operador vê

O aviso, a obrigatoriedade, o erro ao salvar em branco, o teste desabilitado e a nota
continuam os de hoje. **O aviso ganha uma frase**, no fim:

- `BearerToken`: "Mudou a Url do servidor MCP. Informe a credencial de novo: a
  credencial salva não é reaproveitada com outra Url. Sem a credencial, um Admin pode
  fazer esta troca mantendo a salva."
- `CustomHeader`: "Mudou a Url do servidor MCP. Informe o token de novo: o token salvo
  não é reaproveitado com outra Url. Sem o token, um Admin pode fazer esta troca
  mantendo o salvo."

A mensagem do 400 da API não muda: ela é a mesma para o Operador e para o Admin
rebaixado (D4), e para o segundo a frase nova seria confusa.

**Alternativa recusada: o aviso sem mudança.** O Operador que não tem a credencial
(quem a cadastrou foi outra pessoa) ficaria sem saber que há caminho, e a frase é
verdade depois desta change. A decisão é confirmada ou desfeita na aprovação do
protótipo (Open Questions, 2).

### D6. Auditoria: uma linha de log no `apps/api`, sem a `Url` inteira

Com a credencial mantida na troca de `Url` (só o caso `UrlChangedKept`), o handler
loga em `Information`, depois do `SaveChanges`, um evento nomeado
(`McpServerUrlChangedCredentialKept`) com: o id do servidor, o id do usuário (o `sub`),
o instante (o do log), e a **origem** anterior e a nova (esquema, host e porta, por
`Uri.GetLeftPart(UriPartial.Authority)`). Sem caminho, sem query e sem a credencial.

**Por que registrar:** é a única edição em que o endereço do servidor muda e a
credencial salva continua a mesma. Quem administra a instalação precisa conseguir
responder "quem mudou, quando, e para onde".

**Alternativa mais forte, recusada: tabela de auditoria** (quem, quando, de qual para
qual), consultável pela API. É capacidade nova: não há tela que a leia, nem política
de retenção, e nenhuma outra escrita do sistema tem trilha (V6). Fica como Open
Question 1. Também recusada: **a `Url` inteira no log** (V7): o caminho e a query
podem trazer segredo do serviço.

Quando muda só o caminho, a origem anterior e a nova são iguais; o log diz isso, e
não mais. É o limite declarado (Risks).

### D7. Specs

- `mcp-server-catalog`, "Atualização de servidor MCP" (`MODIFIED`, refeito da spec
  viva de `17f4d84`): o item da `Url` passa a ter a exceção do Admin gravado, o
  parágrafo do log, e cinco cenários (Admin mantém; Operador recusado; Admin
  rebaixado recusado; token sem usuário recusado; Admin com troca de tipo continua
  recusado). Os cenários da #316 ficam, com "um Operador" no `WHEN` onde a regra é a
  do Operador.
- `mcp-server-catalog-ui`, "Edição de servidor MCP pela interface" e "Teste de conexão
  exibido inline na interface" (`MODIFIED`, refeitos da spec viva): o aviso do Admin,
  a frase nova do Operador e a nota do teste do Admin, com os cenários de cada um.

Os demais requisitos não mudam. `route-roles` não muda: a rota continua `Operate`, e
o papel gravado é lido dentro dela, como já é feito em outras.

### D8. Advisory GHSA-42ww-gjh2-q7x8

O rascunho foi atualizado em privado, com o ok do dono (portão 0.2). Este documento
não reproduz o texto dele.

### D9. Relação com a #161

A #161 tem o portão 0.11 para esta change mesclada, e reescreve a D-1 (a `Url` do
servidor, a URL de token e o client id do tipo OAuth) pela regra por papel depois
dela. Esta change não toca o tipo OAuth nem os artefatos da #161.

### D10. Deploy

Sem migração. Qualquer ordem é segura:

- `apps/api` antes do `apps/frontend`: a tela velha exige a credencial também do
  Admin, o que só pede mais do que precisa;
- `apps/frontend` antes: o Admin salva em branco, e a API velha responde o 400 de
  hoje, exibido no campo.

Rollback de qualquer um dos dois: volta ao comportamento da #316. A credencial mantida
por um Admin antes do rollback continua mantida (é dado, não regra).

### D11. Protótipo (portão)

A mudança altera o protótipo aprovado da #316 (`1795581103-b5ce`, quadros `Main`,
`Erros` e `Testes`). O apply espera nova versão aprovada, feita pelo dono a partir de
`design/BRIEFING-PROTOTIPO.md` (estados por papel e tipo, texto exato de cada aviso,
nota e erro, e o que não muda). **Cumprido em 30/11/2026:** versão `1796012808-76e5`,
copiada em `design/` (`design/PROTOTIPO.md`), com os textos do D4 e do D5 sem
alteração; conferência em "Divergências do protótipo".

## Estrutura de pastas proposta

```
openspec/changes/mcp-url-credencial-por-papel/
  proposal.md, design.md, tasks.md
  design/BRIEFING-PROTOTIPO.md            # novo: pedido do protótipo (D11)
  specs/mcp-server-catalog/spec.md        # MODIFIED: Atualização de servidor MCP
  specs/mcp-server-catalog-ui/spec.md     # MODIFIED: Edição; Teste de conexão inline

apps/api/src/Buteco.Api/McpServers/
  Endpoints/McpServerEndpoints.cs         # alterado: resolve a política (D1, D2)
  Commands/UpdateMcpServer/
    UpdateMcpServerCommand.cs             # alterado: política e ator
    UpdateMcpServerCommandHandler.cs      # alterado: repassa; loga o UrlChangedKept (D6)
    UrlChangeCredentialPolicy.cs          # novo: Keep | Require
  Entities/McpServer.cs                   # alterado: parâmetro de UpdateDetails; UrlChangedKept
apps/api/tests/Buteco.Api.Tests/
  McpServerUrlChangeByRoleTests.cs        # novo: os cenários do D3 com usuários reais
  McpServerUrlChangeTests.cs              # sem mudança de asserção (V1)

apps/frontend/src/
  auth/roles.ts                           # alterado: manterCredencialAoMudarUrl
  features/mcp-servers/pages/McpServerEditPage.tsx   # alterado: passa a permissão
  features/mcp-servers/components/McpServerForm.tsx  # alterado: aviso, obrigatoriedade, nota (D4, D5)
  (testes ao lado de cada um)
```

## Risks / Trade-offs

- **[A troca de `Url` com a credencial mantida não deixa rastro no banco]** → é a
  decisão do dono (#324) para o Admin, sem trilha persistida (Open Question 1).
  Contraparte: o aviso na tela diz o que acontece antes de salvar (D4), e o log
  registra quem, quando e de qual origem para qual (D6); cenários "Admin troca a Url
  mantendo a credencial" e "A troca mantida deixa registro no log".
- **[Papel da tela diferente do da API até a renovação]** → a API decide pelo
  gravado, e os dois desvios erram para o lado seguro (D4). Contraparte: cenário
  "Admin rebaixado com o token ainda admin é recusado".
- **[Testes da #316 verdes pelo caminho errado]** (V1): eles passariam com qualquer
  regra que recuse o token sem usuário. Contraparte: os cenários do D3 com usuários
  reais Admin e Operador, e o guarda G1.
- **[Log só com a origem]** → uma troca só de caminho aparece com origens iguais.
  Aceito pelo V7; a trilha completa é a Open Question 1.
- **[O Admin não testa a `Url` nova com a credencial salva antes de salvar]** (D4) →
  a nota diz o que fazer; a alternativa é issue própria.

## Demonstração de que cada guarda reprova (convenção 15)

| guarda | defeito reintroduzido | onde precisa reprovar |
|---|---|---|
| G1 Operador recusado | `keepCredentialWhenUrlChanges` sempre `true` | `McpServerUrlChangeByRoleTests`: o Operador recebe 200 |
| G2 papel gravado | política pelo claim `role` | o Admin rebaixado com token `admin` recebe 200 |
| G3 Admin mantém | política sempre `Require` | o Admin recebe 400 |
| G4 tipo não muda | ler a política também na troca de tipo | o Admin trocando tipo e `Url` em branco recebe 200 |
| G5 registro | tirar a linha de log | o teste que captura o log do `apps/api` não acha o evento |
| G6 log sem caminho | logar a `Url` inteira | a sentinela do caminho aparece na linha capturada |
| G7 aviso do Admin some ao digitar | aviso sem a condição da credencial | `McpServerForm.test`: o aviso continua depois de digitar |
| G8 Operador continua obrigado | obrigatoriedade sem o papel | `McpServerForm.test`: o Operador salva em branco |
| G9 token sem usuário | tratar `FindAdminAsync` nulo como Admin quando o claim é `admin` | o token padrão das fixtures recebe 200 |

## Migration Plan

0. Portão: nova versão aprovada do protótipo da #316 (D11).
1. `apps/api` e `apps/frontend` na mesma change, sem migração; deploy em qualquer
   ordem (D10).
2. Depois do merge, a #161 marca o portão 0.11 e reescreve a D-1.

## Divergências da implementação (convenção 9)

Registradas durante o apply (30/11/2026):

1. **Usuários dos testes.** A redação anterior (V1, tarefa 3.1) previa
   `SignedInUser.CreateAsync`, que exige o `LocalUsersFixture` e o login pelo fluxo
   real. O `PUT /mcp-servers/{id}` lê só o `role` do token (pela tabela de rota) e o
   `sub` (pelo `CurrentUser`); a autenticação do painel não confere o carimbo de
   segurança (`IssuerTokenAuthentication.MapPrincipalByClient`). Os testes gravam o
   usuário no banco (`User.Create`, com o papel do caso, e `Deactivate` para o
   inativo) e usam um access token do emissor real para o `sub` dele
   (`TestIssuerTokens.ForClient`, com o `role` que o caso pede). É o que permite o caso
   do Admin rebaixado (papel gravado Operador, token `admin`) sem esperar a renovação.
   O comportamento afirmado é o mesmo.
2. **Captura de log.** O `McpConnectionTestFixture` ganhou um
   `IdentityIssuerLogCapture` (`Logs`), que recebe o que o nível da configuração real
   deixa passar (`Information` em `Buteco.Api`). Nenhum outro teste da fixture lê o
   log.
3. **Nomes na tela.** A prop do formulário é `keepsCredentialOnUrlChange`, e o aviso
   do Admin tem `data-testid="url-change-kept-warning"`, separado do
   `url-change-warning` do Operador, para os testes da #316 continuarem lendo o aviso
   do Operador sem mudança.
4. **`CHANGELOG.md` (tarefa 5.2)** fica para o fechamento, por decisão do dono nesta
   rodada (nada de `02` nem `CHANGELOG` antes dele).

## Divergências do protótipo (convenção 17)

Conferência frase a frase do design contra a versão aprovada `1796012808-76e5`.

| frase ou comportamento do protótipo | fonte | confere |
|---|---|---|
| Admin, Bearer, outra Url, em branco: "Mudou a Url do servidor MCP. Ao salvar, a credencial salva passa a ser usada na Url nova. Para usar outra credencial, informe-a abaixo." | D4 | sim |
| Admin, Token: "Mudou a Url do servidor MCP. Ao salvar, o token salvo passa a ser usado na Url nova. Para usar outro token, informe-o abaixo." | D4 | sim |
| aviso do Admin só com a credencial em branco (`originMoved && isAdmin && !credential.trim()`) | D4 | sim |
| Admin: credencial opcional, "Deixe em branco para manter a credencial atual." | D4 | sim |
| Admin, teste desabilitado: "Com a credencial salva, a Url nova só é testada depois de salvar. Para testar agora, informe a credencial." / "Com o token salvo, … informe o token." | D4; `TestSavedMcpServerConnectionCommandHandler.cs:44` | sim |
| Admin, credencial digitada: teste habilitado, testa o digitado | D4 | sim |
| Operador: aviso de hoje com "Sem a credencial, um Admin pode fazer esta troca mantendo a salva." / "Sem o token, um Admin pode fazer esta troca mantendo o salvo.", que continua depois de digitar | D5 | sim |
| Operador: erro "Informe a credencial de novo para salvar esta alteração." / "Informe o token de novo …" e "Para testar esta alteração, informe a credencial." / "… o token." | D5 (sem mudança da #316) | sim |
| `Erros`, "Admin — a API recusou a troca": aviso do Admin, campo sem asterisco, a mensagem do 400 da API no campo | D4, divergência de papel | sim |
| troca de tipo: aviso de tipo, credencial obrigatória e "Para testar o tipo novo, informe a credencial nova.", para os dois papéis | D3, D4 | sim |
| Url salva com espaço no fim: nenhum aviso | D7 (regra da #316) | sim (o quadro compara com `trim()`; o produto usa `urlChanged`, regra 3 do `PROTOTIPO.md`) |

**Divergência que sobra:** nenhuma.

## Open Questions

1. ~~Trilha de auditoria persistida.~~ **Fechada pelo dono em 30/11/2026: não, por
   agora.** A linha de log do D6 basta. A tabela de auditoria fica como possibilidade
   futura, sem tarefa.
2. ~~A frase nova do aviso do Operador.~~ **Aprovada pelo dono em 30/11/2026**, como
   está no protótipo `1796012808-76e5`.
3. ~~O advisory GHSA-42ww-gjh2-q7x8.~~ **Fechada em 30/11/2026:** atualizado em
   privado, com o ok do dono (D8).

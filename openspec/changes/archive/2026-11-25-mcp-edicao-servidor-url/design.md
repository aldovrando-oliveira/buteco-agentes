## Context

A credencial de um `McpServer` é write-only (convenção 3), cifrada em
`EncryptedCredential`, e o formulário de edição usa o padrão "deixe em branco para
manter". Desde a #160, ela está vinculada ao **tipo** para o qual foi informada:
`McpServer.UpdateDetails` a limpa quando o `AuthType` muda, e o handler responde
400 em `credential` se nenhuma nova vier (D4 de
`2026-10-18-mcp-autenticacao-header-customizado`).

A credencial só é limpa quando o tipo muda. O comportamento está registrado no advisory
privado **GHSA-42ww-gjh2-q7x8** (componente: `apps/api`, atualização de servidor
MCP), e esta change o corrige, com origem na issue pública neutra #316. Pela
exceção de segurança da convenção 23 (texto aprovado pelo dono, comentário da
#316), este documento descreve a regra como comportamento e não traz reprodução.

A change é o portão 0.5 da `mcp-autenticacao-oauth-client-credentials` (#161), que
aplica a mesma regra ao tipo OAuth na D-1 dela.

**Revisão do dono (25/11/2026):** a primeira redação vinculava a credencial à
**origem** da URL (esquema, host e porta). O dono decidiu vinculá-la à **URL
inteira**: o caminho também identifica o destino. A regra pública é "a credencial
salva não é reaproveitada quando a URL muda". O D1 e o D2 foram reescritos, e a V3
ficou como registro do que foi medido.

### Verificações (convenção 6)

Feitas sobre a `main` em `3b6899b`. O único commit desde `4e44dd3`, que é a base da
#161, é de teste do `rt-inbox` (`066eb96`), e `git diff --stat 4e44dd3 main` sobre
`McpServers`, `features/mcp-servers` e `Mcp` do workers é vazio. Os programas de
medição ficaram fora do repositório (scratchpad da sessão).

**V1. O comportamento atual, lido e medido.** Lido em
`apps/api/src/Buteco.Api/McpServers/Entities/McpServer.cs` (`UpdateDetails`) e em
`UpdateMcpServerCommandHandler.cs:26-36`: a credencial só é limpa quando o tipo
muda ou vai para `None`, e a checagem `AuthType != None && EncryptedCredential is
null → CredentialMissing` produz o 400 antes do `SaveChanges`. Medido com o
`McpServer` real (`Buteco.Api.dll` compilado desta árvore), chamando o construtor e
`UpdateDetails`: a credencial só é limpa quando o tipo muda (o controle
`BearerToken` → `CustomHeader` a limpa).

**V2. Quem usa a credencial salva depois de uma edição.** Lido no código: os três
caminhos do `apps/api` que decifram `EncryptedCredential` e conectam com a `Url`
persistida, que são `TestSavedMcpServerConnectionCommandHandler` (`POST
/mcp-servers/{id}/test`), `ListMcpServerToolsQueryHandler` (`GET
/mcp-servers/{id}/tools`) e `ReplaceAgentMcpServersCommandHandler.DiscoverToolsAsync`
(`PUT /agents/{id}/mcp-servers`); e a execução no `apps/workers`
(`McpToolSetResolver.ResolveAsync`, que lê a linha). Todos leem a linha que o
update gravou, então a regra precisa agir **no update**, antes de gravar. Nenhum
dos quatro muda.

**V3. Normalização da origem: `Uri` do .NET 10 × `URL` do navegador** (medição da
primeira redação, mantida como registro; **deixou de decidir regra** com a revisão
do D1, porque a comparação passou a ser de texto e não depende de nenhum dos dois
parsers). Medido com
`Uri.TryCreate(valor.Trim(), UriKind.Absolute, …)` e `Scheme`, `IdnHost`, `Port`, e
com o `URL` do Node 26.3.1, que implementa o mesmo padrão WHATWG dos navegadores
(`origin`):

| entrada | .NET (`scheme://IdnHost:Port`) | navegador (`origin`) | concordam? |
|---|---|---|---|
| `https://mcp.example.com/mcp` | `https://mcp.example.com:443` | `https://mcp.example.com` | sim |
| `https://MCP.Example.COM/mcp`, `HTTPS://…` | idem | idem | sim (caixa) |
| `https://mcp.example.com:443/mcp`, `:0443` | idem | idem | sim (porta padrão) |
| `https://mcp.example.com/mcp/`, `/outro?x=1#f` | idem | idem | sim (caminho, query e fragmento fora) |
| `https://mcp.example.com.:443/mcp` | `https://mcp.example.com.:443` | `https://mcp.example.com.` | sim, e **diferente** de sem o ponto |
| `https://bücher.example/mcp`, `BÜCHER`, `xn--bcher-kva` | `https://xn--bcher-kva.example:443` | `https://xn--bcher-kva.example` | sim (punycode) |
| `https://user:pw@mcp.example.com/mcp` | `https://mcp.example.com:443` | `https://mcp.example.com` | sim (userinfo fora) |
| `http://mcp.example.com:80/mcp` | `http://mcp.example.com:80` | `http://mcp.example.com` | sim, e **diferente** de `https` |
| `https://mcp.example.com:8443/mcp` | `…:8443` | `…:8443` | sim |
| `https://[::1]:443/mcp`, `[0:0:0:0:0:0:0:1]` | `https://::1:443` | `https://[::1]` | sim (IPv6 comprimido) |
| `https://0x7f.0.0.1/mcp` | `https://127.0.0.1:443` | `https://127.0.0.1` | sim |
| ` https://mcp.example.com/mcp ` (espaços) | idem, depois do `Trim` | idem | sim |
| `https:\\mcp.example.com\mcp` | **não é URI absoluta** | `https://mcp.example.com` | **não** |
| `/mcp` | **`file://`** (absoluta no macOS e no Linux) | erro | **não** |
| `mcp.example.com/mcp` | não é URI absoluta | erro | sim |
| `ftp://mcp.example.com/mcp` | `ftp://mcp.example.com:21` | `ftp://mcp.example.com` | sim |

Duas divergências: a barra invertida, que o navegador normaliza e o .NET recusa; e
o caminho começando com `/`, que o .NET aceita como `file://`. Com a comparação de
texto do D2, nenhuma das duas importa mais: os dois lados comparam as mesmas duas
strings, sem interpretá-las.

**V10. O `trim` dos dois lados.** Com a comparação de texto, a única
normalização é remover espaços das pontas, e ela precisa ser a mesma nos dois
lados para o aviso da tela e a recusa da API coincidirem. Medido, caractere a
caractere, `string.Trim()` do .NET 10 contra `String.prototype.trim()` do Node 26.3.1
(o mesmo do navegador), nos 19 caracteres de espaço do Unicode e nos de largura
zero:

| caractere | .NET `Trim()` | JS `trim()` |
|---|---|---|
| U+0009 a U+000D, U+0020, U+00A0, U+1680, U+2000 a U+200A, U+2028, U+2029, U+202F, U+205F, U+3000 | remove | remove |
| **U+0085** (NEL) | **remove** | **mantém** |
| **U+FEFF** (BOM) | **mantém** | **remove** |
| U+180E, U+200B | mantém | mantém |

**Os dois `trim` não são o mesmo.** Uma URL salva ou digitada com U+0085 ou U+FEFF
nas pontas faria a tela e a API discordarem. Decide o D2.

**V4. Outros campos que mudam o destino da credencial sem exigir credencial
nova.** Lidos os campos editáveis de `UpdateMcpServerRequest` (`Name`,
`Description`, `Url`, `AuthType`, `Credential`, `AuthHeaderName`):

- `AuthType`: já exige credencial nova (D4 da #160);
- `AuthHeaderName` (`CustomHeader`): muda o header em que a credencial vai, não o
  destino. A credencial continua indo à mesma origem. O D4 da #160 manteve a
  credencial nesse caso de propósito ("o caso real é o fornecedor renomear o
  header"), e o V1 confirma que é o comportamento atual;
- `Name`, `Description`: não afetam a requisição;
- só a `Url` muda o destino. Ativar e desativar não são edição.

O destino das requisições a servidores MCP fora da edição é a correção do S2 (#320,
advisory GHSA-3j3v-pm5v-5jqv), fora do escopo.

**V5. Dados existentes.** A regra age só no `PUT`, comparando a URL nova com a
persistida. Nenhuma coluna muda, nenhum dado é reescrito, nenhuma migração.
Servidores já salvos continuam com a credencial que têm.

**V6. O frontend hoje.** Lido em `apps/frontend/src/features/mcp-servers/`:

- `McpServerForm.tsx`: valida só obrigatoriedade. A credencial é obrigatória em
  edição só quando o tipo muda (`values.authType !== savedAuthType`). O aviso de
  troca de tipo fica dentro do campo de credencial (`typeChangeWarning`);
- `connectionTestMode.ts`: `saved`, `unsaved` ou `blocked`, a partir de
  `isEditing`, `hasServerId`, `savedAuthType`, `authType` e `credential`. Hoje não
  recebe a URL;
- a nota do modo `saved` diz que o teste usa a configuração salva, e a do
  `blocked`, "Para testar o tipo novo, informe a credencial nova.".

**V7. Os protótipos que esta tela precisa respeitar.**

- O da #168 (`openspec/changes/archive/2026-10-18-frontend-mcp-autenticacao-header-customizado/design/PROTOTIPO.md`),
  canvas `2apwGhmPQCwYWKc8i9DFEy`, versão `1792295069-a164`: seletor de tipo em
  cartões, aviso de troca de tipo dentro do campo, notas do teste.
- O da #161 (`openspec/changes/mcp-autenticacao-oauth-client-credentials/design/`
  no worktree dela, ainda não mesclado), versão `1795581104-4050`: o aviso
  composto do tipo OAuth, "Mudou <lista>." seguido de "Informe o client secret de
  novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de
  token ou outro cliente.", e a nota "Para testar esta alteração, informe o client
  secret.".

**V8. Versão da correção.** Lido na convenção 26: "Patch para correção; minor para
funcionalidade compatível; major para quebra de contrato com quem integra: a API
A2A, os tokens e as rotas públicas". A rota `PUT /mcp-servers/{id}` é do painel,
autenticada, papéis Admin e Operator (`RoleRoutes.cs`), e não é A2A, token nem rota
pública. A última versão é a `v1.0.0` (tag).

**V9. O protótipo aprovado.** Lido pelo `Artifact` (`read` com `paths`) no canvas
https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK, versão `1795581103-b5ce`,
aprovada pelo dono em 25/11/2026, que substituiu a `1795578851-f777` com a revisão
do D1. Os quatro sha256 conferem com os informados pelo dono, e a cópia sem edição
está em `design/`, com o registro em `design/PROTOTIPO.md`. A conferência frase a frase está em "Divergências do
protótipo".

Verificações que **mudaram premissa** do pedido: o V3, que mostrou duas
divergências entre o .NET e o navegador e o `file://` do .NET, o que obriga a regra
de esquema do D2. As demais confirmaram.

## Goals / Non-Goals

**Goals:**

- A credencial salva de um `BearerToken` ou `CustomHeader` não é reaproveitada
  quando a URL muda na edição.
- Uma regra só, escrita uma vez, igual nos dois lados por construção.
- A tela avisa antes de enviar, sem duplicar a autoridade da API.
- Escrever a exceção de segurança da convenção 23.

**Non-Goals:**

- O destino das requisições a servidores MCP (S2: #320, GHSA-3j3v-pm5v-5jqv).
- Validação de formato da URL (#317).
- O log do `apps/workers` (#318).
- O tipo OAuth e tudo da #161.
- Exigir credencial na mudança do nome do header (V4, D7).
- Reescrever credenciais já salvas (V5).

## Decisions

### D1. A credencial fica vinculada à URL inteira (revisado pelo dono, 25/11/2026)

A credencial salva fica vinculada à **URL inteira** para a qual foi informada. Em
`PUT /mcp-servers/{id}` de um servidor `BearerToken` ou `CustomHeader`, com o tipo
mantido e sem credencial, **qualquer diferença entre a `url` informada e a
persistida**, comparadas como texto depois de remover espaços das pontas, responde
400 em `credential`, com o registro intacto. Não há normalização: caixa do host,
porta padrão explícita, barra final, caminho e query contam como mudança.

**Por quê:** o caminho também identifica o destino; a credencial salva não é
reaproveitada quando a URL muda. A redação anterior vinculava à origem, e o dono a
revisou (Context).

**Alternativa recusada:** a **origem** (esquema, host e porta efetiva), que era o
D1 da primeira redação. Ela evitava redigitar a credencial numa troca de caminho
ou de caixa. O custo aceito da URL inteira é esse: mudar qualquer parte da URL pede
a credencial de novo.

### D2. A comparação: texto, com o mesmo `trim` nos dois lados

**Regra:** `UrlChanged(persistida, nova)` é verdadeiro quando
`Trim(persistida) != Trim(nova)` em comparação **ordinal**. Os dois lados aparam os
dois valores, porque a URL persistida não é aparada no cadastro (o
`CreateMcpServerCommandHandler` grava o valor recebido).

**O `Trim` é uma lista explícita, igual nos dois lados (V10):** os caracteres que
os dois `trim` nativos removem em comum, sem o U+0085 e sem o U+FEFF: U+0009 a
U+000D, U+0020, U+00A0, U+1680, U+2000 a U+200A, U+2028, U+2029, U+202F, U+205F e
U+3000.

- No `apps/api`, `string.Trim(char[])` com essa lista.
- No `apps/frontend`, uma expressão com a mesma lista.
- O U+0085 e o U+FEFF nas pontas **contam como mudança** nos dois lados, o que erra
  para o lado seguro.

**Onde vive (convenção 2):** a regra é uma linha com um consumidor, o
`McpServer.UpdateDetails`, e a D-1 da #161 também a usará, no mesmo método. Por
isso não ganha arquivo: fica como método privado estático da entidade
(`UrlChanged`), com a lista como constante ao lado. No frontend, um utilitário
(`utils/urlChanged.ts`), porque o formulário e o `connectionTestMode` usam.

**O acordo entre os dois lados** (convenção 11, na forma possível sem projeto
comum): a mesma tabela de casos nos testes dos dois lados. Com texto e a mesma
lista, a tela e a API concordam por construção, e o caso "a tela não avisa e a API
recusa" da primeira redação **deixa de existir**. Não sobra nenhum: a medição do
V10 era o único ponto de divergência possível, e a lista explícita o fecha. A
tabela inclui o U+0085 e o U+FEFF, para que uma troca da lista por um `trim`
nativo reprove nos dois lados.

**O cenário da URL gravada por SQL direto saiu.** Ele existia para o caso em que um
dos valores não era URL `http`/`https` e o comparador caía para texto. Com a
comparação sempre de texto, não há ramo novo a cobrir: uma URL inválida é só mais
uma string.

**Alternativas recusadas:**

- **`Trim()` nativo nos dois lados:** discordam em dois caracteres (V10).
- **Aparar só o valor digitado** (como no `Main.dc.html`): a URL persistida com
  espaço avisaria sem mudança.
- **Normalizar no cadastro** (gravar a URL aparada): muda o cadastro e os dados
  existentes, fora do escopo, e não dispensa o `trim` na comparação das linhas já
  gravadas.

### D3. Quando a regra vale

| situação | resultado |
|---|---|
| tipo mantido, `BearerToken` ou `CustomHeader`, URL mudou, credencial em branco | **400 `credential`**, motivo `UrlChanged`, registro intacto |
| tipo mantido, URL mudou, credencial informada | salva a credencial nova (como hoje) |
| tipo mantido, URL igual depois do `trim`, credencial em branco | mantém (como hoje) |
| **tipo mudou e URL mudou, credencial em branco** | **400 `credential`, motivo `TypeChanged`**, com a mensagem de hoje ("A credencial é obrigatória para o tipo de autenticação informado."). A troca de tipo já exige a credencial e é a causa mais forte, a mesma precedência da tela (E5) |
| tipo mudou, URL igual | regra do D4 da #160 (como hoje) |
| tipo `None` (mantido ou novo) | não se aplica: não há credencial |

**Mecanismo:** `UpdateDetails` passa a limpar `EncryptedCredential` também quando o
tipo continua o mesmo, exige credencial, e `UrlChanged(Url, url)` é verdadeiro. A
checagem que já existe no handler (`CredentialMissing`) produz o 400 antes do
`SaveChanges`. É o mesmo mecanismo do D4 da #160, sem caminho novo de decisão. O
resultado passa a carregar o **motivo** (`TypeChanged`, `UrlChanged` ou `Missing`),
decidido pela ordem da tabela, para a mensagem do D6.

### D4. O que a #161 reaproveita

Não há mais comparador a reaproveitar. A #161 reaproveita:

- **a regra:** a D-1 dela aplica a mesma comparação de texto à `Url` do servidor MCP
  no tipo OAuth;
- **o método `UrlChanged` e a lista do `trim`**, no mesmo `McpServer.UpdateDetails`,
  no mesmo app. Não há `libs/` nem referência entre apps;
- **o motivo `UrlChanged`** no resultado do update e a mensagem do 400;
- **o padrão da tela:** o utilitário `urlChanged` do frontend e o aviso dentro do
  campo, que a #310 usa.

### D5. Tela: aviso, credencial obrigatória e teste bloqueado

Em edição, com o tipo mantido e exigindo credencial, quando `urlChanged(urlSalva,
urlAtual)` é verdadeiro:

- o aviso, dentro do campo de credencial, no lugar do aviso de troca de tipo e com
  a mesma forma visual. O de troca de tipo tem precedência quando os dois valeriam
  (E5);
- o campo de credencial obrigatório, com a mensagem do D6 se o usuário submeter em
  branco, sem enviar a requisição;
- `connectionTestMode` recebe `savedUrl` e `url`, e devolve `blocked` quando a URL
  mudou e a credencial está em branco, com a nota do D6;
- **o aviso continua visível depois de a credencial ser digitada** (E3), com o
  asterisco: a causa do aviso continua verdadeira enquanto a URL for outra;
- com a URL igual depois do `trim`, nada muda em relação a hoje: o teste salvo usa a
  configuração salva, e a nota existente já diz isso.

A regra `blocked` fica numa função pura, como hoje, e se testa sem montar o
formulário (convenção 20). Como a comparação é a mesma nos dois lados (D2), não há
estado de "400 da API que a tela não avisou" a desenhar.

### D6. Textos (fechados pela aprovação do protótipo, versão `1795581103-b5ce`)

| onde | `BearerToken` | `CustomHeader` |
|---|---|---|
| aviso no campo | "Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url." | "Mudou a Url do servidor MCP. Informe o token de novo: o token salvo não é reaproveitado com outra Url." |
| erro do campo, ao submeter em branco | "Informe a credencial de novo para salvar esta alteração." | "Informe o token de novo para salvar esta alteração." |
| nota do teste bloqueado | "Para testar esta alteração, informe a credencial." | "Para testar esta alteração, informe o token." |
| 400 da API em `credential` (motivo `UrlChanged`) | "A Url do servidor MCP mudou. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url." | idem |

A API não distingue "credencial" de "token": o `CustomHeader` chama de "Token" só na
tela. A mensagem dos outros motivos não muda: `TypeChanged` e `Missing` continuam
com "A credencial é obrigatória para o tipo de autenticação informado.". "Url" é o
rótulo do campo no formulário.

**Decisões fechadas pela aprovação do protótipo:** os textos acima, por tipo; o
aviso dentro do campo de credencial; a precedência do aviso de troca de tipo (E5);
o aviso visível depois de a credencial ser digitada (E3).

### D7. O nome do header não entra

Mudar o `AuthHeaderName` de um `CustomHeader` continua mantendo o token. O token
vai à mesma origem, em outro header (V4), e o D4 da #160 decidiu isso pelo caso
real do fornecedor que renomeia o header. **Alternativa recusada:** exigir o token
na troca de nome. Trataria uma mudança de formato como mudança de destino, contra
uma decisão registrada e sem caso novo.

### D8. Divulgação, versão e advisory

Pela exceção de segurança da convenção 23:

- **O que os textos públicos citam** (convenção 23, exceção de segurança): os
  artefatos da change, o texto do PR e os comentários de código citam o achado,
  quando citam, **só pelo identificador e pelo componente**
  (`GHSA-42ww-gjh2-q7x8`, `apps/api`). Reprodução, mecanismo e o motivo de segurança,
  nunca. O identificador já está no diff (este `design.md` e o `proposal.md`), então
  o PR não ganha nada em omiti-lo.
- **Texto do PR** (título e corpo): "Edição de servidor MCP: trocar a Url do
  servidor passa a exigir a credencial de novo (#316)". O corpo descreve a regra e
  as telas como comportamento, com `Closes #316`, sem reprodução.
- **`CHANGELOG.md`**, em `[Unreleased]`, seção `Changed`: "**Trocar a Url de um
  servidor MCP passa a exigir a credencial de novo** (#316). Na edição de um
  servidor `BearerToken` ou `CustomHeader`, mudar a Url sem informar a credencial
  responde 400 em `credential`; a Url é comparada inteira, só sem os espaços das
  pontas. O formulário avisa e bloqueia o teste de conexão até a credencial ser
  informada." O `CHANGELOG` é para quem usa, e o identificador do advisory entra nele
  só depois da publicação (passo 8 abaixo).
- **Versão:** `1.0.1`, uma release de correção logo depois do merge (convenção 26,
  "Patch para correção"). A mudança de comportamento é BREAKING para quem usa a
  rota do painel, mas a rota não é A2A, token nem rota pública (V8), que é o que a
  convenção 26 chama de contrato com quem integra. Por isso não é major.
- **Advisory:** publicado **pelo dono**, depois de a `1.0.1` estar implantada, com
  `patched_versions` `1.0.1` e o crédito. Até lá fica em rascunho. O texto publicado
  não cita achado que ainda não foi publicado: a seção "Correção proposta" é revista
  antes, com o texto aprovado pelo dono (decisão de 25/11/2026). A publicação é o
  momento em que o `CHANGELOG` pode citar o identificador, numa linha nova sob a
  `1.0.1`, por um PR do dono.
- **A `1.0.1` sai sozinha, logo depois do merge** (decisão do dono, 25/11/2026; era a
  Open Question 1). Passos, pela convenção 26, nesta ordem:
  1. merge do PR desta change em `main`;
  2. PR de release, um commit só, que muda juntos: o `CHANGELOG.md` (o
     `[Unreleased]` vira `[1.0.1] - AAAA-MM-DD`, um `[Unreleased]` vazio entra acima,
     e os links de comparação do rodapé ganham a `1.0.1`); o
     `apps/frontend/package.json` com o `package-lock.json` (`npm version 1.0.1
     --no-git-tag-version`); e a `<Version>` do `Directory.Build.props` da raiz. O
     `ProductVersionCoherenceTests` passa;
  3. merge do PR de release;
  4. tag no commit do merge: `git tag -a v1.0.1 -m "v1.0.1"`, e push da tag;
  5. release no GitHub a partir da tag, com notas para quem usa, sem número de issue
     nem de PR, e o link para o `CHANGELOG` da tag. O texto das notas segue o do
     `CHANGELOG` (neutro, D8);
  6. implantação da `1.0.1` (`docs/deployment.md`);
  7. **publicação do advisory GHSA-42ww-gjh2-q7x8, pelo dono**, com a versão
     corrigida `1.0.1`, depois de confirmada a implantação;
  8. depois da publicação, um PR do dono pode acrescentar ao `CHANGELOG`, sob a
     `1.0.1`, a linha que cita o advisory.

  Cada passo é tarefa no grupo 7 do `tasks.md`, e o 7 é do dono.
- **`SECURITY.md`:** não muda. Ele já diz como reportar e o que é sensível; o
  processo interno de achado está na convenção 23.

**Alternativas recusadas:**

- **Esperar a próxima minor:** deixa a correção parada sem motivo de produto, e o
  advisory sem versão corrigida para citar.
- **Major (`2.0.0`):** a convenção 26 reserva major para contrato com quem integra,
  e a rota é do painel.
- **Citar o advisory no `CHANGELOG` antes da publicação:** a linha aponta para um
  registro que quem lê o `CHANGELOG` não consegue abrir.

### D9. Ordem de deploy

`apps/api` e `apps/frontend` sobem juntos, no mesmo `docker compose up`
(`docs/deployment.md`). Se só um subir:

- **só o `apps/api`:** o formulário antigo não avisa, envia o `PUT` com a
  credencial em branco, e recebe 400 em `credential` com a mensagem do D6. O
  formulário já mostra 400 de validação no campo. Nada é gravado;
- **só o `apps/frontend`:** a tela exige a credencial onde a API antiga não
  exigiria. É mais estrita, sem perda.

Rollback de qualquer um dos dois é seguro pelo mesmo motivo. Sem migração, sem
variável nova, e o `apps/workers` não muda.

### D10. A exceção de segurança da convenção 23

O texto aprovado pelo dono (comentário da #316) entra no
`01-ARQUITETURA_E_CONVENCOES.md` como parágrafo novo da convenção 23, sem edição.
Entra aqui porque esta change arquiva antes da #161 e é a primeira a precisar da
regra (decisão do dono, 24/11/2026).

## Estrutura de pastas proposta

```
openspec/changes/mcp-edicao-servidor-url/
  design/
    BRIEFING-PROTOTIPO.md                 # registro do pedido do protótipo
    PROTOTIPO.md                          # fonte, versões, decisões do dono, regras de uso
    Main.dc.html, Erros.dc.html,          # cópia sem edição do protótipo aprovado,
    Testes.dc.html, canvas.json           #   versão 1795581103-b5ce, sha256 conferidos

apps/api/src/Buteco.Api/McpServers/
  Entities/CredentialClearReason.cs       # novo: o motivo da limpeza (ver "Divergências da implementação")
  Entities/McpServer.cs                   # alterado: UrlChanged e a lista do trim (D2); UpdateDetails
                                          #   limpa a credencial quando a URL muda com o tipo mantido,
                                          #   e expõe o motivo (D3)
  Commands/UpdateMcpServer/
    UpdateMcpServerCommandHandler.cs      # alterado: motivo do CredentialMissing (D3)
    UpdateMcpServerResult.cs              # alterado: motivo
  Endpoints/McpServerEndpoints.cs         # alterado: mensagem por motivo (D6)

apps/api/tests/Buteco.Api.Tests/
  McpServerUrlChangeTests.cs              # novo: a tabela do D2 pelo endpoint, e os cenários de
                                          #   "Atualização de servidor MCP" desta change

apps/frontend/src/features/mcp-servers/
  utils/urlChanged.ts                     # novo: a mesma regra e a mesma lista (D2)
  utils/urlChanged.test.ts                # novo: a mesma tabela do D2
  utils/connectionTestMode.ts             # alterado: savedUrl e url (D5)
  utils/connectionTestMode.test.ts        # alterado
  components/McpServerForm.tsx            # alterado: aviso, obrigatoriedade, nota (D5, D6)
  components/McpServerForm.test.tsx       # alterado

01-ARQUITETURA_E_CONVENCOES.md            # alterado: exceção da convenção 23 (D10); modelo de
                                          #   domínio do McpServer
CHANGELOG.md                              # alterado: entrada neutra (D8)
```

Nada em `libs/`. Nenhum `ProjectReference` entre apps. `apps/workers` sem mudança.

### Divergências da implementação (convenção 9)

Nenhuma muda uma decisão D1 a D10, um requisito das specs ou a tabela de guardas.
São de forma:

- **O motivo.** O D3 dizia que o resultado carregaria `TypeChanged`, `UrlChanged`
  ou `Missing`. Na implementação, `McpServer.UpdateDetails` devolve um
  `CredentialClearReason` (`None`, `TypeChanged`, `UrlChanged`), num arquivo próprio
  em `Entities/`, e o `UpdateMcpServerResult` carrega um `MissingCredentialReason`
  com só `Missing` e `UrlChanged`. A troca de tipo cai em `Missing` porque as duas
  têm a mesma mensagem (D6), e um terceiro valor no resultado não teria consumidor.
- **O `trim` da tela.** O D2 previa uma expressão regular com a lista. O ESLint do
  projeto recusa caracteres de controle em regex (`no-control-regex`), então
  `trimUrlLikeApi` percorre as pontas com um `Set` dos mesmos códigos. A lista e o
  resultado são os mesmos.
- **O helper do teste do `connectionTestMode`.** O `editing()` existente ganhou
  `savedUrl` e `url` iguais por padrão, para os testes antigos compilarem com o
  campo obrigatório novo. Nenhuma asserção mudou.
- **Arquivos de teste.** Os cenários da API ficaram numa classe nova,
  `McpServerUrlChangeTests`, sobre a `McpConnectionTestFixture`, porque o re-teste
  precisa do servidor MCP falso. Os testes existentes de
  `McpServerEndpointsTests` e `McpServerCustomHeaderConnectionTests` não mudam a
  URL e passaram sem edição.

## Risks / Trade-offs

Cada risco tem contraparte verificável (convenção 10).

- **[A URL igual passa a exigir credencial]** → só o `trim` das pontas é aplicado
  (D2), e um valor idêntico nunca é mudança. Contraparte: cenário "URL igual com
  espaço nas pontas mantém a credencial" (API e tela) e a tabela do D2 nos dois
  lados.
- **[A tela e a API discordarem sobre o que mudou]** → mesma regra e mesma lista do
  `trim` nos dois lados (D2, V10). Contraparte: a tabela do D2 repetida nos testes
  dos dois lados, com o U+0085 e o U+FEFF, que reprovam se um lado voltar ao `trim`
  nativo.
- **[Atrito: qualquer mudança de URL pede a credencial]** → custo aceito pelo dono
  (D1). Contraparte: o aviso explica antes do envio, e o cenário "Trocar só o
  caminho sem credencial nova é rejeitado" fixa a regra para ela não ser afrouxada
  sem decisão.
- **[Tipo e URL mudando juntos devolverem a mensagem errada]** → a ordem do D3.
  Contraparte: cenário "Trocar o tipo e a URL juntos sem credencial".
- **[BREAKING para quem usa a rota fora do painel]** → a rota é do painel e
  autenticada. Contraparte: o cenário do 400 afirma também o registro intacto, e o
  `CHANGELOG` descreve a mudança.
- **[Deploy só de um dos apps]** → D9. Contraparte: o cenário do 400 (só a API) e
  o teste da tela que exige a credencial sem depender da resposta (só o frontend).
- **[O texto público revelar o achado antes da hora]** → D8. Não é testável. A
  contraparte é a revisão do dono sobre o texto do PR e do `CHANGELOG` antes do
  push, que já é regra (convenção 24).

## Demonstração de que cada guarda reprova (convenção 15)

| guarda | defeito reintroduzido | componente onde precisa reprovar |
|---|---|---|
| URL diferente exige credencial | `UpdateDetails` sem a regra | endpoint: o `PUT` com outra URL responde 200 e o re-teste usa a credencial salva |
| URL diferente exige, também na mesma origem | voltar a comparar só a origem (esquema, host e porta) | endpoint: o `PUT` com outro caminho responde 200 |
| URL igual mantém | exigir a credencial sempre que o tipo é mantido | endpoint: o `PUT` com a mesma URL (e com espaço nas pontas) responde 400 |
| mesmo `trim` nos dois lados | `Trim()` nativo na API, `trim()` nativo na tela | testes da tabela: os casos U+0085 e U+FEFF reprovam no lado trocado |
| motivo do 400 | mensagem fixa | endpoint: o texto bruto não contém "A Url do servidor MCP mudou" |
| tipo e URL juntos | motivo decidido pela URL antes do tipo | endpoint: a mensagem é a de `UrlChanged` |
| aviso da tela | `urlChanged` sempre falso | `McpServerForm.test.tsx`: o aviso não aparece |
| teste bloqueado | `connectionTestMode` sem a URL | `connectionTestMode.test.ts`: devolve `saved` |

## Migration Plan

0. **Portão:** protótipo de tela aprovado pelo dono, cumprido: versão
   `1795581103-b5ce` (https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK), copiada em
   `design/` com os sha256.
1. Sem migração de banco.
2. `apps/api` e `apps/frontend` no mesmo `docker compose up` (D9).
3. Release `1.0.1` sozinha, logo depois do merge, e o advisory publicado pelo dono
   depois da implantação, nos passos do D8.
4. Rollback: seguro nos dois apps (D9).

## Divergências do protótipo (convenção 17)

Conferência frase a frase do design contra a versão aprovada `1795581103-b5ce`
(`design/`, V9). A versão anterior, `1795578851-f777`, foi substituída pela revisão
do D1; a divergência P1 dela (o estado do campo depois de um 400 que a tela não
avisou) saiu, porque com a regra de texto esse estado não existe (D2, D5).

**Onde o design bate:**

| ponto | protótipo | design |
|---|---|---|
| textos do aviso, do erro, da nota, por tipo | os do item 4 da revisão | D6 |
| quando avisa | qualquer mudança da Url; "salva, com espaço no fim" não avisa | D1, D2 |
| lugar do aviso | dentro do campo, acima da descrição | D5 |
| precedência na troca de tipo (E5) | só o aviso de tipo; erro e nota da #168 | D3, D5 |
| aviso depois de digitar (E3) | continua, com o asterisco; teste habilitado | D5 |
| Url inalterada | sem aviso; nota do teste salvo de hoje, com a variante do `CustomHeader` | D5 |
| `None` | sem campo nem aviso | D3 |
| descrição e placeholder enquanto vale o aviso | "Enviada cifrada (AES-GCM) e nunca retorna na API." e "Credencial de acesso" | D6 |
| comparação | `url.trim() !== savedUrl` | D2, nos casos do quadro. O design apara os dois lados e usa a lista explícita (V10); os exemplos do quadro dão o mesmo resultado |

**Frases do protótipo conferidas contra o código e o design (convenção 13):**

| frase | fonte |
|---|---|
| "Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url." | D3: com a URL nova e a credencial em branco, a API não grava |
| "Sem digitar a credencial, o teste usa a configuração salva deste servidor" | `POST /mcp-servers/{id}/test` com a linha salva, `connectionTestMode` `saved` (V6) |
| "Para testar esta alteração, informe a credencial." | D5 (`blocked`) |
| "Enviada cifrada (AES-GCM) e nunca retorna na API." | a frase de hoje do formulário (convenção 3) |

**Divergência que sobra:** nenhuma.

## Open Questions

1. ~~A versão `1.0.1` sai sozinha logo depois do merge?~~ **Respondida em
   25/11/2026:** sim. Passos no D8.
2. ~~O protótipo de tela.~~ **Aprovado em 25/11/2026** (V9), versão
   `1795581103-b5ce`.

Nenhuma questão aberta.

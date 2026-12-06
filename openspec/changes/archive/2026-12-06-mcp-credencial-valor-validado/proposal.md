**Issue:** #167

## Why

A credencial de um servidor MCP `BearerToken` é gravada sem validação de valor e vai
para `Authorization: Bearer <credencial>` nos `AdditionalHeaders` do SDK, que os copia
com `TryAddWithoutValidation`. O `SocketsHttpHandler` escreve CR/LF cru: a #167 mediu
`x\r\nX-Injetado: 1` chegando como uma linha de header própria. O `CustomHeader` já
recusa esse valor desde a #160 (`McpAuthHeaderRules.ValidateTokenValue`); o
`BearerToken` ficou de fora porque estender a regra mudava o contrato de um tipo
existente.

O dono decidiu em 06/12/2026 assumir essa mudança agora, em change própria, **antes**
da #341 (fatia 0 das Ferramentas, #340): a #341 extrai as regras de credencial para
reuso sem mudar comportamento, e não pode levar a falha junto para a `HttpTool`.

## O que a leitura do código corrigiu no enunciado

O pedido dizia "recusada com 400 também em Bearer **e OAuth**". O tipo
`OAuthClientCredentials` **já** recusa: o secret passa por `McpOAuthRules.ValidateSecret`
(`0x20`–`0x7E`, sem espaço nas pontas; spec `mcp-server-catalog`, "Validação da
configuração OAuth client credentials", cenário "Secret com quebra de linha é rejeitado
sem ecoar o valor"), e o `access_token` emitido é conferido nos dois apps
(`0x21`–`0x7E`; spec `mcp-oauth-client-credentials`). E o secret não vai num header
cru: vai codificado no Basic ou no corpo do formulário. **A lacuna de escrita é só o
`BearerToken`** (`design.md`, V1).

A leitura achou uma segunda lacuna, que a #167 não cita: **nenhum caminho que conecta a
partir da linha salva reconfere o valor da credencial**, em nenhum tipo. O
`apps/api` reconfere só o *nome* do header (`McpConnectionTester.RejectedCustomHeaderMessage`),
e o `apps/workers` também (`McpToolSetResolver`). Uma credencial `BearerToken` gravada
antes desta change, ou por SQL direto, continuaria injetando header no re-teste, na
descoberta de tools, no vínculo de agente e na execução (`design.md`, V2 e D2).

## What Changes

- **apps/api, escrita** (**BREAKING** para o contrato do `BearerToken`): no cadastro, na
  atualização que informa credencial nova e no teste de configuração não salva, uma
  credencial `BearerToken` com caractere fora de `0x20`–`0x7E`, ou com espaço no início
  ou no fim, é recusada com 400 em `credential`, pela mesma regra e com as mesmas
  mensagens do `CustomHeader`, sem o valor na resposta (`design.md`, D1).
- **apps/api, linha salva**: o re-teste, a descoberta de tools e a validação do vínculo
  de agente recusam, antes de qualquer requisição à URL, uma credencial decifrada de
  `BearerToken` ou `CustomHeader` com caractere fora de `0x20`–`0x7E`. Falha com o
  **motivo novo `SavedCredentialInvalid`** em `McpConnectionTestFailureReason`, no
  espírito do `CredentialDecryptionFailed` (causa local, distinta de
  `CredentialRejected`), e mensagem fixa que manda informar a credencial de novo, sem o
  valor. No vínculo de agente, o motivo chega pelo `detail` do 502, que já traz a ação; o
  formato do 502 não muda (`design.md`, D2, D3 e D11).
- **apps/workers, linha salva**: a resolução de tools exclui do conjunto, antes de
  montar o transporte, o servidor `BearerToken` ou `CustomHeader` cuja credencial
  decifrada tenha caractere fora de `0x20`–`0x7E`, com um aviso no log sem o valor e sem
  a exceção. A execução continua com os outros servidores (convenção 4; `design.md`, D2
  e D4).
- **apps/frontend**: o motivo novo entra no tipo `McpConnectionTestFailureReason` e no
  resultado do teste de conexão (`ConnectionTestResultAlert`), com a orientação *"A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo."* e o
  motivo como rótulo técnico. O 400 em `credential` do Bearer já chega ao campo pelo
  mapeamento genérico de `fieldErrorsFrom`, e um teste novo prende esse caminho
  (`design.md`, D5).
- **acordo entre `apps/api` e `apps/frontend`** (convenção 12): o enum atravessa o fio
  como string, e hoje não há teste de acordo entre a lista da API e a do frontend. Esta
  change cria um: um teste do `apps/api` lê os arquivos reais do frontend e compara com
  os nomes que a API serializa (`design.md`, D12).
- **docs**: `CHANGELOG.md` em `[Unreleased]` (com a quebra de contrato), a entrada no
  `02-HISTORICO_E_STATUS.md` e a frase de credencial do modelo de domínio do `McpServer`
  no `01-ARQUITETURA_E_CONVENCOES.md`.
- **Fora do escopo:** o tipo `OAuthClientCredentials` (já coberto, V1); a extração das
  regras (#341); as Ferramentas (#340); migração ou limpeza de linhas salvas (D2:
  recusar no uso basta, e o operador corrige pela edição); qualquer passo de versão.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `mcp-server-catalog`: "Validação do valor do token do header customizado" passa a
  valer para o `BearerToken` também (e muda de nome); "Envio da credencial conforme o
  tipo de autenticação nas conexões de apps/api" ganha a recusa da credencial salva com
  caractere inválido.
- `mcp-tool-execution`: "Autenticação da conexão MCP na execução" ganha a exclusão do
  servidor cuja credencial salva tem caractere inválido.
- `mcp-server-catalog-ui`: requisito novo com a orientação do motivo
  `SavedCredentialInvalid`.

## Impact

- **apps/api**: `McpServers/Endpoints/McpServerEndpoints.cs` (validação do
  `BearerToken`), `McpServers/Validation/McpAuthHeaderRules.cs` (a regra de caractere
  isolada para a reconferência), `McpServers/Connectivity/McpConnectionTester.cs` (o
  ponto único por onde passam os três caminhos de linha salva); testes de integração com
  Postgres real (Testcontainers) e servidor falso que registra os headers brutos.
- **apps/workers**: `Mcp/McpToolSetResolver.cs`; testes do resolvedor com servidor falso
  e linha gravada por SQL direto.
- **apps/frontend**: `features/mcp-servers/types/mcpServer.ts` e
  `features/mcp-servers/components/ConnectionTestResultAlert.tsx`, com os testes ao lado;
  o teste do 400 em `features/mcp-servers/pages/`.
- **Contrato**: o `POST /mcp-servers`, o `PUT /mcp-servers/{id}` e o
  `POST /mcp-servers/test` passam a responder 400 em `credential` para uma entrada
  `BearerToken` que hoje respondem 201/200. Um valor novo no enum
  `McpConnectionTestFailureReason` (`SavedCredentialInvalid`). Nenhuma rota nem campo
  novo; o 502 do vínculo fica no formato de hoje.
- **Sem migração**, sem configuração nova, sem dependência nova.

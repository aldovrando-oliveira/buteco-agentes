**Issue:** #316

## Why

Hoje a credencial salva de um servidor MCP está vinculada ao **tipo** de
autenticação para o qual foi informada: trocar o tipo exige credencial nova (D4
da #160): a credencial só é limpa quando o tipo muda. O comportamento está
registrado no advisory privado
GHSA-42ww-gjh2-q7x8 (componente `apps/api`).

Esta change faz a credencial ficar vinculada também à URL para a qual foi
informada. O caminho também identifica o destino: **a credencial salva não é
reaproveitada quando a URL muda.** Ela é o portão 0.5 da change
`mcp-autenticacao-oauth-client-credentials` (#161), que aplica a mesma regra ao
tipo OAuth.

## What Changes

- **apps/api**: **BREAKING (comportamento de API)**: em `PUT /mcp-servers/{id}`
  de um servidor `BearerToken` ou `CustomHeader`, com o tipo mantido, qualquer
  mudança da `url` sem informar credencial responde 400 em `credential`, e o
  registro persistido não muda. A URL é comparada inteira, como texto, só sem os
  espaços das pontas (`design.md`, D1 e D2). Informar a credencial junto continua
  salvando normalmente. A mensagem do 400 diz que a Url do servidor mudou.
- **apps/frontend**: no formulário de edição, quando a URL muda e o tipo é
  mantido, o aviso de que a credencial precisa ser informada de novo, a
  credencial obrigatória e o "Testar conexão" desabilitado (`connectionTestMode`
  devolve `blocked`). A comparação é a mesma da API, com o mesmo `trim`, e a
  autoridade continua sendo a API.
- **docs**: a exceção de segurança da convenção 23 no
  `01-ARQUITETURA_E_CONVENCOES.md`, com o texto aprovado pelo dono (comentário da
  #316), e a regra nova no modelo de domínio do `McpServer`.
- **Portão cumprido:** protótipo de tela aprovado pelo dono em 25/11/2026 (versão
  `1795581103-b5ce`), copiado em `design/` (`design/PROTOTIPO.md`).
- **Fora do escopo:** a correção do S2 (#320, advisory GHSA-3j3v-pm5v-5jqv), a validação de formato da
  URL (#317), o log do `apps/workers` (#318) e tudo da #161.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `mcp-server-catalog`: "Atualização de servidor MCP" ganha a regra da URL.
- `mcp-server-catalog-ui`: "Edição de servidor MCP pela interface" ganha o aviso e
  a credencial obrigatória na mudança da URL; "Teste de conexão exibido inline na
  interface" ganha o bloqueio do teste nesse caso.

## Impact

- **apps/api**: `McpServers/Entities/McpServer.cs` (`UpdateDetails` e a
  comparação da URL), `UpdateMcpServerCommandHandler` e
  `UpdateMcpServerResult` (motivo do 400), `McpServerEndpoints` (mensagem).
  Nenhuma migração.
- **apps/frontend**: `features/mcp-servers/components/McpServerForm.tsx`,
  `utils/connectionTestMode.ts`, um utilitário novo de comparação da URL, e os
  testes.
- **apps/workers**: nenhuma mudança. Ele lê a linha persistida, e a regra só age
  na edição.
- **Docs**: `01-ARQUITETURA_E_CONVENCOES.md` e `CHANGELOG.md`, com texto neutro
  (`design.md`, D8).
- **Release:** sai sozinha, logo depois do merge, numa versão de correção, a
  `1.0.1` (convenção 26). Depois de implantada, o dono publica o advisory
  (`design.md`, D8; `tasks.md`, grupo 8).
- **Deploy:** `apps/api` e `apps/frontend` no mesmo `docker compose up`. Nenhuma
  variável de ambiente nova. Nenhuma dependência nova.
- **Nenhuma referência de projeto** entre apps, e nada em `libs/`.

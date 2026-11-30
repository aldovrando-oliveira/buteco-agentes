**Issue:** #324

## Why

Desde a #316 (change `mcp-edicao-servidor-url`), trocar a `Url` de um servidor MCP
`BearerToken` ou `CustomHeader` com o tipo mantido e sem informar a credencial
responde 400 em `credential`, para qualquer papel. Para o Admin isso é atrito sem
ganho: mudar o endereço de um servidor obriga a refazer a autenticação. O dono
decidiu em 30/11/2026 que a regra passa a depender do papel: **o Admin troca a `Url`
mantendo a credencial salva; o Operador continua precisando informá-la.** O motivo
da regra da #316 segue registrado no advisory privado GHSA-42ww-gjh2-q7x8 (componente
`apps/api`, `McpServers`).

Esta change é o portão 0.11 da `mcp-autenticacao-oauth-client-credentials` (#161):
ela muda o requisito "Atualização de servidor MCP" e a regra que a D-1 daquela change
segue.

## What Changes

- **apps/api**: em `PUT /mcp-servers/{id}` de um servidor `BearerToken` ou
  `CustomHeader`, com o tipo mantido, a `Url` mudada e a credencial em branco:
  - quem chama é um **Admin pelo papel gravado no banco** (`CurrentUser.FindAdminAsync`,
    o critério das rotas de Admin): 200, a credencial salva é mantida, e o `apps/api`
    loga em `Information` quem trocou, quando, e a origem anterior e a nova
    (`design.md`, D1, D2 e D6);
  - qualquer outro caso (Operador, token sem usuário, usuário inativo): 400 em
    `credential`, registro intacto, como hoje.
  A comparação de `Url` continua uma só, no `McpServer.UpdateDetails`. A regra da
  troca de **tipo** não muda, para nenhum papel.
- **apps/frontend**: no formulário de edição, o Admin que muda a `Url` vê um aviso de
  que a credencial salva passa a ser usada na `Url` nova, a credencial continua
  opcional, e o "Testar conexão" fica desabilitado com uma nota que diz por quê e o
  que fazer. O Operador continua com o aviso, a credencial obrigatória e o teste
  desabilitado de hoje, e o aviso ganha uma frase dizendo que um Admin pode fazer a
  troca mantendo a credencial (`design.md`, D4 e D5). O papel da tela vem de
  `auth/roles.ts`, como as demais permissões.
- **docs**: o modelo de domínio do `McpServer` no `01-ARQUITETURA_E_CONVENCOES.md`,
  e o `CHANGELOG.md` em `[Unreleased]`.
- **Portão:** nova versão aprovada do protótipo da #316 (canvas
  https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK, hoje `1795581103-b5ce`), feita
  pelo dono a partir de `design/BRIEFING-PROTOTIPO.md`. Nenhum código antes dela
  (`tasks.md`, grupo 0).
- **Fora do escopo:** o tipo OAuth (#161 aplica a mesma regra depois desta change, à
  `Url` do servidor, à URL de token e ao client id); a #322; trilha de auditoria
  persistida (Open Questions); qualquer passo de versão.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `mcp-server-catalog`: "Atualização de servidor MCP" passa a manter a credencial na
  troca de `Url` quando quem chama é Admin pelo papel gravado, com o registro no log.
- `mcp-server-catalog-ui`: "Edição de servidor MCP pela interface" ganha o aviso do
  Admin e a frase nova do aviso do Operador; "Teste de conexão exibido inline na
  interface" ganha a nota do Admin para o teste desabilitado.

## Impact

- **Contrato da API:** nenhum campo novo. Muda o resultado de uma combinação (Admin,
  tipo mantido, `Url` mudada, credencial em branco): de 400 para 200. A mensagem do
  400 não muda.
- **apps/workers:** nenhuma mudança. A execução lê a `Url` e a credencial da linha no
  momento do uso (`McpToolSetResolver.cs:99-118`).
- **Deploy:** sem migração. Qualquer ordem entre `apps/api` e `apps/frontend` é segura
  (`design.md`, D10).
- **Advisory GHSA-42ww-gjh2-q7x8:** atualizado em privado, com o ok do dono (D8).

**Issue:** #341

## Why

As Ferramentas (#340) usam as mesmas quatro autenticações dos servidores MCP, com a mesma
regra de credencial presa ao tipo e ao destino. Hoje essas regras moram dentro do domínio
MCP: no `apps/api`, espalhadas entre a entidade `McpServer`, os endpoints e o
`McpConnectionTester`; no `apps/workers`, o cache de token e o handler de Bearer recebem o
tipo `McpServer`. Copiá-las para a `HttpTool` (#342) duplicaria regras de segurança que já
tiveram três correções (#316, #320, #167), e dois caches de token teriam duas políticas de
espera depois de falha.

Esta é a fatia 0 da #340 (decisão D5): **reorganização sem mudança de comportamento**. A #167
veio antes, em change própria, e já está na `main` (`8d20ca1`); esta change extrai as regras
já corrigidas.

## What Changes

**`apps/api`** — nasce `Buteco.Api/OutboundAuth/`, sem dependência de `McpServer` nem de nada
do domínio MCP:

- os tipos da configuração de autenticação saem do domínio MCP com nome neutro, **sem mudar
  o nome de nenhum membro** (que é o contrato de fio, de coluna e do espelho no
  `apps/workers`): `McpServerAuthType` → `OutboundAuthType`, `McpOAuthClientAuthMethod` →
  `OAuthClientAuthMethod`, `McpOAuthSettings` → `OAuthClientCredentialsSettings`,
  `McpAuthConfiguration` → `OutboundAuthConfiguration`;
- as regras de entrada mudam de lugar e de nome, com o mesmo texto: `McpAuthHeaderRules` →
  `OutboundAuthHeaderRules`, `McpOAuthRules` → `OAuthClientCredentialsRules`;
- três decisões hoje privadas viram funções da pasta nova:
  - a validação da autenticação, hoje `ValidateAuthentication` e `ValidateOAuth` privados de
    `McpServerEndpoints`, com o padrão do envio do `resource` como parâmetro (o MCP passa
    `true`);
  - a decisão de limpar a credencial, hoje dentro de `McpServer.UpdateDetails`, com o
    `Differs` e o `CredentialClearReason`;
  - a escolha da política do Admin (#324), hoje no endpoint de atualização, e a montagem dos
    headers de autenticação, hoje no `McpConnectionTester.BuildTransport`;
- `McpServer`, os endpoints, o tester e o handler de atualização ficam onde estão e passam a
  chamar a pasta nova.

**`apps/workers`** — nasce `Buteco.Workers/OutboundAuth/`:

- `McpOAuthTokenCache` e `McpOAuthBearerHandler` passam a receber um **record de alvo**
  (chave do alvo, configuração do pedido de token, impressão da configuração) em vez do
  `McpServer`, com nome neutro (`OAuthTokenCache`, `OAuthBearerHandler`). Um cache singleton
  só, com uma política só de espera depois de falha, para o MCP hoje e as Ferramentas depois;
- a chave do cache distingue o catálogo de origem do alvo, além do id;
- as dependências do cache vão junto, com nome neutro (cliente de token, exceção, prazos,
  `resource`, redação). O nome do `HttpClient` nomeado do pedido de token **não** muda, porque
  aparece na categoria de log;
- o `McpToolSetResolver` e o `McpTransportFactory` montam o alvo a partir do `McpServer`,
  com a mesma impressão de hoje.

**Nada muda para quem usa o sistema:** nenhuma rota, status, mensagem, campo, coluna,
migração, evento de log (nome, EventId e propriedades) nem motivo do resultado de teste. Os
testes atuais passam **sem nenhuma asserção alterada**; o que muda neles é só referência de
tipo e montagem de argumento (`design.md`, D9).

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `mcp-tool-execution`: **só texto, nenhum comportamento.** O cenário "Todo tipo gravado pelo
  apps/api é conhecido pelo apps/workers" cita o enum do `apps/api` pelo nome
  (`McpServerAuthType`), que esta change troca. O delta troca o nome do tipo por "tipo de
  autenticação" e não muda WHEN nem THEN. **Achado da leitura, aceito pelo dono em 06/12**
  (`design.md`, D13): a #341 previa nenhuma spec mudando. A `mcp-tool-execution` muda só no
  texto porque o cenário cita o nome de um tipo do CLR que esta change renomeia; o que o
  cenário exige (todo membro gravado pelo `apps/api` é conhecido pelo `apps/workers` com o
  mesmo nome) é igual antes e depois, e o delta não acrescenta nem altera WHEN ou THEN.

Qualquer outra spec que precisar mudar durante a implementação é achado, e a implementação
para (`design.md`, D9).

## Impact

- **`apps/api`:** `McpServers/Validation`, `McpServers/Entities` (os três tipos que saem e a
  decisão tirada do `UpdateDetails`), `McpServers/Endpoints`, `McpServers/Connectivity`,
  `McpServers/Commands/UpdateMcpServer`, o `AppDbContext` (só tipo do CLR, sem migração) e os
  testes que referenciam os tipos movidos.
- **`apps/workers`:** `Mcp/OAuth` inteiro, `Mcp/McpTransportFactory`, `Mcp/McpToolSetResolver`,
  `Mcp/Entities` (o enum do método), `Program.cs` (registro dos singletons) e os testes que
  referenciam os tipos movidos.
- **`tests/CrossAppTaskStoreCompatibility.Tests`:** só os `using` de alias.
- **Documentação:** `01-ARQUITETURA_E_CONVENCOES.md` (onde as regras moram), `02` e `CHANGELOG`
  no fechamento; spec `mcp-tool-execution`, só o nome do tipo (D13).
- **Fora:** `apps/frontend` (o bloco de autenticação é da #347); a `HttpTool` (#342 em
  diante); o cliente de token do `apps/api` (`design.md`, D7); o nome da seção
  `Mcp:Destinations` e a #336.
- **Deploy:** nenhum passo. Sem migração, sem configuração nova.

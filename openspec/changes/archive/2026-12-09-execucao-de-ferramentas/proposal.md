**Issue:** #345

## Why

As operações de Ferramenta já são cadastradas (#343, `bbd40f4`) e vinculadas a agentes (#344, `a272713`),
mas nenhum agente as chama: o `apps/workers` não lê as três tabelas. Esta é a fatia 4 da #340: as funções
das Ferramentas chegando ao modelo e sendo executadas no `apps/workers`, com o que o contrato
compartilhado (`libs/HttpToolContract`) precisa para que o "Testar" da #346 monte a mesma requisição e
mostre o mesmo texto.

## What Changes

**Leitura (`apps/workers`, sem migração)**

- Espelhos de `HttpTool`, `HttpToolOperation` e `AgentHttpToolOperation` no `AppDbContext` do worker, no
  idioma de `Mcp/Entities`: credencial e valor fixo secreto no formato do `AesGcmEnvelope`, decifrados
  pela cifra nova do worker com a chave `HttpTools:CredentialEncryptionKey`; enums pelo nome do membro,
  com valor desconhecido lido como nulo; `oauth_send_resource` lido sem o `?? true` do MCP; `BodySchema`
  lido como texto da coluna `json`, com a ordem das chaves preservada.
- Checagem de boot da `HttpTools:CredentialEncryptionKey` no worker (convenção 8): presente, base64 de
  32 bytes, diferente de `Mcp:CredentialEncryptionKey`. A variável `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY`
  passa a chegar ao serviço `workers` do `docker-compose.prod.yml`, com `:?`, e a chave de
  desenvolvimento entra no `appsettings.Development.json` do worker, com o mesmo valor do `apps/api`.
- Acordo entre os apps (convenção 11): `HttpToolCrossAppCompatibilityTests` em
  `tests/CrossAppTaskStoreCompatibility.Tests`, no molde do `McpServerCrossAppCompatibilityTests`.

**Resolução, sem rede**

- `HttpToolSetResolver`: as operações vinculadas ao agente, com a Ferramenta inativa filtrada aqui (a
  #344 aceita o vínculo e delega o filtro), em ordem estável.
- Cada operação vira uma `AIFunction` própria, cujo `JsonSchema` é o `Parameters` de
  `HttpToolFunctionProjection.Project`, a mesma projeção da prévia "O que o agente vê" (R7).
- A linha salva é reconferida antes de entrar no conjunto: credencial ou valor fixo que reprova na
  regra da #167, tipo ou configuração de autenticação inutilizável, URL base, timeout, nome de header
  reservado. Reprovando, a Ferramenta inteira (problema dela) ou só a função (problema da operação)
  fica fora, com log sem valor, no idioma do `SavedCredentialInvalid`.
- Quarto conjunto no `ToolNameDeduplicator`, com precedência MCP → delegação → conhecimento →
  Ferramentas (D2 da #340): vincular uma função que colide não renomeia nenhuma tool já existente (R10).

**Invocação**

- Conferência dos argumentos do modelo contra o schema da função antes de qualquer requisição:
  obrigatórios, tipos, `enum`, `minimum`, `maxLength` e argumento não declarado. Argumento inválido
  não gera requisição e volta ao modelo como resultado da função, com um motivo que só cita nomes do
  schema e regras, nunca valor.
- Montagem da requisição em `libs/HttpToolContract`, para onde se move a junção da URL base com o path
  (hoje `HttpToolOperationUrl`, no `apps/api`; a prévia passa a usar a da lib): cada valor de path
  codificado como um segmento só, query, headers (reservados recusados, R3), CR/LF recusado (R2),
  valores fixos (inclusive os secretos decifrados), body JSON.
- Autenticação pelo `OutboundAuth/` do worker (#341): Bearer, header customizado e OAuth com o
  `OAuthTokenCache` generalizado e um `HttpClient` de token próprio da Ferramenta.
- Conexão pelo `GuardedConnect`, sem redirect e sem proxy (D3), com o prazo de conexão de 5 s.
- Um prazo só por chamada, o timeout da operação ou da Ferramenta (1 a 30 s), cobrindo o pedido de
  token, a conexão, a resposta e a leitura do corpo (R8).

**Resposta ao modelo (V1 da #340)**

- 2xx, e 4xx, com `Content-Type` JSON em UTF-8: `HTTP <status>` mais o corpo, lido com limite no
  stream (R4), cortado no limite da operação ou da Ferramenta, com aviso de corte; segredos conhecidos
  da chamada omitidos do texto.
- 3xx, 5xx, corpo não JSON ou binário, falha de rede, destino recusado, falha de autenticação e
  timeout: só texto fixo, sem corpo. A conversa segue (convenção 4).
- A função "resposta → texto para o modelo" mora na lib, para a #346 mostrar o mesmo texto.

**Registro e log**

- A chamada é registrada pelo nome da função e pela Ferramenta, nunca pelo id da operação (a condição
  da exclusão real da #343).
- O log leva função, Ferramenta, status, duração e motivo. Nunca corpo, URL montada, argumentos com
  valor, credencial, token, segredo nem a exceção.

## Capabilities

### New Capabilities

- `http-tool-execution`: as funções das Ferramentas no `apps/workers` e o contrato da execução em
  `libs/HttpToolContract`: leitura das três tabelas e a cifra, checagem de boot da chave, resolução e
  reconferência da linha salva, a definição igual à prévia, conferência dos argumentos, montagem da
  requisição, autenticação, rede e prazo, a resposta ao modelo pelo V1, segredos fora do texto e do log,
  e o registro pelo nome da função.

### Modified Capabilities

- `agent-tool-namespace`: o conjunto final passa a ter quatro origens; Ferramentas entram por último na
  precedência e no aviso de colisão; a estabilidade passa a incluir os vínculos de operação.
- `workers-outbound-connect-timeout`: a conexão com a API de uma Ferramenta ganha o prazo de 5 s.
- `http-tool-operation-catalog`: a junção da URL e a lista de headers reservados dos parâmetros passam a
  ser as de `libs/HttpToolContract`, as mesmas da execução, sem mudança de comportamento no `apps/api`.
- `server-deployment`: a `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY` entra na lista dos segredos
  byte-idênticos entre `apps/api` e `apps/workers`, de fonte única.

`mcp-tool-execution`, `knowledge-tool-execution` e `agent-delegation-execution` **não** mudam: os testes
deles passam sem asserção alterada (regra de parada). `http-tool-catalog` também não: a checagem de boot
do worker nasce em `http-tool-execution`.

## Impact

- **`apps/workers`**: pasta nova `HttpTools/` (entidades, cifra e opções, checagem de boot, resolvedor,
  `AIFunction` própria, invocador, alvos OAuth, eventos de log); `Infrastructure/AppDbContext.cs`
  (mapeamento das três tabelas); `Mcp/ToolNameDeduplicator.cs` e `Mcp/ToolOrigin.cs` (quarto conjunto);
  `OutboundAuth/` (o cliente de token passa a usar o `HttpClient` nomeado do alvo);
  `Mcp/McpTransportFactory.cs` ou o registro de DI (os `HttpClient` da Ferramenta);
  `Agents/AgentExecutionService.cs` (quarto resolvedor); `Program.cs`; `appsettings.Development.json`.
- **`libs/HttpToolContract`**: conferência de argumentos, montagem da requisição (com a junção da URL e
  as regras de header), leitura limitada da resposta e o texto ao modelo. Continua sem rede, sem
  relógio e sem configuração; a leitura recebe o stream de quem chamou.
- **`apps/api`**: a prévia passa a usar a junção da lib e o `HttpToolOperationUrl` sai; a validação dos
  headers de parâmetro passa a consultar a lista da lib. Sem rota nova, sem migração, sem asserção
  alterada.
- **Testes**: `apps/workers/tests` (classes novas da execução e do dedupe), `libs/HttpToolContract.Tests`,
  `tests/CrossAppTaskStoreCompatibility.Tests` (o acordo novo).
- **Configuração e implantação**: `docker-compose.prod.yml` (a variável no serviço `workers`),
  `docs/configuration.md` e `docs/deployment.md`. Um deploy que esqueça a variável derruba o boot do
  worker, de propósito.
- **Não tocados**: `apps/frontend` (#347, #348, #349), o "Testar" (#346), `apps/inbox`,
  `apps/connectors`, migrações.

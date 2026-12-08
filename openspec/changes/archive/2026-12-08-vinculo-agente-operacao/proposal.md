**Issue:** #344

## Why

Uma operação cadastrada (#343, `bbd40f4`, PR #362) ainda não chega a nenhum agente. Esta é a fatia 3
da #340: o vínculo entre agente e operação de Ferramenta no `apps/api`, de que dependem a execução
(#345), a aba Ferramentas do agente (#349) e a contagem de "agentes que usam" do catálogo (#347).

## What Changes

- **Tabela N:N `agent_http_tool_operations`** (`AgentHttpToolOperation`: `AgentId`, `OperationId` e
  a cópia do `FunctionName`, só para o índice único da colisão), chave primária composta, FK para o agente e para a operação, as duas em `Cascade`: excluir a
  operação (exclusão real, #343) ou o agente apaga o vínculo. Sem lista em `jsonb`: as operações são
  catálogo persistido com id (D2 da #340; é o contraste com `AgentMcpServer.AllowedTools`, que existe
  porque as tools MCP são descobertas ao vivo).
- **`PUT /agents/{id}/http-tools`** com `{ "operationIds": [...] }`, no idioma do
  `PUT /agents/{id}/mcp-servers`: substitui o conjunto inteiro, é idempotente, lista vazia remove
  tudo, conjunto ausente ou nulo é `400`, agente inexistente é `404`, id de operação inexistente é
  `400` com os ids, nada gravado em qualquer recusa. Responde o agente completo.
- **O vínculo é por operação, explícito.** Não existe "Ferramenta vinculada" gravada: ela é derivada
  (pelo menos uma operação vinculada). Uma operação criada depois numa Ferramenta já usada pelo agente
  **não** entra sozinha nele.
- **Ferramenta inativa**: o vínculo é aceito e preservado, como o de base de conhecimento inativa
  (`agent-knowledge-binding`); a filtragem é da execução (#345) e o aviso, da tela (#349). Operação
  não tem estado inativo (tem exclusão real), então "operação inativa" não existe.
- **Colisão de nome de função entre Ferramentas (V3 da #340)**, comparação sensível a caixa, como o
  `ToolNameDeduplicator` e o índice da #343, e contando as Ferramentas inativas (elas voltam a valer
  na reativação):
  - no `PUT`: `400` quando duas Ferramentas diferentes do conjunto têm função com o mesmo nome, com
    os nomes e as Ferramentas na mensagem, nada gravado;
  - na edição da operação (`UpdateHttpToolOperationCommandHandler`, da #343): renomear uma função
    vinculada que passaria a colidir em algum agente é `400` em `functionName`, listando os agentes
    afetados, nada gravado;
  - a recusa é do banco: o vínculo guarda uma cópia do nome da função, com índice único
    `(AgentId, FunctionName)`, e a violação vira o `400`. Dois pedidos simultâneos nunca gravam juntos
    a colisão, sem bloqueio global (o `PUT` trava só o agente e as operações que lê; o renomear, só a
    operação). Operação excluída no meio do `PUT` vira o `400` de operação inexistente, nunca `500`;
  - colisão com tool MCP, de conhecimento ou de delegação **não** é conferida aqui: `__` já é
    proibido (#343), e o resto fica com o dedupe da #345, com as Ferramentas por último (D2). Os
    prefixos `search_` e `delegate_to_` continuam permitidos.
- **Resposta do agente** (`agent-catalog`): campo novo `httpTools`, `[{ id, operationIds }]`, em
  todas as respostas de agente. Só o que as telas previstas consomem: `id` (contagem de "Agentes" da
  #347, "Não vinculado" e contador da aba da #349) e `operationIds` (caixas e "N de M selecionadas"
  da #349). Nome, URL e estado vêm do catálogo `GET /http-tools`, e o `M` de
  `GET /http-tools/{id}/operations`, que a tela já precisa para desenhar as funções.
- **Papéis**: os do vínculo MCP (Admin e Operador). Linha nova na `RoleRoutes` e delta em
  `route-roles`.

## Capabilities

### New Capabilities

- `agent-http-tool-binding`: o vínculo N:N entre agente e operação de Ferramenta no `apps/api`:
  substituição do conjunto, recusas, Ferramenta inativa, vínculo explícito por operação, colisão de
  nome no vínculo e no renomear, cascata pelas duas FKs, ordem e formato de fio de `httpTools`,
  persistência.

### Modified Capabilities

- `agent-catalog`: a listagem e a consulta por id passam a trazer `httpTools`, e todas as outras
  respostas de agente também (criação, edição, ativação, desativação e as substituições dos outros
  vínculos).
- `route-roles`: a linha das escritas de agentes passa a incluir o vínculo de Ferramentas.
- `http-tool-operation-catalog`: a exclusão real da operação passa a apagar os vínculos de agente
  pela cascata (o texto atual diz que eles ainda não existem), e a edição ganha a recusa da colisão.

`agent-mcp-binding` **não** muda: o vínculo MCP continua como está, e os testes de
`AgentMcpBindings` passam sem asserção alterada (regra de parada). `panel-roles` também não: ela
descreve o `apps/frontend`, e a aba é a #349.

## Impact

- **`apps/api`**: pasta nova `AgentHttpToolBindings/` (entidade, requisição, comando, endpoint,
  consulta compartilhada da resposta e a conferência da colisão); `Infrastructure/AppDbContext.cs` e
  uma migração que só cria `agent_http_tool_operations`; `Agents/Responses/AgentResponse.cs` e os
  nove handlers que montam a resposta de agente (`Create`, `Update`, `Activate`, `Deactivate`,
  `GetById`, `List` e os `Replace` de MCP, delegação e bases); `HttpTools/Commands/UpdateHttpToolOperation/`
  (o renomear atualiza a cópia do nome nos vínculos e traduz a violação do índice); `Auth/RoleRoutes.cs`; `Program.cs` (o `Map` da rota nova).
- **Testes**: `apps/api/tests` (classes novas do vínculo; `RoleMatrixTests`,
  `FederatedClientWithoutProviderTests` e `AgentResponseWireFormatTests`, que constrói o record por
  posição e ganha o argumento novo, sem mudar asserção).
- **Configuração e implantação**: nenhuma variável nova. `/agents` já é encaminhado ao `apps/api`.
- **Não tocados**: `apps/workers` (o espelho da tabela e a execução são da #345, como o espelho de
  `http_tool_operations`), `apps/frontend` (#349 e #347), `libs/`, `apps/inbox`, `apps/connectors`.

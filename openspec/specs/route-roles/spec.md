# route-roles Specification

## Purpose
Diz quem pode o quê em cada rota que recebe o token do painel, no `apps/api`, no `apps/inbox` e no
`apps/connectors`: a matriz dos papéis Admin, Operador e Leitor por rota, a checagem de boot que
exige papel ou subject de serviço em toda rota autenticada, o `401` do token sem papel, as rotas só
de serviço e os prazos de uma mudança de papel (change `papeis-no-token`, #184; ver
`openspec/changes/archive/2026-11-09-papeis-no-token/`).
## Requirements
### Requirement: Matriz de papéis por rota nos três apps
O `apps/api`, o `apps/inbox` e o `apps/connectors` SHALL autorizar o token do painel (cliente `buteco-painel`, subject `operator`) por uma tabela fechada de papéis por rota (`RoleRoutes`), casada por método e `RoutePattern.RawText`, com os papéis `admin`, `operator` e `reader` (Admin, Operador e Leitor). O token do painel SHALL passar só nas rotas em cuja entrada esteja o `role` dele, e SHALL receber `403` nas outras, sem executar nenhuma lógica de negócio da rota. O subject `operator` SHALL NOT dar acesso implícito a nenhuma rota.

A tabela SHALL ser esta (A = `admin`, O = `operator`, L = `reader`):

| app | rotas | papéis |
|---|---|---|
| `apps/api` | leituras de agentes, provedores (`GET /providers`; a curadoria de modelos fica na linha só do Admin), MCP (inclusive `GET /mcp-servers/{id}/tools`), bases, documentos, eventos de documento, diagnóstico do índice, resumo de indexação e `/insights/*` | A O L |
| `apps/api` | escritas de agentes (inclusive vínculos de MCP, delegação, bases e operações de Ferramenta), MCP (inclusive `POST /mcp-servers/test` e `POST /mcp-servers/{id}/test`), bases e documentos (inclusive reindexar) | A O |
| `apps/api` | `/users/*` (inclusive convite, novo link, cancelamento, redefinição de senha, redefinição de 2 etapas, `PUT /users/{id}/role` e `DELETE /users/{id}/federated/{chave}`), `GET /identity` e `GET /identity/federated-providers` | A |
| `apps/api` | `/account/*` (inclusive `POST /account/federated/{chave}/connect` e `DELETE /account/federated/{chave}`) | A O L |
| `apps/api` | `/applications/*` (listar, ver, criar, editar, desativar, reativar, gerar e revogar segredo; listar, liberar, mudar operações e retirar agentes da aplicação) e `GET /agents/{id}/applications` | A |
| `apps/api` | `GET /agents/{id}/applications/count` | A O L |
| `apps/api` | curadoria de modelos: `GET /providers/models`, `GET /providers/{provider}/vendor-models`, `POST /providers/{provider}/models` e `DELETE /providers/{provider}/models` | A |
| `apps/api` | Ferramentas: `GET /http-tools/` e `GET /http-tools/{id}` | A O L |
| `apps/api` | Ferramentas: `PUT /http-tools/{id}`, `POST /http-tools/{id}/activate`, `POST /http-tools/{id}/deactivate` e `POST /http-tools/{id}/token-test` | A O |
| `apps/api` | Ferramentas: `POST /http-tools/` e `POST /http-tools/token-test` (configuração não salva) | A |
| `apps/api` | operações das Ferramentas: `GET /http-tools/{id}/operations`, `GET /http-tools/{id}/operations/{operationId}` e `GET /http-tools/{id}/operations/{operationId}/preview` | A O L |
| `apps/api` | operações das Ferramentas: `POST /http-tools/{id}/operations`, `PUT /http-tools/{id}/operations/{operationId}`, `DELETE /http-tools/{id}/operations/{operationId}`, `POST /http-tools/{id}/operations/preview` (prévia do rascunho), `POST /http-tools/{id}/operations/test` e `POST /http-tools/{id}/operations/{operationId}/test` (o "Testar" da operação) | A O |
| `apps/inbox` | `GET /channels/`, `GET /channels/{id}`, `GET /sessions/summary`, `GET /messages/summary` | A O L |
| `apps/inbox` | escritas de `/channels/*`, `GET /channels/{channelId}/sessions`, `GET /sessions/{sessionId}/messages`, `/contacts/*` | A O |
| `apps/connectors` | `GET /connectors/providers`, `GET /connectors/providers/{providerKey}/folders`, `POST /connectors/knowledge-bases/{knowledgeBaseId}/sync` | A O |

Com token do painel válido e papel válido, a requisição a uma rota inexistente SHALL continuar respondendo `404`.

#### Scenario: Leitor lê e não escreve agentes
- **WHEN** um token do painel com `role` `reader` chama `GET /agents/` e `POST /agents/` com corpo válido
- **THEN** a primeira responde `200`, a segunda `403`, e nenhum agente é criado

#### Scenario: Operador fora de Usuários e Identidade
- **WHEN** um token do painel com `role` `operator`, de um usuário ativo, chama `GET /users` e `GET /identity`
- **THEN** as duas respostas são `403`

#### Scenario: Leitor fora do histórico de conversas
- **WHEN** um token do painel com `role` `reader` chama `GET /sessions/{sessionId}/messages` e `GET /channels/{channelId}/sessions` no `apps/inbox`
- **THEN** as duas respostas são `403`

#### Scenario: Leitor vê os resumos do Insights
- **WHEN** um token do painel com `role` `reader` chama `GET /sessions/summary` e `GET /messages/summary` no `apps/inbox`, e `GET /insights/system` no `apps/api`
- **THEN** nenhuma das respostas é `401` nem `403`

#### Scenario: Todo papel em Minha conta
- **WHEN** um usuário ativo de cada papel chama `GET /account` com o próprio token
- **THEN** as três respostas são `200`

#### Scenario: Rota inexistente com papel válido
- **WHEN** um token do painel com `role` `reader` chama `GET /rota-que-nao-existe` no `apps/api`
- **THEN** a resposta é `404`

#### Scenario: Só o Admin em Aplicações externas
- **WHEN** um token do painel de cada papel chama `GET /applications/`
- **THEN** o `admin` não recebe `401` nem `403`, e o `operator` e o `reader` recebem `403`

#### Scenario: Aplicações com acesso a um agente, por papel
- **WHEN** um token do painel de cada papel chama `GET /agents/{id}/applications/count` e `GET /agents/{id}/applications` de um agente existente
- **THEN** os três papéis não recebem `401` nem `403` na contagem; na lista, o `admin` não recebe `401` nem `403`, e o `operator` e o `reader` recebem `403`

#### Scenario: Só o Admin libera agentes para uma aplicação
- **WHEN** um token do painel com `role` `operator` chama `POST /applications/{id}/agents` com corpo válido
- **THEN** a resposta é `403`, e nenhum vínculo é gravado

#### Scenario: Só o Admin lê os provedores e desconecta outro usuário
- **WHEN** um token do painel de cada papel chama `GET /identity/federated-providers` e `DELETE /users/{id}/federated/{chave}` de outro usuário vinculado
- **THEN** o `admin` não recebe `401` nem `403`, e o `operator` e o `reader` recebem `403`, sem o vínculo mudar

#### Scenario: Todo papel desconecta a própria conta
- **WHEN** um usuário ativo de cada papel, com senha e vínculo, chama `DELETE /account/federated/{chave}` com o próprio token
- **THEN** nenhuma das respostas é `401` nem `403`

#### Scenario: Só o Admin cura os modelos por provedor
- **WHEN** um token do painel de cada papel chama `GET /providers/models` e
  `DELETE /providers/{provider}/models?model=<id>` de um modelo habilitado
- **THEN** o `admin` não recebe `401` nem `403`, e o `operator` e o `reader`
  recebem `403`, sem o modelo sair da lista

#### Scenario: Todo papel lê os provedores para o formulário de agente
- **WHEN** um token do painel de cada papel chama `GET /providers`
- **THEN** nenhuma das respostas é `401` nem `403`

#### Scenario: Ferramentas por papel
- **WHEN** um token do painel de cada papel chama `GET /http-tools/` e `POST /http-tools/` com corpo
  válido
- **THEN** os três papéis não recebem `401` nem `403` na lista; na criação, o `admin` não recebe
  `401` nem `403`, e o `operator` e o `reader` recebem `403`, sem nenhuma Ferramenta gravada

#### Scenario: Operador testa o token da Ferramenta salva, e não o da configuração não salva
- **WHEN** um token do painel com `role` `operator` chama `POST /http-tools/{id}/token-test` de uma
  Ferramenta existente e `POST /http-tools/token-test` com uma configuração OAuth válida
- **THEN** a primeira não responde `401` nem `403`, e a segunda responde `403`

#### Scenario: Operações da Ferramenta por papel
- **WHEN** um token do painel de cada papel chama `GET /http-tools/{id}/operations` e
  `POST /http-tools/{id}/operations` com corpo válido, numa Ferramenta existente
- **THEN** os três papéis não recebem `401` nem `403` na lista; na criação, o `admin` e o
  `operator` não recebem `401` nem `403`, e o `reader` recebe `403`, sem nenhuma operação gravada

#### Scenario: Vínculo de operações de Ferramenta por papel
- **WHEN** um token do painel de cada papel chama `PUT /agents/{id}/http-tools` com corpo válido,
  para um agente existente
- **THEN** o `admin` e o `operator` não recebem `401` nem `403`, e o `reader` recebe `403`, sem
  nenhum vínculo gravado

#### Scenario: Testar operação por papel
- **WHEN** um token do painel de cada papel chama `POST /http-tools/{id}/operations/test` e
  `POST /http-tools/{id}/operations/{operationId}/test` com um pedido válido, numa Ferramenta e numa operação
  existentes
- **THEN** o Admin e o Operador recebem `200`, e o Leitor recebe `403` sem nenhuma requisição à API da Ferramenta

### Requirement: Guarda da matriz por app, sobre a tabela real
Cada app SHALL ter um teste com a matriz desta spec escrita à parte da `RoleRoutes` de produção, que afirma que a tabela de produção tem exatamente as entradas e os papéis dela e, para cada entrada e cada um dos três papéis, chama a rota no host construído com um token do painel daquele papel e afirma o `403` vazio da autorização quando o papel não está na entrada da matriz, e uma resposta que não é o `401` nem o `403` vazios quando está. A expectativa SHALL NOT ser lida da própria `RoleRoutes`, o que faria o guarda circular. O teste SHALL afirmar que a matriz percorrida não é vazia.

#### Scenario: Papel trocado numa linha da tabela
- **WHEN** uma entrada da `RoleRoutes` tem um papel a mais ou a menos que a matriz desta spec
- **THEN** o guarda da matriz daquele app reprova nomeando o método, o padrão e o papel

### Requirement: Toda rota autenticada declara papel ou subject de serviço, conferido no boot
No boot, depois de todos os `Map*`, cada app SHALL conferir, sobre os endpoints do host construído:

- que todo `RouteEndpoint` que exige autenticação está na `RoleRoutes` ou na lista de rotas de algum subject de serviço;
- que toda entrada da `RoleRoutes` e das listas de subjects de serviço corresponde a um endpoint mapeado, com o método aceito;
- que nenhuma entrada da `RoleRoutes` tem lista de papéis vazia;
- que nenhum subject sem papel (`ServiceRoutes`) tem lista de rotas vazia, sem exceção, inclusive `application`;
- que o subject `application` existe na `ServiceRoutes`.

Qualquer divergência SHALL derrubar o boot com uma mensagem que nomeia o método e o padrão. Rota anônima classificada SHALL ficar fora dos dois sentidos.

#### Scenario: Rota autenticada sem declaração
- **WHEN** um endpoint autenticado é mapeado sem constar na `RoleRoutes` nem em nenhuma lista de subject de serviço
- **THEN** a inicialização falha nomeando o método e o padrão do endpoint

#### Scenario: Entrada sem rota
- **WHEN** a `RoleRoutes` lista um padrão que não é mapeado
- **THEN** a inicialização falha nomeando o método e o padrão da entrada

#### Scenario: Lista de papéis vazia
- **WHEN** uma entrada da `RoleRoutes` não tem nenhum papel
- **THEN** a inicialização falha nomeando a entrada

#### Scenario: Composição real dos três apps
- **WHEN** o host de produção de cada app é construído
- **THEN** a checagem passa, e a `RoleRoutes` conferida não é vazia

#### Scenario: Lista vazia de subject de serviço
- **WHEN** a checagem roda com uma `ServiceRoutes` em que `service:connectors` tem lista vazia
- **THEN** a inicialização falha nomeando `service:connectors`

#### Scenario: A lista vazia de application derruba o boot
- **WHEN** a checagem roda com uma `ServiceRoutes` em que `application` tem lista vazia
- **THEN** a inicialização falha nomeando `application`

#### Scenario: Sem a entrada application
- **WHEN** a checagem roda com uma `ServiceRoutes` sem a chave `application`
- **THEN** a inicialização falha nomeando `application`

### Requirement: Tokens de serviço seguem as tabelas de subjects, sem papel
O token de um cliente de serviço (`service:inbox`, `service:connectors`, `service:api`) SHALL ser autorizado só pela lista de rotas do subject dele, e o `role` SHALL NOT ser lido para ele. Uma rota pode estar nas duas tabelas.

#### Scenario: GET /agents/{id} nas duas tabelas
- **WHEN** um token do `buteco-servico-inbox` e um token do painel com `role` `reader` chamam `GET /agents/{id}` de um agente existente
- **THEN** as duas respostas são `200`

#### Scenario: Token de serviço com claim role não ganha rota
- **WHEN** um token do `buteco-servico-connectors` que traz `role` `admin` chama `GET /agents/`
- **THEN** a resposta é `403`

### Requirement: Rotas só de serviço recusam o token do painel
`POST /agents/{id}/a2a` e as cinco rotas de `/sync/knowledge-bases/*` do `apps/api`, e `GET /connectors/providers/{providerKey}/folder` do `apps/connectors`, SHALL NOT estar na `RoleRoutes`: o token do painel SHALL receber `403` nelas, com qualquer papel, e os subjects de serviço delas continuam passando.

#### Scenario: Admin nas rotas de serviço
- **WHEN** um token do painel com `role` `admin` chama `GET /sync/knowledge-bases/`, `PUT /sync/knowledge-bases/{id}/documents` e `POST /agents/{id}/a2a`
- **THEN** as três respostas são `403`, e nada é gravado

#### Scenario: Os serviços continuam nas suas rotas
- **WHEN** o token do `buteco-servico-connectors` chama `GET /sync/knowledge-bases/` e o do `buteco-servico-inbox` chama `POST /agents/{id}/a2a`
- **THEN** nenhuma das respostas é `401` nem `403`

### Requirement: Token do painel sem papel recebe 401 sem corpo
Nos três apps, um token do painel válido em tudo o mais, mas sem o claim `role` ou com um valor fora de `admin`, `operator` e `reader`, SHALL falhar a autenticação: `401` com `WWW-Authenticate: Bearer`, sem `Content-Type: application/problem+json` e com o corpo vazio, como o `401` de token recusado (`issuer-token-validation`). É o que faz o painel renovar e repetir, em vez de encerrar a sessão.

#### Scenario: Sem role, em cada app
- **WHEN** um token do `buteco-painel` sem o claim `role` chama `GET /agents/` no `apps/api`, `GET /channels/` no `apps/inbox` e `GET /connectors/providers` no `apps/connectors`
- **THEN** as três respostas são `401` com `WWW-Authenticate: Bearer`, sem `Content-Type: application/problem+json` e com o corpo vazio

#### Scenario: Valor desconhecido
- **WHEN** um token do `buteco-painel` com `role` `superuser` chama `GET /agents/`
- **THEN** a resposta é `401`

#### Scenario: O token de antes do deploy renova e passa
- **WHEN** no acordo com o emissor real, uma sessão cujo access token não tem `role` chama uma rota do `apps/api`, recebe `401`, renova e repete
- **THEN** o access token da renovação traz o `role` gravado do usuário, e a repetição é aceita

### Requirement: Prazos da mudança de papel
O rebaixamento SHALL valer:

- **na requisição seguinte** nas rotas do `apps/api` que identificam a pessoa pela `CurrentUser` (`/users/*`, convite, novo link, cancelamento, redefinição de senha e de 2 etapas, `PUT /users/{id}/role`, `GET /identity`, `/applications/*` e `GET /agents/{id}/applications`), que exigem o papel `admin` **gravado**, além do papel do token;
- **em até 15 min 30 s** (vida do access token mais a tolerância de 30 s) nas outras rotas do `apps/api` e no `apps/inbox` e no `apps/connectors`, que leem só o papel do token.

A promoção SHALL chegar na renovação seguinte, quando o token novo traz o papel gravado. Mudar o papel SHALL NOT trocar o carimbo de segurança nem revogar sessões.

#### Scenario: Admin rebaixado perde Usuários na requisição seguinte
- **WHEN** um Admin é rebaixado a Operador e, com o access token emitido antes, ainda no prazo, chama `GET /users`
- **THEN** a resposta é `403`

#### Scenario: Até a renovação, o resto segue o token
- **WHEN** um Operador é rebaixado a Leitor e, com o access token emitido antes, ainda no prazo, chama `POST /agents/` com corpo válido
- **THEN** a resposta não é `401` nem `403`; e, depois de renovar, a mesma chamada responde `403`

#### Scenario: A promoção chega na renovação
- **WHEN** um Leitor é promovido a Operador e, sem renovar, chama `POST /agents/`, e depois renova e chama de novo
- **THEN** a primeira resposta é `403`, e a segunda não é `401` nem `403`

### Requirement: Critério de aceite da #184 no acordo com o emissor real
O acordo entre o `apps/api` e o `apps/connectors` (`tests/ApiConnectorsRoundTrip.Tests`) SHALL provar, com um usuário Leitor que entra pelo emissor real, que o token dele recebe `403` em `GET /connectors/providers/{providerKey}/folders`, e que o token do Admin do bootstrap não recebe `401` nem `403` na mesma rota.

#### Scenario: Leitor recebe 403 nas pastas
- **WHEN** um Leitor entra pelo fluxo do emissor real e chama `GET /connectors/providers/{providerKey}/folders` no `apps/connectors`
- **THEN** a resposta é `403`

#### Scenario: Admin passa nas pastas
- **WHEN** o Admin do bootstrap entra pelo fluxo do emissor real e chama a mesma rota
- **THEN** a resposta não é `401` nem `403`

### Requirement: O token de aplicação externa é o subject application, sem papel, só na rota A2A
No `apps/api`, o token de uma aplicação externa SHALL ter o subject `application` quando o `client_id` dele está fora da tabela fechada de clientes, não começa com `buteco-`, e o token traz o claim `buteco_app`. Um `client_id` da tabela fechada SHALL continuar com o subject da tabela, mesmo que o token traga `buteco_app`. O `role` SHALL NOT ser lido para `application`. O subject `application` SHALL ser autorizado só pela lista dele na `ServiceRoutes`, que SHALL ser exatamente `POST /agents/{id}/a2a`: o token de aplicação SHALL receber `403` em toda outra rota autenticada do `apps/api`, sem executar nenhuma lógica de negócio, e, na rota A2A, SHALL passar pela checagem do vínculo e das operações (`a2a-task-lifecycle`).

#### Scenario: 403 em toda rota autenticada, exceto a A2A
- **WHEN** um token de aplicação válido chama cada rota autenticada mapeada no host do `apps/api`
- **THEN** todas respondem `403`, exceto `POST /agents/{id}/a2a`, e nenhuma responde `401`

#### Scenario: A2A sem vínculo recusada sem publicar job
- **WHEN** um token de aplicação válido, de uma aplicação sem nenhum agente liberado, chama `POST /agents/{id}/a2a` com um `SendMessage` válido para um agente ativo
- **THEN** a resposta é `404`, e nenhum job é publicado

#### Scenario: buteco_app forjado num cliente da tabela fechada
- **WHEN** um token do `buteco-servico-inbox` traz o claim `buteco_app` e chama `GET /agents/{id}` de um agente existente
- **THEN** o subject é `service:inbox` e a resposta é `200`

#### Scenario: Cliente fora do prefixo sem buteco_app
- **WHEN** um token do emissor com `aud` `buteco-api` e `client_id` `teste-sem-cadastro`, sem `buteco_app`, chama `GET /agents/`
- **THEN** a resposta é `403`


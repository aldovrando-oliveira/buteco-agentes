## ADDED Requirements

### Requirement: Conjunto de operações de Ferramenta em todas as respostas de agente
O sistema SHALL incluir `httpTools` (`agent-http-tool-binding`) em **todas** as
respostas que representam um agente — criação, atualização, ativação,
desativação, a substituição das operações de Ferramenta e as substituições de
servidores MCP, de delegações e de bases de conhecimento —, com o conjunto
vinculado no momento da resposta. Substituir os outros vínculos SHALL NOT
alterar `httpTools`, e substituir `httpTools` SHALL NOT alterar os outros.

Os campos de cada item são só os que as telas previstas consomem: `id` (a
coluna "Agentes" do catálogo de Ferramentas, #347; o "Não vinculado" e o
contador da aba Ferramentas do agente, #349) e `operationIds` (as caixas por
função e o "N de M selecionadas" da #349). Nome, URL base e estado da
Ferramenta, e o total de operações dela, SHALL vir do catálogo
(`GET /http-tools` e `GET /http-tools/{id}/operations`), e não da resposta de
agente.

#### Scenario: Agente recém-criado tem o conjunto vazio
- **WHEN** um cliente envia `POST /agents` e o agente é criado
- **THEN** a resposta traz `httpTools` como uma lista vazia, não nula

#### Scenario: Atualizar, ativar e desativar preservam o conjunto
- **WHEN** um cliente atualiza, desativa e reativa um agente com operações de
  Ferramenta vinculadas
- **THEN** as três respostas trazem `httpTools` igual ao de antes

#### Scenario: Substituir os outros vínculos não mexe nas Ferramentas
- **WHEN** um cliente envia `PUT /agents/{id}/mcp-servers`,
  `PUT /agents/{id}/delegations` e `PUT /agents/{id}/knowledge-bases` para um
  agente com operações de Ferramenta vinculadas
- **THEN** as três respostas trazem `httpTools` com as mesmas operações

#### Scenario: Substituir as Ferramentas não mexe nos outros vínculos
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` para um agente com
  servidores MCP, delegações e bases vinculados
- **THEN** a resposta traz `mcpServers`, `delegatesTo` e `knowledgeBases`
  inalterados e `httpTools` atualizado

## MODIFIED Requirements

### Requirement: Listagem de agentes
O sistema SHALL permitir, via `apps/api`, listar todos os agentes
cadastrados, incluindo agentes inativos e agentes sem `provider`/`model`
configurados. Cada agente na lista SHALL incluir o conjunto de servidores
MCP atualmente vinculados a ele, o conjunto de agentes para os quais ele
delega (`delegatesTo`), o conjunto de bases de conhecimento vinculadas a ele
(`knowledgeBases`), o conjunto de operações de Ferramenta vinculadas a ele,
agrupadas por Ferramenta (`httpTools`), além de `description` e `skills`.

#### Scenario: Lista retorna todos os agentes cadastrados
- **WHEN** um cliente envia `GET /agents` e existem agentes cadastrados
- **THEN** a API responde com a lista de todos os agentes, incluindo id,
  nome, instruções, `provider`, `model`, `description`, `skills`, o campo
  `isActive`, o conjunto de servidores MCP vinculados (`mcpServers`, cada
  item com id e nome), o conjunto de agentes para os quais delega
  (`delegatesTo`, cada item com id e nome) e o conjunto de bases de
  conhecimento vinculadas (`knowledgeBases`, cada item com id e nome) e o
  conjunto de operações de Ferramenta vinculadas (`httpTools`, cada item com
  o id da Ferramenta e os `operationIds` dela) de cada um

#### Scenario: Lista inclui agentes inativos
- **WHEN** um cliente envia `GET /agents` e existe pelo menos um agente
  desativado (`isActive = false`)
- **THEN** a API inclui esse agente na resposta normalmente, com
  `isActive` refletindo `false` — sem filtro escondendo agentes inativos

#### Scenario: Lista inclui agentes sem provider/model configurados
- **WHEN** um cliente envia `GET /agents` e existe pelo menos um agente
  cadastrado antes desta capacidade existir, sem `provider`/`model`
  definidos
- **THEN** a API inclui esse agente na resposta normalmente, com
  `provider` e `model` retornados como nulos, sem filtro escondendo esse
  agente

#### Scenario: Lista inclui agente sem nenhum servidor MCP vinculado
- **WHEN** um cliente envia `GET /agents` e existe pelo menos um agente sem
  nenhum servidor MCP vinculado
- **THEN** a API inclui esse agente na resposta com `mcpServers` como uma
  lista vazia, não nula

#### Scenario: Lista inclui agente legado sem description e sem skills
- **WHEN** um cliente envia `GET /agents` e existe pelo menos um agente
  cadastrado antes desta capacidade existir, sem `description`/`skills`
  definidos
- **THEN** a API inclui esse agente na resposta normalmente, com
  `description` nulo e `skills` como uma lista vazia, sem filtro
  escondendo esse agente

#### Scenario: Lista inclui agente sem nenhuma delegação de saída
- **WHEN** um cliente envia `GET /agents` e existe pelo menos um agente
  que não delega para nenhum outro agente
- **THEN** a API inclui esse agente na resposta com `delegatesTo` como uma
  lista vazia, não nula

#### Scenario: Lista inclui agente sem nenhuma base de conhecimento vinculada
- **WHEN** um cliente envia `GET /agents` e existe pelo menos um agente sem
  nenhuma base de conhecimento vinculada
- **THEN** a API inclui esse agente na resposta com `knowledgeBases` como uma
  lista vazia, não nula

#### Scenario: Lista reflete os vínculos corretos com vários agentes vinculados
- **WHEN** um cliente envia `GET /agents` e existem vários agentes, cada um
  com um conjunto diferente de bases de conhecimento vinculadas
- **THEN** cada agente da resposta traz em `knowledgeBases` exatamente as suas
  próprias bases, sem mistura entre agentes e sem omissão

#### Scenario: Lista inclui agente sem nenhuma operação de Ferramenta vinculada
- **WHEN** um cliente envia `GET /agents` e existe pelo menos um agente sem
  nenhuma operação de Ferramenta vinculada
- **THEN** a API inclui esse agente na resposta com `httpTools` como uma lista
  vazia, não nula

#### Scenario: Lista reflete as operações de Ferramenta de cada agente
- **WHEN** um cliente envia `GET /agents` e existem vários agentes, cada um com
  um conjunto diferente de operações de Ferramenta vinculadas
- **THEN** cada agente da resposta traz em `httpTools` exatamente as suas
  próprias operações, agrupadas pela Ferramenta de cada uma, sem mistura entre
  agentes e sem omissão

### Requirement: Consulta de agente por id
O sistema SHALL permitir, via `apps/api`, consultar um agente específico
pelo seu identificador, incluindo agentes inativos e agentes sem
`provider`/`model` configurados. A resposta SHALL incluir o conjunto de
servidores MCP atualmente vinculados a esse agente, o conjunto de agentes
para os quais ele delega (`delegatesTo`), o conjunto de bases de conhecimento
vinculadas a ele (`knowledgeBases`), o conjunto de operações de Ferramenta
vinculadas a ele (`httpTools`), além de `description` e `skills`.

#### Scenario: Consulta de agente existente retorna dados completos
- **WHEN** um cliente envia `GET /agents/{id}` para um id existente
- **THEN** a API responde com HTTP 200 e os dados completos do agente,
  incluindo os campos `isActive`, `provider`, `model`, `description`,
  `skills`, `mcpServers` (cada item com id e nome dos servidores MCP
  vinculados), `delegatesTo` (cada item com id e nome dos agentes para os
  quais delega) e `knowledgeBases` (cada item com id e nome das bases de
  conhecimento vinculadas) e `httpTools` (cada item com o id da Ferramenta e
  os `operationIds` vinculados dela)

#### Scenario: Consulta de agente inexistente retorna 404
- **WHEN** um cliente envia `GET /agents/{id}` para um id que não existe
- **THEN** a API responde com HTTP 404

#### Scenario: Consulta de agente inativo retorna normalmente
- **WHEN** um cliente envia `GET /agents/{id}` para um id de agente
  desativado
- **THEN** a API responde com HTTP 200 e `isActive: false`, sem tratar
  isso como não encontrado

#### Scenario: Consulta de agente sem provider/model retorna esses campos como nulos
- **WHEN** um cliente envia `GET /agents/{id}` para um agente cadastrado
  antes desta capacidade existir, sem `provider`/`model` definidos
- **THEN** a API responde com HTTP 200 e `provider`/`model` como nulos, sem
  tratar isso como não encontrado ou como erro

#### Scenario: Consulta de agente sem nenhum servidor MCP vinculado
- **WHEN** um cliente envia `GET /agents/{id}` para um agente sem nenhum
  servidor MCP vinculado
- **THEN** a API responde com HTTP 200 e `mcpServers` como uma lista vazia,
  não nula

#### Scenario: Consulta de agente legado sem description e sem skills
- **WHEN** um cliente envia `GET /agents/{id}` para um agente cadastrado
  antes desta capacidade existir, sem `description`/`skills` definidos
- **THEN** a API responde com HTTP 200, `description` nulo e `skills`
  como uma lista vazia, sem tratar isso como não encontrado ou como erro

#### Scenario: Consulta de agente sem nenhuma delegação de saída
- **WHEN** um cliente envia `GET /agents/{id}` para um agente que não
  delega para nenhum outro agente
- **THEN** a API responde com HTTP 200 e `delegatesTo` como uma lista
  vazia, não nula

#### Scenario: Consulta de agente sem nenhuma base de conhecimento vinculada
- **WHEN** um cliente envia `GET /agents/{id}` para um agente sem nenhuma
  base de conhecimento vinculada
- **THEN** a API responde com HTTP 200 e `knowledgeBases` como uma lista
  vazia, não nula

#### Scenario: Consulta de agente sem nenhuma operação de Ferramenta vinculada
- **WHEN** um cliente envia `GET /agents/{id}` para um agente sem nenhuma
  operação de Ferramenta vinculada
- **THEN** a API responde com HTTP 200 e `httpTools` como uma lista vazia, não
  nula

# agent-http-tool-binding Specification

## Purpose
O vínculo N:N entre agente e operação de Ferramenta no `apps/api` (#344, fatia 3 da #340): a
substituição integral do conjunto por `PUT /agents/{id}/http-tools`, as recusas, a Ferramenta inativa,
o vínculo explícito por operação ("Ferramenta vinculada" derivada), a recusa da colisão de nome de
função entre Ferramentas do mesmo agente, garantida por índice único no banco, a cascata pelas duas
chaves estrangeiras e o formato e a ordem de `httpTools` na resposta de agente. A execução das
operações vinculadas (#345, `http-tool-execution`) e a tela (#349, `agent-http-tool-binding-ui`) não são desta
capability.
## Requirements
### Requirement: Substituição do conjunto de operações de Ferramenta de um agente
O sistema SHALL permitir, via `apps/api`, definir com `PUT /agents/{id}/http-tools` e o corpo
`{ "operationIds": [...] }` o conjunto completo de operações de Ferramenta vinculadas a um agente,
substituindo qualquer vínculo anterior pelo conjunto informado. A operação SHALL ser idempotente
quando o mesmo conjunto for enviado de novo, e SHALL responder `200` com a representação completa do
agente (`agent-catalog`).

O sistema SHALL recusar a operação por completo, sem gravar nenhum vínculo do payload nem remover
nenhum vínculo anterior, quando o agente não existir (`404`), quando `operationIds` estiver ausente
ou nulo (`400`), ou quando algum id não corresponder a nenhuma operação cadastrada (`400`, com os
ids inválidos na mensagem). Id repetido no payload SHALL valer uma vez só.

#### Scenario: Vincular operações de duas Ferramentas a um agente sem vínculo
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com duas operações da Ferramenta `A` e uma
  da Ferramenta `B`, para um agente sem vínculo de Ferramenta
- **THEN** a API responde `200`, e `httpTools` traz `A` com as duas operações e `B` com a uma

#### Scenario: Substituir o conjunto por outro
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com um conjunto diferente do vinculado
- **THEN** a API remove os vínculos fora da lista nova, cria os que faltam, e responde `200` com o
  conjunto novo exatamente

#### Scenario: Lista vazia remove todos os vínculos
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com `operationIds: []` para um agente com
  operações vinculadas
- **THEN** a API responde `200` e o agente fica com `httpTools` vazio

#### Scenario: Reenviar o mesmo conjunto é idempotente
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` duas vezes seguidas com o mesmo conjunto
- **THEN** as duas respostas são `200` com o mesmo `httpTools`

#### Scenario: Operação inexistente é recusada sem tocar no vínculo anterior
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com um id que não é de nenhuma operação,
  junto de ids válidos, para um agente que já tem operações vinculadas
- **THEN** a API responde `400` em `operationIds` nomeando o id inválido, e o agente continua com
  exatamente os vínculos de antes

#### Scenario: Agente inexistente
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` para um id de agente que não existe
- **THEN** a API responde `404`

#### Scenario: Conjunto ausente é recusado
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` sem `operationIds`, ou com ele nulo
- **THEN** a API responde `400` em `operationIds`, dizendo que o conjunto é obrigatório e que a lista
  vazia remove todos os vínculos, e nenhum vínculo muda

#### Scenario: Id repetido vale uma vez
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com o mesmo id de operação duas vezes
- **THEN** a API responde `200` e o agente fica com um vínculo para essa operação

#### Scenario: Agente inativo aceita o vínculo
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` para um agente com `isActive: false`
- **THEN** a API grava o conjunto e responde `200`

### Requirement: Ferramenta inativa continua vinculável e vinculada
O sistema SHALL aceitar no vínculo operações de uma Ferramenta com `isActive: false`, e SHALL
preservar os vínculos existentes quando a Ferramenta é desativada e reativada, sem nenhuma chamada
ao `PUT` entre as duas. O estado da Ferramenta afeta só a execução (#345), que é quem a ignora; a
tela (#349) é quem avisa o operador. A operação não tem estado inativo: sai do vínculo só pela
exclusão.

#### Scenario: Vincular operação de Ferramenta inativa
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com uma operação de uma Ferramenta inativa
- **THEN** a API responde `200` e o vínculo existe

#### Scenario: Desativar e reativar a Ferramenta não mexe no vínculo
- **WHEN** uma Ferramenta com operações vinculadas a um agente é desativada e depois reativada
- **THEN** depois de cada passo, `GET /agents/{id}` traz em `httpTools` a mesma Ferramenta com as
  mesmas operações

### Requirement: O vínculo é por operação, explícito
O vínculo SHALL existir só entre um agente e uma operação. O sistema SHALL NOT gravar vínculo entre
agente e Ferramenta: uma Ferramenta está vinculada a um agente quando, e só quando, pelo menos uma
operação dela está vinculada. Uma operação criada numa Ferramenta que já tem operações vinculadas a
um agente SHALL NOT entrar no conjunto desse agente sem um `PUT` que a inclua. Não existe Ferramenta
vinculada sem nenhuma operação.

#### Scenario: Operação nova não entra sozinha
- **WHEN** um agente tem vinculadas as duas operações da Ferramenta `A`, e alguém cria uma terceira
  operação em `A`
- **THEN** `GET /agents/{id}` continua trazendo `A` com as mesmas duas operações

#### Scenario: Sem operação vinculada, a Ferramenta não aparece
- **WHEN** um cliente substitui o conjunto de um agente por uma lista sem nenhuma operação da
  Ferramenta `A`, que antes estava vinculada
- **THEN** `httpTools` do agente não tem nenhum item com o id de `A`

### Requirement: Nome de função repetido entre Ferramentas do mesmo agente é recusado no vínculo
O sistema SHALL recusar `PUT /agents/{id}/http-tools` com `400` quando o conjunto pedido tiver duas
operações de Ferramentas diferentes com o mesmo `functionName`, comparado com sensibilidade a caixa
(a comparação do `ToolNameDeduplicator` e do índice único da #343). A resposta SHALL trazer em
`operationIds` uma mensagem por nome repetido, com o nome e as Ferramentas (nome e id) que o têm, e
SHALL NOT gravar nada. Ferramentas inativas SHALL contar na conferência, porque voltam a valer quando
reativadas.

A conferência SHALL NOT considerar tools de servidor MCP, de conhecimento ou de delegação: `__` é
proibido no nome da função, e o resto da colisão é do `ToolNameDeduplicator` da execução, que
renomeia a função da Ferramenta.

#### Scenario: Duas Ferramentas com a mesma função no mesmo PUT
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com a operação `criar_pedido` da
  Ferramenta `A` e a operação `criar_pedido` da Ferramenta `B`
- **THEN** a API responde `400` em `operationIds` com uma mensagem que nomeia `criar_pedido`, `A` e
  `B`, e o agente continua com os vínculos de antes

#### Scenario: O par sem colisão passa
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com `criar_pedido` de `A` e
  `cancelar_pedido` de `B`
- **THEN** a API responde `200` com as duas

#### Scenario: Nomes que diferem só na caixa não colidem
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com `criar_pedido` de `A` e `Criar_pedido`
  de `B`
- **THEN** a API responde `200` com as duas

#### Scenario: Ferramenta inativa conta na colisão
- **WHEN** um cliente envia `PUT /agents/{id}/http-tools` com `criar_pedido` de `A`, ativa, e
  `criar_pedido` de `B`, inativa
- **THEN** a API responde `400` em `operationIds`, e nada é gravado

#### Scenario: Função com o nome de uma tool MCP do agente não é conferida aqui
- **WHEN** um agente tem vinculado um servidor MCP com a tool `consultar_estoque`, e um cliente
  vincula a ele uma operação com a função `consultar_estoque`
- **THEN** a API responde `200`

### Requirement: Renomear função vinculada que passaria a colidir é recusado
`PUT /http-tools/{id}/operations/{operationId}` SHALL responder `400` em `functionName`, sem gravar
nada, quando o `functionName` novo for diferente do gravado e, em algum agente que tem a operação
vinculada, igual (sensível a caixa) ao de uma operação de outra Ferramenta também vinculada a ele,
ativa ou inativa. A mensagem SHALL listar os agentes afetados, cada um com a Ferramenta com que
colide. Esta recusa vem depois das recusas que a rota já tem (Ferramenta, forma, operação, valor
secreto) e antes da gravação, então um pedido que também violaria o índice único da Ferramenta
responde `400`, e não `409`.

#### Scenario: Renomear para o nome de função de outra Ferramenta do agente
- **WHEN** um agente tem vinculadas `buscar_cliente` de `A` e `criar_pedido` de `B`, e alguém
  renomeia `buscar_cliente` para `criar_pedido`
- **THEN** a resposta é `400` em `functionName`, com o agente e `B` na mensagem, e a operação
  continua com o nome `buscar_cliente`

#### Scenario: Renomear sem agente afetado passa
- **WHEN** a operação `buscar_cliente` de `A` é renomeada para `criar_pedido`, e nenhum agente que a
  tem vinculada tem `criar_pedido` de outra Ferramenta
- **THEN** a resposta é `200` com o nome novo, mesmo que outro agente, sem `buscar_cliente`, tenha
  `criar_pedido` de `B`

#### Scenario: Editar sem mudar o nome não confere colisão
- **WHEN** alguém edita a descrição de uma operação vinculada sem mudar o `functionName`
- **THEN** a resposta é `200`

#### Scenario: Vários agentes afetados
- **WHEN** dois agentes têm vinculadas `buscar_cliente` de `A` e `criar_pedido` de `B`, e alguém
  renomeia `buscar_cliente` para `criar_pedido`
- **THEN** a resposta é `400` com os dois agentes na mensagem

### Requirement: A colisão é garantida pelo banco, sem bloqueio global
Cada vínculo SHALL guardar uma cópia do `functionName` da operação, e a tabela SHALL ter índice único
em `(AgentId, FunctionName)`. A recusa de colisão das duas rotas SHALL ser a violação desse índice,
traduzida no `400` dos requisitos acima, de modo que dois pedidos simultâneos, cada um válido contra o
estado que leu, nunca gravem juntos uma colisão. A cópia SHALL ser sempre igual ao `functionName` da
operação: o `PUT` a grava a partir da operação lida com bloqueio de linha, e o renomear a atualiza na
mesma transação em que renomeia. O `PUT` SHALL travar só a linha do próprio agente, e o renomear só a
da própria operação: pedidos de agentes diferentes não se esperam.

Uma operação excluída enquanto um `PUT` que a inclui está em andamento SHALL resultar no `400` de
operação inexistente, com o id dela, ou no vínculo gravado antes da exclusão (que então o apaga pela
cascata), nunca em `500`.

#### Scenario: Dois renomeios simultâneos para o mesmo nome
- **WHEN** um agente tem vinculadas `x` de `A` e `y` de `B`, e dois pedidos simultâneos renomeiam
  `x` e `y` para `z`
- **THEN** um responde `200` e o outro `400` em `functionName`, e o agente não fica com duas funções
  `z`

#### Scenario: Vínculo gravado com o nome da operação durante um renomeio
- **WHEN** um `PUT` vincula a operação `x` a um agente enquanto `x` está sendo renomeada para `w`
  numa transação ainda aberta, que depois faz commit
- **THEN** o `PUT` termina depois do commit, e o vínculo gravado tem o nome `w`

#### Scenario: Dois PUTs no mesmo agente
- **WHEN** um `PUT` grava para um agente um conjunto com a função `z` de `A`, e outro `PUT`, ao mesmo
  tempo, grava para o mesmo agente um conjunto só com a função `z` de `B`
- **THEN** os dois respondem `200`, e o agente fica com o conjunto do último, sem colisão

#### Scenario: Operação excluída no meio do PUT
- **WHEN** a operação `x` está sendo excluída numa transação ainda aberta, um `PUT` a inclui, e a
  exclusão faz commit
- **THEN** o `PUT` responde `400` em `operationIds` com o id de `x`, e nenhum vínculo do payload é
  gravado

#### Scenario: Cópia do nome igual à da operação
- **WHEN** uma operação vinculada a dois agentes é renomeada sem colisão
- **THEN** os dois vínculos dela passam a ter o nome novo, e nenhuma linha do vínculo tem nome
  diferente do da sua operação

#### Scenario: O índice recusa a colisão gravada direto no banco
- **WHEN** duas linhas do mesmo agente com o mesmo `FunctionName` são inseridas por SQL
- **THEN** a segunda é recusada pelo índice único

### Requirement: Cascata pelas duas chaves estrangeiras
Os vínculos SHALL ficar na tabela `agent_http_tool_operations` (`AgentId`, `OperationId`,
`FunctionName`), chave primária `(AgentId, OperationId)`, índice único `(AgentId, FunctionName)`, com FK para `agents` e para `http_tool_operations`, as duas em `Cascade`. A exclusão
da operação (`DELETE /http-tools/{id}/operations/{operationId}`) SHALL apagar os vínculos dela com
todos os agentes, sem mexer nos outros vínculos desses agentes. A exclusão do agente, que não tem
rota hoje, SHALL apagar os vínculos dele pela mesma cascata.

#### Scenario: Excluir a operação tira só ela dos agentes
- **WHEN** dois agentes têm vinculadas as operações `x` e `y` de `A`, e `x` é excluída
- **THEN** a exclusão responde `204`, e `GET /agents/{id}` dos dois traz `A` só com `y`

#### Scenario: Excluir a última operação vinculada de uma Ferramenta
- **WHEN** um agente tem vinculada só a operação `x` de `A`, e `x` é excluída
- **THEN** `httpTools` do agente não tem mais `A`

#### Scenario: Apagar o agente apaga os vínculos dele
- **WHEN** a linha de um agente com operações vinculadas é apagada do banco
- **THEN** nenhuma linha de `agent_http_tool_operations` com o id dele continua existindo, e os
  vínculos de outro agente com as mesmas operações continuam

#### Scenario: Modelo com as duas cascatas
- **WHEN** o modelo do `AppDbContext` é inspecionado
- **THEN** as duas FKs de `AgentHttpToolOperation` são `Cascade`

### Requirement: Formato e ordem de `httpTools`
O sistema SHALL expor o vínculo na resposta de agente sob a chave `httpTools`, uma lista de
`{ "id", "operationIds" }`: `id` é a Ferramenta e `operationIds` as operações dela vinculadas ao
agente, nunca vazia. A lista SHALL vir na ordem do catálogo de Ferramentas (`CreatedAt`, desempate por
`id`), e `operationIds` na ordem da lista de operações da Ferramenta (`CreatedAt`, desempate por
`id`), as duas produzidas pela consulta ao banco, iguais na consulta por id e na listagem
(`api-response-ordering`). Chave e campos SHALL ser conferidos sobre o texto do JSON.

#### Scenario: Chave e campos no JSON
- **WHEN** a resposta de um agente com operações vinculadas é lida como texto
- **THEN** o JSON tem `httpTools`, e cada item tem só as chaves `id` e `operationIds`

#### Scenario: Ordem do catálogo nas duas rotas
- **WHEN** um agente tem operações de três Ferramentas criadas em ordem diferente da ordem dos ids e
  da ordem em que foram vinculadas
- **THEN** `GET /agents/{id}` e `GET /agents` trazem `httpTools` na ordem de criação das Ferramentas,
  e cada `operationIds` na ordem de criação das operações

#### Scenario: Empate de instante vai por id
- **WHEN** duas Ferramentas vinculadas têm o mesmo `CreatedAt`, gravadas em ordem oposta à dos ids,
  e duas operações da mesma Ferramenta também
- **THEN** as duas rotas as trazem em ordem crescente de `id`

### Requirement: Autorização da rota do vínculo
`PUT /agents/{id}/http-tools` SHALL exigir token do painel com papel Admin ou Operador, os mesmos do
`PUT /agents/{id}/mcp-servers` (`route-roles`), sem entrada nova na lista de rotas anônimas.

#### Scenario: Sem token
- **WHEN** um cliente chama `PUT /agents/{id}/http-tools` sem token
- **THEN** a resposta é `401` e nenhum vínculo muda

### Requirement: Persistência durável do vínculo
O vínculo SHALL ficar em PostgreSQL, em tabela relacional própria, criada por uma migração do
`apps/api` que não toca outra tabela.

#### Scenario: Vínculo sobrevive a restart
- **WHEN** um agente recebe operações vinculadas e o processo do `apps/api` reinicia
- **THEN** `GET /agents/{id}` traz o mesmo `httpTools`


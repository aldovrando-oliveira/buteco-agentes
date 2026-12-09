## MODIFIED Requirements

### Requirement: Nomes únicos no conjunto final de tools do agente

`apps/workers` SHALL garantir que o conjunto de tools entregue ao LLM de uma
execução — a união das tools MCP resolvidas, das tools de delegação resolvidas,
das tools de conhecimento resolvidas e das funções de Ferramenta resolvidas —
não contém dois nomes iguais, independentemente de as duas tools colidentes
virem do mesmo conjunto de origem ou de conjuntos diferentes.

Uma colisão SHALL ser resolvida **renomeando** a tool que perde, nunca
descartando-a: as tools permanecem no conjunto e permanecem chamáveis de forma
independente.

#### Scenario: Colisão entre uma tool MCP e uma tool de delegação
- **WHEN** um agente tem um `McpServer` vinculado cuja tool resolve para um
  nome idêntico ao de uma tool de delegação resolvida para o mesmo agente
- **THEN** o conjunto entregue ao LLM contém as duas tools, com nomes
  distintos, e cada uma roteia para o seu destino real (servidor MCP e agente
  Target, respectivamente)

#### Scenario: Colisão entre duas tools MCP de servidores diferentes
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos cujos nomes
  sanitizados coincidem, cada um oferecendo (e permitindo via `AllowedTools`)
  uma tool de mesmo nome
- **THEN** o conjunto entregue ao LLM contém as duas tools, com nomes
  distintos, e cada uma roteia para o servidor MCP correto

#### Scenario: Colisão entre duas tools de conhecimento de bases diferentes
- **WHEN** um agente tem duas `KnowledgeBase` vinculadas e ativas cujos nomes
  produzem o mesmo nome de tool
- **THEN** o conjunto entregue ao LLM contém as duas tools, com nomes distintos,
  e cada uma busca na sua própria base

#### Scenario: Colisão entre uma tool MCP e uma tool de conhecimento
- **WHEN** a tool de uma `KnowledgeBase` vinculada resolve para um nome idêntico
  ao de uma tool MCP resolvida para o mesmo agente
- **THEN** o conjunto entregue ao LLM contém as duas tools, com nomes distintos,
  e cada uma roteia para o seu destino real (servidor MCP e base de
  conhecimento, respectivamente)

#### Scenario: Colisão entre uma função de Ferramenta e uma tool de conhecimento
- **WHEN** uma operação vinculada tem a função `search_pedidos`, e uma
  `KnowledgeBase` vinculada ao mesmo agente resolve para a tool `search_pedidos`
- **THEN** o conjunto entregue ao LLM contém as duas, com nomes distintos, e cada
  uma roteia para o seu destino real (a API da Ferramenta e a base de
  conhecimento, respectivamente)

#### Scenario: Conjunto sem nenhuma colisão preserva todos os nomes
- **WHEN** as tools MCP, de delegação, de conhecimento e as funções de Ferramenta
  de um agente resolvem para nomes todos distintos entre si
- **THEN** nenhum nome é alterado — cada tool mantém exatamente o nome que o
  seu resolvedor produziu

### Requirement: Precedência declarada entre os conjuntos de origem

Na resolução de uma colisão, a precedência entre os conjuntos de origem SHALL
ser, da mais forte para a mais fraca: **tools MCP**, depois **tools de
delegação**, depois **tools de conhecimento**, depois **funções de Ferramenta**.
A tool do conjunto mais forte mantém o nome pretendido e a do conjunto mais fraco
é a renomeada. Dentro de um mesmo conjunto de origem, a primeira tool na ordem de
resolução SHALL manter o nome pretendido.

Esta precedência SHALL ser propriedade declarada do ponto que une os conjuntos,
não consequência da ordem em que os conjuntos são concatenados.

Como as funções de Ferramenta são as últimas, vincular a um agente uma operação
cuja função colide com uma tool já entregue a ele SHALL NOT mudar o nome de
nenhuma tool MCP, de delegação ou de conhecimento: a renomeada é a função nova.

#### Scenario: MCP mantém o nome, delegação é renomeada
- **WHEN** uma tool MCP e uma tool de delegação do mesmo agente resolvem para
  o mesmo nome
- **THEN** a tool MCP é exposta com o nome pretendido e a tool de delegação é
  exposta com um nome derivado do seu por sufixo de dedupe

#### Scenario: Conhecimento é o renomeado contra qualquer um dos outros dois
- **WHEN** uma tool de conhecimento resolve para o mesmo nome de uma tool MCP ou
  de uma tool de delegação do mesmo agente
- **THEN** a tool MCP ou de delegação é exposta com o nome pretendido e a tool
  de conhecimento é exposta com um nome derivado do seu por sufixo de dedupe

#### Scenario: Função de Ferramenta é a renomeada contra qualquer um dos outros três
- **WHEN** uma função de Ferramenta resolve para o mesmo nome de uma tool de
  delegação, de uma tool de conhecimento, ou do nome que uma tool MCP recebeu
  depois da sanitização
- **THEN** a outra tool é exposta com o nome pretendido, e a função de Ferramenta
  é exposta com um nome derivado do seu por sufixo de dedupe

#### Scenario: Vincular uma função que colide não renomeia nenhuma tool existente (R10)
- **WHEN** um agente tem tools MCP, de delegação e de conhecimento, inclusive com
  uma colisão já resolvida entre elas, e passa a ter vinculada uma operação cuja
  função colide com uma dessas tools
- **THEN** os nomes de todas as tools MCP, de delegação e de conhecimento são
  iguais aos de antes do vínculo, inclusive os já renomeados, e só a função nova
  recebe sufixo de dedupe

### Requirement: Renomeação por colisão é observável no log

`apps/workers` SHALL registrar um aviso a cada renomeação por colisão,
identificando o agente, o nome pretendido, o nome final atribuído e o conjunto
de origem de cada uma das duas tools envolvidas — o operador precisa conseguir
entender por que a tool que cadastrou não é a que o agente chamou.

O conjunto de origem registrado SHALL distinguir os **quatro** conjuntos: MCP,
delegação, conhecimento e Ferramenta.

O aviso SHALL NOT derrubar a execução: a task segue normalmente com o conjunto
renomeado (convenção 4).

#### Scenario: Colisão renomeada aparece no log com as duas origens
- **WHEN** uma tool de delegação é renomeada por colidir com uma tool MCP
- **THEN** um aviso é registrado contendo o `AgentId`, o nome pretendido, o
  nome final e a indicação de que a origem que manteve o nome foi MCP e a
  renomeada foi delegação

#### Scenario: Colisão envolvendo conhecimento nomeia esse conjunto no aviso
- **WHEN** uma tool de conhecimento é renomeada por colidir com uma tool de
  outro conjunto
- **THEN** o aviso registrado identifica a origem renomeada como conhecimento

#### Scenario: Colisão envolvendo Ferramenta nomeia esse conjunto no aviso
- **WHEN** uma função de Ferramenta é renomeada por colidir com uma tool de
  outro conjunto
- **THEN** o aviso registrado identifica a origem renomeada como Ferramenta

#### Scenario: Conjunto sem colisão não registra aviso
- **WHEN** o conjunto final de tools de um agente não tem nenhuma colisão
- **THEN** nenhum aviso de renomeação é registrado

### Requirement: Conjunto de nomes estável entre execuções

`apps/workers` SHALL produzir exatamente o mesmo conjunto de nomes de tool
para o mesmo agente e o mesmo cadastro — mesmos vínculos `AgentMcpServer` com
as mesmas `AllowedTools`, os mesmos `AgentDelegation`, os mesmos
`AgentKnowledgeBase` com as mesmas bases ativas, e os mesmos vínculos de
operação de Ferramenta com as mesmas Ferramentas ativas —, incluindo quais tools
foram renomeadas e para quais nomes.

#### Scenario: Duas execuções do mesmo cadastro com colisão produzem os mesmos nomes
- **WHEN** um agente cujo cadastro contém uma colisão de nome é resolvido em
  duas execuções diferentes, sem nenhuma mudança no cadastro
- **THEN** os nomes das tools resolvidas são idênticos nas duas execuções, e a
  mesma tool é a renomeada nas duas

#### Scenario: Ordem de resolução das tools de conhecimento é estável
- **WHEN** um agente com duas ou mais bases de conhecimento vinculadas e ativas
  é resolvido em duas execuções diferentes, sem mudança no cadastro
- **THEN** as tools de conhecimento aparecem na mesma ordem nas duas execuções,
  independentemente da ordem em que o banco devolveria as linhas

#### Scenario: Ordem de resolução das funções de Ferramenta é estável
- **WHEN** um agente com operações vinculadas de duas Ferramentas ativas é
  resolvido em duas execuções diferentes, sem mudança no cadastro
- **THEN** as funções aparecem na mesma ordem nas duas execuções,
  independentemente da ordem em que o banco devolveria as linhas

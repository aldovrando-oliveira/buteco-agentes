## Context

Fatia 3 da #340. A #343 (`bbd40f4`, PR #362) deixou a operação (`HttpToolOperation`, tabela
`http_tool_operations`) com exclusão real e, como herança para esta issue (comentário na #344): a FK
do vínculo para a operação em `Cascade`, como a dos vínculos de base, e o V3 do vínculo, porque o
nome da função é único só dentro da Ferramenta.

O que foi conferido na árvore `bbd40f4`, antes de decidir:

| fonte | o que diz |
|---|---|
| `AgentMcpBindings/Entities/AgentMcpServer.cs` | `AllowedTools` em `jsonb` porque as tools MCP "não são catálogo persistido em lugar nenhum" (descobertas por `tools/list`) |
| `AgentKnowledgeBindings/Entities/AgentKnowledgeBase.cs` e o D2 dela | catálogo persistido com id: "a seleção é o próprio conjunto de ids, e não sobra nada para uma coluna guardar" |
| `ReplaceAgentKnowledgeBasesCommandHandler` | sem filtro de `IsActive` no agente nem na base; dedupe silenciosa; recusa atômica antes de remover; resposta montada pelos três *lookups* |
| `AgentMcpBindingEndpoints` | conjunto nulo → `400` com a frase "envie uma lista vazia para remover todos os vínculos"; ids inexistentes → `400` com os ids |
| `AppDbContext` | vínculos com PK composta e as duas FKs em `Cascade` (`agent_mcp_servers`, `agent_delegations`, `agent_knowledge_bases`); a operação com FK `Restrict` para a Ferramenta e índice único `(HttpToolId, FunctionName)` |
| `ListAgentsQueryHandler` | uma consulta em lote por tipo de vínculo, ordenada no SQL; o `GroupBy` em memória preserva a ordem (D3 da `api-response-ordering`) |
| `AgentResponse.FromEntity` | chamado por dez arquivos: os seis de `Agents/` e os três `Replace*` de vínculo, mais o próprio record |
| `UpdateHttpToolOperationCommandHandler` | ordem Ferramenta 404 → forma 400 → operação 404 → secreto 400 → índices 409; uma `SaveChangesAsync` sem transação explícita |
| `ToolNameDeduplicator` (`apps/workers`) | `StringComparer.Ordinal`: sensível a caixa |
| `ListHttpToolsQuery`, `ListHttpToolOperationsQuery` | as duas ordenam por `CreatedAt` e `Id` |
| `RoleRoutes` | `PUT /agents/{id:guid}/mcp-servers` e `/knowledge-bases` = `Operate` (A O) |
| `DeleteKnowledgeBaseCommandHandler` | precedente de leitura com bloqueio de linha por `FromSql` (`FOR UPDATE`) numa transação explícita; não há `EnableRetryOnFailure` no `apps/api`, então a transação não precisa de estratégia de execução |
| protótipo aprovado, Artifact "Buteco — Ferramentas de API (protótipo)", versão `1796577099-cdf4`, board 5 "Agente › Ferramentas" (`AgenteFerramentas.dc.html`, sha256 `a72e1aac…e1e2c6`) | por Ferramenta: caixa da Ferramenta, resumo "N de M selecionadas" ou "Não vinculado", "Ver funções" com caixa por função (verbo, nome, descrição); as caixas de função ficam desabilitadas com a Ferramenta desmarcada; o contador da aba soma servidores MCP e Ferramentas (V4) |
| protótipo, board 1 "Catálogo de ferramentas" (`Main.dc.html`) | colunas "Endpoints" e "Agentes" por Ferramenta |
| `apps/workers` | não tem `HttpTool` nem `HttpToolOperation`: o espelho é da #345 (decisão da #343) |

## Goals / Non-Goals

**Goals:**

- tabela N:N, rota de substituição e campo na resposta de agente, no idioma dos três vínculos que já
  existem;
- recusa da colisão de nome entre Ferramentas no vínculo e no renomear, garantida pelo banco, sem
  janela de concorrência e sem bloqueio global;
- dizer exatamente o que a #349 e a #347 recebem, sem campo sem consumidor (convenção 25).

**Non-Goals:**

- execução, filtragem da Ferramenta inativa e dedupe contra MCP, conhecimento e delegação (#345);
- espelho da tabela no `apps/workers` (#345, junto do espelho de `http_tool_operations`);
- telas (#347, #349) e a delta de `panel-roles`;
- rota inversa "agentes que usam esta Ferramenta": a #347 deriva de `GET /agents`, como o
  `McpServerAgentsCard` faz para MCP;
- contagem de operações no catálogo `GET /http-tools` (a coluna "Endpoints" do board 1 é da #347;
  ver D7).

## Decisions

### D1. Tabela `agent_http_tool_operations`, com o nome da função copiado e índice único

`AgentHttpToolOperation(AgentId, OperationId, FunctionName)`, PK composta `(AgentId, OperationId)`,
índice único `IX_agent_http_tool_operations_agent_function_name` em `(AgentId, FunctionName)`, índice
em `OperationId` (a cascata da exclusão e o renomear partem dele), FK para `agents` e para
`http_tool_operations`, as duas `Cascade`.

- **Sem lista em `jsonb`.** É o D2 da #340 e o argumento do comentário de `AgentMcpServer` lido ao
  contrário: as operações ficam salvas, têm id, e a seleção é o conjunto de ids. Uma lista de nomes de
  função em `jsonb` no estilo `AllowedTools` quebraria no primeiro renomeio.
- **`FunctionName` copiado da operação** existe só para o índice único, que é a garantia do banco
  contra a colisão (D5, D8). Não é lido pela resposta de agente nem pela execução: quem quer o nome lê
  a operação. A cópia é mantida em dois lugares só, o `PUT` (que a grava lida sob bloqueio da linha da
  operação) e o renomear (que a atualiza na mesma transação); a criação não tem vínculo e a exclusão
  leva o vínculo junto. O teste de acordo do D8 e o G39 provam que ela não descola.
- **`Cascade` na operação**, herança da #343: a operação tem exclusão real porque retém recurso
  exclusivo, e o vínculo não tem valor sem ela. **`Cascade` no agente**, como os outros três vínculos;
  hoje inerte (o agente não tem `DELETE`), conferido por teste de banco.
- **Sem coluna `HttpToolId`.** A Ferramenta do vínculo é a da operação. A colisão dentro da mesma
  Ferramenta já é impossível pelo índice `(HttpToolId, FunctionName)` da #343, então o índice do
  vínculo não precisa saber a Ferramenta para recusar só a colisão entre Ferramentas diferentes.

Alternativas recusadas:

- guardar o vínculo por Ferramenta, com a lista de operações dentro (o espelho literal do MCP): faz da
  "Ferramenta vinculada sem função" um estado gravado (D4) e põe de volta a lista que o D2 da #340
  tirou;
- FK composta `(OperationId, FunctionName)` para `http_tool_operations` com `ON UPDATE CASCADE`, que
  manteria a cópia pelo próprio banco: exige chave alternativa `(Id, FunctionName)` na operação, e o EF
  Core trata propriedade de chave como imutável, o que obrigaria o handler da #343 a renomear por fora
  do rastreamento. Custa mais que as duas escritas explícitas, que têm guarda.
### D2. `PUT /agents/{id}/http-tools` com `{ "operationIds": [...] }`

O idioma do `PUT` de MCP e de bases, item por item: substituição integral; conjunto nulo ou ausente
→ `400` com a frase da lista vazia; agente inexistente → `404`; dedupe silenciosa; ids inexistentes →
`400` em `operationIds` com os ids; recusa antes de qualquer remoção; resposta `200` com o agente
inteiro. Sem filtro de `IsActive` no agente nem na Ferramenta (D3).

O corpo é **plano**, uma lista de ids de operação, e não agrupado por Ferramenta como o do MCP
(`[{ mcpServerId, allowedTools }]`). No MCP o agrupamento é necessário porque a tool não tem id fora do
servidor; aqui a operação tem id e pertence a uma Ferramenta só, então o agrupamento repetiria um dado
que o banco já tem, e criaria um caso de erro (operação declarada sob a Ferramenta errada) que não
precisa existir. A resposta é agrupada (D6), porque é o formato que as telas consomem.

### D3. Ferramenta inativa: aceitar, preservar, filtrar na execução

Segue `agent-knowledge-binding` (base inativa) e `agent-mcp-binding` (servidor inativo): o vínculo
é aceito e sobrevive à desativação e à reativação; quem ignora a Ferramenta inativa é a execução
(#345), e quem avisa o operador é a #349, com o `isActive` que já vem de `GET /http-tools`. A
#342 já fixou que a Ferramenta inativa continua editável e com as operações gravadas: recusar o
vínculo seria o único ponto da linha em que o estado inativo bloqueia configuração.

"Operação inativa" não existe: a operação tem exclusão real e nenhum `IsActive` (#343). Sai do vínculo
pela cascata.

### D4. "Ferramenta vinculada" é derivada; operação nova não entra sozinha

Uma Ferramenta está vinculada a um agente se, e só se, pelo menos uma operação dela está. Não há
linha que diga "Ferramenta vinculada".

- O estado "Ferramenta marcada com nenhuma função" do protótipo **não é representável**. No MCP ele
  existe (`allowedTools: []` é vínculo válido) porque a linha do vínculo existe por servidor. Aqui
  gravá-lo pediria uma segunda tabela, ou uma coluna, só para guardar uma caixa marcada que não muda o
  que o agente recebe. **Divergência do protótipo (convenção 17)**: na #349, salvar uma Ferramenta
  marcada sem nenhuma função resulta em "Não vinculado"; a tela decide se a caixa da Ferramenta marca
  todas as funções, ou se fica só como filtro de exibição, e se desmarcar a Ferramenta descarta a
  seleção das funções (o protótipo a guarda em memória, desabilitada; depois de salvar, ela não volta).
- **Vínculo explícito por operação** é o que impede a operação nova de entrar sozinha: não há nada
  para ela herdar. Uma linha "Ferramenta vinculada" convidaria a regra oposta ("o agente recebe todas
  as operações da Ferramenta"), e o operador perderia o controle de quais funções o modelo vê, que é a
  razão da caixa por função. A #349 precisa mostrar a operação nova como desmarcada.

### D5. Colisão de nome entre Ferramentas: regra, comparação e lugar

**Regra.** No conjunto vinculado a um agente, duas operações de Ferramentas diferentes não podem ter o
mesmo `FunctionName`. Mesmo nome na mesma Ferramenta já é impossível pelo índice único da #343.

**Comparação ordinal, sensível a caixa**, a do índice da #343 e a do `ToolNameDeduplicator`. Uma
comparação sem caixa recusaria pares que o modelo recebe como nomes distintos. O índice único compara
`text` pela collation do banco; sob collation determinística a igualdade é por bytes, que é a
comparação ordinal (conferida na tarefa 1.1, e presa pelo cenário "diferem só na caixa" e pelo G41).

**Inativas contam**, sem regra a mais: o vínculo com operação de Ferramenta inativa é uma linha como
qualquer outra, e o índice a enxerga. Se só as ativas contassem, reativar uma Ferramenta criaria a
colisão sem passar por nenhuma das duas rotas que a recusam, e o dedupe da #345 renomearia uma das
funções em silêncio.

**Quem recusa é o índice, e só ele.** Não há conferência prévia em memória nem em consulta: as duas
rotas gravam e traduzem a violação do índice `IX_agent_http_tool_operations_agent_function_name`
(`23505`, pelo nome da constraint, no molde de `HttpToolOperationWrites.ConflictTitle`) no `400`. Uma
conferência prévia não acrescentaria garantia, e mascararia o índice: com ela no lugar, o G38 (o
índice removido) continuaria verde nos testes sequenciais.

- **No `PUT`**: a violação desfaz a transação inteira (nada gravado, vínculo anterior intacto), e a
  mensagem é montada depois, pela função pura `HttpToolFunctionNameCollisions.Find` sobre o conjunto
  pedido, com os nomes lidos sob bloqueio (D8) e os nomes das Ferramentas lidos depois. Com o agente
  travado (D8), todas as linhas do agente na transação vêm do próprio payload, então a função sempre
  encontra a colisão que o índice acusou.
- **No renomear**: dentro do `UpdateHttpToolOperationCommandHandler`, só quando o `FunctionName` novo
  difere do gravado (ordinal), a transação atualiza `FunctionName` nos vínculos da operação antes de
  gravar a operação. A violação desfaz tudo, e a mensagem vem de uma consulta feita depois: os agentes
  que têm a operação vinculada e, em cada um, a operação de outra Ferramenta com o nome novo, que a esta
  altura está gravada (é por isso que o índice acusou). O `400` vir antes do `409` do índice da #343 é
  consequência da ordem: os vínculos são atualizados antes da operação.
- **Não na criação da operação**: operação nova não tem vínculo (D4).
- **Não contra MCP, conhecimento e delegação**: `__` é proibido (#343) e o resto é do dedupe da #345,
  com as Ferramentas por último (D2 da #340). Os nomes de conhecimento e delegação são derivados no
  `apps/workers` (slugify e sanitize), e copiá-los para o `apps/api` foi recusado na #343.

**Mensagens.** As duas usam o `ValidationProblem` da casa, sem forma nova de erro:

- `PUT`: `errors.operationIds`, uma mensagem por nome repetido, com as Ferramentas em ordem de nome e
  id: "A função `criar_pedido` aparece em mais de uma Ferramenta deste conjunto: API de Pedidos
  (`<id>`), API Legado (`<id>`). Um agente não pode receber duas funções com o mesmo nome."
- renomear: `errors.functionName`, uma mensagem com os agentes em ordem de nome e id, cada um com a
  Ferramenta com que colide: "O nome `criar_pedido` já é de uma função de outra Ferramenta em agentes
  que usam esta operação: Atendente Delivery (API Legado), Reservas (API Legado)."

Não há lista estruturada além do texto: a #349 tem, na própria tela, os nomes de todas as funções
marcadas e pode apontar a colisão antes de salvar; o `400` é a rede. Uma extensão no `problem+json`
nasceria sem consumidor confirmado (convenção 25).

### D6. `httpTools` na resposta de agente: `[{ id, operationIds }]`

| campo | quem consome |
|---|---|
| `httpTools[].id` | #347: coluna "Agentes" do catálogo e a lista de agentes que usam a Ferramenta (derivadas de `GET /agents`, como o `McpServerAgentsCard`); #349: "Não vinculado" (id ausente) e o contador da aba (V4: `mcpServers.length + httpTools.length`) |
| `httpTools[].operationIds` | #349: as caixas marcadas por função e o `N` de "N de M selecionadas" |

**Fora da resposta de agente, de propósito:** nome, URL base e `isActive` da Ferramenta (a #349 já
carrega `GET /http-tools` para desenhar as Ferramentas não vinculadas, e a #347 está no próprio
catálogo), e o `M` de "N de M" (o tamanho de `GET /http-tools/{id}/operations`, que a #349 precisa de
qualquer jeito para listar verbo, nome e descrição de cada função). Pôr o nome da Ferramenta aqui, só
porque `mcpServers` o tem, seria a declaração sem consumidor da convenção 25.

**Ordem**: Ferramentas pela ordem do catálogo (`CreatedAt`, `Id`), para a aba listar na mesma ordem de
`GET /http-tools`; `operationIds` pela ordem da lista de operações (`CreatedAt`, `Id`). As duas no
SQL. Na listagem, uma quarta consulta em lote, no molde das outras três do
`ListAgentsQueryHandler`; na consulta por id e nas demais respostas, um *lookup* compartilhado
(`AgentHttpToolLookup`), no molde de `AgentKnowledgeBaseLookup`. O `GroupBy` em memória que agrupa as
operações por Ferramenta preserva a ordem de origem (o mesmo argumento, documentado e medido, do D3
de `api-response-ordering`).

`operationIds` nunca é vazio: uma Ferramenta só aparece por ter operação vinculada (D4).

### D7. O que a #349 e a #347 recebem, e o que falta a elas

| tela | desenha | de onde |
|---|---|---|
| #349 | linhas das Ferramentas, nome, URL, estado | `GET /http-tools` |
| #349 | funções de cada Ferramenta e `M` | `GET /http-tools/{id}/operations` (uma por Ferramenta) |
| #349 | `N` e caixas marcadas | `GET /agents/{id}` → `httpTools[].operationIds` |
| #349 | "Não vinculado" | id da Ferramenta ausente de `httpTools` |
| #349 | contador da aba | `mcpServers.length + httpTools.length` |
| #349 | aviso de Ferramenta inativa | `isActive` de `GET /http-tools` cruzado com `httpTools[].id` |
| #349 | salvar | `PUT /agents/{id}/http-tools` com todas as operações marcadas |
| #347 | coluna "Agentes" | agentes de `GET /agents` com o id da Ferramenta em `httpTools` |

**Registro.** A lacuna da coluna "Endpoints" do board 1 (`HttpToolResponse` sem contagem; a #347
decide se deriva de `GET /http-tools/{id}/operations` ou se pede o campo no catálogo, como
consumidora) foi publicada na #347 durante a proposta, a pedido do dono (convenção 23):
https://github.com/aldovrando-oliveira/buteco-agentes/issues/347#issuecomment-7500604312. Para a #349
fica, no pós-merge, que ela faz uma chamada de operações por Ferramenta (N+1 pequeno: Ferramentas são
poucas).

### D8. Concorrência: índice único e bloqueios de linha, sem bloqueio global

**Revisto a pedido do dono (07/12/2026), antes do apply.** A primeira versão serializava as duas
conferências por um `pg_advisory_xact_lock` de chave fixa. Foi trocada por dois motivos: a chave fixa
serializava todo `PUT` de Ferramentas e todo renomeio do sistema, de qualquer agente; e o guarda dela
(sem o bloqueio, os dois pedidos leem o estado antigo) só reprovava com alta probabilidade, então uma
rodada verde não provava nada. A alternativa avaliada, manter o bloqueio com um ponto de espera no
teste, pediria um gancho de teste dentro do handler. **Custo da troca**: a coluna `FunctionName`
copiada (D1), mantida em duas escritas, cada uma com guarda determinístico. Custa menos que o bloqueio.

**O que garante cada corrida:**

1. **Dois renomeios simultâneos** de `x` (de `A`) e `y` (de `B`) para `z`, num agente que tem os dois:
   cada um atualiza os próprios vínculos para `z`; o segundo a gravar encontra a entrada do primeiro no
   índice único, espera o commit dele e falha com `23505`. Sempre, sem depender da intercalação.
2. **`PUT` e renomeio da mesma operação**: o `PUT` lê as operações pedidas com `FOR SHARE`, numa
   consulta só, que é a conferência de existência e a leitura do nome a copiar. O renomear trava a
   linha da operação com `FOR UPDATE` antes de atualizar os vínculos. Se o renomear chega antes, o
   `PUT` espera e lê o nome novo (em `READ COMMITTED`, a leitura com bloqueio devolve a versão
   gravada); se o `PUT` chega antes, o renomear espera, e a atualização dos vínculos, feita depois,
   alcança o vínculo que o `PUT` gravou. Nos dois casos a cópia sai igual ao nome da operação, e a
   colisão, se houver, cai no índice.
3. **Dois `PUT`s no mesmo agente**: o `PUT` trava a linha do agente com `FOR UPDATE` no começo. Sem
   isso, o segundo removeria só os vínculos que enxergava e esbarraria no índice com a linha recém
   gravada pelo primeiro, recusando um conjunto que sozinho é válido. O bloqueio é por agente: `PUT`s
   de agentes diferentes não se esperam.
4. **Operação excluída no meio do `PUT`**: a exclusão espera o `FOR SHARE` do `PUT`, ou o `PUT` espera
   a exclusão e a leitura não devolve a linha; no segundo caso o id entra nos inexistentes e a
   resposta é o `400` de operação inexistente, nunca `500` (pedido do dono, item 2 da revisão). A
   leitura com bloqueio fecha a janela entre conferir e gravar, então a violação da FK da operação no
   `INSERT` não é alcançável por esse caminho; **não há** `catch` de `23503`, porque seria código sem
   caminho que o exercite e sem guarda possível (convenção 15).

**Ordem dos bloqueios** (sem ciclo): o `PUT` trava o agente, depois as operações em `FOR SHARE`,
depois mexe só nas linhas do próprio agente; o renomear trava uma operação e mexe só nas linhas dela.
Dois `PUT`s de agentes diferentes dividem `FOR SHARE`, que é compatível. A exclusão da operação não
muda: ela só tira vínculo, e não cria colisão.

**Os testes são determinísticos**, com a intercalação forçada por um bloqueio que o próprio teste
segura numa conexão sua, sem gancho no código:

- corrida 1: os dois renomeios em paralelo; um `200` e um `400`, sempre (o índice decide);
- corrida 2: o teste trava a operação `x` com `FOR UPDATE`, dispara o `PUT` (que fica esperando), renomeia
  `x` e seus vínculos na própria transação e faz commit; o `PUT` termina com a cópia igual ao nome
  novo. Sem o `FOR SHARE` (G40), o `PUT` não espera e grava o nome antigo: a asserção da cópia reprova;
- corrida 3: o teste trava o agente e grava, na própria transação, um vínculo com o nome `z`; dispara o
  `PUT` com outra operação `z` e faz commit; o `PUT` responde `200` com só a operação dele. Sem o
  `FOR UPDATE` no agente (G45), o `PUT` não espera, não enxerga a linha e esbarra no índice: `400`;
- corrida 4: o teste exclui a operação sem fazer commit, dispara o `PUT` com ela, faz commit; o `PUT`
  responde `400` com o id. Sem o `FOR SHARE` (G40), o `INSERT` esbarra na FK: `500`.

### D9. Mudança no handler da #343

O `UpdateHttpToolOperationCommandHandler` ganha, só quando o nome muda: transação explícita, a
operação lida com `FOR UPDATE`, a atualização de `FunctionName` nos vínculos dela antes da gravação da
operação, e a tradução da violação do índice do vínculo no desfecho novo `FunctionNameCollision`, com
a mensagem do D5. O endpoint o mapeia para `ValidationProblem` em `functionName`. Sem o nome mudado,
o caminho é o de hoje. Nenhuma outra parte da rota muda: os testes existentes da operação passam sem
asserção alterada (regra de parada).

### D10. Papéis

`PUT /agents/{id:guid}/http-tools` = `Operate` (A O), a mesma linha do vínculo MCP. Na tabela de
`route-roles`, a linha "escritas de agentes" ganha "operações de Ferramenta" no parêntese, e um
cenário próprio. O `RoleMatrixTests` ganha a linha na matriz escrita à parte, e o
`FederatedClientWithoutProviderTests` a rota.

### D11. Árvore de pastas

```
apps/api/src/Buteco.Api/
├── AgentHttpToolBindings/                          (nova)
│   ├── AgentHttpToolLookup.cs                      httpTools de um agente e em lote (D6)
│   ├── HttpToolFunctionNameCollisions.cs           a colisão do conjunto, a tradução do 23505 e as mensagens (D5)
│   ├── Commands/ReplaceAgentHttpTools/
│   │   ├── ReplaceAgentHttpToolsCommand.cs
│   │   ├── ReplaceAgentHttpToolsCommandHandler.cs
│   │   └── ReplaceAgentHttpToolsResult.cs
│   ├── Endpoints/AgentHttpToolBindingEndpoints.cs
│   ├── Entities/AgentHttpToolOperation.cs
│   └── Requests/ReplaceAgentHttpToolsRequest.cs
├── Agents/
│   ├── Responses/AgentResponse.cs                  + HttpTools
│   ├── Responses/AgentHttpToolResponse.cs          (novo) { id, operationIds }
│   ├── Commands/{Create,Update,Activate,Deactivate}Agent/*Handler.cs
│   └── Queries/{GetAgentById,ListAgents}/*Handler.cs
├── AgentMcpBindings/Commands/ReplaceAgentMcpServers/ReplaceAgentMcpServersCommandHandler.cs
├── AgentDelegations/Commands/ReplaceAgentDelegations/ReplaceAgentDelegationsCommandHandler.cs
├── AgentKnowledgeBindings/Commands/ReplaceAgentKnowledgeBases/ReplaceAgentKnowledgeBasesCommandHandler.cs
├── HttpTools/
│   ├── Commands/HttpToolOperationWrites.cs         + desfecho FunctionNameCollision
│   ├── Commands/UpdateHttpToolOperation/UpdateHttpToolOperationCommand.cs   D9
│   └── Endpoints/HttpToolOperationEndpoints.cs     mapeia o desfecho novo
├── Auth/RoleRoutes.cs
├── Infrastructure/AppDbContext.cs                  DbSet + mapeamento
├── Infrastructure/Migrations/<ts>_AddAgentHttpToolOperations.cs (+ Designer, snapshot)
└── Program.cs                                      MapAgentHttpToolBindingEndpoints

apps/api/tests/Buteco.Api.Tests/
├── AgentHttpToolBindings/
│   ├── AgentHttpToolBindingTests.cs                (+ parciais por tema) integração, contêiner compartilhado
│   ├── AgentHttpToolBindingTests.Concurrency.cs    as quatro corridas do D8 (divergência registrada)
│   └── HttpToolFunctionNameCollisionsTests.cs      unidade
├── AgentResponseWireFormatTests.cs                 argumento novo no construtor, sem asserção mudada
├── RoleMatrixTests.cs
└── FederatedClientWithoutProviderTests.cs
```

Nada em `libs/`: a colisão e o vínculo só têm consumidor no `apps/api`. A #345 lê a tabela pelo
espelho próprio do `apps/workers`, sem lib.

**Testes de unidade**: backend sim (`HttpToolFunctionNameCollisionsTests`, e os casos de mensagem). O
`apps/workers` e o `apps/frontend` não mudam nesta change, então não há teste novo neles; as suítes
deles rodam inteiras na baseline e no fechamento.

## Risks / Trade-offs

Cada risco com a contraparte verificável (convenção 10) e o guarda que a prova (convenção 15). Todos
os guardas são determinísticos: nenhum depende da intercalação calhar.

- **[R1] Colisão gravada por dois pedidos simultâneos** → índice único `(AgentId, FunctionName)` (D1,
  D8). Contraparte: as corridas 1 e 3 do D8 em `AgentHttpToolBindingConcurrencyTests`, e um teste de
  banco que grava dois vínculos do mesmo agente com o mesmo nome por SQL e recebe `23505`. G38 (o
  índice fora do modelo e da migração): o `PUT` com colisão responde `200`.
- **[R2] A cópia do nome descola da operação** → duas escritas, cada uma sob bloqueio da linha da
  operação (D8). Contraparte: depois de todo renomeio nos testes, conferir por SQL que nenhum vínculo
  tem `FunctionName` diferente do da operação; e a corrida 2. G39 (o renomear não atualiza os
  vínculos): o renomeio que colide responde `200` e a conferência por SQL reprova. G40 (o `PUT` lê as
  operações sem `FOR SHARE`): a corrida 2 grava o nome antigo e a 4 responde `500`.
- **[R3] Dois `PUT`s no mesmo agente recusam um conjunto válido** → `FOR UPDATE` no agente. Corrida 3;
  G45.
- **[R4] Reativar a Ferramenta cria colisão sem passar pelas rotas** → o índice vê todas as linhas
  (D5). Cenário "Ferramenta inativa conta na colisão". Sem guarda próprio: não existe filtro de estado
  a remover no caminho da recusa; o defeito só existiria com a linha do vínculo apagada na
  desativação, e esse caso é o cenário "Desativar e reativar a Ferramenta não mexe no vínculo".
- **[R5] Comparação de caixa diferente da do dedupe** → igualdade por bytes no índice (D5). Cenário
  "Nomes que diferem só na caixa não colidem" e um caso de unidade da função pura; G41 (índice sobre
  `lower("FunctionName")`).
- **[R6] Recusa parcial grava metade** → uma transação por pedido. Os cenários de recusa conferem o
  vínculo anterior intacto; G42 (o `PUT` grava a remoção e a inserção em dois `SaveChanges` sem
  transação).
- **[R7] Operação excluída no meio do `PUT`** → leitura com `FOR SHARE` (D8): `400`, nunca `500`.
  Corrida 4; G40.
- **[R8] A resposta de agente perde `httpTools` numa das montagens (as nove de hoje e a do `PUT`
  novo)** → cenários de `agent-catalog` para criação, atualização, ativação, desativação e as três
  substituições; G43 (lista vazia fixa no `ActivateAgentCommandHandler`).
- **[R9] Ordem de `httpTools` diferente entre as duas rotas ou instável** → SQL com desempate por id.
  Cenário "Empate de instante vai por id", com o `CreatedAt` igualado por SQL e a inserção em ordem
  oposta à dos ids; G44.
- **[R10] Operação nova entra sozinha** → nada a herdar (D4). Cenário "Operação nova não entra
  sozinha"; G46 (a criação vincula a operação nova aos agentes que já usam a Ferramenta).
- **[R11] Cascata errada** → teste de modelo (as duas FKs `Cascade`) e os cenários de exclusão de
  operação e de agente; G37 (FK da operação em `Restrict`).
- **[R12] da #344: nome repetido entre Ferramentas, no vínculo e no renomear, com o par sem colisão
  passando** → os cenários das duas recusas, "O par sem colisão passa" e "Renomear sem agente afetado
  passa"; G38 e G39.
- **[R13] da #344: Ferramenta desativada continua vinculada e volta a valer na reativação** → cenário
  "Desativar e reativar a Ferramenta não mexe no vínculo". "Voltar a valer" na execução é da #345;
  aqui a contraparte é o vínculo intacto.
- **[R14] Id inexistente aceito em silêncio (filtrado em vez de recusado)** → cenário de operação
  inexistente; G47.
- **[R15] Papel errado na rota** → `RoleMatrixTests` com a matriz escrita à parte; G48 (a rota em
  `All`).
- **[R16] Os testes do vínculo MCP precisarem mudar** → regra de parada. A única classe existente que
  muda é a `AgentResponseWireFormatTests`, que constrói o record por posição: ganha o argumento, sem
  asserção nova nem alterada.

Os guardas G1–G34 (`guardas-343.py`, que já reúne os G1–G20 das fatias anteriores; os G35 e G36 da #343 rodaram fora do roteiro até esta change, que os acrescentou e demonstrou; ver o 02) continuam
reprovando contra o defeito reintroduzido, com build limpo depois de cada restauração: `os.utime` no
arquivo restaurado e os arquivos-alvo tocados antes de medir (correção registrada no 02 da #343).

## Migration Plan

Uma migração, `AddAgentHttpToolOperations`, que só cria `agent_http_tool_operations` (PK, índice
único `(AgentId, FunctionName)`, índice em `OperationId`, duas FKs `Cascade`). Aditiva, sem dado a
migrar e sem variável nova. Reverter é dropar a tabela; nenhum outro dado depende dela até a #345. O
`deploy/migrate` já aplica as migrações do `apps/api`.

## Divergências da implementação

- **O bloqueio da operação vale em toda edição, e não só no renomeio (D9).** O D9 dizia "sem o nome mudado,
  o caminho é o de hoje". Na implementação, a decisão "o nome mudou?" precisa ser tomada com a operação já
  travada: decidida numa leitura sem bloqueio, uma edição de descrição concorrente com um renomeio
  regravaria o nome antigo na operação sem tocar nos vínculos, e a cópia descolaria (R2). O
  `UpdateHttpToolOperationCommandHandler` abre a transação e lê a operação com `FOR UPDATE` sempre; a
  atualização dos vínculos continua só no renomeio. O custo é um bloqueio de linha por edição de
  operação, sem alcance sobre outras operações.
- **As corridas estão na mesma classe parcial, e não numa classe à parte (D11).** A árvore previa
  `AgentHttpToolBindingConcurrencyTests`; elas ficaram em `AgentHttpToolBindingTests.Concurrency.cs`, parte
  da `AgentHttpToolBindingTests`, para não subir um segundo contêiner.
- **Nenhum `HttpToolBindingLock`.** Saiu com a revisão do D8, antes do código.

## Open Questions

Nenhuma de produto. A divergência do protótipo (D4, Ferramenta marcada sem função) é decisão
registrada para a #349, não pergunta aberta.

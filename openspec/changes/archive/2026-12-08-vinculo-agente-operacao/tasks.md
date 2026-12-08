Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Não há tela: não há
portão de protótipo (o board 5 foi lido para o D4 e o D7, versão `1796577099-cdf4`).

**Toda rodada de teste passa por roteiro que toma o lock das suítes**
(`~/.cache/buteco-agents/suites.lock`, `zsystem flock` sem `-t`, espera a vez). **Nunca `dotnet test`
direto**, nem filtrado: foi assim que uma rodada da #343 correu em paralelo com a suíte de outra
sessão (incidente no 02 da #343). Os roteiros desta change são cópias dos da #343 com o caminho do
worktree e a pasta de saída trocados (`~/.cache/buteco-agents/vinculo-agente-operacao/`):
`suite-344.sh`, `baseline-344.sh`, `trabalho-344.sh`, `fechamento-344.sh` e `guardas-344.py`.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo;
- uma suíte de cada vez, nunca build junto; carga e relógio da VM conferidos antes; regra
  assimétrica de validade da rodada; reprovação por caso que a change mudou é "reprovada pelo X,
  corrigida".

Regras de parada desta change:
- um teste de `AgentMcpBindings` (`AgentMcpBindingEndpointsTests`, `AgentMcpBindingToolValidationTests`,
  `AgentMcpServerAllowedToolsMigrationTests`) ou de vínculo de bases e delegação precisar mudar
  asserção: **parar e avisar o dono**. Ganhar argumento no construtor do `AgentResponse` não é mudar
  asserção;
- um teste existente da operação (`HttpTools/`) precisar mudar asserção por causa do D9: parada;
- a migração tocar outra tabela que não `agent_http_tool_operations`: parada;
- precisar de campo em `httpTools` além de `id` e `operationIds`, ou de forma nova de erro além do
  `ValidationProblem`: parada (convenção 25, D5 e D6).

## 1. Antes de codificar

- [x] 1.1 [apps/api] Reconferir na árvore do início (`bbd40f4`) a tabela do Context do `design.md`:
  os nove sítios de `AgentResponse.FromEntity`, a ordem do `UpdateHttpToolOperationCommandHandler`, o
  `StringComparer.Ordinal` do `ToolNameDeduplicator`, a ordem de `ListHttpToolsQuery` e
  `ListHttpToolOperationsQuery`, as linhas da `RoleRoutes`, a ausência de `EnableRetryOnFailure`, o
  `FromSql` com `FOR UPDATE` do `DeleteKnowledgeBaseCommandHandler` e a collation do banco do
  `apps/api` (determinística, para a igualdade por bytes do índice, D5). Diferença corrige o design
  antes.
  **Feito em 07/12/2026**, na árvore `bbd40f4`: sem diferença contra o design. Nenhum `UseCollation` no
  `apps/api`; o banco é o padrão do `pgvector/pgvector:pg18` (collation libc determinística).
- [x] 1.2 [scripts] Criar os roteiros da change em `~/.cache/buteco-agents/bin/` a partir dos da
  #343, com o worktree `vinculo-agente-operacao` e a saída em
  `~/.cache/buteco-agents/vinculo-agente-operacao/`; conferir que todos tomam o lock antes de chamar o
  `dotnet test`.
- [x] 1.3 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Baseline
  (convenção 19) num worktree limpo `baseline-344` em `bbd40f4`, uma suíte de cada vez pelo lock, no
  formato do fechamento da #343: `apps/api`, `apps/workers`, `apps/inbox`, `apps/connectors`, os três
  `tests/`, as três libs (`OutboundDestinations`, `ProviderCatalog`, `HttpToolContract`),
  `apps/frontend` (testes, `tsc -b`, `lint`), `check-docs.py`, os testes de `scripts/` e
  `openspec validate --specs --strict`. Saídas e `.trx` em
  `~/.cache/buteco-agents/vinculo-agente-operacao/baseline/`.
  **Feito em 07/12/2026**, pelo lock, uma suíte de cada vez: `apps/workers` 493/493, `apps/inbox` 362/362,
  `apps/connectors` 339 e 1 ignorado, frontend 3125/3125 em 221 arquivos, `rt-crossapp` 10/10, `rt-inbox` 16/16,
  `rt-connectors` 12/12, `OutboundDestinations`, `ProviderCatalog` e `HttpToolContract` (10/10) exit 0, `tsc -b`,
  `lint`, `check-docs`, `scripts/tests` 12/12 e `openspec validate --specs --strict` (109) sem erro. O `apps/api`
  precisou de duas rodadas: a primeira deu 2527 e 1 ignorado de 2529, INCONCLUSIVA (1 reprovação,
  `FederatedDiscoveryCacheTests.TwoStartsInARow_FetchTheDiscoveryOnce`, o Podman recusando subir o contêiner,
  "proxy already running", com a CPU mínima em 62); a segunda, 2528 e 1 ignorado de 2529 (513 s, CPU mínima 62,
  mediana 67), APROVADA.
- [x] 1.4 [scripts] Copiar `guardas-343.py` para `guardas-344.py` (com `os.utime` depois de cada
  `copy2`, como corrigido na #343) e rodar os G1–G34 na árvore do início (os G35 e G36 da #343 não estão no roteiro: rodaram à parte, na rodada filtrada dela): todos reprovam por teste que
  falha (nenhum por erro de build) e voltam com o sha256 original. Antes de qualquer medição depois
  dos guardas, tocar os arquivos-alvo ou buildar sem incremental. Saída em
  `~/.cache/buteco-agents/vinculo-agente-operacao/guardas-inicio/`.
  **Feito em 07/12/2026** na `baseline-344` (`bbd40f4`), pelo lock: os 34 reprovaram por teste que falha (nenhum
  `error CS`) e voltaram com o sha256 original. Rodaram depois dos da árvore da change, por ordem da fila; os
  arquivos da árvore do início não têm nada desta change.

## 2. Entidade e migração (`apps/api`)

- [x] 2.1 [apps/api] `AgentHttpToolOperation(AgentId, OperationId, FunctionName)` com o comentário do
  D1 (sem `jsonb`, sem `HttpToolId`, a cópia do nome só para o índice e as duas escritas que a mantêm,
  as duas cascatas).
- [x] 2.2 [apps/api] Mapeamento no `AppDbContext` (`agent_http_tool_operations`, PK composta, índice
  único `IX_agent_http_tool_operations_agent_function_name` em `(AgentId, FunctionName)`, índice em
  `OperationId`, FKs `Cascade` para `Agent` e `HttpToolOperation`) e a migração
  `AddAgentHttpToolOperations`, conferindo que ela só cria a tabela e que o snapshot só ganha as linhas
  dela; `dotnet ef migrations has-pending-model-changes` limpo. Teste de modelo afirmando as duas
  `Cascade` e o índice único; teste de banco com duas linhas do mesmo agente e nome inseridas por SQL
  (a segunda recusada).
  **Feito**: a migração `20261208003249_AddAgentHttpToolOperations` só cria a tabela; o snapshot só ganha as
  linhas dela; `has-pending-model-changes` (pelo lock): "No changes have been made to the model since the last
  migration".

## 3. Colisão (`apps/api`)

- [x] 3.1 [apps/api] `HttpToolFunctionNameCollisions.Find` (pura, ordinal) e as duas mensagens do D5,
  com ordem de Ferramentas e agentes por nome e id. Testes de unidade: par colidindo, par sem colisão,
  só caixa diferente, três Ferramentas com o mesmo nome, dois nomes repetidos, mesma Ferramenta
  (impossível pelo índice, mas a função não conta como colisão).
- [x] 3.2 [apps/api] Reconhecimento da violação do índice do vínculo (`23505` pelo nome da
  constraint, no molde de `HttpToolOperationWrites.ConflictTitle`), com teste de unidade sobre a
  `PostgresException`. Sem `catch` de `23503` (D8, corrida 4).

## 4. Rota do vínculo e resposta do agente (`apps/api`)

- [x] 4.1 [apps/api] `AgentHttpToolResponse { id, operationIds }` e `AgentHttpToolLookup` (por agente
  e em lote, ordem do D6 no SQL); `AgentResponse` com `HttpTools`, e os nove sítios atuais passando o
  conjunto. `ListAgentsQueryHandler` com a quarta consulta em lote, sem `OrderBy` em memória.
  `AgentResponseWireFormatTests` ganha o argumento, sem asserção mudada.
- [x] 4.2 [apps/api] `ReplaceAgentHttpToolsCommand`/`Handler`/`Result` (D2, D5, D8): transação →
  agente com `FOR UPDATE` (404) → dedupe → operações pedidas com `FOR SHARE` numa consulta só, que dá
  os inexistentes (400) e o nome a copiar → remover e inserir com a cópia → commit; violação do índice
  → desfaz e monta a mensagem pela função pura (400) → resposta completa. Sem conferência prévia da
  colisão. Nenhum filtro de `IsActive`.
- [x] 4.3 [apps/api] `AgentHttpToolBindingEndpoints` (`PUT /agents/{id:guid}/http-tools`), conjunto
  nulo → `400` com a frase da lista vazia; `MapAgentHttpToolBindingEndpoints` no `Program.cs`.
- [x] 4.4 [apps/api] `RoleRoutes` com a linha `Operate` (D10); `RoleMatrixTests` com a linha na
  matriz escrita à parte; `FederatedClientWithoutProviderTests` com a rota.

## 5. Renomear na edição da operação (`apps/api`)

- [x] 5.1 [apps/api] `UpdateHttpToolOperationCommandHandler` (D9): com o nome mudado, transação,
  operação lida com `FOR UPDATE`, `FunctionName` atualizado nos vínculos dela antes da gravação da
  operação, violação do índice do vínculo → desfaz, consulta dos agentes afetados e desfecho
  `FunctionNameCollision`; sem o nome mudado, o caminho de hoje. `HttpToolOperationWriteOutcome` ganha o desfecho e o
  endpoint o mapeia para `ValidationProblem` em `functionName`. Rodar os testes existentes de
  `HttpTools/` antes de seguir (regra de parada).

## 6. Testes de integração (`apps/api`)

- [x] 6.1 [apps/api] `AgentHttpToolBindings/AgentHttpToolBindingTests*.cs`, contêiner compartilhado
  (`ApiFactoryFixture`, sem contêiner próprio: aviso da F2 da #354 na #340), cobrindo cada cenário de
  `agent-http-tool-binding`, os de `agent-catalog` com `httpTools`, o cenário novo de `route-roles` e os
  de `http-tool-operation-catalog`. Em especial: substituição do conjunto; cascata ao excluir a operação
  e ao apagar o agente (linha apagada direto no banco, porque o agente não tem `DELETE`); colisão
  recusada no `PUT` e no renomear com o estado anterior relido e igual; operação nova que não entra
  sozinha; formato conferido sobre o texto do JSON; empate de `CreatedAt` igualado por SQL e inserção
  em ordem oposta à dos ids; restart da API.
- [x] 6.2 [apps/api] `AgentHttpToolBindingConcurrencyTests`: as quatro corridas do D8, com a
  intercalação forçada por bloqueio de linha que o próprio teste segura numa conexão sua, sem gancho
  no código (R1, R2, R3, R7). Depois de todo renomeio dos testes, a conferência por SQL de que nenhum
  vínculo tem nome diferente do da sua operação (R2).
- [x] 6.3 [apps/api] Rodada de trabalho filtrada pelo `trabalho-344.sh` (nunca `dotnet test`
  direto): `AgentHttpToolBindings`, `AgentMcpBindings`, `AgentKnowledgeBinding`, `AgentDelegation`,
  `HttpTools`, `RoleMatrixTests`, `FederatedClientWithoutProviderTests`, `AgentResponseWireFormatTests`
  e os testes de migração. Os de `AgentMcpBindings` passam sem asserção alterada.
  **Feito em 07/12/2026** (`trabalho-344.sh`, pelo lock): a primeira rodada deu 791 de 792, reprovada pelo
  `Race1`, por erro do próprio teste (a ordenação dos status põe 200 antes de 400), corrigido; a segunda, só o
  vínculo, 48/48. Os de `AgentMcpBindings`, bases, delegação, `HttpTools`, `RoleMatrixTests`,
  `FederatedClientWithoutProviderTests`, `AgentResponseWireFormatTests` e migrações passaram sem asserção
  alterada.

## 7. Guardas e fechamento

- [x] 7.1 [apps/api] Guardas G37–G48 do `design.md` no `guardas-344.py`, cada um reintroduzindo só o
  defeito nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois de cada
  restauração. Todos determinísticos, uma rodada cada: G37 FK da operação em `Restrict`; G38 sem o
  índice único (modelo, migração e snapshot); G39 o renomear sem atualizar a cópia nos vínculos; G40 o
  `PUT` lendo as operações sem `FOR SHARE`; G41 índice sobre `lower("FunctionName")`; G42 o `PUT` em
  dois `SaveChanges` sem transação; G43 `httpTools` vazio fixo na ativação; G44 sem o desempate por id;
  G45 o `PUT` sem `FOR UPDATE` no agente; G46 criação da operação vinculando aos agentes da
  Ferramenta; G47 ids inexistentes filtrados em vez de recusados; G48 a rota em `All`. Todos reprovam
  contra o defeito e passam restaurados.
  **Feito em 07/12/2026** (`guardas-344.py`, árvore da change, pelo lock): todos reprovaram por teste que falha
  (nenhum `error CS`), uma rodada cada, e voltaram com o sha256 original. Reprovados de 334: G37 2, G38 7, G39 5,
  G40 2, G41 1, G42 2, G43 1, G44 1, G45 1, G46 2, G47 2, G48 3.
- [x] 7.2 [apps/api, apps/workers, apps/frontend, libs] Os G1–G34 rodam de novo na árvore da change e
  continuam reprovando contra o defeito reintroduzido, com build limpo depois de cada restauração e o
  sha256 conferido.
  **Feito em 07/12/2026** na árvore da change: os 34 reprovaram por teste que falha e voltaram com o sha256
  original. No `apps/api` (de 377): G1 13, G2 3, G3 1, G8 2, G9 1, G10 2, G12 7, G13 2, G14 2, G15 2, G16 11, G17 2,
  G18 1, G19 1, G20 1, G21 7, G22 5, G23 9, G24 3, G25 3, G26 2, G27 2, G28 1, G31 3, G32 180 (o modelo diverge do
  snapshot, como na #343), G33 1, G34 4; no `apps/workers` (de 49): G4, G5 e G6 3 cada; na lib (de 10): G29 3,
  G30 1; no frontend: G7 4 de 23, G11 1 de 23.
- [x] 7.3 [scripts] Plano do `scripts/selecionar-testes.py` sobre o diff; registrar o que ele pede. O
  fechamento roda as suítes completas, uma de cada vez, independentemente do plano.
  **Feito em 07/12/2026**: 6 passos (`check-docs`, testes de `scripts/`, `apps/api` e os três `tests/`, pelo
  grafo do `apps/api`). Para o seletor enxergar os arquivos novos usei `git add -N`, que mexeu no índice;
  desfeito com `git rm --cached` (só o índice; arquivos intactos, índice vazio conferido).
- [x] 7.4 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Fechamento
  no formato da baseline, uma suíte de cada vez pelo lock (`fechamento-344.sh`); comparação por nome de
  caso pelo `compare-trx.py`: nenhum caso da baseline ausente ou com outro resultado, e os novos todos
  da change.
  **Feito em 07/12/2026** (`fechamento-344.sh`, pelo lock): todas APROVADAS. `apps/api` 2579 e 1 ignorado de 2580
  (537 s, CPU mínima 60, mediana 67): 51 novos, todos da change (40 `AgentHttpToolBindingTests`, 8
  `HttpToolFunctionNameCollisionsTests`, 3 linhas da `RoleMatrixTests`), nenhum caso da baseline ausente ou com
  outro resultado. Os demais iguais à baseline por nome de caso: `apps/workers` 493, `apps/inbox` 362,
  `apps/connectors` 339+1, os três `tests/` 10, 16 e 12, as três libs, frontend 3125, `tsc`, `lint`, `check-docs`,
  `scripts/tests` 12 e `openspec validate` 109.

## 8. Documentação, archive e PR

- [x] 8.1 [docs] Divergências da implementação no `design.md` (convenção 9).
- [x] 8.2 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: no modelo de domínio, o vínculo agente ↔ operação;
  na seção de exclusão, a cascata da operação agora com vínculo real.
- [x] 8.3 [docs] Entrada `vinculo-agente-operacao` no `02-HISTORICO_E_STATUS.md` (baseline, fechamento,
  guardas com os números, divergência do protótipo do D4) e no `CHANGELOG.md` (Added, sem BREAKING),
  antes do archive.
- [x] 8.4 [docs] Rascunhos dos comentários de pós-merge em
  `openspec/changes/vinculo-agente-operacao/rascunhos/`, para publicar só depois do merge:
  - #345: a tabela a espelhar (nome, PK, FKs `Cascade`, índice), a Ferramenta inativa filtrada na
    resolução, a colisão entre Ferramentas já impedida aqui (o dedupe ainda trata MCP, conhecimento e
    delegação), e que o registro da chamada continua pelo nome da função e pela Ferramenta;
  - #349: o que a tela recebe (tabela do D7), a divergência do protótipo (D4), a operação nova
    desmarcada, as mensagens de colisão em `operationIds`, e a chamada de operações por Ferramenta;
  - #347: a coluna "Agentes" já tem fonte em `httpTools[].id` (a lacuna da coluna "Endpoints" já foi
    publicada durante a proposta, issuecomment-7500604312; não repetir);
  - #348: a recusa do renomear em `functionName`, com os agentes na mensagem;
  - #340: o vínculo por operação, explícito, e "Ferramenta vinculada" derivada.
- [x] 8.5 [docs] Archive com sync das specs (`agent-http-tool-binding` nasce; `agent-catalog`,
  `route-roles` e `http-tool-operation-catalog` mudam), antes do push e do PR (convenção 24). Push e
  PR só com autorização explícita do dono.

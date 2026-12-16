## MODIFIED Requirements

### Requirement: Teste que afirma tempo de execução no Postgres não divide servidor
Todo teste cuja asserção depende do tempo de execução de um comando no Postgres (por exemplo `EXPLAIN ANALYZE` abaixo de um limite) SHALL rodar num servidor só dele, salvo se a change que o levar a um servidor compartilhado registrar rodadas repetidas da suíte inteira em que o tempo ficou estável, e o inventário registrar a decisão. Teste que afirma só a forma do plano (nós, relações e índices do `EXPLAIN`), e não tempo, não está sujeito a este requisito.

#### Scenario: O teste de forma do plano do prune roda no servidor compartilhado
- **WHEN** a suíte do `apps/api` roda com o servidor compartilhado, sem nenhuma variável de ambiente
- **THEN** a `IdentityTokenPruneQueryPlanTests` roda no banco próprio copiado do template, e nenhuma asserção dela depende de tempo de execução

## ADDED Requirements

### Requirement: A suíte padrão não tem caso ignorado
Nenhum caso de teste do repositório SHALL ser ignorado na suíte padrão, nem por `Skip` condicional a variável de ambiente, credencial ou categoria. Medição de tempo e conferência contra serviço externo real SHALL ficar fora da suíte, como roteiro em `docs/`, com as variáveis de que precisam e o formato da saída, sem conteúdo de arquivo nem chave. A prova de que uma suíte não tem ignorado SHALL ser a contagem de ignorados do resultado da rodada (`.trx`, JUnit ou `unittest`), e não só o levantamento por texto.

#### Scenario: Levantamento por texto vazio
- **WHEN** o `scripts/medicao/ignorados.sh` roda sobre a árvore
- **THEN** não acha nenhuma linha e sai com código 0

#### Scenario: Rodada com ignorado reprova
- **WHEN** as suítes `apps/api`, `apps/connectors` e `scripts/` rodam pelo `scripts/medicao/suite.sh --ignorado-reprova`
- **THEN** cada passo sai com código 0, com zero reprovados e zero ignorados na linha `contagem:`

### Requirement: Forma do plano das consultas do prune afirmada sempre
A suíte do `apps/api` SHALL afirmar, sem variável de ambiente, a forma do plano das quatro consultas que o prune e a revogação de tokens emitem pelos managers do OpenIddict: o lote do `PruneAsync` de tokens, o do de autorizações, a revogação por autorização e a revogação por subject. Para cada uma, o plano SHALL conter os índices esperados, e SHALL NOT conter `Seq Scan` em `openiddict_tokens` ou `openiddict_authorizations` fora dos dois nós aceitos e nomeados no teste: o lado de fora do `Hash Semi Join` do lote do prune de tokens, em `openiddict_tokens`, e a varredura de `openiddict_authorizations` no lote do prune de autorizações. A quantidade de linhas SHALL ser a menor em que, com `ANALYZE`, a forma das quatro consultas é a mesma medida com 150.000 tokens.

#### Scenario: Índice ausente reprova
- **WHEN** a migração deixa de criar o `IX_openiddict_tokens_AuthorizationId` ou o `IX_openiddict_tokens_ApplicationId_Status_Subject_Type`
- **THEN** o caso do plano reprova, nomeando a consulta e o nó que mudou

#### Scenario: Seq Scan novo reprova
- **WHEN** uma das revogações passa a varrer `openiddict_tokens` ou `openiddict_authorizations` por `Seq Scan`
- **THEN** o caso do plano reprova

#### Scenario: Seq Scan aceito não reprova
- **WHEN** o lote do prune de tokens varre `openiddict_tokens` no lado de fora do `Hash Semi Join`, ou o do prune de autorizações varre `openiddict_authorizations`
- **THEN** o caso do plano aprova, porque esses dois nós são os aceitos e nomeados

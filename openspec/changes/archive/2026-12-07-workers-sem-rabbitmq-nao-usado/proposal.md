**Issue:** #353 (F1 da #352)

## Why

Na suíte do `apps/workers`, toda classe com contêiner sobe um Postgres **e** um RabbitMQ próprios
(`WorkerInfrastructureFixture`), mesmo quando nenhum caso dela usa o broker ou quando o usa só para entregar o job ao
`AgentExecutionService`. A `WorkerHostCollection` é serial, então a subida desse broker fica no caminho crítico. A
change `suites-dotnet-mais-leves` (#352) mediu o ganho: **[M] −35,4 s** (teto) com o broker fora das classes que não o
usam, e **[E] −30,3 s** a mais com ele fora das quatro classes da coleção que o usam só como gatilho ou transporte. A
convenção 5 nova do `01` permite isso pela forma (a) do dublê, e só por ela; é a primeira fatia (F1) da ordem
F1 → F2 → F5 → F3 → F4.

## What Changes

Só `apps/workers/tests/`. **Nenhum arquivo de produção muda. Nenhuma classe `[MCP]` muda.** Nenhum caso sai, muda de
nome ou de asserção.

- **Fixture só de Postgres** (nova, `WorkerPostgresFixture`), explícita por classe, com a mesma imagem e a mesma migração
  da `WorkerInfrastructureFixture`. A `WorkerInfrastructureFixture` fica como está (a #345 vai usá-la).
- **Broker não usado sai** (forma (a), primeira parte) das 10 classes não `[MCP]` que nenhum caso liga ao RabbitMQ:
  as 6 A (`KnowledgeIndexing`, `KnowledgeIndexingConcurrency` `[conc]`, `KnowledgeToolSetResolver`,
  `KnowledgeSchemaMirror`, `EmbeddingMetricsSchemaMirror`, `ExecutionMetricsSchemaMirror`), que ficam com o Postgres
  real, e as 4 B (`KnowledgeIndexingZeroFragmentGuard`, `EmbeddingIndexConsistency`, `NonTerminalTaskDetector`,
  `DelegationToolNameSlugifier`).
- **Broker só como gatilho → a entrada pública que o consumidor chama** (forma (a), segunda parte):
  `AgentExecutionService.ExecuteAsync`, em `AgentToolNamespace`, `HistorySummarization`, `PushNotificationEndToEnd`
  (na coleção) e `ChannelContextMessage`, `ConversationHistory`, `TemporalContextMessageInstant` (fora dela, #358).
- **Broker como transporte entre serviços (a C) → publisher em memória atrás do `ITaskJobPublisher`**, porta que já
  existe em produção: `AgentDelegationExecution`.
- **Prova pela convenção 15** (design, D4): `KnowledgeIndexingConcurrency` contra os dois defeitos de concorrência
  otimista com a fixture nova; cada classe de gatilho e a C contra o defeito da asserção que decide; e o caminho
  consumidor → serviço, que essas sete deixam de exercitar, contra um defeito no `TaskJobConsumer`, pego pela
  `TaskJobConsumerTests` (broker real).
- **Ficam com o broker real:** `TaskJobConsumer`, `AgentDelegationConcurrency`, `ConversationContextLockFailure`,
  `WorkerTests`, `KnowledgeToolExecutionEndToEnd` (A; usa o broker como gatilho) e as `[MCP]`
  (`McpToolExecutionEndToEnd`, `McpToolSetResolver`, `McpToolSetResolverOAuth`).
- **A coleção não muda:** nenhuma classe entra ou sai da `WorkerHostCollection` (a decisão é da #358, depois da F5).
- **`docs/inventario-testes.md`:** o destino das 17 classes atualizado para o que a fatia fez.
- **`02-HISTORICO_E_STATUS.md`:** a entrada da fatia com baseline, guardas e a série de fechamento contra a D4 da #352.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: um requisito novo, "Entrada direta no lugar do broker preserva a mensagem do fio" (design, D5 e
  D6). Os requisitos que vieram da #352 não mudam; a fatia os cumpre ("Dublê só nas formas aceitas", "Troca de
  infraestrutura prova que o teste ainda pega o defeito", "A migração não perde caso nem par" e "Fechamento da fatia
  mede contra a baseline").

## Impact

- **`apps/workers` (só testes):** `Support/WorkerPostgresFixture.cs` e `Support/InMemoryTaskJobPublisher.cs` novos;
  17 classes de teste trocam de fixture ou de entrada.
- **Docs:** `docs/inventario-testes.md`, `02-HISTORICO_E_STATUS.md`.
- **Frente das Ferramentas (#340–#349):** nenhum PR aberto em 06/12/2026; a única branch é a local
  `feat/342-catalogo-de-ferramentas`, sem commit próprio e sem arquivo de `apps/workers` alterado. A
  `WorkerInfrastructureFixture`, que a #345 vai usar, não muda.
- **Ganho esperado:** a D4 da #352, [M] −35,4 s (teto) + [E] −30,3 s, sobre a baseline do dia (design, "Baseline").

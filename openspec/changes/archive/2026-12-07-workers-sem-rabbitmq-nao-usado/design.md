## Context

Primeira fatia da #352 (`suites-dotnet-mais-leves`, arquivada em
`openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/`). A regra é a convenção 5 do `01`; o plano é a D3, a
D4, a D5 e a D7 do design arquivado; o destino de cada classe é o de `docs/inventario-testes.md` ("Revisão",
"Destino por fatia" e "Eixo do RabbitMQ no `apps/workers`").

**Hoje:** `Support/WorkerInfrastructureFixture.cs` sobe `pgvector/pgvector:pg18` e `rabbitmq:4.3-management` em
`Task.WhenAll`, migra, e é usada por classe (`IClassFixture`). As 25 classes com contêiner do workers pagam os dois. A
`WorkerHostCollection` só serializa, não compartilha contêiner.

**O que a medição da #352 disse** (D4 de lá, sobre `49d3d66`): a rodada com o RabbitMQ preguiçoso tirou −35,4 s
([M], teto, porque também aliviou duas `[MCP]` que esta fatia não toca); as quatro classes da coleção que usam o broker
só como gatilho ou transporte pagam 7,1 + 9,2 + 7,6 + 6,4 = 30,3 s de subida no caminho crítico ([E]).

### Baseline (06/12/2026, `0807ce8`)

Rodada única no worktree `.claude/worktrees/353-baseline`, destacado em `0807ce8` (árvore limpa), pelo
`suite-leves.sh` (`build-workers workers`, testes com `--no-build`), iniciada às 22:01:08 depois de o lock das suítes
ficar livre (6.ª tentativa; a `main` conferida antes de cada uma, sem avanço). Saída completa em
`~/.cache/buteco-agents/353-baseline/` (`workers.log`, `workers.trx`, `workers-estado.txt`, `workers-cpu.txt`,
`workers-events.txt`); lista de casos por classe em `nomes.txt` (493 linhas). Janelas lidas do `.trx` por
`~/.cache/buteco-agents/bin/janela-353.py`, que reproduz os números da #358 sobre a baseline da #352.

| Medida | Valor |
|---|---|
| Casos / veredito | **493/493, APROVADA** |
| Duração (sem build) | **318,5 s** (o `dotnet test` diz 5 m 14 s) |
| Contêineres iniciados (`podman events`, fora o compose) | **50**: 25 `pgvector:pg18` + 25 `rabbitmq:4.3-management` |
| CPU_Speed_Limit mín. / mediana | **100 / 100** (65 amostras a cada 5 s) |
| Load na largada (1 / 5 / 15 min) | 2,32 / 7,76 / 9,69; nenhum contêiner de teste ou do compose de pé |
| Janela da `WorkerHostCollection` (14 classes, 1º início → último fim) | **+29,9 → +302,6 s = 272,7 s** |

Contra a baseline da #352 (`49d3d66`: 484/484, 314,4 s, janela 270,7 s): +9 casos (a #167 e a #341 entraram depois),
+4,1 s de parede, +2,0 s de janela. É a referência desta fatia; a da #352 não entra na comparação.

**As quatro classes da #358, no mesmo arranjo** (fora da coleção, `IClassFixture<WorkerInfrastructureFixture>`):

| Classe | Casos | Soma dos corpos | Janela (a partir do 1º caso da suíte) |
|---|---|---|---|
| `WorkerTests` | 1 | 0,1 s | +30,9 → +31,0 s |
| `ConversationHistoryTests` | 5 | 26,3 s | +26,6 → +52,9 s |
| `TemporalContextMessageInstantTests` | 7 | 5,2 s | +24,6 → +29,9 s |
| `ChannelContextMessageTests` | 7 | 5,4 s | +24,6 → +30,0 s |

As quatro rodaram no primeiro minuto, antes ou junto da primeira classe da coleção (+29,9 s), como na #358. Nenhuma
reprovou na fixture.

**Casos das 17 classes da fatia na baseline** (de `nomes.txt`; o fechamento confere os mesmos nomes):
`KnowledgeIndexing` 31, `KnowledgeIndexingConcurrency` 4, `KnowledgeToolSetResolver` 17, `KnowledgeSchemaMirror` 21,
`EmbeddingMetricsSchemaMirror` 25, `ExecutionMetricsSchemaMirror` 14, `KnowledgeIndexingZeroFragmentGuard` 4,
`EmbeddingIndexConsistency` 8, `NonTerminalTaskDetector` 8, `DelegationToolNameSlugifier` 3, `AgentToolNamespace` 9,
`HistorySummarization` 9, `PushNotificationEndToEnd` 8, `AgentDelegationExecution` 17, `ChannelContextMessage` 7,
`ConversationHistory` 5, `TemporalContextMessageInstant` 7: **197 casos**. `TaskJobConsumer` (guarda do consumidor): 26.

### Frente das Ferramentas (#340–#349), conferida em 06/12/2026

Nenhum PR aberto. A única branch da frente é a local `feat/342-catalogo-de-ferramentas`, sem commit além da `main`
(`41c0d09`) e sem arquivo de `apps/workers` alterado no worktree dela. As três `[MCP]` com contêiner do workers
(`McpToolExecutionEndToEnd`, `McpToolSetResolver`, `McpToolSetResolverOAuth`) ficam na `WorkerInfrastructureFixture`,
que não muda. Nenhuma `[MCP]` deriva de fixture que esta fatia muda.

## Goals / Non-Goals

**Goals:**

- Tirar o RabbitMQ das 17 classes não `[MCP]` em que nenhuma asserção o usa como broker, só pela forma (a) da
  convenção 5, sem mudar produção.
- Provar pela convenção 15 cada troca que deixa de exercitar um caminho, e que o caminho consumidor → serviço continua
  guardado por broker real.
- Medir contra a baseline do dia em rodadas alternadas e comparar com a D4 da #352.

**Non-Goals:**

- Reuso de Postgres no workers (F5, #355). O Postgres de cada classe continua próprio.
- Mexer na `WorkerHostCollection` (#358). Nenhuma classe entra ou sai dela.
- Formas (b) e (c) da convenção 5 (InMemory, sem infraestrutura). `DelegationToolNameSlugifier` e
  `NonTerminalTaskDetector`, que o inventário lista como candidatas ao InMemory, ficam com o Postgres real.
- Classes `[MCP]`, e a `KnowledgeToolExecutionEndToEnd` (A; um caso usa o broker como gatilho, D3 da #352).
- Contrato do `TaskJobMessage` entre `apps/api` e `apps/workers` (ver Risks).

## Decisions

### D1. Escopo: as 17 classes do destino "F1" do inventário

As do pedido de 06/12/2026 ("F1: sai o RabbitMQ", inclusive as 6 A, mais as quatro do −30,3 s [E]) e, pela D7 da #352
e pelo texto da #353, as três de gatilho fora da coleção (`ChannelContextMessage`, `ConversationHistory`,
`TemporalContextMessageInstant`). Essas três não dão ganho de parede (rodam em paralelo, fora do caminho crítico), mas
deixam de subir 3 brokers no primeiro minuto da suíte, que é o risco que a #358 descreve. **Decidido pelo dono na
revisão de 06/12/2026: as 17.** A coleção delas não muda; depois do apply, um comentário na #358 diz se elas ainda sobem
`IHost` completo chamando `ExecuteAsync` direto (D8), que é a primeira pergunta da decisão daquela issue.

### D2. Uma fixture nova só de Postgres, não preguiçosa e não um parâmetro

`Support/WorkerPostgresFixture.cs`: mesma imagem (`pgvector/pgvector:pg18`), mesmo banco, usuário e senha, mesma
`MigrateAsync` da `WorkerInfrastructureFixture`, propriedade `Postgres` com o mesmo nome (o diff das classes é só o
tipo da fixture).

- **Por que não preguiçosa:** a POC da #352 mostrou que a subida preguiçosa entra no corpo do primeiro teste que acessa
  o broker, e há classes com prazo. Explícita, a classe que não declara o broker não tem como acessá-lo.
- **Por que não um parâmetro na fixture atual:** `IClassFixture<T>` exige construtor sem parâmetro; um segundo tipo é a
  forma que o xUnit aceita, e o compilador passa a guardar o "não usado": uma classe com `WorkerPostgresFixture` que
  tente `fixture.RabbitMq` não compila.
- **A `WorkerInfrastructureFixture` não muda** (superfície que a #345 vai usar). O trecho comum (o builder do Postgres
  e a migração) pode ser extraído para um método estático interno usado pelas duas, sem mudar a superfície pública;
  decidido no apply pelo tamanho do diff.

### D3. A forma por classe, a prova e quem guarda o consumidor

Todas pela forma (a) da convenção 5. "Prova" é o guarda da convenção 15 (D4). "Consumidor" é a classe com broker real
que continua exercitando o caminho que a classe deixou de exercitar.

| # | Classe | Cat. | Coleção | Forma (a) | Prova | Consumidor guardado por |
|---|---|---|---|---|---|---|
| 1 | `KnowledgeIndexingTests` | A | sim | deixa de subir o broker (nenhum caso o usa) | compilador (D4.1) | não se aplica: nunca passou pelo consumidor (indexação chama `IndexAsync` direto) |
| 2 | `KnowledgeIndexingConcurrencyTests` `[conc]` | A | sim | idem | **dois defeitos de concorrência otimista** (D4.2) | idem |
| 3 | `KnowledgeToolSetResolverTests` | A | não | idem | compilador | não se aplica (resolvedor chamado direto) |
| 4 | `KnowledgeSchemaMirrorTests` | A | não | idem | compilador | não se aplica (`information_schema`) |
| 5 | `EmbeddingMetricsSchemaMirrorTests` | A | não | idem | compilador | não se aplica |
| 6 | `ExecutionMetricsSchemaMirrorTests` | A | não | idem | compilador | não se aplica |
| 7 | `KnowledgeIndexingZeroFragmentGuardTests` | B | sim | idem | compilador | não se aplica |
| 8 | `EmbeddingIndexConsistencyTests` | B | sim | idem | compilador | não se aplica (checagem de boot) |
| 9 | `NonTerminalTaskDetectorTests` | B | sim | idem | compilador | não se aplica (`DetectAsync` direto) |
| 10 | `DelegationToolNameSlugifierTests` | B | não | idem | compilador | não se aplica (resolvedor direto) |
| 11 | `AgentToolNamespaceTests` | B | sim | gatilho → `ExecuteAsync`; a delegação, nunca chamada pelo LLM falso, fica atrás do publisher em memória em modo retenção, que reprova o caso se receber job | defeito no `ToolNameDeduplicator` (D4.3) | `TaskJobConsumerTests` (D4.4) |
| 12 | `HistorySummarizationTests` | B | sim | gatilho → `ExecuteAsync` | defeito no gatilho do resumo | `TaskJobConsumerTests` |
| 13 | `PushNotificationEndToEndTests` | B | sim | gatilho → `ExecuteAsync`, com o `TaskJobMessage` passando pela mesma ida e volta JSON (D5) | defeito no envio do push | `TaskJobConsumerTests` |
| 14 | `AgentDelegationExecutionTests` | C | sim | publisher em memória atrás do `ITaskJobPublisher` (D6); o job do Source entra por `ExecuteAsync` | defeito no retorno do resultado do Target | `TaskJobConsumerTests` (consumidor → serviço) e `AgentDelegationConcurrencyTests` (delegação com broker real, slots e prefetch) |
| 15 | `ChannelContextMessageTests` | B | não | gatilho → `ExecuteAsync` | defeito no bloco de canal | `TaskJobConsumerTests` |
| 16 | `ConversationHistoryTests` | B | não | gatilho → `ExecuteAsync` em cada host | defeito na carga da sessão | `TaskJobConsumerTests` |
| 17 | `TemporalContextMessageInstantTests` | B | não | gatilho → `ExecuteAsync` | defeito na precedência do instante | `TaskJobConsumerTests` |

As outras classes com broker real que continuam entrando pelo consumidor, e por isso também exercitam o caminho, são
`KnowledgeToolExecutionEndToEndTests` e `McpToolExecutionEndToEndTests`. O guarda formal é a `TaskJobConsumerTests`,
porque é a única que afirma ack, nack, redelivery e prefetch.

### D4. Os guardas da convenção 15

Protocolo da D5 da #352: o defeito é uma mudança mínima em `apps/workers/src/`, listada no log do guarda; a classe roda
filtrada e **reprova**; o arquivo volta pela cópia guardada, com `sha256` conferido; a classe **passa**. Saídas em
`~/.cache/buteco-agents/workers-sem-rabbitmq-nao-usado/guardas/`. Verde com o defeito → a classe volta à
`WorkerInfrastructureFixture` e ao broker, e o caso vai para "O que o apply mudou".

1. **As 9 classes "não usado" que não são `[conc]`: o compilador, mais a conferência de que nada liga ao broker**
   (aceito pelo dono na revisão de 06/12/2026).
   - **Compilador:** a classe compila contra uma fixture sem `RabbitMq`, com os mesmos nomes de caso (D7).
   - **Conferência por classe, contra uso indireto e falha engolida por degradação graciosa.** O compilador só vê o
     acesso a `fixture.RabbitMq`; não vê um serviço registrado que conecte sozinho a um `RabbitMqOptions` padrão
     (`localhost:5672`), nem uma falha de conexão que o código trate como degradação e o teste não perceba. Pior: com o
     stack de desenvolvimento de pé, `localhost:5672` é o RabbitMQ do compose, e a conexão daria certo calada. Por isso,
     na rodada filtrada de cada classe:
     - **pelo DI montado**, nas classes que montam um: `NonTerminalTaskDetector` e `EmbeddingIndexConsistency`
       (`Host.CreateApplicationBuilder` + `AddInfrastructure`), `KnowledgeToolSetResolver` e `DelegationToolNameSlugifier`
       (`ServiceCollection`), e o `KnowledgeIndexingHarness` (`KnowledgeIndexing`, `KnowledgeIndexingZeroFragmentGuard`,
       `EmbeddingIndexConsistency`): nenhum registro com tipo de `RabbitMQ.Client`, nem `RabbitMqOptions`,
       `TaskJobConsumer`, `RabbitMqTaskJobPublisher` ou `RabbitMqKnowledgeIndexingJobPublisher`. A lista sai de um
       teste descartável que enumera o `IServiceCollection`, rodado e apagado, com a saída guardada;
     - **pelo log da rodada** (`--logger "console;verbosity=detailed"`): nenhuma linha de `RabbitMQ.Client`,
       `BrokerUnreachableException` ou `5672`;
     - **pelo broker do compose**, se estiver de pé: `rabbitmqctl list_connections` antes e depois da rodada, sem
       conexão nova (estado registrado; se estiver parado, registrado também);
     - as três classes de espelho de schema não montam DI: só o log e o broker.
   - **Por que isto não é "troca por dublê" pela convenção 15** (leitura que a F5 e a F3 seguem): a convenção 15 pede
     defeito reintroduzido quando a troca pode fazer um teste passar sem exercitar o que afirma, isto é, quando a
     infraestrutura que **a asserção usa** é substituída por outra que pode se comportar diferente. Aqui nenhuma asserção
     usa o broker, nenhum caso o acessa, e o caminho afirmado (Postgres real, mesmo código) é idêntico antes e depois:
     não existe defeito cujo resultado mude com a troca, então o defeito reintroduzido reprovaria igual nos dois lados e
     não provaria nada. O que pode dar errado é outro: um uso **escondido** do que saiu. Isso o compilador e a
     conferência acima pegam, e o defeito reintroduzido não. A forma (a) da convenção 5, na parte "deixar de subir o que
     nenhum caso usa", é retirada de infraestrutura ociosa, não substituição; a parte "gatilho/transporte" é
     substituição e leva defeito (D4.3, D4.4). Pela mesma leitura, na F5 e na F3 o reuso de servidor também não é dublê
     (o motor é o mesmo); o que leva defeito lá são as `[conc]`, porque a carga e o pool mudam o regime da corrida.
2. **`KnowledgeIndexingConcurrencyTests` `[conc]`, com a `WorkerPostgresFixture`.** Cada defeito entra **sozinho**, a
   classe roda filtrada em **pelo menos 3 rodadas** com ele, e o caso nomeado abaixo **reprova em todas**; uma rodada
   verde com o defeito é a classe voltando à fixture antiga (passo 3 da D5 da #352). Depois, revertido pela cópia com
   `sha256`, 3 rodadas verdes. Saída completa de cada rodada guardada em `guardas/conc-defeito-<n>-rodada-<k>.*`.
   - defeito 1: tirar `&& d.ContentRevision == message.ContentRevision` do `UPDATE` condicionado do `CommitAsync`
     (`Knowledge/Indexing/KnowledgeIndexingService.cs:321`): `DocumentUpdatedDuringIndexing_DiscardsTheStaleResultEntirely`
     reprova (o resultado velho é gravado);
   - defeito 2: ignorar `affected == 0` no `CommitAsync` (`:330`): `DocumentDeletedDuringIndexing_DiscardsByZeroRowsAffected`
     reprova (sai `Failed` pela FK, não `Discarded`).
3. **Gatilho e C, um defeito por classe, na asserção que decide do inventário** (todos em
   `Agents/AgentExecutionService.cs`, salvo onde indicado):
   - `AgentToolNamespace`: o `Deduplicate` (`:419`) devolve as tools sem renomear →
     `ExecuteAsync_McpToolNameCollidesWithDelegationToolName_BothNamesSurviveDistinct` reprova;
   - `HistorySummarization`: o gatilho `TurnsExceed(SummarizationTurnThreshold)` (`:451`) nunca dispara →
     `CrossingThreshold_TriggersSummarization_AndMainCallReceivesSummaryPlusRecentTurns` reprova;
   - `PushNotificationEndToEnd`, **dois defeitos, cada um sozinho**:
     - no envio: `SendPushNotificationIfConfiguredAsync` (`:578`) não envia →
       `RoundTrip_TaskCompletedWithPushConfig_MetadataPersistedAndFakeReceivesExpectedPayload` reprova;
     - **no fio, que só a ida e volta JSON da D5 pega:** `[property: JsonIgnore]` no `PushNotificationConfig` do `TaskJobMessage`
       do workers (`Messaging/TaskJobMessage.cs:9`). Uma chamada direta que passasse o record em memória não perceberia
       (o campo chega intacto); com a ida e volta, o serviço recebe a configuração nula, não envia nem grava a metadata,
       e o mesmo caso reprova. Este defeito é a prova do cenário "Campo da mensagem que só existe no fio continua
       exercitado" da spec;
   - `AgentDelegationExecution`: `WaitForTerminalStateAsync` (`AgentDelegations/AgentDelegationToolSetResolver.cs:374`)
     devolve texto vazio em vez do artefato do Target →
     `RoundTrip_ToolCallDecidedByLlm_DelegatesToTarget_AndResultReachesSource` reprova;
   - `ChannelContextMessage`: o bloco de canal (`:382`) não entra nas instruções →
     `BothFieldsPresent_InstructionsIncludeFullChannelContextBlock` reprova;
   - `ConversationHistory`: `LoadSessionAsync` (`:593`) devolve sessão nova →
     `SecondMessageInSameContext_ProcessedByDifferentWorkerInstance_IncludesFirstTurnHistory` reprova;
   - `TemporalContextMessageInstant`: o bloco temporal (`:372`) usa o instante de processamento em vez de
     `messageInstant` → `MessageInstantPresent_PrecedenceResolvesAgainstMessageInstant_NotProcessingInstant` reprova.
4. **O caminho consumidor → serviço** (D5 da #352): no `TaskJobConsumer` (`Messaging/TaskJobConsumer.cs:82`), o job é
   confirmado sem chamar `executionService.ExecuteAsync` → `TaskJobConsumerTests` reprova
   (`Consumer_ProcessesJob_TaskEndsCompletedWithArtifact`, entre outros). As 7 classes de gatilho e a C **passam** com
   esse defeito depois da troca, e esse verde é registrado: é o que mostra que elas deixaram de exercitar o caminho e que
   ele ficou só com a `TaskJobConsumerTests`.

### D5. A entrada de gatilho: `ExecuteAsync`, com a mesma ida e volta JSON

Cada classe de gatilho troca o `PublishJobAsync` (conexão ao broker, `BasicPublishAsync`) por um auxiliar que resolve o
`AgentExecutionService` do host e chama `ExecuteAsync`. O `TaskJobMessage` passa antes por
`JsonSerializer.SerializeToUtf8Bytes` e `JsonSerializer.Deserialize<TaskJobMessage>`, as mesmas chamadas, com as mesmas
opções padrão, do `RabbitMqTaskJobPublisher` e do `TaskJobConsumer`. Assim a `PushNotificationEndToEndTests`, única do
workers que leva um `PushNotificationConfig` pelo fio, continua exercitando a forma serializada da mensagem.

- O host continua sendo montado e iniciado como hoje, sem o `TaskJobConsumer` e sem `RabbitMqOptions`.
- O `PollUntilTerminalAsync` fica: com a chamada direta ele devolve na primeira leitura, e mantém o caso igual.
- **Diferença registrada:** com o consumidor, uma exceção escapando de `ExecuteAsync` virava nack e o teste via isso
  pelo estado da task; com a chamada direta, a exceção chega ao teste. É mais estrito, não menos.
- **Alternativa recusada:** um `TaskJobConsumer` com fila em memória. Seria uma porta nova no consumidor só para o
  teste (convenção 2).

### D6. O publisher em memória da C

`Support/InMemoryTaskJobPublisher.cs`, implementando o `ITaskJobPublisher` de produção, no padrão do
`tests/ApiConnectorsRoundTrip.Tests/Support/InMemoryIndexingPublisher.cs`, com dois modos escolhidos por caso:

- **Despachar para uma instância dada:** o job vai, pela mesma ida e volta JSON da D5, para o `ExecuteAsync` do host
  indicado (o "Target" que hoje é a instância livre que o broker escolhe). As tarefas despachadas são guardadas e
  aguardadas no fim do caso, para nenhuma execução sobreviver ao host.
- **Reter:** guarda o job e não executa. É o "Target nunca consumido" dos casos de uma instância só com 1 slot
  (`TimeoutExpires_WithoutTargetCompleting_SourceTaskDoesNotFail`,
  `DelegatedTask_CarriesSourceAgentAndSourceTask_InItsMetadata`, os dois de `MessageInstant`), que hoje dependem de o
  único slot estar ocupado pelo Source.

O publisher é compartilhado pelas duas instâncias de um caso e criado por caso, sem estado entre casos.

**Por que não muda a asserção:** a doc da classe diz que as duas instâncias são idênticas porque o broker entrega a
qualquer instância livre. Com o despacho dirigido, a instância que processa o Target fica determinada; as asserções
(texto do Target no Source, instantes iguais nos dois, linhas de métrica) não dependem de qual instância foi. A
semântica de entrega a uma instância livre (consumidores concorrentes, prefetch, slots) continua afirmada com broker
real pela `AgentDelegationConcurrencyTests` (A, fica). A doc da classe é atualizada para o estado novo (convenção:
comentário descreve só o estado atual), como os comentários que citam o RabbitMQ nas outras seis.

### D7. Nomes, pares e coleção

- A lista de casos por nome da baseline (`.trx`) é igual à do fechamento; nenhum `[Fact]`/`[Theory]` muda de nome.
- Os pares "com item"/"sem item" das 17 classes continuam com os dois lados (conferidos por nome no fechamento).
- Nenhum atributo `[Collection]` muda. As três de fora da coleção continuam fora.

### D8. O que a fatia não toca e o que registra

- **Inventário:** as 17 linhas passam a dizer o que a F1 fez ("feito na F1: …"), e a seção "Eixo do RabbitMQ" ganha a
  coluna do medido no fechamento.
- **`02`:** a entrada da fatia (baseline, guardas, série, comparação com a D4). O item em aberto do `TaskJobMessage`
  já entrou na proposta (Risks).
- **#358:** comentário com a medida das quatro classes na baseline e no fechamento, no mesmo arranjo, e a resposta à
  pergunta da issue: `ChannelContextMessage`, `ConversationHistory` e `TemporalContextMessageInstant` ainda sobem
  `IHost` completo (`Host.CreateApplicationBuilder` + `StartAsync`) depois de chamarem `ExecuteAsync` direto? A D5
  mantém o host, sem o `TaskJobConsumer`; o comentário diz o que ficou de fato, por arquivo e linha. A decisão da
  coleção continua para depois da F5.

### Árvore do que muda

```
apps/workers/tests/Buteco.Workers.Tests/
├── Support/
│   ├── WorkerPostgresFixture.cs            (novo)
│   ├── InMemoryTaskJobPublisher.cs         (novo)
│   └── WorkerInfrastructureFixture.cs      (sem mudança de superfície; talvez extração interna, D2)
├── AgentDelegationExecutionTests.cs
├── ChannelContextMessageTests.cs
├── ConversationHistoryTests.cs
├── DelegationToolNameSlugifierTests.cs
├── HistorySummarizationTests.cs
├── TemporalContextMessageInstantTests.cs
├── Agents/AgentToolNamespaceTests.cs
├── Diagnostics/NonTerminalTaskDetectorTests.cs
├── EmbeddingMetrics/EmbeddingMetricsSchemaMirrorTests.cs
├── ExecutionMetrics/ExecutionMetricsSchemaMirrorTests.cs
├── Knowledge/
│   ├── EmbeddingIndexConsistencyTests.cs
│   ├── KnowledgeIndexingConcurrencyTests.cs
│   ├── KnowledgeIndexingTests.cs
│   ├── KnowledgeIndexingZeroFragmentGuardTests.cs
│   ├── KnowledgeSchemaMirrorTests.cs
│   └── KnowledgeToolSetResolverTests.cs
└── Notifications/PushNotificationEndToEndTests.cs
docs/inventario-testes.md
02-HISTORICO_E_STATUS.md
```

Nada em `libs/`, em `apps/workers/src/` (os defeitos da D4 são temporários e revertidos pela cópia) nem em outro app.

## O que o apply mudou (06/12/2026)

Saídas completas em `~/.cache/buteco-agents/workers-sem-rabbitmq-nao-usado/` (`verificacao/`, `guardas/`, `serie/`).

**Verificação** (suíte completa da change, antes dos guardas): **493/493 APROVADA, 181,9 s, 33 contêineres** (25
Postgres + 8 RabbitMQ: as 8 classes que ficam com o broker), CPU 100 / 100. Nomes de caso iguais aos de
`353-baseline/nomes.txt` (`diff` vazio).

### Os guardas da D4

Protocolo de `~/.cache/buteco-agents/bin/f1-guarda.sh`: cópia do arquivo com `sha256`, defeito mínimo com o `git diff` no
log, rodadas filtradas, reversão pela cópia com o `sha256` conferido, rodadas filtradas de novo. CPU 100 em todas as
rodadas. `git status` de `apps/workers/src` vazio depois de cada guarda e no fim.

| Guarda | Defeito (arquivo) | Classe | Com o defeito | Revertido |
|---|---|---|---|---|
| `conc-1` | sem `ContentRevision` no `UPDATE` do `CommitAsync` (`KnowledgeIndexingService.cs:321`) | `KnowledgeIndexingConcurrency` | **3/3 reprovadas**, 2/4 casos em cada: `DocumentUpdatedDuringIndexing_DiscardsTheStaleResultEntirely`, `DocumentUpdatedDuringIndexing_StillWritesTheAttemptAndTheCalls` | 3/3 verdes |
| `conc-2` | `affected == 0` → `affected < 0` (`:330`) | `KnowledgeIndexingConcurrency` | **3/3 reprovadas**, 3/4 casos em cada: `DocumentDeletedDuringIndexing_DiscardsByZeroRowsAffected` e as duas de cima | 3/3 verdes |
| `dedupe` | `Tools` sem o `Deduplicate` (`AgentExecutionService.cs:419`) | `AgentToolNamespace` | 5/9: `ExecuteAsync_McpToolNameCollidesWithDelegationToolName_BothNamesSurviveDistinct` e as outras 4 de colisão | 9/9 |
| `resumo` | `TurnsExceed(int.MaxValue)` (`:451`) | `HistorySummarization` | 6/9, entre elas `CrossingThreshold_TriggersSummarization_AndMainCallReceivesSummaryPlusRecentTurns` | 9/9 |
| `push-envio` | `SendAsync` trocado por nada (`:582`) | `PushNotificationEndToEnd` | 7/8, entre elas `RoundTrip_TaskCompletedWithPushConfig_MetadataPersistedAndFakeReceivesExpectedPayload` | 8/8 |
| `push-fio` | `[property: JsonIgnore]` no `PushNotificationConfig` (`Messaging/TaskJobMessage.cs:9`) | `PushNotificationEndToEnd` | **7/8**, entre elas `RoundTrip_TaskCompletedWithPushConfig_…` (só a ida e volta JSON da D5 revela) | 8/8 |
| `delegacao-resultado` | `WaitForTerminalStateAsync` devolve `""` (`AgentDelegationToolSetResolver.cs:374`) | `AgentDelegationExecution` | 1/17: `RoundTrip_ToolCallDecidedByLlm_DelegatesToTarget_AndResultReachesSource` | 17/17 |
| `canal` | `ChannelContextBlockBuilder.Build(null, null)` (`:382`) | `ChannelContextMessage` | 2/7: `BothFieldsPresent_InstructionsIncludeFullChannelContextBlock`, `OnlyChannelTypePresent_…` | 7/7 |
| `sessao` | `LoadSessionAsync` cria sessão nova (`:609`) | `ConversationHistory` | 1/5: `SecondMessageInSameContext_ProcessedByDifferentWorkerInstance_IncludesFirstTurnHistory` | 5/5 |
| `instante` | `TemporalContextBlockBuilder.Build(timeProvider, null)` (`:372`) | `TemporalContextMessageInstant` | 2/7: `MessageInstantPresent_PrecedenceResolvesAgainstMessageInstant_NotProcessingInstant`, `GapAboveThreshold_IncludesGapLine_EndToEnd` | 7/7 |
| `consumidor` | o consumidor confirma sem chamar `ExecuteAsync` (`TaskJobConsumer.cs:82`) | `TaskJobConsumer` + as 8 trocadas | **`TaskJobConsumerTests` 26/26 reprovados; as 7 de gatilho e a C 62/62 verdes** (deixaram de exercitar o caminho) | 88/88 |

Nenhum verde com defeito: nenhuma classe volta à `WorkerInfrastructureFixture`.

### A conferência das 9 "não usado" (D4.1): o método mudou no apply

- **Planejado:** um teste descartável que enumerasse o `IServiceCollection`. As composições são privadas de cada classe
  (`BuildHost`, o `KnowledgeIndexingHarness`), e um teste à parte não veria o DI de fato montado.
- **Tentado e descartado:** uma sonda de carga do assembly `RabbitMQ.Client` (`ModuleInitializer`, rodada e apagada). **Não
  discrimina:** o assembly já está carregado no início do módulo de teste, porque o projeto o referencia. As 9 "uma carga"
  eram essa linha. Saída guardada em `guardas/nao-usado/`, com `NOTA-INVALIDA.txt`; não conta como prova.
- **Feito:**
  - **estático, pelo DI montado de cada classe:** `AddInfrastructure` registra só o `AppDbContext`; o harness de indexação,
    `KnowledgeToolSetResolver` e `DelegationToolNameSlugifier` registram `AppDbContext` (e logging); a
    `EmbeddingIndexConsistency`, `AppDbContext` e `EmbeddingOptions`; a `NonTerminalTaskDetector`, a infraestrutura, o
    detector e o serviço dele. Nenhum tipo de RabbitMQ, `RabbitMqOptions`, consumidor ou publisher; os espelhos de schema
    não montam DI;
  - **na rodada filtrada de cada classe:** um listener em `127.0.0.1:5672` e `[::1]:5672`, o destino do `RabbitMqOptions`
    padrão (`localhost:5672`) e o único que essas classes ainda poderiam alcançar sem o contêiner. **0 conexões nas 9**,
    log detalhado com **0 linhas** de `RabbitMQ.Client`, `BrokerUnreachableException` ou `5672`, e o RabbitMQ do compose
    parado (`Exited (0) 2 weeks ago`) antes e depois. Controle positivo: com o listener de pé, `nc -z` em IPv4 e IPv6
    registra as duas conexões (`guardas/nao-usado-escuta/controle-positivo.txt`).

### Série de fechamento (06/12/2026, 23h, alternada)

`~/.cache/buteco-agents/bin/f1-serie.sh`: change e baseline (`353-baseline`, `0807ce8`) alternadas, suíte completa, build
separado, saída completa em `serie/`. Todas com 493/493 e nomes iguais aos de `nomes.txt`.

| Rodada | Árvore | Duração | Contêineres (PG + RMQ) | CPU mín. / mediana | Veredito | Janela da coleção |
|---|---|---|---|---|---|---|
| baseline do dia (proposta) | `0807ce8` | 318,5 s | 25 + 25 | 100 / 100 | APROVADA | 272,7 s |
| change r0 (verificação, antes dos guardas) | change | 181,9 s | 25 + 8 | 100 / 100 | APROVADA | 155,5 s |
| change r1 | change | **180,8 s** | 25 + 8 | 100 / 100 | APROVADA | 155,2 s |
| baseline r1 | `0807ce8` | 297,2 s | 25 + 25 | 100 / 100 | APROVADA | 258,9 s |
| change r2 | change | **177,5 s** | 25 + 8 | 100 / 100 | APROVADA | 152,2 s |
| baseline r2 | `0807ce8` | 302,7 s | 25 + 25 | 100 / 100 | APROVADA | 262,0 s |

**As baselines desta série ficaram abaixo da faixa declarada** (314,4–318,5 s, a da #352 e a da proposta): 297,2 e
302,7 s. A faixa das baselines medidas passa a ser **297,2–318,5 s**. As três rodadas da change (177,5–181,9 s) ficam fora
dela, abaixo, com 115 s de folga: **ganho declarado**. Contra a baseline alternada imediatamente vizinha: **−116,4 s** (r1)
e **−125,2 s** (r2); mediana das três baselines do dia (302,7 s) contra a das três rodadas da change (180,8 s):
**−121,9 s**.

**Contra a D4 da #352** ([M] −35,4 s teto + [E] −30,3 s = −65,7 s): o medido é quase o dobro. Decomposição pelo `.trx`
(média das duas rodadas de cada lado), nas 14 classes da `WorkerHostCollection`, que é o caminho crítico:

| Parte | Baseline | Change | Diferença |
|---|---|---|---|
| Intervalos entre classes da coleção (subida de contêiner e host) | 123,0 s | 67,9 s | **−55,1 s** |
| Soma dos corpos das 14 classes | 137,5 s | 85,8 s | **−51,7 s** |
| (dos corpos) `HistorySummarizationTests` | 51,0 s | 5,5 s | −45,5 s |
| (dos corpos) `AgentDelegationExecutionTests` | 19,5 s | 16,1 s | −3,4 s |
| (dos corpos) `PushNotificationEndToEndTests`, `AgentToolNamespaceTests` | 7,2 s | 4,6 s | −2,6 s |
| Janela da coleção | 260,5 s | 153,7 s | −106,8 s |

- **Os intervalos (−55,1 s) são o que a D4 projetava**, abaixo dos −65,7 s, como o [M] teto previa (a medida de lá também
  aliviou duas `[MCP]` que a F1 não tocou).
- **Os corpos (−51,7 s) não estavam na D4.** Quase tudo vem da `HistorySummarizationTests` (−45,5 s), e a explicação é
  estática, pelo código antigo (`apps/workers/tests/Buteco.Workers.Tests/HistorySummarizationTests.cs` em `0807ce8`):
  - **o número de turnos:** os 9 casos rodam `RunTurnAsync` (`:852`) em laço, **229 turnos** ao todo: 9 (`:46`), 11 (`:85`),
    11 (`:150`), 40 (`:191`), 12 (`:239`), 11 + 1 depois do reinício (`:292`, `:329`), 103 (`:362`, `(200 / 2) + 3`),
    12 (`:415`) e 19 (`:493`);
  - **o custo por turno no arranjo antigo**, todo dentro do corpo do caso: `PublishJobAsync` (`:803`) abria **uma conexão
    AMQP nova** por turno (`ConnectionFactory` em `:805`, `CreateConnectionAsync` em `:813`), um **canal** (`:814`),
    **`QueueDeclareAsync`** (`:815`) e **`BasicPublishAsync`** (`:820`); depois o consumidor do host recebia a mensagem e
    só então executava, e o teste esperava por `PollUntilTerminalAsync` (`:828`), que lê o estado e dorme **200 ms**
    (`Task.Delay(200)`, `:842`) enquanto a task não é terminal. A primeira leitura vinha antes do consumidor terminar, então
    cada turno pagava ao menos um passo de 200 ms;
  - **a conta:** 229 turnos × (conexão + canal + declaração + publicação + ao menos 200 ms) ≈ 229 × 0,2 s = **~46 s**, o que
    bate com os −45,5 s medidos. Com a chamada direta, `ExecuteAsync` termina dentro do `await`, e a primeira leitura do
    `PollUntilTerminalAsync` já encontra a task terminal.
  - Os outros −6,2 s (`AgentDelegationExecution`, `PushNotificationEndToEnd`, `AgentToolNamespace`) têm o mesmo mecanismo,
    com bem menos turnos por caso. A `ConversationHistoryTests`, fora da coleção, caiu do mesmo jeito (27,2 → 9,3 s de corpos, média de duas rodadas). É
  leitura do `.trx`, não medida isolada do custo por turno.
- **As quatro classes da #358** (mesmo arranjo, fora da coleção): ver o comentário na issue; as três de gatilho ainda
  sobem `IHost` completo (D5), só sem o `TaskJobConsumer`.

## Risks / Trade-offs

- **[Um caso de gatilho dependia, sem dizer, do consumidor (ack, `stoppingToken`, ordem)]** → o guarda da D4.3 por
  classe e a suíte completa verde com os mesmos nomes; um caso que mude de resultado é premissa falsa (convenção 9) e
  para o apply se a correção afrouxar asserção.
- **[O despacho dirigido da C esconde uma corrida que o broker revelava]** → a `AgentDelegationConcurrencyTests` fica
  com broker real; a doc da classe registra a troca.
- **[Deriva das opções JSON (convenção 11)]** → o auxiliar de gatilho da D5 e o `InMemoryTaskJobPublisher` da D6
  repetem, no teste, as chamadas de produção com as opções padrão (`JsonSerializer.SerializeToUtf8Bytes(message)` no
  `RabbitMqTaskJobPublisher.PublishAsync`, `Messaging/RabbitMqTaskJobPublisher.cs:30`, e
  `JsonSerializer.Deserialize<TaskJobMessage>(…)` no `TaskJobConsumer`, `Messaging/TaskJobConsumer.cs:79`). Se produção
  passar a usar `JsonSerializerOptions` próprias, a cópia do teste deixa de ser o fio e as classes de gatilho continuam
  verdes sem exercitar a forma nova. **Mitigação:** o auxiliar e o publisher em memória levam comentário apontando as
  duas linhas de produção; e o fechamento confere (tarefa 5.1a) que nenhuma das duas passou a usar opções próprias.
- **[Acordo do `TaskJobMessage` api ↔ workers]** → pré-existente. Conferido em 06/12/2026: o
  `tests/InboxOrchestratorRoundTrip.Tests` passa pela forma real (api numa `WebApplicationFactory` publicando pelo
  `RabbitMqTaskJobPublisher` dele, RabbitMQ real, `TaskJobConsumer` do workers, push de volta ao inbox), mas nenhum
  teste afirma o acordo campo a campo. Registrado no `02`, nos itens em aberto, como "coberto só implicitamente pelo
  round-trip, sem teste de acordo (convenção 11)". A `PushNotificationEndToEndTests` serializava o record do próprio
  workers e nunca cobriu o acordo; a fatia não muda isso (D5).
- **[Ganho menor que a D4]** → o −35,4 s é teto (duas `[MCP]` entraram na medida); as três de fora da coleção não dão
  parede. A comparação no fechamento explica o desvio.
- **[CPU estrangulada]** → `suite-leves.sh` espera CPU 100 e load < 8; veredito assimétrico; rodadas alternadas.

## Migration Plan

Só testes. Reverter é voltar as 17 classes para a `WorkerInfrastructureFixture` e o `PublishJobAsync`; as duas classes
de suporte novas saem sem afetar mais nada.

## Open Questions

Nenhuma. As duas da proposta foram decididas na revisão de 06/12/2026: as 17 classes (D1) e o compilador com a
conferência de DI, log e broker para as 9 "não usado" sem `[conc]` (D4.1).

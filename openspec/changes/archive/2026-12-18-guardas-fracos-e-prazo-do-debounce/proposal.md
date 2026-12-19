**Issue:** #387 (F4c2 da #357, na trilha da #352). É a seção 3 da #381 e o comentário de 15/12/2026 lá. Vem depois da
F4a2 (#386) e antes da #393, da F4c1 (#388) e da F4d (#389). Usa os roteiros de `scripts/medicao/`.

## Why

Três casos que o inventário dá como guarda passam com o defeito que deveriam pegar. Um quarto, com o defeito, trava a
suíte em vez de reprovar. Reproduzido na `main` de hoje (`19bde81`, 18/12/2026) pelo `scripts/medicao/guarda.py`, CPU
100:

| | Caso | Defeito | Com o defeito | Revertido |
|---|---|---|---|---|
| a | `KnowledgeDocumentCatalogTests.TwoConcurrentSweeps_PublishEachRequestExactlyOnce` (api) | sai o `FOR UPDATE SKIP LOCKED` da varredura (`KnowledgeIndexingRequestDispatcher.cs:159`) | **passa** 3/3 | 3/3 verde |
| b | `TaskJobConsumerTests.StopAsync_WithTwoExecutionsInFlight_ReturnsPromptly_RequeuesBothJobs_AndReleasesBothLocks` (workers) | sai o `pg_advisory_unlock` (`ConversationContextLock.cs:135-136`) | **passa** 3/3 | 3/3 verde |
| c | `ContactSessionResolverTests.FindOrCreateSessionAsync_ConcurrentCallsSamePair_ResolveToSameContactWithoutDuplicatingContact` (inbox) | sai o `Detached` do 23505 (`ContactSessionResolver.cs:121`) | **passa** 3/3 | 3/3 verde |
| d | `DebounceSessionSerializationTests.SecondAndThirdMessages_WhileFirstIsDispatching_LeaveAsOneBatchAfterPushResolvesFirst` (inbox) | o índice `IX_pending_dispatches_SessionId` sem o filtro `"Status" = 'Pending'` | **trava**: 4 rodadas mortas no prazo de 240 s, sem resultado do caso | 3/3 verde, ~18 s |

Um guarda que passa com o defeito dá falsa segurança. Um caso que trava, sem o `--blame-hang-timeout`, para a suíte
sem dizer o que quebrou. A F4d (#389) roda as suítes completas sem ignorado, e o critério dela não tolera nenhum dos dois.

## What Changes

**Nenhum arquivo de produção muda.** Mudam só testes, o `Support/` deles, o inventário e os registros.

A saída de cada um (o porquê completo está no design, D1 a D4):

| | Saída | Por quê, em uma linha |
|---|---|---|
| a | **forçar a sobreposição**: a primeira varredura fica presa na primeira publicação, com os pedidos tomados na transação, até a segunda terminar. O caso afirma também que a segunda não publicou nada. Mesmo nome | o host da segunda instância sobe dentro do `Task.WhenAll` e, quando ela consulta, a primeira já fez commit. O `DispatchQueries_…` guarda o texto do SQL, não o comportamento de duas instâncias (o gatilho do item no `02`) |
| b | **`No Reset On Close=true`** na conexão do host do caso. A contagem continua onde está. Mesmo nome | o que solta o lock é o `DISCARD ALL` do Npgsql quando o pool do host reusa a conexão (sonda da F5, no `02`). Sem o reset, o lock não devolvido fica visível no `pg_locks`. "Contar antes do reuso" não tem ponto no teste sem mudar produção |
| c | **caso novo**, `FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName`: o Contact rival é gravado entre a leitura e o INSERT, e o caso afirma o nome exibido desta chamada | sem o detach, o INSERT repetido cai no `catch` externo, que desanexa Added e **Modified**, e o `UpdateDisplayName` do Contact vencedor se perde. É o único efeito observável, e nenhum caso o vê. Remover não se aplica: não há outro guarda |
| d | **prazo na espera**: o `ReceiveAsync` da classe passa a ter um token com prazo de 10 s, e o estouro vira `TimeoutException` com o texto da mensagem. Mesmo nome | o laço é a recursão do `ReceiveForSessionAsync` no 23505, e cada volta passa o token, que hoje é `None` |

- **Remoção:** nenhuma. A regra (só com outro caso nomeado pegando o mesmo defeito, provado pelo `guarda.py`) seria
  aplicável a a e b, mas as duas correções são pequenas e mantêm a prova de comportamento.
- **Nomes:** nenhum caso muda de nome. Entra um caso no inbox (371 → 372). O `compare-trx.py` contra a baseline mostra
  exatamente essa adição.
- **Guardas** (D5): os quatro defeitos acima, um por vez, pelo `guarda.py`, 3/3 com o defeito e 3/3 revertido, CPU
  100, sem `--blame-hang-timeout`. No d, o caso tem de **reprovar** dentro da rodada, e não ser morto.
- **`docs/inventario-testes.md`:** as linhas das quatro classes (D6).

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: dois requisitos novos. Um guarda que passa com o defeito sai por um caso que o pega
  (interleaving forçado, conexão sem reset, caso novo), e só é removido com outro caso nomeado provado no mesmo defeito.
  E uma espera de teste sobre um caminho de produção tem prazo, para que um laço vire falha nomeada.

## Impact

- **`apps/api` (testes):** `Knowledge/KnowledgeDocumentCatalogTests.IndexingDispatch.cs` e
  `Support/FakeKnowledgeIndexingJobPublisher.cs` (um gancho antes da publicação).
- **`apps/workers` (testes):** `Messaging/TaskJobConsumerConcurrencyTests.cs` e `TaskJobConsumerTests.cs` (o
  `BuildHost` aceita a connection string).
- **`apps/inbox` (testes):** `ContactSessionResolverTests.cs` (um caso e um interceptor de teste) e
  `DebounceSessionSerializationTests.cs` (o prazo do `ReceiveAsync`).
- **Infraestrutura:** nenhuma fixture muda, e nenhum contêiner a mais ou a menos.
- **Docs:** `docs/inventario-testes.md`; antes do archive, `02-HISTORICO_E_STATUS.md` (a decisão de cada um, fechando os
  três itens em aberto e o da F3) e `CHANGELOG.md`.
- **Pronto quando:** `scripts/medicao/suite.sh --ignorado-reprova` sai com código 0 no `api`, no `workers`, no `inbox` e
  em toda suíte que o `scripts/selecionar-testes.py --passos` escolher sobre o diff. A simulação de hoje escolhe também
  `rt-connectors`, `rt-crossapp`, `rt-inbox`, `scripts` e `check-docs`. Os quatro guardas estão provados, o
  `compare-trx.py` mostra só o caso novo, e o `02` tem a decisão de cada um.

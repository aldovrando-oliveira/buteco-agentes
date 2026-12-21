## Contexto

A rodada r1 da F4d (`88c763f`, 21/12/2026) reprovou em
`DebounceSweepServiceTests.InfrastructureFailure_DuringCandidateQuery_IsLoggedAndSweepRecoversNextCycle`, no primeiro
`PollUntil` (`DebounceSweepServiceTests.cs:317`, prazo de 3 s), com CPU 100 e sem assinatura de infraestrutura
(registro no `02`, "Critério de fim da trilha"). O caso cobre os dois cenários do requisito "Falha de infraestrutura
durante a consulta de candidatos do ciclo de varredura não derruba o processo" (`inbox-message-orchestration`):

1. a falha é registrada em `Error` e o processo segue;
2. o ciclo seguinte consulta e dispara normalmente.

Hoje o caso recebe a mensagem, resolve a sessão e só depois arma
`CandidateQueryInterceptor.ArmNextMatchingCommand("pending_dispatches")`. O
`ThrowOnceOnCommandTextInterceptor` lança uma `InvalidOperationException` no primeiro `ReaderExecutingAsync` cujo
`CommandText` contenha o fragmento. O `CapturingLoggerProvider` da fixture só captura a categoria
`DebounceSweepService`.

## D1. A causa, reproduzida antes de corrigir

**A instrumentação** era temporária e não entra no commit (`rascunhos/instrumentacao-repro61.diff`):

- o interceptor registra o comando que consumiu a falha e os quadros `Buteco.Inbox.` da pilha;
- o caso registra as entradas de log capturadas depois de armar, com o tipo da exceção e o da interna;
- `REPRO61_DELAY_MS` atrasa o armar, e `REPRO61_FRAGMENT` troca o fragmento.

Todas as rodadas usaram o `suite.sh filt-inbox`, só com este caso, num worktree em `88c763f` com a instrumentação, e
tiveram CPU 100 do início ao fim. As saídas estão em `~/.cache/buteco-agents/falha-forcada-consulta/repro/`.

| Rodada | Armar | Comando que consumiu a falha | Log capturado | Veredito |
|---|---|---|---|---|
| d0-1 | sem atraso | releitura do candidato (`SELECT … WHERE p."Id" = @pendingDispatchId …`), `TryDispatchAsync`, `DebounceSweepService.cs:151` | `Error`, `InvalidOperationException`, "Falha ao processar disparo do candidato…" | aprovada, mas por outro caminho |
| **d0-2** | sem atraso | **`UPDATE … pending_dispatches … RETURNING xmin`**, a reivindicação (`SaveChangesAsync`, `:171`) | **`Error`, `DbUpdateException` (interna `InvalidOperationException`)** | **reprovada: `TimeoutException` em `:317`, a assinatura da r1** |
| d0-3 | sem atraso | consulta de candidatos (`SELECT p."Id" … p."LastMessageAt" <= @cutoff …`, `:81`) | `Error`, `InvalidOperationException`, "Falha ao consultar candidatos…" | aprovada pelo caminho nomeado |
| d400-1 a 3 | 400 ms depois | consulta de candidatos | idem | aprovada **sem provar a recuperação**: o caso terminou 23 a 55 ms depois de armar, antes do tique seguinte (50 ms), e o disparo contado era de antes da falha |
| upd-1 a 3 | sem atraso, fragmento `UPDATE pending_dispatches` | a reivindicação, nas três | `Error`, `DbUpdateException` nas três | **reprovada 3/3, `TimeoutException` em `:317`** |

**O que isso prova:**

- **Quem consome a falha é a própria `DebounceSweepService`, por outro caminho que não a consulta de candidatos.** Não é
  outro serviço:
  - a `DispatchReconciliationService` roda a cada 60 s (`DispatchReconciliationOptions.Interval`), e nenhuma
    ocorrência saiu dela;
  - o `FindPendingAsync` do recebimento roda antes de o caso armar;
  - o endpoint de push não é chamado neste caso.
- **Por que a varredura chega antes do armar.** A janela de debounce da fixture é de 300 ms. Quando o arranjo
  (`CreateChannelAsync`, `ReceiveAsync`, `ResolveContextIdAsync`) passa disso, a varredura já achou o candidato e está
  no `TryDispatchAsync` quando o caso arma. Isso aconteceu no host frio, com o caso sozinho, e acontece sob a carga da
  suíte inteira, como na r1. Os passos do caminho do candidato:
  - **releitura:** sai `InvalidOperationException`, e o caso aprova por acaso;
  - **reivindicação:** o EF embrulha a exceção do comando de gravação numa `DbUpdateException`, o filtro
    `e.Exception is InvalidOperationException` do primeiro `PollUntil` não casa, e o caso estoura os 3 s.
- **A produção se comporta como o requisito manda nos três caminhos.** A exceção é capturada e registrada em `Error`, o
  processo segue e a linha volta a ser disparada no ciclo seguinte. A causa é do teste: a falha forçada não atinge a
  operação que o caso nomeia.
- **O segundo efeito é silencioso.** Com a mensagem já disparada antes do armar (d400), o segundo `PollUntil` acha esse
  disparo, e o caso aprova sem provar o cenário 2.

## D2. O interceptor atinge só a consulta de candidatos

O interceptor deixa de aceitar "qualquer comando com `pending_dispatches`". O caso arma com um predicado sobre o comando
que só a consulta de candidatos satisfaz:

- **um `SELECT` sobre `pending_dispatches` com o parâmetro `@cutoff`**, o limite da janela calculado em
  `ProcessDueDispatchesAsync`;
- **nenhum outro comando do host tem esse parâmetro:**
  - a releitura usa `@pendingDispatchId`;
  - o `FindPendingAsync` do recebimento filtra pela sessão;
  - a reconciliação filtra por `Status = 'Dispatching'`;
  - a reivindicação é um `UPDATE`.

**O modo de falha é ruidoso, nunca silencioso.** Se a consulta mudar de forma (o parâmetro renomeado, por exemplo), o
predicado deixa de casar, nenhuma falha é lançada, e o primeiro `PollUntil` reprova o caso pelo prazo, com o nome
dele.

**Decisão do dono (21/12/2026), com a D2 aprovada como está:**

- **Mudança de forma da consulta.** Se a consulta de candidatos mudar de forma, o caso reprova pelo prazo, nunca aprova
  em silêncio.
- **O aviso mais cedo é o teste de unidade do predicado.** Ele afirma, sem host nem banco, o que o predicado reconhece
  (a consulta de candidatos) e o que recusa (a releitura, a reivindicação, a consulta do recebimento e a da
  reconciliação), com os textos de SQL que o EF gerou, copiados de uma rodada real (D5). É o primeiro a reprovar se o
  predicado mudar.
- **O limite dele:** os textos são fixos, então ele não vê uma mudança na consulta de produção. Quem pega essa mudança
  é o próprio caso, pelo prazo do primeiro `PollUntil`, com o nome dele.

**Alternativa recusada:** marcar a consulta com `TagWith` em produção e casar pela tag. Seria mais estável, mas muda
`apps/inbox/src` por causa de um teste, e a causa não está lá.

## D3. Armar antes de a mensagem chegar

Com o predicado da D2, o caso pode armar **antes** do `ReceiveAsync`: a consulta do recebimento não casa mais, e o
motivo do comentário atual ("armar antes capturaria essa consulta interna do recebimento") deixa de valer. A F4c3 fez o
mesmo no caso irmão. Assim:

- **O caso não depende da janela de 300 ms.** A primeira consulta de candidatos depois do armar falha, e nenhuma
  consulta anterior ao armar pode ter achado a mensagem, porque ela ainda não existia.
- **Todo disparo observado vem depois da falha.** Um disparo exige uma consulta de candidatos bem-sucedida, e a
  primeira depois do armar é a que falha. O segundo `PollUntil` passa a provar o cenário 2 sem asserção de ordem a mais.

## D4. Os prazos

Os dois `PollUntil` continuam com 3 s e com a linha `[prazo]` da F4c3. No apply, cada um é medido de novo com a forma
nova, e o maior valor fica registrado contra os 3 s. A regra é o requisito "Asserção de relógio real tem folga medida":
folga de pelo menos 5×, e o trecho medido só com CPU 100 fica registrado assim. Se a folga não chegar a 5×, a change
para e leva a medida ao dono, sem aumentar o prazo.

## D5. O guarda

Pelo `scripts/medicao/guarda.py`, com o defeito que o caso protege:

- **g-1:** a varredura sem o `catch` da consulta de candidatos (`DebounceSweepService.ProcessDueDispatchesAsync`). A
  exceção escapa do `ExecuteAsync`, e o `BackgroundServiceExceptionBehavior` padrão para o host. O caso SHALL reprovar
  3/3 com o defeito e ficar verde 3/3 revertido, pelo `filt-inbox` só com ele.

Também entram duas provas, que não são guarda de produção:

- **Prova de que a correção remove a causa:** a instrumentação da D1 aplicada sobre a forma nova, com o fragmento da
  reivindicação. O predicado não casa com o `UPDATE`, então a falha não pode mais ser consumida pela reivindicação. Fica
  registrado o comando que consumiu em cada rodada, 3/3 na consulta de candidatos.
- **Prova do predicado:** um teste de unidade do interceptor. Um comando de `pending_dispatches` sem `@cutoff` (a
  releitura, a reivindicação) não lança, e a consulta de candidatos lança uma vez só.

## D6. Suítes e fechamento

- **O `selecionar-testes.py`** sobre os dois arquivos escolhe `check-docs`, `scripts-testes`, `Buteco.Inbox.Tests` e
  `InboxOrchestratorRoundTrip.Tests`.
- **Cada uma pelo `suite.sh --ignorado-reprova`**, com código 0. A baseline é a do worktree em `88c763f`, que é a
  `main`.
- **Nomes pelo `compare-trx.py`:** o caso mantém o nome, e entra o teste de unidade do interceptor.
- **O PR leva `Closes #61`.** Os três casos da issue ficam resolvidos:
  - `InfrastructureFailure_ProcessingOneCandidate_…`, na F4c3, com o guarda g-61;
  - `MessagesWithinWindow_…`, na F4c3, só no teste; a raiz, o `TimeProvider`, segue na #400;
  - este caso.
- **Depois do merge:** a rodada completa nova da F4d (#389).

## Árvore

```
apps/inbox/tests/Buteco.Inbox.Tests/
├── DebounceSweepServiceTests.cs                    (o caso: arma antes da mensagem, com o predicado)
└── Support/
    ├── ThrowOnceOnCommandTextInterceptor.cs        (predicado sobre o comando no lugar do fragmento)
    └── ThrowOnceOnCommandTextInterceptorTests.cs   (novo: o predicado, sem host nem banco)
```

Nada em `libs/` nem em `apps/inbox/src`.

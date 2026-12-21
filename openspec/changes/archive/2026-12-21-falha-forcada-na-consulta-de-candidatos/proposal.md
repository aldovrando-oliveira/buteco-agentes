**Issue:** #61

## Why

A rodada r1 da F4d (#389, 21/12/2026, commit `88c763f`) reprovou no `apps/inbox` com CPU 100 e sem assinatura de
infraestrutura. O caso foi
`DebounceSweepServiceTests.InfrastructureFailure_DuringCandidateQuery_IsLoggedAndSweepRecoversNextCycle`, com
`TimeoutException` no primeiro `PollUntil` (`:317`, 3 s). Pela regra da F4d, é defeito de teste ou de produção, e a
causa tem de ser corrigida com guarda antes da rodada completa nova. É o último dos três casos registrados na #61: os
outros dois foram corrigidos na F4c3 (#398).

**A causa, reproduzida antes desta proposta** (`design.md`, D1): **é do teste.** O caso arma a falha forçada **depois**
de a mensagem chegar, e para "o próximo comando que contenha `pending_dispatches`". Quando o arranjo passa da janela de
debounce de 300 ms, a varredura já achou o candidato antes de o caso armar. Aí a falha é consumida **pela própria
varredura**, mas por outro caminho: a releitura do candidato ou o `UPDATE … RETURNING xmin` da reivindicação. No
`UPDATE`, o EF embrulha a exceção numa `DbUpdateException`, o log `Error` sai com ela, e o filtro do caso
(`Exception is InvalidOperationException`) não a reconhece. A hipótese de outro serviço consumir a falha foi
descartada: a reconciliação roda a cada 60 s, e nenhuma ocorrência saiu dela.

**A produção está certa nos três caminhos:** a falha é capturada e registrada em `Error`, o processo segue e a próxima
varredura dispara. O defeito é o caso não atingir a operação que nomeia. Há ainda um segundo efeito, silencioso: quando
a mensagem já foi disparada antes de o caso armar, ele aprova sem provar a recuperação.

## What Changes

- **Só teste.** Nenhuma mudança em `apps/inbox/src`.
- **O interceptor atinge só a consulta de candidatos da varredura**, reconhecida pelo comando e não por "qualquer
  comando com `pending_dispatches`". Nem a releitura, nem a reivindicação, nem a consulta do recebimento, nem a
  reconciliação podem consumir a falha.
- **O caso arma a falha antes de a mensagem chegar**, como a F4c3 fez no caso irmão. Assim, ele deixa de depender da
  janela de 300 ms, e todo disparo observado vem depois da falha, o que prova a recuperação.
- **O guarda (convenção 15)**, pelo `scripts/medicao/guarda.py`: com a varredura sem o `catch` da consulta de
  candidatos, o caso reprova 3/3; revertido, fica 3/3 verde.
- **Fecha a #61.** Os três casos registrados nela ficam resolvidos: os dois da F4c3 e este.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: um requisito novo, "Falha forçada atinge só a operação que o caso nomeia".

## Impact

- `apps/inbox/tests/Buteco.Inbox.Tests/DebounceSweepServiceTests.cs` e
  `apps/inbox/tests/Buteco.Inbox.Tests/Support/ThrowOnceOnCommandTextInterceptor.cs`.
- **Suítes, pelo `selecionar-testes.py`:** `Buteco.Inbox.Tests`, `InboxOrchestratorRoundTrip.Tests`, os testes de
  `scripts/` e o `check-docs.py`. Todas pelo `suite.sh --ignorado-reprova`, com código 0.
- **Depois do merge:** a rodada completa nova da F4d (#389), sobre a `main` corrigida.

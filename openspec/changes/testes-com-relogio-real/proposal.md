## Why

Na F4d (#389), toda reprovação conta, com qualquer CPU. Este Mac roda com frequência com `CPU_Speed_Limit` de 23 a 40.
Uma asserção que mede o relógio real com pouca folga reprova aí sem defeito no código.

Em dezembro, três casos já reprovaram assim:
- a `FederatedProviderHangingTests` levou 13,08 s contra o máximo de 13 s, com CPU 32 (fechamento da F4c1);
- a #371 (`IssuerKeysRefreshServiceTests`) reprovou duas vezes, com CPU 100;
- sete casos do `apps/frontend`, entre eles o da #226, estouraram o `testTimeout` de 15 s, com CPU 27 a 32.

Os outros prazos não tinham sido levantados. A #398 pede o levantamento inteiro, e esta change o faz antes da F4d.

## What Changes

- **O levantamento** (`levantamento.md` nesta change) cobre 188 linhas .NET, 36 arquivos do frontend e os prazos da
  suíte inteira. Para cada um, registra o limite, o maior tempo medido nas saídas guardadas de 01/12/2026 em diante, a
  CPU dessa medida e a folga. Os grupos e a regra estão no design (D1).
  - **A:** entram com correção e guarda o A1, o A2 (a #371 e o gêmeo dela no connectors) e o A3 (o prazo do frontend,
    com a #226).
  - **B:** 44 linhas, mais os prazos `asyncUtilTimeout` e `hookTimeout` do frontend, são medidas no apply com linha
    `[prazo]`. Entram se a folga medida ficar abaixo de 5× com CPU baixa.
  - **C:** 40 ficam registradas, porque o máximo só foi medido com CPU 100.
  - **D:** 101 ficam fora, cada uma com o motivo.
- **A1, `FederatedProviderHangingTests` (`apps/api`):** o teto da faixa sai de 13 s para um valor medido. Ele fica bem
  abaixo dos 100 s do padrão do `HttpClient` e bem acima do que a CPU estrangulada produz (D2). O guarda tira o prazo
  explícito do início (`FederatedChallenge.cs:55`), e o caso reprova.
- **A2, #371, `IssuerKeysRefreshServiceTests` (`apps/inbox`, e o gêmeo idêntico no `apps/connectors`):** a causa é
  provada por reprodução. O teste só avança o `FakeTimeProvider` depois que o serviço registrou o timer seguinte. O
  serviço não muda, e a asserção de que nenhuma chamada sai antes da hora fica (D3).
- **A3, o `testTimeout` de 15 s do `apps/frontend`, com a #226:** os casos mais caros encurtam pela causa medida. O
  prazo da suíte passa a sair de medida (D4). A extensão disso é decisão do dono (Open Questions).
- **B:** linhas `[prazo]` nos trechos do grupo B, as rodadas de medida e a decisão de cada um pela regra do D1 (D5).
  - O B5, a parada do inbox dentro dos 10 s do compose, tem um limite que é requisito de produção. Se a folga medida
    for curta, a change para e pede decisão.
- **Sem mudança de produção.** Só os guardas mexem em produção, durante a rodada, com a restauração pelo `guarda.py`.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: requisito novo, "Asserção de relógio real tem folga medida".

## Impact

- **`apps/api` (testes):** `Identity/Federated/FederatedProviderUnreachableTests.cs`, e os arquivos do grupo B do `api`
  que a medida puser na change.
- **`apps/inbox` e `apps/connectors` (testes):** `IssuerKeysRetrieverTests.cs` nos dois, e os do grupo B do inbox.
- **`apps/frontend` (testes):** `vite.config.ts`, `src/test/setup.ts`, e os arquivos de teste do A3 pela decisão do dono.
- **Sem produção:** nenhum arquivo de produção nem de `libs/`, nenhuma fixture nova.
- **Docs:** `docs/inventario-testes.md`, se algum caso mudar de nome. Antes do archive, o `02-HISTORICO_E_STATUS.md` e o
  `CHANGELOG.md`.
- **Máquina:** as rodadas de medida do grupo B são 5 do `api`, do `inbox` e do `frontend`, ~1 h, uma suíte por vez.
- **Pronto quando:**
  - a `FederatedProviderHangingTests` e a #371 estão corrigidas pela causa, com o guarda de cada uma provado pelo
    `guarda.py`;
  - a #226 está corrigida pela causa, com guarda, ou o design registra por que não entrou;
  - o levantamento está no design e no `levantamento.md`, com o maior tempo medido, a CPU e o limite de cada asserção e
    de cada prazo de suíte. As de folga curta foram corrigidas, e as outras estão registradas com o motivo;
  - as suítes tocadas e as que o seletor escolher passam pelo `suite.sh --ignorado-reprova` com código 0;
  - o `02` está atualizado;
  - o PR leva `Closes #398` e `Closes #371`, e `Closes #226` se ela entrar.

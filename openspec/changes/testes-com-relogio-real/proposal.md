## Why

Na F4d (#389), toda reprovação conta, com qualquer CPU. Este Mac roda com frequência com `CPU_Speed_Limit` de 23 a 40.
Uma asserção que mede o relógio real com pouca folga reprova aí sem defeito no código.

Nas suítes .NET, dois casos já reprovaram assim em dezembro:
- a `FederatedProviderHangingTests` levou 13,08 s contra o máximo de 13 s, com CPU 32 (fechamento da F4c1);
- a #371 (`IssuerKeysRefreshServiceTests`) reprovou duas vezes, com CPU 100.

Os outros prazos não tinham sido levantados. A #398 pede o levantamento inteiro, e esta change o faz antes da F4d.

**O frontend saiu desta change** por decisão do dono (19/12/2026). O `testTimeout`, o `asyncUtilTimeout`, os arquivos
mais lentos e a #226 foram para a F4c4 (#399). O levantamento do frontend fica registrado no `levantamento.md` como
ponto de partida dela.

## What Changes

- **O levantamento** (`levantamento.md` nesta change) cobre 188 linhas .NET e os prazos de suíte do .NET. Para cada
  um, registra o limite, o maior tempo medido nas saídas guardadas de 01/12/2026 em diante, a CPU dessa medida e a
  folga. Os grupos e a regra estão no design (D1).
  - **A:** entram com correção e guarda o A1 e o A2 (a #371 e a cópia dela no connectors).
  - **B:** 44 linhas, medidas no apply com linha `[prazo]`.
  - **C:** 40 ficam registradas, porque o máximo só foi medido com CPU 100.
  - **D:** 101 ficam fora, cada uma com o motivo.
- **A1, `FederatedProviderHangingTests` (`apps/api`):** o teto da faixa sai de 13 s para um valor medido. Ele fica bem
  abaixo dos 100 s do padrão do `HttpClient` e bem acima do que a CPU estrangulada produz (D2). O guarda tira o prazo
  explícito do início (`FederatedChallenge.cs:55`), e o caso reprova.
- **A2, #371, `IssuerKeysRefreshServiceTests` (`apps/inbox`, e a cópia idêntica no `apps/connectors`):** a causa é
  provada por reprodução antes da correção. O teste só avança o `FakeTimeProvider` depois que o serviço registrou o
  timer seguinte. O serviço não muda, e a asserção de que nenhuma chamada sai antes da hora fica (D3).
- **B:** linhas `[prazo]` nos trechos, as medidas e a decisão de cada um pela regra do D1 (D4).
  - **A folga com CPU baixa é medida, não suposta.** Contam as rodadas do apply em que a CPU cair e o máximo das saídas
    guardadas. Uma linha medida só com CPU 100 fica registrada assim, sem ser dada como segura para a F4d.
  - **O teto da parada do inbox** é a carência de 10 s do compose, um requisito de produção. Se a folga medida for
    curta, a change para e leva a decisão ao dono.
- **Sem mudança de produção.** Só os guardas mexem em produção, durante a rodada, com a restauração pelo `guarda.py`.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: requisito novo, "Asserção de relógio real tem folga medida".

## Impact

- **`apps/api` (testes):** `Identity/Federated/FederatedProviderUnreachableTests.cs`, e os arquivos do grupo B do `api`
  (a linha `[prazo]`, e a correção dos que a medida puser no A).
- **`apps/inbox` e `apps/connectors` (testes):** `IssuerKeysRetrieverTests.cs` nos dois, e os do grupo B do inbox.
- **Sem produção:** nenhum arquivo de produção nem de `libs/`, nenhuma fixture nova.
- **Docs:** `docs/inventario-testes.md`, se algum caso mudar de nome. Antes do archive, o `02-HISTORICO_E_STATUS.md` e o
  `CHANGELOG.md`.
- **Máquina:** a baseline, os guardas e o fechamento, uma suíte por vez.
- **Pronto quando:**
  - a `FederatedProviderHangingTests` e a #371 estão corrigidas pela causa, com o guarda de cada uma provado pelo
    `guarda.py`;
  - o levantamento do .NET está no design e no `levantamento.md`, com o maior tempo medido, a CPU e o limite de cada
    asserção e de cada prazo de suíte. As de folga curta medida com CPU baixa foram corrigidas, e as outras estão
    registradas com o motivo e com a CPU em que foram medidas;
  - as suítes tocadas e as que o seletor escolher passam pelo `suite.sh --ignorado-reprova` com código 0;
  - o `02` está atualizado;
  - o PR leva `Closes #398` e `Closes #371`.

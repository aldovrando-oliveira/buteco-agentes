**Issue:** #356 (F3 da #352). **Entra junto:** a parte da #370 que é do servidor compartilhado.

## Why

Hoje, no `apps/inbox` e em dois projetos de `tests/`, cada classe (no `CrossAppTaskStoreCompatibility`, cada **teste**)
sobe o próprio Postgres. Na baseline de orientação de 14/12/2026, sobre `89cf527`, foram 27 contêineres numa rodada do
inbox. As contagens dos `tests/` estão no design, em Context. A F2 (#354) criou o `tests/Shared/SharedPostgresServer.cs`, e
a F5 (#355) o vinculou ao workers. A F3 é a fatia seguinte na ordem F1 → F2 → F5 → **F3** → F4, com o inbox e os dois
`tests/` como terceiro, quarto e quinto consumidores.

A F5 viu de novo o que a #370 registra: o contêiner do servidor compartilhado fica de pé quando o `ProcessExit` não
termina. Isso aconteceu numa rodada normal, sem processo morto à força. Com mais três projetos no servidor
compartilhado, os órfãos se multiplicam, e a limpeza à mão deixa de bastar. Por decisão do dono (14/12/2026), a
correção entra nesta fatia.

## What Changes

Só testes do `apps/inbox` e de `tests/`, o arquivo vinculado, `scripts/` e docs. **Nenhum arquivo de produção
muda.** Os defeitos da prova são temporários e voltam pela cópia com `sha256`. Nenhum caso sai, muda de nome ou muda
de asserção.

- **`apps/inbox`, as 24 instâncias de fixture por classe ou coleção, mais as 3 da `FixtureIssuerKeysWaitTests`, todas no banco do template:**
  - as 4 fixtures (`InboxFactoryFixture`, `OrchestrationFactoryFixture`, `ReconciliationFactoryFixture` e
    `PostgresOnlyFixture`) pedem banco ao servidor do processo, com a imagem `postgres:18`;
  - o template é migrado pelo `AppDbContext` do próprio inbox;
  - a `FixtureIssuerKeysWaitTests`, que instancia as três fixtures de host, passa de 3 contêineres a 3 bancos. A
    extração dela continua na F4;
  - **a superfície fica igual.** `fixture.Postgres.GetConnectionString()` continua compilando, por um
    `Support/ClassDatabase.cs` do inbox (o molde do workers), e o `ConnectionString` da `ReconciliationFactoryFixture`
    também;
  - **nenhuma classe do inbox é `[vazio]`**, e nenhuma fica em contêiner próprio (design, D1 e D2).
- **`tests/CrossAppTaskStoreCompatibility`, `[vazio]`:** um servidor por assembly e **banco vazio por teste**. As 6
  classes continuam migrando as migrations reais do api a partir do zero, em cada teste.
- **`tests/ApiConnectorsRoundTrip`, `[vazio]`:** um servidor por assembly e **banco vazio por classe**. A `RoundTripFixture`
  continua migrando o api do zero, por classe.
- **`tests/InboxOrchestratorRoundTrip` fica fora**, como a #352 decidiu, e é o controle da série. A razão registrada
  na #352 vale para dividir a fixture, e não para dividir só o servidor. A pergunta fica em aberto para o dono (design,
  Open Questions).
- **#370, servidor compartilhado órfão:** o `SharedPostgresServer.cs` **muda**. Antes de subir o próprio servidor, ele
  remove os contêineres com o rótulo `buteco.tests.shared-postgres` cujo processo dono, nesta máquina, não existe
  mais. Cada contêiner novo passa a levar no rótulo o processo dono: PID, instante de início e máquina. Dois processos
  vivos ao mesmo tempo não removem o servidor um do outro (design, D3).
  - **É mudança no arquivo vinculado**, e o pedido dizia "entra por vínculo". O motivo está no design (D3): a correção
    precisa valer para todos os consumidores, e cinco cópias derivariam (D13 da #352). Por isso o `apps/api` e o
    `apps/workers` também rodam a suíte completa no fechamento.
- **Prova pela convenção 15:**
  - **As 4 `[conc]` do inbox,** com 6 defeitos: cada defeito sozinho, a classe filtrada em 3 rodadas válidas com
    CPU 100, e a discriminação na baseline quando um defeito não reprovar 3/3 (design, D4);
  - **a regra `[vazio]`,** com um defeito que leva o template a uma classe de acordo (design, D2);
  - **a limpeza de órfãos,** com o teste da limpeza reprovando sem ela (design, D3).
- **A varredura do estado do servidor** nos projetos da fatia e no código que eles sobem (inbox, api, workers e
  connectors), com o filtro pelo próprio banco. Na proposta ela não achou nenhuma consulta ao servidor nos testes da
  fatia (design, D5).
- **Vínculo nos 3 `.csproj`, e o seletor:** a regra 9 não muda. O teste do seletor passa a afirmar o conjunto exato
  `{api, workers, inbox, CrossApp, ApiConnectorsRoundTrip}` e o `assertNotIn` do `InboxOrchestratorRoundTrip.Tests` e do
  `Buteco.Connectors.Tests` (design, D6).
- **`max_connections`** pelo pico medido em cada um dos três projetos, preferindo o padrão da imagem (design, D7).
- **Docs:** `docs/inventario-testes.md` (destino das classes), `docs/development.md` (o inbox e os `tests/` no
  servidor compartilhado, a limpeza de órfãos, a regra 9 com cinco projetos), `02-HISTORICO_E_STATUS.md` (a entrada
  da fatia e a série) e comentário na #370.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`:
  - **Requisito novo:** o servidor compartilhado deixado por um processo que terminou é removido no início do
    processo seguinte, sem tocar no de um processo vivo.
  - **"Fechamento da fatia mede contra a baseline":** passa a exigir as suítes da fatia verdes e com zero ignorados no
    fechamento, com os ignorados e as falhas registrados por suíte na baseline. É o critério do dono para a trilha
    (02, "Critério de fim da trilha", e a #381).

## Impact

- **`apps/inbox` (só testes):**
  - mudam `Support/InboxFactoryFixture.cs`, `Support/OrchestrationFactoryFixture.cs`,
    `Support/ReconciliationFactoryFixture.cs`, `Support/PostgresOnlyFixture.cs` e `Buteco.Inbox.Tests.csproj`;
  - entram `Support/InboxSharedPostgres.cs`, `Support/ClassDatabase.cs` e `InboxSharedPostgresTests.cs`.
- **`tests/`:**
  - **CrossApp:** as 6 classes trocam o `PostgreSqlBuilder` próprio pelo banco vazio do servidor, e entram o
    `Support/CrossAppSharedPostgres.cs` e o vínculo no `.csproj`;
  - **ApiConnectorsRoundTrip:** mudam a `Support/RoundTripFixture.cs` e o `.csproj`;
  - **InboxOrchestratorRoundTrip:** nada muda.
- **`tests/Shared/SharedPostgresServer.cs`:** a limpeza de órfãos e o rótulo do dono (D3). Entram na verificação as
  suítes do api e do workers, que o vinculam.
- **`scripts/`:** `tests/test_selecionar_testes.py`, `tests/selecao-esperada.md`. O `selecionar-testes.py` não muda.
- **Produção:** nada muda. **`libs/`:** nada muda.
- **Máquina de medição:** o Mac, com a VM do Podman, como a F2 e a F5. Antes de cada rodada, a VM fica sem
  contêiner e sem compose, e a memória livre fica registrada (design, D8).
- **Ganho esperado, [E] da D4 da #352:** inbox −5 a −10 s; `tests/` −5 a −10 s. A comparação vale só pela série
  alternada do fechamento (design, D8).
- **"Pronto quando":** as quatro suítes da fatia (inbox, CrossApp, ApiConnectorsRoundTrip e o controle
  InboxOrchestratorRoundTrip) 100% verdes e com zero ignorados. As suítes do api e do workers também, pela mudança no
  arquivo vinculado.

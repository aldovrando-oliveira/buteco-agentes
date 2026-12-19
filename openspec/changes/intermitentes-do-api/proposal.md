**Issue:** #388 (F4c1 da #357, na trilha da #352). É a seção 2 da #381, e o PR fecha também a #232. Vem depois da F4c2
(#387) e da #393, e antes da F4d (#389). Usa os roteiros de `scripts/medicao/`, com o limite por suíte da #393.

## Why

Duas falhas do `apps/api` continuam registradas no `02` sem causa ("Duas falhas da baseline do `apps/api` da F2"). A F4d
(#389) roda as suítes completas exigindo zero falhas, e não tem como distinguir uma intermitente conhecida de um defeito
novo.

**`KnowledgeBaseIndexingSummaryTests.SummaryQuery_CostDoesNotGrowWithNumberOfBases` (#232).** A causa foi provada antes
da proposta (design, D1):
- **Quem emite:** o aquecimento do emissor (`IdentityKeyRotationService`) sincroniza o catálogo de clientes
  (`IIdentityClientCatalog.SyncAsync`) e roda o bootstrap do primeiro Admin, em segundo plano, logo depois da subida do
  host da classe. São cerca de 25 comandos EF, sem `HttpContext`.
- **Onde cai:** o `EmittedSqlCapture` é um `ILoggerProvider` do host inteiro, e conta todo `Executed DbCommand` entre o
  `Clear()` e o fim da ação.
- **Quando cai:** o caso é sempre o 7º da classe, 2,5 a 3,5 s depois do 1º caso. Com a CPU cheia, o aquecimento termina
  0,9 s antes da 1ª captura. Com a CPU estrangulada, ele se estende até a janela.
- **A reprodução:** o catálogo real, disparado dentro da 1ª ou da 2ª captura, reprova o caso 6 em 6. Saem as duas
  formas registradas: `Expected: 6/7, Actual: 2` e `Expected: 2, Actual: 3`, esta idêntica à da b1 da #354.
- **Produção:** o defeito é da captura, não de produção. O aquecimento em segundo plano é o comportamento especificado.

**`TwoFactorRequiredRenewalTests`** (b3 da #354, `Received unknown response H for SSLRequest`):
- **Quando:** a falha foi antes da F2, quando cada classe tinha o próprio Postgres, na abertura da primeira conexão
  (`ApiFactoryFixture.MigrateAsync`). Na mesma janela estavam vivos dois `rabbitmq:4.3-management`, cujo painel responde
  HTTP, e um Postgres foi criado 26 ms antes do primeiro deles.
- **Hoje:** depois da F2, a classe usa o servidor compartilhado do processo. Ele tem uma porta só, fixada no início, e
  um desvio dessa porta derrubaria todas as classes, não dois casos. A hipótese não se aplica mais a esta classe.
- **O que fica:** não há causa corrigível nela, e fica a saída por rodadas (design, D5 e D6).

## What Changes

**Nenhum arquivo de produção muda.** Mudam só o `Support/` dos testes do `apps/api`, um arquivo de teste novo, o
inventário e os registros.

- **`EmittedSqlCapture` (apps/api, testes):** conta só os comandos da ação medida. Entra o comando emitido no fluxo da
  própria ação, marcado por um `AsyncLocal` aberto no `CaptureAsync`, ou o emitido dentro de uma requisição HTTP. Sai
  o comando de serviço em segundo plano, que não tem nem a marca nem `HttpContext` (D2).
  - **Chamada direta:** as capturas que medem serviço sem requisição, como a limpeza de tokens e a varredura de
    indexação, continuam vendo os comandos da chamada.
  - **Os 23 arquivos de teste que usam a captura** (30 chamadas) não mudam de código. Todas medem requisição HTTP ou chamada direta no fluxo do teste.
- **Caso novo de guarda (apps/api, testes):** `EmittedSqlCaptureTests`, com dois casos (D3).
  - **O comando de fundo:** o catálogo real do aquecimento roda dentro da janela, num fluxo sem contexto de execução,
    como um serviço hospedado. A captura conta só os 2 comandos da requisição.
  - **O par:** um comando no fluxo da própria ação, sem requisição, continua contado.
- **Guarda pela convenção 15 (D4):** a captura antiga, a do host inteiro, reprova o caso novo 3/3, e a nova aprova 3/3.
  Prova pelo `guarda.py`, com CPU 100.
- **`TwoFactorRequiredRenewalTests`:** nenhuma mudança de código. A classe fecha por 30 rodadas completas seguidas do
  `api` com os dois casos verdes, com qualquer CPU e a CPU de cada rodada registrada (D6):
  - **as guardadas:** as 18 rodadas da trilha desde o merge da F2 (`e28abb9`);
  - **as que faltam:** as 12 restantes, pelo `serie.py` sobre a árvore da change, depois do commit do apply.

  Só uma reprovação da própria classe zera a contagem e reabre a busca da causa. A reprovação de outro caso vai para a
  issue dele e vira achado para a F4d (#389).
- **`docs/inventario-testes.md`:** a linha da classe nova.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: um requisito novo, "Captura do SQL emitido conta só a ação medida". A captura de comandos de
  um teste não conta o que os serviços em segundo plano do mesmo host executam na janela. Um comando de fundo forçado
  dentro da janela é o guarda.

## Impact

- **`apps/api` (testes):** `Support/EmittedSqlCapture.cs` e um arquivo novo, `EmittedSqlCaptureTests.cs`, na raiz do
  projeto de teste, ao lado da `SharedPostgresServerTests.cs` (D3). A `ApiFactoryFixture` não muda.
- **Infraestrutura:** nenhuma fixture muda, e nenhum contêiner a mais ou a menos. O `api` ganha 2 casos (2644 → 2646),
  e o `compare-trx.py` contra a baseline mostra exatamente essa adição.
- **Docs:** `docs/inventario-testes.md`. Antes do archive, o `02-HISTORICO_E_STATUS.md` fecha o item "Duas falhas da
  baseline do `apps/api` da F2", com a causa de uma e as 30 rodadas da outra, e o `CHANGELOG.md` registra a mudança.
- **Máquina:** as 12 rodadas que faltam do `api` levam de 1,5 a 3 h (D6), protegidas pelo limite de 13680 s por rodada.
- **Pronto quando:**
  - as duas fecharam: a `SummaryQuery` pela causa, com o guarda provado, e a `TwoFactor` pelas 30 rodadas registradas;
  - `scripts/medicao/suite.sh --ignorado-reprova` sai com código 0 no `api` e em toda suíte que o
    `scripts/selecionar-testes.py --passos` escolher sobre o diff (a simulação de hoje escolhe também `rt-connectors`,
    `rt-crossapp`, `rt-inbox`, `scripts` e `check-docs`);
  - o `02` está atualizado;
  - o PR leva `Closes #388` e `Closes #232`.

**Issue:** #386 (F4a2 da #357, na trilha da #352). É a quarta change da F4, depois da F4-0 (#383), da F4b (#384) e da
F4a1 (#385), e usa os roteiros de `scripts/medicao/`.

## Why

Três classes do `apps/inbox` testam lógica pura e mesmo assim criam banco: um token inválido numa rota anônima, as
checagens de boot do issuer e a espera das chaves nas fixtures. O mesmo acontece com um caso de
`tests/CrossAppTaskStoreCompatibility`, que compara duas constantes `SeedSql`. O teste esconde o que afirma: a asserção
parece depender do banco, e não depende.

**O ganho de tempo não é promessa** (decisão do dono, comentário de 15/12/2026 na #357, a mesma regra da F4a1). Depois
da F3 (#356), as classes do inbox e o `rt-crossapp` já usam um servidor compartilhado só: a baseline tem **um** contêiner
em cada suíte. O que a extração tira são cópias do banco do template, não contêineres. Por isso esta change não tem série
de duração, e o "Pronto quando" não fala de tempo.

## What Changes

**Nenhum arquivo de produção muda.** Mudam só testes do `apps/inbox`, o `Support/` deles, uma classe de
`tests/CrossAppTaskStoreCompatibility.Tests`, o inventário e os registros.

O destino de cada classe da #386 (o porquê de cada uma está no design, D1 a D4):

| Classe ou caso | Hoje | Vai para | Por quê, em uma linha |
|---|---|---|---|
| `IssuerTokenSchemeSelectionTests` | `PostgresOnlyFixture` (banco do template) e `IssuerTokenFactory` | **host real sem banco** | o `GET /health` não toca o banco (`Program.cs:20` e `:148`, sem check), e os dois serviços de fundo capturam a falha de banco |
| `IssuerTokenStartupValidationTests` | `PostgresOnlyFixture` | **sem fixture**; o caso de log usa o host real sem banco | quatro dos cinco casos nunca usaram o banco. O quinto, `WithIssuer_BootLogsTheCheckedConfiguration`, **sai com prova** (D2) |
| `FixtureIssuerKeysWaitTests` | as três fixtures reais, um banco do template por caso (3) | **as três fixtures sem banco**, por uma opção de teste ao lado da `IssuerKeysWait` que já existe | o caso afirma a espera das chaves no `InitializeAsync`, que vem depois do banco e não depende dele |
| `EnabledLlmModelsCrossAppCompatibilityTests.TheMirrorMigration_HasTheSameSeedAsTheApiOne` | a classe tem `IAsyncLifetime`: cria um banco vazio e migra o api do zero antes de **cada** caso, inclusive este | **a classe deixa de ter `IAsyncLifetime`**; o caso de banco cria o próprio banco | compara duas constantes. Mover o caso de classe mudaria o nome (D4) |

**As classes de mesmo nome no `apps/connectors`** (`IssuerTokenSchemeSelectionTests` e
`IssuerTokenStartupValidationTests`) **ficam fora** (texto da #386).

## Dois desvios do texto da #386, para decisão do dono

1. **O caso do espelho não vai para outra classe.** A #386 diz que ele "vai para uma classe sem banco". O nome no
   `.trx` é `Namespace.Classe.Método`. Mudar de classe muda o nome, e o critério é "os mesmos nomes da baseline". A
   proposta tira o banco **da classe**: sai o `IAsyncLifetime`, e o `WorkersReads_APairFromTheSeed_AndAPairWrittenByTheApi`
   cria e descarta o próprio banco vazio dentro do caso. O caso do espelho passa a rodar numa classe sem banco, com o
   nome de hoje (D4).
2. **O guarda da `FixtureIssuerKeysWaitTests` é um defeito em código de teste.** O que essa classe protege é a espera
   das chaves no `InitializeAsync` das fixtures (`Support/`). O defeito da D5 da #357 ("o que a asserção protege") cai
   ali, e não em produção (D5, g3). Para sair do banco, as três fixtures ganham uma opção de teste (D3). Quando ela não
   é ligada, nenhuma linha do caminho de hoje muda. Por isso a proposta não repete os guardas das `[conc]` dessas
   fixtures (D3, com o motivo). A alternativa é a classe ficar como está, com 3 cópias do template por rodada.

## O que muda também

- **`IssuerTokenFactory`** (`Support/`): passa a receber a connection string. O construtor de hoje, com a
  `PostgresOnlyFixture`, continua e repassa a do banco da classe. A `IssuerTokenValidationTests` e a
  `IssuerKeysLifecycleTests` não mudam (D1).
- **Um endereço que recusa conexão** em `Support/`, `NoDatabase.ConnectionString` (`Host=127.0.0.1;Port=1`). É o banco
  do host sem banco: recusa na hora, sem DNS e sem rede. Não é dublê, porque nenhum dado passa por ele (D1).
- **Guarda por classe extraída** (D5): um defeito por classe, 4 ao todo, com arquivo, linha e caso que reprova, pelo
  `scripts/medicao/guarda.py`, 3/3 com o defeito e 3/3 revertido, CPU 100.
- **Nomes de caso** iguais aos da baseline, pelo `compare-trx.py` e pelo `nomes.txt` (14 resultados desta fatia, de 398).
- **`docs/inventario-testes.md`:** as linhas das 4 classes, a da F4a2 na tabela de destino e a contagem do inbox (D7).
- **Fora:** a `TokenEntryStorageHandlerTests` do `apps/api` (os dois `using` sem uso do comentário na #386). Esta change
  não mexe no `apps/api`, e o registro continua na #386 para a próxima mudança no arquivo.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: o requisito "Lógica pura não sobe host nem banco próprio" ganha dois cenários: o host real
  com um endereço que recusa conexão, quando nenhum caminho da asserção toca o banco; e a classe que perde o ciclo de
  vida do banco, com o caso de banco criando o próprio, quando mover o caso mudaria o nome.

## Impact

- **`apps/inbox` (testes):** as 3 classes, a `IssuerTokenFactory`, as três fixtures (a opção nova) e o
  `NoDatabase`. Nenhuma fixture nova.
- **`tests/CrossAppTaskStoreCompatibility.Tests`:** a `EnabledLlmModelsCrossAppCompatibilityTests`.
- **Cópias de banco por rodada** (leitura do código, não promessa de tempo): no inbox, 5 cópias do template a menos (1
  da `IssuerTokenSchemeSelection`, 1 da `IssuerTokenStartupValidation` e 3 da `FixtureIssuerKeysWait`); no
  `rt-crossapp`, 1 banco vazio migrado do zero a menos. Os contêineres não mudam: um por suíte, antes e depois.
- **Docs:** `docs/inventario-testes.md`; no archive, `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`.
- **Pronto quando:** `scripts/medicao/suite.sh --ignorado-reprova` sai com código 0 (zero reprovados, zero ignorados)
  no `inbox`, no `rt-crossapp` e em toda suíte que o `scripts/selecionar-testes.py --passos` escolher sobre o diff. A
  simulação de hoje escolhe também o `rt-inbox` (`InboxOrchestratorRoundTrip`), o `scripts` e o `check-docs`. Cada
  classe extraída tem o guarda registrado, os nomes são os da baseline e o inventário está atualizado.

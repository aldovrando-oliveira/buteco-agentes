## Contexto

A F4d (#389) é a rodada completa que fecha a trilha da #352. Este design foi escrito **antes de largar a rodada**
(21/12/2026) e não muda depois de ver o resultado. O resultado vai para a seção "Resultado", acrescentada depois, sem
tocar nas seções de antes.

## D1. O commit da rodada

- **`88c763f9dda46fbc37d015c092a82b3c3d7ab287`**, o merge do PR #403 (F4c4, #399), `main` em 21/12/2026 11:31 -0300.
  A `main` fica parada durante a rodada (o dono segura os merges).
- **Worktree da rodada:** `.claude/worktrees/389-rodada`, destacado (`git worktree add --detach`) nesse commit, com zero
  arquivo alterado. O único preparo foi o `npm ci` em `apps/frontend` (o `node_modules` é ignorado pelo git; o passo
  `frontend` o exige). O worktree não é editado durante a rodada; o condutor registra o número de arquivos alterados no
  início e no fim.
- **Branch `test/389-rodada-completa`**, no mesmo commit, só para os registros (este design e o `02`), num worktree à
  parte (`.claude/worktrees/rodada-completa`).

## D2. O ambiente antes de largar (21/12/2026 11:34 -0300)

Registrado em `~/.cache/buteco-agents/rodada-completa/pre/ambiente.txt`:

- **VM:** `podman-machine-default`, applehv, 6 CPUs e 6 GiB, Podman 5.8.3. `podman ps -a` vazio. Nenhum processo de
  compose, `dotnet test`, Vitest ou `suite.sh` no Mac; o lock das suítes livre.
- **Compose:** nenhum contêiner. Os cinco pods do `podman pod ps` (`pod_buteco-agents`, `pod_envfile` e três de outros
  projetos) estão em `Created`, com 0 contêiner: são restos de `podman-compose` antigos, sem nada rodando. Ficam como
  estão.
- **Memória livre da VM (`free -m`):** total 5909, usada 947, livre 3571, disponível 4962 MiB, sem swap.
- **Mac:** 16 GiB, load 3,56/2,17/1,51, `CPU_Speed_Limit` 100. Relógio da VM igual ao do Mac (o `suite.sh` o acerta
  antes de cada passo).
- **Ferramentas:** .NET SDK 10.0.301, Node v26.3.1.
- **`scripts/medicao/ignorados.sh`** no commit da rodada: código 0, saída vazia (`pre/ignorados.txt`).

## D3. As 12 suítes e a ordem

A ordem é a do `README.md` de `scripts/medicao/` e do `suite.sh`:

| # | Passo | Suíte |
|---|---|---|
| 1 | `api` | `apps/api/tests/Buteco.Api.Tests` |
| 2 | `workers` | `apps/workers/tests/Buteco.Workers.Tests` |
| 3 | `inbox` | `apps/inbox/tests/Buteco.Inbox.Tests` |
| 4 | `connectors` | `apps/connectors/tests/Buteco.Connectors.Tests` |
| 5 | `libs-provider-catalog` | `libs/ProviderCatalog.Tests` |
| 6 | `libs-outbound-destinations` | `libs/OutboundDestinations.Tests` |
| 7 | `libs-http-tool-contract` | `libs/HttpToolContract.Tests` |
| 8 | `rt-crossapp` | `tests/CrossAppTaskStoreCompatibility.Tests` |
| 9 | `rt-inbox` | `tests/InboxOrchestratorRoundTrip.Tests` |
| 10 | `rt-connectors` | `tests/ApiConnectorsRoundTrip.Tests` |
| 11 | `frontend` | `apps/frontend` (Vitest, com o relatório dos lentos) |
| 12 | `scripts` | `scripts/tests` (`unittest`) |

- **Uma suíte por vez**, cada uma por uma chamada do `rodada.sh --ignorado-reprova <worktree> <saida> <passos>`. As
  .NET rodam `build-<s>` e depois `<s>` (o passo de teste usa `--no-build`); o `frontend` e o `scripts` rodam só o passo.
- **O condutor** é `~/.cache/buteco-agents/rodada-completa/rodada-f4d.sh` (sha256 `f6fa588a…b73fef7`). Ele exporta o
  ambiente do `docs/development.md` (`DOCKER_HOST` do Podman, `TESTCONTAINERS_RYUK_DISABLED=true`,
  `TZ=America/Sao_Paulo`, `DOTNET_SYSTEM_NET_DISABLEIPV6=1`) e **para na primeira suíte com código diferente de 0**,
  sem repetir nada: as suítes seguintes não rodam. A saída vai para `~/.cache/buteco-agents/rodada-completa/r1/`.
- **Guardado por passo** (pelos roteiros): `.trx`, JUnit ou log do `unittest`; `<passo>.log`; `<passo>-estado.txt` com a
  linha `contagem:` e o veredito; `-cpu.txt`; `-events.txt` (contêineres); `-vm.txt`, `-vm-antes.txt` e `-vm-depois.txt`
  (`podman ps -a` e `free -m` da VM); `runner.log`; no frontend, `frontend-lentos.txt`. Do condutor: `condutor.log` e
  `codigos.txt`.

## D4. Os roteiros e os limites em vigor

Os roteiros de `scripts/medicao/` no commit da rodada, sem mudança (sha256): `rodada.sh` `35c3a17c…`, `suite.sh`
`db4a6a49…`, `vm.py` `1a0c5e78…`, `contagem.py` `e1414f61…`, `compare-trx.py` `40b86753…`, `ignorados.sh` `3e4d0f5d…`.

O `limites-suite.txt` em vigor (sha256 `f91bc059…0b604a5c0`, último commit `e42db62`, 18/12/2026), as duas colunas que
o `suite.sh` lê:

| Suíte | Limite (s) | Máximo medido (s) |
|---|---|---|
| `api` | 13680 | 2730 |
| `workers` | 1800 | 351 |
| `inbox` | 900 | 174 |
| `connectors` | 600 | 83 |
| `libs-provider-catalog` | 600 | 5 |
| `libs-outbound-destinations` | 600 | 6 |
| `libs-http-tool-contract` | 600 | 2,8 |
| `rt-crossapp` | 600 | 74 |
| `rt-inbox` | 1500 | 295 |
| `rt-connectors` | 7800 | 1556 |
| `frontend` | 9480 | 1892 |
| `scripts` | 600 | 11,2 |

`MEDICAO_LIMITE_SUITE`, `MEDICAO_PRAZO_VM` e `MEDICAO_FRONTEND_ARGS` não são definidos: valem os padrões.

## D5. A regra de falha

É a do `02-HISTORICO_E_STATUS.md`, "Critério de fim da trilha", **"Regra para falha na rodada completa da F4d (#389)"**
(decisão do dono, 15/12/2026), aplicada sem mudança:

1. Toda reprovação conta, com qualquer CPU (exceção explícita à regra assimétrica). Não há rodada descartada nem
   repetida. Aqui, qualquer código diferente de 0 do `rodada.sh` (6, 7, 8, 9, 10, 11, 12 ou 3) para a rodada.
2. "Infraestrutura de fora do repositório" só com a assinatura da issue no log da rodada (por exemplo, "proxy already
   running" com a classe em cerca de 1 ms, #368; exit 137 com o OOM no journal da VM, #370). Sem assinatura, é defeito
   de teste ou de produção: causa corrigida com guarda.
3. Para infraestrutura de fora: (a) mitigação no repositório com guarda, em change da issue da intermitente; ou
   (b) bloqueio, com a causa externa registrada na issue.
4. Depois da correção, uma rodada completa nova sobre a `main` corrigida. A que reprovou fica registrada no `02`.
5. Não contam como correção: `Skip`, filtro que exclui o caso, nova tentativa genérica e prazo maior sem causa medida.

**O que se faz aqui com uma reprovação:** parar, não repetir, classificar pela regra e levar ao dono com a saída
completa. A correção não entra nesta change.

## D6. Depois da rodada

- A tabela por suíte (casos, aprovados, reprovados, ignorados, duração, CPU mínima e mediana, contêineres, código), pelo
  estado de cada passo e pelo `tabela.py`.
- A comparação de nomes de cada suíte contra a baseline guardada mais recente dela, pelo `compare-trx.py`.
- O relatório dos lentos do frontend (`frontend-lentos.txt`).
- Com todo código 0 e zero ignorado: o registro no `02`, em "Critério de fim da trilha", com o commit, a tabela e o
  caminho das saídas. Se o `rt-inbox` mostrar pressão de memória (#370), ele fica registrado como candidato a fatia
  própria (decisão de 14/12/2026).
- O archive e o PR esperam a revisão do dono.

## Resultado da rodada r1 (21/12/2026, escrito depois da rodada)

**Reprovada no passo 3 (`inbox`, código 6).** O condutor parou ali; as suítes 4 a 12 não rodaram. Nada foi repetido. O
worktree terminou com zero arquivo alterado. Saída: `~/.cache/buteco-agents/rodada-completa/r1/`.

| # | Suíte | Casos | Aprov. | Reprov. | Ignor. | Duração | CPU mín./mediana | Contêineres | Código |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `api` | 2646 | 2646 | 0 | 0 | 415 s | 48 / 58 | 26 (25 pgvector, 1 RabbitMQ) | 0 |
| 2 | `workers` | 584 | 584 | 0 | 0 | 186 s | 100 / 100 | 10 (1 pgvector, 9 RabbitMQ) | 0 |
| 3 | `inbox` | 372 | 371 | 1 | 0 | 37,5 s | 100 / 100 | 1 (postgres:18) | **6** |

**Nomes (`compare-trx.py`):** `api` igual à `testes-com-relogio-real/fechamento3` (2646/2646); `workers` igual à
`guardas-fracos-e-prazo-do-debounce/fechamento` (584/584); `inbox` contra a `testes-com-relogio-real/fechamento3`: os
mesmos 372 nomes, um que era `Passed` e agora é `Failed`.

**O caso:** `DebounceSweepServiceTests.InfrastructureFailure_DuringCandidateQuery_IsLoggedAndSweepRecoversNextCycle`,
`TimeoutException: Condição não satisfeita a tempo.` no primeiro `PollUntil` (`DebounceSweepServiceTests.cs:317`, prazo
de 3 s): o log `Error` com a `InvalidOperationException` forçada pelo `ThrowOnceOnCommandTextInterceptor` não chegou.
Duração 3,43 s, CPU 100 em toda amostra, load 1,8 a 2,2, VM com 4936 MiB disponíveis antes e depois.

**Classificação pela regra (D5, item 2):** sem assinatura de infraestrutura. O `inbox.log` não tem "proxy already
running", exit 137 nem OOM, e o journal do kernel da VM entre 11:40 e 11:50 não tem OOM (`inbox-journal-oom.txt`). Logo,
**defeito de teste ou de produção**, com causa a corrigir com guarda, numa change própria da #61 (o caso irmão do da
#61; a F4c3 mediu este `PollUntil` em 403 ms no máximo, 7,4× de folga, com CPU 100, e o caso agora passou de 3 s com
CPU 100, então não é lentidão de máquina).

**Registro pela regra 4 (decisão do dono, 21/12/2026):** a r1 fica registrada aqui e no `02`, em "Critério de fim da
trilha". A condução foi aprovada. A correção vai para a change da #61, a partir da `main`, e depois corre uma rodada
completa nova sobre a `main` corrigida.

## Diagnóstico depois da r1 (21/12/2026)

**Diagnóstico depois da r1 (decisão do dono, 21/12/2026): não conta para o fechamento.** Serve só para achar
outros problemas antes da rodada completa nova, que continua exigida.

- **O que rodou:** as suítes 4 a 12, que a r1 não rodou, no mesmo commit `88c763f` e no mesmo worktree
  (`389-rodada`), numa chamada só do `rodada.sh --ignorado-reprova`, sem parar na primeira falha. Das 14:50 às 15:05;
  o worktree começou e terminou com zero arquivo alterado. A saída está em
  `~/.cache/buteco-agents/rodada-completa/r1-diagnostico/`.
- **Resultado:** código 0 em todas, sem nenhum caso reprovado ou ignorado.

| # | Suíte | Casos | Aprov. | Reprov. | Ignor. | Duração | CPU mín./mediana | Contêineres | Código |
|---|---|---|---|---|---|---|---|---|---|
| 4 | `connectors` | 341 | 341 | 0 | 0 | 21,2 s | 100 / 100 | 0 | 0 |
| 5 | `libs-provider-catalog` | 6 | 6 | 0 | 0 | 3,2 s | 100 / 100 | 0 | 0 |
| 6 | `libs-outbound-destinations` | 126 | 126 | 0 | 0 | 3,5 s | 100 / 100 | 0 | 0 |
| 7 | `libs-http-tool-contract` | 136 | 136 | 0 | 0 | 3,5 s | 97 / 98,5 | 0 | 0 |
| 8 | `rt-crossapp` | 27 | 27 | 0 | 0 | 23,0 s | 100 / 100 | 1 | 0 |
| 9 | `rt-inbox` | 16 | 16 | 0 | 0 | 63,5 s | 41 / 55,5 | 18 | 0 |
| 10 | `rt-connectors` | 15 | 15 | 0 | 0 | 55,0 s | 48 / 81 | 1 | 0 |
| 11 | `frontend` | 3508 | 3508 | 0 | 0 | 277,0 s | 34 / 55 | 0 | 0 |
| 12 | `scripts` | 90 | 90 | 0 | 0 | 30,7 s | 100 / 100 | 0 | 0 |

- **Nomes (`compare-trx.py`, `comparacao.txt`):** iguais às baselines mais recentes. As .NET contra
  `testes-com-relogio-real/fechamento3` e `roteiros-de-medicao/passos-novos`, nas três `libs/`; o `frontend` contra
  `frontend-casos-lentos/fechamento`. O `scripts` sai do `unittest`, que o `compare-trx.py` não lê: 90/90.
- **Lentos do frontend:** o maior foi 2,21 s (`curationReachesAgentForm.test.tsx`, "habilitar aparece, e retirar some,
  nas opções do formulário de novo agente"). Nenhum caso passou de 1/5 do `testTimeout` (5,00 s), com CPU mínima 34.
- **`rt-inbox` e a #370:** 18 contêineres (6 pgvector, 6 postgres e 6 RabbitMQ). A VM tinha 4931 MiB disponíveis antes
  e 4894 depois, e o journal do kernel não teve OOM no intervalo (`journal-oom.txt`). Sem pressão de memória: não é
  candidato a fatia própria por este diagnóstico.

## Rodada r2 (escrito antes de largar, 21/12/2026 17:56 -0300; a rodada largou às 17:56:12)

A rodada completa nova da regra 4, sobre a `main` com a correção da #61. Esta seção foi escrita **antes de largar a
r2** e não muda depois de ver o resultado; o resultado vai para uma seção à parte, depois.

- **Commit:** **`41d2b1e170c1736ad906881b44930254f15a5041`**, o merge do PR #404 (a correção da #61,
  `falha-forcada-na-consulta-de-candidatos`), `main` em 21/12/2026 17:46 -0300. A `main` fica parada durante a rodada (o
  dono segura os merges).
- **Worktree:** `.claude/worktrees/389-rodada-r2`, destacado nesse commit, com zero arquivo alterado. O único preparo foi
  o `npm ci` em `apps/frontend`. Não é editado durante a rodada; o condutor registra os arquivos alterados no início e
  no fim.
- **Ambiente antes de largar** (`~/.cache/buteco-agents/rodada-completa/r2-pre/ambiente.txt`, 17:55): `podman ps -a`
  vazio, nenhum compose (os cinco pods antigos continuam em `Created`, com 0 contêiner), VM com 4956 MiB disponíveis e
  sem swap, relógio da VM igual ao do Mac, `CPU_Speed_Limit` 97, nenhum processo de suíte no Mac, o lock livre.
  `ignorados.sh` no commit: código 0, saída vazia (`r2-pre/ignorados.txt`).
- **Suítes, ordem, roteiros e limites:** os de D3 e D4, sem mudança. Os sha256 dos roteiros e do `limites-suite.txt` no
  commit da r2 são os mesmos de D4 (a #61 não tocou em `scripts/medicao/`).
- **A regra de falha:** a de D5, sem mudança, com uma diferença só na condução (decisão do dono, 21/12/2026):
  - **A r2 roda as 12 suítes até o fim, sem parar na primeira falha**, para revelar todos os problemas numa rodada só.
    Cada suíte continua sendo uma chamada do `rodada.sh --ignorado-reprova`, uma por vez, na ordem de D3.
  - **O fechamento continua exigindo as 12 com código 0 e zero ignorados nesta mesma rodada.** Rodar até o fim não
    muda o critério: uma suíte com código diferente de 0 reprova a r2, mesmo que as outras passem.
  - **Nenhuma rodada é repetida.** Uma reprovação é classificada pela regra (assinatura no log para infraestrutura; sem
    assinatura, defeito) e levada ao dono com a saída.
- **O condutor:** `~/.cache/buteco-agents/rodada-completa/rodada-f4d-r2.sh` (sha256 `77b62d62…bdd150e8d`), o da r1 sem
  o `break`. A saída integral vai para `~/.cache/buteco-agents/rodada-completa/r2/`.

## Resultado da rodada r2 (21/12/2026, escrito depois da rodada)

**Aprovada: as 12 suítes com código 0 e zero ignorados, na mesma rodada, no commit `41d2b1e`.** Cumpre o critério
de fim da trilha.

- **Condução:** `~/.cache/buteco-agents/rodada-completa/rodada-f4d-r2.sh`, das 17:56:12 às 18:21:34, as 12
  suítes até o fim, uma chamada do `rodada.sh --ignorado-reprova` por suíte, na ordem de D3. Nada foi repetido. O
  worktree `389-rodada-r2` começou e terminou com zero arquivo alterado.
- **Resultado: as 12 com código 0, nenhum caso reprovado, nenhum ignorado** (`codigos.txt`; veredito `APROVADA` em
  todos os estados). Todo build com exit 0.

| # | Suíte | Casos | Aprov. | Reprov. | Ignor. | Duração | CPU mín./mediana | Contêineres | Código |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `api` | 2646 | 2646 | 0 | 0 | 456,1 s | 32 / 53 | 26 (25 pgvector, 1 RabbitMQ) | 0 |
| 2 | `workers` | 584 | 584 | 0 | 0 | 202,2 s | 100 / 100 | 10 (1 pgvector, 9 RabbitMQ) | 0 |
| 3 | `inbox` | 381 | 381 | 0 | 0 | 37,0 s | 100 / 100 | 1 (postgres:18) | 0 |
| 4 | `connectors` | 341 | 341 | 0 | 0 | 18,5 s | 100 / 100 | 0 | 0 |
| 5 | `libs-provider-catalog` | 6 | 6 | 0 | 0 | 2,6 s | 100 / 100 | 0 | 0 |
| 6 | `libs-outbound-destinations` | 126 | 126 | 0 | 0 | 3,1 s | 100 / 100 | 0 | 0 |
| 7 | `libs-http-tool-contract` | 136 | 136 | 0 | 0 | 3,0 s | 100 / 100 | 0 | 0 |
| 8 | `rt-crossapp` | 27 | 27 | 0 | 0 | 21,6 s | 100 / 100 | 1 (pgvector) | 0 |
| 9 | `rt-inbox` | 16 | 16 | 0 | 0 | 52,9 s | 100 / 100 | 18 (6 pgvector, 6 postgres, 6 RabbitMQ) | 0 |
| 10 | `rt-connectors` | 15 | 15 | 0 | 0 | 35,6 s | 100 / 100 | 1 (pgvector) | 0 |
| 11 | `frontend` | 3508 | 3508 | 0 | 0 | 212,6 s | 58 / 100 | 0 | 0 |
| 12 | `scripts` | 90 | 90 | 0 | 0 | 29,3 s | 100 / 100 | 0 | 0 |

- **Nomes (`compare-trx.py`, `comparacao.txt`):** iguais às baselines mais recentes, todas com código 0, nenhum nome
  de antes sem par e nenhum novo. O `inbox` (381) e o `rt-inbox` (16) contra o fechamento do #404
  (`falha-forcada-consulta/fechamento/`); o `api`, o `connectors`, o `rt-crossapp` e o `rt-connectors` contra
  `testes-com-relogio-real/fechamento3`; o `workers` contra `guardas-fracos-e-prazo-do-debounce/fechamento`; as três
  `libs/` contra `roteiros-de-medicao/passos-novos`; o `frontend` contra `frontend-casos-lentos/fechamento`. O
  `scripts` sai do `unittest`, que o `compare-trx.py` não lê: 90/90. O `inbox` tem 9 casos a mais que na r1 (372):
  são os da #61, já presentes no fechamento do #404.
- **Lentos do frontend (`frontend-lentos.txt`):** o maior foi 1,78 s (`HttpToolOperationCreatePage.test.tsx`, "a ordem
  da árvore no corpo da prévia, e o JSON mostrado na ordem da resposta"). Nenhum caso acima de 1/5 do `testTimeout`
  (5,00 s), com CPU mínima 58.
- **`rt-inbox` e a #370:** 18 contêineres; a VM tinha 4943 MiB disponíveis antes e 4887 depois, e o journal do kernel
  da VM não tem entrada nenhuma desde o início da rodada (`journal-oom.txt` vazio). Sem pressão de memória: não é
  candidato a fatia própria.
- **Ao fim:** `podman ps -a` vazio.
- **Saídas:** `~/.cache/buteco-agents/rodada-completa/r2/` (`.trx`, JUnit, logs, estados, CPU, VM antes e depois,
  events, `runner.log`, `condutor.log`, `codigos.txt`, `comparacao.txt`, `frontend-lentos.txt`,
  `journal-oom.txt`); o ambiente de antes em `../r2-pre/`.

**Issue:** #383 (F4-0 da #357, na trilha da #352). Abre a F4: as changes seguintes (#384 a #389) usam a versão do
repositório destes roteiros.

## Why

As séries e os guardas da trilha da #352 (F1 a F3) rodaram por roteiros que só existem em `~/.cache/buteco-agents/bin/`,
fora do git: `suite-leves.sh`, `compare-trx.py` e as famílias `35x-rodada`, `-serie`, `-guarda` e `-tabela`. O `02`
cita esses roteiros, mas ninguém consegue reproduzir uma série nem conferir um guarda a partir do repositório. Cada
fatia copiou e ajustou o roteiro anterior. Por isso os caminhos de worktree e de saída estão fixos no código, com o
diretório pessoal, e a tabela de defeitos de cada guarda vive dentro do motor.

A F4 ainda tem seis changes pela frente, e a última (F4d, #389) é uma rodada de **todas** as suítes. Hoje nenhum roteiro
roda `libs/`, `apps/connectors`, `apps/frontend` nem `scripts/`. Também não existe o levantamento de ignorados da #381
como comando: a F4b (#384) e a F4d precisam dele como critério de "Pronto quando". Versionar agora evita que cada change
derive mais uma cópia.

## What Changes

Só `scripts/`, `docs/` e os registros da change. **Nenhum app, teste .NET, teste do frontend ou arquivo de produção
muda.**

- **Em `scripts/medicao/`, novos e sem caminho absoluto nem dado pessoal.** Worktree, saída e suítes vêm de
  argumento. O lock e a saída padrão ficam em `${XDG_CACHE_HOME:-$HOME/.cache}/buteco-agents/`, o mesmo lugar do lock de
  hoje.
  - **`suite.sh`**, vindo do `suite-leves.sh`:
    - lock, espera por CPU e load, amostragem, `podman events` e veredito assimétrico, como hoje;
    - o mapa passa a cobrir as **12 suítes** do repositório: as dez .NET, `apps/frontend` e `scripts/`;
    - **suíte sem caso executado tem veredito próprio, `VAZIA`**, que nunca é `APROVADA`, também no guarda e na série;
    - **o veredito traz a contagem de ignorados** (`APROVADA (1 ignorado)`), e a opção `--ignorado-reprova`, para a
      F4d, faz ignorado > 0 reprovar o passo.
  - **`rodada.sh`**, vindo do `356-rodada.sh`: o estado da VM antes e depois, e não larga com contêiner de outro dono.
  - **`serie.py`**, vindo do `356-serie.sh`, do `356-baseline.sh` e do `355-fechamento.py` (desvio do nome da #383,
    aprovado pelo dono: em Python, as decisões da série são testáveis sem suíte):
    - série alternada entre change e baseline, ou só a baseline;
    - critério de rodada comparável por argumento;
    - para se a `main` mudar no binário.
  - **`guarda.py`**, vindo do `354-guarda.py` ao `356-guarda.py`:
    - o motor fica no repositório;
    - a tabela de defeitos é um arquivo JSON da change, passado como argumento;
    - com o defeito, a rodada só "pegou" se **todos** os casos nomeados na tabela reprovaram, e não outro caso
      qualquer; revertido, os casos nomeados têm de existir no resultado e passar. Caso nomeado ausente é erro do
      guarda.
  - **`compare-trx.py`, `nomes-trx.py` e `tabela.py`.**
  - **`ignorados.sh`:** o levantamento de ignorados da #381, nas três famílias (.NET, `apps/frontend` e `scripts/`),
    com o `runIf` e o `.skip()` de contexto do vitest. Sai com código diferente de 0, e a lista, quando acha algo. É
    indício: a prova é a contagem de ignorados no `.trx`, no JUnit ou no `unittest`.
  - **`README.md`:** o que é cada roteiro, e o que ficou fora e por quê.
- **`docs/development.md`, seção nova "Medição de suítes":**
  - como rodar uma rodada, uma série, um guarda e o levantamento;
  - o que é do Mac: `pmset`, `sysctl`, `zsystem flock` e a VM do Podman;
  - o que acontece fora dele.
- **Seletor:**
  - `scripts/medicao/**` já cai na linha 8 (`scripts/**`), que não acrescenta passo aos dois de todo plano;
  - a mudança é uma linha nova na `selecao-esperada.md` que fixa isso, e o caso correspondente no
    `test_selecionar_testes.py`.
- **Testes novos em `scripts/tests/test_medicao.py`**, sem contêiner nem build, sobre `.trx`, estados e árvores de
  exemplo.
- **Guardas (convenção 15)**, aplicados pelo próprio `guarda.py` no worktree da change, com a restauração conferida
  por sha256. É a primeira prova de uso real do motor novo.
- **Rodada de equivalência:**
  - uma rodada do `apps/inbox` pelo `suite.sh` do repositório e outra pelo `suite-leves.sh` do cache, na mesma árvore;
  - os mesmos campos no estado;
  - nenhum caso sem par no `compare-trx`.
- **Roteiros do cache que ficam fora**, com o motivo no `README`:
  - os avulsos de uma issue só: `baseline-34x`, `lock-34x`, `asserts-34x`, `alterna-*`, `suite-1xx/2xx` e
    `guardas-3xx`;
  - os `35x-trx.py`, cuja janela por coleção é análise da fatia;
  - o `leves-tempo.py`, análise da Etapa 1 da #352.

## Capabilities

### New Capabilities

- `test-measurement-scripts`: os roteiros versionados de medição de suítes. Rodada, série, guarda pela convenção 15,
  comparação por nome e levantamento de ignorados, com o que cada um garante e o que é específico da máquina.

### Modified Capabilities

Nenhuma. A `test-infrastructure` define o que uma fatia mede e prova, e isso não muda. Esta change só dá ao repositório
os roteiros com que isso já é feito.

## Impact

- **Código:** `scripts/medicao/` (novo), `scripts/tests/test_medicao.py` (novo), `scripts/tests/selecao-esperada.md` e
  `scripts/tests/test_selecionar_testes.py` (um caso cada).
- **Docs:** `docs/development.md` (seção nova), `02-HISTORICO_E_STATUS.md` (entrada da change e a rodada de
  equivalência) e `CHANGELOG.md`.
- **Apps:** nenhum. Nenhuma suíte de app é selecionada pelo diff.
- **Dependências:** nenhuma nova. Os roteiros usam o `zsh`, o Python 3 da máquina (só a biblioteca padrão), o `podman`
  e o `dotnet`/`npm` que as suítes já exigem.
- **Quem usa depois:** as changes #384 a #389. A F4d (#389) roda as 12 suítes pelo `rodada.sh` e o levantamento pelo
  `ignorados.sh`.

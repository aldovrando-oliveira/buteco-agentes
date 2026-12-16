**Onde fica cada coisa:**

- **Saídas:** `~/.cache/buteco-agents/roteiros-de-medicao/`, com a equivalência e os guardas.
- **Rascunhos** (fora do git): `openspec/changes/roteiros-de-medicao/rascunhos/`, com a tabela JSON dos guardas.
- **Máquina:** o Mac, com a VM do Podman. As rodadas de suíte passam pelo lock, uma de cada vez, com a VM vazia na
  largada.
- **Nenhuma tarefa muda `apps/`, `libs/` nem `tests/`.** Onde a tarefa diz "(scripts)", só muda `scripts/`. Onde diz
  "(docs)", só muda documentação.

## 0. Preparação

- [x] 0.1 (repo) Limpeza da F3 (15/12/2026):
  - a branch remota `test/355-…` foi apagada, com autorização;
  - o PR #382 está mesclado em `265b468`;
  - o worktree da F3 foi removido;
  - a branch local foi apagada com `-d`, e a remota `test/356-…` também.
- [x] 0.2 (repo) Plano da F4 aprovado pelo dono (15/12/2026):
  - as sub-issues #383 a #389 da #357, no board em Backlog;
  - o comentário sobre a D4 na #357;
  - a regra de falha da F4d em comentário na #357 e na #381, e no `02` (`5b94d2e`, primeiro commit desta branch).
- [x] 0.3 (repo) A branch é `test/383-roteiros-de-medicao`, no worktree `.claude/worktrees/roteiros-de-medicao`, sobre
  `265b468` (= `origin/main`).
- [x] 0.4 (repo) Revisão da proposta pelo dono (15/12/2026): aprovada com os dois desvios do texto da #383, e com três
  ajustes antes do apply, já na spec e no design: `VAZIA` (D4), os casos nomeados do guarda, decididos como todos
  (D5), e os ignorados no veredito com `--ignorado-reprova` (D4, D7).
- [x] 0.5 (repo) Imediatamente antes do apply: PRs abertos, branches e worktrees (15/12/2026: nenhum PR aberto, a
  `main` em `265b468`, sem merge). Se a `main` avançou, merge (não
  rebase).

## 1. Os roteiros (scripts)

- [x] 1.1 `scripts/medicao/suite.sh`, a partir do `suite-leves.sh`, pela D2, D3 e D4:
  - o mapa das 12 suítes;
  - a recusa de passo desconhecido antes do lock;
  - o subcomando `veredito`;
  - a CPU `n/d` sem `pmset`;
  - a conferência do `node_modules` no `frontend`;
  - `VAZIA`, os ignorados no rótulo, `--ignorado-reprova` e o código de saída 6 (D4).
- [x] 1.2 `scripts/medicao/contagem.py`, para os formatos `.trx`, JUnit e `unittest` (D3): `contar`, `resultados` e
  `veredito`.
- [x] 1.3 `scripts/medicao/rodada.sh`, a partir do `356-rodada.sh`, sem caminho fixo, repassando o
  `--ignorado-reprova`.
- [x] 1.4 `scripts/medicao/serie.py`, a partir do `355-fechamento.py` e do `356-serie.sh` (D6):
  - as funções de parada pela `main`, de rodada comparável e de alternância, importáveis;
  - a rodada `VAZIA` não comparável, com parada.
- [x] 1.5 `scripts/medicao/guarda.py`, a partir do `356-guarda.py` (D5):
  - a tabela JSON;
  - o executor por `MEDICAO_RODADA` e o executor `unittest`;
  - a restauração no `finally`, com sha256 e `os.utime`;
  - os casos nomeados: todos reprovam com o defeito, todos existem e passam revertido, ausente é erro, `VAZIA` não
    conta (D5).
- [x] 1.6 `scripts/medicao/compare-trx.py`, `nomes-trx.py` e `tabela.py`, sem mudança de comportamento, só sem
  caminho fixo.
- [x] 1.7 `scripts/medicao/ignorados.sh` (D7), com o `runIf` e o `.skip()` de contexto.
- [x] 1.8 `scripts/medicao/README.md`:
  - o que é cada roteiro e o uso;
  - o que ficou no cache e por quê (proposta, "Roteiros do cache que ficam fora");
  - o limite do `ignorados.sh` (design, Risks): a prova final é a contagem do `.trx`/JUnit/`unittest`, e não o grep.

## 2. Testes de scripts/ (scripts)

- [x] 2.1 `scripts/tests/test_medicao.py`, com os testes da tabela da D8, cada um com `XDG_CACHE_HOME` temporário.
  - Os exemplos de `Skip` são montados por concatenação.
- [x] 2.2 Linha `scripts/medicao/suite.sh` → `—` (linha 8) na `scripts/tests/selecao-esperada.md`, escrita à mão antes
  de rodar o G1.
- [x] 2.3 `python3 -B -m unittest discover -s scripts/tests` verde, e `python3 scripts/check-docs.py` OK.
- [x] 2.4 `scripts/medicao/ignorados.sh` na árvore desta branch:
  - lista exatamente as duas linhas da #381 (design, Context) e sai com 1;
  - a saída fica guardada.

## 3. Guardas pela convenção 15 (scripts; defeitos temporários só em `scripts/`)

- [x] 3.1 A tabela JSON dos guardas g1 a g11 (design, D8) em `rascunhos/`, com os trechos conferidos contra os
  arquivos de 1.x.
- [x] 3.2 Cada guarda pelo `guarda.py`, com o executor `unittest`, um de cada vez:
  - o teste nomeado reprova com o defeito;
  - o arquivo volta com o sha256 conferido;
  - o teste passa revertido.
  - `git status` limpo depois de cada um.
- [x] 3.3 O registro, por guarda, com o defeito, o teste que reprovou e o sha256, no design, em "O que o apply
  mudou".

## 4. Equivalência e passos novos (inbox, connectors, libs, frontend, scripts; só leitura)

- [x] 4.1 VM vazia (`podman ps -a`) e fila do compose fora. `build-inbox` e `inbox` pelo `suite-leves.sh` do cache,
  depois pelo `suite.sh` do repositório, no worktree desta change (D9).
- [x] 4.2 Comparar:
  - os campos dos dois `inbox-estado.txt`;
  - o total de casos;
  - os contêineres por imagem;
  - o `compare-trx` sem caso sem par.
  - Divergência é corrigida no `suite.sh`, e a 4.1 é refeita.
- [x] 4.3 Uma rodada de cada passo novo pelo `rodada.sh`: `build-connectors` e `connectors`, as três `libs-*`,
  `frontend` e `scripts`.
  - O estado de cada um tem a linha de contagem preenchida, e a contagem bate com o resumo da própria ferramenta no
    log.
- [x] 4.4 Uma série mínima de fumaça pelo `serie.py`, com `--so-baseline --suites scripts --minimo 1`:
  - mostra o log com o critério gravado antes da rodada;
  - mostra a conferência da `main`.

## 5. Documentação (docs)

- [x] 5.1 `docs/development.md`, seção "Medição de suítes":
  - os pré-requisitos (Podman, `DOCKER_HOST`, `npm ci` do frontend);
  - uma rodada, uma série, um guarda e o levantamento, cada um com exemplo;
  - o que é do Mac (`pmset -g therm`, `sysctl vm.loadavg`, `zsystem flock`, `podman machine ssh` para o relógio e o
    `free -m`);
  - o comportamento fora dele (D4);
  - o motivo de `TZ`, `DOTNET_SYSTEM_NET_DISABLEIPV6` e `TESTCONTAINERS_RYUK_DISABLED`.
- [x] 5.2 Entrada no `02-HISTORICO_E_STATUS.md`:
  - os roteiros;
  - os guardas;
  - a equivalência (4.1 e 4.2) e os passos novos (4.3);
  - o levantamento na `main` (2.4);
  - os dois desvios da #383.
- [x] 5.3 Entrada no `CHANGELOG.md`.

## 6. Fechamento (scripts, docs)

- [x] 6.1 O plano do seletor para o diff da branch tem só `check-docs` e `scripts-testes`, e os dois aprovam.
- [x] 6.2 Nenhum caminho pessoal em `scripts/medicao/` (o teste da 2.1 e um `git grep` à mão, registrado).
- [x] 6.2a Os códigos de saída separados por veredito (ajuste do dono na revisão do apply, D4): `contagem.py saida` e
  `pior`, o `suite.sh` e o `rodada.sh` com o mais grave, a tabela no README e no `docs/development.md`, os testes
  (`test_suite_codigo_por_veredito_cli`, `test_saida_ignorado_separada_da_reprovacao`, `test_saida_codigos_distintos`,
  `test_pior_precedencia`) e o guarda g13; g2, g3, g9, g11 e g12 refeitos com as linhas novas.
- [x] 6.3 Docs da change escritos antes do archive. Archive com sync da `test-measurement-scripts`, depois push e PR
  com `Closes #383`. A issue vai para In review.

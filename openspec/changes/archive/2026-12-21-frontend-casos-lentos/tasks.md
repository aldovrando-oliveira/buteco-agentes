## 0. Baseline e medida da proposta (feitas em 20/12/2026)

- [x] 0.1 Baseline do `apps/frontend` sobre `f556b52` (worktree `399-baseline`) pelo `suite.sh --ignorado-reprova`. O
  resultado foi 3498/3500, INCONCLUSIVA, CPU mínima 32. A saída, com a duração de cada caso no JUnit e o
  `frontend-lentos.md`, está em `~/.cache/buteco-agents/frontend-casos-lentos/baseline/` (frontend)
- [x] 0.2 O perfil dos 14 arquivos, cada um sozinho, com CPU 100, pelo `rascunhos/perfil/`. A saída está em
  `~/.cache/buteco-agents/frontend-casos-lentos/perfil/` (frontend)

## 1. Decisão do dono e medidas antes das correções

- [x] 1.1 O dono decidiu em 20/12/2026: o achado do D6 (`AgentToolsTab.httpTools`) entra nesta change, com as tarefas
  3.15 e 6.3 (frontend)
- [x] 1.2 As transições do Mantine desligadas num lugar só (D8): medir os 14 arquivos e o `AgentToolsTab.httpTools`
  isolados, e a suíte inteira, com e sem elas. Se não mudar asserção, fica nesse lugar (frontend)
- [x] 1.3 Reproduzir a causa do D6 antes de corrigir (frontend)

## 2. O reporter dos lentos (frontend)

- [x] 2.1 Criar o `apps/frontend/src/test/slowestCasesReporter.ts`.
  - A função pura de escolha: ordenar, os 10 do topo, os acima de 1/5 do `testTimeout`.
  - O reporter imprime o bloco no fim da rodada, com a linha `AVISO` (D4).
  (frontend)
- [x] 2.2 Criar o `apps/frontend/src/test/slowestCasesReporter.test.ts`, que cobre a ordem, o empate, nenhum caso
  acima do limite e o caso reprovado na lista (frontend)
- [x] 2.3 Registrar o reporter no `vite.config.ts`, ao lado do `default`. Conferir que o `npm test` local imprime o
  bloco (frontend)

## 3. A aceleração, arquivo por arquivo (frontend)

Para cada arquivo, nesta ordem:

- medir antes e depois, isolado, pelo `rascunhos/perfil/perfil.sh`;
- aplicar só as alavancas do D2 que a medida indicar;
- registrar no design os casos que ficaram com `type`, e por quê;
- conferir que nenhuma asserção nem nome mudou (`git diff` só nos passos);
- se o custo restante for renderização de produção, parar e levar ao dono (D2).

- [x] 3.1 `McpServerForm.test.tsx`: L1
- [x] 3.2 `KnowledgeBaseCreatePage.sync.test.tsx` (#226): L2, L1 e L3. Tirar os prazos próprios de 12 s e 20 s se a
  medida permitir (D3)
- [x] 3.3 `HttpToolOperationCreatePage.test.tsx`: L3 e L4. O D8 entrou, e a L4 não teve ganho. O custo restante está na
  renderização da página (produção) e fica aceito por decisão do dono, com a #402
- [x] 3.4 `HttpToolCreatePage.test.tsx`: L1
- [x] 3.5 `HttpToolOperationEditPage.test.tsx`: L3 e L4
- [x] 3.6 `InviteLinkPanel.test.tsx`: L1
- [x] 3.7 `ChannelCreatePage.test.tsx`: L1
- [x] 3.8 `HttpToolEditPage.test.tsx`: L1 e L3
- [x] 3.9 `curationReachesAgentForm.test.tsx`: L3 e L4
- [x] 3.10 `McpServerEditPage.test.tsx`: L1
- [x] 3.11 `AgentCreatePage.test.tsx`: L1
- [x] 3.12 `KnowledgeBaseForm.test.tsx`: L1
- [x] 3.13 `ChannelForm.test.tsx`: L1
- [x] 3.14 `AgentForm.test.tsx`: L1
- [x] 3.15 `AgentToolsTab.httpTools.test.tsx`:
  - reproduzir a causa com o `Collapse` segurado em transição;
  - trocar o `getByRole` por `findByRole`.
- [x] 3.16 A tabela antes e depois por arquivo e por caso: o tempo isolado e o tempo na suíte (frontend)

## 4. Os prazos pela medida (frontend)

- [x] 4.0 Os processos paralelos (D9): a suíte inteira com alguns valores de `maxWorkers`, com a CPU de cada rodada. A
  comparação é a duração da suíte, o maior caso e a razão suíte/sozinho. Se um valor reduzir a razão sem alongar a
  suíte, propor ao dono antes do 4.3 (frontend) — medido em duas séries (design, D9); a proposta está com o dono

- [x] 4.1 (com o `maxWorkers: 4` decidido pelo dono: 2 rodadas do D9, o fechamento e 2 de perfil; veja o design)
  Pelo menos 5 rodadas do `apps/frontend` pelo `suite.sh --ignorado-reprova` sobre a árvore acelerada, com a
  CPU mínima de cada uma, e o maior caso de cada rodada pelo relatório dos lentos (frontend)
- [x] 4.2 Pelo menos 2 rodadas da suíte inteira com a config de perfil, para a maior espera única com a CPU registrada
  (frontend)
- [x] 4.3 Fixar os prazos (D3), cada um com o comentário da origem:
  - o `testTimeout`: 5× o máximo, para cima em múltiplos de 5 s. Se passar de 60 s, levar ao dono antes de fixar;
  - o `hookTimeout`: igual ao `testTimeout`;
  - o `asyncUtilTimeout`: o maior entre 5 s e 5× a maior espera, e menor que o `testTimeout`.
  (frontend)

## 5. O relatório no roteiro (scripts)

- [x] 5.5 O `compare-trx.py` lê o JUnit (D11): os testes `CompareJunit`, o guarda g-compare-junit, o README e o
  `docs/development.md`, e a comparação do fechamento refeita com ele (scripts)
- [x] 5.4 O guarda no frontend (D10): o `filt-frontend` no `suite.sh`, o `guarda.py` sem build e pelo JUnit, o `casa()`
  com nomes do JUnit, e os testes no `test_medicao.py` (scripts)

- [x] 5.1 No passo `frontend` do `scripts/medicao/suite.sh`:
  - usar o reporter quando o arquivo existe no worktree;
  - gravar o `frontend-lentos.txt`;
  - escrever a linha `lentos:` no estado, ou `lentos: sem o reporter neste worktree`.
  (scripts)
- [x] 5.2 Um caso no `scripts/tests/test_medicao.py`: o recorte do bloco e a linha do estado, com e sem o reporter
  (scripts)
- [x] 5.3 O `scripts/medicao/README.md`: o passo `frontend`, o `frontend-lentos.txt` e a linha `lentos:` (scripts)

## 6. Os guardas (frontend)

- [x] 6.1 (os 15 provados, com 3/3 e 3/3) Um defeito por arquivo acelerado (D5), em `rascunhos/guardas.json`, com o trecho fixado sobre o caso já
  acelerado. Onde a L1 entrou, o campo é um dos colados. Cada guarda pelo `guarda.py`, com 3/3 com o defeito e 3/3
  revertido (frontend)
- [x] 6.2 O g-trava e o g-espera (D5), no `src/test/prazos.test.tsx`, com dois casos permanentes cuja espera chega (no
  apply; o design diz por quê):
  - o g-trava reprova pelo `testTimeout` novo, com o nome, e os outros casos aprovam;
  - o g-espera reprova com `Unable to find` antes do `testTimeout`.
  (frontend)
- [x] 6.3 O guarda do `AgentToolsTab.httpTools`: o botão "Tentar novamente" sem o `onClick`
  (frontend)

## 7. Fechamento

- [x] 7.1 O `apps/frontend` pelo `suite.sh --ignorado-reprova` com código 0, com o relatório dos lentos sem `AVISO`. Os
  nomes são comparados com os 3.500 da baseline: os mesmos, mais os do reporter (frontend)
- [x] 7.2 O seletor de testes, com cada suíte escolhida pelo `suite.sh --ignorado-reprova` com código 0 (scripts e as
  que ele escolher)
- [x] 7.3 O `02-HISTORICO_E_STATUS.md`, com a medida, os prazos e a origem, os guardas e o achado do D6, e o
  `CHANGELOG.md`, antes do archive (registros)
- [x] 7.4 O archive com sync das specs `test-infrastructure` e `test-measurement-scripts`, e os rascunhos para o cache
  (registros)
- [x] 7.5 O PR com `Closes #399` e `Closes #226` (registros)

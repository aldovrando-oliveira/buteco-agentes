## Why

Na F4d (#389), toda reprovação conta com qualquer CPU, e o `apps/frontend` passa do `testTimeout` de 15 s
(`vite.config.ts:50`) quando a própria suíte derruba a CPU. Em dezembro, 7 casos estouraram o prazo (CPU de 27 a 32).
A baseline desta change repetiu o problema: o `McpServerForm › corpo do pedido e resource desligado` estourou em
15,15 s (CPU mínima 32). A #226 pede para encurtar o caso pela causa antes de mexer no prazo, porque aumentar o prazo
esconderia o custo. É a opção (b) da #399, por decisão do dono (19/12/2026).

## What Changes

- **Os 14 arquivos do topo** (70 casos acima de 7,5 s em dezembro, com os 7 que estouraram e o da #226) ficam mais
  rápidos pela causa medida. A medida foi feita na proposta, com cada arquivo rodando sozinho e um instrumento fora do
  git (`design.md`, D1 e a tabela por arquivo). As causas:
  - a digitação do `user-event` caractere a caractere: de 7 a 22 ms por caractere, porque cada tecla renderiza o
    formulário inteiro;
  - as novas tentativas do React Query com a espera padrão (1 + 2 + 4 s, relógio real) no caso da #226;
  - as transições do Mantine (modal, `Collapse` e dropdown) esperadas em relógio real;
  - os cliques do editor de corpo, que renderizam a página inteira.
  As correções ficam só nos testes. Os passos de cada caso podem mudar (colar em vez de digitar, uma `QueryClient` de
  teste sem espera entre as tentativas, o Mantine sem transição), mas as asserções e os nomes de caso não mudam.
  **Nenhuma mudança de produção.** Se a medida do apply mostrar o custo dentro do componente, a change para e leva o
  achado ao dono.
- **O novo `testTimeout`:** 5× o maior caso medido depois da aceleração, com a pior CPU das rodadas do apply. O
  `hookTimeout` passa a ser fixado com o mesmo valor (hoje é o padrão do Vitest, 10 s). O `asyncUtilTimeout` sai da
  maior espera medida com a pior CPU, sempre menor que o `testTimeout`. Os três ficam com a origem no comentário, no
  `design.md` e no `02`. **O valor de partida é uma estimativa e não está decidido:** ele sai da medida do apply.
- **O relatório dos casos mais lentos (o pedido da #226):** um reporter do Vitest no `apps/frontend`, usado pelo
  `npm test` e pelo `suite.sh`. Ele lista os 10 casos mais lentos de cada rodada, com a duração e o arquivo, e avisa
  quando um caso passa de 1/5 do `testTimeout`, a folga que sustenta o prazo. O aviso não reprova a rodada. O
  `suite.sh` guarda a lista em `frontend-lentos.txt` e põe uma linha de resumo no estado.
- **Os guardas:**
  - para cada arquivo acelerado, um defeito no que o caso protege, que continua reprovando o caso;
  - um caso que trava reprova pelo `testTimeout` com o nome dele, e a suíte segue;
  - uma espera que nunca acha reprova pelo `asyncUtilTimeout`, antes do `testTimeout`.
  Todos são provados pelo `guarda.py`, com 3/3 com o defeito e 3/3 revertido.
- **Achado da baseline, com decisão pendente do dono:** o `AgentToolsTab.httpTools › falha ao buscar as funções: a
  falha na linha, e "Tentar novamente" repete só a dela` reprovou em 0,57 s, com CPU 32. O `findByText` achou o texto
  da falha, e o `getByRole` síncrono não achou o botão "Tentar novamente", que fica no mesmo `Collapse`. A hipótese é a
  transição do Mantine, ainda em curso com a CPU baixa, que deixa o botão inacessível. Não é lentidão de caso, e o
  arquivo não está entre os 14. A recomendação é incluí-lo nesta change, com a causa reproduzida antes da correção.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: dois requisitos novos.
  - "Caso do frontend cabe no prazo com folga medida": o `testTimeout`, o `hookTimeout` e o `asyncUtilTimeout` saem
    de medida com a pior CPU, e o caso lento é encurtado pela causa, sem mudar o que afirma.
  - "Toda rodada do frontend lista os casos mais lentos".
- `test-measurement-scripts`: o passo `frontend` do `suite.sh` grava o relatório dos lentos (`frontend-lentos.txt`) e
  a linha de resumo no estado.

## Impact

- **`apps/frontend`** (só testes e configuração de teste):
  - os 14 arquivos `*.test.tsx` da lista;
  - o `vite.config.ts` (`testTimeout`, `hookTimeout` e o reporter);
  - o `src/test/setup.ts` (`asyncUtilTimeout`);
  - o reporter novo em `src/test/`, com o teste unitário dele;
  - se o dono aprovar, o `AgentToolsTab.httpTools.test.tsx`.
- **`scripts/medicao/`:** o passo `frontend` do `suite.sh`, o `README.md` e o teste em `scripts/tests/test_medicao.py`.
- **Registros:** o `02-HISTORICO_E_STATUS.md` e o `CHANGELOG.md`.
- **Fora:** nenhum arquivo de produção do `apps/frontend`, nenhuma suíte .NET e nenhum arquivo de `libs/`.
- **Issues:** o PR leva `Closes #399` e `Closes #226`.

## Context

F4c4 da #357 (#399), opção (b) por decisão do dono (19/12/2026), fechando também a #226. Parte de `f556b52` (merge do
PR #401, a F4c3).

**Decisões do dono sobre a proposta (`cd08ed0`, 20/12/2026):**
- **O `AgentToolsTab.httpTools` entra nesta change (D6).** A causa é reproduzida antes da correção, a busca síncrona
  vira uma que espera o botão, e o guarda passa pelo `guarda.py`.
- **A digitação (L1 e L4):** colar, ou tirar o atraso do `user-event`, só onde o caso não afirma comportamento por
  tecla (máscara, validação durante a digitação, contador). Onde afirma, a digitação fica. O guarda de cada arquivo
  cobre o que o caso protege.
- **O React Query (L2, #226):** zerar a espera entre as tentativas no cliente de teste, sem desligar as tentativas, se
  o caso afirma quantas houve.
- **As transições do Mantine (L3):** medir primeiro o efeito de desligá-las no provedor de teste, num lugar só,
  inclusive sobre o `AgentToolsTab`, antes das correções por arquivo (D8).
- **A disputa entre processos:** medir o efeito do número de processos paralelos do Vitest (`maxWorkers`) sobre a
  duração dos casos na suíte e sobre a suíte inteira, com a CPU de cada rodada, antes de fixar o `testTimeout`. Se
  mudar o valor reduzir a razão suíte/sozinho sem alongar a suíte, propor a mudança com a medida (D9).
- **Os prazos** só são fixados depois das correções, pela medida com a pior CPU. Se a medida pedir mais de 60 s, o dono
  decide antes de fixar.
- **O `HttpToolOperationCreatePage`:** se a lentidão restante estiver em produção, a change para e leva ao dono.

**Os prazos de hoje** (`apps/frontend`):

| Prazo | Onde | Valor |
|---|---|---|
| `testTimeout` | `vite.config.ts:50` | 15 s |
| `hookTimeout` | não fixado (padrão do Vitest) | 10 s |
| `asyncUtilTimeout` | `src/test/setup.ts:16` | 5 s |
| prazos próprios | `KnowledgeBaseCreatePage.sync.test.tsx:375` (`findByText`, 12 s) e `:384` (caso, 20 s); `useConnectors.test.ts:70` (`waitFor`, 2 s) | — |

**A baseline desta change** (`f556b52`, worktree `399-baseline`, `suite.sh --ignorado-reprova`, 20/12/2026, 12:09):

- **Resultado:** 3498/3500, 0 ignorados, 375 s, **INCONCLUSIVA**.
- **A CPU:** largou com load 4,7 e CPU 100, sem contêiner. O `CPU_Speed_Limit` caiu a 32 em 75 s e ficou entre 32 e
  62 (mediana 48).
- **As duas reprovações:**
  - o `McpServerForm › OAuth client credentials, cadastro › corpo do pedido e resource desligado`: `Test timed out in
    15000ms` (15,15 s), um dos 7 de dezembro;
  - o `AgentToolsTab.httpTools › falha ao buscar as funções: …` (0,57 s, D6).
- **Os lentos:** 154 casos acima de 3 s, 74 acima de 5 s, 23 acima de 7,5 s e 13 acima de 10 s. O relatório, gerado
  sobre o JUnit pelo `rascunhos/lentos.py` (o rascunho do D4), está em
  `~/.cache/buteco-agents/frontend-casos-lentos/baseline/frontend-lentos.md`.

**A lista dos 14 arquivos** vem das saídas de dezembro (`levantamento.md` da F4c3 arquivada): todo arquivo com caso
acima de 7,5 s, com a CPU baixa. São 70 casos. Na baseline, com CPU 32, só 6 desses arquivos passaram de 7,5 s. A
lista não muda: o critério é a pior CPU observada, e a de dezembro foi 27.

## Goals / Non-Goals

**Goals:**

- encurtar os 14 arquivos pela causa medida, sem mudar o que cada caso afirma nem o nome dele;
- fixar o `testTimeout`, o `hookTimeout` e o `asyncUtilTimeout` por medida, com a origem registrada;
- listar os lentos em toda rodada do frontend, com aviso quando a folga de 5× acaba;
- provar que cada arquivo acelerado continua pegando o defeito que protege, e que um caso que trava reprova no prazo
  com o nome dele.

**Non-Goals:**

- **Mudança de produção.** Se a causa estiver num componente, a change para e leva o achado ao dono.
- Os arquivos fora da lista (de 3 a 7,5 s): ficam no relatório dos lentos.
- As suítes .NET.

## Decisions

### D1. A causa medida, por arquivo

**Como foi medido** (na proposta, 20/12/2026, 12:20-12:27):

- cada arquivo rodou sozinho, sob o lock das suítes, com load < 6 e CPU 100 do início ao fim;
- um instrumento fora do git (`rascunhos/perfil/`) mediu cada caso: um `setupFiles` extra com uma config de perfil;
- ele divide o custo do caso em:
  - `render`: o `render` do Testing Library;
  - cada método do `user-event`: `type`, `click`, `paste`, `clear`, com os caracteres digitados;
  - espera: o `waitFor` e o `findBy` fora do `user-event`, pelo `asyncWrapper`. Toda espera acima de 150 ms fica com
    a linha do teste;
  - o resto.
- **As saídas:** `~/.cache/buteco-agents/frontend-casos-lentos/perfil/` (`resumo.txt`, `resumo-categorias.md`, um
  `.jsonl` e um `.junit.xml` por arquivo).

**A razão entre a suíte e o caso isolado.** Nos 215 casos pareados acima de 200 ms, o tempo na suíte da baseline (CPU
32) dividido pelo tempo isolado (CPU 100) teve mediana de 5,5×, p90 de 8,0× e máximo de 11,7×. Um caso de 2 s isolado
chega a 15 s na suíte. Isso define o alvo: o custo que importa é o que se repete por caso (tecla, clique, espera de
transição), multiplicado pela contenção.

| Arquivo | Isolado: total / maior caso | Suíte (base, CPU 32) / dez (CPU 27) | Onde está o custo, isolado | Correção |
|---|---|---|---|---|
| `http-tools/pages/HttpToolOperationCreatePage` | 15,1 s / 1,79 s | 8,23 / 15,31 s | `click` 50% (166 cliques, 45 ms cada), `paste` 16%, espera 20% (Select e prévia) | L3 e L4. O texto já é colado. Se sobrar o custo do clique, ele é a renderização da página (produção): parar e levar ao dono |
| `knowledge-bases/pages/KnowledgeBaseCreatePage.sync` (#226) | 38,9 s / 7,25 s | 14,14 / 15,24 s | espera 32%: **6,9 s num caso só** (`:373`, as 3 novas tentativas do React Query, 1 + 2 + 4 s em relógio real) e 15 × 234 ms no fechamento do modal (`:210`). `type` 39% (2.106 caracteres, 7,2 ms cada) | L2, L1 e L3. Os prazos próprios de 12 s e de 20 s saem, porque a espera das tentativas some |
| `mcp-servers/components/McpServerForm` | 53,4 s / 2,22 s | 15,15 (estourou) / 15,15 s | `type` 82% (164 digitações, 3.245 caracteres, 13,4 ms cada) | L1 |
| `http-tools/pages/HttpToolCreatePage` | 7,1 s / 2,24 s | 13,02 / 15,10 s | `type` 81% (290 caracteres, 19,9 ms cada) | L1 |
| `http-tools/pages/HttpToolOperationEditPage` | 15,0 s / 0,94 s | 7,32 / 13,59 s | espera 53%: `:82` 6 × 244 ms (carga da página), `:257` e `:269` 3 × 240 ms (abrir e fechar o modal), `click` 30% (91 ms cada) | L3 e L4 |
| `users/components/InviteLinkPanel` | 5,6 s / 1,15 s | 4,84 / 13,38 s | `type` 63% (329 caracteres, 10,8 ms cada) | L1 |
| `channels/pages/ChannelCreatePage` | 5,8 s / 1,59 s | 6,79 / 12,40 s | `type` 68% (245 caracteres, 16,3 ms cada), espera 15% | L1 |
| `http-tools/pages/HttpToolEditPage` | 6,0 s / 0,84 s | 6,05 / 10,69 s | `type` 65% (212 caracteres, 18,4 ms cada), espera 19% | L1 e L3 |
| `models/pages/curationReachesAgentForm` | 1,6 s / 1,64 s | 10,06 / 10,36 s | `click` 35% (13, em dropdown), espera 34%, resto 22% | L3 e L4 |
| `mcp-servers/pages/McpServerEditPage` | 8,8 s / 0,98 s | 7,40 / 9,28 s | `type` 65% (345 caracteres, 16,7 ms cada), espera 13% | L1 |
| `agents/pages/AgentCreatePage` | 3,7 s / 1,47 s | 6,10 / 9,17 s | `type` 58% (126 caracteres, 17,0 ms cada), espera 18% | L1 |
| `knowledge-bases/components/KnowledgeBaseForm` | 10,3 s / 1,38 s | 9,75 / 9,14 s | `type` 91% (1.372 caracteres, 6,8 ms cada) | L1 |
| `channels/components/ChannelForm` | 3,1 s / 1,54 s | 6,28 / 8,36 s | `type` 51% (94 caracteres, 17,0 ms cada), `render` 24% | L1 |
| `agents/components/AgentForm` | 3,4 s / 1,45 s | 6,44 / 7,57 s | `type` 33% (51 caracteres, 22,2 ms cada), `render` 29% (primeiro caso do arquivo) | L1 |

**O MSW não entra:** nenhum dos 14 usa. As chamadas são `vi.mock` do módulo da API ou `fetch` instalado pelo caso.

### D2. As alavancas, todas só no teste

Cada alavanca entra num arquivo só depois de medida nele, isolado, antes e depois.

- **L1. Colar em vez de digitar** (`user.click(campo)` e `user.paste(texto)`), como já fazem os auxiliares
  `typeIn` do `HttpToolOperationCreatePage` e do `HttpToolOperationEditPage`.
  - **Não se aplica** quando o caso afirma o comportamento tecla a tecla: máscara, contador, validação a cada
    caractere, ou o estado entre duas teclas. Esses casos ficam com `type`, e o design registra quais são, por arquivo,
    no apply.
  - **Texto curto que não pesa** fica como está. O critério é medido: o caso sai do topo do arquivo.
- **L2. As novas tentativas sem espera.** Na #226, a `QueryClient` de teste mantém as três tentativas padrão e troca só
  o `retryDelay` por 0.
  - **O que o caso afirma continua:** o aviso só chega depois das tentativas, e até lá o seletor não marca nem avisa.
  - **Se o caso contar as tentativas,** a contagem continua igual.
  - A `QueryClient` de produção (`app/queryClient.ts`) não muda.
- **L3. O Mantine sem transição no teste.** O `renderAt` dos testes de `http-tools` já aceita `mantineEnv`. O
  `env="test"` do `MantineProvider` desliga as transições (modal, `Collapse`, dropdown).
  - **Ele também muda o portal.** Os casos que procuram dentro do diálogo (`within(dialog)`) são conferidos um a um.
  - **Se o `env="test"` quebrar uma consulta,** a alternativa é `transitionProps={{ duration: 0 }}` no tema de teste,
    pelo `theme` passado ao provider do teste.
- **L4. O `user-event` com `delay: null`.** Sem o `setTimeout` entre as ações, cada clique deixa de esperar um ciclo do
  relógio. Entra só onde a medida mostrar ganho.
  - **O `pointerEventsCheck` fica como está.** Desligá-lo deixaria de conferir que o elemento aceita o clique, e isso
    reduziria o que o caso verifica.

**Se uma alavanca exigir mudar uma asserção** (um texto, uma ordem, um nome), ela não entra naquele caso.

**O critério de parada pela produção:** se, depois das quatro alavancas, o maior custo de um arquivo for a renderização
do componente (o clique de 45 ms do editor de corpo, por exemplo), a change para e leva ao dono a medida e o componente.

### D3. Os prazos novos, pela medida

- **O `testTimeout`:**
  - **as rodadas:** pelo menos 5 do `apps/frontend` pelo `suite.sh --ignorado-reprova` sobre a árvore acelerada, mais
    a baseline;
  - **a medida:** o maior caso dessas rodadas, com a CPU mínima de cada uma;
  - **a conta:** 5× esse máximo, arredondado para cima em múltiplos de 5 s;
  - **a pior CPU:** é a mais baixa das rodadas. Se ela ficar acima de 27, a mínima de dezembro, o design registra a
    diferença como extrapolação, e não como medida.
  - **O valor de partida, uma estimativa, não uma decisão:** o maior caso isolado, depois da L1, deve cair abaixo de
    1 s. Com a razão máxima de 11,7×, isso dá menos de 12 s na suíte, e um prazo da ordem de 60 s. Se o máximo medido
    pedir mais de 60 s, o design registra o número e o dono decide antes de fixar.
- **O `hookTimeout`:** fixado com o mesmo valor do `testTimeout`. Os ganchos dos 14 arquivos só reiniciam dublês, e o
  JUnit não separa a duração do gancho. Um gancho que trava reprova pelo nome do gancho, e não pelo do caso.
- **O `asyncUtilTimeout`:**
  - **a medida:** o instrumento do D1 roda a suíte inteira em pelo menos 2 rodadas com a config de perfil, com a CPU
    registrada, e dá a maior espera única medida;
  - **a conta:** o maior entre os 5 s de hoje e 5× essa espera;
  - **o limite:** fica sempre menor que o `testTimeout`, para a espera que não acha o elemento reprovar com a mensagem
    dela ("Unable to find …") antes do prazo do caso.
- **Os prazos próprios:**
  - os 12 s e os 20 s da #226 saem com a L2. Se a medida mostrar que algum continua necessário, ele fica com a origem;
  - os 2 s do `useConnectors.test.ts` ficam de fora: o caso não está entre os 14, e ele espera uma falha sem nova
    tentativa.
- **Onde fica a origem:** um comentário curto junto de cada valor, aqui no design e no `02`. Ele traz o máximo medido,
  a CPU da rodada e a folga.

### D4. O relatório dos casos mais lentos

- **Onde fica:** `apps/frontend/src/test/slowestCasesReporter.ts`, um reporter do Vitest registrado no `vite.config.ts`
  ao lado do `default`.
  - **Quem o usa:** o `npm test` local e o `suite.sh`.
  - **Por que no Vitest:** a #226 pede que a suíte não engorde sem ninguém ver, e quem roda a suíte vê o relatório sem
    precisar do roteiro.
- **O que mostra**, no fim de toda rodada:
  - os 10 casos mais lentos, com a duração, o arquivo e o nome;
  - todo caso acima de 1/5 do `testTimeout`, com a linha `AVISO: <n> caso(s) acima de 1/5 do testTimeout (<x> s): a
    folga de 5× do prazo acabou para eles`.
- **O limite que avisa:** 1/5 do `testTimeout`. Ele é lido da config resolvida, e não de uma constante, e é a mesma
  regra de folga que fixou o prazo.
  - **O aviso não reprova a rodada.** Quem decide o que fazer é a regra da trilha. Na F4d, o caso passa a candidato a
    aceleração.
- **A lógica de escolha** (ordenar, cortar os 10 do topo, filtrar pelo limite) fica numa função pura exportada. O
  `slowestCasesReporter.test.ts` a testa: ordem, empate, nenhum caso acima do limite, caso reprovado na lista.
- **No `suite.sh`:**
  - a linha de comando do passo `frontend` troca os `--reporter` explícitos por `default`, `junit` e o reporter novo.
    Isso só acontece quando o arquivo existe no worktree, para o roteiro continuar medindo baselines antigas;
  - o bloco do relatório vai do `frontend.log` para `frontend-lentos.txt`;
  - o estado ganha a linha `lentos: maior <s> s (<arquivo> › <caso>); <n> acima de 1/5 do testTimeout`. Sem o
    reporter, a linha diz `lentos: sem o reporter neste worktree`.
- **O teste do roteiro:** `scripts/tests/test_medicao.py`, um caso do recorte do bloco e da linha do estado, com um log
  de exemplo.

### D5. Os guardas

Todos são provados pelo `guarda.py`, com 3/3 com o defeito e 3/3 revertido. A tabela fica em `rascunhos/guardas.json`,
fora do git, e vai para o cache antes do worktree ser removido. O trecho exato de cada defeito é fixado no apply,
depois da aceleração, sobre o caso já acelerado.

**Um defeito por arquivo acelerado.** O defeito fica no código de produção que o caso protege, e o caso acelerado tem
de reprovar:

| Arquivo | Caso | Defeito |
|---|---|---|
| `HttpToolOperationCreatePage` | a ordem da árvore no corpo da prévia, e o JSON mostrado na ordem da resposta | o corpo da prévia sai com as chaves em ordem alfabética |
| `KnowledgeBaseCreatePage.sync` (#226) | listagem de bases indisponível: o seletor avisa e não desabilita nenhuma pasta | o seletor ignora a falha da listagem de bases e não avisa |
| `McpServerForm` | corpo do pedido e resource desligado | o `resource` vai ligado por padrão |
| `HttpToolCreatePage` | OAuth: o resource vai desligado por padrão | o mesmo, no formulário da Ferramenta |
| `HttpToolOperationEditPage` | trocar para Modelo abre o aviso antes do PUT, e Voltar não envia | o salvar não pergunta antes de descartar o segredo gravado |
| `InviteLinkPanel` | mostra o link, a validade e o aviso de que não aparece de novo | a validade mostra a data de criação no lugar da de expiração |
| `ChannelCreatePage` | em sucesso, navega para o detalhe do canal criado e notifica sucesso | o sucesso navega para a lista no lugar do detalhe |
| `HttpToolEditPage` | com a URL de token mudada e o secret em branco, o teste fica desabilitado com a nota do Admin | o botão de teste ignora a troca da URL de token |
| `curationReachesAgentForm` | habilitar aparece, e retirar some, nas opções do formulário de novo agente | a curadoria não invalida a consulta dos provedores |
| `McpServerEditPage` | Operador muda a URL de token e informa o secret: o PUT sai com o secret | o PUT sai sem o secret informado |
| `AgentCreatePage` | em sucesso, navega para o detalhe do agente criado e notifica sucesso | o pedido de criação perde um campo digitado |
| `KnowledgeBaseForm` | envia nome e descrição preenchidos | a descrição não vai no envio |
| `ChannelForm` | cadastro de canal WAHA com sucesso envia credential serializado em JSON | a credencial vai como objeto, e não serializada |
| `AgentForm` | chama onSubmit com os valores quando o formulário é válido | o envio perde um campo digitado |

**Onde a L1 trocou `type` por `paste`,** o defeito do arquivo é escolhido num campo que passou a ser colado, para
provar que o caso colado ainda pega o envio errado.

**O prazo** (no apply, os dois passaram a um arquivo próprio, `src/test/prazos.test.tsx`; veja "Os guardas do prazo"
em "Fechamento"). A forma proposta, abaixo, punha o caso no `src/test/fakeLocks.test.ts` só durante a rodada do guarda:

- **g-trava:** o caso `guarda do prazo: um caso que trava reprova pelo testTimeout`, cuja promessa nunca se resolve.
  - **O esperado:** ele reprova com `Test timed out in <testTimeout>ms` e com o nome dele na saída. Os outros 3.500
    casos aprovam, e a rodada termina dentro do limite do `limites-suite.txt`.
  - **A rodada:** o `guarda.py` aceita a reprovação só daquele nome.
- **g-espera:** o caso `guarda da espera: um findBy que nunca acha reprova pelo asyncUtilTimeout`.
  - **O esperado:** ele reprova com `Unable to find`, numa duração menor que o `testTimeout`.
  - **O que prova:** o `asyncUtilTimeout` ficou menor que o prazo do caso.

### D6. O achado da baseline: `AgentToolsTab.httpTools` (entra, decisão do dono)

- **O caso:** `falha ao buscar as funções: a falha na linha, e "Tentar novamente" repete só a dela` (linha 305).
- **O que reprovou:** em 0,57 s, com CPU 32, o `getByRole('button', { name: 'Tentar novamente' })` síncrono, da linha
  319. O `findByText` da linha 316 já tinha achado o texto da falha.
- **O componente:** os dois ficam no mesmo `Alert`, dentro do `Collapse` do `AgentHttpToolRow.tsx:134-151`.
- **A hipótese:** o `Collapse` ainda em transição deixa o conteúdo inacessível para a consulta por papel. O
  `getByText` não filtra a acessibilidade.
- **Nas saídas guardadas:** a reprovação só aparece nas rodadas de defeito da `aba-ferramentas-do-agente`. Fora delas,
  esta é a primeira.
- **Decisão do dono:** entra nesta change.
  - **Antes de corrigir:** reproduzir a causa com o `Collapse` segurado em transição.
  - **A correção:** `findByRole` para o botão.
  - **O guarda:** o botão sem o `onClick`, que tem de reprovar.

### D8. As transições do Mantine num lugar só, medidas antes

Antes das correções por arquivo, o efeito de desligar as transições é medido num lugar só: o tema dos testes ou o
`MantineProvider` de teste.
- **As rodadas:** os 14 arquivos e o `AgentToolsTab.httpTools`, isolados, com e sem as transições, e a suíte inteira
  uma vez.
- **Se o ganho for real e nenhuma asserção mudar,** a mudança fica nesse lugar único, e a L3 sai das correções por
  arquivo.
- **Se quebrar consultas** (portal, `within(dialog)`), a medida fica registrada, e a L3 volta a ser por arquivo.

### D9. Os processos paralelos do Vitest, medidos antes do prazo

Hoje o Vitest usa o padrão de processos: núcleos menos 1, ou seja 11 numa máquina de 12.
- **As rodadas:** a suíte inteira com alguns valores de `maxWorkers` (por exemplo 11, 8, 6 e 4), pelo `suite.sh`
  numa variante que passa o valor, com a CPU de cada rodada.
- **O que se compara:** a duração da suíte, o maior caso, e a razão suíte/sozinho dos casos dos 14 arquivos.
- **Quando muda:** só se um valor reduzir a razão sem alongar a suíte. Nesse caso, a mudança é proposta ao dono com a
  medida, antes de fixar o `testTimeout`.

### D10. O guarda no frontend pelo `guarda.py` (acrescentado no apply)

O `guarda.py` só rodava suítes .NET: o `filt-` e o `build-` do `suite.sh` não existiam para o frontend. Os guardas
desta change passam pelo `guarda.py`, por decisão do dono. Para isso, três mudanças:
- **O `suite.sh`:** aceita o passo `filt-frontend`, que roda o Vitest só nos arquivos de teste do `FILTRO` (relativos a
  `apps/frontend`). O `build-frontend` continua recusado.
- **O `guarda.py`:** com a suíte `frontend`, não roda build e lê o JUnit (`filt-frontend.junit.xml`).
- **O nome do caso no JUnit:** é `<arquivo> > <describe> > <caso>`. O caso da tabela casa com o começo do último
  segmento, inclusive com parênteses no nome.

Os testes ficam no `scripts/tests/test_medicao.py`:
- o `filt-frontend` passa só os arquivos do filtro;
- o `build-frontend` continua recusado;
- o guarda do frontend não roda build e lê o JUnit;
- o .NET continua com build;
- o `casa()` com nomes do JUnit.

## Medidas do apply

### D6 reproduzido (tarefa 1.3)

**O mecanismo** (Mantine 9, `@mantine/hooks`, `use-collapse.mjs`):
- ao expandir, o `aria-hidden` cai na hora;
- o `display: none` dos estilos de recolhido só sai no `requestAnimationFrame` seguinte;
- a resposta do dublê chega antes desse quadro quando a CPU está estrangulada;
- o `getByText` acha o texto, porque não filtra a acessibilidade, e o `getByRole` não acha o botão.

**A reprodução:** o `requestAnimationFrame` atrasado em 500 ms, só nesse caso.

| Com o atraso | Resultado |
|---|---|
| `getByRole` (o caso antigo) | reprovou 3/3 com a mensagem da baseline: `Unable to find an accessible element with the role "button" and name "Tentar novamente"`, em 395 a 411 ms |
| `findByRole` | aprovou 3/3 |

- **O que ficou guardado:** o diff da reprodução, em `~/.cache/buteco-agents/frontend-casos-lentos/repro-d6/`. O
  arquivo foi restaurado, com o `shasum` conferido.
- **A correção:** `await linhaA.findByRole(...)`, na linha 319.
- **O guarda g-d6:** o botão sem o `onClick`, provado.

### D8: as transições desligadas num lugar só (tarefa 1.2)

- **Por que o reduced motion:** o `env="test"` do Mantine 9 só desliga a `Transition` e o portal, e não o `Collapse`.
  Desligar as duas exige o `theme.respectReducedMotion` com a mídia `prefers-reduced-motion: reduce`.
- **Onde ficou:** no `src/test/setup.ts`, num lugar só:
  - um `vi.mock('../theme')` acrescenta `respectReducedMotion: true` ao tema, só na suíte;
  - o `matchMedia` falso responde à mídia `prefers-reduced-motion: reduce`;
  - o `src/theme.ts` não muda.
- **A prova de que pega:** o D6 com o rAF atrasado e o `getByRole` antigo aprova 3/3.
- **O efeito, isolado** (CPU 100): pequeno, só nas esperas. A do `KnowledgeBaseCreatePage.sync` cai de 12,4 para 8,1 s,
  e a do `HttpToolOperationEditPage` de 8,0 para 6,8 s.
- **O efeito na suíte** (`d8-suite`, a mesma CPU mínima 32 da baseline):
  - 3500/3500, 0 ignorados, APROVADA;
  - a soma dos casos cai de 2.040 para 1.745 s;
  - os casos acima de 7,5 s caem de 23 para 16, e os acima de 10 s de 13 para 7;
  - o maior caso cai de 15,15 s (estourou) para 13,01 s.
- **Nenhuma asserção mudou,** então a L3 por arquivo saiu das correções.

### As alavancas por arquivo (tarefas 3.1 a 3.14)

**L1: colar em vez de digitar**, pelo `rascunhos/cola.py`, com o auxiliar `typeIn` (clique e colagem) em cada arquivo:

| Arquivo | Trocas |
|---|---|
| `McpServerForm` | 88 |
| `KnowledgeBaseForm` | 15 |
| `McpServerEditPage` | 10 |
| `HttpToolCreatePage` | 9 |
| `ChannelForm` | 8 |
| `HttpToolEditPage` | 6 |
| `ChannelCreatePage` | 5 |
| `AgentForm` | 4 |
| `InviteLinkPanel` | 3 |
| `AgentCreatePage` | 3 |
| `KnowledgeBaseCreatePage.sync` | 2 |

**Ficaram com `type`:**
- o `McpServerForm › a prévia acompanha o nome do header digitado, e sem nome mostra o marcador`, que afirma o
  acompanhamento entre partes digitadas;
- os 5 casos do `KnowledgeBaseForm` que leem o contador (`description-char-count`), por decisão do dono:
  - `avisa sobre descrição curta sem bloquear o salvamento`;
  - `não avisa quando a descrição passa do limite curto`;
  - `o sinal de descrição curta não afirma nada…`;
  - `descrição acima do piso não recebe selo de aprovação`;
  - `não emite veredito de generalidade…`.

**L2 (#226):**
- **O que mudou:** a `QueryClient` de teste ficou com `retryDelay: 0`, e os prazos próprios de 12 s e de 20 s saíram.
- **As tentativas continuam:** uma asserção temporária contou 4 `GET /knowledge-bases` (a original e as três novas
  tentativas). O arquivo foi restaurado.

**L4 (`delay: null`), medida e descartada:** sem ganho no `HttpToolOperationCreatePage` (12,5 → 11,9 s), no
`HttpToolOperationEditPage` (10,7 → 11,9 s) nem no `curationReachesAgentForm` (1,4 → 1,4 s).

**Antes e depois, isolado** (CPU 100; o total do arquivo e o maior caso; `perfil` → `perfil-l12`):

| Arquivo | Total (s) | Maior caso (s) |
|---|---|---|
| `McpServerForm` | 53,4 → 15,7 | 2,22 → 0,51 |
| `KnowledgeBaseCreatePage.sync` (#226) | 38,9 → 13,2 | 7,25 → 0,69 |
| `HttpToolOperationCreatePage` | 15,1 → 12,5 | 1,79 → 1,46 |
| `HttpToolOperationEditPage` | 15,0 → 10,7 | 0,94 → 0,60 |
| `KnowledgeBaseForm` | 10,3 → 4,4 | 1,38 → 1,03 |
| `McpServerEditPage` | 8,8 → 3,3 | 0,98 → 0,40 |
| `HttpToolCreatePage` | 7,1 → 2,3 | 2,24 → 0,57 |
| `HttpToolEditPage` | 6,0 → 2,4 | 0,84 → 0,38 |
| `ChannelCreatePage` | 5,8 → 2,8 | 1,59 → 0,87 |
| `InviteLinkPanel` | 5,6 → 2,9 | 1,15 → 0,83 |
| `AgentCreatePage` | 3,7 → 1,9 | 1,47 → 0,80 |
| `AgentForm` | 3,4 → 2,2 | 1,45 → 0,63 |
| `ChannelForm` | 3,1 → 1,8 | 1,54 → 0,65 |
| `curationReachesAgentForm` | 1,6 → 1,4 | 1,64 → 1,38 |
| `AgentToolsTab.httpTools` | — → 3,9 | — → 0,28 |

### O `HttpToolOperationCreatePage`: o custo restante está em produção (parado, decisão do dono)

Depois do D8, o arquivo segue com 12,5 s isolado e o maior caso com 1,46 s. As medidas:
- **O perfil:** `click` 47% (166 cliques, 42 a 45 ms cada) e `paste` 18% (85 colagens, 31 ms cada). Uma colagem é um
  evento só, e mesmo assim custa 31 ms.
- **O `pointerEventsCheck: 0`,** como diagnóstico e sem ser adotado: não muda nada (42 ms por clique, 14,9 s no total).
  O custo não é do `user-event`.
- **O `Profiler` do React** em volta da página, numa cópia temporária do `renderAt`, restaurada depois:
  - 512 commits nos 26 casos, com 5,8 s de renderização da própria página;
  - até 65 ms por commit;
  - o pior caso (`a ordem da árvore no corpo da prévia…`) tem 45 commits e 759 ms de render.

O resto do tempo é trabalho de DOM disparado por essas renderizações. Pelo D2, a change parou neste arquivo e levou a
medida ao dono.

### D9: os processos paralelos (tarefa 4.0)

A suíte inteira foi rodada pelo `suite.sh`, com `MEDICAO_FRONTEND_ARGS=--maxWorkers=N`, sobre a árvore com D8, L1, L2,
D6 e o reporter. Foram duas séries, em ordens opostas: 11, 8, 6, 4 e depois 4, 6, 8, 11. Todas deram 3506/3506, 0
ignorados, APROVADA. A razão suíte/sozinho é medida contra o `perfil-l12`, em 147 casos.

| `maxWorkers` | Duração da suíte | CPU mín. / mediana | Maior caso | Soma dos casos | Casos > 3 s | Razão (mediana / p90 / máx.) |
|---|---|---|---|---|---|---|
| 11 (padrão, núcleos − 1) | 303 / 207 s | 39 / 51 e 53 / 100 | 9,65 s (`passwordChangeLogout`) / 4,90 s | 1.292 / 892 s | 37 / 6 | 4,4 / 7,6 / 14,3 e 3,1 / 3,8 / 5,0 |
| 8 | 247 / 210 s | 41 / 67 e 51 / 100 | 3,68 / 3,69 s | 711 / 666 s | 3 / 3 | 2,4 / 3,0 / 4,0 e 2,3 / 3,0 / 4,4 |
| 6 | 221 / 226 s | 44 / 65 e 44 / 58 | 3,38 / 3,67 s | 510 / 523 s | 1 / 1 | 1,7 / 2,1 / 2,6 e 1,6 / 2,1 / 2,7 |
| 4 | 219 / 225 s | 53 / 100 e 53 / 100 | 2,10 / 1,93 s | 351 / 353 s | 0 / 0 | 1,2 / 1,5 / 2,1 e 1,2 / 1,5 / 2,3 |

**O que a tabela mostra:**
- **Com 11,** o resultado depende de quanto a CPU cai:
  - com mínima 39, foram 303 s e um caso de 9,65 s;
  - com mínima 53, foram 207 s e um caso de 4,90 s.
- **Com 4,** as duas rodadas ficam iguais (219 e 225 s, maior caso de cerca de 2 s), e a CPU não passou de 53 para
  baixo. Menos processos aquecem menos a máquina.
- **A duração com 4** fica entre as duas de 11: mais curta que a de 303 s, e 9% mais longa que a de 207 s.

A mudança do `maxWorkers` vai ao dono com esta medida antes de fixar o `testTimeout`, como ele decidiu.


## Decisões do dono sobre o apply (`60eb491`, 20/12/2026) e o fechamento

**As decisões:**
- **O `HttpToolOperationCreatePage`:** o custo atual fica aceito nesta change. A renderização da página inteira a cada
  evento foi para a **#402** (débito técnico, `apps/frontend`, fora da trilha e sem prazo), com a medida do `Profiler`.
  O guarda do arquivo continua obrigatório: o `g-opcreate`, provado.
- **O `maxWorkers: 4`** no `vite.config.ts`, com a medida do D9 no comentário, e a nota de que o valor é desta máquina
  e deve ser medido de novo em outra.
- **Os prazos:**
  - o `testTimeout` é o maior entre os 15 s de antes e 5× o maior caso das rodadas com `maxWorkers: 4` e a pior CPU;
  - o `hookTimeout` é igual a ele;
  - o `asyncUtilTimeout` fica menor que ele.

### Os prazos fixados

**As rodadas com `maxWorkers: 4`:**

| Rodada | CPU mín. | Maior caso | Maior espera única |
|---|---|---|---|
| `d9-w4` (`suite.sh`) | 53 | 2,10 s | — |
| `d9b-w4` (`suite.sh`) | 53 | 1,93 s | — |
| `perfil-espera-1` (suíte inteira, com o instrumento) | **27** | **4,76 s** (`HttpToolOperationCreatePage`) | **998 ms** (`KnowledgeBaseDetailPage.delete.test.tsx:151`) |
| `perfil-espera-2` (suíte inteira, com o instrumento) | 44 | 2,38 s (`curationReachesAgentForm`) | 609 ms |
| fechamento (`suite.sh`) | 51 | 2,04 s (`curationReachesAgentForm`) | — |

| Prazo | Antes | Agora | Origem |
|---|---|---|---|
| `testTimeout` | 15 s | **25 s** | 5 × 4,76 s = 23,8 s, arredondado para cima em múltiplo de 5 s; é maior que os 15 s |
| `hookTimeout` | 10 s (padrão do Vitest, não fixado) | **25 s** | igual ao `testTimeout` |
| `asyncUtilTimeout` | 5 s | **5 s** (mantido) | 5 × 998 ms = 4,99 s; fica menor que o `testTimeout` |

- **A pior CPU medida passou a 27,** a mesma mínima de dezembro, numa rodada com o instrumento de perfil, que deixa os
  casos um pouco mais lentos: é o lado conservador. A folga está medida até CPU 27. Abaixo disso, é extrapolação.
- **O `asyncUtilTimeout` é o prazo com menos sobra da suíte:** folga de 5,01× (5 s sobre os 998 ms medidos com o
  instrumento ligado e CPU 27). Se a F4d reprovar com "Unable to find", ele é o primeiro a olhar.
- **A previsão do D3 de chegar a cerca de 60 s** não se confirmou: o `maxWorkers: 4` derrubou a razão suíte/sozinho.
- **A origem** está no comentário junto de cada valor: o `vite.config.ts` e o `src/test/setup.ts`.

### Os guardas

Todos pelo `guarda.py`, com 3/3 com o defeito e 3/3 revertido, e os trechos em `rascunhos/guardas.json`:

- **Os 15 por arquivo:** `g-mcpform`, `g-kbsync`, `g-opcreate`, `g-httpcreate`, `g-opedit`, `g-invite`,
  `g-channelcreate`, `g-httpedit`, `g-curation`, `g-mcpedit`, `g-agentcreate`, `g-kbform`, `g-channelform`,
  `g-agentform` e `g-d6`. Cada um é um defeito no código de produção que o caso protege. Onde a L1 entrou, o defeito
  mexe num campo colado.
  - **Nota de cada um:** o `g-curation` usa `refetchOnMount: false` em `useProvidersQuery`. Tirar só a invalidação não
    reprova, porque o `staleTime` padrão já relê a consulta ao montar.
  - **Outros casos reprovaram junto** no `g-agentform` e no `g-kbform`: casos do mesmo arquivo que leem o mesmo campo.
- **Os guardas do prazo,** em `src/test/prazos.test.tsx`: dois casos permanentes, cuja espera chega. O defeito troca a
  espera por uma que nunca termina.
  - **A primeira forma** (o caso só durante o guarda, no `fakeLocks.test.ts`) reprovou como esperado, mas o
    `guarda.py` a deu como não provada: o caso ficava ausente na fase revertida. A saída está em
    `guardas/g-*-tentativa1`.
  - **g-trava:** a promessa que nunca resolve reprova em 25,0 s com `Test timed out in 25000ms`, 3/3. O outro caso do
    arquivo aprova na mesma rodada, então a suíte segue.
  - **g-espera:** o `findByText` de um texto ausente reprova em 5,0 s com `Unable to find an element with the text`,
    3/3, antes do `testTimeout`.

### Fechamento (`suite.sh --ignorado-reprova`, código 0)

| Suíte | Resultado | Duração | CPU mín. / mediana |
|---|---|---|---|
| `frontend` | 3508/3508, 0 ignorados, APROVADA | 236 s | 51 / 59 |
| `scripts` | 86/86, APROVADA | 29 s | — |
| `scripts`, depois do D11 | 90/90, APROVADA | 34 s | — |

- **O seletor** escolheu `check-docs`, `scripts-testes`, `fe-tsc`, `fe-lint` e `fe-completa`. Todos deram código 0.
- **Os nomes** (pelo `compare-trx.py`, que passou a ler o JUnit, como multiconjunto de nome e resultado; a saída
  está em `fechamento/compare-trx-frontend.txt`):
  - os 3.500 casos da baseline estão no fechamento, sem caso sem par;
  - entram 8 novos: os 6 do reporter e os 2 do `prazos.test.tsx`;
  - só mudaram de resultado os dois que reprovaram na baseline, de `Failed` para `Passed`: o
    `McpServerForm › corpo do pedido e resource desligado` e o `AgentToolsTab.httpTools › falha ao buscar as funções…`.
- **O relatório dos lentos do fechamento:** o maior caso tem 2,04 s (`curationReachesAgentForm`), e nenhum passa de
  1/5 do `testTimeout` (5 s). Na baseline, eram 154 casos acima de 3 s, e agora são 0.

### Os 15 arquivos, antes e depois

| Arquivo | Maior caso, dez. (CPU 27-32) | Maior caso, baseline (CPU 32) | Maior caso, fechamento (CPU 51) | Isolado: total | Isolado: maior caso | Correção |
|---|---|---|---|---|---|---|
| `HttpToolOperationCreatePage` | 15,31 s | 8,23 s | 1,83 s | 15,14 → 12,53 s | 1,79 → 1,46 s | (D8; resto em produção, #402) |
| `KnowledgeBaseCreatePage.sync` | 15,24 s | 14,14 s | 0,83 s | 38,90 → 13,20 s | 7,25 → 0,69 s | L1, L2 |
| `McpServerForm` | 15,15 s | 15,15 s | 0,69 s | 53,38 → 15,66 s | 2,22 → 0,51 s | L1 |
| `HttpToolCreatePage` | 15,10 s | 13,02 s | 0,71 s | 7,11 → 2,27 s | 2,24 → 0,57 s | L1 |
| `HttpToolOperationEditPage` | 13,59 s | 7,32 s | 0,82 s | 14,96 → 10,73 s | 0,94 → 0,60 s | (D8) |
| `InviteLinkPanel` | 13,38 s | 4,84 s | 0,81 s | 5,64 → 2,93 s | 1,15 → 0,83 s | L1 |
| `ChannelCreatePage` | 12,40 s | 6,79 s | 1,07 s | 5,85 → 2,76 s | 1,59 → 0,87 s | L1 |
| `HttpToolEditPage` | 10,69 s | 6,05 s | 0,57 s | 6,02 → 2,35 s | 0,84 → 0,38 s | L1 |
| `curationReachesAgentForm` | 10,36 s | 10,06 s | 2,04 s | 1,64 → 1,38 s | 1,64 → 1,38 s | (D8) |
| `McpServerEditPage` | 9,28 s | 7,40 s | 0,54 s | 8,84 → 3,32 s | 0,98 → 0,40 s | L1 |
| `AgentCreatePage` | 9,17 s | 6,10 s | 1,20 s | 3,68 → 1,86 s | 1,47 → 0,80 s | L1 |
| `KnowledgeBaseForm` | 9,14 s | 9,75 s | 1,16 s | 10,33 → 4,38 s | 1,38 → 1,03 s | L1 (5 casos do contador com type) |
| `ChannelForm` | 8,36 s | 6,28 s | 0,96 s | 3,12 → 1,78 s | 1,54 → 0,65 s | L1 |
| `AgentForm` | 7,57 s | 6,44 s | 0,95 s | 3,42 → 2,17 s | 1,45 → 0,63 s | L1 |
| `AgentToolsTab.httpTools` | — | 1,25 s | 0,36 s | — → 3,95 s | — → 0,28 s | D6 (findByRole) |

Nesta tabela:
- o "Isolado" é o arquivo sozinho com CPU 100, no perfil da proposta e no do apply (depois da L1, da L2 e do D8);
- a coluna de dezembro vem do `levantamento.md` da F4c3;
- (D8) quer dizer que a correção do arquivo foi só a geral, as transições desligadas num lugar só.

### D11. O `compare-trx.py` lê o JUnit (decisão do dono antes do archive, 21/12/2026)

A comparação de nomes do fechamento tinha sido feita por um script avulso. Por decisão do dono, ela passa ao roteiro, e
a F4d vai usá-lo em todas as suítes:
- **O formato:** o `compare-trx.py` lê dois `.trx` ou dois JUnit do Vitest, e o formato sai da raiz do XML.
- **O nome no JUnit:** `<arquivo> > <caso>`, como no `contagem.py`.
- **O resultado:** no vocabulário do `.trx` (Passed, Failed, NotExecuted).
- **Formatos misturados:** saem com 2.
- **Os testes:** a classe `CompareJunit` do `test_medicao.py`.
- **O guarda g-compare-junit:** o leitor lendo só o primeiro arquivo (`testsuite`) do JUnit faz o
  `test_caso_sumido_do_segundo_arquivo_aparece_sem_par` reprovar. Provado pelo `guarda.py`, com 3/3 com o defeito e 3/3
  revertido.

A comparação do fechamento, refeita com ele, deu o mesmo resultado do script avulso:
- **Os nomes:** nenhum nome da baseline sem par.
- **As duas linhas "sem par (nome, resultado)":** são os dois casos que passaram de `Failed` a `Passed`.
- **Os 10 "novos":** os 8 casos novos e esses dois com o resultado novo.

### D7. Nomes e fechamento

- **Nomes:** os casos da baseline continuam com o mesmo nome e o mesmo resultado. A comparação é por nome, sobre o
  JUnit, contra os 3.500 casos da baseline.
- **Os novos:** os 6 casos do `slowestCasesReporter.test.ts` e os 2 do `prazos.test.tsx` (os pontos de apoio do g-trava
  e do g-espera). Em `scripts`, os 7 do `test_medicao.py`.
- **Os guardas do D5:** os casos deles só existem na rodada do guarda.
- **Pronto quando:**
  - o `apps/frontend`, e o que o seletor escolher, passam pelo `suite.sh --ignorado-reprova` com código 0;
  - o PR leva `Closes #399` e `Closes #226`.

### Árvore de pastas

```
apps/frontend/
  vite.config.ts                         testTimeout, hookTimeout, reporter
  src/test/
    setup.ts                             asyncUtilTimeout
    slowestCasesReporter.ts              novo
    slowestCasesReporter.test.ts         novo
  src/features/
    agents/components/AgentForm.test.tsx
    agents/pages/AgentCreatePage.test.tsx
    channels/components/ChannelForm.test.tsx
    channels/pages/ChannelCreatePage.test.tsx
    http-tools/pages/HttpToolCreatePage.test.tsx
    http-tools/pages/HttpToolEditPage.test.tsx
    http-tools/pages/HttpToolOperationCreatePage.test.tsx
    http-tools/pages/HttpToolOperationEditPage.test.tsx
    knowledge-bases/components/KnowledgeBaseForm.test.tsx
    knowledge-bases/pages/KnowledgeBaseCreatePage.sync.test.tsx
    mcp-servers/components/McpServerForm.test.tsx
    mcp-servers/pages/McpServerEditPage.test.tsx
    models/pages/curationReachesAgentForm.test.tsx
    users/components/InviteLinkPanel.test.tsx
    agents/components/AgentToolsTab.httpTools.test.tsx
scripts/medicao/
  suite.sh                               passo frontend: reporter e frontend-lentos.txt
  README.md
scripts/tests/test_medicao.py
openspec/changes/archive/2026-12-21-frontend-casos-lentos/rascunhos/   fora do git: perfil/, lentos.py, guardas.json
```

Nada em `libs/`. Nenhuma versão de biblioteca muda: o Vitest 4, o Testing Library e o `user-event` 14 já estão no
`package.json`.

## Risks / Trade-offs

- **A L1 pode esconder um defeito que só aparece tecla a tecla.** A mitigação é dupla: os casos que afirmam esse
  comportamento ficam com `type`, e o guarda do arquivo usa um campo colado.
- **A L3 muda o portal do Mantine.** A mitigação: os casos são conferidos um a um, e a alternativa é a duração zero no
  tema de teste.
- **O prazo maior** pode deixar um caso realmente travado ocupar o worker por mais tempo. O g-trava mostra quanto, e a
  suíte continua dentro do limite do `limites-suite.txt`.
- **A pior CPU pode não aparecer nas rodadas do apply.** A CPU 27 de dezembro pode não se repetir. O design registra a
  CPU de cada rodada, e o que vier abaixo dela é extrapolação, como manda a regra da F4c2.
- **O reporter acrescenta saída a todo `npm test`:** cerca de 12 linhas.

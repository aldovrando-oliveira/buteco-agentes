Toda tarefa roda em `apps/frontend`, salvo as de `docs/` (grupo 8) e as do fechamento (grupo 10).
Nenhuma tarefa toca `apps/api`, `apps/workers`, `apps/inbox` nem `apps/connectors`. Se uma tarefa
descobrir que a tela precisa de dado que as rotas da #296 não servem: **parar**, abrir issue e
registrar no `design.md` (convenções 1, 9 e 23).

## 1. Base e baseline

- [x] 1.1 (`apps/frontend`) `npm ci` no worktree da change e no da baseline
  (`.claude/worktrees/baseline-297`, destacado em `00e5afc`). Conferir a carga da máquina antes de
  medir (a suíte reprova com a VM do Podman carregada).
- [x] 1.2 (`apps/frontend`) Medir na baseline `npm run lint`, `npm run build` e `npx vitest run`, e
  registrar aqui os números medidos (arquivos e casos), nunca de memória.
  **Medido em 25/11/2026, baseline `00e5afc` (`.claude/worktrees/baseline-297`):** `lint` e `build`
  verdes; `vitest` **207 arquivos, 2820 casos, 2820 aprovados**.

## 2. Feature `models`: API, consultas e textos

- [x] 2.1 (`apps/frontend`) `features/models/types.ts` e `api/modelsApi.ts`: `request<T>`/`ApiError`
  da feature com `sessionFetch`; `listCurated`, `listVendorModels`, `enableModel`, `retireModel`
  (`?model=` com `encodeURIComponent`); leitores de `code` e de `vendorStatus` que distinguem
  `null` escrito de campo ausente (D1). Testes com o JSON bruto da forma que o `apps/api` serializa
  (`ProviderCurationResponses.cs`, `ProviderCurationErrors.cs`), inclusive id com `/` e `&` (R7).
- [x] 2.2 (`apps/frontend`) `features/models/vendorState.ts`: resposta ou erro → estado do painel,
  pela tabela da D4. Testes de cada linha, do `detail` ignorado (R2) e do `502` sem `vendorStatus`.
- [x] 2.3 (`apps/frontend`) `features/models/modelsTexts.ts`: nomes e artigos por id (M4), critério
  por `filter` com o desconhecido sem texto (R9), erro por estado (M3), plurais, textos de
  confirmação e de sucesso por `configured` (M1, conforme a resposta do dono à Q1). Testes,
  inclusive os negativos.
- [x] 2.4 (`apps/frontend`) `features/models/queryKeys.ts` e `api/useModels.ts`: a lista curada; as
  opções com `enabled` pelo painel aberto, `staleTime: 0`, `gcTime: 0`, sem `retry`; as mutações de
  habilitar e retirar que invalidam `['models','curated']` e `PROVIDERS_KEY` (D3, D5). Testes das
  invalidações (R1).

## 3. `GET /providers` sem cache eterno e a regra do selo

- [x] 3.1 (`apps/frontend`) `features/agents/api/useProviders.ts`: tirar `staleTime: Infinity`,
  exportar `PROVIDERS_KEY`, comentário com a causa (premissa da D1 de
  `frontend-selecao-provider-modelo` desfeita pela #296). Teste de que remontar com a consulta
  obsoleta chama `GET /providers` de novo (R1).
- [x] 3.2 (`apps/frontend`) `features/agents/utils/modelAvailability.ts` com a regra da D5 e teste
  de cada ramo, inclusive os três `false` de "não sei" e o de reconfiguração (R6).

## 4. Página Modelos

- [x] 4.1 (`apps/frontend`) `components/EnabledModelsTable.tsx`: tabela, contagem, confirmação na
  linha (uma por vez), textos por `configured` e por contagem, `ActionDenied` na linha. Testes dos
  tweaks `retirar=com-agentes` e `sem-agentes`, nos dois valores de `configured`, e do Cancelar.
- [x] 4.2 (`apps/frontend`) `components/VendorModelsPanel.tsx`: título, critério, busca com
  `matchesSearch`, itens com "Habilitado" pela lista curada (M2), "Habilitar" com nome acessível e
  desabilitado durante o envio, nota de rodapé, e os estados `carregando`, `vazio`,
  `indisponivel`, `erro-chave`, `erro-sem-lista`, `erro-outro`, `erro-sem-status`, `nao-listado`.
  Um teste por estado; negativos de R3 e R9.
- [x] 4.3 (`apps/frontend`) `components/ProviderModelsCard.tsx`: cabeçalho com nome e selo,
  "Habilitar modelo" (desabilitado sem chave), aviso sem chave, faixa de sucesso, estado sem modelo
  pelos dois valores de `configured` (`anthropicSemModelos`, `geminiSemModelos`). Testes.
- [x] 4.4 (`apps/frontend`) `pages/ModelsPage.tsx`: carga, falha com "Tentar de novo", `403` com
  `AccessDenied`, um painel por vez, os fluxos de habilitar (`201`/`200`, `422`, `409`, `403`, falhas
  do fornecedor) e de retirar (`204`, `404 model-not-enabled`, `403`), releitura e ordem do servidor
  (R5), rodapé. `test/fixtures.ts` e `test/renderModels.tsx` no molde de `applications`. Testes de
  página para cada fluxo, inclusive R4, R10, R11 e R12.
- [x] 4.5 (`apps/frontend`) `app/routes.tsx`: rota `models` dentro do `RequirePapel` de `SO_ADMIN`;
  comentário de `routeRoles.ts`. Em `forbiddenPages.test.tsx` (ou no teste de rotas da guarda),
  `/models` para Operador e Leitor sem nenhuma chamada a `/providers/models` (R8).
- [x] 4.6 (`apps/frontend`) `components/layout/AppShell.tsx`: item "Modelos" com `Layers`, depois
  de "Agentes", filtrado por `permissoes(papel).gerirAcesso` (D2). `AppShell.test.tsx`: a ordem para
  o Admin, a ausência para Operador, Leitor e papel desconhecido, e o ativo em `/models` (R8).

## 5. Agente com modelo retirado

- [x] 5.1 (`apps/frontend`) `AgentListPage.tsx` lê `useProvidersQuery` sem esperar por ele e passa
  os ids com modelo não habilitado a `AgentTable.tsx`, que mostra o selo antes do estado. Testes:
  selo, sem selo com modelo habilitado, e os negativos de R6 (em voo, em erro, provedor fora da
  lista, os dois selos não convivem).
- [x] 5.2 (`apps/frontend`) `AgentDetailPage.tsx`: o selo no cabeçalho e o `modelNotEnabled` para
  `AgentOverviewTab.tsx`, que mostra o aviso no cartão Modelo. Testes, com os negativos de R6.
- [x] 5.3 (`apps/frontend`) `AgentEditPage.tsx` calcula a regra sobre o agente gravado e passa
  `notice` ao `AgentForm.tsx`, que o mostra no topo; o comentário do `withStaleOption` passa a citar a
  curadoria. Testes: aviso, a opção "(indisponível)" desabilitada, o erro de campo do `400`
  (`formulario-erro`), sem aviso com modelo habilitado e na criação.
- [x] 5.4 (`apps/frontend`) Teste de ponta a ponta no router de memória: habilitar na página Modelos
  e abrir o formulário de novo agente na mesma sessão mostra o modelo; retirar e reabrir não mostra
  (spec `agent-catalog-ui`, "Opções de provedor e modelo refletem a curadoria sem recarregar").

## 6. Insights

- [x] 6.1 (`apps/frontend`) `rejectionReasonLabels.ts`: `ModelNotEnabled` → "Modelo não habilitado
  para o provedor"; "quatro" → "cinco" no cabeçalho e no JSDoc, com a fonte
  (`RejectionMetricsValues.cs`, `00e5afc`). `rejectionReasonLabels.test.ts`: a lista exata dos cinco
  na ordem de `Reason.All`, e o rótulo de `ModelNotEnabled` diferente do de `ProviderNotConfigured`
  (R15). Conferir que `FailureReasonsCard.test.tsx` continua fechando a soma.

## 7. Suíte, lint e build

- [x] 7.1 (`apps/frontend`) `npm run lint`, `npm run build` e `npx vitest run` no worktree da change;
  registrar os números medidos ao lado dos da 1.2. Falha que não seja desta change só se classifica
  como pré-existente depois de rodar na baseline (convenção 19).
  **Medido em 25/11/2026, no worktree da change:** `lint`, `tsc -b` e `build` verdes; `vitest` **217
  arquivos, 2971 casos, 2971 aprovados**. Comparação por nome com a baseline: 154 casos novos, 3
  removidos (são renomeações desta change: "quatro" → "cinco"/"conhecidos" em
  `rejectionReasonLabels.test.ts` e `FailureReasonsCard.test.tsx`), **nenhum caso mudou de status**;
  2820 − 3 + 154 = 2971. **Rodada inválida registrada:** uma rodada intermediária, com a carga da
  máquina em 47, reprovou 4 casos por estouro do timeout de 15 s em
  `KnowledgeBaseCreatePage.sync.test.tsx` (3) e `McpServerForm.test.tsx` (1), arquivos que a change
  não toca; os dois arquivos passaram 85/85 **na change e na baseline**, e a suíte inteira, de novo,
  2971/2971.

## 8. Documentação e roteiro de homologação

- [x] 8.1 (`docs`) `docs/deployment.md`, seção nova "Telas da curadoria de modelos (#297)", depois
  da "Conferência real das listagens da Anthropic e do Gemini (#296)", que passa a apontar para ela.
  O roteiro, para o dono executar depois do "Redeploy só do frontend", com o que olhar em cada passo:
  1. **Habilitar e retirar pela tela:** entrar como Admin, "Modelos" no menu abaixo de "Agentes";
     abrir "Habilitar modelo" da OpenAI, buscar, habilitar um modelo; conferir a faixa verde, a
     tabela relida e o item "Habilitado"; abrir "Novo agente" e ver o modelo nas opções; voltar,
     retirar o modelo (sem agentes), conferir a confirmação e a faixa; abrir "Novo agente" e ver que
     sumiu. Conferir que um Operador não vê o item e que `/models` mostra o acesso negado.
  2. **Retirar um modelo em uso:** com um agente ativo num modelo habilitado, retirar o modelo e
     conferir a contagem na confirmação; ver o selo "Modelo não habilitado" na lista e no cabeçalho,
     o aviso no cartão Modelo e no topo de Editar, e a opção "(indisponível)"; mandar uma mensagem ao
     agente (canal ou A2A) e ver `TASK_STATE_REJECTED`; em Insights, a linha "Modelo não habilitado
     para o provedor"; editar o agente para um modelo habilitado, salvar, e ver a mensagem seguinte
     aceita e o selo sumir.
  3. **Conferência real da Anthropic e do Gemini (#301), pela tela:** com as duas chaves no
     `.env.prod`, abrir o painel de cada uma; o texto do critério (`lifecycle-active`,
     `supports-generate-content`), os ids e nomes contra o console do fornecedor, a contagem da lista;
     um erro mostra o texto do `vendorStatus` (o que cada texto significa). Habilitar um Gemini e
     levar uma mensagem até `TASK_STATE_COMPLETED`. Os `curl` e a conferência da chave fora do log
     continuam na seção da #296. O resultado vai na #301 e no `02`.
  4. **Gateway compatível com OpenAI que lista vazio:** o painel da OpenAI mostra "O fornecedor
     respondeu e não listou nenhum modelo…", sem erro e sem "Tentar de novo"; o que isso significa
     para a curadoria: nesse ambiente não há modelo novo para habilitar pela tela (o servidor só
     grava o que o fornecedor lista), os já habilitados continuam valendo e podem ser retirados, e
     retirado não volta pela tela enquanto o gateway não listar. Registrar o resultado no `02`.
- [x] 8.2 (`docs`) `CHANGELOG.md` em `[Unreleased]` e o registro no `02-HISTORICO_E_STATUS.md`
  (com Q1, Q2 e as divergências M1 a M9 e A1 a A2), escritos **antes** do archive.
- [x] 8.3 (`docs`) `python3 scripts/check-docs.py` sem violação.

## 9. Guardas que valem depois de reprovar (convenção 15)

Cada guarda: reintroduzir o defeito, ver reprovar **no componente que a correção toca**, voltar a
correção e registrar aqui o caso que reprovou e a mensagem. Restaurar só o arquivo do defeito, nunca
o diretório inteiro.

- [x] 9.1 (`apps/frontend`) R1: recolocar `staleTime: Infinity` e tirar a invalidação de
  `PROVIDERS_KEY`; reprovam o teste da 3.1 e o de ponta a ponta da 5.4.
  **Reprovou (5 casos):** os três de `useModels.test.tsx` (`{ curated: true, providers: false }`), o
  da 3.1 (`fetch` chamado 1 vez, esperado 2) e o de ponta a ponta da 5.4. **Medido também cada metade
  do defeito à parte:** só a `Infinity` reprova só o da 3.1; só sem a invalidação reprova só os três de
  `useModels`. **O de ponta a ponta só pega o defeito inteiro**, porque cada metade sozinha é
  mascarada pela outra (releitura ao montar, ou invalidação). Voltou; hashes conferidos.
- [x] 9.2 (`apps/frontend`) R2: escolher o texto pelo `detail`; reprova o negativo da 2.2.
  **Reprovou:** "NEGATIVO: o detail e o title não mudam o estado" (`erro-chave` em vez de
  `erro-outro`), com o defeito "`detail` com 401 ou 'key' vira `erro-chave`". Voltou.
- [x] 9.3 (`apps/frontend`) R4: esconder a tabela com o painel em falha; reprova o caso da 4.4.
  **Reprovou (7 casos):** os seis `fornecedor=*` e o do `503` no habilitar ("Unable to find … Retirar
  gpt-5.6-luna"), com o defeito exato (a tabela vazia quando o painel está em falha). Uma primeira
  versão do defeito, mais larga (tabela escondida com qualquer painel aberto), reprovou 10 e foi
  trocada pela exata. Voltou.
- [x] 9.4 (`apps/frontend`) R5: ordenar os modelos por `id` na página; reprova o caso da ordem.
  **Reprovou (2 casos):** a ordem da resposta e o `201` com a releitura fora da ordem alfabética. Voltou.
- [x] 9.5 (`apps/frontend`) R6: tratar `providers` ausente como lista vazia na regra (selo em todo
  agente durante a carga); reprova o negativo da 3.2 e o da 5.1.
  **O defeito desta tarefa estava descrito errado, e o guarda passou VERDE com ele** (convenção 15):
  tratar `providers` ausente como lista vazia já devolve `false`, porque o provedor não está na lista.
  O defeito real que põe o selo durante a carga é "a lista do provedor ausente vira `[]`" (`providers?.
  find(...)?.models ?? []`), que também o põe no provedor sem chave. **Com ele, reprovou 9 casos:** os
  três negativos de `modelAvailability.test.ts` e seis negativos de página (lista, detalhe e edição).
  Voltou.
- [x] 9.6 (`apps/frontend`) R7: tirar o `encodeURIComponent`; reprova o caso do id com barra.
  **Reprovou (3 casos):** `?model=org/modelo-x`, `?model=a&b=c` e o de `m+1 2`. Voltou.
- [x] 9.7 (`apps/frontend`) R12: ler `enabled` da resposta do fornecedor para o "Habilitado";
  reprova o caso de retirar com o painel aberto.
  **Reprovou (3 casos):** "Habilitado vem da lista curada…", o `201` (item "Habilitado" ausente) e o
  de retirar com o painel aberto. Voltou.

  **Dois guardas a mais, fora da lista:** R8, a rota `/models` fora do `RequirePapel`, reprova 4 casos
  de `RequirePapel.test.tsx` (Operador e Leitor entram); R9, o critério desconhecido caindo no texto de
  `none`, reprova 5 (quatro de `modelsTexts` e o de página). E **um defeito real pego pela suíte, não
  injetado**: o estado `vazio` usava o `Alert` do Mantine, que põe `role="alert"` sozinho; o negativo
  de R3 reprovou, e virou uma caixa neutra.

## 10. Conferência visual e fechamento

- [x] 10.1 (`apps/frontend`) Conferência manual tela a tela, nos dois esquemas de cor, contra os
  quadros (convenção 14, R14): a página Modelos nos tweaks do `ModelosProvedores` e os cinco do
  `AgenteModeloRetirado`; iterativa, registrando o que cada correção revelou. A homologação do dono é
  depois do merge (convenção 23) e não segura o archive.
  **Feita em 25/11/2026**, no Vite local com as respostas das rotas interceptadas no navegador (todos
  os estados, sem backend), contra os dois quadros abertos no canvas (versão `1795578020-1055`), nos
  dois esquemas. As diferenças e as decisões estão no `design.md`, "Conferência visual (10.1)". Três
  foram corrigidas na hora (o contraste do texto da confirmação, o tom do alerta `nao-listado`, o
  cartão do "Carregando os modelos…"); as outras ficam para a decisão do dono.
- [x] 10.2 Revisão do `design.md` contra o que a implementação fez (convenção 9), antes do archive.
  **Feita:** o `design.md` ganhou "O que o apply mudou" (convenção 9).
- [x] 10.3 Atualizar para a base nova `d5535ea` (PRs #331 e #333) com a change sem commit: cópia de
  segurança fora do worktree com manifesto sha256; merge simulado numa cópia descartável; só os
  arquivos em sobreposição devolvidos ao `HEAD`, `--ff-only` e reaplicados com `git apply --3way`;
  premissas reconferidas; baseline nova; suítes nas duas pontas e comparação por nome.
  **Feita em 01/12/2026:** sobreposição em `02-HISTORICO_E_STATUS.md`, `CHANGELOG.md` e
  `docs/deployment.md`, os três de puro acréscimo (a `main` primeiro); `Permissoes` ganhou um campo
  que nenhum arquivo desta change monta à mão. Medidas e premissas no `design.md`, "Base nova,
  `d5535ea`".
- [x] 10.4 (`apps/frontend`) CV-1, decisão do dono: Estado 20% e Agente 32% na lista de agentes, e
  nenhum selo da coluna Estado corta o texto; medir antes na baseline; os testes da #287 continuam
  passando e a descrição longa continua cortando sem esconder colunas (1280 px e uma largura menor,
  nos dois temas); teste do selo inteiro, com o guarda.
  **Feita em 01/12/2026:** medidas, guarda e o que mudou da #287 no `design.md`, "CV-1: a largura
  da #287 mudou".
- [x] 10.5 CV-6, decisão do dono: nada muda nesta change; issue para o painel inteiro, com os
  lugares e a medida, sem propor correção. **Feita:** #334.
- [x] 10.6 Archive com sync das specs; um commit só, push, PR com `Closes #297` e `Refs #296, #301`,
  e a #297 para `In review` ao abrir o PR. Autorizado pelo dono em 01/12/2026, sem merge.
  **Feita em 01/12/2026:** archive com sync (a capability `llm-model-curation-ui` e as quatro deltas
  em `openspec/specs/`), `openspec validate --specs --strict` e `check-docs` verdes; o commit, o push
  e o PR vêm logo depois, nesta ordem (convenção 24).

## Context

A #296 (`openspec/changes/archive/2026-11-25-modelos-curados-por-provedor/`, PR #319, mesclada em
`00e5afc`) entregou a lista curada no banco do `apps/api` e as quatro rotas de curadoria. Esta
change é a etapa de UI da mesma linha (convenção 1): só `apps/frontend`, consumindo o que a #296
serve. Achado que pedir dado novo é registrado como issue e **para** a change.

**Base:** worktree `.claude/worktrees/telas-curadoria-modelos`, branch
`feat/297-telas-curadoria-modelos`, criada de `origin/main` em `00e5afc`. Baseline destacada no
mesmo commit em `.claude/worktrees/baseline-297` (convenção 19).

### Premissas do pedido, conferidas no código em `00e5afc` (convenção 9)

| premissa | o que o código diz | confere? |
|---|---|---|
| menu em `components/layout/AppShell.tsx`, grupo principal e grupo "Acesso" | `navItems` (Inventário…Insights) e `accessItems` (Usuários, Aplicações externas, Identidade), o segundo atrás de `permissoes(papel).gerirAcesso` (`AppShell.tsx:34-60`, `:136`) | sim. O item novo fica em `navItems`, mas o grupo principal hoje **não tem item condicionado a papel**: o filtro é novo (D2) |
| rotas em `app/routes.tsx`, com `RequirePapel`; `AccessDenied` e `ActionDenied` | `RequirePapel papeis={SO_ADMIN}` envolve `/users`, `/identity`, `/applications/*` (`routes.tsx`); `AccessDenied.tsx` (página) e `ActionDenied.tsx` (ação) | sim |
| selo em `AgentTable.tsx` e `AgentDetailPage.tsx`, aviso em `AgentOverviewTab.tsx` | "Precisa de reconfiguração" em `AgentTable.tsx:130` e `AgentDetailPage.tsx:126` (página `:116` calcula); `Alert` amarelo `reconfiguration-callout` em `AgentOverviewTab.tsx:74` | sim. Os três calculam a regra cada um (`provider === null \|\| model === null`) |
| `AgentForm.tsx` já tem o `withStaleOption` | `AgentForm.tsx:39`: opção desabilitada `"<valor> (indisponível)"` para provedor e modelo fora das opções | sim. O comentário diz "removido do ambiente": passa a ser também "retirado da curadoria" (D6) |
| `rejectionReasonLabels.ts` com quatro rótulos e o comentário "quatro valores" | quatro entradas; o cabeçalho e o JSDoc dizem "quatro"/"QUATRO"; o teste afirma a lista exata de quatro na ordem de `Reason.All` | sim. `RejectionMetricsValues.Reason.All` em `apps/api` já tem `ModelNotEnabled` em quinto (`RejectionMetricsValues.cs:68-75`) |
| lista e detalhe precisam de `GET /providers`; já carregam? | **não carregam.** `useProvidersQuery` só é usado por `AgentCreatePage` e `AgentEditPage` | ver custo em D5 |
| não existe feature de modelos no frontend | não existe `features/models` nem chamada a `/providers/models` | sim |

**E um achado que o pedido não listava:** `useProvidersQuery` tem `staleTime: Infinity`
(`features/agents/api/useProviders.ts:8`). A justificativa, no design arquivado de
`frontend-selecao-provider-modelo` (D1 e Trade-offs), é *"a lista de provedores só muda quando
alguém reconfigura variáveis de ambiente e reinicia `apps/api`"*. A #296 tornou a premissa falsa: a
lista de modelos de `GET /providers` muda a cada habilitar e retirar, sem reinício. É a forma "do
momento" da convenção 13: a tela estava certa contra o sistema do dia em que foi escrita. Tratado
em D5.

### Contrato consumido (lido em `apps/api/src/Buteco.Api/Providers/`, `00e5afc`)

- `GET /providers` (três papéis): `[{ id, models: string[] }]`, só provedores com chave, na ordem de
  `LlmProviders.All`.
- `GET /providers/models` (Admin): `[{ provider, configured, models: [{ id, agentCount }] }]`, os
  três provedores sempre, inclusive sem chave e sem modelo (`ProviderCurationResponses.cs:9-20`).
- `GET /providers/{provider}/vendor-models` (Admin): `{ provider, filter, models: [{ id,
  displayName, enabled }] }`, ordenado por `id` ordinal; `models: []` é resposta válida.
- `POST /providers/{provider}/models` `{ "model" }` (Admin): `201`/`200` com o item; falhas abaixo.
- `DELETE /providers/{provider}/models?model=<id>` (Admin): `204`; nunca consulta o fornecedor.
- Falhas (`ProviderCurationErrors.cs`), `ProblemDetails` com `code` estável: `404
  provider-not-found`, `409 provider-not-configured`, `503 vendor-unavailable`, `502 vendor-error`
  **com** `vendorStatus` (inteiro ou `null` escrito), `422 model-not-listed`, `404
  model-not-enabled`, `400` com erro no campo `model`. O `403` do papel gravado vem de
  `CurrentUser.Forbidden()`, como em `/applications`.

## Protótipo aprovado (25/11/2026), conferido contra as rotas

Canvas `H7dPBZafiSkdKd1hqesPZ6` (artifact do tipo "Design"), **versão `1795578020-1055`**, lido
pela ferramenta `Artifact` (`list` com `scope: files` e `read` dos arquivos), como na #296. Quadros:

| quadro | título no canvas | `sha256` (do arquivo lido) |
|---|---|---|
| `project/ModelosProvedores.dc.html` | "Modelos — curadoria por provedor: habilitados, opções do fornecedor, retirar e todos os estados (#296, #297)" | `60d08bd8d65a28df0fd4cda7dc1a7bc33bc2d0f626570ac42cfea7392ecde03d` |
| `project/AgenteModeloRetirado.dc.html` | "Agente com modelo retirado — lista, detalhe, formulário (com o erro) e o rótulo no Insights (#297)" | `ac0e546ba66c0092eb8c3bffc25ac9862a00351413c6572f5bdaf89f1bf56872` (igual ao informado pelo dono) |
| `project/AcessoNegado.dc.html` (referência do `403`) | "Acesso negado — página e ação recusadas pelo papel (M2)" | `7661b1eb914602da7e59efd75e65775734d9ea36c02907838c2eebe2368b13b3` |

O `ModelosProvedores` mudou desde a versão da #296 (`1795117800-893f`, `ad9d5a1b…`): o tweak
`fornecedor` ganhou `erro-chave`, `erro-sem-lista`, `erro-outro` e `erro-sem-status` no lugar do
`erro` único (V5 da #296 resolvida), o texto do provedor sem chave e sem modelo passou a depender da
chave (V3 resolvida), e entrou o tweak `geminiSemModelos`.

### Conferência estado por estado — `ModelosProvedores`

| tweak / estado | o que o quadro mostra | rota e campo | confere? |
|---|---|---|---|
| `carga=ok` | um cartão por provedor (OpenAI, Anthropic, Gemini), selo "Chave configurada" / "Sem chave no ambiente" | `GET /providers/models`, ordem do servidor, `configured` | sim |
| `carga=ok` | tabela "Modelo habilitado / Agentes que usam / Ações"; "Nenhum", "1 agente", "N agentes" | `models[].id`, `models[].agentCount` (contagem medida: o zero pode ser exibido) | sim |
| `carga=carregando` | "Carregando os modelos…" | consulta em voo | sim |
| `carga=erro` | "Não foi possível carregar os modelos agora. Os agentes continuam funcionando com a lista que já estava habilitada." + "Tentar de novo" | falha de `GET /providers/models` que não é `403` | sim (o `403` vai para `AccessDenied`, D8) |
| `painel=fechado` / `<provedor>` | "Habilitar modelo" no cabeçalho abre o painel dentro do cartão; "Fechar" fecha | — | sim |
| `fornecedor=lista` | título "Modelos que a OpenAI lista para a chave deste ambiente"; texto do critério; busca "Parte do identificador ou do nome"; item com `id`, nome quando houver, "Habilitado" ou "Habilitar"; rodapé "Um modelo habilitado que o fornecedor deixou de listar não aparece aqui…" | `models[].id`, `displayName`, `filter`; "Habilitado" ver D4 | sim, com M2 e M4 |
| busca sem resultado | "Nenhum modelo da lista do fornecedor combina com a busca." | filtro no cliente | sim |
| `fornecedor=carregando` | "Consultando o fornecedor… Pode levar até 30 segundos." | orçamento de 30 s da #296 (D4 de lá) | sim |
| `fornecedor=vazio` | "O fornecedor respondeu e não listou nenhum modelo para a chave deste ambiente. Isso acontece com gateways compatíveis…" | `200` com `models: []` | sim. **Não é erro nem "não há modelos"** (convenção 13): é "sei que não existe" na lista **que chegou** |
| `fornecedor=indisponivel` | "O fornecedor não respondeu. Não é possível habilitar modelo novo agora. Os modelos já habilitados continuam valendo e podem ser retirados." | `503 vendor-unavailable` | sim |
| `fornecedor=erro-chave` | "O fornecedor recusou a consulta. Confira a chave deste provedor no ambiente do servidor." | `502 vendor-error`, `vendorStatus` `401` ou `403` | sim |
| `fornecedor=erro-sem-lista` | "O fornecedor não publica a lista de modelos neste endereço. Sem a lista, não há modelo novo para habilitar." | `vendorStatus` `404` | sim |
| `fornecedor=erro-outro` | "O fornecedor respondeu com erro (resposta 500). Não é possível habilitar modelo novo agora." | `vendorStatus` outro número; o número vem do campo | sim (M3) |
| `fornecedor=erro-sem-status` | "O fornecedor respondeu de um jeito que o painel não reconhece. Não é possível habilitar modelo novo agora." | `vendorStatus: null` | sim |
| todos os `erro-*` | sufixo "Os modelos já habilitados continuam valendo e podem ser retirados." + "Tentar de novo" | a tabela continua montada | sim |
| `fornecedor=nao-listado` | lista com o alerta "O fornecedor deixou de listar o modelo escolhido. Nada foi habilitado, e a lista abaixo foi atualizada." | `POST` `422 model-not-listed` e nova leitura das opções | sim (M5) |
| habilitar com sucesso | faixa verde "<id> habilitado. Já pode ser escolhido no formulário de agente." | `POST` `201` ou `200` | sim, com a releitura (V2 da #296) |
| `retirar=com-agentes` | linha em confirmação: "N agentes usam este modelo e passam a recusar novas tarefas até serem editados para um modelo habilitado." + "Retirar modelo" / "Cancelar" | `agentCount` | sim com chave; **ver M1 sem chave** |
| `retirar=sem-agentes` | "Nenhum agente usa este modelo. Ele deixa de aparecer no formulário de agente." | `agentCount: 0` | sim com chave; **ver M1 sem chave** |
| retirar confirmado | faixa verde "<id> retirado. N agentes passam a recusar novas tarefas." ou "<id> retirado." | `DELETE` `204`, contagem lida antes | sim com chave; **ver M1** |
| `chaveGemini=sem-chave` | selo "Sem chave no ambiente", aviso "A chave deste provedor não está no ambiente do servidor, e por isso os agentes dele já recusam tarefas. Você pode retirar modelos, mas não habilitar.", "Habilitar modelo" desabilitado, "Retirar" disponível | `configured: false` | sim |
| `anthropicSemModelos` (com chave) | "Nenhum modelo habilitado para este provedor. Ele aparece no formulário de agente, mas sem modelo para escolher." | `configured: true`, `models: []` | sim |
| `geminiSemModelos` (sem chave) | "Nenhum modelo habilitado para este provedor." | `configured: false`, `models: []` | sim (V3 da #296, resolvida no quadro) |
| rodapé da página | "Retirar um modelo não altera os agentes que o usam… Tarefas já em execução terminam normalmente." | spec `llm-model-curation`, "Retirar não altera o agente" | sim |

### Conferência estado por estado — `AgenteModeloRetirado`

| `tela` | o que o quadro mostra | de onde vem | confere? |
|---|---|---|---|
| `lista` | selo amarelo "Modelo não habilitado" antes de "Ativo"; o "Precisa de reconfiguração" continua no agente sem provedor/modelo; nota "aparece quando o provedor do agente está disponível e o modelo dele não está mais na lista de habilitados" | `GET /agents` + `GET /providers` (regra em D5) | sim. Exige a lista carregar `GET /providers`, que hoje não carrega (custo em D5) |
| `detalhe` | o mesmo selo no cabeçalho; aviso no cartão Modelo: "O modelo deste agente não está mais habilitado para o provedor. Ele recusa novas tarefas até um modelo habilitado ser escolhido em Editar." | `GET /agents/{id}` + `GET /providers` | sim |
| `formulario` | aviso no topo: "O modelo atual deste agente foi retirado da lista de habilitados. Escolha um modelo habilitado para salvar; enquanto isso, o agente recusa novas tarefas."; o modelo atual como `"claude-opus-5 (indisponível)"`, desabilitado | `withStaleOption` existente + `GET /providers` | sim |
| `formulario-erro` | campo modelo em erro: "O modelo informado não está disponível para o provedor." | erro de campo `model` do `PUT /agents/{id}` (`AgentEndpoints.cs:152`), já exibido hoje | sim, sem código novo |
| `insights` | rótulo "Modelo não habilitado para o provedor"; o cartão de motivos não muda | `ModelNotEnabled` em `Reason.All` | sim |

**Resultado:** nenhum estado dos dois quadros pede dado que as rotas da #296 não servem. **Não há
achado de backend**, e a change não para pela convenção 1.

### Divergências entre os quadros e o sistema (convenção 17)

Nenhuma foi ajustada em silêncio. A M1 era de produto e foi decidida pelo dono em 25/11/2026 (Q1);
as outras são propostas técnicas aprovadas com os artefatos na mesma data.

| # | onde | quadro | sistema | decisão proposta |
|---|---|---|---|---|
| M1 | textos de retirar com o provedor **sem chave** (`configured: false`) | "N agentes … **passam a recusar** novas tarefas…", "Ele **deixa de aparecer** no formulário de agente.", "<id> retirado. N agentes **passam a recusar**…" | sem chave, os agentes do provedor **já** recusam (`ProviderNotConfigured`, D7 da #296: a chave vem antes do modelo), e o provedor **não aparece** no formulário (`GET /providers` o omite). As três frases afirmam uma mudança que a retirada não causa (convenção 13) | **decidida pelo dono em 25/11/2026 (Q1): a recomendação, sem atualizar o quadro.** Com `configured: false`, confirmação "N agentes usam este modelo. Eles já recusam tarefas pela falta da chave e, sem o modelo habilitado, continuarão recusando quando a chave voltar, até serem editados."; sem agentes, "Nenhum agente usa este modelo."; sucesso, "<id> retirado." Com `configured: true`, os textos do quadro |
| M2 | "Habilitado" no painel | `habilitado` calculado da lista local do protótipo | o item traz `enabled`, verdadeiro **no instante da consulta ao fornecedor**; retirar na tabela com o painel aberto o tornaria falso sem nova consulta (até 30 s) | técnica, D4: o selo "Habilitado" sai da lista curada relida (`GET /providers/models`), por igualdade exata de `id`; `enabled` não é lido pela tela |
| M3 | `erro-outro` | "(resposta 500)" literal | o número vem de `vendorStatus` | técnica: `"O fornecedor respondeu com erro (resposta ${vendorStatus})."`; o `detail` nunca é lido (decisão do dono) |
| M4 | título do painel e nome do cartão | "a OpenAI", "a Anthropic", "o Gemini" | a rota traz o id (`openai`, `anthropic`, `gemini`) | técnica: um mapa de nome e artigo por id em `modelsTexts.ts`; id desconhecido aparece cru, com "Modelos que o fornecedor lista…" (neutro, convenção 13) |
| M5 | `nao-listado` | o alerta convive com a lista atualizada | a releitura das opções pode falhar ou vir vazia | técnica: depois do `422`, relê as opções; o alerta acompanha o estado que a releitura der (lista, vazio ou falha), e some na próxima ação |
| M6 | ordem depois de habilitar | o protótipo ordena localmente (`a.id < b.id`) | a ordem é do servidor | já decidido (V2 da #296): relê `GET /providers/models` e mostra a ordem do servidor |
| M7 | painel do Gemini sem chave | o protótipo trata o Gemini como configurado quando o painel dele está aberto | o painel só abre com `configured: true` | artifício do protótipo (V4 da #296), sem efeito |
| M8 | contagem de agentes | "passam a recusar" | `agentCount` soma ativos **e** inativos (spec `llm-model-curation`) | técnica, fica o texto do quadro: para o inativo a frase também é verdade (reativado, ele recusa por `ModelNotEnabled` até ser editado) |
| M9 | `404 model-not-enabled` no `DELETE` (outro Admin retirou antes) | sem quadro | decidido pelo dono: concluído, relê | técnica: a faixa verde diz só "<id> retirado.", **sem** a contagem, porque ela foi lida antes da retirada de outra pessoa e não é desta ação |
| A1 | aviso do detalhe para o Leitor | "…até um modelo habilitado ser escolhido em Editar." | o Leitor não vê "Editar" | fica o texto do quadro, como o precedente "Escolha provedor e modelo em Editar." do aviso de reconfiguração, que tem a mesma forma para os três papéis |
| A2 | selo com o provedor fora de `GET /providers` | sem quadro | sem chave, o agente já recusa por outra causa | decisão do dono: sem indicador novo nesta change |

## Goals / Non-Goals

**Goals:**

- O Admin cura os modelos pelo painel com todos os estados dos quadros, cada um com teste.
- O painel nunca afirma mais do que o sistema sabe sobre a lista do fornecedor, a chave e o efeito
  de retirar (convenção 13).
- Habilitar e retirar aparecem no formulário de agente e no selo sem recarregar a página.
- O motivo `ModelNotEnabled` aparece com rótulo no Insights.
- Um roteiro de homologação que o dono executa depois do deploy.

**Non-Goals:**

- Qualquer mudança em `apps/api` ou nos outros apps. Nenhuma rota nova.
- Indicador para agente cujo provedor está sem chave (A2).
- Mudar o filtro "Reconfigurar" da lista de agentes (Q2).
- Mudar o cartão de motivos do Insights além do rótulo.
- Revalidação periódica (polling) de `GET /providers`: a convenção 20 vale para processo assíncrono
  acompanhado; aqui basta o padrão do React Query mais a invalidação (D5).

## Decisions

### D1. Feature nova `features/models`, com o `request<T>` próprio

Pela convenção 7, a curadoria é conceito de domínio próprio (modelos de um provedor), não
"agentes": `features/models/api/modelsApi.ts` tem o seu `request<T>`/`ApiError`, com o
`sessionFetch` transversal, como `applications`. O `ApiError` desta feature guarda o `ProblemDetails`
inteiro, e `modelsApi.ts` expõe leitores tipados de `code` e `vendorStatus` (`vendorStatus` é
`number | null | undefined`, e o `undefined`, "campo ausente", é diferente do `null` escrito: só
`502 vendor-error` traz o campo). `GET /providers` continua de `features/agents` (o formulário é o
dono dele desde `frontend-selecao-provider-modelo`).

**`DELETE` com o id codificado:** `?model=${encodeURIComponent(id)}`, porque id de gateway pode ter
`/` (cenário "Id com barra" da #296) e `&`, `+` ou espaço quebrariam a consulta.

**Alternativa recusada:** pôr as rotas em `features/agents/api`. Juntaria duas audiências (Admin
cura; os três papéis leem agentes) e dois ciclos de cache no mesmo módulo.

### D2. Rota `/models`, item no grupo principal só para o Admin

- Rota `models` dentro do `RequirePapel papeis={SO_ADMIN}` que já envolve `/users` e
  `/applications`. O caminho em inglês segue as outras rotas do painel.
- Item `{ to: '/models', label: 'Modelos', icon: Layers }` (o `Layers` do lucide é o mesmo desenho
  de camadas do quadro) em `navItems`, logo depois de "Agentes". Hoje o grupo principal não tem item
  por papel: cada item ganha um campo opcional `soAdmin`, e o `navItems.filter` usa o mesmo
  `permissoes(papel).gerirAcesso` da seção "Acesso". Nenhuma permissão nova em `auth/roles.ts`
  (convenção 2: o predicado já existe e significa "decisão de instalação, só do Admin").
- `startsWith('/models')` não colide com nenhuma outra rota.

**Alternativa recusada:** o item na seção "Acesso". O dono decidiu o grupo principal, abaixo de
"Agentes" (decisão da #296).

### D3. A página busca, os componentes apresentam

`ModelsPage` (página) chama as consultas e mutações e passa props a `ProviderModelsCard`, que
compõe `EnabledModelsTable` (com a confirmação na linha) e `VendorModelsPanel` (busca, lista e os
estados do fornecedor). Nenhum componente importa hook de consulta (convenção 7). Estado de tela na
página: o provedor do painel aberto (um só por vez, como o quadro), o par em confirmação, a faixa de
aviso por provedor e o alerta `nao-listado`.

Consultas (`features/models/queryKeys.ts`):

- `['models', 'curated']` → `GET /providers/models`.
- `['models', 'vendor', provider]` → `GET /providers/{provider}/vendor-models`, com `enabled` só com
  o painel aberto, `staleTime: 0` e `gcTime: 0`: reabrir o painel consulta de novo, como o servidor
  (sem cache). "Tentar de novo" é `refetch`. Sem `retry` automático: a consulta já tem 30 s de
  orçamento, e repetir em silêncio multiplicaria a espera.

Os textos (critério por `filter`, erro por `vendorStatus`, nomes de provedor, plurais, avisos) moram
em `features/models/modelsTexts.ts`, como `applicationsTexts.ts`, com teste próprio.

### D4. Os estados do fornecedor saem de `code` e `vendorStatus`, e o selo "Habilitado", da lista curada

Tradução da falha da consulta de opções e do `POST`:

| resposta | estado do painel |
|---|---|
| `200`, `models` com itens | `lista` |
| `200`, `models: []` | `vazio` (texto do quadro; **não** é erro, e **não** diz "não há modelos") |
| `503` `vendor-unavailable` | `indisponivel` |
| `502` `vendor-error`, `vendorStatus` `401` ou `403` | `erro-chave` |
| `502` `vendor-error`, `vendorStatus` `404` | `erro-sem-lista` |
| `502` `vendor-error`, outro número | `erro-outro`, com o número |
| `502` `vendor-error`, `vendorStatus: null` | `erro-sem-status` |
| `409` `provider-not-configured` | relê a lista curada; o provedor passa a "sem chave" e o painel fecha (decisão do dono) |
| `403` | `ActionDenied` no painel (decisão do dono; D8) |
| qualquer outro (inclusive `502` sem `vendorStatus` reconhecível, `404 provider-not-found`, rede) | `erro-sem-status`: o texto que não nomeia causa |

O texto nunca vem do `detail` nem do `title`. O critério vem de `filter`: `"none"`,
`"lifecycle-active"` e `"supports-generate-content"` com os três textos do quadro; valor
desconhecido não mostra texto de critério nenhum (neutro: nem o de outro valor, nem o valor cru, que
não diria nada a quem cura).

**"Habilitado" vem da lista curada** (M2): o item do fornecedor aparece "Habilitado" se o `id` está
nos `models` daquele provedor em `['models', 'curated']`, por igualdade exata. Assim retirar na
tabela com o painel aberto devolve o "Habilitar" à linha sem consultar o fornecedor de novo, e
habilitar marca a linha depois da releitura, não antes. A busca usa `matchesSearch` de
`utils/searchText.ts` (sem acento e sem caixa) sobre `id` e `displayName`.

**Habilitar:** desabilita os outros "Habilitar" do painel enquanto um `POST` está em voo (dois
cliques seguidos só gravariam o mesmo resultado, mas a faixa de aviso ficaria do último). `201` ou
`200` → relê a lista curada e mostra "<id> habilitado. Já pode ser escolhido no formulário de
agente."; `422 model-not-listed` → relê as opções (M5).

### D5. A regra do selo num lugar só, e `GET /providers` sem cache eterno

**Regra** (`features/agents/utils/modelAvailability.ts`), escrita uma vez e chamada pelas páginas:

```
modelNotEnabled(agent, providers):
  providers ausente (carregando ou falhou)          → false   (não sei; não afirmo)
  agent.provider ou agent.model nulo                → false   (é o "Precisa de reconfiguração")
  provedor do agente fora de providers (sem chave)  → false   (A2, decisão do dono)
  modelo do agente fora de providers[provider].models → true
```

A comparação é por igualdade exata de string, como o servidor faz o `EXISTS` do par. O selo, o
aviso do detalhe e o aviso do formulário leem o mesmo resultado; as páginas calculam e passam um
`boolean` aos componentes (convenção 7). A asserção que protege a convenção 13 é a **negativa**:
com `GET /providers` em voo ou em erro, nenhum dos três aparece.

**Custo:** a lista e o detalhe passam a chamar `useProvidersQuery()`. É uma consulta pequena, sem
fornecedor, a mesma chave `['providers']` do formulário (uma requisição serve as três telas). A
página **não espera** por ela: a lista e o detalhe aparecem com `GET /agents`, e o selo aparece
quando `GET /providers` responde. Bloquear a página por um indicador secundário trocaria a
disponibilidade da lista pela de outra rota.

**`staleTime: Infinity` sai** de `useProvidersQuery`, que volta ao padrão do `queryClient`
(`staleTime: 0`, releitura ao montar e ao voltar o foco). O motivo da `Infinity` era a lista só mudar
com reinício (Context); deixou de ser verdade. E as mutações de habilitar e retirar invalidam
`['providers']` junto com `['models', 'curated']`, para a mesma aba ver o efeito na hora (a chave é
exportada de `useProviders.ts` como `PROVIDERS_KEY`, e a curadoria a importa: invalidar a consulta
de outra feature não é cliente HTTP compartilhado).

**Alternativas recusadas:** manter `Infinity` e só invalidar (outra aba e outro Admin veriam a lista
velha até recarregar, e o selo afirmaria um estado antigo como atual); polling (a convenção 20 é para
processo acompanhado, e a mudança é rara e feita por pessoa).

**Efeito no formulário de edição aberto:** com a releitura ao voltar o foco, se outro Admin retirar
o modelo escolhido enquanto o formulário está aberto, a opção passa a "(indisponível)" pelo
`withStaleOption` que já existe. É o comportamento verdadeiro; o `PUT` daria o mesmo erro de campo.

### D6. Os indicadores do agente seguem os precedentes da tela

- **Lista:** `AgentTable` recebe `modelNotEnabledIds: ReadonlySet<string>` da página; o selo é
  `<Badge color="yellow">Modelo não habilitado</Badge>`, antes do selo de estado, no mesmo `Group`
  do "Precisa de reconfiguração" (os dois nunca convivem: a regra exige provedor e modelo).
- **Detalhe:** a página passa `modelNotEnabled` ao cabeçalho (mesmo selo) e ao `AgentOverviewTab`,
  que mostra no cartão Modelo um `Alert` amarelo com o texto do quadro, no molde do
  `reconfiguration-callout` (`data-testid="model-not-enabled-callout"`).
- **Edição:** `AgentEditPage` calcula a regra sobre o agente **gravado** (não sobre o valor em edição)
  e passa `notice` ao `AgentForm`, que o mostra num `Alert` amarelo no topo. O `withStaleOption` não
  muda; só o comentário dele passa a citar a curadoria (convenção 13, forma do momento). O erro de
  campo do `PUT` já aparece hoje (`formulario-erro`).
- **Criação:** nada muda.

### D7. O rótulo de `ModelNotEnabled`

Quinta entrada de `REJECTION_REASON_LABELS`: `ModelNotEnabled: 'Modelo não habilitado para o
provedor'`. O cabeçalho e o JSDoc passam de "quatro" para "cinco", com a data e a fonte da leitura
(`RejectionMetricsValues.cs`, `00e5afc`); o teste afirma a lista exata de cinco, na ordem de
`Reason.All`. O cartão de motivos não muda.

### D8. O `403` segue o padrão de acesso negado que já existe

- Na carga (`GET /providers/models` com `403`): `AccessDenied` no lugar do conteúdo.
- Na ação (`POST`, `DELETE` ou a consulta de opções com `403`): `ActionDenied` no ponto da ação,
  no painel ou abaixo da linha, como nas telas de aplicações externas. Nada é relido.

### D9. Roteiro de homologação em `docs/deployment.md`

Seção nova "Telas da curadoria de modelos (#297)", depois de "Conferência real das listagens da
Anthropic e do Gemini (#296)", que passa a apontar para ela como o caminho pela tela. Cobre os
quatro blocos do pedido do dono, com o que olhar em cada passo (tasks, grupo 8). É roteiro para o
dono, não executado nesta change.

### Árvore de pastas

```
apps/frontend/src/
├── app/
│   ├── routes.tsx                         (+ rota models, só Admin)
│   ├── routeRoles.ts                      (comentário de SO_ADMIN cita /models)
│   └── forbiddenPages.test.tsx            (+ /models para Operador e Leitor)
├── components/layout/
│   ├── AppShell.tsx                       (+ item "Modelos", soAdmin)
│   └── AppShell.test.tsx
├── features/
│   ├── agents/
│   │   ├── api/useProviders.ts            (sem staleTime: Infinity; PROVIDERS_KEY)
│   │   ├── api/useProviders.test.ts
│   │   ├── utils/modelAvailability.ts     (novo: a regra do selo)
│   │   ├── utils/modelAvailability.test.ts
│   │   ├── components/AgentTable.tsx      (+ selo)
│   │   ├── components/AgentOverviewTab.tsx (+ aviso no cartão Modelo)
│   │   ├── components/AgentForm.tsx       (+ notice; comentário do withStaleOption)
│   │   ├── pages/AgentListPage.tsx        (+ useProvidersQuery)
│   │   ├── pages/AgentDetailPage.tsx      (+ useProvidersQuery, selo no cabeçalho)
│   │   ├── pages/AgentEditPage.tsx        (+ notice)
│   │   └── (testes de cada um)
│   ├── insights/utils/
│   │   ├── rejectionReasonLabels.ts       (+ ModelNotEnabled)
│   │   └── rejectionReasonLabels.test.ts
│   └── models/                            (novo)
│       ├── api/modelsApi.ts               (request<T>, ApiError, as quatro rotas, code e vendorStatus)
│       ├── api/modelsApi.test.ts
│       ├── api/useModels.ts               (consultas e mutações, invalidações)
│       ├── api/useModels.test.ts
│       ├── queryKeys.ts
│       ├── types.ts
│       ├── modelsTexts.ts                 (critério, erro, nomes, plurais, avisos)
│       ├── modelsTexts.test.ts
│       ├── vendorState.ts                 (resposta ou erro → estado do painel, tabela de D4)
│       ├── vendorState.test.ts
│       ├── components/ProviderModelsCard.tsx (+ test)
│       ├── components/EnabledModelsTable.tsx (+ test)
│       ├── components/VendorModelsPanel.tsx  (+ test)
│       ├── pages/ModelsPage.tsx
│       ├── pages/ModelsPage.test.tsx
│       └── test/fixtures.ts, test/renderModels.tsx
docs/deployment.md                          (roteiro de homologação)
CHANGELOG.md, 02-HISTORICO_E_STATUS.md
```

Nada em `libs/`. Nenhuma dependência nova: Mantine, lucide-react, React Query e React Router já
estão no `package.json`, e nenhuma versão muda.

## Risks / Trade-offs

Cada risco tem a contraparte verificável (convenção 10) na spec e numa tarefa; os marcados com
**guarda** passam pela reintrodução do defeito (convenção 15, tasks grupo 9).

- **[R1] `GET /providers` velho: o formulário oferece modelo retirado e o selo afirma estado
  antigo.** → D5. Teste: depois de habilitar e de retirar, `['providers']` é invalidada e relida;
  `useProvidersQuery` não tem `staleTime: Infinity` (remontar relê). **Guarda:** recolocar a
  `Infinity` e tirar a invalidação reprova.
- **[R2] Texto de erro tirado do `detail`.** → D4. Teste: mesmo `vendorStatus` com dois `detail`
  diferentes dá o mesmo texto, e nenhum `detail` aparece na tela (negativa). **Guarda.**
- **[R3] Lista vazia do fornecedor dita como erro ou como "não há modelos".** → D4. Teste: `200`
  com `[]` mostra o texto do quadro, sem `role="alert"`, sem "Tentar de novo" e sem "Nenhum modelo
  da lista do fornecedor combina com a busca." (negativa).
- **[R4] Falha do fornecedor esconde ou trava a lista habilitada.** → Teste: em cada um dos cinco
  estados de falha, a tabela continua e "Retirar" funciona. **Guarda.**
- **[R5] Reordenar na tela.** → Teste: o servidor relê numa ordem que não é a alfabética, e a tela
  mantém a do servidor. **Guarda:** um `sort` na página reprova.
- **[R6] Selo e avisos afirmados sem saber.** → D5. Testes negativos: `GET /providers` em voo, em
  erro, e provedor do agente fora da lista: nenhum indicador. **Guarda.**
- **[R7] Id com `/` ou `&` quebrando o `DELETE`.** → D1. Teste: a URL chamada leva o id codificado.
  **Guarda:** sem `encodeURIComponent` reprova.
- **[R8] Operador e Leitor veem o item ou abrem a página.** → D2. Testes: sem o item, e `/models`
  mostra o acesso negado sem nenhuma chamada a `/providers/models`.
- **[R9] Critério desconhecido aparece com o texto de outro valor.** → D4. Teste negativo.
- **[R10] `409` com a página aberta não reflete a chave saindo.** → D4. Teste: `409` relê e o
  cartão passa a "Sem chave no ambiente", painel fechado.
- **[R11] `404 model-not-enabled` tratado como falha.** → M9. Teste: concluído, relê, aviso sem
  contagem.
- **[R12] "Habilitado" velho no painel depois de retirar.** → D4. Teste: retirar com o painel aberto
  volta a linha a "Habilitar" sem nova chamada a `vendor-models`. **Guarda:** ler `enabled` reprova.
- **[R13] Texto de retirar falso com o provedor sem chave.** → M1 (Q1). Teste com o texto que o dono
  decidir.
- **[R14] Aparência: tema escuro, contraste das faixas e do painel.** Não testável em jsdom
  (convenção 14): conferência manual tela a tela, nos dois esquemas, como tarefa própria. As faixas
  usam `Alert` do Mantine, que resolve o esquema pelo `variantColorResolver` (precedente
  `AgentKnowledgeTab.tsx:176`, convenção 16); o fundo do painel usa token que troca sozinho, nunca
  um tom fixo.
- **[R15] O rótulo de `ModelNotEnabled` não entra e o motivo continua cru.** → D7. Teste da lista
  exata de cinco.
- **[Trade-off] Uma requisição a mais na lista e no detalhe de agente.** Aceito: sem fornecedor,
  compartilhada pela chave, e a página não espera por ela (D5).
- **[Trade-off] Releitura de `GET /providers` ao voltar o foco.** Aceito: é o padrão do painel para
  as outras consultas.

### O que o apply mudou (convenção 9)

Nenhuma decisão mudou de sentido; seis pontos de forma, cada um com a causa:

- **O estado `vazio` é uma caixa neutra (`Paper`), e não um `Alert`** (D4, R3). O `Alert` do Mantine
  põe `role="alert"` sozinho, e a resposta que chegou viraria anúncio de falha. Pego pela suíte (o
  negativo de R3 reprovou), e não por revisão. Pela mesma causa, o aviso de provedor sem chave leva
  `role="note"`: é estado do cartão, e não evento.
- **O painel aberto é derivado da lista curada**, e não fechado por um efeito (D4, `409`). O lint da
  casa recusa `setState` dentro de efeito; com a derivação, a lista relida trazendo o provedor sem
  chave já tira o painel da tela e para a consulta ao fornecedor.
- **Reabrir o painel com a consulta ao fornecedor ainda em voo reaproveita essa consulta** (D3). O
  `gcTime: 0` não cancela um pedido em andamento; o React Query só descarta a consulta quando ela
  termina. Fechar e reabrir depois da resposta consulta de novo, como a spec pede. Em voo, o servidor
  responde em até 30 s (o orçamento da #296), então a espera é limitada. Visto na conferência visual
  com um falso que nunca responde, que o servidor real não produz.
- **Os textos do agente com modelo retirado moram em `features/agents/utils/modelAvailabilityTexts.ts`**,
  ao lado da regra, e não nos componentes (D6): três superfícies leem os mesmos dois textos.
- **O guarda 9.5 estava descrito errado nas tarefas** (convenção 15): "tratar `providers` ausente como
  lista vazia" já devolve `false`, porque o provedor não está na lista, e o guarda passou verde com
  ele. O defeito real é "a lista do provedor ausente vira `[]`", e com ele os negativos reprovam.
- **A conferência visual corrigiu três pontos** (abaixo, CV-2 a CV-4).

### Base nova, `d5535ea` (convenção 9), 01/12/2026

A `main` avançou de `00e5afc` para `d5535ea` (PRs #331 e #333, a autenticação OAuth dos servidores
MCP, backend e telas) com esta change ainda sem commit. A branch avançou por `--ff-only`, com só os
três arquivos em sobreposição reaplicados (`02-HISTORICO_E_STATUS.md`, `CHANGELOG.md`,
`docs/deployment.md`), todos de puro acréscimo: a `main` primeiro, um único `### Changed` no
`CHANGELOG`, e a seção desta change em `docs/deployment.md` depois das da `main`, com as referências
à seção da #296 intactas. Cópia de segurança fora do worktree, com manifesto sha256 conferido.

| premissa citada em `00e5afc` | em `d5535ea` |
|---|---|
| `AppShell.tsx`, `routes.tsx`, `RequirePapel.tsx`, `routeRoles.ts` | sem mudança |
| `AgentTable.tsx`, `AgentForm.tsx`, `useProviders.ts` | sem mudança |
| `rejectionReasonLabels.ts` e `RejectionMetricsValues.cs` (cinco motivos) | sem mudança |
| o contrato da #296 (`apps/api/.../Providers/`, `Agents/`, `libs/ProviderCatalog`) | sem mudança |
| `auth/roles.ts`, `Permissoes` | **ganhou `manterCredencialAoMudarUrl`** (#324, #310). Nenhum arquivo desta change monta `Permissoes` à mão: `AppShell.tsx`, `AgentListPage.tsx` e `AgentDetailPage.tsx` só leem campos de `permissoes(papel)`, e o `tsc -b` passa. Nada a corrigir |

No `apps/frontend`, a `main` só tocou `features/mcp-servers` e `auth/roles.ts`, e nenhum arquivo de
`features/mcp-servers` importa de `features/agents`, `features/insights`, `features/models`, do
`AppShell` ou das rotas. Por isso nenhuma tela desta change precisou de conferência visual de novo
por causa da base; a lista de agentes foi revista pelo CV-1, abaixo.

O que o `01` e o `docs/` trouxeram: a exceção da convenção 23 para achado de segurança explorável
(vira advisory privado, não issue pública) e a `libs/OutboundDestinations` como quarta exceção de
código compartilhado. Nenhuma das duas alcança esta change; a issue do CV-6 (contraste) não é achado
de segurança. O plano de `scripts/selecionar-testes.py` sobre os caminhos desta change: `check-docs`,
os testes de `scripts/`, `tsc -b`, `lint` e a suíte inteira do frontend (linhas 5/7, núcleo de
rotas), que é o que foi rodado.

**Medido em 01/12/2026:** baseline nova destacada em `d5535ea` (`.claude/worktrees/baseline-297-d5535ea`;
a antiga, em `00e5afc`, removida): `lint` e `build` verdes, 211 arquivos, 2970/2970. Change sobre
`d5535ea`: `tsc -b`, `lint` e `build` verdes, 221 arquivos, 3121/3121. Por nome: os mesmos 154 casos
novos e 3 renomeados da medição em `00e5afc`, nenhum caso mudou de status. `check-docs`, os 12 testes
de `scripts/` e `openspec validate --strict` verdes. As duas rodadas correram com carga entre 6 e 30;
verde conta assim mesmo.

### Conferência visual (10.1), 25/11/2026

**Como foi feita:** o Vite local, com uma sessão de Admin falsa e o `fetch` interceptado no navegador,
respondendo cada tweak dos dois quadros; os quadros abertos no canvas (modo de apresentação, versão
`1795578020-1055`) para comparar. Os dois esquemas de cor em cada tela. Nenhum backend: todos os
estados dos quadros foram montados por resposta falsa.

**Texto:** nenhuma diferença de texto fora da tabela M/A. Os textos da tela são os do quadro, salvo
M1 (decidida), M3 e M4 (o número e o nome vêm do fio).

| # | onde | quadro | tela | decisão proposta |
|---|---|---|---|---|
| CV-1 | lista de agentes, coluna Estado | os selos inteiros, lado a lado | **os selos cortados**: "Modelo não ha…" e "Precisa de reco…". A coluna tem largura fixa de 14% (#287) | **corrigido, decisão do dono em 01/12/2026:** Estado 20%, Agente 32%, e nenhum selo corta o texto (abaixo, "CV-1: a largura da #287 mudou") |
| CV-2 | texto da confirmação de retirar, com agentes | `#8f2219` sobre `#fef5f4` (8,12:1) | era `red-text` sobre `red-light`: **4,28:1 no claro**, abaixo de 4,5:1 | **corrigido:** `red-light-color`, o tom do `ConfirmBar` de Usuários: 5,75:1 no claro, 12,80:1 no escuro |
| CV-3 | alerta `nao-listado` | texto vermelho escuro (`#8f2219`) | texto no tom padrão | **corrigido:** `red-light-color` |
| CV-4 | `carga=carregando` | dentro de um cartão branco | solto na página | **corrigido:** dentro de um `Paper` com borda |
| CV-5 | tons do texto secundário (critério, "Consultando…", "Agentes que usam", notas) | `#4d5157` | `dimmed` (`#686d74`), o token da casa para texto secundário | manter `dimmed`: é o tom que a casa usa e que troca com o esquema |
| CV-6 | "Retirar" no tema escuro | o quadro só desenha o claro | **quase branco**: o `red-light-color` do tema escuro é `red[0]`, e o botão subtle vermelho o usa. Pelo código, o mesmo vale para os botões subtle vermelhos de Usuários (mesma variante e cor), que não foram abertos na tela | **mantido nesta change, decisão do dono em 01/12/2026**; o painel inteiro virou a **#334**, com os lugares e a medida (no escuro, `subtle`, `light` e `outline` vermelhos ficam a 1,12:1 do texto comum, e o `filled` dá 2,83:1 de branco sobre o vermelho), sem correção proposta |
| CV-7 | fundo da linha em confirmação | `#fef5f4` (`red[0]`) | `red-light`: `red[1]` no claro, vermelho escuro no escuro | manter: é o precedente de `UsersTable` e `ConfirmBar` |
| CV-8 | larguras da tabela de modelos | auto, ≈ 40/36/24% | modelo largo, 180 px, 220 px | manter: nenhuma leitura muda |
| CV-9 | altura das linhas do painel | botões de 32 px, linhas ≈ 52 px | `compact-sm`, linhas ≈ 43 px | manter: é o tamanho das ações em linha da casa (`ApplicationAgentsTab`) |
| CV-10 | borda da lista do painel | azul claro (`#d6e3f6`) | a borda padrão, que troca com o esquema | manter (convenção 16) |
| CV-11 | `formulario-erro` | só a borda do campo em vermelho | a borda e o valor em vermelho | manter: é o erro de campo do Mantine, igual a todo formulário do painel |

CV-2 a CV-5 e CV-7 a CV-11: mantidos como estão, decisão do dono em 01/12/2026.

**CV-1: a largura da #287 mudou (convenção 9).** A #287 fixou as larguras da lista de agentes
(`layout="fixed"`, Agente 38%, Provedor/modelo 18%, Ferramentas 13%, Delega para 17%, Estado 14%)
para a descrição longa cortar em vez de empurrar as outras colunas para fora do cartão. Esta change
passa Agente para **32%** e Estado para **20%**; o layout continua fixo e as outras três não mudam.

- **Por quê:** em 14%, o "Precisa de reconfiguração" já saía cortado antes desta change, e o selo
  novo "Modelo não habilitado" também cortaria. Medido na baseline `d5535ea` (Vite local, respostas
  falsas, quadro de 1280 px e de 1024 px): a célula Estado tem 143 px a 1280 e 107 px a 1024, e o
  "Precisa de reconfiguração" aparece com 123 px e 87 px dos 162 que o texto pede, cortado com
  reticências nas duas larguras; o segundo selo ("Ativo"/"Inativo") já ia para a linha de baixo.
- **O selo não corta em largura nenhuma:** o `Badge` do Mantine tem altura fixa e rótulo com `nowrap`
  e reticências. Os três selos da célula levam `styles` que deixam a altura acompanhar o texto e o
  rótulo quebrar (`AgentTable.tsx`, `STATUS_BADGE_STYLES`). Dois selos na célula ficam um por linha
  pelo `Group`, como antes.
- **Medido depois, nos dois esquemas:** a 1280 px a célula tem 204 px, os selos têm 142 px
  ("Modelo não habilitado") e 162 px ("Precisa de reconfiguração"), numa linha cada, sem corte. A
  1024 px a célula tem 153 px e os dois selos longos quebram o rótulo em duas linhas dentro do selo
  (133 × 35 px), inteiros. Nas duas larguras, a descrição longa continua cortando com reticências e
  as cinco colunas continuam dentro do cartão: o defeito da #287 não volta.
- **Os testes da #287:** "trunca a descrição em uma linha" e o `layout` fixo passam sem mudança; o
  "fixa a largura das colunas" teve a lista esperada trocada para `32/18/13/17/20`, que é a
  decisão. Novo: "cada selo da célula deixa o rótulo quebrar em vez de cortar"
  (`AgentTable.test.tsx`). **Guarda:** sem os `styles` nos selos, o teste novo reprova (1 caso); com
  as larguras antigas, reprova o das larguras (1 caso). Arquivo restaurado e hash conferido nas duas.
- **Suíte depois do CV-1:** `tsc -b`, `lint` e `build` verdes; 221 arquivos, 3122/3122; por nome
  contra a baseline `d5535ea`, 155 novos, 3 renomeados, nenhum mudou de status.

**Estados que só se veem com o backend real**, para a homologação (estão no roteiro, D9): a espera de
até 30 s do fornecedor de verdade; as listas reais da Anthropic e do Gemini (#301) e a do gateway que
lista vazio; o `409` com a chave saindo do ambiente com a página aberta; o `404 model-not-enabled` de
dois Admins; o `422 model-not-listed` real; e o `403` de quem foi rebaixado com a página aberta. A
suíte cobre todos com respostas falsas.

## Migration Plan

Só frontend; sem migration. O deploy é o "Redeploy só do frontend" de `docs/deployment.md`. A
homologação é o roteiro da D9, depois do deploy (convenção 23: ajuste que ela pedir vira change
nova por issue). Rollback: voltar a imagem do frontend; nenhuma rota depende desta tela.

## Open Questions

Nenhuma. As duas que estavam aqui foram decididas pelo dono em 25/11/2026, com a aprovação dos
artefatos:

- **Q1 — textos de retirar com o provedor sem chave (M1):** aceita a recomendação, como a spec
  `llm-model-curation-ui` ("Retirar com confirmação na própria linha") já estava escrita. Com
  `configured: false`: "N agentes usam este modelo. Eles já recusam tarefas pela falta da chave e,
  sem o modelo habilitado, continuarão recusando quando a chave voltar, até serem editados." (e o
  singular); sem agentes, "Nenhum agente usa este modelo."; sucesso, "<id> retirado.". O quadro
  **não** será atualizado por isso.
- **Q2 — filtro "Reconfigurar":** não muda nesta change.

E a D5 (`GET /providers` sem cache eterno, invalidado pela curadoria) foi aprovada como está, com o
registro no `02` de que a justificativa antiga do `staleTime: Infinity` caiu com a #296.

## Context

Fatia 8 da #340, a última. O `apps/api` já tem, na `main` (`1be6b2b`), tudo o que a seção consome, conferido na árvore
do início desta change:

| rota | papéis (`RoleRoutes`) | o que a seção usa |
|---|---|---|
| `GET /agents/{id}` | A O L | `httpTools: [{ id, operationIds }]`, na ordem do catálogo, `operationIds` nunca vazio; `mcpServers` como hoje |
| `GET /http-tools` | A O L | `id`, `name`, `baseUrl`, `isActive`, `operationCount` (#347, D4) |
| `GET /http-tools/{id}/operations` | A O L | `id`, `method`, `functionName`, `functionDescription`, na ordem de criação |
| `PUT /agents/{id}/http-tools` | A O | `{ operationIds }`; `200` com o agente; `400` em `operationIds`: ausente/nulo, ids inexistentes, e uma mensagem por nome repetido ("A função X aparece em mais de uma Ferramenta deste conjunto: A (id), B (id). …", `HttpToolFunctionNameCollisions.BindingMessage`); `404` sem agente |

O que a #347 e a #348 deixaram no `apps/frontend` (comentários da #349): `Agent.httpTools?` (opcional no tipo, ausente
= vazio), `useHttpToolsQuery`, `useHttpToolOperationsQuery(id, { enabled })` com a `queryKey`
`['http-tools', id, 'operations']` (o cliente lê pelo parser ordenado, e a seção não usa `request<T>` novo para
operação), e as convenções de tela em `docs/conventions.md` ("Ações, botões e listas das telas de cadastro").

Na aba de hoje, o `AgentDetailPage` segura o painel inteiro pelo catálogo MCP (carregando/erro) e passa
`mcpServers` ao `AgentToolsTab`, que tem o rascunho do MCP, a barra e a guarda de saída. O `AgentMcpServerRow` já
tem `readOnly`, que desabilita as caixas e mantém "Ver tools".

Decisões da #340 que valem aqui: **V3** (colisão entre Ferramentas recusada no vínculo; com MCP, conhecimento e
delegação, o dedupe da execução renomeia a função da Ferramenta, por último na precedência, #345), **V4** (o contador
soma cadastros), **V5** (uma barra, edição exclusiva, cada seção com o seu `PUT`). Protótipo aprovado da #340 (link
privado, descrito pelo dono no pedido desta change).

## Goals / Non-Goals

**Goals:**
- a seção Ferramentas, no padrão de linha do `AgentMcpServerRow`, com a caixa da Ferramenta em três estados;
- edição exclusiva entre as seções, com uma barra e um `PUT` por salvamento;
- a colisão entre Ferramentas antecipada e a recusa da API no aviso; a nota do dedupe sem afirmar o nome final;
- Ferramenta inativa e endpoint novo ditos na tela; o contador V4;
- a seção MCP sem mudança de comportamento, provada pelos testes de hoje sem asserção alterada.

**Non-Goals:**
- mudar o `AgentMcpServerRow`, os textos da seção MCP ou o carregamento do catálogo MCP (ver D2 e Risks);
- as abas Conhecimento e Delegações;
- calcular colisão com tool MCP, de conhecimento ou de delegação, ou mostrar o nome final de uma função (D7);
- mostrar, por função, se a execução a está oferecendo ao modelo (#348, D8);
- qualquer mudança no `apps/api`, no `apps/workers` ou em `libs/`.

## Decisions

### D1. O `AgentToolsTab` vira o dono das duas seções

O rascunho do MCP, o rascunho das Ferramentas, a barra única e a guarda de saída precisam de um dono comum para a
edição exclusiva. O `AgentToolsTab` já é esse dono para o MCP; ele continua recebendo `agent` e `mcpServers` (as
mesmas props, para os testes de hoje montarem igual) e passa a ler o catálogo de Ferramentas pelo
`useHttpToolsQuery` da feature `http-tools`.

- O conteúdo MCP de hoje sai, sem mudar texto nem comportamento, para um bloco da própria seção dentro do
  `AgentToolsTab` (resumo, avisos, linhas, estado vazio), sob o título "Servidores MCP".
- A seção Ferramentas é `AgentHttpToolsSection` (apresentacional: catálogo, rascunho, trava, callbacks) com uma
  `AgentHttpToolRow` por Ferramenta. A linha é dona da sua consulta de operações (`useHttpToolOperationsQuery` com
  `enabled`), no mesmo molde do `AgentMcpServerRow` com a descoberta de tools.
- A regra do rascunho (ids marcados, estado da caixa, marcar/desmarcar todas, diferença, colisão) fica num utilitário
  puro, `utils/httpToolBindingDraft.ts`, testado sem montar componente.

**Alternativa recusada:** um componente-pai novo (`AgentToolsPanel`) acima de um `AgentToolsTab` só de MCP. Manteria
o MCP intocado, mas a barra e a guarda sairiam do `AgentToolsTab`, e os testes de hoje dele (barra, descartar, guarda)
mudariam de alvo. O pedido é que passem sem asserção alterada.

### D2. Carregamento por seção; o do MCP fica onde está

A seção Ferramentas tem carregamento e erro próprios, dentro do `AgentToolsTab`, e não segura a seção MCP. O
carregamento e o erro do catálogo MCP continuam no `AgentDetailPage`, como hoje: mudá-los seria mexer no comportamento
da seção MCP, que o pedido mantém.

**Limitação conhecida (aceita pelo dono em 11/12/2026):** enquanto o catálogo MCP carrega, a aba inteira mostra
"Carregando servidores MCP...", e, se ele falha, a aba inteira mostra "Não foi possível carregar os servidores MCP.":
a seção Ferramentas também some nos dois casos, mesmo com o catálogo de Ferramentas disponível. O inverso não
acontece: a falha do catálogo de Ferramentas fica na seção dela. Mudar isso é mudar o carregamento da seção MCP, e
fica para quando houver caso real.

O estado vazio do MCP ("Nenhum servidor MCP cadastrado ainda." e "Cadastrar servidor MCP") passa a ser o corpo da
seção MCP, e não mais o retorno da aba inteira; a seção Ferramentas aparece abaixo dele.

### D3. O rascunho das Ferramentas é um conjunto de ids de operação

`Record<httpToolId, operationId[]>` inicializado com `httpTools` (ausente = vazio), sem chave para Ferramenta sem
operação marcada. A Ferramenta não tem estado próprio além das operações: "vinculada" é derivada (pelo menos uma
operação marcada), como na API (#344). O id da Ferramenta como chave é o que permite desmarcar todas sem ter lido a
lista de funções. Isso torna irrepresentável a
"Ferramenta marcada sem função" que o protótipo tinha (comentário da #349, convenção 17).

- **Diferença:** conjuntos comparados sem ordem.
- **Envio:** as Ferramentas na ordem do catálogo e, dentro de cada uma, os ids na ordem da lista de funções quando
  lida, ou na ordem de `httpTools` quando não. A ordem não é contrato da API (ela devolve na ordem do banco); é só
  determinismo para o teste.
- **Lista lida sem uma operação vinculada** (excluída entre as duas leituras; a cascata já tirou o vínculo): o id
  sai do rascunho em silêncio, como a tool MCP que o servidor deixou de oferecer.
- **Sucesso:** o rascunho vira a união de `httpTools[].operationIds` do agente devolvido.

### D4. Quando a seção busca operações

- Ao abrir a aba: as Ferramentas vinculadas **no estado salvo** do agente. As outras: só ao expandir ("Ver funções")
  ou ao acionar a caixa. É o que faz a colisão mais comum — marcar uma Ferramenta nova cuja função tem o nome de uma
  já vinculada — aparecer antes de salvar, sem ninguém expandir a vinculada (decisão do dono em 11/12/2026, depois de
  uma leitura que não buscava nada ao abrir).
- **`M` vem do `operationCount`** de `GET /http-tools` em todas as linhas, antes de as funções serem lidas, e da lista
  lida depois. Se divergirem (operação criada ou excluída entre as duas leituras), **a lista vale**, sem aviso de erro.
  O `operationCount` zero decide também o "Sem endpoints" e a caixa desabilitada.
- **Estado da caixa** compara `N` (ids marcados da Ferramenta) com esse `M`: nenhum, todos ou intermediário.
  Desmarcar todas não precisa da lista (D3).
- **Colisão vista** (D6) só entre Ferramentas com a lista lida. Como as vinculadas são lidas ao abrir, ela é
  antecipada sempre que um dos lados já está vinculado; o `400` da API fica para o caso raro em que nenhum dos dois
  foi lido (duas Ferramentas não vinculadas, marcadas função a função sem a lista de uma delas) ou para o nome mudado
  depois da leitura.

**Marcar antes de a lista chegar:** a linha guarda um pedido pendente "marcar todas"; quando a consulta responde com
sucesso, marca todos os ids e limpa o pedido; se falha, limpa o pedido sem marcar nada. Durante a espera, a caixa
fica desabilitada com o indicador de carregamento da linha.

### D5. Edição exclusiva (V5)

`editing: 'mcp' | 'http' | null`, derivado das duas diferenças (no máximo uma é verdadeira, porque a outra seção está
travada). Para a seção travada:
- MCP: `readOnly` do `AgentMcpServerRow` (já existe; desabilita a caixa do servidor e as das tools, mantém "Ver
  tools"). Nenhuma prop nova na linha.
- Ferramentas: as caixas desabilitadas; "Ver funções" e o link continuam.
- Uma nota no topo da seção travada: "Salve ou descarte as alterações em Ferramentas para editar os servidores MCP." /
  "Salve ou descarte as alterações em Servidores MCP para editar as Ferramentas."

A barra é uma só e mostra os textos da seção em edição: os de hoje para MCP ("Alterações não salvas neste vínculo",
"Salvar vínculo", "Validando as tools nos servidores MCP…"), e para Ferramentas "Alterações não salvas nas Ferramentas
deste agente", "Salvar vínculo", "Salvando as Ferramentas…". **"Salvar vínculo" nas duas seções** (decisão do dono em
11/12/2026), para a barra única ficar coerente: a troca para só "Salvar" (a convenção "o botão diz só a ação") muda o
rótulo e as asserções do MCP, e fica para a change de convenção de UI da #376. A guarda é uma, armada pela soma das diferenças,
com a mensagem da seção em edição.

O `UnsavedChangesBar` ganha a prop opcional `saveDisabled` (padrão falso), para a colisão vista (D6). Os outros
consumidores não a passam.

### D6. Colisão vista e recusada

A colisão vista é calculada no utilitário: entre as operações marcadas **cujas listas foram lidas**, agrupar por
`functionName` exato (sensível a caixa, como `HttpToolFunctionNameCollisions` e o índice único), e ficar com os nomes
que aparecem em mais de uma Ferramenta. Ferramenta inativa conta, como na API.

- Aviso amarelo no topo da seção, um por nome: "A função `criar_pedido` está marcada em A e em B. Um agente não recebe
  duas funções com o mesmo nome: desmarque uma delas para salvar." Selo "Nome repetido" ao lado de cada função em
  colisão.
- "Salvar vínculo" desabilitado enquanto houver colisão vista. **Alternativa recusada:** deixar salvar e mostrar o `400`.
  A tela sabe, com os mesmos dados, que a API vai recusar; deixar o clique seria pedir ao operador uma ida e volta que
  ela já sabe o fim.
- O `400` (qualquer um: colisão que a tela não viu por nome renomeado depois da leitura, operação excluída no meio,
  conjunto ausente) vai para o aviso vermelho "Nenhuma alteração foi salva", com cada mensagem de
  `problem.errors.operationIds`; sem `errors`, `problem.detail` ou `problem.title`. A seção não interpreta o texto da
  API (convenção 13): mostra como veio.

### D7. Colisão com MCP, conhecimento e delegação: nota fixa, sem cálculo

A seção não calcula essa colisão. Para calcular, ela precisaria do nome que cada tool MCP recebe depois da
sanitização, do nome das tools de conhecimento e de delegação, e da regra de sufixo do dedupe — regras do
`apps/workers` (`agent-tool-namespace`), que a API não expõe. Recalculá-las na tela é o que o princípio do dono
proíbe, e o resultado afirmaria um nome que ninguém confirma.

A nota fica no topo da seção, uma vez: "Se o nome de uma função coincidir com o de uma tool de servidor MCP, de
conhecimento ou de delegação deste agente, a função chega ao modelo com outro nome; as outras tools mantêm o seu."
Ela não diz o nome final nem o sufixo, e não bloqueia nada. É afirmação sobre outro app, lida na spec
`agent-tool-namespace` ("Precedência declarada entre os conjuntos de origem"), e sem a palavra "MCP" num aviso de
colisão por linha, que a V3 tirou (Non-Goals da #349).

### D8. Ferramenta inativa

Selo "Inativa" na linha (o feminino da Ferramenta; o MCP diz "Inativo"). Com função marcada, aviso amarelo na linha:
"Ferramenta inativa: o vínculo continua gravado, mas as funções marcadas aqui não são oferecidas ao agente enquanto
ela estiver inativa." É o que a #345 faz (a execução filtra a inativa) e o que a #344 garante (o vínculo fica). Para a
Ferramenta ativa, nenhum texto diz que as funções "estão sendo oferecidas": a execução tira uma função por outros
motivos (#348, D8), que a aba não vê. A asserção negativa protege isso.

### D9. Textos e convenções de tela

- Título da seção "Ferramentas"; subtítulo: "Marque as funções que este agente pode chamar. Um endpoint cadastrado
  depois numa Ferramenta não entra sozinho no agente: ele aparece aqui desmarcado."
- Linha: "N de M selecionadas" / "Não vinculado" / "Sem endpoints"; "Ver funções" / "Ocultar
  funções"; função: selo com o verbo, nome em monoespaçado, descrição.
- Vazio: "Nenhuma Ferramenta cadastrada ainda." e, só para o Admin, "Nova ferramenta" (o botão de cadastro da lista
  da #347 tem esse nome; a convenção abre exceção para ele). O comentário da #347 falava em "Cadastrar ferramenta";
  fica "Nova ferramenta" para a mesma ação ter um nome só no painel.
- Sucesso: notificação "Ferramentas salvas", `As Ferramentas de "<agente>" foram atualizadas.`
- Sem quadro de contagem (convenção da lista): a seção não tem o resumo "N Ferramentas · M funções" que a MCP tem.

### D10. Contador (V4)

`data.mcpServers.length + (data.httpTools ?? []).length` no `TabCounter` da aba. `httpTools` só traz Ferramenta com
operação vinculada, então a soma já é "cadastros vinculados". O contador lê o agente salvo, não o rascunho, como hoje.

**As asserções existentes do contador não mudam:** "exibe contadores nas abas conforme os vínculos do agente" (espera
`1` com um servidor MCP) e "oculta o contador da aba quando o vínculo está vazio" usam fixtures sem `httpTools`, e a
soma dá o mesmo número. O sentido novo entra por testes novos (MCP + Ferramentas, só Ferramentas, `httpTools`
ausente).

### D11. Mutação

`replaceAgentHttpTools(agentId, operationIds)` em `features/agents/api/agentsApi.ts` (o `request<T>` de agentes:
a resposta é o agente, sem chave cuja ordem seja contrato) e `useReplaceAgentHttpToolsMutation` em `useAgents.ts`, no
molde das outras três (grava o agente devolvido em `['agents', id]` e invalida `['agents']`, que alimenta a coluna
"Agentes" do catálogo de Ferramentas).

### Árvore de pastas

```
apps/frontend/src/
├── components/feedback/
│   ├── UnsavedChangesBar.tsx            (prop opcional saveDisabled)
│   └── UnsavedChangesBar.test.tsx       (novo, ou caso novo no existente)
└── features/agents/
    ├── api/
    │   ├── agentsApi.ts                 (replaceAgentHttpTools)
    │   ├── agentsApi.test.ts            (corpo e rota do PUT)
    │   ├── useAgents.ts                 (useReplaceAgentHttpToolsMutation)
    │   └── useAgents.test.ts
    ├── components/
    │   ├── AgentToolsTab.tsx            (duas seções, edição exclusiva, barra e guarda)
    │   ├── AgentToolsTab.test.tsx       (mock do catálogo no setup; testes novos)
    │   ├── AgentHttpToolsSection.tsx    (novo)
    │   ├── AgentHttpToolsSection.test.tsx
    │   ├── AgentHttpToolRow.tsx         (novo)
    │   ├── AgentHttpToolRow.test.tsx
    │   └── AgentMcpServerRow.tsx        (sem mudança)
    ├── pages/
    │   ├── AgentDetailPage.tsx          (contador)
    │   └── AgentDetailPage.test.tsx     (mock do catálogo no setup; testes novos)
    └── utils/
        ├── httpToolBindingDraft.ts      (novo)
        └── httpToolBindingDraft.test.ts
02-HISTORICO_E_STATUS.md, CHANGELOG.md, docs/inventario-testes.md (se pedir)
```

Nada em `libs/`, nada no `apps/api` nem no `apps/workers`.

### Testes

- **Utilitário:** estado da caixa (três, com `M` do `operationCount` e da lista), marcar/desmarcar todas, diferença sem ordem, ordem do envio, colisão
  (sensível a caixa, inativa conta, mesma Ferramenta não conta, lista não lida não conta).
- **Linha e seção:** os cenários da spec `agent-http-tool-binding-ui` (resumo, "Ver funções", busca preguiçosa,
  marcar antes de chegar, sem endpoints, falha e "Tentar novamente", inativa com a negativa da ativa, colisão,
  nota do dedupe sem sufixo, papéis).
- **`AgentToolsTab`:** edição exclusiva nos dois sentidos, um `PUT` por salvamento, recusa `400` com a trava, guarda
  com a mensagem das Ferramentas, falha do catálogo de Ferramentas sem esconder o MCP, MCP vazio com Ferramentas.
- **`AgentDetailPage`:** contador V4 (três casos), Leitor e Operador na seção.
- **Prova da seção MCP:** os testes de hoje do `AgentToolsTab`, do `AgentMcpServerRow` e do `AgentDetailPage` passam
  sem asserção alterada; o diff desses três arquivos contra o início mostra só linhas de setup (mocks) e testes
  acrescentados. Uma tarefa confere isso linha a linha e registra o resultado.

### Guardas (convenção 15), a partir do G134

| guarda | defeito reintroduzido | quem reprova |
|---|---|---|
| G134 | o contador somando `operationIds` (funções) em vez de Ferramentas | teste do contador no `AgentDetailPage` |
| G135 | o contador ignorando `httpTools` | teste do contador |
| G136 | a caixa da Ferramenta sem estado intermediário | teste do utilitário e da linha |
| G137 | desmarcar a Ferramenta mantendo as funções marcadas | teste do utilitário e da linha |
| G138 | abrir a aba buscando as operações de Ferramenta não vinculada | teste da aba |
| G139 | marcar a Ferramenta antes de a lista chegar sem marcar ao chegar | teste da linha |
| G140 | alterar as Ferramentas sem travar o MCP | teste do `AgentToolsTab` |
| G141 | alterar o MCP sem travar as Ferramentas | teste do `AgentToolsTab` |
| G142 | salvar enviando os dois `PUT` | teste do `AgentToolsTab` |
| G143 | a colisão comparada sem caixa | teste do utilitário |
| G144 | "Salvar vínculo" habilitado com colisão vista | teste do `AgentToolsTab` |
| G145 | o `400` como notificação genérica | teste do `AgentToolsTab` |
| G146 | a linha ativa e vinculada dizendo que as funções são oferecidas | asserção negativa da linha |
| G147 | "Nova ferramenta" para o Operador | teste de papéis |
| G148 | a falha do catálogo de Ferramentas escondendo o MCP | teste do `AgentToolsTab` |
| G149 | `httpTools` ausente quebrando a aba (lido sem `?? []`) | teste do contador e da seção |
| G150 | abrir a aba sem buscar as funções da Ferramenta já vinculada | teste da colisão com a vinculada sem expandi-la |

Cada guarda reintroduz só o defeito nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois. Os
G1–G133 rodam de novo na árvore da change; os que miram arquivo mudado aqui (o `AgentToolsTab`, o `AgentDetailPage`,
o `UnsavedChangesBar`) são reapontados e registrados.

## Risks / Trade-offs

- [A falha ou o carregamento do catálogo MCP esconde a seção Ferramentas] → limitação conhecida, registrada em D2 e
  aceita pelo dono: é o comportamento de hoje da aba, e mudá-lo é mudar a seção MCP.
- [Uma consulta de operações por Ferramenta vinculada ao abrir a aba] → o que a #349 já previa ("uma chamada por
  Ferramenta"); as não vinculadas só sob demanda. É o preço da colisão antecipada contra a vinculada (D4).
- [Nome renomeado depois da leitura escapa da colisão vista] → o `400` da API é a rede, e o aviso mostra a mensagem.
- [A nota do dedupe vira ruído para quem nunca terá colisão] → uma linha, fixa, no topo; a alternativa (calcular) é
  recalcular regra do `apps/workers` (D7).
- [O operador lê "vinculado" como "o agente usa"] → nenhum texto da linha ativa afirma isso (D8), com asserção
  negativa.
- [`saveDisabled` no `UnsavedChangesBar` muda um componente compartilhado] → prop opcional com padrão falso; os
  consumidores atuais não mudam, e os testes deles passam sem alteração.
- [O `M` do `operationCount` desatualizado até a linha ser expandida] → a lista lida vale quando chega (D4); antes
  disso o `M` é o da mesma leitura do catálogo que deu nome e estado à linha.

## Migration Plan

Sem migração, sem mudança de API. O frontend novo usa só rotas que já estão na `main`. Reversão: reverter o PR.

## Open Questions

Nenhuma. A proposta foi aprovada pelo dono em 11/12/2026 (D6, D7, D9 e o carregamento sob demanda das funções), com
três ajustes já incorporados: "Salvar vínculo" nas duas seções (D5), o `M` do `operationCount` (D4) e a limitação
conhecida do catálogo MCP (D2). Uma correção depois: as funções das Ferramentas já vinculadas voltam a ser buscadas ao
abrir a aba (D4), com o cenário da colisão contra a vinculada e o G150. As decisões que o pedido deixou ao design
estão em D6 (bloquear "Salvar vínculo" na colisão vista), D7 (a nota do dedupe sem cálculo) e D9 ("Nova ferramenta").

## Divergências da implementação (convenção 9)

1. **Os casos novos estão em arquivos próprios**, `AgentToolsTab.httpTools.test.tsx` e
   `AgentDetailPage.httpTools.test.tsx`, e não acrescentados ao `AgentToolsTab.test.tsx` e ao
   `AgentDetailPage.test.tsx` como a seção Testes e as tarefas 4.2 e 4.3 diziam. Assim o diff dos dois arquivos de hoje
   é só o mock do catálogo de Ferramentas (sete linhas, lista vazia), e a conferência da 5.2 se lê no diff, sem
   separar caso novo de caso velho. Pela mesma razão, o `AgentHttpToolRow` não tem arquivo de teste próprio: os
   cenários da linha rodam montados na aba (`AgentToolsTab.httpTools.test.tsx`), que é onde o estado dela mora (D1),
   e o `AgentHttpToolsSection.test.tsx` cobre só o que a aba não exercita (carregando, falha, o texto da colisão com
   três Ferramentas, a trava).
2. **O vínculo salvo das Ferramentas é derivado, não sincronizado por efeito:** o `AgentToolsTab` guarda o agente
   devolvido pelo `PUT` junto do agente de origem e usa o `agent` da prop assim que ele muda (o cache do detalhe
   recebe o mesmo agente pela mutação). É o que faz a barra sumir depois do salvamento também quando quem monta a
   aba não atualiza o `agent`, como nos testes.
3. **A base da comparação também perde a operação excluída entre as leituras** (D3): com a lista lida sem uma
   operação vinculada, o id sai do rascunho e do vínculo salvo usado na diferença, para isso não abrir a barra
   sozinho. O MCP, que tem o mesmo caso com a tool que o servidor deixou de oferecer, não muda.

**Issue:** #349

## Why

Fatia 8 das Ferramentas REST (#340), a última. O `apps/api` já grava o vínculo por operação (#344), a execução já
entrega as funções vinculadas ao modelo (#345), e o painel já tem o catálogo da Ferramenta (#347) e os endpoints
(#348). Falta o operador escolher, no agente, quais funções ele usa: hoje isso só se faz por `PUT
/agents/{id}/http-tools` direto na API. Sem esta change, a Ferramenta cadastrada no painel não chega a nenhum agente
pelo painel.

**O princípio, o mesmo da #347 e da #348:** a tela não recalcula o que a API e a execução fazem. Ela antecipa só o
que consegue ver com os dados que tem (duas funções marcadas com o mesmo nome), e a recusa que vale é a da API.

## What Changes

- **Aba Ferramentas do agente com duas seções** (`apps/frontend`): "Servidores MCP", com o comportamento de hoje, e
  "Ferramentas", nova. Cada seção tem o seu título, o seu estado vazio e o seu carregamento. As abas Conhecimento e
  Delegações não mudam.
- **Seção Ferramentas**, no padrão de linha do `AgentMcpServerRow`: caixa da Ferramenta, nome como link para o detalhe
  (`/http-tools/{id}`), URL base, selo "Inativa", "N de M selecionadas" (o `M` é o `operationCount` do catálogo até
  as funções serem lidas, e a lista lida vale se divergir) ou "Não vinculado", e "Ver funções" / "Ocultar funções".
  As funções das Ferramentas já vinculadas carregam ao abrir a aba; as demais, ao expandir ou ao marcar a caixa. Cada função com o verbo HTTP, o nome e a descrição, e uma caixa própria.
  - A caixa da Ferramenta marca todas as funções ou desmarca todas, com estado intermediário quando só algumas estão
    marcadas. Ferramenta sem função marcada é "Não vinculado": não existe Ferramenta vinculada com zero funções
    (#344). Ferramenta sem endpoint tem a caixa desabilitada.
  - A seção diz que um endpoint criado depois não entra sozinho no agente.
  - Ferramenta inativa marcada: aviso de que o vínculo fica gravado e de que a execução não oferece as funções dela
    enquanto estiver inativa (#345), sem afirmar nada sobre as Ferramentas ativas.
  - Catálogo vazio: "Nenhuma Ferramenta cadastrada ainda." e "Nova ferramenta" (`/http-tools/new`), só para o Admin.
- **Colisão entre Ferramentas:** a tela aponta, antes de salvar, duas funções marcadas de Ferramentas diferentes com
  o mesmo nome (sensível a caixa, como a API) e não deixa salvar; o `400` da API em `operationIds` aparece no aviso da
  seção, mensagem por mensagem, com o rascunho intacto. Colisão com tool MCP, de conhecimento ou de delegação não é
  recusa: a seção traz uma nota fixa de que a função pode chegar ao modelo com outro nome, sem calcular nem afirmar o
  nome final, que a API não expõe.
- **Edição exclusiva (V5):** mexer numa seção trava a outra até salvar ou descartar, com uma nota explicando. Uma barra
  de alterações não salvas só, com os textos da seção em edição e "Salvar vínculo" nas duas seções; cada seção mantém o seu `PUT`
  (`/agents/{id}/mcp-servers` ou `/agents/{id}/http-tools` com `{ operationIds }`), e um salvamento nunca envia as
  duas, então não há falha parcial. A guarda de saída vale para as duas seções.
- **Contador da aba (V4):** servidores MCP vinculados mais Ferramentas com pelo menos uma função vinculada, lido de
  `GET /agents/{id}`.
- **Papéis:** os mesmos do vínculo com MCP. O Leitor vê as caixas marcadas e desabilitadas, "Ver funções" e o link do
  nome, sem a barra, sem "Salvar vínculo" e sem "Nova ferramenta"; o Operador não vê "Nova ferramenta" (V2).
- **Os testes da seção Servidores MCP e do `AgentToolsTab` passam sem alterar asserção.** Só o *setup* muda (o mock do
  catálogo de Ferramentas). As duas asserções existentes do contador (`AgentDetailPage.test.tsx`, "exibe contadores
  nas abas conforme os vínculos do agente" e "oculta o contador da aba quando o vínculo está vazio") **não mudam**:
  os fixtures delas não têm `httpTools`, e a soma dá o mesmo número. O sentido novo do contador entra por testes
  novos.

Sem mudança no `apps/api`, no `apps/workers` nem em `libs/`: todas as rotas usadas estão na `main` (`1be6b2b`).

## Capabilities

### New Capabilities
- `agent-http-tool-binding-ui`: a seção Ferramentas da aba Ferramentas do agente — linhas, caixa da Ferramenta com
  estado intermediário, funções, "Não vinculado", Ferramenta inativa, endpoint novo, colisão antecipada e recusada,
  nota do dedupe, salvamento por `PUT /agents/{id}/http-tools`, papéis.

### Modified Capabilities
- `agent-mcp-binding-ui`: a aba passa a ter duas seções; o vínculo MCP vira a seção "Servidores MCP" (estado vazio da
  seção, não da aba); a barra de alterações é uma só para as duas seções, com edição exclusiva; o aviso ao sair vale
  para qualquer seção com alteração.
- `agent-catalog-ui`: o contador da aba Ferramentas soma servidores MCP e Ferramentas vinculadas (V4).
- `panel-roles`: o que o Leitor e o Operador não veem na seção Ferramentas da aba do agente.

## Impact

- **`apps/frontend`:** `features/agents/components/AgentToolsTab.tsx` (vira o dono das duas seções, da barra e da
  guarda), componentes novos da seção Ferramentas (`AgentHttpToolsSection`, `AgentHttpToolRow`) e um utilitário puro
  do rascunho (`utils/httpToolBindingDraft.ts`); `pages/AgentDetailPage.tsx` (contador); `api/agentsApi.ts` e
  `api/useAgents.ts` (`replaceAgentHttpTools` e a mutação, no molde das outras três). Lê `useHttpToolsQuery` e
  `useHttpToolOperationsQuery` da feature `http-tools`, sem cliente novo. `AgentMcpServerRow.tsx` não muda.
- **Testes:** novos para a seção e o utilitário; `AgentToolsTab.test.tsx` e `AgentDetailPage.test.tsx` ganham o mock
  do catálogo de Ferramentas no setup e testes novos, sem asserção existente alterada.
- **Documentação:** `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` antes do archive; `docs/inventario-testes.md` se o
  inventário pedir.
- **Sem migração, sem rota nova, sem versão.** Validação visual na homologação pós-merge (convenção 14).

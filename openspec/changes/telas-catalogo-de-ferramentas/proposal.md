**Issue:** #347

## Why

Fatia 6 das Ferramentas REST (#340). O catálogo de Ferramentas existe no `apps/api` desde a #342 (`/http-tools`), com
operações (#343), vínculo (#344), execução (#345) e teste de operação (#346), mas nada disso tem tela: hoje só se
cadastra uma Ferramenta chamando a API direto. Esta change dá ao painel a lista, o cadastro, o detalhe, a edição e a
desativação da Ferramenta, pelo protótipo aprovado, e é o segundo consumidor do bloco de autenticação do formulário do
servidor MCP, que por isso sai do `McpServerForm` para um componente compartilhado (D5 da #340; convenção 2).

## What Changes

- **Menu "Ferramentas"** (`/http-tools`) na navegação principal, depois de "Servidores MCP", para os três papéis.
- **Lista**: título, descrição curta, "Nova ferramenta" (só Admin) e uma tabela com nome e descrição, URL base,
  autenticação, quantidade de endpoints, quantidade de agentes e status. Sem quadros de contagem. A quantidade de
  agentes é derivada de `GET /agents` (o `httpTools` que a #344 pôs no agente), como o MCP faz.
- **`operationCount` na resposta da Ferramenta (`apps/api`)**: a coluna "Endpoints" não tem fonte agregada hoje, e
  a tela não faz uma chamada por linha. A resposta de `/http-tools` ganha a quantidade de operações da Ferramenta,
  contada no banco. É a única mudança fora do `apps/frontend`.
- **Cadastro e edição**: Identificação (nome; descrição só para o operador, que nunca chega ao modelo), Destino (URL
  base; timeout de 1 a 30 s e limite de 1.000 a 20.000 caracteres, com o motivo da faixa na ajuda) e Autenticação.
  Ações no fim, à esquerda: principal (Cadastrar / Salvar), Cancelar e, só com OAuth, "Testar conexão" (contorno).
- **Bloco de autenticação compartilhado**: os cartões 2 × 2, os rótulos de `authTypeLabels`, os campos na mesma
  ordem e com os mesmos textos, as prévias (header customizado e fluxo do token OAuth), os avisos de troca de tipo e
  de destino. Sai do `McpServerForm` para um componente fora de `features/mcp-servers`, junto com os utilitários de
  que ele depende. As telas do MCP não mudam de forma visível, e os testes do `McpServerForm` passam sem alteração de
  asserção. Diferenças da Ferramenta, por parâmetro: o `resource` do OAuth vem desligado por padrão, com o texto do
  porquê; o vocabulário do destino é "URL base" e "Ferramenta", não "Url do servidor MCP".
- **Papéis no formulário** (a API já decide; a tela reflete):
  - Operador: URL base e URL de token travadas, com nota; o cartão OAuth desabilitado quando a Ferramenta não é
    OAuth ("entrar no OAuth acrescenta um destino: só o Admin"); pode sair do OAuth, e aí a credencial nova é
    obrigatória;
  - Admin trocando a URL base: quando alguma operação tem valor fixo secreto, aviso antes de salvar com a quantidade
    de operações que continuarão enviando o segredo ao novo destino (requisito da #343).
- **"Testar conexão" só com OAuth**, só obtém o token (`/http-tools/token-test` e `/http-tools/{id}/token-test`),
  com a lista própria de motivos da Ferramenta e o texto de cada um.
- **Detalhe**: cabeçalho com Editar, "Testar conexão" (só OAuth) e Desativar (contorno vermelho, confirmação em
  modal que nomeia os agentes afetados) ou Ativar; quadro de configuração; card "Agentes que usam esta ferramenta".
  Sem Excluir (a API responde `405`), e nada na tela sugere que a falta de exclusão torna a Ferramenta segura
  (convenção 13). A tabela de endpoints é da #348.
- **Acordo dos motivos**: teste no `apps/api` que lê a união e o `Record` reais da tela da Ferramenta e compara com o
  que a API serializa de `HttpToolTokenTestFailureReason`, no molde do `McpFailureReasonWireAgreementTests`; entra
  como leitor cruzado no `scripts/selecionar-testes.py`.

Fora: operações e o modal "Testar" (#348), a aba Ferramentas do agente (#349), "Importar de OpenAPI".

**Sem a #348, a tela fica pela metade.** Até a #348 chegar, a Ferramenta só é cadastrada, editada, desativada e
testada (token) pela tela; as operações continuam só pela API (`/http-tools/{id}/operations`). A decisão de implantar
esta change junto com a #348 ou separada fica para o PR.

## Capabilities

### New Capabilities

- `http-tool-catalog-ui`: as telas do catálogo de Ferramentas no `apps/frontend`: lista, cadastro, detalhe, edição,
  ativação e desativação, o teste de token, os papéis no formulário, o aviso dos segredos na troca da URL base e o
  acordo dos motivos com a API.

### Modified Capabilities

- `http-tool-catalog`: a resposta da Ferramenta ganha `operationCount`; o acordo dos motivos do teste de token com o
  `apps/frontend` passa a ser requisito (nasce com a tela).
- `mcp-server-catalog-ui`: o bloco de autenticação do formulário passa a vir do componente compartilhado, sem mudança
  de comportamento nem de texto.
- `panel-roles`: as rotas `/http-tools` na guarda (cadastro só do Admin, edição de Admin e Operador) e o que o
  Operador e o Leitor não veem nelas.
- `frontend-app-shell`: o item "Ferramentas" na navegação principal, e a ordem dos itens que o requisito de
  "Modelos" fixa.

## Impact

- `apps/frontend`: `features/http-tools/` (nova: tipos, API, hooks, páginas, componentes, testes); o bloco de
  autenticação e os utilitários dele saem de `features/mcp-servers/` para um lugar compartilhado; `McpServerForm`
  passa a consumi-lo; rotas, guarda de papel e navegação; `features/agents/types` ganha `httpTools` no agente.
- `apps/api`: `operationCount` em `HttpToolResponse` e nas consultas/comandos que a montam; o teste de acordo
  `HttpToolFailureReasonWireAgreementTests`; testes da contagem.
- `libs/OutboundDestinations.Tests`: o `EdgeSpaceListAgreementTests` lê `urlChanged.ts` no lugar novo (só o
  caminho muda).
- `scripts/selecionar-testes.py`: o leitor cruzado novo e os caminhos que mudam de lugar; testes do seletor.
- Sem migração, sem dependência nova, sem mudança em `apps/workers`.

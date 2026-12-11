## MODIFIED Requirements

### Requirement: Guarda de rota por papel
As rotas abaixo SHALL mostrar a tela de acesso negado, sem montar a página e sem chamar o servidor, quando o papel da sessão não está na coluna "papéis":

| rotas | papéis |
|---|---|
| `/users`, `/users/:id`, `/identity`, `/applications`, `/applications/new`, `/applications/:id`, `/applications/:id/edit`, `/models`, `/http-tools/new` | Admin |
| `/agents/new`, `/agents/:id/edit`, `/mcp-servers/new`, `/mcp-servers/:id/edit`, `/http-tools/:id/edit`, `/http-tools/:id/operations/new`, `/http-tools/:id/operations/:operationId/edit`, `/knowledge-bases/new`, `/knowledge-bases/:id/edit`, `/channels/new`, `/channels/:id/edit`, `/channels/:id/sessions/:sessionId` | Admin, Operador |

As outras rotas autenticadas SHALL abrir para os três papéis, inclusive `/http-tools` e `/http-tools/:id`. A guarda SHALL NOT substituir a recusa do servidor: com o papel do id token na coluna, a página carrega, e o `403` do servidor segue "O 403 na carga e na ação".

O cadastro de Ferramenta é só do Admin porque cadastrar é escolher o destino das chamadas (V2 da #340; capability `http-tool-catalog`); a edição abre para o Operador, que edita o que não é destino. O editor de endpoint abre para o Admin e o Operador, como as rotas de escrita das operações no `apps/api` (o Operador edita endpoints dentro de um host aprovado).

#### Scenario: Operador em /users
- **WHEN** a sessão de um Operador abre `/users`
- **THEN** a página mostra "Você não tem acesso a esta página.", e nenhum `GET /users` é feito

#### Scenario: Leitor numa sessão de canal
- **WHEN** a sessão de um Leitor abre `/channels/c1/sessions/s1`
- **THEN** a página mostra a tela de acesso negado, e nenhum `GET /channels/c1/sessions` nem `GET /sessions/s1/messages` é feito

#### Scenario: Operador cria agente
- **WHEN** a sessão de um Operador abre `/agents/new`
- **THEN** o formulário do agente aparece

#### Scenario: Admin em Identidade
- **WHEN** a sessão de um Admin abre `/identity`
- **THEN** a página Identidade carrega

#### Scenario: Operador e Leitor numa aplicação externa
- **WHEN** a sessão de um Operador abre `/applications/a1`, e depois a de um Leitor abre `/applications/new`
- **THEN** as duas mostram "Você não tem acesso a esta página.", e nenhuma chamada a `/applications/` é feita

#### Scenario: Admin nas aplicações externas
- **WHEN** a sessão de um Admin abre `/applications`
- **THEN** a lista de aplicações carrega

#### Scenario: Operador e Leitor na curadoria de modelos
- **WHEN** a sessão de um Operador abre `/models`, e depois a de um Leitor
- **THEN** as duas mostram "Você não tem acesso a esta página.", e nenhuma chamada a `/providers/models` nem a `/providers/{provider}/vendor-models` é feita

#### Scenario: Admin na curadoria de modelos
- **WHEN** a sessão de um Admin abre `/models`
- **THEN** a página "Modelos" carrega a partir de `GET /providers/models`

#### Scenario: Operador no cadastro de Ferramenta
- **WHEN** a sessão de um Operador abre `/http-tools/new`
- **THEN** a página mostra "Você não tem acesso a esta página.", e nenhuma chamada a `/http-tools` é feita

#### Scenario: Operador na edição de Ferramenta
- **WHEN** a sessão de um Operador abre `/http-tools/f1/edit`
- **THEN** o formulário da Ferramenta aparece, a partir de `GET /http-tools/f1`

#### Scenario: Leitor na edição de Ferramenta
- **WHEN** a sessão de um Leitor abre `/http-tools/f1/edit`
- **THEN** a página mostra a tela de acesso negado, e nenhum `GET /http-tools/f1` é feito

#### Scenario: Leitor na lista e no detalhe de Ferramentas
- **WHEN** a sessão de um Leitor abre `/http-tools`, e depois `/http-tools/f1`
- **THEN** as duas páginas carregam

#### Scenario: Operador no editor de endpoint
- **WHEN** a sessão de um Operador abre `/http-tools/f1/operations/new`, e depois `/http-tools/f1/operations/o1/edit`
- **THEN** o editor de endpoint aparece nas duas, o segundo a partir de `GET /http-tools/f1/operations/o1`

#### Scenario: Leitor no editor de endpoint
- **WHEN** a sessão de um Leitor abre `/http-tools/f1/operations/new`, e depois `/http-tools/f1/operations/o1/edit`
- **THEN** as duas mostram a tela de acesso negado, e nenhuma chamada a `/http-tools/f1/operations` é feita

### Requirement: O que cada papel vê nas telas de domínio
O que o papel nunca pode fazer SHALL NOT aparecer: botão, link, aba ou barra de alterações. Desabilitar SHALL ficar para o que o papel pode fazer, mas o estado do objeto impede (como "Excluir" com a base ativa). O controle que mostra estado, como a caixa de um vínculo, SHALL continuar visível e sem edição para quem não pode mudá-lo.

O Admin e o Operador SHALL ver tudo o que esta tabela lista, exceto o que a tabela do Operador abaixo tira dele. O Leitor SHALL ver as páginas e os dados, e SHALL NOT ver:

| página | o que o Leitor não vê |
|---|---|
| `/agents` | "Novo agente" |
| `/agents/:id` | "Editar", "Ativar", "Desativar"; na aba Ferramentas, "Salvar vínculo", a barra de alterações e "Cadastrar servidor MCP"; na aba Conhecimento, "Vincular base", "Desvincular" e "Salvar bases de conhecimento"; na aba Delegação, "Salvar delegações" e a barra de alterações |
| `/agents/:id`, abas Ferramentas e Delegação | as caixas continuam visíveis, marcadas como o vínculo lido, e desabilitadas |
| `/mcp-servers` | "Novo servidor MCP" |
| `/mcp-servers/:id` | "Editar", "Ativar", "Desativar", "Testar conexão" |
| `/http-tools` | "Nova ferramenta" |
| `/http-tools/:id` | "Editar", "Ativar", "Desativar", "Testar conexão"; na tabela de endpoints, "Novo endpoint" e o link do nome da função para o editor |
| `/knowledge-bases` | "Nova base", "Criar a primeira base" |
| `/knowledge-bases/:id` | "Editar", "Ativar", "Desativar", "Excluir", "Sincronizar agora", "Tentar sincronizar agora", "Adicionar documento", e, em cada documento, "Atualizar", "Excluir" e "Reindexar documento" |
| `/channels` | "Novo canal" |
| `/channels/:id` | "Editar", "Ativar", "Desativar" e a aba Sessões (`inbox-channel-catalog-ui`) |

O Operador SHALL NOT ver, e SHALL NOT editar, o que nas Ferramentas é só do Admin (decisão V2 da #340; capability `http-tool-catalog`):

| página | o que o Operador não vê ou não edita |
|---|---|
| `/http-tools` | "Nova ferramenta" (não vê) |
| `/http-tools/:id/edit` | a URL base e a URL de token aparecem preenchidas e desabilitadas, com a nota de que só o Admin as altera; o cartão "OAuth (client credentials)" aparece desabilitado, com a nota "Entrar no OAuth acrescenta um destino: só o Admin.", quando o tipo salvo não é OAuth |

O Leitor SHALL continuar vendo, nessas páginas: as listas, os detalhes, "Ver tools" e o catálogo de tools, os documentos, as abas Histórico, Diagnóstico e Insights, o estado da origem sincronizada, o "Copiar" do webhook, e, nas Ferramentas, o quadro de configuração, o card de agentes e a tabela de endpoints, com os valores fixos secretos mascarados.

#### Scenario: Leitor no detalhe da base
- **WHEN** a sessão de um Leitor abre o detalhe de uma base sincronizada com um documento com falha
- **THEN** não há "Sincronizar agora", "Reindexar documento", "Editar", "Desativar" nem "Excluir", e o documento e o estado da sincronização aparecem

#### Scenario: Leitor nas abas do agente
- **WHEN** a sessão de um Leitor abre a aba Ferramentas de um agente com um servidor vinculado
- **THEN** a caixa do servidor aparece marcada e desabilitada, e não há "Salvar vínculo"

#### Scenario: Leitor no MCP
- **WHEN** a sessão de um Leitor abre o detalhe de um servidor MCP
- **THEN** não há "Testar conexão", e "Ver tools" continua

#### Scenario: Operador vê as escritas
- **WHEN** a sessão de um Operador abre o detalhe de uma base sincronizada
- **THEN** "Sincronizar agora", "Editar" e "Desativar" aparecem

#### Scenario: Leitor nas Ferramentas
- **WHEN** a sessão de um Leitor abre a lista de Ferramentas e o detalhe de uma Ferramenta OAuth ativa
- **THEN** não há "Nova ferramenta", "Editar", "Testar conexão", "Desativar" nem "Ativar", e o quadro de configuração e o card de agentes aparecem

#### Scenario: Operador nas Ferramentas
- **WHEN** a sessão de um Operador abre a lista de Ferramentas e o detalhe de uma Ferramenta OAuth ativa
- **THEN** a lista não tem "Nova ferramenta", e o detalhe tem "Editar", "Testar conexão" e "Desativar"

#### Scenario: Leitor na tabela de endpoints
- **WHEN** a sessão de um Leitor abre o detalhe de uma Ferramenta com dois endpoints
- **THEN** a tabela mostra os dois, sem "Novo endpoint", e o nome de cada função é texto, sem link para o editor

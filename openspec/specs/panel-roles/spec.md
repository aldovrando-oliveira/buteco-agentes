# panel-roles Specification

## Purpose
Diz como o painel (`apps/frontend`) trata o papel da sessão (Admin, Operador e Leitor da #184):
um mapeamento só entre o claim `role` do id token e o campo `papel` das respostas, o papel
desconhecido valendo Leitor, a guarda de rota por papel (que não substitui a recusa do servidor),
a tela de acesso negado, o `403` na carga e na ação, e o que cada papel vê nas telas de domínio.
Introduzida pela change `papeis-no-painel` (#185; ver
`openspec/changes/archive/2026-11-09-papeis-no-painel/`).
## Requirements
### Requirement: Um mapeamento só entre o claim role e o campo papel
`apps/frontend` SHALL converter o papel por um módulo só (`src/auth/roles.ts`), com esta tabela, e nenhum outro arquivo SHALL comparar o claim `role` ou o campo `papel` com um literal:

| papel | claim `role` do id token | campo `papel` das respostas e dos corpos | rótulo |
|---|---|---|---|
| Admin | `admin` | `admin` | Admin |
| Operador | `operator` | `operador` | Operador |
| Leitor | `reader` | `leitor` | Leitor |

Valor fora da tabela, ausente ou de outro tipo SHALL virar papel desconhecido, e SHALL NOT virar nenhum dos três.

#### Scenario: Os três pares nos dois sentidos
- **WHEN** o módulo converte `operator` do claim e `operador` da resposta
- **THEN** os dois dão o papel Operador, com o rótulo "Operador", e o Operador convertido para o corpo da API dá `operador`

#### Scenario: Valor desconhecido
- **WHEN** o claim `role` é `superuser`, ou o campo `papel` é `operator` (o valor do claim no lugar do do fio)
- **THEN** o resultado é papel desconhecido, e não Admin, Operador nem Leitor

### Requirement: O papel da sessão vem do id token, e o desconhecido é Leitor
O papel da sessão SHALL ser o claim `role` do id token do registro da sessão, lido na hora como o `sub` (`panel-issuer-session`), sem campo novo no registro. Papel desconhecido ou sessão sem id token legível SHALL valer como **Leitor** para tudo o que a tela mostra, até a renovação trazer um id token com papel. Quando o registro muda, nesta aba ou noutra, o menu, os botões e as guardas de rota SHALL refletir o papel novo sem recarregar a página.

#### Scenario: Id token sem role
- **WHEN** a sessão tem um id token sem o claim `role`
- **THEN** a barra lateral não tem a seção "Acesso", e a lista de agentes não tem "Novo agente"

#### Scenario: A promoção chega sem recarregar
- **WHEN** a sessão de um Leitor está em `/agents`, e uma renovação grava um id token com `role` `operator`
- **THEN** "Novo agente" aparece sem recarregar a página

#### Scenario: O rebaixamento chega pela outra aba
- **WHEN** outra aba grava um id token com `role` `reader` no lugar de um com `admin`
- **THEN** esta aba tira a seção "Acesso" da barra lateral sem recarregar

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

### Requirement: Tela de acesso negado
A tela de acesso negado SHALL ser um componente só, no lugar do conteúdo da página e dentro da casca (menu e rodapé visíveis), como o quadro `AcessoNegado` (`estado=pagina`), com `role="alert"`:
- o título "Você não tem acesso a esta página.";
- o texto "Se o seu papel mudou há pouco, a mudança pode levar até 15 minutos para chegar a todo o painel.";
- o link "Ir para o Inventário", para `/inventory`.

O texto SHALL NOT nomear o papel da sessão.

#### Scenario: Os textos e o link
- **WHEN** a tela de acesso negado aparece
- **THEN** ela mostra o título, o texto do prazo e o link "Ir para o Inventário" para `/inventory`, e não contém "Operador", "Leitor" nem "Admin"

### Requirement: O 403 na carga e na ação
Quando a consulta principal de uma página responde `403`, a página SHALL mostrar a tela de acesso negado no lugar do conteúdo, e não o erro de carga dela. Quando outra consulta da página, ou uma ação, recebe `403`, o lugar onde a ação mostra a falha SHALL mostrar o aviso do quadro `AcessoNegado` (`estado=acao`), vermelho, com `role="alert"`: "Você não tem permissão para esta ação." e, abaixo, "Se o seu papel mudou há pouco, a mudança pode levar até 15 minutos para chegar a todo o painel.". O `403` que traz `title` de `problem+json` SHALL mostrar o `title` no aviso da ação, como já fazem os `403` "a si mesmo" de Editar usuário (`panel-user-detail-page`).

#### Scenario: Detalhe do agente com 403
- **WHEN** `GET /agents/a1` responde `403` sem corpo
- **THEN** `/agents/a1` mostra "Você não tem acesso a esta página.", e não "Não foi possível carregar o agente."

#### Scenario: Ação recusada pelo papel
- **WHEN** a sessão de um Operador aciona "Desativar" num agente, e `POST /agents/a1/deactivate` responde `403` sem corpo
- **THEN** a página mostra "Você não tem permissão para esta ação." com o texto do prazo, e o agente continua no estado lido

### Requirement: O que cada papel vê nas telas de domínio
O que o papel nunca pode fazer SHALL NOT aparecer: botão, link, aba ou barra de alterações. Desabilitar SHALL ficar para o que o papel pode fazer, mas o estado do objeto impede (como "Excluir" com a base ativa). O controle que mostra estado, como a caixa de um vínculo, SHALL continuar visível e sem edição para quem não pode mudá-lo.

O Admin e o Operador SHALL ver tudo o que esta tabela lista, exceto o que a tabela do Operador abaixo tira dele. O Leitor SHALL ver as páginas e os dados, e SHALL NOT ver:

| página | o que o Leitor não vê |
|---|---|
| `/agents` | "Novo agente" |
| `/agents/:id` | "Editar", "Ativar", "Desativar"; na aba Ferramentas, "Salvar vínculo" (nas duas seções), a barra de alterações, "Cadastrar servidor MCP" e "Nova ferramenta"; na aba Conhecimento, "Vincular base", "Desvincular" e "Salvar bases de conhecimento"; na aba Delegação, "Salvar delegações" e a barra de alterações |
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
| `/agents/:id`, aba Ferramentas | "Nova ferramenta" no estado vazio da seção Ferramentas (não vê) |
| `/http-tools/:id/edit` | a URL base e a URL de token aparecem preenchidas e desabilitadas, com a nota de que só o Admin as altera; o cartão "OAuth (client credentials)" aparece desabilitado, com a nota "Entrar no OAuth acrescenta um destino: só o Admin.", quando o tipo salvo não é OAuth |

O Leitor SHALL continuar vendo, nessas páginas: as listas, os detalhes, "Ver tools" e o catálogo de tools, os documentos, as abas Histórico, Diagnóstico e Insights, o estado da origem sincronizada, o "Copiar" do webhook, na seção Ferramentas da aba do agente, "Ver funções", as funções e o link do nome da Ferramenta para o detalhe, e, nas Ferramentas, o quadro de configuração, o card de agentes e a tabela de endpoints, com os valores fixos secretos mascarados.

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

#### Scenario: Leitor na seção Ferramentas do agente
- **WHEN** a sessão de um Leitor abre a aba Ferramentas de um agente com uma função de Ferramenta vinculada
- **THEN** a caixa da Ferramenta e a da função aparecem marcadas e desabilitadas, "Ver funções" e o link do nome aparecem, e não há "Salvar vínculo" nem barra de alterações

#### Scenario: Operador na seção Ferramentas do agente
- **WHEN** a sessão de um Operador abre a aba Ferramentas de um agente, com o catálogo de Ferramentas vazio
- **THEN** a seção diz que não há Ferramenta cadastrada, sem "Nova ferramenta", e as caixas da seção Servidores MCP estão habilitadas

#### Scenario: Admin na seção Ferramentas vazia
- **WHEN** a sessão de um Admin abre a aba Ferramentas de um agente, com o catálogo de Ferramentas vazio
- **THEN** a seção oferece "Nova ferramenta", com link para `/http-tools/new`


## MODIFIED Requirements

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

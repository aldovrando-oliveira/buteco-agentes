## MODIFIED Requirements

### Requirement: Detalhe da Ferramenta
O `apps/frontend` SHALL prover em `/http-tools/{id}` o detalhe a partir de `GET /http-tools/{id}`, com o cabeçalho de
detalhe (volta para "Ferramentas", nome, indicador de estado e descrição) e, à direita, só para Admin e Operador, as
ações nesta ordem: "Editar", "Testar conexão" (só com OAuth gravado) e "Desativar" com contorno vermelho, ou "Ativar"
na Ferramenta inativa. O corpo SHALL ter:

- o quadro de configuração: "URL base" (monoespaçada), "Timeout" (`N s`), "Limite da resposta" (`N caracteres`),
  "Endpoints" (`operationCount`), "Autenticação" pelo rótulo do tipo, e as linhas do tipo com os rótulos e valores do
  detalhe do servidor MCP ("Header"; as linhas OAuth, com "Parâmetro resource" "Enviado" ou "Não enviado"; a linha da
  credencial "•••••••• cifrado, nunca devolvido pela API", "Client secret" no OAuth), sem nenhum valor de credencial;
- o card "Agentes que usam esta ferramenta", derivado de `GET /agents`: cada agente com o nome em link para o
  detalhe dele, a quantidade de endpoints vinculados ("1 endpoint vinculado", "N endpoints vinculados") e o estado do
  agente; sem agente, "Nenhum agente usa esta ferramenta."; com `GET /agents` em falha, "Não foi possível carregar os
  agentes.", e o resto do detalhe carrega;
- o card "Endpoints", abaixo dos dois, com a tabela de endpoints da Ferramenta (capability `http-tool-operation-ui`,
  "Tabela de endpoints no detalhe da Ferramenta").

O detalhe SHALL NOT ter card de desativação no corpo, nem ação de excluir a Ferramenta, nem texto que relacione a ausência de
exclusão a segurança. `404` SHALL mostrar "Ferramenta não encontrada.", e `403` a tela de acesso negado.

#### Scenario: Detalhe de uma Ferramenta OAuth ativa
- **WHEN** um Admin abre o detalhe de uma Ferramenta OAuth ativa, com 4 operações e `oauthSendResource: false`
- **THEN** o cabeçalho tem "Editar", "Testar conexão" e "Desativar", nesta ordem, e o quadro mostra "Endpoints" 4,
  "OAuth (client credentials)", "Não enviado" e o client secret mascarado

#### Scenario: Ferramenta inativa
- **WHEN** um Operador abre o detalhe de uma Ferramenta inativa
- **THEN** o cabeçalho tem "Ativar" no lugar de "Desativar"

#### Scenario: Sem exclusão
- **WHEN** um Admin abre o detalhe de uma Ferramenta e o modal de desativação
- **THEN** nenhum botão, link ou texto da página e do modal contém "Excluir" ou "exclu"

#### Scenario: Agentes que usam a Ferramenta
- **WHEN** dois agentes têm a Ferramenta em `httpTools`, um com uma operação e outro com três
- **THEN** o card mostra os dois pelo nome, com "1 endpoint vinculado" e "3 endpoints vinculados", e o estado de cada
  um

#### Scenario: Ferramenta inexistente
- **WHEN** `GET /http-tools/{id}` responde `404`
- **THEN** a página mostra "Ferramenta não encontrada."

#### Scenario: Detalhe com a tabela de endpoints
- **WHEN** um Operador abre o detalhe de uma Ferramenta com duas operações
- **THEN** a página mostra o quadro de configuração, o card de agentes e o card "Endpoints" com as duas, e nenhum
  botão, link ou texto da página contém "Excluir" ou "exclu"

### Requirement: Botões dizem a ação
Nas telas da Ferramenta e do endpoint, o texto de um botão SHALL ser só a ação ("Cadastrar", "Salvar", "Cancelar",
"Editar", "Testar conexão", "Ativar", "Desativar", "Testar", "Executar", "Excluir"), sem o nome da entidade, exceto
"Nova ferramenta" na lista, "Novo endpoint" na tabela de endpoints e "O que o agente vê", que é o nome da prévia no
protótipo aprovado.

#### Scenario: Botões do cadastro e da edição
- **WHEN** o Admin abre o cadastro e depois a edição de uma Ferramenta
- **THEN** o botão principal diz "Cadastrar" no cadastro e "Salvar" na edição, e nenhum botão contém "ferramenta"

#### Scenario: Botões do editor de endpoint
- **WHEN** o Operador abre o cadastro e depois a edição de um endpoint
- **THEN** o botão principal diz "Cadastrar" no cadastro e "Salvar" na edição, e nenhum botão contém "endpoint" nem
  "ferramenta"

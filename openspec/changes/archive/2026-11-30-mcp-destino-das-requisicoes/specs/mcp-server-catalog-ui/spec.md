## ADDED Requirements

### Requirement: Orientação dos motivos de destino, redirect e resposta inesperada
A interface SHALL exibir, no resultado do teste de conexão do formulário e do
re-teste no detalhe do servidor (`ConnectionTestResultAlert`), uma orientação em
linguagem do operador para os motivos `DestinationBlocked`, `RedirectRefused` e
`UnexpectedResponse`, no mesmo lugar e na mesma forma das orientações dos motivos
existentes, com a `message` da API como detalhe secundário. As orientações SHALL
ser: para `DestinationBlocked`, "Destino bloqueado — a Url aponta para um endereço
que esta instalação não acessa. Use o endereço do servidor MCP que a plataforma pode
alcançar."; para `RedirectRefused`, "Redirecionamento recusado — o servidor
respondeu com um redirecionamento, que não é seguido. Cadastre a URL final do
servidor MCP."; para `UnexpectedResponse`, "Resposta inesperada — a Url respondeu,
mas não aceitou a conexão MCP. Confira se ela é o endpoint MCP do servidor." (os
textos do protótipo aprovado, versão `1795996961-3745`, `design/PROTOTIPO.md`). O
catálogo de tools do detalhe, a linha do servidor na aba de tools do agente e o erro
do vínculo de tools SHALL continuar mostrando a `message` da API, que passa a ser o
texto fixo do motivo.

#### Scenario: Destino bloqueado no teste do formulário
- **WHEN** o teste de conexão do formulário devolve `DestinationBlocked`
- **THEN** a interface mostra a orientação de destino bloqueado e a mensagem da API
  como detalhe

#### Scenario: Redirect recusado no detalhe do servidor
- **WHEN** o re-teste no detalhe do servidor devolve `RedirectRefused`
- **THEN** a interface mostra a orientação de cadastrar a URL final

#### Scenario: Resposta inesperada no catálogo de tools
- **WHEN** a descoberta de tools no detalhe devolve `UnexpectedResponse` com a
  mensagem "O servidor MCP respondeu com HTTP 500."
- **THEN** o catálogo mostra essa mensagem no alerta de falha, com "Tentar
  novamente"

### Requirement: Erro do formato da URL no formulário
O formulário de cadastro e de edição de servidor MCP SHALL exibir no campo Url o
erro de validação que a API devolver em `url`, com o texto da API, sem duplicar a
regra do formato no frontend.

#### Scenario: Url com esquema recusado
- **WHEN** o usuário salva um servidor com `ftp://mcp.exemplo.com/mcp` e a API
  responde 400 em `url`
- **THEN** o campo Url mostra "Informe uma URL absoluta http ou https, sem usuário
  e senha."

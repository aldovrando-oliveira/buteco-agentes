## ADDED Requirements

### Requirement: Bloco de autenticação compartilhado com as Ferramentas
O formulário de servidor MCP SHALL usar o bloco de autenticação compartilhado do `apps/frontend`, o
mesmo que o formulário de Ferramenta usa (capability `http-tool-catalog-ui`): o seletor de tipo em
cartões, o nome do header, os campos OAuth, o campo de credencial com os avisos de troca de tipo e de
Url, a forma de autenticação do cliente, a caixa do `resource` e as caixas de prévia, com os textos do
servidor MCP declarados no próprio `features/mcp-servers`.

A extração SHALL NOT mudar nenhum comportamento, texto, ordem de campo, padrão nem corpo enviado
descrito nos outros requisitos desta capability: o `resource` continua ligado por padrão, e todas as
frases continuam falando da "Url do servidor MCP". O teste de conexão do formulário (o botão, as notas e
o resultado) SHALL continuar no formulário do servidor MCP, fora do bloco.

#### Scenario: Os testes do formulário do MCP não mudam
- **WHEN** o bloco de autenticação passa a vir do componente compartilhado
- **THEN** os testes existentes do formulário, do cadastro e da edição de servidor MCP passam sem
  nenhuma asserção acrescentada, removida ou alterada

#### Scenario: Uma frase do MCP mudada no componente compartilhado é percebida
- **WHEN** o aviso "Mudou a Url do servidor MCP. Ao salvar, a credencial salva passa a ser usada na Url
  nova. Para usar outra credencial, informe-a abaixo." é alterado nos textos do servidor MCP
- **THEN** um teste existente do formulário do servidor MCP reprova

#### Scenario: O resource continua ligado no MCP
- **WHEN** o usuário seleciona "OAuth (client credentials)" no cadastro de servidor MCP
- **THEN** a caixa "Enviar o parâmetro resource no pedido de token" aparece marcada, com a descrição
  "Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o
  parâmetro."

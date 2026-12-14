# mcp-server-catalog-ui Specification

## Purpose

TBD - defined by change frontend-mcp-servidores-catalogo. Update Purpose after archive.
## Requirements
### Requirement: Listagem de servidores MCP na interface
O sistema SHALL prover, em `apps/frontend`, uma página que lista os
servidores MCP cadastrados consumindo `GET /mcp-servers`, exibindo para
cada servidor o nome (com link para o detalhe), a URL, o tipo de
autenticação (`AuthType`), quantos agentes usam aquele servidor e um
indicador do estado (`isActive`), além de um botão para iniciar o
cadastro de um novo servidor MCP. A página SHALL exibir a quantidade de
servidores cadastrados e um campo de busca por nome ou url, aplicado no
cliente sobre a coleção já carregada. A quantidade de agentes SHALL ser
derivada no cliente a partir de `GET /agents`, percorrendo os vínculos de
cada agente, já que a API não oferece consulta inversa; quando algum
desses agentes está vinculado ao servidor sem nenhuma tool permitida, a
interface SHALL sinalizar quantos estão nessa situação.

#### Scenario: Lista carregada com sucesso
- **WHEN** o usuário acessa a página de servidores MCP e existem
  servidores cadastrados
- **THEN** a interface exibe, para cada servidor, o nome com link para o
  detalhe, a URL, o tipo de autenticação, quantos agentes o usam, um
  indicador visual do estado (ativo ou inativo), a quantidade de
  servidores cadastrados, e um botão para cadastrar um novo servidor MCP

#### Scenario: Lista vazia
- **WHEN** o usuário acessa a página de servidores MCP e não existe
  nenhum servidor cadastrado
- **THEN** a interface indica que não há servidores MCP cadastrados e
  mantém visível o botão para cadastrar um novo

#### Scenario: Erro ao carregar a lista
- **WHEN** a chamada a `GET /mcp-servers` falha (erro de rede ou resposta
  de erro do servidor)
- **THEN** a interface exibe um estado de erro na página, sem quebrar a
  navegação do restante da aplicação

#### Scenario: Indicador distingue servidor MCP inativo na lista
- **WHEN** a lista inclui um servidor MCP com `isActive: false`
- **THEN** a interface exibe, na linha desse servidor, um indicador
  visual diferente do usado para servidores com `isActive: true`

#### Scenario: Servidor sem nenhum agente usando é identificado como tal
- **WHEN** a lista inclui um servidor MCP que nenhum agente do catálogo
  tem entre seus vínculos
- **THEN** a interface indica, na linha desse servidor, que nenhum agente
  o usa, em vez de exibir uma contagem zerada sem explicação

#### Scenario: Aviso de agentes vinculados sem nenhuma tool na listagem
- **WHEN** a lista inclui um servidor MCP que um ou mais agentes têm
  vinculado com a lista de tools permitidas vazia
- **THEN** a interface sinaliza, na linha desse servidor, quantos agentes
  estão vinculados a ele sem nenhuma tool

#### Scenario: Falha ao carregar o catálogo de agentes não quebra a listagem
- **WHEN** a chamada a `GET /agents` falha enquanto `GET /mcp-servers`
  responde normalmente
- **THEN** a interface continua exibindo a lista de servidores com nome,
  URL, autenticação e estado, apenas sem a informação de uso

#### Scenario: Busca por nome ou url
- **WHEN** o usuário digita um termo no campo de busca da listagem de
  servidores MCP
- **THEN** a interface exibe apenas os servidores cujo nome ou url contém
  aquele termo, sem enviar nenhuma requisição nova

#### Scenario: Busca ignora maiúsculas e acentuação
- **WHEN** o usuário busca por um termo sem acentuação ou com caixa
  diferente da cadastrada
- **THEN** a interface encontra o servidor correspondente normalmente

#### Scenario: Nenhum servidor corresponde à busca
- **WHEN** existem servidores cadastrados, mas nenhum corresponde ao
  termo buscado
- **THEN** a interface indica que nenhum servidor corresponde à busca,
  com uma mensagem distinta da usada quando não há nenhum servidor
  cadastrado

### Requirement: Cadastro de servidor MCP pela interface
O sistema SHALL prover, em `apps/frontend`, um formulário para cadastrar
um servidor MCP informando nome, descrição, URL e tipo de autenticação
(`None`, `BearerToken`, `CustomHeader` ou `OAuthClientCredentials`), enviando os dados via
`POST /mcp-servers`, e uma ação para cancelar o cadastro e voltar à
listagem sem enviar nenhuma requisição. O tipo de autenticação SHALL ser
escolhido numa lista de cartões com radio, um por tipo, cada um com título
e descrição curta, com os títulos "Nenhuma", "Bearer Token", "Token em
header customizado" e "OAuth (client credentials)", em até duas colunas. Abaixo de uma largura mínima do formulário os
cartões SHALL empilhar, e nenhum título SHALL quebrar linha nem ultrapassar
o cartão. O campo de credencial SHALL ser exibido e obrigatório apenas
quando o tipo selecionado exigir credencial, e SHALL se chamar "Token" com
`CustomHeader` e "Client secret" com `OAuthClientCredentials`. Com `CustomHeader`, o formulário SHALL exibir um campo
obrigatório "Nome do header", em fonte monoespaçada, e uma caixa que mostra
como a credencial sai em cada requisição ao servidor: o nome do header
digitado seguido do valor sempre mascarado. O nome do header SHALL ser
enviado como `authHeaderName` apenas com `CustomHeader`. A validação feita
no cliente SHALL se limitar à obrigatoriedade dos campos; a validação de
formato do nome do header e do valor do token SHALL ficar com a API, e a
interface SHALL exibir a mensagem que ela devolver. Com `OAuthClientCredentials`,
os campos, o envio e a caixa seguem os requisitos "Campos do tipo OAuth client
credentials no formulário" e "Caixa de como o token OAuth é obtido e enviado", e
a validação de formato dos campos OAuth e do client secret também fica com a API.

#### Scenario: Cadastro com sucesso sem autenticação
- **WHEN** o usuário preenche nome, descrição, URL válidos, seleciona
  `AuthType: None` e submete o formulário
- **THEN** a interface envia `POST /mcp-servers` sem nenhum campo de
  credencial e sem `authHeaderName`, exibe uma notificação de sucesso e
  redireciona o usuário para a página de detalhe do servidor recém-criado

#### Scenario: Cadastro com sucesso com autenticação por token
- **WHEN** o usuário preenche nome, descrição, URL válidos, seleciona
  `AuthType: BearerToken` e informa uma credencial não vazia, e submete o
  formulário
- **THEN** a interface envia `POST /mcp-servers` incluindo a credencial
  informada e sem `authHeaderName`, exibe uma notificação de sucesso e
  redireciona o usuário para a página de detalhe do servidor recém-criado

#### Scenario: Cadastro com sucesso com token em header customizado
- **WHEN** o usuário preenche nome, descrição, URL válidos, seleciona
  "Token em header customizado", informa o nome do header e um token não
  vazio, e submete o formulário
- **THEN** a interface envia `POST /mcp-servers` com
  `authType: CustomHeader`, o nome do header em `authHeaderName` e o token
  em `credential`, exibe uma notificação de sucesso e redireciona o usuário
  para a página de detalhe do servidor recém-criado

#### Scenario: Seletor de tipo em cartões com radio
- **WHEN** o usuário abre o formulário de cadastro
- **THEN** a interface exibe o tipo de autenticação como quatro opções de
  radio em cartões ("Nenhuma", "Bearer Token", "Token em header
  customizado" e "OAuth (client credentials)"), em até duas colunas, cada uma com uma descrição curta, e não exibe nenhuma
  lista suspensa para o tipo

#### Scenario: Campo de credencial exibido apenas quando exigido pelo tipo de autenticação
- **WHEN** o usuário seleciona `AuthType: BearerToken` no formulário de
  cadastro
- **THEN** a interface exibe o campo de credencial como obrigatório, com o
  rótulo "Credencial", e não exibe o campo de nome do header

#### Scenario: Campo de credencial ausente quando o tipo de autenticação é None
- **WHEN** o usuário seleciona `AuthType: None` no formulário de cadastro
- **THEN** a interface não exibe nenhum campo de credencial nem de nome do
  header

#### Scenario: Token em header customizado exibe o nome do header e o token
- **WHEN** o usuário seleciona "Token em header customizado" no formulário
  de cadastro
- **THEN** a interface exibe o campo obrigatório "Nome do header", com o
  placeholder `X-API-TOKEN`, e o campo obrigatório "Token" no lugar de
  "Credencial"

#### Scenario: Caixa de prévia só com token em header customizado
- **WHEN** o usuário seleciona "Token em header customizado" e digita um
  nome de header
- **THEN** a interface exibe a caixa "Como a credencial sai em cada
  requisição ao servidor" com o nome digitado seguido de `: ••••••••`,
  atualizada a cada tecla, com a nota de que o valor vai sem prefixo e que
  `Authorization` não é enviado, e nunca exibe o valor do token

#### Scenario: Nenhuma caixa de prévia nos outros tipos
- **WHEN** o tipo selecionado é `None` ou `BearerToken`
- **THEN** a interface não exibe a caixa de prévia da credencial

#### Scenario: Nome do header digitado e depois abandonado não é enviado
- **WHEN** o usuário seleciona "Token em header customizado", digita um
  nome de header, troca para outro tipo e submete o formulário
- **THEN** a interface envia `POST /mcp-servers` sem `authHeaderName`, e o
  nome digitado volta preenchido se o usuário selecionar de novo "Token em
  header customizado" antes de submeter

#### Scenario: Nome do header obrigatório no cliente
- **WHEN** o usuário submete o formulário com "Token em header
  customizado" e o nome do header vazio ou só com espaços
- **THEN** a interface exibe a mensagem de obrigatoriedade no campo "Nome
  do header" e não envia nenhuma requisição

#### Scenario: Formato do nome do header validado pela API, não pelo cliente
- **WHEN** o usuário submete o formulário com "Token em header
  customizado" e um nome de header não vazio que a API recusa (por exemplo,
  `Content-Type` ou um nome com espaço)
- **THEN** a interface envia `POST /mcp-servers` e exibe, no campo "Nome
  do header", a mensagem devolvida pela API em `authHeaderName`

#### Scenario: Cadastro rejeitado por validação do servidor
- **WHEN** o servidor responde com erro de validação (HTTP 400) por nome,
  URL, tipo de autenticação, nome do header, campos OAuth ou credencial ausentes ou
  inválidos
- **THEN** a interface exibe a mensagem de erro correspondente no campo
  do formulário associado, sem navegar para outra página

#### Scenario: Falha de rede ou do servidor ao cadastrar
- **WHEN** a chamada a `POST /mcp-servers` falha por um motivo diferente
  de validação (erro de rede ou erro do servidor)
- **THEN** a interface exibe uma notificação de erro genérica e mantém os
  dados já preenchidos no formulário

#### Scenario: Cancelar o cadastro
- **WHEN** o usuário aciona a ação "Cancelar" no formulário de cadastro,
  preenchido ou não
- **THEN** a interface navega para a listagem de servidores MCP
  (`/mcp-servers`) sem enviar nenhuma requisição a `POST /mcp-servers` e
  sem exibir nenhum diálogo de confirmação

### Requirement: Detalhe de servidor MCP
O sistema SHALL prover, em `apps/frontend`, uma página que exibe os dados
completos de um servidor MCP consumindo `GET /mcp-servers/{id}` — nome,
descrição, URL, tipo de autenticação, datas de criação e atualização e
estado (`isActive`) — nunca incluindo nenhum campo de credencial, com um
link para editar o servidor, uma ação para testar a conexão e uma ação
para ativá-lo ou desativá-lo. O tipo `CustomHeader` SHALL ser exibido como
"Token em header customizado", e, só com esse tipo, a interface SHALL
exibir uma linha "Header" com o nome do header em fonte monoespaçada.
O tipo `OAuthClientCredentials` SHALL ser exibido como "OAuth (client
credentials)", com as linhas do requisito "Configuração OAuth no detalhe e
rótulo do tipo".
Quando o tipo de autenticação exigir credencial, a interface SHALL exibir
uma linha indicando que existe uma credencial salva de forma cifrada,
sempre mascarada e explicitando que a API nunca devolve o valor; com
`OAuthClientCredentials`, essa linha se chama "Client secret".

#### Scenario: Detalhe carregado com sucesso
- **WHEN** o usuário acessa a página de detalhe de um servidor MCP
  existente
- **THEN** a interface exibe nome, descrição, URL, tipo de autenticação,
  as datas de criação e atualização e um indicador do estado (`isActive`)
  do servidor, um link para editá-lo, uma ação para testar a conexão e
  uma ação para ativá-lo ou desativá-lo, sem exibir nenhum valor de
  credencial

#### Scenario: Servidor MCP inexistente
- **WHEN** o usuário acessa a página de detalhe de um id que não
  corresponde a nenhum servidor MCP cadastrado (`GET /mcp-servers/{id}`
  responde 404)
- **THEN** a interface exibe um estado de "servidor não encontrado", sem
  quebrar a navegação do restante da aplicação

#### Scenario: Linha de credencial cifrada exibida quando a autenticação exige credencial
- **WHEN** o servidor exibido tem tipo de autenticação diferente de
  `None`
- **THEN** a interface exibe uma linha de credencial mascarada,
  indicando que ela está cifrada e que a API não devolve o valor

#### Scenario: Nenhuma linha de credencial quando a autenticação é None
- **WHEN** o servidor exibido tem tipo de autenticação `None`
- **THEN** a interface não exibe nenhuma linha de credencial

#### Scenario: Servidor com token em header customizado exibe o rótulo e o header
- **WHEN** o servidor exibido tem `authType: CustomHeader` e
  `authHeaderName: X-API-TOKEN`
- **THEN** a interface exibe "Token em header customizado" como tipo de
  autenticação e uma linha "Header" com `X-API-TOKEN` em fonte
  monoespaçada

#### Scenario: Nenhuma linha de header nos outros tipos
- **WHEN** o servidor exibido tem tipo de autenticação `None`,
  `BearerToken` ou `OAuthClientCredentials`
- **THEN** a interface não exibe nenhuma linha "Header"

### Requirement: Edição de servidor MCP pela interface
O sistema SHALL prover, em `apps/frontend`, um formulário para editar o
nome, a descrição, a URL, o tipo de autenticação, o nome do header, a configuração OAuth e a
credencial de um servidor MCP já cadastrado, pré-preenchido com os dados
atuais do servidor (exceto a credencial, que a API nunca retorna),
enviando os dados via `PUT /mcp-servers/{id}`, e uma ação para cancelar a
edição e voltar à página de detalhe sem enviar nenhuma requisição. O
seletor de tipo, o campo de nome do header, os campos OAuth e as caixas de prévia SHALL seguir
as mesmas regras do cadastro. Com o tipo salvo mantido, quando o campo de
credencial for exibido e o usuário submeter o formulário sem preenchê-lo,
a interface SHALL enviá-lo em branco, comunicando visualmente que isso
mantém a credencial atualmente persistida em vez de removê-la. Quando o
usuário trocar o tipo salvo por outro tipo que exige credencial, a
credencial SHALL passar a ser obrigatória, porque a API não reaproveita a
credencial de outro tipo; se o tipo salvo também exigia credencial, a
interface SHALL avisar que a credencial salva não é reaproveitada. Quando
o usuário trocar um tipo com credencial por `None`, a interface SHALL
avisar que a credencial atual será apagada ao salvar.

Com o tipo salvo mantido e exigindo credencial, exceto `OAuthClientCredentials`, quando a URL digitada for
diferente da URL salva, pela mesma comparação da API (texto, sem os espaços das
pontas, com a mesma lista de caracteres), a credencial SHALL passar a ser
obrigatória, e a interface SHALL exibir, dentro do campo de credencial, o aviso
"Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva
não é reaproveitada com outra Url." (com `CustomHeader`, "Mudou a Url do servidor
MCP. Informe o token de novo: o token salvo não é reaproveitado com outra Url.").
Para o Operador, o aviso SHALL terminar com a frase "Sem a credencial, um Admin
pode fazer esta troca mantendo a salva." (com `CustomHeader`, "Sem o token, um
Admin pode fazer esta troca mantendo o salvo."). Se o tipo também mudou, vale só o
aviso de troca de tipo, para qualquer papel. A recusa é da API.

Quando o papel da sessão é Admin, com o tipo salvo mantido, exigindo credencial, exceto `OAuthClientCredentials`, e a
URL mudada, a credencial SHALL continuar opcional, com a indicação de que deixá-la
em branco mantém a atual, e, enquanto o campo de credencial estiver em branco, a
interface SHALL exibir no mesmo lugar o aviso "Mudou a Url do servidor MCP. Ao
salvar, a credencial salva passa a ser usada na Url nova. Para usar outra
credencial, informe-a abaixo." (com `CustomHeader`, "Mudou a Url do servidor MCP.
Ao salvar, o token salvo passa a ser usado na Url nova. Para usar outro token,
informe-o abaixo."). Com a credencial digitada, esse aviso SHALL deixar de ser
exibido. O papel da sessão é o do id token (capability `panel-roles`); a decisão é
da API, pelo papel gravado, e um 400 dela SHALL ser exibido no campo de credencial,
como qualquer 400.

Com `OAuthClientCredentials` salvo e mantido, a mudança da URL, da URL de token ou do
client id segue o requisito "Edição do tipo OAuth client credentials por papel", no
lugar dos dois parágrafos anteriores.

#### Scenario: Formulário de edição pré-preenchido, sem o campo de credencial preenchido
- **WHEN** o usuário acessa a página de edição de um servidor MCP
  existente com `AuthType: BearerToken`
- **THEN** a interface exibe o formulário com nome, descrição, URL e tipo
  de autenticação atuais já preenchidos, e o campo de credencial vazio
  com uma indicação de que deixá-lo em branco mantém a credencial atual

#### Scenario: Formulário de edição pré-preenchido com o nome do header
- **WHEN** o usuário acessa a página de edição de um servidor com
  `authType: CustomHeader` e `authHeaderName: X-API-TOKEN`
- **THEN** a interface exibe "Token em header customizado" marcado, o
  campo "Nome do header" preenchido com `X-API-TOKEN` e o campo "Token"
  vazio, com a indicação de que deixá-lo em branco mantém a credencial
  atual

#### Scenario: Edição mantendo a credencial atual
- **WHEN** o usuário altera só o nome ou a descrição, mantém
  `AuthType: BearerToken` e a URL, deixa o campo de credencial em branco, e
  submete o formulário de edição
- **THEN** a interface envia `PUT /mcp-servers/{id}` sem o campo de
  credencial preenchido, exibe uma notificação de sucesso e navega de
  volta para a página de detalhe do servidor editado

#### Scenario: Edição do nome do header mantendo o token atual
- **WHEN** o usuário altera o nome do header de um servidor
  `CustomHeader`, mantém o tipo e deixa o campo "Token" em branco, e
  submete o formulário de edição
- **THEN** a interface envia `PUT /mcp-servers/{id}` com o nome novo em
  `authHeaderName` e sem o campo de credencial preenchido, sem exibir
  nenhum aviso de troca de tipo

#### Scenario: Edição trocando a credencial
- **WHEN** o usuário preenche uma nova credencial no formulário de edição
  de um servidor com `AuthType: BearerToken` e submete
- **THEN** a interface envia `PUT /mcp-servers/{id}` incluindo a nova
  credencial, exibe uma notificação de sucesso e navega de volta para a
  página de detalhe do servidor editado

#### Scenario: Troca entre dois tipos com credencial avisa e exige a credencial nova
- **WHEN** o usuário, no formulário de edição de um servidor
  `BearerToken`, seleciona "Token em header customizado" (ou, de um
  servidor `CustomHeader`, seleciona "Bearer Token")
- **THEN** a interface exibe o aviso de que a credencial salva era do
  tipo anterior e não é reaproveitada, marca o campo de credencial como
  obrigatório, e, se o usuário submeter com o campo em branco, exibe a
  mensagem de obrigatoriedade no campo sem enviar nenhuma requisição

#### Scenario: Trocar o tipo de autenticação para None oculta o campo de credencial e avisa que ela será apagada
- **WHEN** o usuário, no formulário de edição de um servidor com
  `AuthType: BearerToken`, `CustomHeader` ou `OAuthClientCredentials`, seleciona `AuthType: None`
- **THEN** a interface oculta o campo de credencial, o de nome do
  header e os campos OAuth, não os envia em `PUT /mcp-servers/{id}`, e exibe o aviso de que a
  credencial atual será apagada ao salvar

#### Scenario: Saída de None exige credencial, sem aviso de credencial anterior
- **WHEN** o usuário, no formulário de edição de um servidor com
  `AuthType: None`, seleciona "Bearer Token", "Token em header
  customizado" ou "OAuth (client credentials)"
- **THEN** a interface marca o campo de credencial como obrigatório e não
  exibe nenhum aviso sobre credencial salva ou anterior

#### Scenario: Edição rejeitada por validação do servidor
- **WHEN** o servidor responde com erro de validação (HTTP 400) por nome,
  URL, tipo de autenticação, nome do header, campos OAuth ou credencial inválidos que o
  formulário deixa passar — por exemplo, um token de "Token em header
  customizado" com espaço no início (400 em `credential`), ou a troca para
  "Token em header customizado" com o nome `Content-Type` e o token
  preenchido (400 em `authHeaderName`)
- **THEN** a interface exibe a mensagem de erro correspondente no campo
  do formulário associado (no exemplo, "Token" e "Nome do header"), sem
  navegar para outra página

#### Scenario: Falha de rede ou do servidor ao editar
- **WHEN** a chamada a `PUT /mcp-servers/{id}` falha por um motivo
  diferente de validação (erro de rede ou erro do servidor)
- **THEN** a interface exibe uma notificação de erro genérica e mantém os
  dados já preenchidos no formulário, sem navegar para outra página

#### Scenario: Cancelar a edição
- **WHEN** o usuário aciona a ação "Cancelar" no formulário de edição,
  com ou sem alterações não salvas
- **THEN** a interface navega para a página de detalhe do servidor MCP
  (`/mcp-servers/{id}`) sem enviar nenhuma requisição a
  `PUT /mcp-servers/{id}` e sem exibir nenhum diálogo de confirmação

#### Scenario: Mudar a URL avisa e exige a credencial
- **WHEN** um Operador, no formulário de edição de um servidor `BearerToken` com
  URL `https://mcp.exemplo.com/mcp`, troca a URL para
  `https://mcp.exemplo.com/v2/mcp`
- **THEN** a interface exibe, dentro do campo de credencial, o aviso "Mudou a Url
  do servidor MCP. Informe a credencial de novo: a credencial salva não é
  reaproveitada com outra Url. Sem a credencial, um Admin pode fazer esta troca
  mantendo a salva.", marca o campo como obrigatório, e, se o usuário
  submeter com o campo em branco, exibe "Informe a credencial de novo para salvar
  esta alteração." no campo sem enviar nenhuma requisição

#### Scenario: O aviso continua depois de a credencial ser digitada
- **WHEN** um Operador, com o aviso de mudança da Url exibido, digita uma
  credencial
- **THEN** o aviso e a marca de obrigatório continuam exibidos, a mensagem de erro
  do campo, se havia, deixa de ser exibida, e a ação "Testar conexão" fica
  habilitada, testando os valores atuais do formulário

#### Scenario: Mudar a URL com CustomHeader usa o vocabulário do token
- **WHEN** um Operador, no formulário de edição de um servidor `CustomHeader`,
  troca a porta da URL
- **THEN** a interface exibe o aviso "Mudou a Url do servidor MCP. Informe o token
  de novo: o token salvo não é reaproveitado com outra Url. Sem o token, um Admin
  pode fazer esta troca mantendo o salvo." e marca o campo "Token" como obrigatório

#### Scenario: Espaço nas pontas da URL não avisa
- **WHEN** o usuário, no formulário de edição de um servidor `BearerToken` com
  URL `https://mcp.exemplo.com/mcp`, acrescenta um espaço no fim da URL
- **THEN** a interface não exibe o aviso de mudança da Url, e o campo de
  credencial continua com a indicação de que deixá-lo em branco mantém a
  credencial atual

#### Scenario: Troca de tipo e de URL juntas mostram só o aviso de tipo
- **WHEN** o usuário, no formulário de edição de um servidor `BearerToken`, troca
  o tipo para "Token em header customizado" e a URL
- **THEN** a interface exibe só o aviso de troca de tipo, e o campo "Token" fica
  obrigatório

#### Scenario: Admin muda a URL e salva com a credencial em branco
- **WHEN** um Admin, no formulário de edição de um servidor `BearerToken` com URL
  `https://mcp.exemplo.com/mcp`, troca a URL para `https://outro.exemplo.com/mcp`,
  deixa a credencial em branco e submete
- **THEN** a interface exibe, dentro do campo de credencial, o aviso "Mudou a Url do
  servidor MCP. Ao salvar, a credencial salva passa a ser usada na Url nova. Para
  usar outra credencial, informe-a abaixo.", não marca o campo como obrigatório, e
  envia `PUT /mcp-servers/{id}` com a URL nova e sem o campo de credencial preenchido

#### Scenario: O aviso do Admin some quando a credencial é digitada
- **WHEN** um Admin, com o aviso de que a credencial salva passa a ser usada na Url
  nova exibido, digita uma credencial
- **THEN** o aviso deixa de ser exibido, e a ação "Testar conexão" fica habilitada,
  testando os valores atuais do formulário

#### Scenario: Admin com CustomHeader usa o vocabulário do token
- **WHEN** um Admin, no formulário de edição de um servidor `CustomHeader`, troca a
  porta da URL e deixa o token em branco
- **THEN** a interface exibe o aviso "Mudou a Url do servidor MCP. Ao salvar, o token
  salvo passa a ser usado na Url nova. Para usar outro token, informe-o abaixo." e
  não marca o campo "Token" como obrigatório

#### Scenario: Admin trocando o tipo e a URL vê só o aviso de tipo
- **WHEN** um Admin, no formulário de edição de um servidor `BearerToken`, troca o
  tipo para "Token em header customizado" e a URL
- **THEN** a interface exibe só o aviso de troca de tipo, e o campo "Token" fica
  obrigatório

#### Scenario: Recusa da API para quem a tela tratou como Admin
- **WHEN** a sessão tem o papel Admin no id token, o usuário salva a troca de URL com
  a credencial em branco, e a API responde HTTP 400 no campo `credential`
- **THEN** a interface exibe a mensagem da API no campo de credencial, sem navegar
  para outra página

### Requirement: Ativação e desativação de servidor MCP pela interface
O sistema SHALL prover, em `apps/frontend`, ações para ativar e desativar
um servidor MCP cadastrado, consumindo `POST /mcp-servers/{id}/activate`
e `POST /mcp-servers/{id}/deactivate` a partir da página de detalhe.
Desativar um servidor MCP SHALL exigir confirmação explícita do usuário
antes de enviar a requisição; ativar SHALL NOT exigir confirmação. O
diálogo de confirmação da desativação SHALL nomear os agentes que usam
aquele servidor, ou informar que nenhum agente o usa.

#### Scenario: Ativar servidor MCP com sucesso, sem confirmação
- **WHEN** o usuário aciona a ação de ativar um servidor MCP inativo
- **THEN** a interface envia `POST /mcp-servers/{id}/activate`
  imediatamente, sem exibir nenhum diálogo de confirmação, exibe uma
  notificação de sucesso e atualiza o indicador de estado exibido para
  "ativo"

#### Scenario: Desativar servidor MCP exige confirmação antes de enviar a requisição
- **WHEN** o usuário aciona a ação de desativar um servidor MCP ativo
- **THEN** a interface exibe um diálogo de confirmação antes de enviar
  qualquer requisição, e `POST /mcp-servers/{id}/deactivate` só é enviado
  se o usuário confirmar explicitamente a ação nesse diálogo

#### Scenario: Diálogo de desativação nomeia os agentes afetados
- **WHEN** o usuário aciona a ação de desativar um servidor MCP que um ou
  mais agentes têm entre seus vínculos
- **THEN** o diálogo de confirmação exibe quantos agentes são afetados e
  os nomes deles

#### Scenario: Diálogo de desativação informa quando nenhum agente é afetado
- **WHEN** o usuário aciona a ação de desativar um servidor MCP que
  nenhum agente tem entre seus vínculos
- **THEN** o diálogo de confirmação informa que nenhum agente usa aquele
  servidor, em vez de repetir o aviso genérico de impacto

#### Scenario: Cancelar a confirmação de desativação não envia a requisição
- **WHEN** o usuário aciona a ação de desativar um servidor MCP ativo e,
  no diálogo de confirmação exibido, escolhe cancelar
- **THEN** a interface fecha o diálogo sem enviar
  `POST /mcp-servers/{id}/deactivate` e o servidor permanece exibido como
  ativo

#### Scenario: Confirmar a desativação envia a requisição e atualiza o estado
- **WHEN** o usuário aciona a ação de desativar um servidor MCP ativo e,
  no diálogo de confirmação exibido, confirma a ação
- **THEN** a interface envia `POST /mcp-servers/{id}/deactivate`, exibe
  uma notificação de sucesso e atualiza o indicador de estado exibido
  para "inativo"

#### Scenario: Falha de rede ou do servidor ao ativar ou desativar
- **WHEN** a chamada a `POST /mcp-servers/{id}/activate` ou
  `POST /mcp-servers/{id}/deactivate` falha (erro de rede ou erro do
  servidor)
- **THEN** a interface exibe uma notificação de erro genérica e mantém o
  indicador de estado exibido igual ao estado anterior à tentativa

### Requirement: Teste de conexão exibido inline na interface
O sistema SHALL prover, em `apps/frontend`, uma ação "Testar conexão" em
dois contextos: no formulário de cadastro/edição e na página de detalhe
de um servidor MCP já cadastrado. Na página de detalhe, e no formulário
de edição quando o tipo de autenticação salvo é mantido, exige credencial
e o campo de credencial está em branco, a interface SHALL usar
`POST /mcp-servers/{id}/test`, que testa a configuração salva (URL, tipo,
nome do header, configuração OAuth e credencial); nos demais casos SHALL usar
`POST /mcp-servers/test` com os valores atuais do formulário, incluindo
`authHeaderName` apenas com `CustomHeader` e os campos OAuth apenas com
`OAuthClientCredentials`. No formulário de edição,
quando o tipo mudou para um tipo que exige credencial e a credencial nova
está em branco, a ação SHALL ficar desabilitada, com uma nota explicando
que o tipo novo só é testado com a credencial nova. Também no formulário de
edição, com o tipo mantido e exigindo credencial, exceto `OAuthClientCredentials`, que segue o
requisito "Edição do tipo OAuth client credentials por papel", quando a URL digitada for
diferente da URL salva e a credencial estiver em branco, a ação SHALL ficar
desabilitada, com a nota "Para testar esta alteração, informe a credencial."
(com `CustomHeader`, "Para testar esta alteração, informe o token."); quando o
papel da sessão é Admin, a nota SHALL ser "Com a credencial salva, a Url nova só é
testada depois de salvar. Para testar agora, informe a credencial." (com
`CustomHeader`, "Com o token salvo, a Url nova só é testada depois de salvar. Para
testar agora, informe o token."), porque o teste da configuração salva usa a URL
salva, e o teste dos valores atuais não usa a credencial salva. Antes de
`POST /mcp-servers/test`, a interface SHALL barrar no cliente apenas a
ausência dos campos que o teste exige (URL e, com `CustomHeader`, nome do
header e token; com `OAuthClientCredentials`, URL de token e client id). Um erro de validação (HTTP 400) do teste SHALL ser exibido
nos campos do formulário, como no envio, e não como resultado de conexão.
O erro de validação de um envio anterior exibido num campo SHALL deixar de
ser exibido quando o usuário edita esse campo, ou quando um erro de
validação do teste é aplicado a ele, para que a mensagem exibida seja
sempre a do valor atual. O resultado de um teste SHALL ser exibido inline na própria tela, sem
notificação (toast) nem diálogo modal, e SHALL explicar a falha a partir do
`failureReason` retornado, exibindo também o motivo como rótulo técnico. Um
`failureReason` que a interface não conhece SHALL receber a mesma explicação neutra
do resultado sem motivo, e nunca a explicação de outro motivo. O
resultado SHALL indicar quando o teste foi feito e deixar explícito que
não é persistido.

#### Scenario: Teste de conexão bem-sucedido no formulário
- **WHEN** o usuário preenche URL e tipo de autenticação (e credencial,
  se aplicável) válidos no formulário e aciona "Testar conexão"
- **THEN** a interface envia `POST /mcp-servers/test` com os valores
  atuais do formulário e exibe, na própria tela, uma indicação inline de
  sucesso

#### Scenario: Teste de token em header customizado envia o nome do header
- **WHEN** o usuário seleciona "Token em header customizado", preenche
  URL, nome do header e token, e aciona "Testar conexão"
- **THEN** a interface envia `POST /mcp-servers/test` com
  `authType: CustomHeader`, o nome do header em `authHeaderName` e o token
  em `credential`

#### Scenario: Teste no formulário de edição sem credencial digitada usa a configuração salva
- **WHEN** o usuário aciona "Testar conexão" no formulário de edição de
  um servidor `BearerToken` ou `CustomHeader`, com o tipo mantido e o
  campo de credencial em branco
- **THEN** a interface envia `POST /mcp-servers/{id}/test`, e informa na
  própria tela que o teste está usando a configuração salva daquele
  servidor — com `CustomHeader`, inclusive o nome do header, e que uma
  alteração no nome só é testada depois de salvar

#### Scenario: Teste no formulário de edição com credencial digitada usa a configuração informada
- **WHEN** o usuário digita uma credencial no formulário de edição e
  aciona "Testar conexão"
- **THEN** a interface envia `POST /mcp-servers/test` com os valores
  atuais do formulário, incluindo a credencial digitada

#### Scenario: Teste desabilitado na troca de tipo sem a credencial nova
- **WHEN** o usuário, no formulário de edição, troca o tipo salvo por
  outro tipo que exige credencial e deixa a credencial em branco
- **THEN** a ação "Testar conexão" fica desabilitada, a interface exibe a
  nota "Para testar o tipo novo, informe a credencial nova", e nenhuma
  requisição a `POST /mcp-servers/{id}/test` é enviada

#### Scenario: Teste no formulário de edição com tipo None usa a configuração informada
- **WHEN** o tipo selecionado no formulário de edição é `None`, mantido
  ou trocado, e o usuário aciona "Testar conexão"
- **THEN** a interface envia `POST /mcp-servers/test` com a URL e o tipo
  atuais do formulário, e não exibe a nota de configuração salva

#### Scenario: Testar sem URL preenchida é barrado antes da requisição
- **WHEN** o usuário aciona "Testar conexão" no formulário com o campo de
  URL vazio
- **THEN** a interface indica que a URL precisa ser informada antes de
  testar e não envia nenhuma requisição de teste

#### Scenario: Testar token em header customizado sem nome ou sem token é barrado antes da requisição
- **WHEN** o usuário aciona "Testar conexão" com "Token em header
  customizado" e o nome do header ou o token em branco, num caso em que o
  teste usaria `POST /mcp-servers/test`
- **THEN** a interface indica, no campo vazio, que ele precisa ser
  informado antes de testar, e não envia nenhuma requisição de teste

#### Scenario: Erro de validação do teste aparece nos campos
- **WHEN** `POST /mcp-servers/test` responde 400 com erros em
  `authHeaderName` ou `credential`
- **THEN** a interface exibe cada mensagem no campo correspondente, exibe
  inline que nenhuma conexão foi tentada, e não exibe o resultado "Falha
  na conexão" nem nenhum `failureReason`

#### Scenario: Erro do teste substitui o erro de um envio anterior no mesmo campo
- **WHEN** um envio do formulário recebeu 400 em `authHeaderName`, o
  usuário edita o nome do header, aciona "Testar conexão" e
  `POST /mcp-servers/test` responde 400 com outra mensagem em
  `authHeaderName`
- **THEN** a interface exibe no campo "Nome do header" a mensagem do
  teste, e não a do envio anterior

#### Scenario: Editar um campo esconde o erro do envio anterior
- **WHEN** um envio do formulário recebeu 400 em `authHeaderName` e o
  usuário edita o nome do header, sem enviar nem testar de novo
- **THEN** a interface deixa de exibir a mensagem do envio anterior no
  campo "Nome do header"

#### Scenario: Teste de conexão bem-sucedido na página de detalhe
- **WHEN** o usuário aciona "Testar conexão" na página de detalhe de um
  servidor MCP já cadastrado
- **THEN** a interface envia `POST /mcp-servers/{id}/test` e exibe, na
  própria tela, uma indicação inline de sucesso

#### Scenario: Cada motivo de falha recebe uma explicação com a ação correspondente
- **WHEN** o teste de conexão responde indicando falha com um
  `failureReason` (`HostUnreachable`, `CredentialRejected`,
  `CredentialDecryptionFailed` ou `Unknown`)
- **THEN** a interface exibe uma explicação específica daquele motivo,
  indicando o que o usuário precisa fazer, e exibe também o motivo como
  rótulo técnico

#### Scenario: Mensagem técnica da API exibida como detalhe secundário
- **WHEN** a resposta de falha do teste inclui uma mensagem da API
- **THEN** a interface exibe essa mensagem como detalhe secundário, sem
  substituir a explicação do motivo

#### Scenario: Resultado do teste indica quando foi feito e que não é persistido
- **WHEN** a interface exibe o resultado de um teste de conexão, de
  sucesso ou de falha
- **THEN** a interface indica quando aquele teste foi executado e deixa
  explícito que o resultado não fica guardado

#### Scenario: Alterar um campo relevante após um teste limpa o resultado exibido
- **WHEN** o usuário altera a URL, o tipo de autenticação, o nome do
  header, um campo OAuth ou a credencial no formulário depois de já ter exibido um
  resultado de teste
- **THEN** a interface deixa de exibir o resultado do teste anterior, até
  que um novo teste seja executado para a configuração atual

#### Scenario: Nenhuma notificação (toast) nem diálogo modal é usado para o resultado do teste
- **WHEN** o usuário aciona "Testar conexão" em qualquer um dos dois
  contextos (formulário ou página de detalhe)
- **THEN** a interface não exibe o resultado como notificação (toast) nem
  como diálogo modal, apenas como conteúdo inline na própria tela

#### Scenario: Teste desabilitado na mudança da URL sem a credencial
- **WHEN** um Operador, no formulário de edição de um servidor `BearerToken`, troca
  a URL e deixa a credencial em branco
- **THEN** a ação "Testar conexão" fica desabilitada, a interface exibe a nota
  "Para testar esta alteração, informe a credencial.", e nenhuma requisição a
  `POST /mcp-servers/{id}/test` nem a `POST /mcp-servers/test` é enviada

#### Scenario: Teste desabilitado para o Admin na mudança da URL, com a nota própria
- **WHEN** um Admin, no formulário de edição de um servidor `BearerToken`, troca a
  URL e deixa a credencial em branco
- **THEN** a ação "Testar conexão" fica desabilitada, a interface exibe a nota "Com a
  credencial salva, a Url nova só é testada depois de salvar. Para testar agora,
  informe a credencial.", e nenhuma requisição a `POST /mcp-servers/{id}/test` nem a
  `POST /mcp-servers/test` é enviada

#### Scenario: Motivo de falha desconhecido recebe a explicação neutra
- **WHEN** o teste de conexão responde com um `failureReason` que a interface não
  conhece
- **THEN** a interface exibe "Não foi possível conectar ao servidor MCP." como
  explicação, o valor recebido como rótulo técnico e a `message` da API como detalhe,
  e não exibe a explicação de nenhum outro motivo

### Requirement: Catálogo de tools do servidor MCP no detalhe

O sistema SHALL exibir, na página de detalhe do servidor MCP, um catálogo
das tools que aquele servidor oferece, consumindo
`GET /mcp-servers/{id}/tools`. O catálogo SHALL começar ocioso, sem
disparar nenhuma requisição ao abrir a página, oferecendo uma ação para
consultar o servidor, e SHALL exibir, para cada tool, em quantos agentes
ela está permitida — informação derivada no cliente a partir dos vínculos
dos agentes.

#### Scenario: Catálogo começa ocioso, sem consultar o servidor
- **WHEN** o usuário abre a página de detalhe de um servidor MCP
- **THEN** a interface indica que as tools são descobertas ao vivo e
  oferece uma ação para consultá-las, sem enviar
  `GET /mcp-servers/{id}/tools`

#### Scenario: Consultar exibe as tools do servidor
- **WHEN** o usuário aciona a ação de consultar as tools e a descoberta
  responde com sucesso e ao menos uma tool
- **THEN** a interface exibe o nome e a descrição de cada tool retornada

#### Scenario: Servidor sem nenhuma tool
- **WHEN** a descoberta responde com sucesso e nenhuma tool
- **THEN** a interface indica que o servidor não oferece nenhuma tool, em
  vez de uma lista vazia sem explicação

#### Scenario: Falha na descoberta exibe o motivo e permite tentar novamente
- **WHEN** a descoberta de tools falha
- **THEN** a interface exibe o motivo da falha e uma ação para tentar
  novamente, sem quebrar o restante da página de detalhe

#### Scenario: Cada tool indica em quantos agentes está permitida
- **WHEN** o catálogo exibe uma tool que consta na lista de tools
  permitidas de um ou mais agentes vinculados àquele servidor
- **THEN** a interface indica, junto dessa tool, em quantos agentes ela
  está permitida

#### Scenario: Tool não permitida em nenhum agente é identificada como tal
- **WHEN** o catálogo exibe uma tool que não consta na lista de tools
  permitidas de nenhum agente
- **THEN** a interface indica que ela não está permitida em nenhum agente

### Requirement: Agentes que usam o servidor MCP no detalhe

O sistema SHALL exibir, na página de detalhe do servidor MCP, a relação
dos agentes que têm aquele servidor entre seus vínculos, derivada no
cliente a partir de `GET /agents`, mostrando para cada agente o nome com
link para o seu detalhe, as tools permitidas naquele vínculo e o estado
do agente. Quando o vínculo de um agente não tem nenhuma tool permitida,
a interface SHALL sinalizar essa condição na linha desse agente.

#### Scenario: Relação de agentes que usam o servidor
- **WHEN** o usuário abre o detalhe de um servidor MCP que um ou mais
  agentes têm entre seus vínculos
- **THEN** a interface exibe, para cada um desses agentes, o nome com
  link para o detalhe do agente, as tools permitidas naquele vínculo e um
  indicador do estado do agente

#### Scenario: Agente vinculado sem nenhuma tool é sinalizado
- **WHEN** um dos agentes que usam o servidor tem o vínculo com a lista
  de tools permitidas vazia
- **THEN** a interface sinaliza, na linha desse agente, que ele está
  vinculado sem nenhuma tool

#### Scenario: Nenhum agente usa o servidor
- **WHEN** o usuário abre o detalhe de um servidor MCP que nenhum agente
  tem entre seus vínculos
- **THEN** a interface informa que nenhum agente usa aquele servidor e
  que desativá-lo não afeta nenhum agente no momento

#### Scenario: Falha ao carregar o catálogo de agentes não quebra o detalhe
- **WHEN** a chamada a `GET /agents` falha enquanto o detalhe do servidor
  carrega normalmente
- **THEN** a interface continua exibindo os dados do servidor e indica
  que não foi possível carregar a informação de uso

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

### Requirement: Campos do tipo OAuth client credentials no formulário
O formulário de cadastro e de edição de servidor MCP em `apps/frontend` SHALL exibir, com o
tipo "OAuth (client credentials)" selecionado, nesta ordem: "URL de token" (obrigatório, em
fonte monoespaçada, com a descrição "O endpoint do servidor de autorização que emite o token,
como está na documentação do serviço. Só https."), "Client ID" (obrigatório, monoespaçado,
com a descrição "O identificador do cliente emitido pelo serviço. Não é segredo: aparece no
detalhe do servidor."), "Client secret" (o campo de senha do painel), "Escopo" (opcional,
monoespaçado, com a descrição "Opcional. Um ou mais escopos separados por espaço. Em branco, o
pedido de token vai sem escopo."), "Audiência" (opcional, monoespaçado, com a descrição
"Opcional. Vai no parâmetro audience do pedido de token. Preencha se o servidor de autorização
exigir."), a escolha "Como o cliente se autentica no endpoint de token" em dois cartões com
radio ("Header Authorization: Basic", "Padrão. O client id e o secret vão no header do pedido
de token.", marcado por padrão; e "Corpo do pedido", "O client id e o secret vão como campos do
formulário. Use se o serviço exigir.") e a caixa de seleção "Enviar o parâmetro resource no
pedido de token", com a descrição "Ligado por padrão, como pede a especificação MCP. Desligue se
o servidor de autorização recusar o parâmetro.", marcada por padrão.

O envio SHALL levar `authType: "OAuthClientCredentials"`, `oauthTokenUrl` e `oauthClientId`
como digitados, `oauthClientAuthMethod` (`ClientSecretBasic` ou `ClientSecretPost`) e
`oauthSendResource` (booleano) sempre, e `oauthScope` e `oauthAudience` só quando não estão em
branco, como digitados. Com outro tipo selecionado, nenhum desses seis campos SHALL ser
enviado, e o que foi digitado neles SHALL voltar preenchido se o usuário selecionar de novo o
tipo OAuth antes de enviar.

A validação no cliente SHALL se limitar à obrigatoriedade, com as mesmas mensagens da API:
"Informe a URL de token do servidor de autorização.", "Informe o client id emitido pelo
serviço." e, no cadastro, "O client secret é obrigatório para o tipo de autenticação
informado.". Um erro de validação (HTTP 400) da API em `oauthTokenUrl`, `oauthClientId`,
`oauthScope`, `oauthAudience`, `oauthClientAuthMethod`, `oauthSendResource` ou `credential`
SHALL ser exibido no campo correspondente, com o texto da API.

#### Scenario: Cadastro com OAuth envia os seis campos
- **WHEN** o usuário seleciona "OAuth (client credentials)", preenche nome, URL, URL de token
  `https://auth.exemplo.com/oauth/token`, client id `buteco-agentes`, client secret e escopo
  `mcp:tools`, deixa a audiência em branco e os padrões da forma de autenticação e do
  `resource`, e submete
- **THEN** a interface envia `POST /mcp-servers` com `authType: "OAuthClientCredentials"`,
  `oauthTokenUrl`, `oauthClientId`, `oauthScope: "mcp:tools"`,
  `oauthClientAuthMethod: "ClientSecretBasic"`, `oauthSendResource: true` e o secret em
  `credential`, sem a chave `oauthAudience`

#### Scenario: Campos na ordem e com os padrões
- **WHEN** o usuário seleciona "OAuth (client credentials)" no cadastro
- **THEN** a interface exibe URL de token, Client ID, Client secret, Escopo, Audiência, a forma
  de autenticação com "Header Authorization: Basic" marcado e a caixa do `resource` marcada,
  nesta ordem

#### Scenario: Escopo em branco não é enviado
- **WHEN** o usuário cadastra um servidor OAuth com o escopo e a audiência em branco ou só com
  espaços
- **THEN** o corpo de `POST /mcp-servers` não tem as chaves `oauthScope` nem `oauthAudience`

#### Scenario: Corpo do pedido e resource desligado
- **WHEN** o usuário seleciona "Corpo do pedido" e desmarca a caixa do `resource`, e submete
- **THEN** a interface envia `oauthClientAuthMethod: "ClientSecretPost"` e
  `oauthSendResource: false`

#### Scenario: Obrigatórios do tipo OAuth no cliente
- **WHEN** o usuário submete o cadastro OAuth com a URL de token, o client id e o secret vazios
- **THEN** a interface exibe "Informe a URL de token do servidor de autorização.", "Informe o
  client id emitido pelo serviço." e "O client secret é obrigatório para o tipo de autenticação
  informado." nos campos, sem enviar nenhuma requisição

#### Scenario: Formato da URL de token validado pela API
- **WHEN** o usuário submete o cadastro OAuth com a URL de token
  `http://auth.interno.exemplo/oauth/token` e a API responde 400 em `oauthTokenUrl`
- **THEN** o campo "URL de token" mostra "A URL de token precisa começar com https://.", e a
  interface não validou o formato antes do envio

#### Scenario: Erro de escopo vindo da API aparece no campo
- **WHEN** a API responde 400 em `oauthScope` com "O escopo só pode ter caracteres visíveis, sem
  aspas nem barra invertida, separados por um espaço."
- **THEN** o campo "Escopo" mostra essa mensagem

#### Scenario: Campos OAuth não vão com outro tipo
- **WHEN** o usuário preenche os campos OAuth, seleciona "Bearer Token", informa a credencial e
  submete
- **THEN** o corpo de `POST /mcp-servers` não tem nenhuma das seis chaves OAuth, e os valores
  digitados voltam preenchidos se o usuário selecionar de novo o tipo OAuth antes de enviar

### Requirement: Caixa de como o token OAuth é obtido e enviado
Só com o tipo "OAuth (client credentials)", o formulário SHALL exibir, depois dos campos OAuth,
uma caixa em dois passos: "1. A plataforma pede o token ao servidor de autorização", com
`POST` seguido da URL de token digitada (ou `<url de token>`), a linha
`Authorization: Basic ••••••••` só com "Header Authorization: Basic", e a linha do corpo:
`grant_type=client_credentials`, `&client_id=<client id>&client_secret=••••••••` só com "Corpo
do pedido", `&scope=` com os termos do escopo unidos por `+` quando há escopo, `&audience=`
quando há audiência e `&resource=` só com a caixa do `resource` marcada; e "2. E envia o token
obtido em cada requisição ao servidor MCP", com `Authorization: Bearer <token obtido>`. O valor
do `resource` SHALL ser a Url do servidor MCP como a API o envia: sem query e sem fragmento,
com esquema e host em minúsculas e sem a porta padrão. Com a Url vazia ou inválida, ou com um
caractere em que o cálculo do navegador e o da API discordam (fora do ASCII, `%`, `|` ou barra
invertida antes da query), a caixa SHALL mostrar `<url do servidor MCP>` no lugar do valor. Abaixo, a
nota "O parâmetro resource é a Url do servidor MCP, sem a query." (ou "O parâmetro resource não
é enviado.", com a caixa desmarcada), seguida de "O token não é digitado nem gravado no banco.
Na execução dos agentes ele fica em memória: é renovado antes de vencer quando o servidor de
autorização informa a validade, e trocado quando o servidor MCP o recusa. Cada teste de conexão
pede um token novo.". O secret e o token SHALL NOT aparecer na caixa.

#### Scenario: Caixa com Basic e resource
- **WHEN** o tipo é OAuth, a Url é `https://mcp.exemplo.com/mcp?k=1`, a URL de token é
  `https://auth.exemplo.com/oauth/token`, o escopo é `mcp:read mcp:tools`, a forma é Basic e o
  `resource` está marcado
- **THEN** a caixa mostra `POST https://auth.exemplo.com/oauth/token`,
  `Authorization: Basic ••••••••` e
  `grant_type=client_credentials&scope=mcp:read+mcp:tools&resource=https://mcp.exemplo.com/mcp`,
  e a nota de que o `resource` é a Url sem a query

#### Scenario: Caixa com o corpo do pedido e sem resource
- **WHEN** a forma é "Corpo do pedido", o client id é `buteco-agentes` e o `resource` está
  desmarcado
- **THEN** a caixa não mostra a linha `Authorization: Basic`, o corpo tem
  `&client_id=buteco-agentes&client_secret=••••••••` e não tem `resource`, e a nota diz "O
  parâmetro resource não é enviado."

#### Scenario: resource com esquema e host como a API envia
- **WHEN** a Url digitada é `HTTPS://MCP.Exemplo.com:443/mcp`
- **THEN** o `resource` da caixa é `https://mcp.exemplo.com/mcp`

#### Scenario: Url sem caminho ganha a barra, como na API
- **WHEN** a Url digitada é `https://mcp.exemplo.com`
- **THEN** o `resource` da caixa é `https://mcp.exemplo.com/`

#### Scenario: Caso em que o navegador e a API discordam mostra o marcador
- **WHEN** a Url digitada tem `%7E` no caminho
- **THEN** a caixa mostra `resource=<url do servidor MCP>`

#### Scenario: Sem caixa OAuth nos outros tipos
- **WHEN** o tipo selecionado é `None`, `BearerToken` ou `CustomHeader`
- **THEN** a interface não exibe a caixa do token OAuth

### Requirement: Edição do tipo OAuth client credentials por papel
O campo "Client secret" em branco SHALL manter, no formulário de edição de um servidor
`OAuthClientCredentials` com o tipo mantido, o secret salvo, com o placeholder e a descrição "Deixe em
branco para manter o client secret atual". Quando a Url do servidor MCP, a URL de token ou o
client id digitados forem diferentes dos salvos, pela mesma comparação da API para os três
(texto, sem os espaços das pontas, com a mesma lista de caracteres da Url), a interface SHALL
montar "Mudou `<lista>`.", com os itens "a Url do servidor MCP", "a URL de token" e "o client
id" que mudaram, nesta ordem, dois unidos por "e" e três por vírgula e "e", e:

- quando o papel da sessão é Admin, o secret SHALL continuar opcional e, enquanto ele estiver
  em branco, a interface SHALL exibir dentro do campo o aviso "Mudou `<lista>`. Ao salvar, o
  client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o
  abaixo.", que SHALL deixar de ser exibido quando o secret for digitado; salvar com o secret em
  branco SHALL enviar `PUT /mcp-servers/{id}` sem `credential`;
- para os outros papéis, o secret SHALL ser obrigatório, com o placeholder "Client secret" e a
  descrição "Enviado cifrado (AES-GCM) e nunca retorna na API.", e a interface SHALL exibir
  dentro do campo o aviso "Mudou `<lista>`. Informe o client secret de novo: o secret salvo não é
  reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o secret, um
  Admin pode fazer esta troca mantendo o salvo.", que SHALL continuar depois de o secret ser
  digitado; enviar com ele em branco SHALL exibir "Informe o client secret de novo para salvar
  esta alteração." no campo, sem nenhuma requisição.

Mudar só o escopo, a audiência, a forma de autenticação ou o envio do `resource` SHALL NOT
exibir aviso nem tornar o secret obrigatório. O papel é o da sessão (capability `panel-roles`),
pela mesma permissão que decide a troca de Url dos outros tipos; a decisão é da API, e um 400
dela SHALL ser exibido no campo do secret. Com troca de tipo, vale só o aviso de troca de tipo,
para qualquer papel, e o secret é obrigatório.

#### Scenario: Edição OAuth pré-preenchida
- **WHEN** o usuário abre a edição de um servidor `OAuthClientCredentials` com URL de token,
  client id, escopo, audiência, `ClientSecretPost` e `oauthSendResource: false`
- **THEN** os campos OAuth vêm preenchidos com esses valores, "Corpo do pedido" marcado, a caixa
  do `resource` desmarcada, e o secret vazio com "Deixe em branco para manter o client secret
  atual"

#### Scenario: Mudar o escopo mantém o secret sem aviso
- **WHEN** o usuário muda só o escopo, deixa o secret em branco e salva
- **THEN** a interface não exibe aviso, e envia `PUT /mcp-servers/{id}` com o escopo novo e sem
  `credential`

#### Scenario: Operador muda a URL de token e o client id
- **WHEN** um Operador muda a URL de token e o client id de um servidor OAuth
- **THEN** a interface exibe o aviso "Mudou a URL de token e o client id. Informe o client secret
  de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou
  outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.", marca o secret
  como obrigatório, e, ao enviar em branco, exibe "Informe o client secret de novo para salvar
  esta alteração." sem enviar nenhuma requisição

#### Scenario: O aviso do Operador continua depois de digitar
- **WHEN** um Operador, com o aviso exibido, digita o secret
- **THEN** o aviso e a marca de obrigatório continuam exibidos

#### Scenario: Três itens na lista
- **WHEN** um Operador muda a Url do servidor MCP, a URL de token e o client id
- **THEN** o aviso começa com "Mudou a Url do servidor MCP, a URL de token e o client id."

#### Scenario: Admin muda a URL de token e salva em branco
- **WHEN** um Admin muda a URL de token de um servidor OAuth, deixa o secret em branco e salva
- **THEN** a interface exibe o aviso "Mudou a URL de token. Ao salvar, o client secret salvo
  passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo.", não marca o
  secret como obrigatório, e envia `PUT /mcp-servers/{id}` com a URL de token nova e sem
  `credential`

#### Scenario: O aviso do Admin some quando o secret é digitado
- **WHEN** um Admin, com o aviso exibido, digita o secret
- **THEN** o aviso deixa de ser exibido

#### Scenario: Espaço nas pontas do client id não conta como mudança
- **WHEN** o usuário acrescenta um espaço (U+0020) ou um U+00A0 no fim do client id salvo
- **THEN** a interface não exibe o aviso de mudança

#### Scenario: Recusa da API para quem a tela tratou como Admin, no tipo OAuth
- **WHEN** a sessão tem o papel Admin no id token, o usuário salva a troca da URL de token com o
  secret em branco, e a API responde 400 em `credential` com "Informe o client secret de novo: o
  secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro
  cliente."
- **THEN** a interface exibe essa mensagem no campo "Client secret", sem navegar para outra página

#### Scenario: Troca de Bearer para OAuth
- **WHEN** o usuário, na edição de um servidor `BearerToken`, seleciona "OAuth (client
  credentials)"
- **THEN** a interface exibe o aviso "O tipo mudou de Bearer Token para OAuth (client
  credentials). Informe a credencial nova: a credencial salva era do tipo anterior e não é
  reaproveitada.", os campos OAuth com os padrões, e o secret obrigatório; enviar em branco
  exibe "Informe a credencial nova para o tipo OAuth (client credentials)."

#### Scenario: Troca de OAuth para Bearer
- **WHEN** o usuário, na edição de um servidor `OAuthClientCredentials`, seleciona "Bearer Token"
- **THEN** os campos OAuth e a caixa do token somem, a interface exibe o aviso de troca de tipo,
  a credencial fica obrigatória, e o envio não leva nenhuma das seis chaves OAuth

### Requirement: Teste de conexão do tipo OAuth client credentials no formulário
O "Testar conexão" do formulário SHALL seguir estas regras com o tipo "OAuth (client credentials)":

- com o tipo salvo mantido, o secret em branco e a Url, a URL de token e o client id iguais aos
  salvos, "Testar conexão" SHALL usar `POST /mcp-servers/{id}/test`, com a nota "Sem digitar o
  client secret, o teste usa a configuração salva deste servidor, inclusive o escopo, a
  audiência, o envio do resource e a forma de autenticação do cliente: uma alteração neles só é
  testada depois de salvar.";
- com o tipo salvo mantido, o secret em branco e algum dos três mudado, a ação SHALL ficar
  desabilitada, com a nota "Com o client secret salvo, estas alterações só são testadas depois
  de salvar. Para testar agora, informe o client secret." para o Admin e "Para testar esta
  alteração, informe o client secret." para os outros papéis;
- com o secret digitado, ou no cadastro, SHALL usar `POST /mcp-servers/test` com os valores
  atuais, pelas mesmas regras de envio dos campos OAuth;
- antes de `POST /mcp-servers/test`, a interface SHALL barrar a URL de token ou o client id
  vazios, com as mensagens de obrigatoriedade nos campos e o aviso "Corrija a URL de token e o
  client id antes de testar. Nenhuma requisição foi feita.", sem nenhuma requisição;
- o sucesso SHALL dizer "O token foi obtido e a conexão com o servidor MCP foi estabelecida.".

#### Scenario: Teste salvo com OAuth
- **WHEN** o usuário aciona "Testar conexão" na edição de um servidor OAuth sem mudar a Url, a
  URL de token nem o client id e com o secret em branco
- **THEN** a interface envia `POST /mcp-servers/{id}/test` e exibe a nota da configuração salva

#### Scenario: Teste desabilitado para o Operador com a URL de token mudada
- **WHEN** um Operador muda a URL de token e deixa o secret em branco
- **THEN** "Testar conexão" fica desabilitado, com "Para testar esta alteração, informe o client
  secret.", e nenhuma requisição de teste é enviada

#### Scenario: Teste desabilitado para o Admin com o client id mudado
- **WHEN** um Admin muda o client id e deixa o secret em branco
- **THEN** "Testar conexão" fica desabilitado, com "Com o client secret salvo, estas alterações só
  são testadas depois de salvar. Para testar agora, informe o client secret."

#### Scenario: Teste não salvo leva os campos OAuth
- **WHEN** o usuário, no cadastro, preenche os campos OAuth e o secret e aciona "Testar conexão"
- **THEN** a interface envia `POST /mcp-servers/test` com `authType: "OAuthClientCredentials"`, os
  campos OAuth pelas regras de envio e o secret em `credential`

#### Scenario: Testar sem URL de token é barrado
- **WHEN** o usuário aciona "Testar conexão" no cadastro OAuth com a URL de token vazia
- **THEN** o campo mostra "Informe a URL de token do servidor de autorização.", a interface exibe
  "Corrija a URL de token e o client id antes de testar. Nenhuma requisição foi feita.", e nenhuma
  requisição de teste é enviada

#### Scenario: 400 do teste em campo OAuth vai ao campo
- **WHEN** `POST /mcp-servers/test` responde 400 em `oauthTokenUrl`
- **THEN** o campo "URL de token" mostra a mensagem da API, a interface exibe "Corrija os campos
  destacados antes de testar. Nenhuma conexão foi tentada.", e não exibe resultado de conexão

#### Scenario: Sucesso do OAuth diz que o token foi obtido
- **WHEN** o teste de um servidor OAuth responde com sucesso, no formulário ou no detalhe
- **THEN** a interface exibe "Conexão bem-sucedida" e "O token foi obtido e a conexão com o
  servidor MCP foi estabelecida."

#### Scenario: Sucesso dos outros tipos não fala de token
- **WHEN** o teste de um servidor `BearerToken` responde com sucesso
- **THEN** a interface exibe "A conexão com o servidor MCP foi estabelecida." e não exibe "O token
  foi obtido"

#### Scenario: Mudar o escopo limpa o resultado
- **WHEN** um resultado de teste está exibido e o usuário muda o escopo
- **THEN** o resultado deixa de ser exibido

### Requirement: Configuração OAuth no detalhe e rótulo do tipo
O tipo `OAuthClientCredentials` SHALL ser exibido como "OAuth (client credentials)" no cartão
do formulário, na coluna de autenticação da listagem e no card de configuração do detalhe. Com
esse tipo, o card de configuração SHALL exibir, nesta ordem, depois de "Url" e "Autenticação":
"URL de token", "Client ID", "Escopo" e "Audiência", em fonte monoespaçada e em claro;
"Parâmetro resource", com "Enviado" ou "Não enviado"; "Autenticação do cliente", com "Header
Authorization: Basic" ou "Corpo do pedido"; e "Client secret", com "•••••••• cifrado, nunca
devolvido pela API". Escopo nulo SHALL ser exibido como "Nenhum (o pedido de token vai sem
escopo)" e audiência nula como "Nenhuma (o pedido de token vai sem audience)". URL de token,
client id, forma de autenticação ou envio do `resource` nulos SHALL ser exibidos como `—`. O
valor do secret SHALL NOT ser exibido.

#### Scenario: Detalhe de um servidor OAuth
- **WHEN** o detalhe exibe um servidor com `oauthTokenUrl: "https://auth.exemplo.com/oauth/token"`,
  `oauthClientId: "buteco-agentes"`, `oauthScope: "mcp:tools"`,
  `oauthAudience: "https://api.exemplo.com"`, `oauthSendResource: true` e
  `oauthClientAuthMethod: "ClientSecretBasic"`
- **THEN** o card mostra "OAuth (client credentials)" e as linhas com esses valores, "Enviado",
  "Header Authorization: Basic" e "•••••••• cifrado, nunca devolvido pela API", nessa ordem

#### Scenario: Opcionais em branco e resource desligado
- **WHEN** o servidor tem `oauthScope: null`, `oauthAudience: null` e `oauthSendResource: false`
- **THEN** o card mostra "Nenhum (o pedido de token vai sem escopo)", "Nenhuma (o pedido de token
  vai sem audience)" e "Não enviado"

#### Scenario: Campo que a API sempre grava chega nulo
- **WHEN** o servidor OAuth chega com `oauthClientAuthMethod: null`
- **THEN** a linha "Autenticação do cliente" mostra `—`

#### Scenario: Rótulo na listagem
- **WHEN** a listagem inclui um servidor `OAuthClientCredentials`
- **THEN** a coluna de autenticação mostra "OAuth (client credentials)"

#### Scenario: Sem linhas OAuth nos outros tipos
- **WHEN** o detalhe exibe um servidor `BearerToken`
- **THEN** o card não exibe nenhuma das linhas OAuth, e a linha da credencial se chama
  "Credencial"

### Requirement: Orientação dos motivos do tipo OAuth client credentials
O resultado do teste de conexão do formulário e do re-teste no detalhe SHALL exibir, para os
seis motivos do tipo OAuth, a orientação abaixo, no mesmo lugar e na mesma forma das
orientações dos outros motivos, com o motivo como rótulo técnico e a `message` da API como
detalhe secundário, sem nenhum texto montado pela interface:

- `TokenEndpointBlocked`: "URL de token bloqueada — a URL de token aponta para um endereço que
  esta instalação não acessa. Use o endereço do servidor de autorização que a plataforma pode
  alcançar.";
- `TokenEndpointUnavailable`: "Endpoint de token indisponível: a URL de token não respondeu ou
  respondeu com erro do servidor. Verifique o endereço e se o servidor de autorização está no
  ar.";
- `OAuthClientRejected`: "Cliente recusado: o servidor de autorização não aceitou o client id e o
  secret. Confira os dois e a forma de autenticação do cliente.";
- `TokenRequestRejected`: "Pedido de token recusado pelo servidor de autorização. Confira o
  escopo, a audiência e o envio do parâmetro resource.";
- `TokenResponseInvalid`: "Resposta de token inválida: o servidor de autorização respondeu, mas
  sem um token que a plataforma possa usar. Confira se a URL de token é mesmo o endpoint de token
  do serviço.";
- `AccessTokenRejected`: "Token recusado pelo servidor MCP: o token foi obtido, e o servidor MCP
  não o aceitou. Confira o escopo, a audiência e se o cliente tem acesso a este servidor.".

#### Scenario: Cliente recusado no teste do formulário
- **WHEN** o teste devolve `OAuthClientRejected` com a mensagem "O servidor de autorização
  auth.exemplo.com recusou o cliente (401, invalid_client). Nenhuma requisição foi feita ao
  servidor MCP."
- **THEN** a interface exibe "Falha na conexão", o rótulo `OAuthClientRejected`, a orientação de
  cliente recusado e a mensagem da API como detalhe

#### Scenario: URL de token bloqueada no detalhe
- **WHEN** o re-teste no detalhe devolve `TokenEndpointBlocked`
- **THEN** a interface exibe a orientação de URL de token bloqueada e a mensagem "O destino da URL
  de token não é permitido nesta instalação. Nenhuma requisição foi feita." como detalhe

#### Scenario: Pedido recusado por causa do resource
- **WHEN** o teste devolve `TokenRequestRejected` com uma mensagem que contém "Se o servidor de
  autorização não aceita o parâmetro resource, desligue o envio dele."
- **THEN** a interface exibe a orientação de pedido recusado e a mensagem inteira da API como
  detalhe

#### Scenario: Cada um dos seis motivos tem a sua orientação
- **WHEN** o teste devolve, um de cada vez, `TokenEndpointBlocked`, `TokenEndpointUnavailable`,
  `OAuthClientRejected`, `TokenRequestRejected`, `TokenResponseInvalid` e `AccessTokenRejected`
- **THEN** a interface exibe, para cada um, a orientação do requisito, e nunca a de outro motivo

### Requirement: Orientação do motivo de credencial salva inválida
A interface SHALL exibir, no resultado do re-teste no detalhe do servidor
(`ConnectionTestResultAlert`), para o motivo `SavedCredentialInvalid`, a orientação
"A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo.", com o motivo como rótulo técnico e a `message` da API como detalhe
secundário, no mesmo lugar e na mesma forma das orientações dos motivos existentes. A
orientação SHALL NOT ser a de `CredentialRejected` nem a de
`CredentialDecryptionFailed`, e SHALL NOT conter o valor da credencial. O catálogo de
tools do detalhe, a linha do servidor na aba de tools do agente e o erro do vínculo de
tools SHALL continuar mostrando a `message` (ou o `detail`) da API, que é o texto fixo
do motivo.

#### Scenario: Re-teste com credencial salva inválida orienta a informar de novo
- **WHEN** o re-teste no detalhe de um servidor devolve falha com o motivo
  `SavedCredentialInvalid`
- **THEN** a interface mostra a orientação "A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo.", o rótulo
  `SavedCredentialInvalid` e a mensagem da API como detalhe

#### Scenario: A orientação não é a da credencial recusada pelo servidor
- **WHEN** o resultado tem o motivo `SavedCredentialInvalid`
- **THEN** o texto exibido não contém a orientação de `CredentialRejected` ("Credencial
  rejeitada") nem a de `CredentialDecryptionFailed`

#### Scenario: Catálogo de tools mostra o texto fixo da API
- **WHEN** a descoberta de tools no detalhe devolve `SavedCredentialInvalid` com a
  mensagem fixa da API
- **THEN** o catálogo mostra essa mensagem no alerta de falha

### Requirement: Lista de motivos do frontend igual à da API
O `apps/frontend` SHALL manter a lista de motivos de falha do teste de conexão (a união
`McpConnectionTestFailureReason` e as chaves do `Record` de orientações) igual
ao conjunto de nomes que o `apps/api` serializa para `McpConnectionTestFailureReason`.
Um teste do `apps/api` SHALL ler os dois arquivos reais do frontend e comparar com o
texto JSON produzido pela serialização de cada membro com as opções da API, sem
desserializar para o mesmo tipo.

#### Scenario: Motivo acrescentado só na API reprova o acordo
- **WHEN** um membro novo é acrescentado ao enum da API e não à união ou ao `Record`
  do frontend
- **THEN** o teste de acordo reprova, nomeando o motivo ausente

#### Scenario: As três listas iguais passam
- **WHEN** a união do frontend, as chaves do `Record` e os nomes serializados pela API
  têm os mesmos membros, inclusive `SavedCredentialInvalid`
- **THEN** o teste de acordo passa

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


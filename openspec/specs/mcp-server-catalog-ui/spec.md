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
(`None`, `BearerToken` ou `CustomHeader`), enviando os dados via
`POST /mcp-servers`, e uma ação para cancelar o cadastro e voltar à
listagem sem enviar nenhuma requisição. O tipo de autenticação SHALL ser
escolhido numa lista de cartões com radio, um por tipo, cada um com título
e descrição curta, com os títulos "Nenhuma", "Bearer Token" e "Token em
header customizado". Abaixo de uma largura mínima do formulário os
cartões SHALL empilhar, e nenhum título SHALL quebrar linha nem ultrapassar
o cartão. O campo de credencial SHALL ser exibido e obrigatório apenas
quando o tipo selecionado exigir credencial, e SHALL se chamar "Token" com
`CustomHeader`. Com `CustomHeader`, o formulário SHALL exibir um campo
obrigatório "Nome do header", em fonte monoespaçada, e uma caixa que mostra
como a credencial sai em cada requisição ao servidor: o nome do header
digitado seguido do valor sempre mascarado. O nome do header SHALL ser
enviado como `authHeaderName` apenas com `CustomHeader`. A validação feita
no cliente SHALL se limitar à obrigatoriedade dos campos; a validação de
formato do nome do header e do valor do token SHALL ficar com a API, e a
interface SHALL exibir a mensagem que ela devolver.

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
- **THEN** a interface exibe o tipo de autenticação como três opções de
  radio em cartões ("Nenhuma", "Bearer Token" e "Token em header
  customizado"), cada uma com uma descrição curta, e não exibe nenhuma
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
  URL, tipo de autenticação, nome do header ou credencial ausentes ou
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
Quando o tipo de autenticação exigir credencial, a interface SHALL exibir
uma linha indicando que existe uma credencial salva de forma cifrada,
sempre mascarada e explicitando que a API nunca devolve o valor.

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
- **WHEN** o servidor exibido tem tipo de autenticação `None` ou
  `BearerToken`
- **THEN** a interface não exibe nenhuma linha "Header"

### Requirement: Edição de servidor MCP pela interface
O sistema SHALL prover, em `apps/frontend`, um formulário para editar o
nome, a descrição, a URL, o tipo de autenticação, o nome do header e a
credencial de um servidor MCP já cadastrado, pré-preenchido com os dados
atuais do servidor (exceto a credencial, que a API nunca retorna),
enviando os dados via `PUT /mcp-servers/{id}`, e uma ação para cancelar a
edição e voltar à página de detalhe sem enviar nenhuma requisição. O
seletor de tipo, o campo de nome do header e a caixa de prévia SHALL seguir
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

Com o tipo salvo mantido e exigindo credencial, quando a URL digitada for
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

Quando o papel da sessão é Admin, com o tipo salvo mantido, exigindo credencial e a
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
  `AuthType: BearerToken` ou `CustomHeader`, seleciona `AuthType: None`
- **THEN** a interface oculta o campo de credencial e o de nome do
  header, não os envia em `PUT /mcp-servers/{id}`, e exibe o aviso de que a
  credencial atual será apagada ao salvar

#### Scenario: Saída de None exige credencial, sem aviso de credencial anterior
- **WHEN** o usuário, no formulário de edição de um servidor com
  `AuthType: None`, seleciona "Bearer Token" ou "Token em header
  customizado"
- **THEN** a interface marca o campo de credencial como obrigatório e não
  exibe nenhum aviso sobre credencial salva ou anterior

#### Scenario: Edição rejeitada por validação do servidor
- **WHEN** o servidor responde com erro de validação (HTTP 400) por nome,
  URL, tipo de autenticação, nome do header ou credencial inválidos que o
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
nome do header e credencial); nos demais casos SHALL usar
`POST /mcp-servers/test` com os valores atuais do formulário, incluindo
`authHeaderName` apenas com `CustomHeader`. No formulário de edição,
quando o tipo mudou para um tipo que exige credencial e a credencial nova
está em branco, a ação SHALL ficar desabilitada, com uma nota explicando
que o tipo novo só é testado com a credencial nova. Também no formulário de
edição, com o tipo mantido e exigindo credencial, quando a URL digitada for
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
header e token). Um erro de validação (HTTP 400) do teste SHALL ser exibido
nos campos do formulário, como no envio, e não como resultado de conexão.
O erro de validação de um envio anterior exibido num campo SHALL deixar de
ser exibido quando o usuário edita esse campo, ou quando um erro de
validação do teste é aplicado a ele, para que a mensagem exibida seja
sempre a do valor atual. O resultado de um teste SHALL ser exibido inline na própria tela, sem
notificação (toast) nem diálogo modal, e SHALL explicar a falha a partir do
`failureReason` retornado, exibindo também o motivo como rótulo técnico. O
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
  header ou a credencial no formulário depois de já ter exibido um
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


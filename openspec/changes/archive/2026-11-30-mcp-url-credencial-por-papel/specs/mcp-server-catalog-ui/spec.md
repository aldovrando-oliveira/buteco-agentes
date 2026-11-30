## MODIFIED Requirements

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

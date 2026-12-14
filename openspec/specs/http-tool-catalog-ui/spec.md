# http-tool-catalog-ui Specification

## Purpose
As telas do catálogo de Ferramentas no `apps/frontend`: lista, cadastro, detalhe, edição, ativação e desativação da
Ferramenta, o teste de token OAuth, os papéis no formulário, o aviso dos segredos na troca da URL base e o acordo dos
motivos do teste de token com a API. A tabela de endpoints do detalhe e o editor de endpoint estão em
`http-tool-operation-ui`; a aba do agente, em `agent-http-tool-binding-ui` (#349).
## Requirements
### Requirement: Lista de Ferramentas
O `apps/frontend` SHALL prover em `/http-tools` a página "Ferramentas", com a descrição "APIs REST que os agentes
chamam como funções.", o botão "Nova ferramenta" só para o Admin, e uma tabela, a partir de `GET /http-tools`, com
uma linha por Ferramenta, ativa ou inativa, na ordem da API, e as colunas:

- o nome, com link para `/http-tools/{id}`, e a descrição abaixo dele, em tom secundário;
- a URL base, em fonte monoespaçada;
- a autenticação, pelo rótulo do tipo usado no servidor MCP ("Nenhuma", "Bearer Token", "Token em header
  customizado", "OAuth (client credentials)");
- "Endpoints", com o `operationCount` da resposta;
- "Agentes", com a quantidade de agentes que têm a Ferramenta em `httpTools`, derivada no cliente a partir de
  `GET /agents`, ou "Nenhum" quando é zero;
- o status, com indicador distinto para ativa e inativa.

A página SHALL NOT ter quadros de contagem nem fazer uma chamada por Ferramenta. A falha de `GET /agents` SHALL NOT
impedir a lista: a coluna "Agentes" mostra `—`.

#### Scenario: Lista carregada
- **WHEN** a sessão de um Admin abre `/http-tools` com uma Ferramenta OAuth ativa com 3 operações usada por 2
  agentes, e uma Ferramenta Bearer inativa sem operação e sem agente
- **THEN** a tabela mostra as duas, a primeira com "OAuth (client credentials)", 3 e 2, a segunda com "Bearer
  Token", 0, "Nenhum" e o indicador de inativa, e a página tem "Nova ferramenta"

#### Scenario: Sem chamada por linha
- **WHEN** a lista carrega com três Ferramentas
- **THEN** as únicas chamadas feitas são `GET /http-tools` e `GET /agents`

#### Scenario: Lista vazia
- **WHEN** a sessão de um Admin abre `/http-tools` sem Ferramenta cadastrada
- **THEN** a página mostra "Nenhuma ferramenta cadastrada." e "Nova ferramenta"

#### Scenario: Falha ao carregar os agentes
- **WHEN** `GET /agents` falha e `GET /http-tools` responde com uma Ferramenta
- **THEN** a linha aparece com nome, URL base, autenticação, endpoints e status, e `—` em "Agentes"

#### Scenario: Erro ao carregar a lista
- **WHEN** `GET /http-tools` falha com erro de rede ou `500`
- **THEN** a página mostra "Não foi possível carregar as ferramentas." sem quebrar a navegação

#### Scenario: Sem quadros de contagem
- **WHEN** a lista carrega com Ferramentas
- **THEN** a página não mostra nenhum total, nenhuma contagem de ativas ou inativas fora da tabela

### Requirement: Cadastro de Ferramenta
O `apps/frontend` SHALL prover em `/http-tools/new`, só para o Admin, o formulário de cadastro, com o link de volta
para "Ferramentas", em três seções, nesta ordem:

- **Identificação**: "Nome" (obrigatório) e "Descrição", com a ajuda "Só para quem opera o painel: não vai para o
  modelo.";
- **Destino**: "URL base" (obrigatória, monoespaçada), "Timeout (segundos)", padrão 15, com a ajuda "De 1 a 30 s. Enquanto a chamada espera, a conversa do contato fica parada.", e "Limite da
  resposta (caracteres)", padrão 8.000, com a ajuda "De 1.000 a 20.000. Acima do limite, a resposta é cortada e o modelo é avisado.";
- **Autenticação**: o bloco compartilhado com o servidor MCP (requisito "Bloco de autenticação da Ferramenta").

As ações SHALL ficar no fim do formulário, alinhadas à esquerda, nesta ordem: "Cadastrar", "Cancelar" e, só com o tipo
OAuth selecionado, "Testar conexão" com contorno. O envio SHALL ser `POST /http-tools` com `name`, `description`,
`baseUrl`, `defaultTimeoutSeconds`, `responseMaxCharacters` e os campos de autenticação pelas regras do bloco. O
cliente SHALL barrar só o vazio dos obrigatórios; um `400` da API SHALL aparecer no campo de mesmo nome
(`name`, `baseUrl`, `defaultTimeoutSeconds`, `responseMaxCharacters`, `authType`, `authHeaderName`, os campos OAuth,
`credential`). Com sucesso, a tela SHALL notificar e ir para o detalhe da Ferramenta criada. "Cancelar" SHALL voltar a
`/http-tools` sem requisição e sem confirmação.

#### Scenario: Cadastro sem autenticação
- **WHEN** o Admin preenche "Pedidos", "https://pedidos.exemplo.test/api", mantém os limites padrão e o tipo
  "Nenhuma", e aciona "Cadastrar"
- **THEN** a tela envia `POST /http-tools` com `defaultTimeoutSeconds` 15, `responseMaxCharacters` 8000,
  `authType` `None` e sem `credential`, e vai para `/http-tools/{id}` da resposta

#### Scenario: Ordem das ações
- **WHEN** o Admin abre o cadastro e seleciona "OAuth (client credentials)"
- **THEN** os botões do fim do formulário são, da esquerda para a direita, "Cadastrar", "Cancelar" e "Testar conexão"

#### Scenario: Sem Testar conexão fora do OAuth
- **WHEN** o tipo selecionado é "Nenhuma", "Bearer Token" ou "Token em header customizado"
- **THEN** o formulário não tem "Testar conexão"

#### Scenario: Limite fora da faixa vai ao campo
- **WHEN** o Admin envia o timeout 31 e a API responde `400` em `defaultTimeoutSeconds`
- **THEN** o campo "Timeout (segundos)" mostra a mensagem da API, e a tela não navega

#### Scenario: URL base recusada vai ao campo
- **WHEN** o Admin envia `ftp://pedidos.exemplo.test` e a API responde `400` em `baseUrl`
- **THEN** o campo "URL base" mostra "Informe uma URL absoluta http ou https, sem usuário e senha."

#### Scenario: Cancelar
- **WHEN** o Admin aciona "Cancelar" com o formulário preenchido
- **THEN** a tela vai para `/http-tools` sem nenhuma requisição

### Requirement: Bloco de autenticação da Ferramenta
A seção Autenticação do formulário de Ferramenta SHALL ser o mesmo componente do formulário de servidor MCP
(capability `mcp-server-catalog-ui`): os quatro cartões 2 × 2 com os mesmos rótulos e descrições, os mesmos campos na
mesma ordem, com os mesmos rótulos, descrições, obrigatoriedades e regras de envio, a caixa de como a credencial sai
com o header customizado e a caixa de como o token OAuth é obtido e enviado, e os avisos de troca de tipo e de
remoção da credencial. Só estas diferenças, declaradas nos textos da Ferramenta:

- a caixa "Enviar o parâmetro resource no pedido de token" SHALL vir desmarcada no cadastro, com a descrição
  "Desligado por padrão: o parâmetro resource é exigência da especificação MCP, não de API REST. Ligue se o
  servidor de autorização pedir.", e na edição SHALL vir com o `oauthSendResource` gravado;
- o destino se chama "a URL base" nos avisos, a prévia do token diz "2. E envia o token obtido em cada requisição à
  API da Ferramenta", a nota diz "O parâmetro resource é a URL base, sem a query." e "trocado quando a API da
  Ferramenta o recusa", e o marcador do `resource` é `<url base>`.

O `resource` da prévia SHALL ser calculado da URL base digitada pela mesma regra do servidor MCP.

#### Scenario: resource desligado por padrão
- **WHEN** o Admin seleciona "OAuth (client credentials)" no cadastro de Ferramenta e envia sem mexer na caixa do
  `resource`
- **THEN** a caixa aparece desmarcada com a descrição da Ferramenta, a prévia diz "O parâmetro resource não é
  enviado.", e o corpo de `POST /http-tools` traz `oauthSendResource: false`

#### Scenario: Mesmos cartões e campos do MCP
- **WHEN** o Admin seleciona "Token em header customizado" e digita `X-Api-Key`
- **THEN** o formulário mostra "Nome do header" e "Token", e a caixa "Como a credencial sai em cada requisição ao
  servidor" com `X-Api-Key: ••••••••`, como no servidor MCP

#### Scenario: Prévia do token fala da Ferramenta
- **WHEN** o tipo é OAuth, a URL base é `https://api.exemplo.test/v1?x=1` e a caixa do `resource` está marcada
- **THEN** a prévia mostra `resource=https://api.exemplo.test/v1`, "2. E envia o token obtido em cada requisição à
  API da Ferramenta" e "O parâmetro resource é a URL base, sem a query.", e não contém "servidor MCP"

#### Scenario: Edição traz o resource gravado
- **WHEN** o Admin abre a edição de uma Ferramenta OAuth gravada com `oauthSendResource: true`
- **THEN** a caixa do `resource` aparece marcada

### Requirement: Edição de Ferramenta por papel
O `apps/frontend` SHALL prover em `/http-tools/{id}/edit`, para o Admin e o Operador, o formulário pré-preenchido a
partir de `GET /http-tools/{id}`, exceto a credencial, com o link de volta para o detalhe, enviando `PUT
/http-tools/{id}`. As ações SHALL ser, à esquerda e nesta ordem, "Salvar", "Cancelar" e, só com OAuth, "Testar
conexão". A credencial em branco, os avisos de troca de tipo, de remoção e de troca de destino SHALL seguir o bloco
compartilhado, com o destino da Ferramenta (URL base, e com OAuth também URL de token e client id).

Para o Operador:

- "URL base" e "URL de token" SHALL aparecer preenchidas e desabilitadas, com as descrições "Só o Admin altera a URL
  base: ela decide para onde vão as chamadas e a credencial." e "Só o Admin altera a URL de token.";
- com o tipo salvo diferente de OAuth, o cartão "OAuth (client credentials)" SHALL aparecer desabilitado, com a nota
  "Entrar no OAuth acrescenta um destino: só o Admin.";
- sair do OAuth SHALL ser permitido, com a credencial nova obrigatória e o aviso de troca de tipo;
- mudar o client id SHALL exigir o client secret, com o aviso "Mudou o client id. Informe o client secret de novo: o
  secret salvo não é reaproveitado com outra URL base, outra URL de token ou outro cliente. Sem o secret, um Admin
  pode fazer esta troca mantendo o salvo.".

Para o Admin, todos os campos SHALL ser editáveis, e trocar o destino com a credencial em branco SHALL mantê-la, com
o aviso do Admin do bloco ("Mudou a URL base. Ao salvar, a credencial salva passa a ser usada na URL nova. Para usar
outra credencial, informe-a abaixo."; com OAuth, "Mudou `<lista>`. Ao salvar, o client secret salvo passa a ser usado
com os valores novos. Para usar outro secret, informe-o abaixo.").

Um `403` do `PUT` (papel do id token desatualizado) SHALL aparecer como o aviso da ação de `panel-roles`, com o
`title` da API, sem navegar. Com sucesso, a tela SHALL notificar e voltar ao detalhe. "Cancelar" SHALL voltar ao
detalhe sem requisição.

#### Scenario: Operador com o destino travado
- **WHEN** um Operador abre a edição de uma Ferramenta OAuth
- **THEN** "URL base" e "URL de token" aparecem com os valores gravados, desabilitadas, com as notas de que só o
  Admin as altera, e "Client ID", "Escopo" e "Audiência" aparecem editáveis

#### Scenario: Operador não entra no OAuth
- **WHEN** um Operador abre a edição de uma Ferramenta Bearer
- **THEN** o cartão "OAuth (client credentials)" aparece desabilitado com a nota "Entrar no OAuth acrescenta um
  destino: só o Admin.", e os outros três cartões habilitados

#### Scenario: Operador sai do OAuth
- **WHEN** um Operador, numa Ferramenta OAuth, seleciona "Bearer Token" e envia sem credencial
- **THEN** a tela mostra o aviso de troca de tipo e "Informe a credencial nova para o tipo Bearer Token." no campo, e
  nenhuma requisição é feita

#### Scenario: Operador sai do OAuth com a credencial
- **WHEN** um Operador, numa Ferramenta OAuth, seleciona "Bearer Token", informa a credencial e salva
- **THEN** a tela envia `PUT /http-tools/{id}` com `authType` `BearerToken`, a credencial, a `baseUrl` gravada e sem
  nenhum campo OAuth

#### Scenario: Operador muda o client id
- **WHEN** um Operador muda o client id de uma Ferramenta OAuth e envia com o secret em branco
- **THEN** a tela mostra o aviso de rebind do Operador e "Informe o client secret de novo para salvar esta
  alteração.", sem nenhuma requisição

#### Scenario: Admin troca a URL base mantendo a credencial
- **WHEN** um Admin troca a URL base de uma Ferramenta Bearer e salva com a credencial em branco
- **THEN** a tela mostra o aviso do Admin antes de salvar, e envia `PUT /http-tools/{id}` com a URL nova e sem
  `credential`

#### Scenario: 403 da API na edição
- **WHEN** a sessão tem o papel Admin no id token, troca a URL base, e `PUT /http-tools/{id}` responde `403` com o
  `title` "Só o Admin altera a URL base e a URL de token de uma Ferramenta."
- **THEN** a tela mostra esse `title` no aviso da ação, e continua na edição com os valores digitados

### Requirement: Aviso dos segredos na troca da URL base
Na edição, quando a sessão é Admin, a tela SHALL consultar `GET /http-tools/{id}/operations` e contar as operações com
pelo menos um parâmetro com `secret` verdadeiro. Quando a URL base digitada difere da gravada, pela comparação que a
API faz (texto, sem os espaços das pontas da lista compartilhada), e a contagem é maior que zero, a tela SHALL
mostrar, logo abaixo da URL base e antes de salvar: "N operações têm valor fixo secreto e continuarão enviando o
segredo ao novo destino, junto com a credencial. Se o novo destino é outro serviço, edite essas operações antes de
salvar." (com uma: "1 operação tem valor fixo secreto e continuará enviando o segredo ao novo destino, junto com a
credencial. Se o novo destino é outro serviço, edite essa operação antes de salvar."). O aviso SHALL NOT impedir o
salvar. Com a consulta das operações falha ou em andamento e a URL base mudada, a tela SHALL mostrar "Não foi
possível conferir se alguma operação tem valor fixo secreto. Se tiver, ela continuará enviando o segredo ao novo
destino." O Operador SHALL NOT ver o aviso, e a tela SHALL NOT consultar as operações para ele.

#### Scenario: URL trocada com operações com segredo
- **WHEN** um Admin troca a URL base de uma Ferramenta com três operações, duas delas com um valor fixo secreto
- **THEN** a tela mostra "2 operações têm valor fixo secreto e continuarão enviando o segredo ao novo destino, junto
  com a credencial. Se o novo destino é outro serviço, edite essas operações antes de salvar."

#### Scenario: URL trocada sem segredo
- **WHEN** um Admin troca a URL base de uma Ferramenta cujas operações não têm valor fixo secreto
- **THEN** a tela não mostra o aviso dos segredos

#### Scenario: URL igual com segredo
- **WHEN** um Admin muda só o nome de uma Ferramenta com uma operação com valor fixo secreto, ou acrescenta um espaço
  no fim da URL base
- **THEN** a tela não mostra o aviso dos segredos

#### Scenario: O Operador não vê o aviso
- **WHEN** um Operador abre a edição de uma Ferramenta com uma operação com valor fixo secreto
- **THEN** a tela não mostra o aviso dos segredos, e nenhum `GET /http-tools/{id}/operations` é feito

#### Scenario: Operações indisponíveis
- **WHEN** um Admin troca a URL base e `GET /http-tools/{id}/operations` falhou
- **THEN** a tela mostra o aviso neutro, e não afirma que nenhuma operação tem segredo

#### Scenario: Uma operação com dois segredos conta uma vez
- **WHEN** um Admin troca a URL base de uma Ferramenta com uma operação que tem dois valores fixos secretos
- **THEN** o aviso diz "1 operação tem valor fixo secreto e continuará enviando o segredo ao novo destino"

### Requirement: Teste de token da Ferramenta
"Testar conexão" SHALL aparecer só com o tipo OAuth (no formulário, o selecionado; no detalhe, o gravado), e SHALL só
obter o token, sem nenhuma requisição à URL base. A rota SHALL ser:

- no cadastro, e na edição pelo Admin com o client secret digitado: `POST /http-tools/token-test` com `baseUrl`,
  `authType`, os campos OAuth pelas regras de envio e o secret em `credential`;
- no detalhe, e na edição pelo Admin com o tipo OAuth gravado e mantido, o secret em branco e a URL base, a URL de
  token e o client id iguais aos gravados: `POST /http-tools/{id}/token-test`, com a nota "Sem digitar o client
  secret, o teste usa a configuração salva desta Ferramenta, inclusive o escopo, a audiência, o envio do resource e a
  forma de autenticação do cliente: uma alteração neles só é testada depois de salvar.";
- na edição pelo Operador, com o tipo OAuth gravado e mantido, sempre `POST /http-tools/{id}/token-test`, mesmo com
  o secret digitado ou o client id mudado, com a nota "O teste usa a configuração salva. Salve as alterações para
  testar com elas.", porque o teste de uma configuração não salva é só do Admin.

A ação SHALL ficar desabilitada, sem requisição:

- na entrada no OAuth sem o secret, com "Para testar o tipo novo, informe a credencial nova.";
- para o Admin, com a URL base, a URL de token ou o client id mudados e o secret em branco, com "Com o client secret
  salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret.".

Antes de `POST /http-tools/token-test`, o cliente SHALL barrar só os vazios (URL base, URL de token, client id e
secret), com as mensagens nos campos e "Corrija os campos destacados antes de testar. Nenhuma requisição foi feita.";
um `400` da API SHALL ir aos campos, com "Corrija os campos destacados antes de testar. Nenhuma conexão foi tentada.",
sem resultado de teste. O resultado SHALL ser inline, sem notificação nem modal, com a hora e a indicação de que não
fica guardado, e SHALL deixar de aparecer quando um campo da autenticação ou a URL base mudar.

#### Scenario: Teste no cadastro
- **WHEN** o Admin preenche a URL base, a URL de token, o client id e o secret no cadastro e aciona "Testar conexão"
- **THEN** a tela envia `POST /http-tools/token-test` com esses valores e `oauthSendResource` `false`

#### Scenario: Teste salvo no detalhe
- **WHEN** um Operador aciona "Testar conexão" no detalhe de uma Ferramenta OAuth
- **THEN** a tela envia `POST /http-tools/{id}/token-test` e mostra o resultado inline

#### Scenario: Operador não testa configuração não salva
- **WHEN** um Operador digita um client secret na edição de uma Ferramenta OAuth e aciona "Testar conexão"
- **THEN** a tela mostra "O teste usa a configuração salva. Salve as alterações para testar com elas.", envia
  `POST /http-tools/{id}/token-test`, e nenhum `POST /http-tools/token-test` é feito

#### Scenario: Operador testa a configuração salva mudando o escopo
- **WHEN** um Operador muda o escopo, deixa o secret em branco e aciona "Testar conexão"
- **THEN** a tela envia `POST /http-tools/{id}/token-test` e mostra a nota do Operador

#### Scenario: Admin com a URL de token mudada
- **WHEN** um Admin muda a URL de token e deixa o secret em branco
- **THEN** "Testar conexão" fica desabilitado com a nota do Admin

#### Scenario: Sem Testar conexão no detalhe sem OAuth
- **WHEN** a sessão de um Admin abre o detalhe de uma Ferramenta `CustomHeader`
- **THEN** o cabeçalho tem "Editar" e "Desativar", e não tem "Testar conexão"

#### Scenario: Mudar um campo limpa o resultado
- **WHEN** um resultado de teste está na tela e o Admin muda o escopo
- **THEN** o resultado deixa de aparecer

### Requirement: Resultado e motivos do teste de token
O resultado do teste de token SHALL ter a lista própria de motivos da Ferramenta, sem ler a do servidor MCP. Com
sucesso, SHALL mostrar "Token obtido" e "O servidor de autorização emitiu um token. Nenhuma requisição foi feita à API
da Ferramenta.". Com falha, SHALL mostrar "Falha ao obter o token", o motivo como rótulo técnico, a orientação do
motivo e a `message` da API como detalhe secundário, sem texto montado pela tela:

- `TokenEndpointBlocked`: "URL de token bloqueada — a URL de token aponta para um endereço que esta instalação não
  acessa. Use o endereço do servidor de autorização que a plataforma pode alcançar.";
- `TokenEndpointUnavailable`: "Endpoint de token indisponível: a URL de token não respondeu ou respondeu com erro do
  servidor. Verifique o endereço e se o servidor de autorização está no ar.";
- `OAuthClientRejected`: "Cliente recusado: o servidor de autorização não aceitou o client id e o secret. Confira os
  dois e a forma de autenticação do cliente.";
- `TokenRequestRejected`: "Pedido de token recusado pelo servidor de autorização. Confira o escopo, a audiência e o
  envio do parâmetro resource.";
- `TokenResponseInvalid`: "Resposta de token inválida: o servidor de autorização respondeu, mas sem um token que a
  plataforma possa usar. Confira se a URL de token é mesmo o endpoint de token do serviço.";
- `CredentialDecryptionFailed`: "Não foi possível decifrar a credencial — a chave de criptografia do ambiente mudou
  desde que ela foi salva. Salve a credencial novamente.";
- `Unknown`: "Falha desconhecida ao conectar ao servidor MCP.".

Os dois últimos são os textos que a tela do servidor MCP usa para os mesmos motivos (decisão do dono na aprovação da
proposta), declarados de novo na lista da Ferramenta, sem ler a do MCP.

Um `failureReason` fora da lista SHALL mostrar "Não foi possível obter o token.", com o valor como rótulo técnico e a
`message` como detalhe, e nunca a orientação de outro motivo. Uma falha da chamada (rede, `500`) SHALL mostrar "Não
foi possível testar a conexão. Tente novamente.".

#### Scenario: Cliente recusado
- **WHEN** o teste devolve `OAuthClientRejected` com a mensagem "O servidor de autorização auth.exemplo.test recusou
  o cliente (401, invalid_client)."
- **THEN** a tela mostra "Falha ao obter o token", `OAuthClientRejected`, a orientação de cliente recusado e a
  mensagem da API

#### Scenario: Cada motivo com a sua orientação
- **WHEN** o teste devolve, um de cada vez, os sete motivos
- **THEN** a tela mostra, para cada um, a orientação do requisito, e nunca a de outro

#### Scenario: Motivo desconhecido
- **WHEN** o teste devolve `failureReason` `AccessTokenRejected`
- **THEN** a tela mostra "Não foi possível obter o token.", o rótulo `AccessTokenRejected` e a mensagem da API, e não
  mostra a orientação de nenhum dos sete

#### Scenario: Sucesso não fala de conexão com a API
- **WHEN** o teste devolve sucesso
- **THEN** a tela mostra "Token obtido" e "Nenhuma requisição foi feita à API da Ferramenta.", e não mostra
  "Conexão bem-sucedida"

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

### Requirement: Ativação e desativação da Ferramenta
"Ativar" SHALL enviar `POST /http-tools/{id}/activate` sem confirmação. "Desativar" SHALL abrir o modal "Desativar
ferramenta", com o texto "As N funções desta ferramenta saem de todos os agentes na próxima execução. O cadastro e os
vínculos continuam, e dá para ativar de novo.", com N o `operationCount` (com uma: "A função desta ferramenta sai de
todos os agentes na próxima execução. …"; sem nenhuma: "Esta ferramenta não tem funções. O cadastro e os vínculos
continuam, e dá para ativar de novo."), os agentes afetados pelo nome ("Afeta N agentes: …") ou "Nenhum agente usa
esta ferramenta no momento.", e os botões "Cancelar" e "Desativar". Só o "Desativar" do modal SHALL enviar `POST
/http-tools/{id}/deactivate`. Com sucesso, a tela SHALL notificar e atualizar o indicador; com falha, SHALL notificar o
erro e manter o estado; com `403`, o aviso da ação de `panel-roles`.

#### Scenario: Desativar com agentes afetados
- **WHEN** um Operador aciona "Desativar" numa Ferramenta usada pelos agentes "Atendimento" e "Vendas"
- **THEN** o modal mostra "As 4 funções desta ferramenta saem de todos os agentes na próxima execução." para uma
  Ferramenta com 4 operações e "Afeta 2 agentes: Atendimento, Vendas", e nenhuma requisição foi feita

#### Scenario: Cancelar o modal
- **WHEN** o Operador aciona "Cancelar" no modal
- **THEN** o modal fecha, nenhum `POST /http-tools/{id}/deactivate` é feito, e a Ferramenta continua ativa

#### Scenario: Confirmar a desativação
- **WHEN** o Operador aciona "Desativar" no modal
- **THEN** a tela envia `POST /http-tools/{id}/deactivate`, notifica o sucesso e mostra o indicador de inativa

#### Scenario: Ativar sem confirmação
- **WHEN** um Admin aciona "Ativar" numa Ferramenta inativa
- **THEN** a tela envia `POST /http-tools/{id}/activate` sem modal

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


# agent-catalog-ui Specification

## Purpose

TBD - defined by change frontend-cadastro-agentes. Update Purpose after archive.
## Requirements
### Requirement: Listagem de agentes na interface
O sistema SHALL prover, em `apps/frontend`, uma página que lista os agentes
cadastrados consumindo `GET /agents`, exibindo para cada agente o nome com
link para o detalhe, a descrição, o provider e o model configurados, um
resumo das ferramentas vinculadas (quantidade de servidores MCP e
quantidade total de tools permitidas), os agentes para os quais ele
delega, e um indicador do estado (`isActive`), além de um indicador de que
o agente precisa de reconfiguração quando o provider ou o model estão
ausentes e de um botão para iniciar o cadastro de um novo agente. A página
SHALL exibir a quantidade de agentes cadastrados, um campo de busca por
nome ou descrição e um controle de filtro por estado (todos, ativos,
inativos e os que precisam de reconfiguração), ambos aplicados no cliente
sobre a coleção já carregada, e SHALL sinalizar, na linha de cada agente,
quantos dos seus servidores MCP estão vinculados sem nenhuma tool
permitida. A descrição SHALL ocupar uma única linha na coluna do agente,
truncada com reticências quando não couber, com o texto completo no
atributo `title` dessa linha e na página de detalhe do agente; o
comprimento da descrição SHALL NOT alterar a largura das colunas da
listagem nem tirar da área visível as outras quatro colunas (provider e
model, ferramentas, delegação e estado).

#### Scenario: Lista carregada com sucesso
- **WHEN** o usuário acessa a página de agentes e existem agentes
  cadastrados
- **THEN** a interface exibe, para cada agente, o nome com link para sua
  página de detalhe, a descrição, o provider e o model configurados, o
  resumo das ferramentas vinculadas, os agentes-alvo de delegação e um
  indicador visual do estado (ativo ou inativo), além da quantidade de
  agentes cadastrados e de um botão para cadastrar um novo agente

#### Scenario: Lista vazia
- **WHEN** o usuário acessa a página de agentes e não existe nenhum agente
  cadastrado
- **THEN** a interface indica que não há agentes cadastrados e mantém
  visível o botão para cadastrar um novo agente

#### Scenario: Erro ao carregar a lista
- **WHEN** a chamada a `GET /agents` falha (erro de rede ou resposta de
  erro do servidor)
- **THEN** a interface exibe um estado de erro na página, sem quebrar a
  navegação do restante da aplicação

#### Scenario: Indicador distingue agente inativo na lista
- **WHEN** a lista inclui um agente com `isActive: false`
- **THEN** a interface exibe, na linha desse agente, um indicador visual
  diferente do usado para agentes com `isActive: true`

#### Scenario: Indicador de reconfiguração exibido para agente sem provider ou model
- **WHEN** a lista inclui um agente com `provider` nulo ou `model` nulo
- **THEN** a interface exibe, na linha desse agente, um indicador visual
  de que o agente precisa de reconfiguração

#### Scenario: Indicador de reconfiguração ausente para agente com provider e model configurados
- **WHEN** a lista inclui um agente com `provider` e `model` preenchidos
- **THEN** a interface não exibe o indicador de reconfiguração na linha
  desse agente

#### Scenario: Descrição exibida na linha do agente
- **WHEN** a lista inclui um agente com `description` não nula
- **THEN** a interface exibe a descrição desse agente na sua linha, junto
  do nome

#### Scenario: Descrição longa é truncada sem esconder as outras colunas
- **WHEN** a lista inclui um agente cuja descrição não cabe na largura da
  coluna do agente (por exemplo, com cerca de 330 caracteres)
- **THEN** a interface exibe a descrição em uma única linha, cortada com
  reticências, com o texto completo no atributo `title`, e as colunas de
  provider e model, ferramentas, delegação e estado continuam visíveis,
  com a mesma largura que teriam com uma descrição curta

#### Scenario: Resumo de ferramentas exibido por agente
- **WHEN** a lista inclui um agente com um ou mais servidores MCP em
  `mcpServers`
- **THEN** a interface exibe, na linha desse agente, quantos servidores
  estão vinculados e quantas tools estão permitidas no total

#### Scenario: Agente sem nenhum servidor MCP vinculado
- **WHEN** a lista inclui um agente com `mcpServers` vazio
- **THEN** a interface indica, na linha desse agente, que nenhum servidor
  está vinculado, em vez de exibir contagens zeradas sem explicação

#### Scenario: Aviso de servidor vinculado sem nenhuma tool na listagem
- **WHEN** a lista inclui um agente que tem um ou mais servidores MCP
  vinculados com a lista de tools permitidas vazia
- **THEN** a interface sinaliza, na linha desse agente, quantos servidores
  estão vinculados a ele sem nenhuma tool

#### Scenario: Agentes-alvo de delegação exibidos por agente
- **WHEN** a lista inclui um agente com um ou mais agentes em
  `delegatesTo`
- **THEN** a interface exibe, na linha desse agente, os nomes dos agentes
  para os quais ele delega

#### Scenario: Agente sem nenhuma delegação de saída
- **WHEN** a lista inclui um agente com `delegatesTo` vazio
- **THEN** a interface indica, na linha desse agente, que não há
  delegação, em vez de deixar a célula vazia sem explicação

#### Scenario: Busca por nome ou descrição
- **WHEN** o usuário digita um termo no campo de busca da listagem de
  agentes
- **THEN** a interface exibe apenas os agentes cujo nome ou descrição
  contém aquele termo, sem enviar nenhuma requisição nova

#### Scenario: Busca ignora maiúsculas e acentuação
- **WHEN** o usuário busca por um termo sem acentuação ou com caixa
  diferente da cadastrada (por exemplo, "cobranca" para um agente chamado
  "Cobrança")
- **THEN** a interface encontra esse agente normalmente

#### Scenario: Filtro por estado do agente
- **WHEN** o usuário seleciona o filtro de ativos, de inativos, ou o dos
  que precisam de reconfiguração
- **THEN** a interface exibe apenas os agentes correspondentes àquele
  estado, e o filtro de todos volta a exibir a lista inteira

#### Scenario: Busca e filtro aplicados em conjunto
- **WHEN** o usuário digita um termo de busca e também seleciona um filtro
  por estado
- **THEN** a interface exibe apenas os agentes que satisfazem as duas
  condições ao mesmo tempo

#### Scenario: Nenhum agente corresponde à busca ou ao filtro
- **WHEN** existem agentes cadastrados, mas nenhum corresponde ao termo
  buscado ou ao filtro selecionado
- **THEN** a interface indica que nenhum agente corresponde à busca, com
  uma mensagem distinta da usada quando não há nenhum agente cadastrado

### Requirement: Cadastro de agente pela interface
O sistema SHALL prover, em `apps/frontend`, um formulário para cadastrar um
agente informando nome, instruções (system prompt), provider, model,
descrição (opcional) e skills (lista opcional de pares nome + descrição
opcional), com as opções de provider e model obtidas de `GET /providers` e
as opções de model restritas ao provider selecionado, enviando os dados via
`POST /agents` — incluindo sempre os campos `description` (nulo quando em
branco) e `skills` (lista vazia quando nenhuma) — e uma ação para cancelar
o cadastro e voltar à listagem de agentes sem enviar nenhuma requisição.
Quando `GET /providers` não retorna nenhum provider configurado, a
interface SHALL exibir uma mensagem explicando a causa em vez do
formulário.

#### Scenario: Cadastro com sucesso
- **WHEN** o usuário preenche nome, instruções, provider e model válidos e
  submete o formulário
- **THEN** a interface envia `POST /agents`, exibe uma notificação de
  sucesso e redireciona o usuário para a página de detalhe do agente
  recém-criado

#### Scenario: Cadastro com descrição e skills
- **WHEN** o usuário preenche uma descrição e adiciona uma ou mais skills
  (cada uma com nome e, opcionalmente, descrição) e submete o formulário
- **THEN** a interface envia `POST /agents` com `description` contendo o
  texto informado e `skills` contendo cada skill com seu `name` e sua
  `description` (nula quando não informada)

#### Scenario: Cadastro sem descrição nem skills envia os campos vazios explicitamente
- **WHEN** o usuário submete o formulário sem preencher descrição e sem
  adicionar nenhuma skill
- **THEN** a interface envia `POST /agents` com `description: null` e
  `skills: []`, sem omitir nenhum dos dois campos

#### Scenario: Nome de skill é obrigatório
- **WHEN** o usuário adiciona uma skill, deixa o nome em branco e submete
  o formulário
- **THEN** a interface exibe uma mensagem de erro de validação na linha
  dessa skill e não envia `POST /agents`

#### Scenario: Remover uma skill antes de submeter
- **WHEN** o usuário adiciona uma skill e aciona a ação de remover dessa
  linha
- **THEN** a interface remove a linha e o submit seguinte não inclui essa
  skill em `skills`

#### Scenario: Cadastro rejeitado por validação do servidor
- **WHEN** o servidor responde com erro de validação (HTTP 400) por nome,
  instruções, provider, model ou nome de skill ausentes ou inválidos
- **THEN** a interface exibe a mensagem de erro correspondente no campo do
  formulário associado — para erros com chave `skills[i].name`, na linha
  da skill de índice `i` — sem navegar para outra página

#### Scenario: Falha de rede ou do servidor ao cadastrar
- **WHEN** a chamada a `POST /agents` falha por um motivo diferente de
  validação (erro de rede ou erro do servidor)
- **THEN** a interface exibe uma notificação de erro genérica e mantém os
  dados já preenchidos no formulário

#### Scenario: Cancelar o cadastro
- **WHEN** o usuário aciona a ação "Cancelar" no formulário de cadastro,
  preenchido ou não
- **THEN** a interface navega para a listagem de agentes (`/agents`) sem
  enviar nenhuma requisição a `POST /agents` e sem exibir nenhum diálogo de
  confirmação

#### Scenario: Seleção de model restrita ao provider escolhido
- **WHEN** o usuário seleciona um provider no formulário de cadastro
- **THEN** a interface exibe, no campo de model, apenas os models
  disponíveis para o provider selecionado

#### Scenario: Trocar o provider reseta o model selecionado
- **WHEN** o usuário já selecionou um model e então seleciona um provider
  diferente
- **THEN** a interface limpa a seleção de model

#### Scenario: Provider e model são obrigatórios
- **WHEN** o usuário submete o formulário de cadastro sem selecionar
  provider ou sem selecionar model
- **THEN** a interface exibe uma mensagem de erro de validação no campo
  correspondente e não envia `POST /agents`

#### Scenario: Nenhum provider configurado bloqueia o cadastro
- **WHEN** o usuário acessa a página de cadastro de agente e `GET /providers`
  retorna uma lista vazia
- **THEN** a interface exibe uma mensagem explicando que nenhum provider de
  LLM está configurado, em vez do formulário de cadastro

### Requirement: Detalhe de agente
O sistema SHALL prover, em `apps/frontend`, uma página que exibe os dados
completos de um agente consumindo `GET /agents/{id}`, incluindo seu estado
(`isActive`), o provider e o model configurados, um indicador de que o
agente precisa de reconfiguração quando o provider ou o model estão
ausentes, a descrição do agente (ou uma indicação explícita de que não há
descrição), a lista de skills do agente (nome e, quando houver, descrição
de cada uma; ou uma indicação explícita de que não há skills), as
instruções e as datas de criação e atualização, com um link para editar o
agente e uma ação para ativá-lo ou desativá-lo. O nome, o estado, a
descrição, o link de edição e a ação de ativar/desativar SHALL ser
exibidos em um cabeçalho comum a todas as abas da página (ver requisito
"Abas do detalhe do agente"), e o cabeçalho SHALL vir antes, na ordem do
documento, dos dados exibidos nas abas. A página SHALL NOT exibir link
para nenhuma página separada de gestão do vínculo com servidores MCP, nem
resumo textual dos servidores vinculados, porque essa informação passa a
ser responsabilidade da aba de ferramentas. O campo de instruções SHALL
ser renderizado interpretando sua sintaxe markdown (títulos, listas,
negrito, tabelas, texto riscado, `---` como separador) como formatação
real, dentro de um container que usa o espaço vertical disponível da
viewport (sem exceder esse espaço) e que nunca fica menor que uma altura
mínima utilizável, com rolagem interna própria quando o conteúdo excede o
espaço disponível — de forma que um conteúdo de instruções longo não faça
a página inteira crescer indefinidamente, nem fique menor do que o
necessário para ser lido confortavelmente.

#### Scenario: Detalhe carregado com sucesso
- **WHEN** o usuário acessa a página de detalhe de um agente existente
- **THEN** a interface exibe nome, descrição, um indicador do estado
  (`isActive`) do agente, um link para editar o agente e uma ação para
  ativá-lo ou desativá-lo no cabeçalho, e exibe instruções, skills, o
  provider e o model configurados e as datas de criação e atualização na
  aba de visão geral

#### Scenario: Descrição exibida quando presente
- **WHEN** o agente exibido tem `description` não nula
- **THEN** a interface exibe o texto da descrição junto ao nome do agente

#### Scenario: Ausência de descrição indicada explicitamente
- **WHEN** o agente exibido tem `description` nula
- **THEN** a interface exibe uma indicação de que o agente não tem
  descrição, em vez de um espaço vazio

#### Scenario: Skills listadas com nome e descrição
- **WHEN** o agente exibido tem uma ou mais entradas em `skills`
- **THEN** a interface exibe o nome de cada skill e, para as que têm
  `description` não nula, também a descrição

#### Scenario: Ausência de skills indicada explicitamente
- **WHEN** o agente exibido tem `skills` vazio
- **THEN** a interface exibe uma indicação de que nenhuma skill foi
  declarada, em vez de uma lista vazia sem explicação

#### Scenario: Agente inexistente
- **WHEN** o usuário acessa a página de detalhe de um id que não
  corresponde a nenhum agente cadastrado (`GET /agents/{id}` responde 404)
- **THEN** a interface exibe um estado de "agente não encontrado", sem
  quebrar a navegação do restante da aplicação

#### Scenario: Ação de ativar exibida para agente inativo
- **WHEN** o agente exibido tem `isActive: false`
- **THEN** a interface exibe uma ação para ativá-lo, e não exibe uma ação
  para desativá-lo

#### Scenario: Ação de desativar exibida para agente ativo
- **WHEN** o agente exibido tem `isActive: true`
- **THEN** a interface exibe uma ação para desativá-lo, e não exibe uma
  ação para ativá-lo

#### Scenario: Cabeçalho exibido antes do conteúdo das abas
- **WHEN** a página de detalhe de um agente é renderizada
- **THEN** o nome, o link para editar e a ação de ativar/desativar
  aparecem, na ordem do documento, antes do conteúdo da aba ativa

#### Scenario: Nenhum link para página separada de vínculo com servidores MCP
- **WHEN** a página de detalhe de um agente é renderizada, com ou sem
  servidores MCP vinculados
- **THEN** a interface não exibe nenhum link para uma página separada de
  gestão do vínculo com servidores MCP

#### Scenario: Instruções renderizadas como markdown formatado
- **WHEN** o campo `instructions` do agente contém sintaxe markdown (por
  exemplo, um título iniciado com `#`, texto em `**negrito**`, ou um item
  de lista iniciado com `-`)
- **THEN** a interface renderiza esses elementos como formatação real
  (por exemplo, o título vira um elemento de heading real), em vez de
  exibir a sintaxe markdown como texto literal

#### Scenario: Bloco de instruções usa o espaço vertical disponível, com rolagem quando excede
- **WHEN** o conteúdo renderizado das instruções excede o espaço vertical
  disponível na viewport para o container de instruções
- **THEN** a interface exibe uma rolagem interna própria desse container,
  sem que o restante da página cresça além da altura necessária para o
  conteúdo

#### Scenario: Bloco de instruções mantém altura mínima utilizável
- **WHEN** o espaço vertical disponível na viewport para o container de
  instruções é pequeno (ex.: janela do navegador baixa ou nível de zoom
  alto)
- **THEN** a interface mantém uma altura mínima para o container de
  instruções, mesmo que isso exija rolagem da página para ver o restante
  do conteúdo abaixo dele

#### Scenario: Indicador de reconfiguração exibido quando provider ou model ausentes
- **WHEN** o agente exibido tem `provider` nulo ou `model` nulo
- **THEN** a interface exibe um indicador visual de que o agente precisa
  de reconfiguração

#### Scenario: Indicador de reconfiguração ausente quando provider e model configurados
- **WHEN** o agente exibido tem `provider` e `model` preenchidos
- **THEN** a interface não exibe o indicador de reconfiguração

### Requirement: Edição de agente pela interface
O sistema SHALL prover, em `apps/frontend`, um formulário para editar o
nome, as instruções (system prompt), o provider, o model, a descrição e as
skills de um agente já cadastrado, pré-preenchido com os dados atuais do
agente (incluindo descrição e skills), com as opções de provider e model
obtidas de `GET /providers` e as opções de model restritas ao provider
selecionado, enviando os dados via `PUT /agents/{id}` — incluindo sempre
os campos `description` e `skills`, de forma que salvar sem alterá-los
preserve os valores atuais do agente — e uma ação para cancelar a edição e
voltar à página de detalhe do agente sem enviar nenhuma requisição. Quando
o provider ou o model atuais do agente não estão entre as opções
disponíveis em `GET /providers`, a interface SHALL exibir o valor atual
como uma opção informativa e não re-selecionável, em vez de omiti-lo
silenciosamente ou apresentar o campo vazio. Quando `GET /providers` não
retorna nenhum provider configurado, a interface SHALL exibir uma mensagem
explicando a causa em vez do formulário.

#### Scenario: Formulário de edição pré-preenchido com os dados atuais
- **WHEN** o usuário acessa a página de edição de um agente existente cujo
  provider e model constam entre as opções disponíveis
- **THEN** a interface exibe o formulário com o nome, as instruções, o
  provider, o model, a descrição e as skills atuais do agente já
  preenchidos

#### Scenario: Salvar sem alterar descrição e skills preserva os valores atuais
- **WHEN** o usuário acessa a página de edição de um agente que tem
  descrição e skills cadastradas, altera apenas outro campo (por exemplo,
  o nome) e submete o formulário
- **THEN** a interface envia `PUT /agents/{id}` com `description` e
  `skills` iguais aos valores carregados do agente, sem omiti-los nem
  enviá-los vazios

#### Scenario: Limpar a descrição ou remover todas as skills na edição
- **WHEN** o usuário apaga o texto da descrição e/ou remove todas as
  skills de um agente que as tinha, e submete o formulário
- **THEN** a interface envia `PUT /agents/{id}` com `description: null`
  e/ou `skills: []`, explicitamente

#### Scenario: Edição com sucesso
- **WHEN** o usuário altera nome, instruções, provider, model, descrição
  e/ou skills para valores válidos e submete o formulário de edição
- **THEN** a interface envia `PUT /agents/{id}`, exibe uma notificação de
  sucesso e navega de volta para a página de detalhe do agente editado

#### Scenario: Edição rejeitada por validação do servidor
- **WHEN** o servidor responde com erro de validação (HTTP 400) por nome,
  instruções, provider, model ou nome de skill ausentes ou inválidos
- **THEN** a interface exibe a mensagem de erro correspondente no campo do
  formulário associado — para erros com chave `skills[i].name`, na linha
  da skill de índice `i` — sem navegar para outra página

#### Scenario: Falha de rede ou do servidor ao editar
- **WHEN** a chamada a `PUT /agents/{id}` falha por um motivo diferente de
  validação (erro de rede ou erro do servidor)
- **THEN** a interface exibe uma notificação de erro genérica e mantém os
  dados já preenchidos no formulário, sem navegar para outra página

#### Scenario: Cancelar a edição
- **WHEN** o usuário aciona a ação "Cancelar" no formulário de edição,
  com ou sem alterações não salvas
- **THEN** a interface navega para a página de detalhe do agente
  (`/agents/{id}`) sem enviar nenhuma requisição a `PUT /agents/{id}` e
  sem exibir nenhum diálogo de confirmação

#### Scenario: Seleção de model restrita ao provider escolhido
- **WHEN** o usuário seleciona um provider diferente no formulário de
  edição
- **THEN** a interface exibe, no campo de model, apenas os models
  disponíveis para o provider selecionado

#### Scenario: Trocar o provider reseta o model selecionado, exceto no carregamento inicial
- **WHEN** o usuário, depois que o formulário já está carregado, seleciona
  um provider diferente do que estava selecionado
- **THEN** a interface limpa a seleção de model, sem limpar nenhum outro
  campo do formulário

#### Scenario: Provider e model são obrigatórios
- **WHEN** o usuário submete o formulário de edição sem provider
  selecionado ou sem model selecionado
- **THEN** a interface exibe uma mensagem de erro de validação no campo
  correspondente e não envia `PUT /agents/{id}`

#### Scenario: Provider atual do agente fora das opções disponíveis é exibido como opção informativa e não re-selecionável
- **WHEN** o usuário acessa a página de edição de um agente cujo `provider`
  não consta na lista retornada por `GET /providers`
- **THEN** a interface exibe o provider atual do agente como o valor
  selecionado no campo de provider, sinaliza visualmente que ele não está
  disponível, e não permite selecioná-lo novamente caso o usuário troque
  para outro provider e queira voltar

#### Scenario: Model atual do agente fora das opções disponíveis é exibido como opção informativa e não re-selecionável
- **WHEN** o usuário acessa a página de edição de um agente cujo `model`
  não consta entre os models disponíveis para o provider atual do agente
- **THEN** a interface exibe o model atual do agente como o valor
  selecionado no campo de model, sinaliza visualmente que ele não está
  disponível, e não permite selecioná-lo novamente caso o usuário troque
  para outro model e queira voltar

#### Scenario: Nenhum provider configurado bloqueia a edição
- **WHEN** o usuário acessa a página de edição de um agente e
  `GET /providers` retorna uma lista vazia
- **THEN** a interface exibe uma mensagem explicando que nenhum provider de
  LLM está configurado, em vez do formulário de edição

### Requirement: Ativação e desativação de agente pela interface
O sistema SHALL prover, em `apps/frontend`, ações para ativar e desativar
um agente cadastrado, consumindo `POST /agents/{id}/activate` e
`POST /agents/{id}/deactivate` a partir da página de detalhe do agente.
Desativar um agente SHALL exigir confirmação explícita do usuário antes de
enviar a requisição; ativar um agente SHALL NOT exigir confirmação.

Quando o agente tem aplicações externas ativas com acesso
(`panel-external-application-agents`, card "Aplicações com acesso"), o diálogo
de confirmação SHALL manter o título e o texto de hoje e acrescentar, abaixo,
"Desativar este agente afeta **{N} aplicações ativas**: as tasks que elas
abrirem nele passam a terminar recusadas." (no singular, "Desativar este agente
afeta **1 aplicação ativa**: as tasks que ela abrir nele passam a terminar
recusadas."),
com o mesmo N do card. Sem aplicação ativa, ou com a contagem ainda sem
resposta ou com falha, o diálogo SHALL ficar como hoje.

#### Scenario: Ativar agente com sucesso, sem confirmação
- **WHEN** o usuário aciona a ação de ativar um agente inativo
- **THEN** a interface envia `POST /agents/{id}/activate` imediatamente,
  sem exibir nenhum diálogo de confirmação, exibe uma notificação de
  sucesso e atualiza o indicador de estado exibido para "ativo"

#### Scenario: Desativar agente exige confirmação antes de enviar a requisição
- **WHEN** o usuário aciona a ação de desativar um agente ativo
- **THEN** a interface exibe um diálogo de confirmação antes de enviar
  qualquer requisição, e `POST /agents/{id}/deactivate` só é enviado se o
  usuário confirmar explicitamente a ação nesse diálogo

#### Scenario: Cancelar a confirmação de desativação não envia a requisição
- **WHEN** o usuário aciona a ação de desativar um agente ativo e, no
  diálogo de confirmação exibido, escolhe cancelar
- **THEN** a interface fecha o diálogo sem enviar `POST
  /agents/{id}/deactivate` e o agente permanece exibido como ativo

#### Scenario: Confirmar a desativação envia a requisição e atualiza o estado
- **WHEN** o usuário aciona a ação de desativar um agente ativo e, no
  diálogo de confirmação exibido, confirma a ação
- **THEN** a interface envia `POST /agents/{id}/deactivate`, exibe uma
  notificação de sucesso e atualiza o indicador de estado exibido para
  "inativo"

#### Scenario: Falha de rede ou do servidor ao ativar ou desativar
- **WHEN** a chamada a `POST /agents/{id}/activate` ou `POST
  /agents/{id}/deactivate` falha (erro de rede ou erro do servidor)
- **THEN** a interface exibe uma notificação de erro genérica e mantém o
  indicador de estado exibido igual ao estado anterior à tentativa

#### Scenario: O diálogo diz quantas aplicações ativas são afetadas
- **WHEN** um Operador aciona "Desativar" num agente cuja contagem é
  `{ total: 3, ativas: 2 }`
- **THEN** o diálogo mostra o texto de hoje e, abaixo, "Desativar este
  agente afeta 2 aplicações ativas: as tasks que elas abrirem nele passam a
  terminar recusadas."

#### Scenario: Sem aplicação ativa, o diálogo de hoje
- **WHEN** o usuário aciona "Desativar" num agente com `{ total: 1, ativas: 0 }`
- **THEN** o diálogo mostra só o título e o texto de hoje

### Requirement: Abas do detalhe do agente

O sistema SHALL organizar o conteúdo da página de detalhe do agente em cinco
abas — visão geral, ferramentas, conhecimento, delegações e insights, nessa
ordem — exibindo, na segunda, na terceira e na quarta, um contador com a
quantidade de cadastros vinculados, de bases de conhecimento vinculadas e
de agentes-alvo de delegação, oculto quando a quantidade é zero.

O contador da aba de ferramentas SHALL contar cadastros, e não funções nem
tools (decisão V4 da #340): a quantidade de servidores MCP em `mcpServers` mais
a quantidade de Ferramentas em `httpTools`, lidos de `GET /agents/{id}`. Uma
Ferramenta entra em `httpTools` só com pelo menos uma operação vinculada
(`agent-http-tool-binding`), então Ferramenta sem função marcada não conta.
`httpTools` ausente na resposta SHALL valer como lista vazia.

A aba de insights SHALL NOT exibir contador: ela não representa um vínculo, e um
número ao lado do rótulo afirmaria uma quantidade que a aba não tem.

A aba ativa SHALL ser refletida na URL, de forma que o endereço seja
compartilhável e sobreviva a um recarregamento da página. Apenas o conteúdo da
aba ativa SHALL estar presente na página.

**A identificação da aba é UMA CHAVE do endereço, e não o endereço inteiro.**
Trocar de aba SHALL alterar apenas a identificação da aba e SHALL preservar os
demais parâmetros do endereço, inclusive ao voltar para a visão geral — que
remove a identificação da aba e SHALL NOT remover o resto. Substituir a busca
inteira a cada troca de aba SHALL NOT ocorrer: ela apagaria em silêncio qualquer
outro parâmetro que a página carregue, e o sintoma seria uma escolha do operador
perdida sem aviso.

#### Scenario: Cinco abas exibidas no detalhe do agente
- **WHEN** o usuário acessa a página de detalhe de um agente existente
- **THEN** a interface exibe as abas de visão geral, ferramentas, conhecimento,
  delegações e insights, nessa ordem, com a visão geral ativa

#### Scenario: Contadores refletem os vínculos do agente
- **WHEN** o agente exibido tem um ou mais servidores MCP em `mcpServers`, uma
  ou mais bases em `knowledgeBases`, ou um ou mais agentes em `delegatesTo`
- **THEN** a interface exibe, junto do rótulo da aba correspondente, a
  quantidade de itens de cada vínculo

#### Scenario: O contador de ferramentas soma servidores MCP e Ferramentas
- **WHEN** o agente exibido tem um servidor MCP em `mcpServers` e duas
  Ferramentas em `httpTools`, uma com três operações vinculadas e outra com uma
- **THEN** a aba de ferramentas exibe o contador `3`, e não a quantidade de
  tools nem de funções

#### Scenario: Só Ferramentas vinculadas
- **WHEN** o agente exibido tem `mcpServers` vazio e uma Ferramenta em
  `httpTools`
- **THEN** a aba de ferramentas exibe o contador `1`

#### Scenario: Agente sem `httpTools` na resposta
- **WHEN** a resposta do agente não traz a chave `httpTools`, e `mcpServers`
  tem um servidor
- **THEN** a aba de ferramentas exibe o contador `1`, sem erro

#### Scenario: Contador oculto quando o vínculo está vazio
- **WHEN** o agente exibido tem `mcpServers` e `httpTools` vazios,
  `knowledgeBases` vazio ou `delegatesTo` vazio
- **THEN** a interface não exibe contador junto do rótulo da aba
  correspondente

#### Scenario: A aba de insights nunca exibe contador
- **WHEN** o usuário acessa a página de detalhe de qualquer agente
- **THEN** **nenhum** contador aparece junto do rótulo da aba de insights,
  qualquer que seja a quantidade de vínculos ou de métricas do agente

#### Scenario: Aba ativa refletida na URL
- **WHEN** o usuário aciona a aba de ferramentas, a de conhecimento, a de
  delegações ou a de insights
- **THEN** a URL passa a identificar a aba ativa, e recarregar a página
  nesse endereço reabre a mesma aba

#### Scenario: Endereço sem identificação de aba abre a visão geral
- **WHEN** o usuário acessa a página de detalhe do agente sem nenhuma aba
  identificada na URL
- **THEN** a interface exibe a aba de visão geral, sem alterar o endereço

#### Scenario: Identificação de aba desconhecida abre a visão geral
- **WHEN** o usuário acessa a página de detalhe do agente com uma
  identificação de aba que não corresponde a nenhuma das cinco
- **THEN** a interface exibe a aba de visão geral, sem quebrar a página e
  sem exibir erro

#### Scenario: Conteúdo da aba inativa não está presente na página
- **WHEN** o usuário está em uma das abas do detalhe do agente
- **THEN** o conteúdo das outras abas não está presente na página, e
  passa a existir apenas quando a aba correspondente é acionada

#### Scenario: Trocar de aba preserva os demais parâmetros do endereço
- **WHEN** o endereço identifica uma aba e também outro parâmetro, e o usuário
  aciona outra aba
- **THEN** a identificação da aba passa a ser a nova, e o outro parâmetro
  **permanece** no endereço

#### Scenario: Voltar à visão geral remove só a identificação da aba
- **WHEN** o endereço identifica uma aba e também outro parâmetro, e o usuário
  aciona a visão geral
- **THEN** a identificação da aba sai do endereço, e o outro parâmetro
  **permanece**

### Requirement: Endereços A2A no detalhe do agente
O sistema SHALL exibir, na visão geral do detalhe do agente em
`apps/frontend`, os dois endereços públicos A2A do agente — o endpoint de
execução e o card de descoberta — cada um com uma ação de copiar, e o card de
descoberta também com uma ação de abri-lo.

Os endereços SHALL vir prontos da API. A interface SHALL NOT construí-los a
partir do endereço de onde a página foi servida.

Quando a resposta não trouxer os endereços, a interface SHALL informar que o
endereço público do servidor não está configurado, e SHALL NOT exibir endereço
vazio nem parcial.

Quando o agente estiver inativo, a interface SHALL avisar que ele continua
descobrível pelos endereços exibidos, mas rejeita as mensagens que receber —
duas condições que valem ao mesmo tempo e que o endereço visível, sozinho, não
comunica.

#### Scenario: Os dois endereços aparecem com ação de copiar
- **WHEN** o operador abre a visão geral de um agente cuja resposta traz os
  endereços
- **THEN** os endereços do endpoint de execução e do card de descoberta são
  exibidos, cada um com uma ação de copiar

#### Scenario: O card de descoberta pode ser aberto
- **WHEN** o operador visualiza o endereço do card de descoberta
- **THEN** há uma ação que o abre

#### Scenario: Agente inativo é avisado como descobrível mas indisponível
- **WHEN** o operador abre a visão geral de um agente desativado
- **THEN** os endereços continuam exibidos, acompanhados do aviso de que o
  agente segue descobrível mas rejeita as mensagens que receber

#### Scenario: Agente ativo não exibe o aviso
- **WHEN** o operador abre a visão geral de um agente ativo
- **THEN** os endereços são exibidos sem o aviso de indisponibilidade

#### Scenario: Sem endereços na resposta, a interface explica a ausência
- **WHEN** o operador abre a visão geral de um agente cuja resposta não traz os
  endereços
- **THEN** a interface informa que o endereço público do servidor não está
  configurado, sem exibir endereço vazio ou parcial

### Requirement: Indicador de modelo não habilitado na lista e no detalhe
O sistema SHALL considerar que um agente tem **modelo não habilitado** quando, ao mesmo tempo: `GET /providers` respondeu; o agente tem `provider` e `model` não nulos; o `provider` do agente está entre os `id` da resposta; e o `model` do agente não está, por igualdade exata, nos `models` desse provedor. A regra SHALL ser uma só para a lista, o detalhe e a edição.

Com o agente nessa condição, a listagem de agentes SHALL exibir, na coluna de estado e antes do indicador de estado, o selo "Modelo não habilitado", no padrão visual do "Precisa de reconfiguração"; o cabeçalho do detalhe SHALL exibir o mesmo selo; e o cartão "Modelo" da visão geral SHALL exibir o aviso "O modelo deste agente não está mais habilitado para o provedor. Ele recusa novas tarefas até um modelo habilitado ser escolhido em Editar."

O sistema SHALL NOT exibir o selo nem o aviso quando não sabe: com `GET /providers` em voo ou em falha, com o provedor do agente fora da resposta (provedor sem chave no ambiente), ou com `provider` ou `model` nulos (que é o "Precisa de reconfiguração"). A listagem e o detalhe SHALL NOT esperar `GET /providers` para exibir o resto da página.

#### Scenario: Selo na lista para o agente com modelo retirado
- **WHEN** `GET /providers` traz `anthropic` com os modelos `claude-haiku-4-5` e `claude-sonnet-5`, e a lista tem um agente `anthropic` / `claude-opus-5`
- **THEN** a linha desse agente mostra o selo "Modelo não habilitado" antes do selo "Ativo"

#### Scenario: Selo e aviso no detalhe
- **WHEN** o detalhe abre para um agente `anthropic` / `claude-opus-5`, e `GET /providers` traz `anthropic` sem `claude-opus-5`
- **THEN** o cabeçalho mostra o selo "Modelo não habilitado", e o cartão "Modelo" mostra o aviso

#### Scenario: Sem selo com o modelo habilitado
- **WHEN** o modelo do agente está nos `models` do provedor dele em `GET /providers`
- **THEN** a lista e o detalhe não mostram o selo nem o aviso

#### Scenario: NEGATIVO — sem selo enquanto GET /providers não respondeu
- **WHEN** `GET /providers` está em voo, e noutro caso respondeu com falha
- **THEN** a lista e o detalhe aparecem com os agentes, e nenhum selo "Modelo não habilitado" nem aviso é mostrado

#### Scenario: NEGATIVO — sem selo com o provedor fora de GET /providers
- **WHEN** o agente é `gemini` / `gemini-3.6-flash`, e `GET /providers` não traz `gemini`
- **THEN** a lista e o detalhe não mostram o selo nem o aviso

#### Scenario: NEGATIVO — os dois selos não convivem
- **WHEN** o agente tem `provider` e `model` nulos
- **THEN** a linha mostra "Precisa de reconfiguração" e não mostra "Modelo não habilitado"

### Requirement: Aviso de modelo retirado no formulário de edição
O formulário de edição SHALL exibir, no topo, o aviso "O modelo atual deste agente foi retirado da lista de habilitados. Escolha um modelo habilitado para salvar; enquanto isso, o agente recusa novas tarefas." quando o agente **gravado** tem modelo não habilitado, pela regra do requisito "Indicador de modelo não habilitado na lista e no detalhe". O aviso SHALL depender do agente gravado, e não do valor em edição. O modelo atual SHALL continuar como a opção informativa e não re-selecionável "<modelo> (indisponível)", e salvar sem trocá-lo SHALL continuar mostrando no campo o erro devolvido pelo servidor. O formulário de criação SHALL NOT exibir o aviso.

#### Scenario: Aviso e opção indisponível na edição
- **WHEN** a edição abre para um agente `anthropic` / `claude-opus-5`, e `GET /providers` traz `anthropic` sem `claude-opus-5`
- **THEN** o topo do formulário mostra o aviso, e o campo Modelo mostra `claude-opus-5 (indisponível)` selecionado e desabilitado entre as opções

#### Scenario: Salvar sem trocar o modelo
- **WHEN** o formulário é enviado com o modelo indisponível, e o servidor responde `400` com o erro "O modelo informado não está disponível para o provedor." no campo `model`
- **THEN** o campo Modelo mostra esse erro

#### Scenario: NEGATIVO — sem aviso com o modelo habilitado
- **WHEN** a edição abre para um agente cujo modelo está habilitado
- **THEN** o topo do formulário não tem o aviso

### Requirement: Opções de provedor e modelo refletem a curadoria sem recarregar
O painel SHALL NOT guardar `GET /providers` como dado que só muda com reinício: a consulta SHALL ser relida ao montar uma tela que a usa depois de ficar obsoleta, e SHALL ser invalidada quando um modelo é habilitado ou retirado pela curadoria (`llm-model-curation-ui`). O formulário de criação e o de edição, a listagem e o detalhe de agente SHALL ler a mesma consulta.

#### Scenario: Modelo habilitado aparece no formulário sem recarregar
- **WHEN** o Admin habilita um modelo na página "Modelos" e, na mesma aba, abre o formulário de novo agente
- **THEN** o modelo habilitado está entre as opções do provedor, sem recarregar a página

#### Scenario: Modelo retirado some do formulário sem recarregar
- **WHEN** o Admin retira um modelo na página "Modelos" e, na mesma aba, abre o formulário de novo agente
- **THEN** o modelo retirado não está entre as opções do provedor

#### Scenario: Tela montada de novo relê os provedores
- **WHEN** a lista de agentes é montada de novo depois que a consulta de provedores ficou obsoleta
- **THEN** `GET /providers` é chamado de novo


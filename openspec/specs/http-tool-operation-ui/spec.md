# http-tool-operation-ui Specification

## Purpose
As telas das operações da Ferramenta no `apps/frontend`: a tabela de endpoints do detalhe, o editor de endpoint
(cadastro e edição), o segredo gravado na edição, "O que o agente vê", "Testar" com o resultado e os desfechos, a
exclusão do endpoint e os acordos com a API (os desfechos do teste e o segredo mantido). A tela não recalcula o que a
API faz: a prévia, o teste e as validações são da API, sobre o rascunho do editor.

## Requirements
### Requirement: Tabela de endpoints no detalhe da Ferramenta
O detalhe da Ferramenta (`/http-tools/{id}`) SHALL ter o card "Endpoints", para os três papéis, a partir de `GET
/http-tools/{id}/operations`, com uma linha por operação, na ordem da API, e as colunas:

- o verbo;
- a função, em fonte monoespaçada, com link para `/http-tools/{id}/operations/{operationId}/edit` só para o Admin e
  o Operador; para o Leitor, texto;
- o path, em fonte monoespaçada;
- os parâmetros preenchidos pelo modelo, pelo nome;
- os valores fixos, como `nome=valor`, e o secreto como `nome=••••`, sem nenhum valor;
- "Confirmar com o contato" quando a operação pede confirmação, e nada quando não pede;
- os agentes que usam o endpoint, pelo nome, derivados de `GET /agents` (o agente que tem a operação em
  `httpTools[].operationIds`), ou "Nenhum"; com `GET /agents` em falha, `—`.

O card SHALL ter "Novo endpoint" só para o Admin e o Operador, que leva a `/http-tools/{id}/operations/new`. Sem
operação, SHALL mostrar "Nenhum endpoint cadastrado.". A falha de `GET /http-tools/{id}/operations` SHALL mostrar
"Não foi possível carregar os endpoints." sem impedir o resto do detalhe. O card SHALL NOT ter "Importar de
OpenAPI", nem habilitado nem desabilitado, nem fazer uma chamada por operação.

#### Scenario: Tabela carregada
- **WHEN** um Operador abre o detalhe de uma Ferramenta com a operação `GET /pedidos/{id}` (`buscar_pedido`, `id`
  do modelo, query fixa secreta `api_key`) vinculada ao agente "Atendimento", e a operação `POST /pedidos`
  (`criar_pedido`, com confirmação) sem agente
- **THEN** a primeira linha mostra `GET`, `buscar_pedido`, `/pedidos/{id}`, `id`, `api_key=••••` e "Atendimento", a
  segunda mostra `POST`, `criar_pedido`, "Confirmar com o contato" e "Nenhum", e o card tem "Novo endpoint"

#### Scenario: Segredo nunca na tabela
- **WHEN** a tabela mostra uma operação com um valor fixo secreto
- **THEN** a célula mostra `••••`, e o texto da página não tem nenhum valor do parâmetro

#### Scenario: Sem importação de OpenAPI
- **WHEN** um Admin abre o detalhe de uma Ferramenta
- **THEN** nenhum botão, link ou texto do card contém "OpenAPI"

#### Scenario: Leitor só lê
- **WHEN** um Leitor abre o detalhe de uma Ferramenta com uma operação
- **THEN** a linha aparece, a função é texto sem link, e não há "Novo endpoint"

#### Scenario: Falha das operações
- **WHEN** `GET /http-tools/{id}/operations` falha e `GET /http-tools/{id}` responde
- **THEN** o card mostra "Não foi possível carregar os endpoints.", e o quadro de configuração e o card de agentes
  aparecem

### Requirement: Editor de endpoint
O `apps/frontend` SHALL prover o editor de endpoint em `/http-tools/{id}/operations/new` (cadastro) e
`/http-tools/{id}/operations/{operationId}/edit` (edição, pré-preenchido a partir de `GET
/http-tools/{id}/operations/{operationId}`), para o Admin e o Operador, com o cabeçalho de detalhe que volta para a
Ferramenta (pelo nome dela) e o título "Novo endpoint" no cadastro e o nome da função na edição. As seções SHALL ser,
nesta ordem: "Requisição", "Função", "Parâmetros", "Body" (só com POST, PUT e PATCH) e "Efeitos e limites".

As ações do formulário SHALL ficar no fim, à esquerda, nesta ordem: "Cadastrar" ou "Salvar", e "Cancelar". As ações
do cabeçalho SHALL ficar à direita, nesta ordem: "O que o agente vê" (neutro), "Testar" (contorno azul) e, só na
edição, "Excluir" (contorno vermelho). "Cancelar" SHALL voltar ao detalhe da Ferramenta sem requisição. O envio SHALL
ser `POST /http-tools/{id}/operations` no cadastro e `PUT /http-tools/{id}/operations/{operationId}` na edição, com o
corpo do contrato da operação; com sucesso, a tela SHALL notificar e voltar ao detalhe da Ferramenta. Uma Ferramenta
inativa SHALL continuar editável, como na API.

#### Scenario: Ordem das ações
- **WHEN** o Operador abre a edição de um endpoint
- **THEN** o fim do formulário tem "Salvar" e "Cancelar", nesta ordem, à esquerda, e o cabeçalho tem "O que o agente
  vê", "Testar" e "Excluir", nesta ordem, à direita

#### Scenario: Cadastro sem Excluir
- **WHEN** o Admin abre o cadastro de endpoint
- **THEN** o cabeçalho tem "O que o agente vê" e "Testar", e não tem "Excluir"

#### Scenario: Cancelar
- **WHEN** o Operador aciona "Cancelar" com o formulário alterado
- **THEN** a tela vai para `/http-tools/{id}` sem nenhuma requisição

#### Scenario: Cadastro gravado
- **WHEN** o Operador preenche um `GET /pedidos/{id}` com `buscar_pedido`, a descrição e o parâmetro de path `id`, e
  aciona "Cadastrar"
- **THEN** a tela envia `POST /http-tools/{id}/operations` com esses campos e volta ao detalhe da Ferramenta

### Requirement: Requisição e função no editor
A seção "Requisição" SHALL ter o verbo (GET, POST, PUT e PATCH, e nenhum outro) e o path, em fonte monoespaçada. Para
cada `{x}` do path digitado, a tela SHALL mostrar uma etiqueta: "`{x}` declarado" quando há parâmetro de path `x` na
tabela, ou "`{x}` sem parâmetro" quando não há. As etiquetas SHALL ser só leitura do texto: a regra do path (os
caracteres, os segmentos, as chaves) é da API, e o erro de path SHALL ser o `400` em `path` da API, no campo.

A seção "Função" SHALL ter o nome da função, em fonte monoespaçada, com a ajuda "Letra ou _ no início; letras,
dígitos, _ e -; sem \"__\"; até 64 caracteres.", e a descrição para o modelo, obrigatória, com a ajuda "Diga do que
trata e do que não trata: é o que o modelo lê para decidir quando chamar.". Nenhum texto do editor SHALL afirmar que a
ausência do `DELETE` torna a Ferramenta segura.

#### Scenario: Variável declarada e variável sem parâmetro
- **WHEN** o path é `/lojas/{lojaId}/pedidos/{id}` e a tabela tem só o parâmetro de path `lojaId`
- **THEN** a tela mostra "`{lojaId}` declarado" e "`{id}` sem parâmetro"

#### Scenario: Path recusado pela API
- **WHEN** o Operador salva o path `/a/../b` e a API responde `400` em `path`
- **THEN** o campo do path mostra a mensagem da API, e a tela não navega

#### Scenario: Sem DELETE
- **WHEN** o Operador abre a lista de verbos
- **THEN** as opções são GET, POST, PUT e PATCH, e nenhum texto do editor contém "seguro" ou "segurança"

### Requirement: Parâmetros no editor
A seção "Parâmetros" SHALL ser uma tabela editável, com uma linha por parâmetro na ordem enviada à API, e em cada
linha: nome; onde (Path, Query, Header); tipo (String, Integer, Number, Boolean); quem preenche ("Modelo" ou "Fixo");
obrigatório; e, conforme quem preenche, a descrição para o modelo ou o valor fixo, com a opção "Secreto". O parâmetro
de path SHALL vir obrigatório e sem como desmarcar. Um parâmetro fixo SHALL ser enviado sem descrição, e um do modelo,
sem valor fixo nem `secret`. A linha SHALL ter remoção, e a tabela, "+ parâmetro".

O segredo gravado segue o requisito "Segredo gravado na edição". Os erros da API em `parameters[i].<campo>` SHALL
aparecer na célula do campo da linha `i`.

#### Scenario: Segredo renomeado
- **WHEN** o Operador renomeia o `api_key` secreto para `key`, salva sem valor, e a API responde `400` em
  `parameters[0].fixedValue`
- **THEN** a célula do valor fixo da primeira linha mostra a mensagem da API

#### Scenario: Path sempre obrigatório
- **WHEN** o Operador escolhe "Path" em "onde" numa linha
- **THEN** "obrigatório" fica marcado e desabilitado

### Requirement: Segredo gravado na edição
A tela SHALL nunca receber nem mostrar o valor de um parâmetro fixo secreto gravado: a API devolve esse parâmetro com
`secret: true` e `fixedValue: null`, e a tela SHALL mostrar o campo do valor vazio, em `type="password"` e sem botão de
mostrar, com a nota "Gravado · digite para trocar".

O `PUT` de operação (#343) expressa três intenções, e a tela SHALL mandar cada uma assim:

| intenção | o que a tela envia no parâmetro |
|---|---|
| manter o gravado | `source: Fixed`, `secret: true`, **sem** a chave `fixedValue`, com o mesmo `name` e a mesma `location` da linha gravada |
| trocar | `source: Fixed`, `secret: true`, `fixedValue` com o valor digitado |
| descartar | a linha removida, ou `source: Model`, ou `secret: false` com um valor em claro |

A linha de um secreto gravado SHALL ser enviada como "manter" enquanto continuar Fixo e Secreto e o campo estiver
vazio, inclusive quando o Operador digitou e apagou. A tela SHALL nunca enviar `fixedValue: ""` num parâmetro secreto.
A API não tem "secreto sem valor": descartar é deixar de ter o parâmetro fixo secreto.

Desmarcar "Secreto", trocar o parâmetro de "Fixo" para "Modelo" ou remover a linha de um secreto gravado descarta o
valor de propósito. Ao salvar, se alguma linha faz isso, a tela SHALL abrir, antes do `PUT`, o aviso "Descartar valor
secreto?", que lista cada parâmetro (nome e onde) e diz "O valor gravado será apagado ao salvar e não volta.", com os
botões "Voltar" e "Descartar e salvar". "Voltar" SHALL fechar o aviso sem enviar nada. Voltar a linha para Fixo e
Secreto, com o mesmo nome e lugar, antes de salvar, SHALL voltar a "manter", sem aviso.

#### Scenario: Segredo mantido ao editar só a descrição
- **WHEN** o Operador abre a edição de uma operação com a query fixa secreta `api_key`, muda só a descrição da função
  e salva
- **THEN** o `PUT` leva `api_key` com `source: Fixed`, `secret: true` e sem a chave `fixedValue`, nenhum aviso abre, e o
  corpo enviado é igual, chave a chave, ao fixture `features/http-tools/test/operationPutSecretKept.json` usado pelo acordo do `apps/api`

#### Scenario: O segredo mantido continua valendo na API
- **WHEN** o teste de acordo do `apps/api` grava uma operação com `api_key` secreto, faz o `PUT` com o corpo do fixture
  `operationPutSecretKept.json` e depois testa a operação salva pela rota de teste, contra um servidor local
- **THEN** o `PUT` responde `200`, a leitura da operação traz `api_key` com `secret: true` e `fixedValue: null`, e o
  pedido que chega ao servidor local leva o valor gravado na criação, sem que nenhuma resposta da API o contenha

#### Scenario: Digitado e apagado volta a manter
- **WHEN** o Operador digita no campo do `api_key` gravado, apaga tudo e salva
- **THEN** o `PUT` leva `api_key` sem a chave `fixedValue`

#### Scenario: Segredo trocado
- **WHEN** o Operador digita um valor novo no `api_key` secreto e salva
- **THEN** o `PUT` leva `api_key` com `secret: true` e o valor digitado, sem aviso

#### Scenario: Descartar pede aviso
- **WHEN** o Operador desmarca "Secreto" no `api_key` gravado, ou o troca para "Modelo", ou remove a linha, e clica
  em "Salvar"
- **THEN** o aviso "Descartar valor secreto?" abre listando `api_key` (Query), e nenhum `PUT` saiu

#### Scenario: Voltar no aviso
- **WHEN** o Operador clica em "Voltar" no aviso
- **THEN** o aviso fecha, nada é enviado e o formulário continua como estava

#### Scenario: Descartar e salvar
- **WHEN** o Operador troca o `api_key` gravado para "Modelo" e confirma "Descartar e salvar"
- **THEN** o `PUT` leva `api_key` com `source: Model`, sem `fixedValue` e sem `secret`

#### Scenario: Remarcar antes de salvar
- **WHEN** o Operador desmarca e remarca "Secreto" no `api_key` gravado, sem digitar, e salva
- **THEN** nenhum aviso abre e o `PUT` leva `api_key` como "manter"

#### Scenario: Segredo nunca exibido depois de gravado
- **WHEN** o Operador abre a edição de uma operação com um valor fixo secreto, abre "O que o agente vê" e "Testar"
- **THEN** o campo do valor está vazio com "Gravado · digite para trocar", e nenhuma tela mostra outro texto no lugar
  do valor além de `••••` ou `********`

### Requirement: Árvore do body no editor
A seção "Body" SHALL aparecer só com o verbo POST, PUT ou PATCH. Ela SHALL ser uma árvore editável de campos, cada um
com nome, tipo (string, integer, number, boolean, enum, object, array de objeto, array de string), obrigatório e
descrição, e as restrições do tipo: valores no enum, mínimo no integer e no number, tamanho máximo na string. Um
`object` e um array de objeto SHALL ter "+ campo dentro"; remover um campo SHALL remover os campos dentro dele. O
body SHALL ser enviado como JSON Schema do subconjunto da API (`type`, `description`, `properties`, `required`,
`items`, `enum`, `minimum`, `maxLength`; o enum como `string` com `enum`), com os campos na ordem da árvore, em todos
os níveis, e `required` na mesma ordem. A ordem da árvore SHALL ser a ordem lida da API na edição, inclusive com nomes
de campo que são números. Sem campo, o body SHALL NOT ser enviado. Com o verbo trocado para GET, a seção some e o body
SHALL NOT ser enviado. O `400` em `body` da API SHALL aparecer no alto da seção, com a mensagem da API (que cita o
caminho do campo).

#### Scenario: Ordem do body preservada da tela até a prévia
- **WHEN** o Operador monta um body com os campos `zeta`, `10`, `alfa` (um `object` com `b` e `a` dentro), nesta
  ordem, e abre "O que o agente vê"
- **THEN** o corpo de `POST /http-tools/{id}/operations/preview` tem as chaves nessa ordem em todos os níveis, e o
  JSON da função mostrado tem `properties.body` com as chaves na mesma ordem

#### Scenario: Ordem lida da API na edição
- **WHEN** a operação gravada tem o body com as chaves `zeta`, `10` e `alfa`, e o Operador abre a edição
- **THEN** a árvore mostra `zeta`, `10` e `alfa`, nesta ordem, e o `PUT` sem mudança no body as envia nessa ordem

#### Scenario: Remoção em cascata
- **WHEN** o Operador remove um `object` com dois campos dentro
- **THEN** a árvore perde os três, e o body enviado não tem nenhum deles

#### Scenario: GET sem body
- **WHEN** o Operador monta um body num POST e troca o verbo para GET
- **THEN** a seção "Body" some, e o corpo enviado não tem `body`

#### Scenario: Body recusado pela API
- **WHEN** a API responde `400` em `body` com a mensagem que cita `body.itens`
- **THEN** a seção "Body" mostra a mensagem da API

### Requirement: Efeitos e limites no editor
A seção "Efeitos e limites" SHALL ter a caixa "Incluir na descrição: pedir confirmação ao contato antes de chamar",
com a ajuda "O modelo pode ignorar; não é uma trava.", enviada em `askConfirmation`; "Timeout (segundos)" e "Limite
da resposta (caracteres)", opcionais, vazios por padrão, com o padrão da Ferramenta no texto de exemplo ("Padrão da
ferramenta: 15 s", "Padrão da ferramenta: 8.000") e as faixas na ajuda ("De 1 a 30 s.", "De 1.000 a 20.000."). Vazio
SHALL ser enviado como nulo, que a API lê como "vale o da Ferramenta". Nenhum texto SHALL apresentar a confirmação
como trava, nem as restrições do body como garantia de que o modelo as respeita.

#### Scenario: Limites vazios herdam
- **WHEN** o Operador salva com o timeout e o limite vazios numa Ferramenta de 20 s
- **THEN** o corpo enviado tem `timeoutSeconds` e `responseMaxCharacters` nulos, e o campo mostra "Padrão da
  ferramenta: 20 s"

#### Scenario: Limite fora da faixa
- **WHEN** o Operador salva o timeout 31 e a API responde `400` em `timeoutSeconds`
- **THEN** o campo do timeout mostra a mensagem da API

#### Scenario: Rótulo da confirmação
- **WHEN** o Operador abre o editor
- **THEN** a caixa diz "Incluir na descrição: pedir confirmação ao contato antes de chamar" com "O modelo pode
  ignorar; não é uma trava.", e nenhum texto do editor diz que a confirmação impede a chamada

### Requirement: Erros da API no editor
A tela SHALL barrar no cliente só o vazio do path, do nome e da descrição da função; toda outra regra SHALL ser da
API. Um `400` SHALL ir ao campo de mesmo nome (`method`, `path`, `functionName`, `functionDescription`,
`askConfirmation`, `timeoutSeconds`, `responseMaxCharacters`, `parameters[i].<campo>`, `body`), sem navegar, com o
aviso "Corrija os campos destacados." no fim do formulário; uma chave sem campo na tela SHALL aparecer nesse aviso,
com a mensagem. O `409` SHALL aparecer no aviso do formulário com o `title` da API. O `400` em `functionName` do
renomeio que colide num agente SHALL aparecer no campo do nome, com a mensagem da API, que lista os agentes afetados e
a Ferramenta de cada colisão. O `403` SHALL aparecer como o aviso da ação de `panel-roles`.

#### Scenario: Renomear com colisão mostra os agentes
- **WHEN** o Operador renomeia `buscar_cliente` para `criar_pedido` e a API responde `400` em `functionName` com "O
  nome criar_pedido já é de uma função de outra Ferramenta em agentes que usam esta operação: Atendimento (Pedidos),
  Vendas (Pedidos)."
- **THEN** o campo do nome mostra essa mensagem, com "Atendimento" e "Vendas", e a tela continua na edição com os
  valores digitados

#### Scenario: Nome repetido na Ferramenta
- **WHEN** a API responde `409` com o `title` "Esta Ferramenta já tem uma função com este nome."
- **THEN** o aviso do formulário mostra esse `title`, e a tela não navega

#### Scenario: Regra do nome é da API
- **WHEN** o Operador digita `buscar__pedido` e salva
- **THEN** a tela envia o pedido, e a mensagem do campo é a do `400` da API

### Requirement: Modal "O que o agente vê"
"O que o agente vê" SHALL enviar o rascunho do editor, no corpo do cadastro, a `POST
/http-tools/{id}/operations/preview`, no cadastro e na edição, antes de salvar, e abrir um modal grande com:

- o JSON da função (`function` da resposta), com as chaves na ordem da resposta, sem nenhuma transformação além da
  indentação;
- o resumo: quantos parâmetros o modelo preenche, quantos valores fixos, quantos campos no body (em todos os níveis),
  e o tamanho do JSON da função em caracteres;
- "Fica na ferramenta": o verbo e a URL de `request`, os valores fixos de `request.fixedValues` com o lugar (o
  secreto com o valor que a API manda, `********`), o timeout e o limite efetivos, e a credencial pelo rótulo do tipo
  de autenticação da Ferramenta, sem valor;
- a nota "O nome pode mudar no agente se colidir com uma tool de conhecimento ou de delegação. A função só chega ao
  agente com o endpoint vinculado, a Ferramenta ativa e o cadastro salvo aceito pela conferência da execução; se a
  conferência recusar, a função sai do agente e o motivo fica no log do worker."

A tela SHALL NOT montar a função nem a URL por conta própria. Um `400` da prévia SHALL NOT abrir o modal: os erros
SHALL ir aos campos do editor, como no salvar, com "Corrija os campos destacados. A prévia não foi gerada.".

#### Scenario: Rascunho na prévia igual ao que a API devolve
- **WHEN** o Operador abre "O que o agente vê" com um rascunho não salvo, e a API devolve uma `function`
- **THEN** o JSON mostrado é, chave a chave e na mesma ordem, o `function` da resposta, e o corpo do pedido é o
  rascunho do editor

#### Scenario: Secreto mascarado na prévia
- **WHEN** a prévia tem um valor fixo secreto
- **THEN** "Fica na ferramenta" mostra `********` para ele, e o JSON da função não tem o nome do parâmetro

#### Scenario: Prévia de rascunho inválido
- **WHEN** a API responde `400` em `path` à prévia
- **THEN** o modal não abre, e o campo do path mostra a mensagem da API

#### Scenario: Sem promessa de nome nem de presença no agente
- **WHEN** o modal abre
- **THEN** ele mostra a nota de que o nome pode mudar e de que a função depende do vínculo, da Ferramenta ativa e da
  conferência da execução, e nenhum texto afirma que a função "está" no agente

### Requirement: Modal "Testar"
"Testar" SHALL abrir um modal sobre o rascunho do editor, que primeiro pede a prévia do rascunho (como "O que o agente
vê") para montar o formulário de argumentos a partir de `function.parameters` da resposta. O modal SHALL oferecer os
argumentos em "Formulário" (um campo por propriedade, com os do body aninhados, na ordem da função) ou em "JSON"
(o objeto como o modelo mandaria). "Executar" SHALL enviar `POST /http-tools/{id}/operations/test` no cadastro, ou
`POST /http-tools/{id}/operations/{operationId}/test` na edição, com `operation` (o rascunho no corpo do cadastro),
`arguments` e `confirmSideEffects`, e nenhum outro campo.

Com POST, PUT ou PATCH, o modal SHALL mostrar o aviso "Este teste chama a API de verdade com o verbo X. Ela pode criar,
alterar ou apagar dados." e a caixa "Entendo que esta chamada cria ou altera dados de verdade", desmarcada a cada
abertura; sem a caixa marcada, "Executar" SHALL ficar desabilitado e nenhuma chamada à rota de teste SHALL ser feita.
`confirmSideEffects` SHALL ser `true` só com a caixa marcada. No GET, nem o aviso nem a caixa SHALL aparecer.

Um `400` com chaves em `operation.*` SHALL fechar o modal e levar os erros aos campos do editor, sem o prefixo; um
`400` em outra chave SHALL aparecer no modal, com a mensagem da API.

#### Scenario: POST sem a caixa não chama a rota de teste
- **WHEN** o Operador abre "Testar" num POST, preenche os argumentos e não marca a caixa
- **THEN** "Executar" está desabilitado, e nenhum `POST …/test` é feito

#### Scenario: POST com a caixa
- **WHEN** o Operador marca a caixa e aciona "Executar"
- **THEN** a tela envia o teste com `confirmSideEffects: true`, os argumentos e o rascunho, e sem nenhum campo de
  destino

#### Scenario: GET sem aviso
- **WHEN** o Operador abre "Testar" num GET
- **THEN** o modal não tem o aviso nem a caixa, e "Executar" está habilitado

#### Scenario: Teste da edição usa a operação salva
- **WHEN** o Operador testa, na edição, um rascunho com o segredo gravado não redigitado
- **THEN** a tela envia `POST /http-tools/{id}/operations/{operationId}/test` com o parâmetro secreto sem
  `fixedValue`

#### Scenario: Argumentos em JSON
- **WHEN** o Operador troca para "JSON", digita `{"id": "42"}` e executa
- **THEN** o corpo do teste tem `arguments` igual a `{"id": "42"}`

### Requirement: Resultado do teste
O resultado SHALL aparecer no modal, com:

- a faixa de status: o desfecho pelo título da tela, o status HTTP e a duração quando houver resposta, ou "Nenhuma
  requisição enviada" com `request` nulo;
- "Requisição enviada": o método, a URL, os headers e o body de `request`, como a API os manda (a credencial, o token
  e os segredos já como `********`);
- "Resposta da API": status, duração, tipo, tamanho (com "parcial" quando `sizeIsPartial`), o corpo de `response`, a
  marca de cortado com `bodyTruncated`, e "Corpo binário: não exibido." com `bodyIsBinary`;
- "O que volta para o modelo": o `modelText` exato, em bloco monoespaçado, ou "Nada volta ao modelo neste caso." com
  `modelText` nulo;
- a nota do desfecho, da lista da tela;
- com `InvalidArguments`, os `problems` (caminho e regra), e cada um junto do campo de argumento de mesmo caminho no
  formulário;
- com `SavedConfigurationInvalid`, a `message` da API.

A lista de desfechos da tela SHALL ter um título e uma nota para cada um dos onze membros de
`HttpToolOperationTestOutcome`:

| desfecho | título | nota |
|---|---|---|
| `Delivered` | Entregue ao modelo | O modelo recebe o status e o corpo da resposta. |
| `DeliveredTruncated` | Entregue, com corte | A resposta passou do limite: o modelo recebe o começo do corpo e o aviso de corte. |
| `NotJson` | Resposta não é JSON | Você vê o corpo; o modelo recebe só um texto fixo com o status, sem o corpo. |
| `Redirect` | Redirecionamento não seguido | A plataforma não segue redirecionamento. Você vê a resposta; o modelo recebe só um texto fixo. |
| `ServerError` | Erro do servidor da API | Você vê o corpo; o modelo recebe só o texto fixo de erro com o status, sem o corpo. |
| `InvalidArguments` | Argumentos inválidos | Nenhuma requisição foi feita. O modelo recebe a lista dos problemas. |
| `DestinationBlocked` | Destino recusado | A URL base salva aponta para um endereço que esta instalação não acessa. Nenhuma requisição saiu; o modelo recebe só um texto fixo. |
| `AuthenticationFailed` | Falha de autenticação | O token OAuth não foi obtido, e nada foi enviado à API, ou a API recusou o token (401 ou 403). O modelo recebe só um texto fixo. |
| `NetworkFailure` | Falha de rede | A API não respondeu. O modelo recebe só um texto fixo. |
| `Timeout` | Prazo esgotado | A chamada passou do timeout efetivo. O modelo recebe só um texto fixo. |
| `SavedConfigurationInvalid` | Configuração salva inutilizável | A Ferramenta salva não pode ser usada. Na execução, as funções dela saem do agente, e o modelo não recebe nada. |

Um desfecho fora da lista SHALL mostrar "Desfecho não reconhecido por esta tela.", o valor como rótulo técnico e as
três partes como vierem, e nunca a nota de outro desfecho. Uma falha da chamada (rede, `500`) SHALL mostrar "Não foi
possível executar o teste. Tente novamente.". O resultado SHALL indicar que não fica guardado, e SHALL deixar de
aparecer quando os argumentos ou a caixa mudarem.

#### Scenario: 5xx com corpo
- **WHEN** o teste devolve `ServerError`, `response.status` 500 com o corpo `{"erro": "interno"}` e o `modelText`
  fixo de erro
- **THEN** a tela mostra "Erro do servidor da API", 500, o corpo `{"erro": "interno"}` em "Resposta da API", o texto
  fixo em "O que volta para o modelo" e a nota de que o modelo não recebe o corpo

#### Scenario: Argumento inválido aponta o campo
- **WHEN** o teste devolve `InvalidArguments` com o problema `body.nome` "no máximo 10 caracteres" e `request` nulo
- **THEN** a faixa diz "Nenhuma requisição enviada", e o campo `body.nome` do formulário mostra "no máximo 10
  caracteres"

#### Scenario: Corpo binário
- **WHEN** o teste devolve `bodyIsBinary` verdadeiro e `body` nulo
- **THEN** "Resposta da API" mostra "Corpo binário: não exibido."

#### Scenario: Cada desfecho com a sua nota
- **WHEN** o teste devolve, um de cada vez, os onze desfechos
- **THEN** a tela mostra, para cada um, o título e a nota da tabela, e nunca os de outro

#### Scenario: Desfecho desconhecido
- **WHEN** o teste devolve o desfecho `PartiallyDelivered`
- **THEN** a tela mostra "Desfecho não reconhecido por esta tela." e `PartiallyDelivered`, e nenhuma nota da tabela

### Requirement: Acordo dos desfechos do teste com a API
O `apps/api` SHALL ter um teste que lê os arquivos reais do `apps/frontend` (a união `HttpToolOperationTestOutcome`
dos tipos das operações e as chaves do `Record` dos desfechos do resultado do teste) e compara com o texto que a
serialização de `HttpToolOperationTestOutcome` produz para cada membro, reprovando com os nomes que faltam ou sobram
em cada arquivo. O `scripts/selecionar-testes.py` SHALL selecionar esse teste quando um dos dois arquivos ou o enum
mudar (acréscimo A7).

#### Scenario: Desfecho novo só na API
- **WHEN** um membro é acrescentado a `HttpToolOperationTestOutcome` sem mudar a tela
- **THEN** o teste de acordo reprova com o nome do membro como ausente no frontend

#### Scenario: Seletor
- **WHEN** o plano do seletor é pedido para um diff que só muda o arquivo do `Record` dos desfechos
- **THEN** o plano inclui o filtro do teste de acordo

### Requirement: Acordo do segredo mantido com a API
O `apps/api` SHALL ter um teste que lê o fixture real `apps/frontend/src/features/http-tools/test/operationPutSecretKept.json` (o corpo que o editor
envia ao salvar uma operação com segredo gravado tendo mudado só a descrição), grava antes uma operação com o mesmo
parâmetro secreto, envia o fixture no `PUT` e confere que o segredo continua valendo pela rota de teste da operação
salva, contra um servidor local, sem que nenhuma resposta da API traga o valor. O `scripts/selecionar-testes.py` SHALL
selecionar esse teste quando o fixture, o handler da edição da operação ou a regra de "manter" mudarem (acréscimo A8).

#### Scenario: O fixture deixa de dizer "manter"
- **WHEN** o fixture passa a levar `fixedValue` no parâmetro secreto
- **THEN** o teste de acordo reprova (a tela deixou de expressar "manter")

#### Scenario: Seletor do acordo do segredo
- **WHEN** o plano do seletor é pedido para um diff que só muda o fixture
- **THEN** o plano inclui o filtro do teste de acordo do segredo

### Requirement: Exclusão de endpoint
"Excluir", no cabeçalho da edição, SHALL abrir o modal "Excluir endpoint" com o texto "A função `<nome>` deixa de
existir e sai de todos os agentes que a usam, junto com o vínculo. Não dá para desfazer.", os agentes vinculados pelo
nome ("Afeta N agentes: …", derivado de `GET /agents`) ou "Nenhum agente usa este endpoint.", com `GET /agents` em
falha "Não foi possível conferir os agentes que usam este endpoint.", e os botões "Cancelar" e "Excluir". Só o
"Excluir" do modal SHALL enviar `DELETE /http-tools/{id}/operations/{operationId}`; com `204`, a tela SHALL notificar
e voltar ao detalhe da Ferramenta; com falha, notificar o erro e continuar na edição; com `403`, o aviso da ação de
`panel-roles`. Nenhum texto SHALL apresentar a exclusão, ou a falta de `DELETE` entre os verbos, como o que torna a
Ferramenta segura.

#### Scenario: Excluir com agentes vinculados
- **WHEN** o Operador aciona "Excluir" num endpoint vinculado aos agentes "Atendimento" e "Vendas"
- **THEN** o modal mostra "Afeta 2 agentes: Atendimento, Vendas", e nenhuma requisição foi feita

#### Scenario: Confirmar a exclusão
- **WHEN** o Operador aciona "Excluir" no modal
- **THEN** a tela envia `DELETE /http-tools/{id}/operations/{operationId}`, notifica e vai para `/http-tools/{id}`

#### Scenario: Cancelar a exclusão
- **WHEN** o Operador aciona "Cancelar" no modal
- **THEN** o modal fecha, e nenhum `DELETE` é feito


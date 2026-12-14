# agent-http-tool-binding-ui Specification

## Purpose
A seção Ferramentas da aba Ferramentas do agente no `apps/frontend` (#349, fatia 8 da #340): o vínculo por função
com a caixa da Ferramenta como "marcar todas" e o estado intermediário, a busca das funções (as vinculadas ao abrir a
aba, as outras ao expandir ou marcar), a Ferramenta inativa, a colisão de nome entre Ferramentas vista antes do `PUT`,
a nota fixa do dedupe com MCP, conhecimento e delegação, e os papéis. A edição exclusiva entre as seções e a barra
única estão em `agent-mcp-binding-ui`; o contador da aba, em `agent-catalog-ui`; o vínculo gravado, em
`agent-http-tool-binding`.
## Requirements
### Requirement: Seção Ferramentas na aba Ferramentas do agente
O sistema SHALL exibir, em `apps/frontend`, na aba Ferramentas do detalhe do agente, abaixo da seção Servidores MCP
(`agent-mcp-binding-ui`), uma seção **Ferramentas** com uma linha por Ferramenta do catálogo (`GET /http-tools`), na
ordem em que a API a devolve, para os três papéis. Cada linha SHALL ter: a caixa da Ferramenta; o nome, como link para
o detalhe (`/http-tools/{id}`); a URL base; o selo "Inativa" quando `isActive` é falso; o resumo da seleção; e a ação
"Ver funções" / "Ocultar funções".

O resumo SHALL ser "Não vinculado" quando nenhuma função da Ferramenta está marcada no rascunho, e "N de M
selecionadas" quando há função marcada. `M` SHALL ser o `operationCount` da Ferramenta em `GET /http-tools` enquanto
as funções dela não foram lidas, e a quantidade de operações de `GET /http-tools/{id}/operations` depois de lidas. Se
as duas divergirem (operação criada ou excluída entre as duas leituras), a lista de funções SHALL valer, sem aviso de
erro. A marcação inicial SHALL ser
`httpTools[].operationIds` de `GET /agents/{id}`, com `httpTools` ausente lido como lista vazia.

A seção SHALL dizer, no topo, que um endpoint cadastrado depois numa Ferramenta não entra sozinho no agente e aparece
desmarcado (`agent-http-tool-binding`, "O vínculo é por operação, explícito").

A seção SHALL ter carregamento e erro próprios: enquanto `GET /http-tools` não responde, "Carregando Ferramentas…";
se falha, "Não foi possível carregar as Ferramentas." Nenhum dos dois SHALL esconder a seção Servidores MCP.

#### Scenario: Linhas da seção
- **WHEN** o usuário abre a aba Ferramentas e o catálogo tem as Ferramentas `A` (ativa) e `B` (inativa)
- **THEN** a seção Ferramentas tem duas linhas, na ordem do catálogo, cada uma com o nome como link para o detalhe e
  a URL base, e só a de `B` tem o selo "Inativa"

#### Scenario: Ferramenta vinculada
- **WHEN** o agente tem em `httpTools` a Ferramenta `A` com duas operações, `A` tem `operationCount: 3`, e a lista de
  operações de `A` ainda não chegou
- **THEN** a linha de `A` diz "2 de 3 selecionadas"

#### Scenario: A lista de funções vale sobre o `operationCount`
- **WHEN** a linha de `A` diz "2 de 3 selecionadas" pelo `operationCount`, e ao expandir a lista chega com quatro
  operações
- **THEN** a linha passa a "2 de 4 selecionadas", sem aviso de erro

#### Scenario: Ferramenta não vinculada
- **WHEN** a Ferramenta `B` não está em `httpTools` do agente
- **THEN** a linha de `B` diz "Não vinculado", e a caixa dela está desmarcada

#### Scenario: O aviso do endpoint novo
- **WHEN** o usuário abre a aba Ferramentas e o catálogo não está vazio
- **THEN** a seção diz que um endpoint cadastrado depois não entra sozinho no agente

#### Scenario: Catálogo de Ferramentas vazio
- **WHEN** `GET /http-tools` retorna uma lista vazia
- **THEN** a seção diz "Nenhuma Ferramenta cadastrada ainda.", sem caixas, e a seção Servidores MCP continua com as
  dela

#### Scenario: Falha do catálogo não esconde o MCP
- **WHEN** `GET /http-tools` falha e `GET /mcp-servers` responde
- **THEN** a seção Ferramentas diz "Não foi possível carregar as Ferramentas.", e a seção Servidores MCP exibe os
  servidores normalmente

### Requirement: Funções da Ferramenta
"Ver funções" SHALL abrir, na linha, a lista das operações da Ferramenta (`GET /http-tools/{id}/operations`, pelo
cliente da feature `http-tools`), na ordem da API, cada uma com o verbo HTTP, o nome da função e a descrição, e uma
caixa marcada quando a operação está no rascunho. "Ocultar funções" SHALL recolher sem descartar o resultado.

A lista SHALL ser buscada ao abrir a aba para as Ferramentas vinculadas no estado salvo do agente (para a colisão
antecipada ver a Ferramenta já vinculada sem que alguém a expanda), e, para as outras, só ao expandir a linha ou ao
acionar a caixa da Ferramenta. Abrir a aba SHALL NOT buscar as operações de Ferramenta não vinculada.

A caixa de cada função SHALL poder ser marcada e desmarcada independentemente, sem exigir marcar a Ferramenta antes:
marcar uma função de Ferramenta não vinculada a vincula.

Ferramenta com `operationCount` zero SHALL ter a caixa desabilitada e o resumo "Sem endpoints", e a lista expandida
SHALL dizer "Esta Ferramenta não tem endpoints." Falha ao buscar as operações SHALL mostrar, na linha, "Não foi
possível carregar as funções desta Ferramenta." e "Tentar novamente", sem afetar as outras linhas nem o rascunho.

#### Scenario: Ver funções
- **WHEN** o usuário aciona "Ver funções" numa Ferramenta com as operações `GET /pedidos/{id}` (`buscar_pedido`) e
  `POST /pedidos` (`criar_pedido`)
- **THEN** a linha mostra as duas, cada uma com o verbo, o nome e a descrição, e o botão passa a "Ocultar funções"

#### Scenario: Abrir a aba busca só as operações da Ferramenta vinculada
- **WHEN** o usuário abre a aba de um agente com `A` vinculada e `B` não vinculada, sem expandir nem marcar nada
- **THEN** a interface busca as operações de `A` e não busca as de `B`

#### Scenario: Recolher e reabrir não busca de novo
- **WHEN** o usuário oculta e reabre as funções de uma Ferramenta cujas operações já chegaram
- **THEN** a interface não envia outra chamada a `GET /http-tools/{id}/operations`

#### Scenario: Marcar uma função de Ferramenta não vinculada
- **WHEN** o usuário expande `B`, não vinculada, e marca uma das funções
- **THEN** a linha de `B` passa a "1 de N selecionadas", com `N` a quantidade de funções lidas, e o rascunho tem
  essa operação

#### Scenario: Ferramenta sem endpoint
- **WHEN** o catálogo tem uma Ferramenta com `operationCount: 0`
- **THEN** a caixa dela está desabilitada e o resumo diz "Sem endpoints"

#### Scenario: Falha ao buscar as funções
- **WHEN** `GET /http-tools/{id}/operations` falha para `A`
- **THEN** a linha de `A` mostra a falha e "Tentar novamente", que repete a busca só de `A`

### Requirement: A caixa da Ferramenta marca ou desmarca todas as funções
A caixa da Ferramenta SHALL refletir as funções marcadas: marcada quando todas estão, desmarcada quando nenhuma está,
e em estado intermediário quando só algumas estão. Acionar a caixa desmarcada ou intermediária SHALL marcar todas as
funções da Ferramenta; acionar a caixa marcada SHALL desmarcar todas, e a Ferramenta passa a "Não vinculado". Não
existe Ferramenta vinculada com zero funções (`agent-http-tool-binding`).

Quando as operações ainda não foram lidas, acionar a caixa desmarcada SHALL expandir a linha, buscar as operações e
marcar todas quando chegarem; se a busca falhar, nenhuma função SHALL ser marcada, e a falha aparece na linha.

#### Scenario: Marcar todas
- **WHEN** o usuário aciona a caixa desmarcada de `B`, com três operações
- **THEN** as três funções ficam marcadas, a caixa fica marcada, e o resumo diz "3 de 3 selecionadas"

#### Scenario: Desmarcar todas
- **WHEN** o usuário aciona a caixa marcada de `A`
- **THEN** nenhuma função de `A` fica marcada, a caixa fica desmarcada, e o resumo diz "Não vinculado"

#### Scenario: Estado intermediário
- **WHEN** duas das três funções de `A` estão marcadas
- **THEN** a caixa de `A` está em estado intermediário, e acioná-la marca as três

#### Scenario: Marcar antes de as funções chegarem
- **WHEN** o usuário aciona a caixa de `B`, cujas operações ainda não foram buscadas
- **THEN** a linha expande, a interface busca as operações de `B`, e todas ficam marcadas quando a resposta chega

### Requirement: Salvar as Ferramentas do agente
Salvar a seção Ferramentas SHALL enviar `PUT /agents/{id}/http-tools` com `{ "operationIds": [...] }`, com todas as
operações marcadas no rascunho, inclusive a lista vazia quando nada está marcado, e SHALL NOT enviar
`PUT /agents/{id}/mcp-servers`. O salvamento segue a barra única e a edição exclusiva de `agent-mcp-binding-ui`
("Barra de alterações não salvas no vínculo"), com os textos: "Alterações não salvas nas Ferramentas deste agente",
"Salvar vínculo", "Salvando as Ferramentas…", e no aviso ao sair, "As alterações nas Ferramentas deste agente serão
descartadas."

No sucesso, a interface SHALL tomar o agente devolvido como vínculo salvo, notificar "Ferramentas salvas" e
permanecer na aba. O `400` SHALL aparecer num aviso da seção com o título "Nenhuma alteração foi salva" e cada
mensagem de `errors.operationIds` da API, sem notificação genérica, com o rascunho e a trava intactos. Outra falha
SHALL usar a notificação de falha do painel, com o rascunho intacto.

#### Scenario: Salvar marca e desmarca
- **WHEN** o usuário marca as duas funções de `B` e desmarca uma de `A`, e salva
- **THEN** a interface envia `PUT /agents/{id}/http-tools` com as operações que ficaram marcadas, notifica, a barra
  some e os resumos refletem o agente devolvido

#### Scenario: Salvar sem nenhuma função
- **WHEN** o usuário desmarca todas as funções de todas as Ferramentas e salva
- **THEN** a interface envia `{ "operationIds": [] }`

#### Scenario: Recusa da API
- **WHEN** o `PUT` responde `400` com duas mensagens em `errors.operationIds`
- **THEN** a seção mostra "Nenhuma alteração foi salva" e as duas mensagens, sem notificação genérica, e o rascunho
  continua como estava

### Requirement: Colisão entre Ferramentas antecipada e recusada
A interface SHALL apontar, antes de salvar, toda colisão que ela consegue ver: duas ou mais funções marcadas no
rascunho, de Ferramentas diferentes, com o mesmo `functionName`, comparado com sensibilidade a caixa, como a API
compara. Ferramenta inativa SHALL contar. A seção SHALL mostrar um aviso por nome repetido, nomeando a função e as
Ferramentas, e cada função em colisão SHALL ter um indicador na sua linha. Enquanto houver colisão vista, "Salvar vínculo" SHALL ficar desabilitado.

A interface SHALL NOT tentar ver colisão que dependa do que ela não tem: funções de Ferramenta cujas operações não
foram lidas (Ferramenta não vinculada no estado salvo e nunca expandida nem marcada pela caixa), ou nomes que
mudaram depois da leitura. Como as funções das Ferramentas já vinculadas são lidas ao abrir a aba, a colisão é
antecipada sempre que um dos dois lados já está vinculado. Para esses casos, a recusa é o `400` da API (requisito "Salvar as
Ferramentas do agente").

#### Scenario: Duas funções com o mesmo nome
- **WHEN** o usuário marca `criar_pedido` de `A` e `criar_pedido` de `B`
- **THEN** a seção avisa que `criar_pedido` está marcada em `A` e em `B`, as duas funções têm o indicador, e
  "Salvar vínculo" fica desabilitado

#### Scenario: Colisão com a Ferramenta já vinculada, sem expandi-la
- **WHEN** a Ferramenta `A` está vinculada com a função `criar_pedido`, e o usuário aciona a caixa da Ferramenta `B`,
  que também tem `criar_pedido`, sem expandir `A`
- **THEN** a seção avisa que `criar_pedido` está marcada em `A` e em `B`, e "Salvar vínculo" fica desabilitado antes
  de qualquer `PUT`

#### Scenario: Desmarcar uma das duas libera
- **WHEN** o usuário desmarca uma das duas `criar_pedido`
- **THEN** o aviso some e "Salvar vínculo" volta a ficar habilitado

#### Scenario: Caixa diferente não é colisão
- **WHEN** o usuário marca `criar_pedido` de `A` e `Criar_pedido` de `B`
- **THEN** a seção não avisa colisão

#### Scenario: Ferramenta inativa conta
- **WHEN** o usuário marca `criar_pedido` de `A`, ativa, e de `B`, inativa
- **THEN** a seção avisa a colisão

#### Scenario: Colisão que a tela não viu
- **WHEN** o usuário salva um rascunho sem colisão vista, e a API responde `400` porque uma das funções foi
  renomeada depois da leitura
- **THEN** a seção mostra a mensagem da API no aviso de recusa

### Requirement: Colisão com MCP, conhecimento ou delegação não é recusa
A seção SHALL trazer uma nota fixa de que, se o nome de uma função coincidir com o de uma tool de servidor MCP, de
conhecimento ou de delegação do agente, a função chega ao modelo com outro nome e as outras tools mantêm o seu
(`agent-tool-namespace`, precedência). A interface SHALL NOT calcular essa colisão, SHALL NOT afirmar o nome final da
função, que a API não expõe, e SHALL NOT bloquear o salvamento por ela.

#### Scenario: A nota está na seção
- **WHEN** o usuário abre a aba Ferramentas e o catálogo de Ferramentas não está vazio
- **THEN** a seção traz a nota de que a função pode chegar ao modelo com outro nome

#### Scenario: Função com o nome de uma tool MCP vinculada
- **WHEN** o agente tem o servidor MCP com a tool `consultar_estoque` permitida, e o usuário marca a função
  `consultar_estoque` de uma Ferramenta
- **THEN** a seção não avisa colisão, não mostra nome com sufixo, e "Salvar vínculo" continua habilitado

### Requirement: Ferramenta inativa no vínculo
A Ferramenta inativa SHALL continuar com as caixas habilitadas para quem pode editar: o vínculo é aceito e
preservado (`agent-http-tool-binding`). Com pelo menos uma função marcada, a linha SHALL mostrar o aviso
"Ferramenta inativa: o vínculo continua gravado, mas as funções marcadas aqui não são oferecidas ao agente enquanto
ela estiver inativa." A interface SHALL NOT afirmar, para uma Ferramenta ativa, que as funções marcadas são
oferecidas ao agente: a execução tem outros motivos para tirar uma função (`http-tool-execution`), que a aba não vê.

#### Scenario: Inativa e vinculada
- **WHEN** a Ferramenta `B`, inativa, tem uma função marcada
- **THEN** a linha de `B` mostra o aviso de Ferramenta inativa

#### Scenario: Inativa e não vinculada
- **WHEN** a Ferramenta `B`, inativa, não tem função marcada
- **THEN** a linha mostra o selo "Inativa" e não mostra o aviso, e a caixa está habilitada

#### Scenario: Ativa e vinculada
- **WHEN** a Ferramenta `A`, ativa, tem funções marcadas
- **THEN** a linha não diz que as funções estão sendo oferecidas ao agente

### Requirement: Papéis na seção Ferramentas
A seção SHALL seguir os papéis do vínculo com MCP (`panel-roles`; `PUT /agents/{id}/http-tools` é de Admin e
Operador). O Leitor SHALL ver as linhas, as caixas marcadas como o vínculo lido e desabilitadas, "Ver funções", as
funções e o link do nome, e SHALL NOT ver a barra de alterações nem "Salvar vínculo". "Nova ferramenta", no estado vazio da
seção, SHALL aparecer só para o Admin, com link para `/http-tools/new` (V2).

#### Scenario: Leitor
- **WHEN** a sessão de um Leitor abre a aba Ferramentas de um agente com uma função de `A` vinculada
- **THEN** a caixa de `A` e a da função estão marcadas e desabilitadas, e não há barra nem "Salvar vínculo"

#### Scenario: Operador edita
- **WHEN** a sessão de um Operador abre a aba Ferramentas
- **THEN** as caixas da seção Ferramentas estão habilitadas

#### Scenario: "Nova ferramenta" só para o Admin
- **WHEN** o catálogo de Ferramentas está vazio
- **THEN** o Admin vê "Nova ferramenta", e o Operador e o Leitor não


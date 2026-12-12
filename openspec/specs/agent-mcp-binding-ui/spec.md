# agent-mcp-binding-ui Specification

## Purpose

TBD - defined by change frontend-agente-vinculo-mcp-tools. Update Purpose after archive.
## Requirements
### Requirement: Aba Ferramentas no detalhe do agente

O sistema SHALL prover, em `apps/frontend`, uma aba **Ferramentas** dentro
da página de detalhe do agente com duas seções, nesta ordem: **Servidores
MCP** e **Ferramentas** (`agent-http-tool-binding-ui`). Cada seção SHALL ter
o seu título e o seu estado vazio. O carregamento e a falha do catálogo de
Ferramentas SHALL NOT esconder a seção Servidores MCP. O carregamento e a
falha do catálogo de servidores MCP continuam valendo para a aba inteira,
como antes da seção Ferramentas existir.

A seção Servidores MCP SHALL listar todos os servidores MCP do catálogo
(`GET /mcp-servers`), permitir selecionar quais estão vinculados ao agente
e, para cada servidor selecionado, escolher quais tools desse servidor o
agente pode usar, enviando o resultado via `PUT /agents/{id}/mcp-servers`.
A seção SHALL exibir um resumo com a quantidade de servidores vinculados e
de tools permitidas, e, para cada servidor, a quantidade de tools
selecionadas em relação ao total descoberto. Não SHALL existir página
própria para essa gestão.

O comportamento da seção Servidores MCP SHALL ser o de antes da seção
Ferramentas existir, salvo a edição exclusiva entre as seções (requisito
"Barra de alterações não salvas no vínculo"): textos, controles, descoberta,
avisos e salvamento não mudam.

#### Scenario: Aba carregada com sucesso
- **WHEN** o usuário abre a aba Ferramentas no detalhe de um agente
  existente e o catálogo de servidores MCP não está vazio
- **THEN** a interface exibe, na seção Servidores MCP, a lista de todos os
  servidores MCP cadastrados, cada um com um controle para selecioná-lo, e um
  resumo com a quantidade de servidores vinculados e de tools permitidas

#### Scenario: As duas seções, na ordem
- **WHEN** o usuário abre a aba Ferramentas de um agente
- **THEN** a interface exibe a seção "Servidores MCP" e, abaixo dela, a seção
  "Ferramentas", cada uma com o seu título

#### Scenario: Catálogo de servidores MCP vazio
- **WHEN** o usuário abre a aba Ferramentas e `GET /mcp-servers` retorna
  uma lista vazia
- **THEN** a seção Servidores MCP indica que não há nenhum servidor MCP
  cadastrado e oferece uma ação para cadastrar um servidor, sem exibir a
  lista de seleção de servidores nem permitir o submit do vínculo MCP, e a
  seção Ferramentas continua exibida

#### Scenario: Agente inexistente
- **WHEN** o usuário acessa o detalhe de um `id` que não corresponde a
  nenhum agente cadastrado (`GET /agents/{id}` responde 404)
- **THEN** a interface exibe um estado de "agente não encontrado", sem
  quebrar a navegação do restante da aplicação

#### Scenario: Indicador distingue servidor MCP inativo na lista de seleção
- **WHEN** a lista de servidores MCP disponíveis para seleção inclui um
  servidor com `isActive: false`
- **THEN** a interface exibe, na linha desse servidor, um indicador
  visual de que ele está inativo, mas mantém o controle de seleção
  habilitado

#### Scenario: Servidor vinculado e inativo explica a consequência
- **WHEN** um servidor com `isActive: false` está selecionado como parte
  do vínculo do agente
- **THEN** a interface exibe, junto desse servidor, um aviso de que as
  tools marcadas nele não estão sendo oferecidas ao agente enquanto o
  servidor permanecer inativo

#### Scenario: Contador de tools selecionadas por servidor
- **WHEN** um servidor está selecionado e suas tools já foram descobertas
- **THEN** a interface exibe, na linha desse servidor, quantas tools estão
  marcadas em relação ao total de tools que o servidor oferece

#### Scenario: Servidor não vinculado é identificado como tal
- **WHEN** um servidor do catálogo não faz parte do vínculo do agente
- **THEN** a interface indica, na linha desse servidor, que ele não está
  vinculado, em vez de exibir uma contagem de tools

### Requirement: Pré-seleção de servidores e tools a partir do vínculo atual

O sistema SHALL pré-selecionar, ao abrir a aba Ferramentas, os servidores
MCP presentes em `agent.mcpServers` (retornado por `GET /agents/{id}`),
cada um com o `allowedTools` atual como seleção inicial de tools.

#### Scenario: Servidores já vinculados aparecem pré-selecionados
- **WHEN** o usuário abre a aba Ferramentas de um agente cujo `mcpServers`
  já inclui um ou mais servidores
- **THEN** a interface exibe cada um desses servidores com o controle
  de seleção já marcado, sem exigir nenhuma ação do usuário

#### Scenario: Servidores não vinculados aparecem desmarcados
- **WHEN** o usuário abre a aba Ferramentas de um agente e o catálogo de
  servidores MCP inclui servidores ausentes de `agent.mcpServers`
- **THEN** a interface exibe esses servidores com o controle de seleção
  desmarcado

#### Scenario: Tools permitidas aparecem pré-marcadas ao expandir um servidor vinculado
- **WHEN** o usuário expande um servidor já vinculado (cujo
  `allowedTools` não é vazio) e a descoberta de tools desse servidor
  retorna com sucesso
- **THEN** a interface exibe, marcadas, exatamente as tools que constam
  em `allowedTools` e também na lista retornada pela descoberta

#### Scenario: Tool permitida que o servidor não oferece mais não aparece marcada
- **WHEN** o usuário expande um servidor vinculado cujo `allowedTools`
  inclui uma tool que a descoberta ao vivo (`GET /mcp-servers/{id}/tools`)
  não retorna mais na lista de tools do servidor
- **THEN** a interface não exibe essa tool como marcada (ela deixa de
  fazer parte da seleção), sem exibir erro para esse caso

### Requirement: Descoberta lazy de tools por servidor

O sistema SHALL disparar a busca de tools de um servidor MCP
(`GET /mcp-servers/{id}/tools`) somente quando esse servidor é
selecionado ou expandido na interface — nunca para todos os servidores
do catálogo de uma vez ao abrir a aba. Selecionar um servidor SHALL, no
mesmo gesto, incluí-lo no vínculo, expandir sua área de tools e disparar
a descoberta quando ainda não houver resultado disponível.

#### Scenario: Abrir a aba não dispara busca de tools de nenhum servidor
- **WHEN** o usuário abre a aba Ferramentas e ainda não expandiu nem
  selecionou nenhum servidor
- **THEN** a interface não envia nenhuma chamada a
  `GET /mcp-servers/{id}/tools`

#### Scenario: Selecionar um servidor vincula, expande e busca suas tools
- **WHEN** o usuário marca o controle de seleção de um servidor MCP ainda
  não vinculado, pela primeira vez
- **THEN** a interface passa a considerá-lo parte do vínculo, exibe sua
  área de tools expandida, envia `GET /mcp-servers/{id}/tools` para esse
  servidor e mostra um indicador de carregamento até a resposta chegar

#### Scenario: Expandir um servidor sem selecioná-lo também busca suas tools
- **WHEN** o usuário expande a área de tools de um servidor que não está
  selecionado, pela primeira vez
- **THEN** a interface envia `GET /mcp-servers/{id}/tools` para esse
  servidor e exibe as tools encontradas em estado desabilitado, sem
  incluir o servidor no vínculo

#### Scenario: Recolher e reabrir um servidor não repete a busca desnecessariamente
- **WHEN** o usuário recolhe um servidor cujas tools já foram
  descobertas com sucesso e o expande novamente
- **THEN** a interface reutiliza o resultado já obtido, sem exigir uma
  nova chamada a `GET /mcp-servers/{id}/tools`

### Requirement: Seleção e desseleção de servidores e tools individuais

O usuário SHALL poder selecionar e desselecionar cada servidor MCP
independentemente, e, para um servidor selecionado cujas tools já foram
descobertas, marcar e desmarcar cada tool individualmente.

#### Scenario: Selecionar um servidor
- **WHEN** o usuário marca o controle de seleção de um servidor MCP
  ainda não selecionado
- **THEN** a interface passa a considerá-lo parte do vínculo a ser
  salvo, com `allowedTools` inicialmente vazio até que o usuário marque
  alguma tool

#### Scenario: Desselecionar um servidor remove seu vínculo do envio
- **WHEN** o usuário desmarca o controle de seleção de um servidor MCP
  previamente selecionado
- **THEN** a interface deixa de considerá-lo parte do vínculo a ser
  salvo, independentemente de quais tools estavam marcadas para ele

#### Scenario: Marcar e desmarcar uma tool individual
- **WHEN** o usuário, com um servidor selecionado e suas tools já
  descobertas, marca ou desmarca uma tool específica
- **THEN** a interface atualiza o `allowedTools` desse servidor para
  refletir exatamente as tools marcadas, sem afetar a seleção de
  nenhum outro servidor

### Requirement: Submit do vínculo via PUT /agents/{id}/mcp-servers

Ao acionar a ação de salvar, a interface SHALL enviar
`PUT /agents/{id}/mcp-servers` com `{ mcpServers: [...] }`, contendo um
item `{ mcpServerId, allowedTools }` para cada servidor selecionado —
nunca omitindo o campo `mcpServers` nem enviando-o como `null`. Em caso de
sucesso, a interface SHALL exibir uma notificação de sucesso, descartar o
rascunho e **manter o usuário na aba Ferramentas**, refletindo o vínculo
salvo, sem navegar para outra tela.

#### Scenario: Submit com um ou mais servidores selecionados
- **WHEN** o usuário aciona a ação de salvar com um ou mais servidores
  selecionados, cada um com seu `allowedTools`
- **THEN** a interface envia `PUT /agents/{id}/mcp-servers` com
  `mcpServers` contendo um item por servidor selecionado e o
  `allowedTools` correspondente, exibe uma notificação de sucesso e
  permanece na aba Ferramentas do agente

#### Scenario: Submit sem nenhum servidor selecionado remove todos os vínculos
- **WHEN** o usuário aciona a ação de salvar sem nenhum servidor
  selecionado (incluindo o caso de um agente que já tinha servidores
  vinculados e todos foram desmarcados)
- **THEN** a interface envia `PUT /agents/{id}/mcp-servers` com
  `mcpServers: []`, exibe uma notificação de sucesso e permanece na aba
  Ferramentas do agente

#### Scenario: Progresso da validação exibido sem contagem por servidor
- **WHEN** o submit do vínculo está em andamento
- **THEN** a interface exibe um indicador de que as tools estão sendo
  validadas nos servidores MCP, sem afirmar em qual servidor a validação
  está, e mantém a ação de salvar inerte até a resposta chegar

### Requirement: Tratamento do erro atômico de validação (502)

O sistema SHALL exibir, quando `PUT /agents/{id}/mcp-servers` responde
`502` (falha de handshake de validação contra um dos servidores do
payload), uma mensagem que identifica qual servidor MCP falhou a
validação e o motivo, deixando claro que nenhum vínculo foi salvo, sem
navegar para outra página e sem limpar a seleção já feita pelo usuário.

#### Scenario: Falha de handshake identifica o servidor e preserva a seleção
- **WHEN** o usuário confirma o vínculo e a API responde `502` com um
  `ProblemDetails` identificando um `McpServerId` e o motivo da falha
- **THEN** a interface exibe uma mensagem citando esse servidor e o
  motivo, indica que nada foi salvo, e mantém intacta a seleção de
  todos os servidores e tools que o usuário já tinha marcado — inclusive
  a dos servidores que não causaram o problema

#### Scenario: Usuário pode corrigir e tentar novamente após falha de handshake
- **WHEN** o usuário, após ver o erro de handshake de um servidor
  específico, desmarca esse servidor (ou o mantém e tenta novamente) e
  confirma outra vez
- **THEN** a interface envia um novo `PUT /agents/{id}/mcp-servers`
  refletindo o estado atual da seleção, sem exigir que a página seja
  recarregada

### Requirement: Falha na descoberta de tools de um servidor específico não bloqueia sua seleção

O sistema SHALL permitir, quando `GET /mcp-servers/{id}/tools` responde
com `success: false` (falha de conexão durante a descoberta, distinta do
erro de submit), que o usuário selecione esse servidor mesmo assim, com
`allowedTools` vazio, e SHALL oferecer uma ação para tentar buscar as
tools novamente, sem bloquear a seleção dos demais servidores.

#### Scenario: Falha de descoberta exibe o motivo e uma ação de tentar novamente
- **WHEN** o usuário expande um servidor e `GET /mcp-servers/{id}/tools`
  responde `200` com `success: false`
- **THEN** a interface exibe o motivo da falha (`message`) e uma ação
  "Tentar novamente" para esse servidor, em vez da lista de tools

#### Scenario: Servidor com falha de descoberta pode ser selecionado com allowedTools vazio
- **WHEN** o usuário seleciona um servidor cuja descoberta de tools
  falhou
- **THEN** a interface o inclui no vínculo a ser salvo com
  `allowedTools: []`, sem impedir a seleção nem exigir que a descoberta
  tenha sucesso primeiro

#### Scenario: Tentar novamente refaz a busca sem afetar outros servidores
- **WHEN** o usuário aciona "Tentar novamente" na descoberta de tools de
  um servidor cuja busca anterior falhou
- **THEN** a interface envia novamente `GET /mcp-servers/{id}/tools`
  para esse servidor, sem alterar a seleção nem o estado de nenhum
  outro servidor

#### Scenario: Descoberta bem-sucedida após retry libera a seleção de tools
- **WHEN** o retry de descoberta de tools de um servidor responde com
  `success: true`
- **THEN** a interface exibe a lista de tools desse servidor disponível
  para seleção, substituindo a mensagem de falha anterior

### Requirement: Aviso de servidor vinculado sem nenhuma tool

O sistema SHALL sinalizar, na aba Ferramentas, todo servidor MCP que está
vinculado ao agente com `allowedTools` vazio, tanto na linha do servidor
quanto em um aviso no topo da aba que nomeia os servidores nessa
situação, deixando explícito que nenhuma ferramenta desse servidor será
oferecida ao modelo em runtime.

#### Scenario: Servidor vinculado sem nenhuma tool marcada é sinalizado
- **WHEN** um servidor está selecionado como parte do vínculo e nenhuma
  das suas tools está marcada
- **THEN** a interface exibe um indicador visual na linha desse servidor e
  um aviso no topo da aba nomeando-o, explicando que nenhuma ferramenta
  dele será oferecida ao modelo

#### Scenario: Vários servidores vinculados sem tools são nomeados juntos
- **WHEN** mais de um servidor está selecionado sem nenhuma tool marcada
- **THEN** o aviso no topo da aba nomeia todos eles

#### Scenario: Nenhum aviso quando todo servidor vinculado tem ao menos uma tool
- **WHEN** todos os servidores selecionados têm ao menos uma tool marcada
- **THEN** a interface não exibe o aviso de vínculo sem tools, nem no topo
  da aba nem em nenhuma linha

#### Scenario: Servidor não vinculado sem tools marcadas não gera aviso
- **WHEN** um servidor não está selecionado e, portanto, não tem tools
  marcadas
- **THEN** a interface não o trata como vínculo sem tools nem o nomeia no
  aviso

### Requirement: Barra de alterações não salvas no vínculo

O sistema SHALL exibir, na aba Ferramentas, **uma** barra fixa de
alterações não salvas, somente enquanto o rascunho de uma das duas seções
diferir do vínculo salvo do agente, com uma ação para descartar as
alterações e uma ação para salvá-las. A comparação SHALL ser feita sobre o
conjunto de servidores e tools, ou de funções de Ferramenta, independentemente
da ordem em que foram marcados.

**Edição exclusiva (decisão V5 da #340).** Enquanto uma seção tiver alteração
não salva, os controles de seleção da outra SHALL ficar desabilitados, com
uma nota que diz qual seção está em edição e que é preciso salvar ou
descartar para editar a outra. Expandir e recolher a lista de tools ou de
funções da seção travada SHALL continuar possível. A barra SHALL exibir os
textos da seção em edição, e salvar SHALL enviar só o `PUT` dessa seção:
`PUT /agents/{id}/mcp-servers` para Servidores MCP, `PUT
/agents/{id}/http-tools` para Ferramentas. Um salvamento SHALL NOT enviar os
dois, de modo que não existe salvamento parcial entre as seções. Descartar
SHALL devolver ao vínculo salvo só a seção em edição.

Os textos da barra para a seção Servidores MCP SHALL ser os de antes da seção
Ferramentas existir.

#### Scenario: Sem alterações, a barra não aparece
- **WHEN** o usuário abre a aba Ferramentas e não altera nada
- **THEN** a interface não exibe a barra de alterações não salvas, e as
  duas seções estão editáveis para quem pode editar

#### Scenario: Alterar a seleção faz a barra aparecer
- **WHEN** o usuário marca ou desmarca um servidor, ou marca ou desmarca
  uma tool, deixando o rascunho diferente do vínculo salvo
- **THEN** a interface exibe a barra de alterações não salvas, com uma
  ação para descartar e uma ação para salvar

#### Scenario: Desfazer manualmente as alterações faz a barra sumir
- **WHEN** o usuário altera a seleção e depois a devolve, por ações
  próprias, exatamente ao conjunto salvo do agente
- **THEN** a interface deixa de exibir a barra de alterações não salvas,
  mesmo que a ordem em que as tools foram marcadas seja diferente da
  original, e a outra seção volta a ficar editável

#### Scenario: Descartar devolve o rascunho ao vínculo salvo
- **WHEN** o usuário aciona a ação de descartar na barra de alterações
  não salvas
- **THEN** a interface restaura a seleção de servidores e tools para o
  vínculo salvo do agente, sem enviar nenhuma requisição a
  `PUT /agents/{id}/mcp-servers`, e a barra deixa de ser exibida

#### Scenario: Alterar os Servidores MCP trava as Ferramentas
- **WHEN** o usuário marca um servidor MCP, deixando a seção Servidores MCP
  com alteração não salva
- **THEN** as caixas da seção Ferramentas ficam desabilitadas, a nota diz
  que os Servidores MCP estão em edição, e "Ver funções" continua disponível

#### Scenario: Alterar as Ferramentas trava os Servidores MCP
- **WHEN** o usuário marca uma função de Ferramenta, deixando a seção
  Ferramentas com alteração não salva
- **THEN** as caixas da seção Servidores MCP ficam desabilitadas, a nota diz
  que as Ferramentas estão em edição, e "Ver tools" continua disponível

#### Scenario: Salvar envia só o PUT da seção em edição
- **WHEN** o usuário altera a seção Ferramentas e salva
- **THEN** a interface envia `PUT /agents/{id}/http-tools` e nenhuma
  requisição a `PUT /agents/{id}/mcp-servers`, e, no sucesso, a barra some e
  as duas seções voltam a ficar editáveis

#### Scenario: Falha ao salvar mantém a trava
- **WHEN** o `PUT` da seção em edição é recusado
- **THEN** o rascunho dessa seção continua intacto, a barra continua, e a
  outra seção continua travada até salvar ou descartar

### Requirement: Aviso ao sair com alterações não salvas no vínculo

O sistema SHALL avisar o usuário antes de descartar um rascunho de vínculo
não salvo, de qualquer uma das duas seções da aba Ferramentas, quando ele
tenta trocar de aba, sair da página de detalhe do agente ou fechar a janela,
oferecendo a opção de permanecer editando. A mensagem SHALL nomear o vínculo
da seção em edição; para Servidores MCP, SHALL ser a de antes da seção
Ferramentas existir.

#### Scenario: Trocar de aba com alterações não salvas pede confirmação
- **WHEN** o usuário tem alterações não salvas na aba Ferramentas e
  aciona outra aba do detalhe do agente
- **THEN** a interface exibe um pedido de confirmação antes de trocar de
  aba, informando que as alterações serão descartadas

#### Scenario: Alteração nas Ferramentas também pede confirmação
- **WHEN** o usuário tem alterações não salvas só na seção Ferramentas e
  aciona outra aba do detalhe do agente
- **THEN** a interface exibe o pedido de confirmação, nomeando as
  Ferramentas do agente

#### Scenario: Cancelar a confirmação mantém o rascunho e a aba
- **WHEN** o usuário, no pedido de confirmação, escolhe continuar editando
- **THEN** a interface permanece na aba Ferramentas com o rascunho
  intacto, e a URL continua apontando para essa aba

#### Scenario: Confirmar a saída descarta o rascunho
- **WHEN** o usuário, no pedido de confirmação, escolhe sair mesmo assim
- **THEN** a interface navega para o destino pretendido e o rascunho é
  descartado

#### Scenario: Sair da página de detalhe com alterações não salvas pede confirmação
- **WHEN** o usuário tem alterações não salvas na aba Ferramentas e
  aciona um link que leva para fora da página de detalhe do agente
- **THEN** a interface exibe o mesmo pedido de confirmação antes de sair

#### Scenario: Sem alterações, a navegação não é interrompida
- **WHEN** o usuário não tem alterações não salvas e troca de aba ou sai
  da página
- **THEN** a interface navega diretamente, sem exibir nenhum pedido de
  confirmação

### Requirement: Redirecionamento da rota antiga de gestão do vínculo

O sistema SHALL redirecionar acessos a `/agents/{id}/mcp-servers` para a
aba Ferramentas do detalhe desse agente, de forma que links salvos
anteriormente continuem funcionando, sem renderizar nenhuma página de
gestão separada.

#### Scenario: Acesso à rota antiga leva à aba Ferramentas
- **WHEN** o usuário acessa `/agents/{id}/mcp-servers`
- **THEN** a interface o leva para a página de detalhe desse agente com a
  aba Ferramentas ativa, sem exibir nenhuma página de gestão do vínculo
  separada


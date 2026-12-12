## MODIFIED Requirements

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

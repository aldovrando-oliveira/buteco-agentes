## ADDED Requirements

### Requirement: Edição da operação recusa o renomeio que colide num agente
`PUT /http-tools/{id}/operations/{operationId}` SHALL recusar com `400` em `functionName`, sem gravar
nada, o `functionName` novo que colida, em algum agente que tem a operação vinculada, com a função de
outra Ferramenta vinculada a ele. A regra, a comparação e a mensagem são as de
`agent-http-tool-binding` ("Renomear função vinculada que passaria a colidir é recusado"). A criação
de operação SHALL NOT conferir colisão: operação nova não tem vínculo.

#### Scenario: Renomeio recusado mantém a operação
- **WHEN** alguém renomeia uma operação vinculada para o nome de função de outra Ferramenta do mesmo
  agente
- **THEN** a resposta é `400` em `functionName`, e `GET` da operação devolve o nome antigo

#### Scenario: Criar operação com nome de outra Ferramenta do agente
- **WHEN** alguém cria em `A` a operação `criar_pedido`, e um agente tem vinculadas operações de `A` e
  `criar_pedido` de `B`
- **THEN** a criação responde `201`, e o agente não ganha a operação nova

## MODIFIED Requirements

### Requirement: Exclusão real da operação
`DELETE /http-tools/{id}/operations/{operationId}` SHALL apagar a operação e responder `204`,
liberando o verbo e path e o nome da função para outra operação. A execução de operações (#345)
SHALL registrar a chamada pelo nome da função e pela Ferramenta, e SHALL NOT registrá-la por
referência ao id da operação, que é a condição da exclusão real. A exclusão SHALL apagar, pela FK em
`Cascade`, os vínculos de todos os agentes com a operação (`agent-http-tool-binding`), sem recusa por
haver agente vinculado e sem mexer nos outros vínculos desses agentes.

#### Scenario: Excluir libera o nome
- **WHEN** alguém exclui uma operação e cria outra com o mesmo verbo, path e nome de função
- **THEN** a exclusão responde `204` e a criação, `201`

#### Scenario: Excluir operação inexistente
- **WHEN** alguém exclui uma operação que não existe
- **THEN** a resposta é `404`

#### Scenario: Excluir operação vinculada
- **WHEN** alguém exclui uma operação vinculada a um agente
- **THEN** a resposta é `204`, e o agente perde só o vínculo com ela

## ADDED Requirements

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

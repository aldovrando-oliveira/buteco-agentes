# llm-model-curation-ui Specification

## Purpose
TBD - created by archiving change telas-curadoria-modelos. Update Purpose after archive.
## Requirements
### Requirement: Página Modelos com a lista curada por provedor
O painel SHALL ter a página "Modelos" em `/models`, só para o Admin (`panel-roles`), com o texto de abertura "Os modelos que cada provedor oferece aos agentes desta instalação. Um agente só pode usar um modelo habilitado aqui." A página SHALL ler `GET /providers/models` e mostrar um cartão por provedor, na ordem da resposta, com:

- o nome do provedor (`openai` → "OpenAI", `anthropic` → "Anthropic", `gemini` → "Gemini"; um id desconhecido aparece como o próprio id);
- o selo "Chave configurada" com `configured: true`, ou "Sem chave no ambiente" com `configured: false`;
- a tabela "Modelo habilitado / Agentes que usam / Ações", com os modelos na ordem da resposta e a contagem `agentCount` como "Nenhum", "1 agente" ou "N agentes" (o zero é contagem medida e pode ser exibido);
- sem modelo habilitado, "Nenhum modelo habilitado para este provedor. Ele aparece no formulário de agente, mas sem modelo para escolher." com `configured: true`, e só "Nenhum modelo habilitado para este provedor." com `configured: false`.

Abaixo dos cartões, a página SHALL mostrar "Retirar um modelo não altera os agentes que o usam: eles continuam cadastrados e passam a recusar novas tarefas até serem editados para um modelo habilitado. Tarefas já em execução terminam normalmente."

Durante a carga, a página SHALL mostrar "Carregando os modelos…". Na falha da carga, SHALL mostrar "Não foi possível carregar os modelos agora. Os agentes continuam funcionando com a lista que já estava habilitada." com "Tentar de novo", que relê a lista. O `403` da carga SHALL mostrar a tela de acesso negado. A página SHALL NOT reordenar provedores nem modelos.

#### Scenario: Um cartão por provedor, na ordem do servidor
- **WHEN** `GET /providers/models` traz OpenAI e Anthropic com chave e Gemini sem chave
- **THEN** a página mostra os três cartões nessa ordem, com "Chave configurada" nos dois primeiros e "Sem chave no ambiente" no Gemini

#### Scenario: Contagem medida de agentes
- **WHEN** um modelo tem `agentCount: 0`, outro `1` e outro `6`
- **THEN** a coluna "Agentes que usam" mostra "Nenhum", "1 agente" e "6 agentes"

#### Scenario: Provedor com chave e sem modelo
- **WHEN** a Anthropic vem com `configured: true` e `models: []`
- **THEN** o cartão mostra "Nenhum modelo habilitado para este provedor. Ele aparece no formulário de agente, mas sem modelo para escolher."

#### Scenario: Provedor sem chave e sem modelo
- **WHEN** o Gemini vem com `configured: false` e `models: []`
- **THEN** o cartão mostra "Nenhum modelo habilitado para este provedor." e não mostra "Ele aparece no formulário de agente"

#### Scenario: Ordem do servidor preservada
- **WHEN** `GET /providers/models` traz os modelos da OpenAI numa ordem que não é a alfabética
- **THEN** a tabela mostra os modelos na ordem da resposta

#### Scenario: Carga e falha da carga
- **WHEN** `GET /providers/models` está em voo, e depois responde `500`
- **THEN** a página mostra "Carregando os modelos…", e depois o aviso de falha com "Tentar de novo", que chama `GET /providers/models` de novo

#### Scenario: 403 na carga
- **WHEN** `GET /providers/models` responde `403` (Admin rebaixado com o token antigo)
- **THEN** a página mostra "Você não tem acesso a esta página."

### Requirement: Opções do fornecedor num painel dentro do cartão
Num cartão com `configured: true`, o botão "Habilitar modelo" SHALL abrir, dentro do cartão, o painel "Modelos que <o provedor> lista para a chave deste ambiente" ("a OpenAI", "a Anthropic", "o Gemini"; com id desconhecido, "Modelos que o fornecedor lista para a chave deste ambiente"), que consulta `GET /providers/{provider}/vendor-models` ao abrir. Um painel SHALL ficar aberto por vez, e "Fechar" SHALL fechá-lo. Reabrir o painel SHALL consultar o fornecedor de novo.

Durante a consulta, o painel SHALL mostrar "Consultando o fornecedor… Pode levar até 30 segundos." Com a lista, o painel SHALL mostrar:

- o texto do critério escolhido pelo valor de `filter`: `"none"` → "A OpenAI não informa o tipo de cada modelo. A lista traz tudo o que a chave alcança, inclusive modelos de embedding, imagem e áudio, que não servem para agentes."; `"lifecycle-active"` → "Só os modelos que a Anthropic mantém ativos. Os descontinuados não são oferecidos para habilitar."; `"supports-generate-content"` → "Só os modelos que o Gemini declara aceitar geração de conteúdo. Isso não garante que o modelo converse: alguns geram imagem ou áudio."; com outro valor, nenhum texto de critério;
- o campo "Buscar modelo", que filtra no cliente por parte do `id` ou do `displayName`, sem diferenciar caixa nem acento; sem resultado, "Nenhum modelo da lista do fornecedor combina com a busca.";
- cada item com o `id` e, quando houver, o `displayName`, e o selo "Habilitado" se o `id` está entre os modelos daquele provedor na lista curada lida por último (`GET /providers/models`), ou o botão "Habilitar" (nome acessível "Habilitar <id>") se não está;
- a nota "Um modelo habilitado que o fornecedor deixou de listar não aparece aqui. Ele continua na lista de habilitados até ser retirado."

Com `200` e `models: []`, o painel SHALL mostrar "O fornecedor respondeu e não listou nenhum modelo para a chave deste ambiente. Isso acontece com gateways compatíveis que não publicam a lista de modelos. Sem a lista, não há modelo novo para habilitar; os já habilitados continuam valendo.", e SHALL NOT apresentar isso como erro nem como busca sem resultado.

#### Scenario: Abrir o painel consulta o fornecedor
- **WHEN** o Admin clica em "Habilitar modelo" no cartão da OpenAI
- **THEN** o painel "Modelos que a OpenAI lista para a chave deste ambiente" aparece dentro do cartão, com "Consultando o fornecedor… Pode levar até 30 segundos." até a resposta de `GET /providers/openai/vendor-models`

#### Scenario: Texto do critério pelo valor de filter
- **WHEN** a resposta das opções traz `"filter":"lifecycle-active"`, e noutro caso `"none"` e `"supports-generate-content"`
- **THEN** o painel mostra o texto do critério correspondente a cada valor, independentemente do provedor do cartão

#### Scenario: NEGATIVO — critério desconhecido não usa o texto de outro valor
- **WHEN** a resposta das opções traz `"filter":"family-chat"`
- **THEN** a lista aparece sem nenhum dos três textos de critério

#### Scenario: Busca por id e por nome
- **WHEN** as opções trazem `claude-opus-5-5` com o nome "Claude Opus 5.5" e `claude-haiku-4-5` com "Claude Haiku 4.5", e o Admin digita "opus"
- **THEN** só `claude-opus-5-5` aparece; com "zzz", aparece "Nenhum modelo da lista do fornecedor combina com a busca."

#### Scenario: Habilitado vem da lista curada
- **WHEN** as opções trazem `gpt-5.6-sol` com `enabled: false`, e a lista curada lida por último tem `gpt-5.6-sol` na OpenAI
- **THEN** o item `gpt-5.6-sol` mostra "Habilitado" e não tem o botão "Habilitar"

#### Scenario: Fornecedor que lista vazio
- **WHEN** `GET /providers/openai/vendor-models` responde `200` com `models: []`
- **THEN** o painel mostra o texto do fornecedor que não listou nenhum modelo, sem "Tentar de novo", sem `role="alert"` e sem "Nenhum modelo da lista do fornecedor combina com a busca."

#### Scenario: Reabrir consulta de novo
- **WHEN** o Admin fecha o painel e o abre outra vez
- **THEN** `GET /providers/{provider}/vendor-models` é chamado de novo

### Requirement: Falha do fornecedor escolhida por code e vendorStatus, sem esconder a lista habilitada
A falha da consulta de opções SHALL ser apresentada no painel pelo `code` e pelo `vendorStatus` do `ProblemDetails`, e SHALL NOT ser escolhida nem complementada pelo `detail` ou pelo `title`:

| resposta | texto |
|---|---|
| `503` `vendor-unavailable` | "O fornecedor não respondeu. Não é possível habilitar modelo novo agora. Os modelos já habilitados continuam valendo e podem ser retirados." |
| `502` `vendor-error`, `vendorStatus` `401` ou `403` | "O fornecedor recusou a consulta. Confira a chave deste provedor no ambiente do servidor." |
| `502` `vendor-error`, `vendorStatus` `404` | "O fornecedor não publica a lista de modelos neste endereço. Sem a lista, não há modelo novo para habilitar." |
| `502` `vendor-error`, outro `vendorStatus` numérico N | "O fornecedor respondeu com erro (resposta N). Não é possível habilitar modelo novo agora." |
| `502` `vendor-error` com `vendorStatus: null`, e qualquer outra falha não listada nesta tabela nem nos requisitos de habilitar | "O fornecedor respondeu de um jeito que o painel não reconhece. Não é possível habilitar modelo novo agora." |

Os textos de `502` e o genérico SHALL terminar com "Os modelos já habilitados continuam valendo e podem ser retirados." Toda falha SHALL vir com "Tentar de novo", que consulta o fornecedor de novo. Em toda falha, a tabela de modelos habilitados do cartão SHALL continuar visível, e "Retirar" SHALL continuar funcionando.

#### Scenario: Chave recusada pelo fornecedor
- **WHEN** a consulta de opções responde `502` com `code` `vendor-error` e `vendorStatus` `401`, e noutro caso `403`
- **THEN** o painel mostra "O fornecedor recusou a consulta. Confira a chave deste provedor no ambiente do servidor." e "Tentar de novo"

#### Scenario: Fornecedor sem a rota de listagem
- **WHEN** a consulta de opções responde `502` com `vendorStatus` `404`
- **THEN** o painel mostra "O fornecedor não publica a lista de modelos neste endereço…"

#### Scenario: Outro status, com o número do campo
- **WHEN** a consulta de opções responde `502` com `vendorStatus` `500`
- **THEN** o painel mostra "O fornecedor respondeu com erro (resposta 500)…"

#### Scenario: Resposta fora do contrato
- **WHEN** a consulta de opções responde `502` com `vendorStatus: null`
- **THEN** o painel mostra "O fornecedor respondeu de um jeito que o painel não reconhece…"

#### Scenario: Fornecedor que não responde
- **WHEN** a consulta de opções responde `503` com `code` `vendor-unavailable`
- **THEN** o painel mostra "O fornecedor não respondeu…" e "Tentar de novo"

#### Scenario: NEGATIVO — o detail não muda o texto
- **WHEN** duas respostas `502` com `vendorStatus` `401` trazem `detail` diferentes
- **THEN** o painel mostra o mesmo texto nas duas, e nenhum dos dois `detail` aparece na tela

#### Scenario: A lista habilitada continua com o fornecedor em falha
- **WHEN** a consulta de opções falha em qualquer dos casos da tabela
- **THEN** a tabela de modelos habilitados do cartão continua visível, e retirar um modelo dela chega a `DELETE /providers/{provider}/models`

### Requirement: Habilitar um modelo listado
"Habilitar" SHALL enviar `POST /providers/{provider}/models` com `{ "model": "<id>" }`, e os outros botões "Habilitar" do painel SHALL ficar desabilitados enquanto o pedido está em voo. Com `201` ou `200`, a página SHALL reler `GET /providers/models`, invalidar `GET /providers`, mostrar no cartão a faixa "<id> habilitado. Já pode ser escolhido no formulário de agente." e mostrar a tabela na ordem da resposta relida, sem reordenar.

As falhas do `POST` SHALL ser tratadas assim:

- `422` `model-not-listed`: reler as opções do fornecedor e mostrar "O fornecedor deixou de listar o modelo escolhido. Nada foi habilitado, e a lista abaixo foi atualizada.", junto do estado que a releitura der;
- `409` `provider-not-configured`: reler `GET /providers/models`; o cartão passa ao estado sem chave e o painel fecha;
- `403`: o aviso de ação recusada pelo papel, no painel;
- as falhas do fornecedor (`503`, `502`): os textos do requisito "Falha do fornecedor escolhida por code e vendorStatus, sem esconder a lista habilitada".

#### Scenario: Habilitar com sucesso relê e mostra a ordem do servidor
- **WHEN** o Admin habilita `gpt-4o`, o `POST` responde `201`, e a releitura traz os modelos da OpenAI numa ordem que não é a alfabética
- **THEN** o cartão mostra "gpt-4o habilitado. Já pode ser escolhido no formulário de agente.", a tabela mostra a ordem da releitura, e o item `gpt-4o` do painel passa a "Habilitado"

#### Scenario: Habilitar invalida as opções do formulário de agente
- **WHEN** o `POST` responde `201`
- **THEN** a consulta de `GET /providers` é invalidada

#### Scenario: Modelo que o fornecedor deixou de listar
- **WHEN** o `POST` responde `422` com `code` `model-not-listed`
- **THEN** as opções são relidas, o painel mostra "O fornecedor deixou de listar o modelo escolhido. Nada foi habilitado, e a lista abaixo foi atualizada.", e a lista curada não é relida como se algo tivesse sido gravado

#### Scenario: A chave saiu com a página aberta
- **WHEN** o `POST` responde `409` com `code` `provider-not-configured`, e a releitura traz o provedor com `configured: false`
- **THEN** o cartão mostra "Sem chave no ambiente", o aviso de chave ausente, "Habilitar modelo" desabilitado, e o painel fechado

#### Scenario: Admin rebaixado ao habilitar
- **WHEN** o `POST` responde `403`
- **THEN** o painel mostra "Você não tem permissão para esta ação.", e nada é relido

### Requirement: Retirar com confirmação na própria linha
"Retirar" (nome acessível "Retirar <id>") SHALL pôr a linha em confirmação, sem senha, com "Retirar modelo" e "Cancelar" no lugar do botão; uma linha por vez fica em confirmação, e "Cancelar" a devolve ao normal. A confirmação SHALL mostrar, abaixo do id e pela contagem `agentCount` lida por último:

- com `configured: true` e agentes: "N agentes usam este modelo e passam a recusar novas tarefas até serem editados para um modelo habilitado." (com 1: "1 agente usa este modelo e passa a recusar novas tarefas até ser editado para um modelo habilitado.");
- com `configured: true` e `agentCount: 0`: "Nenhum agente usa este modelo. Ele deixa de aparecer no formulário de agente.";
- com `configured: false` e agentes: "N agentes usam este modelo. Eles já recusam tarefas pela falta da chave e, sem o modelo habilitado, continuarão recusando quando a chave voltar, até serem editados." (com 1: "1 agente usa este modelo. Ele já recusa tarefas pela falta da chave e, sem o modelo habilitado, continuará recusando quando a chave voltar, até ser editado.");
- com `configured: false` e `agentCount: 0`: "Nenhum agente usa este modelo."

"Retirar modelo" SHALL enviar `DELETE /providers/{provider}/models?model=<id>` com o id codificado para URL. Com `204`, a página SHALL reler `GET /providers/models`, invalidar `GET /providers` e mostrar no cartão "<id> retirado. N agentes passam a recusar novas tarefas." (com 1: "1 agente passa…") quando `configured: true` e havia agentes, e "<id> retirado." nos outros casos. Com `404` `model-not-enabled` (outra pessoa retirou antes), a página SHALL tratar como concluído, reler, e mostrar "<id> retirado.", sem contagem. Com `403`, SHALL mostrar o aviso de ação recusada pelo papel na linha, sem reler. Retirar SHALL funcionar com o provedor sem chave e com o fornecedor em falha.

#### Scenario: Confirmação com agentes
- **WHEN** o Admin clica em "Retirar claude-opus-5" num provedor com chave, com `agentCount: 4`
- **THEN** a linha mostra "4 agentes usam este modelo e passam a recusar novas tarefas até serem editados para um modelo habilitado.", "Retirar modelo" e "Cancelar", e nenhuma chamada `DELETE` é feita

#### Scenario: Confirmação sem agentes
- **WHEN** o Admin pede para retirar um modelo com `agentCount: 0` num provedor com chave
- **THEN** a linha mostra "Nenhum agente usa este modelo. Ele deixa de aparecer no formulário de agente."

#### Scenario: Confirmação com o provedor sem chave
- **WHEN** o Admin pede para retirar um modelo do Gemini, com `configured: false`, e `agentCount: 1`
- **THEN** a linha mostra "1 agente usa este modelo. Ele já recusa tarefas pela falta da chave…", e não mostra "passa a recusar" nem "deixa de aparecer no formulário de agente"

#### Scenario: Cancelar
- **WHEN** o Admin clica em "Cancelar" na linha em confirmação
- **THEN** a linha volta a mostrar "Retirar", e nenhuma chamada `DELETE` é feita

#### Scenario: Retirar confirmado
- **WHEN** o Admin confirma a retirada de `claude-opus-5` com `agentCount: 4`, e o `DELETE` responde `204`
- **THEN** a lista curada é relida, `GET /providers` é invalidada, e o cartão mostra "claude-opus-5 retirado. 4 agentes passam a recusar novas tarefas."

#### Scenario: Id com barra
- **WHEN** o Admin confirma a retirada do modelo `org/modelo-x`
- **THEN** a chamada é `DELETE /providers/openai/models?model=org%2Fmodelo-x`

#### Scenario: Outra pessoa retirou antes
- **WHEN** o `DELETE` responde `404` com `code` `model-not-enabled`
- **THEN** a lista curada é relida e o cartão mostra "<id> retirado.", sem contagem de agentes

#### Scenario: Retirar com o painel aberto devolve o Habilitar
- **WHEN** o painel da OpenAI está aberto com `gpt-5.6-luna` como "Habilitado", e o Admin retira `gpt-5.6-luna` na tabela
- **THEN** depois da releitura, o item do painel mostra o botão "Habilitar", sem nova chamada a `GET /providers/openai/vendor-models`

#### Scenario: Admin rebaixado ao retirar
- **WHEN** o `DELETE` responde `403`
- **THEN** a linha mostra "Você não tem permissão para esta ação.", e o modelo continua na tabela

### Requirement: Provedor sem chave na curadoria
Num cartão com `configured: false`, a página SHALL mostrar o aviso "A chave deste provedor não está no ambiente do servidor, e por isso os agentes dele já recusam tarefas. Você pode retirar modelos, mas não habilitar.", o botão "Habilitar modelo" desabilitado, e "Retirar" disponível em cada modelo. O painel de opções SHALL NOT abrir nesse cartão, e nenhuma consulta ao fornecedor SHALL ser feita para ele.

#### Scenario: Gemini sem chave
- **WHEN** o Gemini vem com `configured: false` e um modelo habilitado
- **THEN** o cartão mostra o aviso de chave ausente, "Habilitar modelo" desabilitado, o modelo com "Retirar", e nenhuma chamada a `GET /providers/gemini/vendor-models` é feita


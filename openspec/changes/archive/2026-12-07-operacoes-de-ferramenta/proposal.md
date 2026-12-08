**Issue:** #343

## Why

Uma Ferramenta sem operações não dá nada ao modelo. A #342 (`587c785`, PR #360) criou o catálogo
`HttpTool`; esta é a fatia 2 da #340: as **operações** da Ferramenta (na tela, "Endpoint"; para o
modelo, "Função") no `apps/api`, e a definição, num lugar só, de como cada operação vira a função
que o modelo recebe. A execução (#345) e o teste (#346) dependem das duas coisas.

## What Changes

- **Entidade `HttpToolOperation`** (`apps/api`), tabela `http_tool_operations` com migração, FK
  para `http_tools` em `Restrict`: verbo (`GET`, `POST`, `PUT` ou `PATCH`), path relativo, nome e
  descrição da função, opção de pedir confirmação ao contato, timeout e limite da resposta
  opcionais (sem valor, valem os da Ferramenta), parâmetros em `jsonb` e body em `json`, que preserva a ordem dos campos (D6 da #340, com a divergência do tipo do body no design), índices
  únicos `(HttpToolId, Method, PathTemplate)` e `(HttpToolId, FunctionName)`.
- **Rotas** sob `/http-tools/{id}/operations`: criar, listar, detalhar, editar e **excluir**
  (exclusão real, pela releitura do V8 que a #342 deixou como herança), e a prévia "O que o agente
  vê" da operação salva e do rascunho em edição.
- **Validação**:
  - path relativo que não troca o host (R1);
  - nome da função com o conjunto de caracteres e o tamanho do `ToolNameSanitizer`, sem `__`
    (V3; os prefixos `search_` e `delegate_to_` continuam permitidos, decisão do dono na #343);
  - consistência entre os `{x}` do path e os parâmetros de path;
  - headers reservados recusados (R3);
  - valor fixo sem quebra de linha nem caractere de controle (R2, regra da #167);
  - body só em `POST`, `PUT` e `PATCH`, e só no subconjunto de JSON Schema que o editor do
    protótipo produz, conferido contra os três provedores suportados (R6).
- **Valor fixo "Secreto"** (V7): cifrado, só de escrita, nunca devolvido pela API e mascarado na
  prévia e em log.
- **O segredo segue a regra da credencial na troca da URL base** (decisão do dono, 07/12/2026): o
  valor fixo secreto é credencial guardada num parâmetro (`?api_key=`) e fica preso ao destino pela
  mesma regra de `OutboundCredentialBinding`, inclusive a exceção do Admin da #324. **O handler de
  edição da Ferramenta (`UpdateHttpToolCommandHandler`, da #342) entra no escopo** para aplicá-la:
  como só o Admin troca a URL base, os segredos são mantidos com um log próprio (evento 3302), sem
  valor. O estado "segredo pendente" não nasce aqui, porque nenhum caminho o produziria; o gatilho
  dele está no design.
- **Contrato compartilhado novo, `libs/HttpToolContract`**: só a projeção pura operação → função
  (nome, descrição com a frase de confirmação, JSON Schema dos parâmetros). O `apps/api` a usa na
  prévia; o `apps/workers` usará a mesma na #345 (R7). Argumentos → requisição e resposta → texto
  nascem na #345, com consumidor.
- **Prévia "O que o agente vê"**: a função exatamente como o modelo a recebe, sem a descrição da
  Ferramenta e sem valores fixos; ao lado, o que fica no servidor (verbo, URL montada, valores
  fixos com os secretos mascarados).
- **Requisito para a #345 herdar**: a execução registra a chamada pelo nome da função e pela
  Ferramenta, nunca pelo id da operação (condição da exclusão real).
- **`RoleRoutes`**: linhas novas. O Operador cria, edita e exclui operações dentro de uma
  Ferramenta já aprovada pelo Admin; o path relativo é o que o mantém no host aprovado (V2).

DELETE fica fora dos verbos (D4 da #340). Nada nesta change, nem no código, nem na spec, nem
em mensagem, apresenta isso como o que torna uma Ferramenta segura: `POST`, `PUT` e `PATCH`
também alteram e apagam dados.

## Capabilities

### New Capabilities

- `http-tool-operation-catalog`: as operações de uma Ferramenta no `apps/api`: campos, verbos,
  path e a junção com a URL base, nome e descrição da função, parâmetros e as regras deles, valor
  fixo secreto, body e o subconjunto de JSON Schema aceito, limites por operação, exclusão e o que
  a execução herda dela, e a prévia "O que o agente vê" com a projeção compartilhada em `libs/`.

### Modified Capabilities

- `route-roles`: a matriz do `apps/api` ganha as rotas de `/http-tools/{id}/operations`.

`panel-roles` **não** muda: ela descreve só o `apps/frontend`, e a tela da operação é a #348.
`http-tool-catalog` também não muda: a Ferramenta continua como a #342 a deixou (só se desativa,
e inativa continua editável com as operações gravadas).

## Impact

- **`apps/api`**: pasta `HttpTools/` ganha a operação (entidade, requisições e respostas,
  comandos, consultas, validação, endpoints e a prévia); `OutboundAuth/OutboundAuthHeaderRules`
  passa a expor as partes da regra do nome de header que a operação reaproveita, sem mudar o
  comportamento da credencial; `OutboundAuth/OutboundCredentialBinding` ganha a decisão do segredo na
  troca de destino, ao lado da da credencial; `HttpTools/Commands/UpdateHttpTool/` (#342) passa a
  aplicá-la e a registrar o evento 3302; `Auth/RoleRoutes.cs`; `Infrastructure/AppDbContext.cs` e uma
  migração que cria só `http_tool_operations`; `Program.cs` não muda de chave: o valor secreto
  usa a cifra e a chave da credencial da Ferramenta (`HttpTools:CredentialEncryptionKey`).
- **`libs/`**: lib nova `libs/HttpToolContract` e o projeto de testes
  `libs/HttpToolContract.Tests`; a lib entra no `Dockerfile` do `apps/api` e no do
  `deploy/migrate`. O `apps/workers` não a referencia nesta change.
- **Testes**: `apps/api/tests` (novos, e a lista de endpoints do host em
  `FederatedClientWithoutProviderTests` e a matriz do `RoleMatrixTests`), `libs/HttpToolContract.Tests`.
- **Configuração e implantação**: nenhuma variável nova. O prefixo `/http-tools` já é
  encaminhado ao `apps/api` pelo nginx do stack (#342).
- **Não tocados**: `apps/workers` (execução e espelho são da #345), `apps/frontend` (#348),
  `apps/inbox`, `apps/connectors`.

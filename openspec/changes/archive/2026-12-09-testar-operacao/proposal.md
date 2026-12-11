**Issue:** #346

## Why

Fatia 5 das Ferramentas REST (#340). Uma operação cadastrada só pode ser conferida hoje pela prévia "O que o agente
vê" (a definição da função) ou dando-a a um agente e conversando com ele, o que põe a chamada no histórico de uma
conversa real. O operador precisa ver o que a operação faz antes de dá-la a um agente: a requisição que sai, o que a
API responde e o texto exato que o modelo receberia, com a configuração da operação ainda em edição.

A #345 pôs na `libs/HttpToolContract` tudo que decide esse texto (conferência dos argumentos, montagem da requisição,
leitura da resposta com limite, omissão de segredo e os textos fixos). O "Testar" é o segundo consumidor dela, e é o
que prova o R7 da #340: o teste mostra o mesmo que a execução entrega.

## What Changes

- **Rota de teste da operação no `apps/api`**, em duas formas: `POST /http-tools/{id}/operations/test` (rascunho de
  uma operação nova) e `POST /http-tools/{id}/operations/{operationId}/test` (rascunho sobre uma operação salva, que
  mantém os valores secretos gravados quando o rascunho não os reenvia, como a edição). O corpo traz o rascunho da
  operação (o mesmo contrato do cadastro, validado pelas regras da #343), os argumentos como o modelo mandaria e a
  confirmação de efeito colateral.
- **O destino é sempre o da Ferramenta salva**: URL base, autenticação e credencial vêm do banco, e o corpo do teste
  não tem campo de destino (campo desconhecido é `400`, e nada é enviado). Por isso o Operador testa: ele não escolhe
  o host (V2 da #340). Nenhum caminho do teste muda a URL base ou a URL de token.
- **A mesma lib da execução**: argumentos conferidos e texto de argumento inválido, requisição montada, resposta lida
  com o limite no stream, segredos omitidos e o texto ao modelo. A leitura da resposta ganha na lib a forma que
  também devolve o corpo ao operador, compondo o texto ao modelo pela MESMA função da execução.
- **Rede**: `GuardedConnect`, sem redirect e sem proxy, prazo de conexão de 5 s e o mesmo prazo único da operação (1 a
  30 s) cobrindo token, conexão, resposta e corpo.
- **O que o operador recebe**: a requisição enviada (credencial, token e valores secretos mascarados); a resposta da
  API (status, duração, tamanho e o corpo com o limite e a omissão de segredo; corpo binário não é mostrado); e o
  texto ao modelo, que pode ser o texto fixo (5xx, não-JSON, timeout) mesmo quando o corpo é mostrado ao operador.
- **Argumento inválido**: nenhuma requisição sai, e o resultado traz o texto da #345 e os campos apontados.
- **Efeito colateral**: `POST`, `PUT` e `PATCH` exigem `confirmSideEffects: true` no pedido; sem ela, `400` e nada é
  enviado, para quem chama a API direto também confirmar.
- **OAuth**: o teste pede um token novo a cada chamada, pelo `OAuthTokenClient` e pelo client `HttpToolOAuthToken`
  que o teste de token já usa. O `apps/api` não tem cache de token, e o teste não cria um.
- **Fora de qualquer histórico**: nada vai a sessão de agente; uma linha de log por teste, como a da execução,
  acrescida de quem testou.
- **Papéis**: Admin e Operador testam; o Leitor recebe `403`. Linhas novas na `RoleRoutes`.
- **Motivo do resultado** como enum que atravessa para o frontend: nesta change, só o teste de serialização; o acordo
  com a lista da tela nasce na #348.

Tela fora: o modal "Testar" é da #348.

## Capabilities

### New Capabilities

- `http-tool-operation-test`: o teste de uma operação de Ferramenta pelo `apps/api`: destino da Ferramenta salva,
  rascunho da operação, confirmação de efeito colateral, a mesma lib da execução, o que o operador vê, o OAuth sem
  cache, o log e o motivo do resultado.

### Modified Capabilities

- `route-roles`: as duas rotas de teste da operação na matriz, para Admin e Operador.

## Impact

- `apps/api`: rotas e serviço do teste (`HttpTools/Testing/`), um `HttpClient` nomeado novo com a guarda de destino,
  log, `RoleRoutes`, testes.
- `libs/HttpToolContract`: a leitura da resposta separada em decidir, ler e compor, para o teste devolver o corpo ao
  operador e o texto ao modelo pela mesma composição que a execução usa; o comportamento da execução não muda.
- `apps/workers`: nenhum código de produção; o acordo do R7 (o teste e a execução, a mesma resposta) roda em
  `tests/CrossAppTaskStoreCompatibility.Tests`, que já referencia os dois apps.
- Sem migração, sem variável nova, sem mudança de deploy.

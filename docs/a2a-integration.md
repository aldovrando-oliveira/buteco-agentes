# Integração via A2A — guia para desenvolvedores

Este documento descreve como enviar mensagens para um agente cadastrado no
Buteco Agents e acompanhar o processamento até o resultado final, usando o
endpoint A2A exposto por `apps/api`.

**Antes de começar**: a sua aplicação precisa estar **cadastrada** no Buteco
como **aplicação externa**, e um Admin precisa ter **liberado** para ela cada
agente que você vai chamar, com as operações que você vai usar. Sem o cadastro
não há credencial para pedir o token; sem a liberação, toda chamada A2A é
recusada. O passo a passo, do cadastro à primeira chamada, está no
[Checklist de integração](#checklist-de-integração).

Você vai precisar, entregues pelo Admin: o **client ID**, o **segredo**, o
**endpoint de token** e o `id` (GUID) de cada **agente liberado**, com as
operações liberadas em cada um. O cadastro e a gestão de agentes
(`POST /agents`, `GET /providers`, ativar/desativar) não são cobertos aqui.

## Índice

- [Checklist de integração](#checklist-de-integração)
- [O endpoint](#o-endpoint)
- [Descoberta do agente via AgentCard](#descoberta-do-agente-via-agentcard)
- [A regra mais importante: erro não é HTTP 4xx/5xx](#a-regra-mais-importante-erro-não-é-http-4xx5xx)
- [Método `SendMessage`](#método-sendmessage)
- [Push Notification (Webhook)](#push-notification-webhook)
- [Método `GetTask`](#método-gettask)
- [Onde está a resposta do agente](#onde-está-a-resposta-do-agente)
- [Enumeradores](#enumeradores)
- [Estados da Task e como tratar cada um](#estados-da-task-e-como-tratar-cada-um)
- [Diagramas de fluxo](#diagramas-de-fluxo)
- [Diagnóstico de erros na integração](#diagnóstico-de-erros-na-integração)
- [Erros do protocolo](#erros-do-protocolo)
- [Recomendações de polling](#recomendações-de-polling)
- [Notas operacionais](#notas-operacionais)

## Checklist de integração

A ordem é sempre esta:

1. o Admin **cadastra** a aplicação;
2. o Admin **libera** os agentes e as operações de cada um;
3. o Admin **entrega** a credencial e os ids dos agentes;
4. a aplicação **pede o token**;
5. a aplicação **chama o agente**.

### Feito pelo Admin, no painel (Aplicações externas)

- [ ] Criar a aplicação, com nome (1 a 80 caracteres, sem repetir o de outra
      aplicação) e descrição opcional (até 280). O painel pede a senha do Admin
      para confirmar, porque criar gera uma credencial.
- [ ] Copiar, na hora, o **client ID**, o **endpoint de token** e o
      **segredo**. O segredo aparece **uma única vez**: o Buteco guarda só o
      hash. Se ele se perder, gera-se outro (ver
      [Trocar o segredo sem parar](#trocar-o-segredo-sem-parar)).
- [ ] Na aba **Agentes** da aplicação, liberar cada agente e marcar as
      operações: **Enviar mensagem**, **Consultar task** e, se a aplicação for
      usar webhook, **Notificação push** (ver
      [O que a aplicação alcança](#o-que-a-aplicação-alcança)). A aplicação
      nasce sem nenhum agente.
- [ ] Entregar a quem integra, por um canal seguro: client ID, segredo,
      endpoint de token, o `id` (GUID) de cada agente liberado e as operações
      liberadas em cada um. O `id` do agente é o que aparece no endereço da
      página dele no painel (`/agents/{id}`).

### Feito pela aplicação externa

- [ ] Guardar o client ID e o segredo num cofre de segredos, nunca no código
      nem no repositório.
- [ ] Pedir o token em `POST {URL}/connect/token`, com
      `grant_type=client_credentials` e **sempre** `scope=buteco-api` (ver
      [O token](#o-token)).
- [ ] Reutilizar o token e renová-lo antes de vencer, sem pedir um por chamada
      (ver [Uso do token](#uso-do-token)).
- [ ] Opcional: ler o [AgentCard](#descoberta-do-agente-via-agentcard) do
      agente, que é público, para conferir o endereço e o `tokenUrl`.
- [ ] Enviar a mensagem com [`SendMessage`](#método-sendmessage) e guardar
      `task.id` e `task.contextId`.
- [ ] Acompanhar a task por [`GetTask`](#método-gettask) (operação Consultar
      task) ou por [webhook](#push-notification-webhook) (operação
      Notificação push), e ler a resposta em
      [Onde está a resposta do agente](#onde-está-a-resposta-do-agente).
- [ ] Tratar os erros de integração (ver
      [Diagnóstico de erros na integração](#diagnóstico-de-erros-na-integração)).
- [ ] Combinar com o Admin a troca do segredo antes de ele vencer (ver
      [Trocar o segredo sem parar](#trocar-o-segredo-sem-parar)).

## O endpoint

```
POST /agents/{id}/a2a
Content-Type: application/json
Authorization: Bearer <token>
```

- `{id}` é o GUID do agente, atribuído no cadastro (`POST /agents`).
- Em desenvolvimento local, a porta padrão é `5017` (ver
  `apps/api/src/Buteco.Api/Properties/launchSettings.json`) — em outros
  ambientes, confirme a porta/host configurados.
- O corpo é sempre um envelope [JSON-RPC 2.0](https://www.jsonrpc.org/specification):

```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "SendMessage",
  "params": { }
}
```

Este endpoint implementa o protocolo [A2A](https://a2a-protocol.org/latest/)
na íntegra (é a SDK oficial `A2A.AspNetCore` quem expõe a rota), mas o
Buteco Agents só dá suporte real a dois métodos: **`SendMessage`** e
**`GetTask`** — mais o registro de push notification (webhook), que não é
um método à parte: é um campo opcional dentro do próprio `SendMessage` (ver
[Push Notification (Webhook)](#push-notification-webhook)). Outros métodos
do protocolo (streaming, listar tasks, os métodos JSON-RPC dedicados de
gestão de push notification config — `CreateTaskPushNotificationConfig` e
afins —, **`GetExtendedAgentCard`**) não fazem parte do contrato suportado —
não use; para a aplicação externa eles respondem `403` (ver
[O que a aplicação alcança](#o-que-a-aplicação-alcança)). Para descobrir
metadados do agente, use o endpoint HTTP dedicado abaixo, não
`GetExtendedAgentCard` via JSON-RPC.

**Cancelamento (`CancelTask`), como é hoje:** a rota o atende para o token de
serviço do Buteco, e ele grava `TASK_STATE_CANCELED` na task. Mas o
`apps/workers` não interrompe uma task que já está em `TASK_STATE_WORKING`: ele a
termina e grava `TASK_STATE_COMPLETED` ou `TASK_STATE_FAILED` por cima do
`canceled`. Só a task que o worker ainda não pegou fica cancelada de verdade.
Para a aplicação externa, `CancelTask` responde `403` (não é operação
liberável). O cancelamento real está na
[#264](https://github.com/aldovrando-oliveira/buteco-agentes/issues/264).

### Autenticação

A rota `POST /agents/{id}/a2a` exige `Authorization: Bearer <token>`. Sem
token válido, a resposta é **HTTP `401`, com corpo vazio**, antes de o
JSON-RPC ser processado — a única exceção à regra de
[erro não ser HTTP 4xx/5xx](#a-regra-mais-importante-erro-não-é-http-4xx5xx).
Com token válido de quem não pode chamar a rota, a resposta é **`403`, com
corpo vazio**, também antes do JSON-RPC.

O [AgentCard](#descoberta-do-agente-via-agentcard) é público e declara, em
`securitySchemes`, o esquema OAuth2 do Buteco: fluxo `clientCredentials`, o
endpoint de token e o escopo `buteco-api`. As outras rotas anônimas de
`apps/api` são as sondas de saúde e as do próprio emissor (discovery, JWKS,
`/connect/*` e as de sessão do painel); não há `POST /auth/login`, que saiu na
#217.

#### A credencial: aplicação externa

Um **Admin** do painel cadastra a aplicação em **Aplicações externas** (rotas
`/applications/*` do `apps/api`). A aba **Credencial e conexão** do detalhe da
aplicação mostra o client ID, o endpoint de token, a lista de segredos com o
estado de cada um (Ativo, Substituído, Revogado, Expirado) e um exemplo de
chamada. O Buteco gera:

- o **client ID**, no formato `btc_app_` + 8 caracteres, que não muda;
- um **segredo**, `btc_sk_` + 43 caracteres, **mostrado uma vez**: o Buteco
  guarda só o hash e não consegue mostrá-lo de novo. Se ele se perder, o Admin
  gera outro.

Cada segredo vale **1 ano**. Gerar um segredo novo deixa os anteriores valendo
por mais **7 dias**, para a aplicação trocar sem parar; há no máximo **3
segredos vivos** por aplicação.

Revogar um segredo recusa na hora o próximo pedido de token com ele; o token
já emitido continua valendo até vencer (ver [O token](#o-token)). Para cortar
o acesso na hora, desative a aplicação: a rota A2A passa a responder `404` já
na requisição seguinte (ver [Desativar e reativar](#desativar-e-reativar)).

#### Desativar e reativar

**Desativar a aplicação revoga todos os segredos vivos dela**, na mesma
operação. A partir daí:

- o pedido de token responde `invalid_client`;
- a rota A2A responde `404` **na hora**, mesmo para um token ainda no prazo
  (ver [O que a aplicação alcança](#o-que-a-aplicação-alcança));
- os agentes liberados ficam guardados.

**Reativar não devolve os segredos.** A aplicação volta sem segredo válido: o
Admin gera um segredo novo (com a senha) e o entrega, e a aplicação passa a
usá-lo. O segredo antigo continua revogado. Os agentes liberados voltam a
valer como estavam.

#### Trocar o segredo sem parar

1. O Admin gera um segredo novo na aba **Credencial e conexão** (pede a senha).
   Nesse momento, **todo** segredo vivo anterior passa a **Substituído** e
   vale até o que vier primeiro: o vencimento dele ou 7 dias a partir da
   geração.
2. A aplicação passa a usar o segredo novo dentro desse prazo.
3. Antes de revogar o anterior, o Admin confere na lista de segredos da aba
   **Credencial e conexão**, na coluna **Último uso**, que o segredo novo já
   foi usado e que o último uso do anterior parou de avançar. O último uso é o
   do último **pedido de token** com aquele segredo (não de cada chamada A2A),
   gravado com resolução de 1 minuto; um segredo sem pedido aparece como
   "Nunca usado".
4. O anterior vence sozinho no fim do prazo, ou o Admin o revoga depois da
   conferência do passo 3. A revogação recusa novos pedidos de token com ele
   na hora; um token já emitido com ele vale até vencer.

O limite é de **3 segredos vivos**, somando Ativo e Substituídos. Com 3 vivos,
gerar outro é recusado até o Admin revogar um. Faça a troca **antes** do
vencimento de 1 ano: com o segredo vencido, o pedido de token responde
`invalid_client`, e a aplicação para até receber um novo.

#### O token

```bash
curl -X POST https://[URL_PUBLICA]/connect/token \
  -d grant_type=client_credentials \
  -d client_id=btc_app_7kq2m9x4 \
  -d client_secret=$CLIENT_SECRET \
  -d scope=buteco-api
```

A resposta traz `access_token` e `expires_in` = `300`: **o token da aplicação
dura 5 minutos**. Peça outro quando ele vencer; não há refresh token.

- **Mande sempre `scope=buteco-api`.** Sem `scope`, o emissor emite um token
  sem audiência, e o `apps/api` o recusa com `401` em toda rota.
- Outro escopo (`buteco-inbox`, `buteco-connectors`) é recusado no pedido, com
  `invalid_request`: a aplicação só chama o `apps/api`.
- Segredo errado, revogado ou vencido, e aplicação desativada: `invalid_client`.
- **Revogar um segredo não corta o token já emitido.** Ele é validado pela
  assinatura, sem consulta ao banco, e continua aceito até vencer — **no
  máximo 5 minutos** depois da revogação. **Desativar a aplicação corta na
  hora** na rota A2A: ela responde `404` já na requisição seguinte, mesmo com o
  token ainda no prazo (ver
  [O que a aplicação alcança](#o-que-a-aplicação-alcança)).

#### Uso do token

- **Reutilize o mesmo token** em todas as chamadas enquanto ele valer. Não
  peça um token a cada chamada.
- **Use o `expires_in` da resposta** para saber quando ele vence, em vez de
  fixar 300 segundos no código.
- **Renove antes de vencer, com margem** (por exemplo, 1 minuto antes), para
  uma chamada não sair com um token que vence no caminho.
- **Não há refresh token.** Renovar é pedir outro token com
  `client_credentials`, como da primeira vez.
- Se uma chamada voltar `401`, peça um token novo e repita **uma** vez. Se
  voltar `401` de novo, o problema não é o prazo: ver
  [Diagnóstico de erros na integração](#diagnóstico-de-erros-na-integração).

#### O que a aplicação alcança

**Só os agentes liberados para ela, e em cada um só as operações liberadas.**
A aplicação nasce sem nenhum agente. O Admin libera agentes para ela, com as
operações de cada agente, na aba **Agentes** do detalhe da aplicação, em
**Aplicações externas**. Pela API, as rotas são `/applications/{id}/agents`; o
roteiro sem o painel (automação, painel fora do ar) está em
[deployment.md](deployment.md#agentes-liberados-por-aplicação-externa-187).
Agentes alcançados por delegação não precisam ser liberados.

| operação | o que libera |
| --- | --- |
| Enviar mensagem | `SendMessage` (criar task, continuar a conversa ou a task) |
| Consultar task | `GetTask` |
| Notificação push | `configuration.pushNotificationConfig` dentro do `SendMessage` |

A rota `POST /agents/{id}/a2a` é a única do `apps/api` que o token da aplicação
alcança; em toda outra, a resposta é `403`. Na rota A2A, **antes** do JSON-RPC:

- **`404`, corpo vazio**: o agente não está liberado para a aplicação, ou não
  existe, ou a aplicação foi desativada. A resposta é a mesma nos três casos,
  e não diz se o agente existe. A desativação vale **na hora** para esta rota,
  mesmo com um token ainda no prazo de 5 minutos;
- **`403`, corpo vazio**: o método não está entre as operações liberadas para a
  aplicação naquele agente. Inclui `SendMessage` com `pushNotificationConfig`
  sem a operação de push (a chamada inteira é recusada, sem criar task), e todo
  método fora das três operações: `CancelTask`, `ListTasks`, os de streaming, os
  de push config e `GetExtendedAgentCard`.

Passando, o JSON-RPC segue como no resto deste guia, com três regras a mais:

- **Cada aplicação só vê as próprias tasks**, e só pela rota do agente em que
  ela foi criada. O `GetTask`, ou o `SendMessage` com `message.taskId`, de uma
  task de outra aplicação, de uma task do próprio Buteco ou de uma task dela em
  outro agente responde o mesmo erro de task inexistente (`-32001`).
- **O `contextId` só vale se for de uma conversa da aplicação naquele agente.**
  Um `contextId` que não existe e um de outra conversa recebem o mesmo erro,
  `-32602` "Contexto não encontrado.", sem criar task. Para abrir uma conversa
  nova, **omita** o `contextId`: o Buteco gera um e o devolve na task.
- **A notificação push** registrada com a operação liberada é entregue quando a
  task termina, mesmo que o Admin retire a operação ou o agente depois. A
  retirada vale para as chamadas seguintes.

Um agente liberado e **inativo** continua liberado: o `SendMessage` termina
`TASK_STATE_REJECTED`, como para qualquer chamador. A delegação entre agentes
não depende do que a aplicação tem liberado: o agente dela pode delegar para
outro agente, e a resposta chega na task dela; a task do agente delegado não é
alcançável pela aplicação.

O token do painel recebe `403` nesta rota, com qualquer papel (#184): ela é de
serviço e de aplicação, não do painel.

## Descoberta do agente via AgentCard

```
GET /agents/{id}/.well-known/agent-card.json
```

Retorna o [`AgentCard`](https://a2a-protocol.org/latest/) do agente — nome,
descrição, skills e capacidades — para um cliente A2A decidir se/como
invocar o agente **antes** de enviar a primeira mensagem. Sempre `200 OK`
com o card se `{id}` corresponde a um agente cadastrado, **mesmo que o
agente esteja inativo ou sem `provider`/`model` configurados** — descoberta
de metadado é independente de garantia de execução (o `SendMessage` para um
agente nesse estado ainda seria rejeitado, ver
[Estados da Task](#estados-da-task-e-como-tratar-cada-um)). Só `404` quando
`{id}` não corresponde a nenhum agente.

O card reflete o estado atual do agente a cada requisição — sem cache. Uma
edição via `PUT /agents/{id}` (nome, descrição, skills) aparece na próxima
consulta ao card, sem exigir reinício de nada.

### Exemplo de resposta

```bash
curl http://localhost:5017/agents/<agentId>/.well-known/agent-card.json
```

```json
{
  "name": "Atendente de Suporte",
  "description": "Responde dúvidas de clientes.",
  "version": "1.0.0",
  "supportedInterfaces": [
    { "url": "http://localhost:5017/agents/<agentId>/a2a", "protocolBinding": "JSONRPC", "protocolVersion": "1.0" }
  ],
  "capabilities": { "streaming": false, "pushNotifications": true },
  "skills": [
    { "id": "consulta-cep", "name": "Consulta CEP", "description": "Consulta endereço a partir do CEP.", "tags": [] }
  ],
  "defaultInputModes": ["text/plain"],
  "defaultOutputModes": ["text/plain"],
  "securitySchemes": {
    "oauth2": {
      "oauth2SecurityScheme": {
        "flows": {
          "clientCredentials": {
            "tokenUrl": "http://localhost:5017/connect/token",
            "scopes": { "buteco-api": "Chamar agentes pelo A2A" }
          }
        },
        "oauth2MetadataUrl": "http://localhost:5017/.well-known/openid-configuration"
      }
    }
  },
  "securityRequirements": [
    {
      "schemes": {
        "oauth2": {
          "list": ["buteco-api"]
        }
      }
    }
  ]
}
```

O exemplo é resumido: o card real traz também `documentationUrl`, `iconUrl`,
`provider` e `signatures`, e os campos nulos de `securitySchemes`.
`securitySchemes`/`securityRequirements` declaram que `SendMessage`/`GetTask`
exigem o token do emissor do Buteco, obtido por `client_credentials` com o
escopo `buteco-api` (ver [Autenticação](#autenticação)). A declaração é a mesma
em todo agente, e o card não diz quais aplicações têm acesso a ele.

`capabilities.streaming` é sempre `false` — não suportado por este sistema.
`capabilities.pushNotifications` é sempre `true` — ver
[Push Notification (Webhook)](#push-notification-webhook) para como
registrar.
`skills[].id` é gerado a partir do nome da skill (slug determinístico) e é
estável entre chamadas, mas **não** é validado como único no cadastro do
agente — duas skills com nomes que gerem o mesmo slug recebem um sufixo
numérico para permanecerem distintas.

## A regra mais importante: erro não é HTTP 4xx/5xx

JSON-RPC responde **sempre HTTP 200**, mesmo quando a chamada falha — inclusive
para um `id` de agente que não existe. O sucesso ou erro está no corpo da
resposta, nunca no status HTTP. As exceções acontecem antes de chegar ao
JSON-RPC: a falta de token válido, que responde `401` (ver
[Autenticação](#autenticação)), e, para a aplicação externa, o `404` do agente não
liberado e o `403` da operação não liberada (ver
[O que a aplicação alcança](#o-que-a-aplicação-alcança)):

```json
// sucesso
{ "jsonrpc": "2.0", "id": 1, "result": { } }

// erro
{ "jsonrpc": "2.0", "id": 1, "error": { "code": -32600, "message": "Agente '...' não encontrado." } }
```

**Sempre verifique a presença de `error` no corpo antes de olhar `result`.**
Checar apenas `response.ok`/status HTTP não detecta falha.

## Método `SendMessage`

Cria uma task para o agente processar. É assíncrono: a API responde assim
que a task é persistida e o job publicado na fila — **não espera o LLM
responder**.

### `params`

| Propriedade | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `message` | `Message` | Sim | A mensagem do usuário. Ver abaixo. |
| `configuration` | objeto | Não | Só `configuration.pushNotificationConfig` tem efeito (ver [Push Notification (Webhook)](#push-notification-webhook)) — os demais campos do protocolo aqui (histórico, modos de saída aceitos) são ignorados; a task sempre roda de forma assíncrona independente do que for enviado. |
| `metadata` | objeto | Não | Repassado sem uso interno. |

### `message`

| Propriedade | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `role` | enum `Role` | Sim | Use sempre `"ROLE_USER"` — é o cliente enviando a mensagem. |
| `parts` | `Part[]` | Sim | Conteúdo da mensagem. Ver [Enumeradores](#enumeradores) — só `text` é processado hoje. |
| `messageId` | `string` | Sim | Identificador único da mensagem, gerado pelo cliente (ex.: um UUID). Não precisa ser o mesmo entre mensagens diferentes. |
| `contextId` | `string` | Não | Omita na primeira mensagem de uma conversa. Para continuar a mesma conversa (com histórico), reenvie o `contextId` retornado na task anterior — ver [Estados da Task](#estados-da-task-e-como-tratar-cada-um). |

### Exemplo de requisição

```bash
curl -X POST http://localhost:5017/agents/<agentId>/a2a \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer <token>" \
  -d '{
    "jsonrpc": "2.0",
    "id": 1,
    "method": "SendMessage",
    "params": {
      "message": {
        "role": "ROLE_USER",
        "parts": [{ "text": "Olá, tudo bem?" }],
        "messageId": "b6f1e2b1-3e6b-4b8b-9b0e-2f6a2c9b7a10"
      }
    }
  }'
```

### Exemplo de resposta

```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "task": {
      "id": "9f2c...",
      "contextId": "3a7d...",
      "status": { "state": "TASK_STATE_SUBMITTED", "timestamp": "2026-08-01T18:24:00Z" }
    }
  }
}
```

Guarde `result.task.id` (para consultar via `GetTask`) e
`result.task.contextId` (para continuar a conversa depois).

## Push Notification (Webhook)

Alternativa a fazer polling em `GetTask`: registre um
`pushNotificationConfig` junto do `SendMessage` que cria a task, e o
Buteco Agents chama a URL informada quando a task terminar (`completed` ou
`failed`), sem você precisar consultar `GetTask` repetidamente.

### Como registrar

Inclua `configuration.pushNotificationConfig` no mesmo `SendMessage` que
cria a task — não existe (nem é necessária) uma chamada JSON-RPC separada
para registrar o webhook depois de a task já existir.

> **A aplicação externa precisa da operação Notificação push.** O
> `SendMessage` com `pushNotificationConfig` só passa se o agente estiver
> liberado para ela com **Enviar mensagem** e **Notificação push**. Sem a
> segunda, a chamada **inteira** responde `403`, com corpo vazio, e **nenhuma
> task é criada**: a mensagem não é aceita sem o webhook. Peça a operação ao
> Admin, ou mande o `SendMessage` sem `pushNotificationConfig` e acompanhe a
> task por [`GetTask`](#método-gettask).

| Propriedade | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `url` | `string` | Sim | URL que recebe o `POST` de notificação quando a task terminar. |
| `authentication` | objeto `{ scheme, credentials }` | Não | Se informado, a chamada de notificação inclui o header `Authorization: {scheme} {credentials}`. |
| `token` | `string` | Não | Se informado, a chamada de notificação inclui o header `X-A2A-Notification-Token: {token}` — use para validar que a chamada recebida veio do Buteco Agents. |

`authentication` e `token` podem ser usados juntos ou isoladamente; nenhum
dos dois é obrigatório.

### Exemplo de requisição

```bash
curl -X POST http://localhost:5017/agents/<agentId>/a2a \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer <token>" \
  -d '{
    "jsonrpc": "2.0",
    "id": 1,
    "method": "SendMessage",
    "params": {
      "message": {
        "role": "ROLE_USER",
        "parts": [{ "text": "Olá, tudo bem?" }],
        "messageId": "b6f1e2b1-3e6b-4b8b-9b0e-2f6a2c9b7a10"
      },
      "configuration": {
        "pushNotificationConfig": {
          "url": "https://seu-servico.example.com/webhooks/a2a",
          "token": "um-segredo-que-só-você-conhece"
        }
      }
    }
  }'
```

### O que o webhook recebe

Um `POST` com a task completa como corpo — mesmo shape que `GetTask`
retornaria, já com `status.state` em `TASK_STATE_COMPLETED` ou
`TASK_STATE_FAILED` e `artifacts` presentes quando aplicável (ver
[Onde está a resposta do agente](#onde-está-a-resposta-do-agente)).

### Comportamento e limitações

- Só dispara para `completed`/`failed` — uma task `rejected` (agente
  inativo, sem `provider`/`model` configurados) nunca chega a processar o
  push config de verdade e nunca dispara webhook.
- **Best-effort, sem retry**: se a URL registrada estiver fora do ar,
  responder erro, ou não responder dentro de um timeout curto, o Buteco
  Agents desiste silenciosamente — a task já está `completed`/`failed`
  no store independente do resultado dessa chamada. Se a confiabilidade da
  notificação for crítica para o seu caso de uso, continue fazendo
  `GetTask` como plano B (ex.: um polling esparso de segurança).
- Sem mitigação de SSRF nesta versão — não há allowlist de domínio nem
  bloqueio de IP privado/loopback na URL registrada.
- Os métodos JSON-RPC dedicados do protocolo para gerenciar push
  notification config depois de criada a task não são suportados —
  registre sempre junto do `SendMessage` inicial.

## Método `GetTask`

Consulta o estado atual de uma task. Se você não registrou um
`pushNotificationConfig` (ver seção anterior), é a única forma de saber se
o agente já respondeu — não há streaming. Chame repetidamente até receber
um estado terminal.

### `params`

| Propriedade | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `id` | `string` | Sim | O `taskId` retornado por `SendMessage`. |
| `historyLength` | `number` | Não | Limita quantas mensagens do histórico vêm em `result.history`. Omita para o comportamento padrão. |

### Exemplo de requisição

```bash
curl -X POST http://localhost:5017/agents/<agentId>/a2a \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer <token>" \
  -d '{"jsonrpc":"2.0","id":2,"method":"GetTask","params":{"id":"<taskId>"}}'
```

### Exemplo de resposta (task concluída)

```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "id": "9f2c...",
    "contextId": "3a7d...",
    "status": { "state": "TASK_STATE_COMPLETED", "timestamp": "2026-08-01T18:24:03Z" },
    "artifacts": [
      {
        "artifactId": "c1a0...",
        "parts": [{ "text": "Oi! Tudo ótimo, e você?" }]
      }
    ]
  }
}
```

## Onde está a resposta do agente

Ponto que costuma confundir quem vem de outras APIs: a resposta do agente
**não** fica em `status.message`. Ela fica em `artifacts[].parts[].text`.
`status.message` fica `null` tanto em `completed` quanto em `failed`/
`rejected` — o protocolo permite anexar uma mensagem ao status, mas o
Buteco Agents não usa esse campo hoje.

```
result.status.state       → TASK_STATE_COMPLETED / FAILED / ...
result.artifacts[0].parts[0].text  → o texto de resposta do agente
```

## Enumeradores

### `Role` (em `message.role`)

| Valor | Uso |
| --- | --- |
| `ROLE_USER` | Sempre o valor a enviar — é o papel do cliente. |
| `ROLE_AGENT` | Papel da resposta do agente nas mensagens de histórico (`result.history[]`). Não envie isso. |
| `ROLE_UNSPECIFIED` | Nunca use. |

### `Part` (em `message.parts[]`)

O protocolo A2A define três tipos de conteúdo para uma `Part` (texto,
arquivo, dado estruturado), mas **hoje o Buteco Agents só lê partes de
texto** ao montar a chamada para o LLM — partes de arquivo/dado são aceitas
pela rota (não geram erro), mas são ignoradas silenciosamente no
processamento. Envie sempre pelo menos uma part de texto:

```json
{ "text": "sua mensagem" }
```

### `TaskState` (em `status.state`, respostas)

O protocolo A2A define 9 estados possíveis. O Buteco Agents só produz **5**
deles por conta própria. `TASK_STATE_CANCELED` aparece só pelo `CancelTask`, que a
aplicação externa não alcança (ver a linha dele). Os outros existem na SDK mas
nunca aparecem em uma resposta deste sistema:

| Valor | Produzido pelo Buteco Agents? | Terminal? |
| --- | --- | --- |
| `TASK_STATE_SUBMITTED` | Sim | Não |
| `TASK_STATE_WORKING` | Sim | Não |
| `TASK_STATE_COMPLETED` | Sim | Sim |
| `TASK_STATE_FAILED` | Sim | Sim |
| `TASK_STATE_REJECTED` | Sim | Sim |
| `TASK_STATE_INPUT_REQUIRED` | Não | — |
| `TASK_STATE_AUTH_REQUIRED` | Não | — |
| `TASK_STATE_CANCELED` | Só pelo `CancelTask` do token de serviço do Buteco (a aplicação externa recebe `403`) | Só se o worker ainda não tinha pegado a task; se ela já estava em `working`, o worker a termina e grava `completed`/`failed` por cima (#264) |
| `TASK_STATE_UNSPECIFIED` | Não | — |

Trate os 3 estados "não produzidos" como não pertencentes ao contrato: não
construa lógica de cliente para lidar com eles.

## Estados da Task e como tratar cada um

| Estado | Terminal | O que significa | O que fazer |
| --- | --- | --- | --- |
| `TASK_STATE_SUBMITTED` | Não | Task persistida e job publicado na fila; nenhum worker pegou ainda. | Continuar consultando `GetTask`. |
| `TASK_STATE_WORKING` | Não | Um worker pegou o job e está chamando o LLM. | Continuar consultando `GetTask`. |
| `TASK_STATE_COMPLETED` | Sim | O LLM respondeu com sucesso. | Ler a resposta em `artifacts[].parts[].text`. Para continuar a conversa, reenvie `contextId` na próxima `SendMessage`. |
| `TASK_STATE_FAILED` | Sim | A chamada ao LLM lançou exceção, ou o provider do agente não está configurado no ambiente dos workers. | Parar de consultar. **Não há motivo estruturado disponível** — `status.message` é sempre `null` aqui; o detalhe do erro só existe nos logs do worker. Trate como falha genérica (ex.: oferecer nova tentativa como uma nova task). |
| `TASK_STATE_REJECTED` | Sim | A task nunca chegou a um worker — rejeitada na hora do `SendMessage`. Quatro causas possíveis, indistinguíveis por essa resposta: agente inativo (`isActive = false`), agente sem `provider`/`model` configurados, o `provider` do agente não está mais configurado no ambiente da API, ou o `model` do agente foi retirado da lista de modelos habilitados da instalação (#296). | Parar de consultar. Se precisar saber qual das quatro causas foi, consulte `GET /agents/{id}` separadamente e compare `isActive`/`provider`/`model` com `GET /providers`. |
| *(nenhuma transição chega)* | — | Caso raro: falha de infraestrutura no worker fora do tratamento normal (ex.: banco indisponível ao carregar o job) faz a mensagem ser descartada sem reentrega e sem a task nunca virar `failed`. | O cliente precisa impor seu próprio timeout de polling — não assuma que todo `submitted`/`working` eventualmente termina. |

**Sobre `contextId` e conversas com múltiplos turnos**: reenviar o mesmo
`contextId` em `SendMessage` faz o worker recuperar as mensagens da task
`completed` anterior nesse contexto e incluí-las como histórico na chamada
ao LLM (limitado às últimas 20 mensagens). Tasks `failed`/`rejected` nunca
entram nesse histórico. Um `contextId` novo (ou omitido) começa uma
conversa sem memória anterior.

**Sobre duas mensagens ao mesmo tempo no mesmo `contextId`**: o worker executa
uma task por vez em cada contexto do mesmo agente. Se o cliente manda a segunda
mensagem enquanto a primeira ainda está `working`, a segunda espera a primeira
por até **30 s**; se a primeira demorar mais que isso, a segunda termina
`TASK_STATE_FAILED`. É o contrato, e não um defeito (ver
[Execuções concorrentes no mesmo contexto](architecture.md#execuções-concorrentes-no-mesmo-contexto)).
Para manter a ordem da conversa, espere a task anterior chegar a um estado
terminal antes de mandar a seguinte. As conversas que chegam pelos canais do
`apps/inbox` já são serializadas por ele e não passam por isso.

## Diagramas de fluxo

### Ciclo de vida da Task

```mermaid
stateDiagram-v2
    [*] --> TASK_STATE_SUBMITTED: SendMessage aceito

    TASK_STATE_SUBMITTED --> TASK_STATE_REJECTED: agente inativo /\nsem provider-model /\nprovider indisponível /\nmodelo não habilitado
    TASK_STATE_SUBMITTED --> TASK_STATE_WORKING: worker consome o job

    TASK_STATE_WORKING --> TASK_STATE_COMPLETED: chamada ao LLM ok
    TASK_STATE_WORKING --> TASK_STATE_FAILED: LLM lança exceção /\nprovider ausente no worker

    TASK_STATE_COMPLETED --> [*]
    TASK_STATE_FAILED --> [*]
    TASK_STATE_REJECTED --> [*]
```

### Sequência completa (SendMessage + polling via GetTask)

```mermaid
sequenceDiagram
    participant C as Cliente
    participant A as apps/api
    participant Q as RabbitMQ
    participant W as apps/workers
    participant DB as Postgres (task store compartilhado)

    C->>A: POST /agents/{id}/a2a (SendMessage)
    A->>DB: salva task (TASK_STATE_SUBMITTED)
    A->>Q: publica job
    A-->>C: 200 OK — result.task.status.state = TASK_STATE_SUBMITTED

    Q->>W: consome job
    W->>DB: state = TASK_STATE_WORKING
    W->>W: chama o LLM (provider/model do agente)

    alt sucesso
        W->>DB: grava artifact + state = TASK_STATE_COMPLETED
    else erro no LLM ou provider indisponível
        W->>DB: state = TASK_STATE_FAILED
    end

    loop até estado terminal
        C->>A: POST /agents/{id}/a2a (GetTask)
        A->>DB: lê task
        A-->>C: 200 OK — result.status.state
    end
```

## Diagnóstico de erros na integração

Os erros de `/connect/token` vêm no formato OAuth (`{"error": "..."}`). Os
`401`, `403` e `404` da rota A2A vêm **com corpo vazio**, antes do JSON-RPC.

| onde | resposta | causa provável | o que fazer |
| --- | --- | --- | --- |
| `/connect/token` | `invalid_client` | client ID ou segredo errado; segredo revogado ou vencido; aplicação desativada | Conferir a credencial no cofre. Pedir ao Admin o estado na aba Credencial e conexão; se preciso, um segredo novo. Aplicação desativada: reativar **e** gerar segredo novo. |
| `/connect/token` | `invalid_request` | escopo diferente de `buteco-api` (por exemplo, `buteco-inbox` ou `buteco-connectors`) | Mandar `scope=buteco-api`. |
| rota A2A | `401` | sem `Authorization`; token vencido; token pedido **sem** `scope` (sai sem audiência) | Pedir um token novo com `scope=buteco-api` e repetir. |
| rota A2A | `404` | agente não liberado para a aplicação; `id` errado ou de agente inexistente; aplicação desativada. A resposta é a mesma nos três casos | Conferir o `id`. Pedir ao Admin que confira a aba Agentes e se a aplicação está ativa. |
| rota A2A | `403` | método fora das operações liberadas naquele agente: `SendMessage` sem Enviar mensagem, `GetTask` sem Consultar task, push sem Notificação push; ou método fora do contrato (`CancelTask`, `ListTasks`, streaming, push config, `GetExtendedAgentCard`), ou método desconhecido (recebe `403`, não `-32601`) | Pedir a operação ao Admin. Não usar métodos fora do contrato. |
| `GetTask` / `SendMessage` com `taskId` | erro JSON-RPC `-32001` | task inexistente, de outra aplicação, do próprio Buteco ou da aplicação em outro agente | Usar o `task.id` que a própria aplicação recebeu, na rota do mesmo agente. |
| `SendMessage` com `contextId` | erro JSON-RPC `-32602`, "Contexto não encontrado." | `contextId` que não é de uma conversa da aplicação naquele agente | Omitir o `contextId` para abrir conversa nova. |
| `SendMessage` | task em `TASK_STATE_REJECTED` | agente liberado, mas sem condição de executar: inativo, sem provedor/modelo, provedor fora do ambiente da API ou modelo não habilitado na instalação (ver [Estados da Task](#estados-da-task-e-como-tratar-cada-um)) | Pedir ao Admin que confira o agente. |

## Erros do protocolo

Erros vêm no formato JSON-RPC padrão:

```json
{ "jsonrpc": "2.0", "id": 1, "error": { "code": -32600, "message": "texto livre" } }
```

- `code` é um código de erro estável do protocolo A2A/JSON-RPC (ex.: `-32600`
  para requisição inválida — inclui `{id}` de agente inexistente na rota;
  `-32001` para task não encontrada em `GetTask`). Programe sua lógica de
  branch em cima de `code`.
- `message` é texto livre **em português**, pensado para log/debug — não é
  um contrato estável, não faça parsing dele.

## Recomendações de polling

Não há streaming neste endpoint. Sem [push notification](#push-notification-webhook)
registrado no `SendMessage`, `GetTask` por polling é o único jeito de saber que
uma task terminou; com push, ele é o plano B, porque a entrega é best-effort.
Sugestão:

- Intervalo entre consultas: algo como 1 segundo é razoável para respostas
  de LLM (a resposta raramente sai em menos que isso).
- **Sempre defina um timeout no cliente** (ex.: parar de tentar depois de
  30–60s) — como visto acima, existe um caso em que a task nunca sai de
  `submitted`/`working`.
- Pare de consultar assim que `status.state` for um dos três estados
  terminais (`completed`, `failed`, `rejected`).

## Notas operacionais

- **Autenticação obrigatória**: a rota A2A e o cadastro de agentes exigem
  Bearer token; só o AgentCard é público. A credencial de um sistema de fora é a
  da aplicação externa, cadastrada pelo Admin, e ela alcança só os agentes e as
  operações que o Admin liberou para ela — ver
  [O que a aplicação alcança](#o-que-a-aplicação-alcança).
- **Idioma das mensagens de erro**: `error.message` é sempre pt-BR — não
  internacionalizado.

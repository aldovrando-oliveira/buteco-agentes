## Context

Issue #338. O `docs/a2a-integration.md` (em `95a595f`) explica o endpoint, o
JSON-RPC, a autenticação da aplicação externa e o alcance dela. Os valores já
publicados foram conferidos e batem com o código:

| valor no doc | origem |
| --- | --- |
| client ID `btc_app_` + 8 | `apps/api/src/Buteco.Api/ExternalApplications/ExternalApplicationClientId.cs:14-20` |
| segredo `btc_sk_` + 43 | `ExternalApplicationSecretValue.cs:10-25` (32 bytes em base64url) |
| segredo vale 1 ano; sobreposição de 7 dias; 3 vivos | `ExternalApplicationSecret.cs:17` (`Validity`), `:23` (`Overlap`), `:26` (`MaxAlive`) |
| token da aplicação: 5 min | `Identity/IdentityTokenLifetimes.cs:41` (`ApplicationAccessToken`) |
| só `buteco-api` | `ExternalApplicationEndpoints.cs:499-501` (permissões do cliente) |

O que falta é ordem, alguns efeitos e o diagnóstico. Esta change só escreve o
que o código já faz. Cada trecho novo abaixo traz a origem; o que não pôde ser
confirmado está em **Pendências** e **não** entra no doc.

## Goals / Non-Goals

**Goals:** quem integra encontra no `a2a-integration.md`, num só lugar,
pré-requisitos, ordem dos passos, permissões por operação, ciclo de vida do
segredo, uso do token e diagnóstico.

**Non-Goals:**

- mudar comportamento, contrato, spec ou texto de tela;
- reescrever as seções do JSON-RPC (`SendMessage`, `GetTask`, estados,
  enumeradores), que estão corretas;
- documentar o cadastro de agentes (continua fora do guia, como hoje);
- tocar `docs/deployment.md` (D1).

## Árvore de arquivos tocados

```
docs/
└── a2a-integration.md              # E1–E8
openspec/changes/docs-guia-a2a-aplicacao-externa/
├── proposal.md
├── design.md
└── tasks.md
02-HISTORICO_E_STATUS.md            # fechamento, antes do archive
CHANGELOG.md                        # fechamento, [Unreleased]
```

## Decisions

### D1. `deployment.md` fica como está, e o link continua

A seção `### Agentes liberados por aplicação externa (#187)` de
`docs/deployment.md` já diz: "Desde a #188, o caminho principal é a aba Agentes
do detalhe da aplicação no painel. O roteiro abaixo fica como alternativa
(painel fora do ar, automação)". O texto desatualizado está só no
`a2a-integration.md`. O link é mantido, agora rotulado como alternativa, e a
âncora `#agentes-liberados-por-aplicação-externa-187` não muda. Nenhum outro
arquivo de `docs/` precisa mudar.

### D2. Checklist depois do índice, com links para as seções que detalham

O checklist resume e aponta; os detalhes continuam nas seções de Autenticação.
O checklist **não repete** prazo nem limite que outra seção explica (1 ano,
7 dias, 3 vivos, 5 minutos): ele linka para a seção. Os únicos números do
checklist são 80 e 280, os limites de nome e descrição, que não aparecem em
nenhuma outra seção do doc. Assim não há dois lugares dizendo o mesmo prazo
com palavras diferentes.

Dentro das seções de Autenticação o doc cita os 5 minutos em três pontos
(linhas 118, 126 e 149 hoje), cada um ligado a um efeito diferente: o prazo do
token, a revogação e a desativação na rota A2A.

**A regra "revogar não corta o token já emitido; até 5 minutos" fica num lugar
só: o bullet da seção "O token" (linhas 125-127), que já existe e diz o porquê
(validação pela assinatura, sem banco).** A E3 não repete a regra: diz só que
o token já emitido vale até vencer e linka para "O token" (A3 da revisão). O
mesmo bullet perde o "ou da desativação", que era falso para a rota A2A
(E4, primeiro bloco).

### D3. Margem de renovação do token como exemplo, não como regra

O doc recomenda renovar com margem e dá **1 minuto** como exemplo, que é a
margem que o próprio Buteco usa no token de serviço
(`Identity/ServiceTokens/ServiceAccessTokenIssuer.cs:43`, `RenewalMargin`). É
orientação ao cliente, não comportamento do servidor, e está escrita assim.

### D4. Diagnóstico como seção própria, antes de "Erros do protocolo"

Os erros de integração acontecem antes do JSON-RPC (token, `401`, `403`, `404`)
ou são os três erros JSON-RPC que só a aplicação externa vê por escopo
(`-32001`, `-32602`, `rejected` por agente inativo). Ficam juntos numa tabela,
e "Erros do protocolo" continua tratando do formato JSON-RPC.

## Diff proposto, seção por seção

Texto em `-` sai, texto em `+` entra. Trechos não mostrados não mudam. `<LINK: ...>`
marca um link relativo a `docs/` que fica idêntico no doc; escrito por extenso aqui, ele
não resolveria a partir desta pasta e reprovaria o `scripts/check-docs.py`.

### E1. Pré-requisito do topo (linhas 7–12)

```diff
-**Pré-requisito**: você já precisa ter o `id` (GUID) de um agente cadastrado
-e ativo — o cadastro/gestão de agentes (`POST /agents`, `GET /providers`,
-ativar/desativar) não é coberto aqui. E `SendMessage`/`GetTask` exigem
-`Authorization: Bearer <token>`, o access token do emissor do Buteco para uma
-**aplicação externa** — ver [Autenticação](#autenticação), que diz como obtê-lo
-e quais agentes e operações ele alcança.
+**Antes de começar**: a sua aplicação precisa estar **cadastrada** no Buteco
+como **aplicação externa**, e um Admin precisa ter **liberado** para ela cada
+agente que você vai chamar, com as operações que você vai usar. Sem o cadastro
+não há credencial para pedir o token; sem a liberação, toda chamada A2A é
+recusada. O passo a passo, do cadastro à primeira chamada, está no
+[Checklist de integração](#checklist-de-integração).
+
+Você vai precisar, entregues pelo Admin: o **client ID**, o **segredo**, o
+**endpoint de token** e o `id` (GUID) de cada **agente liberado**, com as
+operações liberadas em cada um. O cadastro e a gestão de agentes
+(`POST /agents`, `GET /providers`, ativar/desativar) não são cobertos aqui.
```

Origem:

- "toda chamada A2A é recusada" sem liberação: `A2A/ApplicationA2AFilter.cs:52-56`
  (sem vínculo, `404`); texto da tela `applicationsTexts.ts:74-76`
  (`NASCE_SEM_AGENTES_*`).
- o que o Admin tem para entregar: `CreatedCredentialCard.tsx:30-32` (client
  ID, endpoint de token e o segredo na criação); `ApplicationCredentialTab.tsx:184-192`
  (client ID e endpoint de token no detalhe).

### E2. Seção nova "Checklist de integração" (depois do índice)

```diff
+## Checklist de integração
+
+A ordem é sempre esta:
+
+1. o Admin **cadastra** a aplicação;
+2. o Admin **libera** os agentes e as operações de cada um;
+3. o Admin **entrega** a credencial e os ids dos agentes;
+4. a aplicação **pede o token**;
+5. a aplicação **chama o agente**.
+
+### Feito pelo Admin, no painel (Aplicações externas)
+
+- [ ] Criar a aplicação, com nome (1 a 80 caracteres, sem repetir o de outra
+      aplicação) e descrição opcional (até 280). O painel pede a senha do Admin
+      para confirmar, porque criar gera uma credencial.
+- [ ] Copiar, na hora, o **client ID**, o **endpoint de token** e o
+      **segredo**. O segredo aparece **uma única vez**: o Buteco guarda só o
+      hash. Se ele se perder, gera-se outro (ver
+      [Trocar o segredo sem parar](#trocar-o-segredo-sem-parar)).
+- [ ] Na aba **Agentes** da aplicação, liberar cada agente e marcar as
+      operações: **Enviar mensagem**, **Consultar task** e, se a aplicação for
+      usar webhook, **Notificação push** (ver
+      [O que a aplicação alcança](#o-que-a-aplicação-alcança)). A aplicação
+      nasce sem nenhum agente.
+- [ ] Entregar a quem integra, por um canal seguro: client ID, segredo,
+      endpoint de token, o `id` (GUID) de cada agente liberado e as operações
+      liberadas em cada um. O `id` do agente é o que aparece no endereço da
+      página dele no painel (`/agents/{id}`).
+
+### Feito pela aplicação externa
+
+- [ ] Guardar o client ID e o segredo num cofre de segredos, nunca no código
+      nem no repositório.
+- [ ] Pedir o token em `POST {URL}/connect/token`, com
+      `grant_type=client_credentials` e **sempre** `scope=buteco-api` (ver
+      [O token](#o-token)).
+- [ ] Reutilizar o token e renová-lo antes de vencer, sem pedir um por chamada
+      (ver [Uso do token](#uso-do-token)).
+- [ ] Opcional: ler o [AgentCard](#descoberta-do-agente-via-agentcard) do
+      agente, que é público, para conferir o endereço e o `tokenUrl`.
+- [ ] Enviar a mensagem com [`SendMessage`](#método-sendmessage) e guardar
+      `task.id` e `task.contextId`.
+- [ ] Acompanhar a task por [`GetTask`](#método-gettask) (operação Consultar
+      task) ou por [webhook](#push-notification-webhook) (operação
+      Notificação push), e ler a resposta em
+      [Onde está a resposta do agente](#onde-está-a-resposta-do-agente).
+- [ ] Tratar os erros de integração (ver
+      [Diagnóstico de erros na integração](#diagnóstico-de-erros-na-integração)).
+- [ ] Combinar com o Admin a troca do segredo antes de ele vencer (ver
+      [Trocar o segredo sem parar](#trocar-o-segredo-sem-parar)).
```

Origem:

- 1 a 80 aparados, único, descrição até 280: `ExternalApplicationFields.cs:14-24`;
  `applicationFields.ts:18-25`.
- senha para criar: `ExternalApplicationEndpoints.cs:23-26` e `:155`
  (`CallerPassword.RejectAsync`); tela `applicationsTexts.ts` (`DICA_SENHA_CRIAR`).
- segredo uma vez, só o hash: `applicationsTexts.ts:83-85`
  (`SEGREDO_SO_AGORA_DEPOIS`, `SE_SE_PERDER`); `CreatedCredentialCard.tsx:30-32`.
- nomes das operações: `applicationsTexts.ts:7-9`; códigos no filtro
  `ApplicationA2AFilter.cs:20-23`, `:120-122`.
- `id` do agente no endereço: rota `agents/:id` em `apps/frontend/src/app/routes.tsx:89`
  e `AgentDetailPage.tsx:236`. Ver Pendência P3.
- AgentCard público e `tokenUrl`: `A2A/AgentCardEndpoints.cs:23` e `:113`.

### E3. "A credencial: aplicação externa" (linhas 92–105)

```diff
 Um **Admin** do painel cadastra a aplicação em **Aplicações externas** (rotas
-`/applications/*` do `apps/api`). O Buteco gera:
+`/applications/*` do `apps/api`). A aba **Credencial e conexão** do detalhe da
+aplicação mostra o client ID, o endpoint de token, a lista de segredos com o
+estado de cada um (Ativo, Substituído, Revogado, Expirado) e um exemplo de
+chamada. O Buteco gera:
@@
 Cada segredo vale **1 ano**. Gerar um segredo novo deixa os anteriores valendo
 por mais **7 dias**, para a aplicação trocar sem parar; há no máximo **3
-segredos vivos** por aplicação. Revogar um segredo, ou desativar a aplicação,
-recusa o próximo pedido de token na hora.
+segredos vivos** por aplicação.
+
+Revogar um segredo recusa na hora o próximo pedido de token com ele; o token
+já emitido continua valendo até vencer (ver [O token](#o-token)). Para cortar
+o acesso na hora, desative a aplicação: a rota A2A passa a responder `404` já
+na requisição seguinte (ver [Desativar e reativar](#desativar-e-reativar)).
+
+#### Desativar e reativar
+
+**Desativar a aplicação revoga todos os segredos vivos dela**, na mesma
+operação. A partir daí:
+
+- o pedido de token responde `invalid_client`;
+- a rota A2A responde `404` **na hora**, mesmo para um token ainda no prazo
+  (ver [O que a aplicação alcança](#o-que-a-aplicação-alcança));
+- os agentes liberados ficam guardados.
+
+**Reativar não devolve os segredos.** A aplicação volta sem segredo válido: o
+Admin gera um segredo novo (com a senha) e o entrega, e a aplicação passa a
+usá-lo. O segredo antigo continua revogado. Os agentes liberados voltam a
+valer como estavam.
+
+#### Trocar o segredo sem parar
+
+1. O Admin gera um segredo novo na aba **Credencial e conexão** (pede a senha).
+   Nesse momento, **todo** segredo vivo anterior passa a **Substituído** e
+   vale até o que vier primeiro: o vencimento dele ou 7 dias a partir da
+   geração.
+2. A aplicação passa a usar o segredo novo dentro desse prazo.
+3. Antes de revogar o anterior, o Admin confere na lista de segredos da aba
+   **Credencial e conexão**, na coluna **Último uso**, que o segredo novo já
+   foi usado e que o último uso do anterior parou de avançar. O último uso é o
+   do último **pedido de token** com aquele segredo (não de cada chamada A2A),
+   gravado com resolução de 1 minuto; um segredo sem pedido aparece como
+   "Nunca usado".
+4. O anterior vence sozinho no fim do prazo, ou o Admin o revoga depois da
+   conferência do passo 3. A revogação recusa novos pedidos de token com ele
+   na hora; um token já emitido com ele vale até vencer.
+
+O limite é de **3 segredos vivos**, somando Ativo e Substituídos. Com 3 vivos,
+gerar outro é recusado até o Admin revogar um. Faça a troca **antes** do
+vencimento de 1 ano: com o segredo vencido, o pedido de token responde
+`invalid_client`, e a aplicação para até receber um novo.
```

Origem:

- estados na tela: `applicationsTexts.ts` (`ROTULO_ESTADO_SEGREDO`); exemplo de
  chamada: `ApplicationCredentialTab.tsx:291-324` (`curlDeConexao`).
- desativar revoga os vivos, na mesma transação:
  `ExternalApplicationEndpoints.cs:286-292` (`DeactivateAsync`) e o resumo em
  `:31-32`; tela `applicationsTexts.ts:93-95` (`confirmarDesativar`).
- `invalid_client` com aplicação desativada:
  `Identity/Clients/ButecoApplicationManager.cs:70`; testes
  `ExternalApplicationEndpointsTests.cs:249`, `:300`.
- `404` na hora: `ApplicationA2AFilter.cs:16-19`, `:85`.
- agentes guardados: `DeactivateAsync` não toca `external_application_agents`;
  tela `applicationsTexts.ts:93-95` e `:141`.
- reativar sem segredo: `ExternalApplicationEndpoints.cs:31-32` e
  `ActivateAsync` (`:300-320`, só `Activate()`); tela `REATIVADA`
  ("Gere um segredo para ela voltar a obter token").
- todos os vivos viram Substituído, prazo `min(vencimento, agora + 7 dias)`:
  `ExternalApplicationEndpoints.cs:364-370` (laço `Supersede`) e
  `ExternalApplicationSecret.cs:69-76`; tela `ATUAL_VALE_ATE_7_DIAS`.
- limite de 3 conta Ativo e Substituído: `GenerateSecretRefusalAsync`
  (`:399-402`, vivo = não revogado e não vencido, `409`); `applicationFields.ts`
  (`estaVivo`); tela `DICA_LIMITE`.
- vencido dá `invalid_client`: `ButecoApplicationManager.cs:86-87`; teste
  `ExternalApplicationIssuerTests.cs:141`.
- **(A1, corrigida na A3)** revogar não corta o token já emitido: o filtro da
  rota A2A confere só o vínculo e o `DeactivatedAt` da aplicação, sem olhar
  segredo (`ApplicationA2AFilter.cs:81-89`); a validação do JWT não consulta o
  banco (o doc, linhas 125-127, que sustentam **só** a parte de revogar); tela
  `applicationsTexts.ts:106-107` (`RODAPE_SEGREDOS`) e `:118-120`
  (`confirmarRevogar`).
- **(A1)** desativar corta na hora na rota A2A: `ApplicationA2AFilter.cs:16-19`
  e `:85` (a junção só aceita aplicação com `DeactivatedAt == null`). As
  linhas 125-127 do doc **não** sustentam esta parte; elas diziam o contrário
  e são corrigidas na E4.
- **(S1)** coluna "Último uso": `ApplicationCredentialTab.tsx:206` (cabeçalho)
  e `:236` (valor relativo, ou `NUNCA_USADO`, `applicationsTexts.ts:105`,
  "Nunca usado"). O uso é gravado no pedido de token, quando o segredo é
  validado: `ButecoApplicationManager.cs:92` (`RecordUseAsync`, `:96-105`),
  e só se o anterior tiver mais de `LastUseResolution` = 1 minuto
  (`:49`).

### E4. "O token": bullet da revogação (linhas 125–127) e subseção nova "Uso do token" (depois da linha 127)

Bloco 1, A3 da revisão: o bullet é o lugar único da regra da revogação (D2), e
perde o "ou da desativação".

```diff
-- **Revogar não corta o token já emitido.** Ele é validado pela assinatura,
-  sem consulta ao banco, e continua aceito até vencer — **no máximo 5 minutos**
-  depois da revogação ou da desativação.
+- **Revogar um segredo não corta o token já emitido.** Ele é validado pela
+  assinatura, sem consulta ao banco, e continua aceito até vencer — **no
+  máximo 5 minutos** depois da revogação. **Desativar a aplicação corta na
+  hora** na rota A2A: ela responde `404` já na requisição seguinte, mesmo com o
+  token ainda no prazo (ver
+  [O que a aplicação alcança](#o-que-a-aplicação-alcança)).
```

Origem do bloco 1: revogar, `ApplicationA2AFilter.cs:81-89` (o filtro não olha
segredo) e `applicationsTexts.ts:106-107`, `:118-120`; desativar,
`ApplicationA2AFilter.cs:16-19` e `:85`.

Bloco 2:

```diff
+#### Uso do token
+
+- **Reutilize o mesmo token** em todas as chamadas enquanto ele valer. Não
+  peça um token a cada chamada.
+- **Use o `expires_in` da resposta** para saber quando ele vence, em vez de
+  fixar 300 segundos no código.
+- **Renove antes de vencer, com margem** (por exemplo, 1 minuto antes), para
+  uma chamada não sair com um token que vence no caminho.
+- **Não há refresh token.** Renovar é pedir outro token com
+  `client_credentials`, como da primeira vez.
+- Se uma chamada voltar `401`, peça um token novo e repita **uma** vez. Se
+  voltar `401` de novo, o problema não é o prazo: ver
+  [Diagnóstico de erros na integração](#diagnóstico-de-erros-na-integração).
```

Origem:

- 5 min: `IdentityTokenLifetimes.cs:41`; posto no token em
  `ClientCredentialsTokenHandler.cs:65`.
- sem refresh token: o cliente só tem `client_credentials`
  (`ExternalApplicationEndpoints.cs:499-501`); teste
  `ExternalApplicationIssuerTests.cs:250` (`DoesNotContain("refresh_token")`).
- margem de 1 minuto como exemplo: D3.
- `401` com token vencido: o `apps/api` valida o prazo do JWT pelo
  `JwtBearer` (validação de prazo padrão, `ClockSkew` de 30 s em
  `Identity/Validation/IssuerTokenAuthentication.cs:73`), e a seção
  Autenticação já documenta o `401` sem token válido. A tolerância de 30 s não
  entra no doc: o cliente não deve contar com ela.

### E5. "O que a aplicação alcança" (linhas 132–135)

```diff
 A aplicação nasce sem nenhum agente. O Admin libera agentes para ela, com as
-operações de cada agente, pelas rotas `/applications/{id}/agents` (a tela em
-**Aplicações externas** é da #188; até lá, o roteiro pela API está em
-[deployment.md](<LINK: deployment.md#agentes-liberados-por-aplicação-externa-187, o mesmo de hoje>)):
+operações de cada agente, na aba **Agentes** do detalhe da aplicação, em
+**Aplicações externas**. Pela API, as rotas são `/applications/{id}/agents`; o
+roteiro sem o painel (automação, painel fora do ar) está em
+[deployment.md](<LINK: deployment.md#agentes-liberados-por-aplicação-externa-187, o mesmo de hoje>).
+Agentes alcançados por delegação não precisam ser liberados.
```

Origem: telas da #188 (`27e56f9`), `ApplicationAgentsTab.tsx`; rotas
`ExternalApplicationAgentEndpoints.cs`; alternativa já descrita em
`docs/deployment.md` (D1); delegação: `applicationsTexts.ts` (`DELEGACAO`) e o
parágrafo da delegação que o doc já tem.

### E6. "Push Notification (Webhook)" → "Como registrar" (depois da linha 353)

```diff
 Inclua `configuration.pushNotificationConfig` no mesmo `SendMessage` que
 cria a task — não existe (nem é necessária) uma chamada JSON-RPC separada
 para registrar o webhook depois de a task já existir.
+
+> **A aplicação externa precisa da operação Notificação push.** O
+> `SendMessage` com `pushNotificationConfig` só passa se o agente estiver
+> liberado para ela com **Enviar mensagem** e **Notificação push**. Sem a
+> segunda, a chamada **inteira** responde `403`, com corpo vazio, e **nenhuma
+> task é criada**: a mensagem não é aceita sem o webhook. Peça a operação ao
+> Admin, ou mande o `SendMessage` sem `pushNotificationConfig` e acompanhe a
+> task por [`GetTask`](#método-gettask).
```

Origem: `ApplicationA2AFilter.cs:20-21` e `:120-121` (`SendMessage` exige
`enviar-mensagem` e, com push, `notificacao-push`); o `403` sai em `:58-61`,
antes de `next(context)`, portanto antes do SDK criar a task.

### E7. Seção nova "Diagnóstico de erros na integração" (antes de "Erros do protocolo")

```diff
+## Diagnóstico de erros na integração
+
+Os erros de `/connect/token` vêm no formato OAuth (`{"error": "..."}`). Os
+`401`, `403` e `404` da rota A2A vêm **com corpo vazio**, antes do JSON-RPC.
+
+| onde | resposta | causa provável | o que fazer |
+| --- | --- | --- | --- |
+| `/connect/token` | `invalid_client` | client ID ou segredo errado; segredo revogado ou vencido; aplicação desativada | Conferir a credencial no cofre. Pedir ao Admin o estado na aba Credencial e conexão; se preciso, um segredo novo. Aplicação desativada: reativar **e** gerar segredo novo. |
+| `/connect/token` | `invalid_request` | escopo diferente de `buteco-api` (por exemplo, `buteco-inbox` ou `buteco-connectors`) | Mandar `scope=buteco-api`. |
+| rota A2A | `401` | sem `Authorization`; token vencido; token pedido **sem** `scope` (sai sem audiência) | Pedir um token novo com `scope=buteco-api` e repetir. |
+| rota A2A | `404` | agente não liberado para a aplicação; `id` errado ou de agente inexistente; aplicação desativada. A resposta é a mesma nos três casos | Conferir o `id`. Pedir ao Admin que confira a aba Agentes e se a aplicação está ativa. |
+| rota A2A | `403` | método fora das operações liberadas naquele agente: `SendMessage` sem Enviar mensagem, `GetTask` sem Consultar task, push sem Notificação push; ou método fora do contrato (`CancelTask`, `ListTasks`, streaming, push config, `GetExtendedAgentCard`), ou método desconhecido (recebe `403`, não `-32601`) | Pedir a operação ao Admin. Não usar métodos fora do contrato. |
+| `GetTask` / `SendMessage` com `taskId` | erro JSON-RPC `-32001` | task inexistente, de outra aplicação, do próprio Buteco ou da aplicação em outro agente | Usar o `task.id` que a própria aplicação recebeu, na rota do mesmo agente. |
+| `SendMessage` com `contextId` | erro JSON-RPC `-32602`, "Contexto não encontrado." | `contextId` que não é de uma conversa da aplicação naquele agente | Omitir o `contextId` para abrir conversa nova. |
+| `SendMessage` | task em `TASK_STATE_REJECTED` | agente liberado, mas sem condição de executar: inativo, sem provedor/modelo, provedor fora do ambiente da API ou modelo não habilitado na instalação (ver [Estados da Task](#estados-da-task-e-como-tratar-cada-um)) | Pedir ao Admin que confira o agente. |
```

Origem, linha a linha:

- `invalid_client`: `ButecoApplicationManager.cs:70` (desativada) e `:86-87`
  (revogado/vencido); testes `ExternalApplicationIssuerTests.cs:94`, `:140-141`,
  `:161`, `:173`.
- `invalid_request`: teste `ExternalApplicationIssuerTests.cs:229-238` (escopo
  de outro app); permissões `ExternalApplicationEndpoints.cs:501`.
- `401` sem `scope`: `ClientCredentialsTokenHandler.cs:19` (sem `scope`, sem
  `aud`); teste `ExternalApplicationIssuerTests.cs:261-263`
  (`WithoutScope_TheTokenHasNoAudience_AndTheApiAnswers401`); `401` sem token
  válido: linhas 78-80 do doc.
- `404` e `403`: `ApplicationA2AFilter.cs:16-23`, `:52-61`, `:118-124`.
- **(S2)** método desconhecido dá `403`, não `-32601`:
  `ApplicationA2AFilter.cs:36-37` e `:103-105` (o `MethodNotFound` do parse
  vira `false`). Corpo ilegível **não** entra na linha: segue para o SDK, que
  responde o erro JSON-RPC normal (`:107-111`).
- `-32001` e `-32602`: já documentados nas linhas 158-167 do doc (seção "O que
  a aplicação alcança"), da #187; spec `a2a-task-lifecycle`.
- **(A2)** `rejected` com as quatro causas da tabela de estados (linha 523 do
  doc): `A2A/EnqueueingAgentHandler.cs:43` (inativo), `:53` (sem
  provedor/modelo), `:67-72` (provedor não configurado ou modelo não
  habilitado). O "consulte `GET /agents/{id}`" da linha 523 não é copiado: a
  aplicação externa recebe `403` em toda rota fora da A2A (linha 143 do doc).

### E8. Índice

```diff
 ## Índice
 
+- [Checklist de integração](#checklist-de-integração)
 - [O endpoint](#o-endpoint)
@@
 - [Diagramas de fluxo](#diagramas-de-fluxo)
+- [Diagnóstico de erros na integração](#diagnóstico-de-erros-na-integração)
 - [Erros do protocolo](#erros-do-protocolo)
```

## Pendências (não confirmadas no código, fora do doc)

- **P1. `client_secret_basic`.** Não conferi se o `/connect/token` aceita a
  credencial no cabeçalho `Authorization: Basic`, além do corpo do formulário.
  O doc continua só com o corpo (`client_id` e `client_secret`), que é o que o
  painel mostra (`curlDeConexao`) e o que os testes usam.
- **P2. Aviso de vencimento do segredo.** Não encontrei aviso ao Admin antes
  de um segredo vencer. O doc não promete aviso; diz só que a troca deve ser
  feita antes de vencer.
- **P3. `id` do agente no painel.** A aba Agentes da aplicação não mostra o
  GUID do agente como campo copiável; ele está no endereço da página do
  agente. O doc diz isso. Se o dono quiser o GUID copiável na tela, vira issue
  de `apps/frontend`, fora desta change.
- **P4. Código de segundo fator.** O pedido de criação e o de gerar segredo
  aceitam `codigo` além da senha (`CreateApplicationRequest`,
  `GenerateSecretRequest`). O doc fala só em senha, porque o fluxo do código é
  do painel e não muda nada para quem integra.

## Risks / Trade-offs

- **O doc fica mais longo.** Mitigação: o checklist só aponta para as seções, e
  os números aparecem uma vez (D2).
- **Texto de tela citado pode mudar.** Os nomes das abas e operações vêm de
  `applicationsTexts.ts`; uma mudança de rótulo depois deixa o doc velho. É o
  mesmo risco de toda doc que cita tela; a origem fica registrada aqui.

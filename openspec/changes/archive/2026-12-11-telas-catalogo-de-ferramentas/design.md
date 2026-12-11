## Context

Fatia 6 da #340. O `apps/api` já tem tudo o que estas telas consomem (conferido em `57b8fb4`):

| o quê | onde | o que a tela usa |
|---|---|---|
| catálogo | `GET/POST /http-tools/`, `GET/PUT /http-tools/{id}`, `activate`/`deactivate`; `DELETE` é `405` | lista, cadastro, detalhe, edição, ativação |
| destino só do Admin | `PUT` com URL base ou URL de token mudada, ou entrada no OAuth, por quem não é Admin: `403` "Só o Admin altera a URL base e a URL de token de uma Ferramenta." | trava dos campos e cartão OAuth desabilitado |
| credencial presa ao destino | `OutboundCredentialBinding`: tipo trocado exige credencial; destino trocado mantém só para o Admin | os mesmos avisos do MCP |
| `oauthSendResource` | ausente vale `false` na Ferramenta (`true` no MCP) | padrão desligado no formulário |
| teste de token | `POST /http-tools/token-test` (só Admin, configuração no corpo); `POST /http-tools/{id}/token-test` (Admin e Operador, configuração salva); só obtém o token, nenhuma conexão à URL base | "Testar conexão" |
| motivos | `HttpToolTokenTestFailureReason`: `TokenEndpointBlocked`, `TokenEndpointUnavailable`, `OAuthClientRejected`, `TokenRequestRejected`, `TokenResponseInvalid`, `CredentialDecryptionFailed`, `Unknown` | lista própria da tela |
| operações | `GET /http-tools/{id}/operations`; cada parâmetro traz `secret` (o valor nunca volta) | o aviso dos segredos |
| agentes | `GET /agents`, cada agente com `httpTools: [{ id, operationIds }]` (#344) | coluna "Agentes", card e modal |
| execução | Ferramenta inativa não produz função; o vínculo continua (`http-tool-execution`) | texto do modal de desativação |
| OAuth na execução | `OAuthBearerHandler` no `HttpToolInvoker`: token em cache, renovado, e reenviado uma vez no 401 | nota da caixa do token |
| nginx | o bloco do `apps/api` já lista `http-tools`, com o desvio de navegação para o SPA | nada a mudar |

Não há fonte para a quantidade de operações por Ferramenta: `HttpToolResponse` não a tem, e a única forma hoje é uma
chamada de operações por linha (comentário da #344 na #347).

No `apps/frontend`, o bloco de autenticação mora no `McpServerForm` (899 linhas): cartões, campos, prévias e avisos,
com os utilitários `authTypeLabels`, `urlChanged`, `oauthRebind`, `oauthResource` e o `OAuthTokenFlowPreview` em
`features/mcp-servers/`. O `urlChanged.ts` é lido por um teste de outra pilha (`EdgeSpaceListAgreementTests`, acréscimo
A3 do seletor), e a lista de motivos do MCP pelo `McpFailureReasonWireAgreementTests` (A4).

Protótipo aprovado da #340 (link privado, descrito pelo dono no pedido desta change); as convenções de tela abaixo
(D9) são do dono e ainda não estão escritas no repositório.

## Goals / Non-Goals

**Goals:**

- Cadastrar, ver, editar, ativar e desativar uma Ferramenta pelo painel, com as quatro autenticações.
- Um bloco de autenticação só, consumido pelo MCP e pela Ferramenta, sem mudança visível no MCP.
- A tela reflete o que a API decide por papel (V2), sem decidir no lugar dela.
- O aviso dos segredos na troca da URL base (#343), o acordo dos motivos (#342) e a linha de `/http-tools` em
  `panel-roles` (D12 da #342).

**Non-Goals:**

- Operações, editor de endpoint, "O que o agente vê" e o modal "Testar" (#348). Esta change não reserva espaço para
  a tabela de endpoints no detalhe: a #348 acrescenta o card. O corpo da #347 fala em "tabela de endpoints só de
  leitura" no detalhe; o pedido do dono para esta change a deixa para a #348 (convenção 17).
- A aba Ferramentas do agente (#349).
- "Importar de OpenAPI" (fase 2 da #340): não aparece nesta change.
- Busca na lista: o protótipo descrito não a tem.
- Mudar as telas do MCP para as convenções novas de botão (D9): o MCP fica como está.

## Decisions

### D1. O bloco de autenticação sai para `components/outbound-auth/`

O bloco vai para `apps/frontend/src/components/outbound-auth/`, fora de qualquer feature, com os utilitários de que
depende, movidos por `git mv` com os testes deles:

- `OutboundAuthFields.tsx`: o `SectionLabel` "Autenticação", os cartões (`RadioCardOption`, 2 × 2 com o corte de
  480 px medido), o aviso de remoção, o nome do header, os campos OAuth na ordem de hoje, o campo de credencial com
  os avisos de troca de tipo e de destino dentro dele, escopo, audiência, a forma de autenticação do cliente, a caixa
  do `resource`, e as duas prévias;
- `outboundAuthRules.ts`: o que hoje está em closures do `McpServerForm` e decide o bloco: `typeChanged`,
  `destinationMoved` (o `urlMovedFor`), `keepsSavedCredential`, a mensagem de credencial obrigatória
  (`credentialError`), o `oauthPayload` e os obrigatórios do OAuth;
- `authTypeLabels.ts`, `urlChanged.ts`, `oauthRebind.ts`, `oauthResource.ts`, `OAuthTokenFlowPreview.tsx` e
  `types.ts` (`OutboundAuthType`, `OAuthClientAuthMethod`, os valores do bloco). `McpServerAuthType` e
  `McpOAuthClientAuthMethod` continuam exportados de `types/mcpServer.ts` como aliases, para nenhum consumidor do MCP
  mudar de import.

O bloco não conhece o `useForm` do consumidor por tipo concreto: recebe os valores, `getInputProps`,
`setFieldValue` e `fieldError` dos campos dele, e o estado salvo (tipo, URL, URL de token, client id). O teste de
conexão (botão, notas, resultado) **não** entra no bloco: os dois consumidores têm regras diferentes (D5).

**Textos por consumidor.** As frases que nomeiam o destino ("a Url do servidor MCP" × "a URL base"), a descrição e
o padrão da caixa do `resource`, o passo 2 e a nota da prévia do token e o marcador do `resource` vêm de um objeto
`OutboundAuthTexts` que cada consumidor declara inteiro (`mcpAuthTexts` em `features/mcp-servers/`,
`httpToolAuthTexts` em `features/http-tools/`). As frases do MCP são as de hoje, copiadas letra por letra; a
montagem de frase por pedaço foi recusada porque esconderia uma diferença de texto do MCP atrás de uma
concatenação. Frase que um consumidor não alcança não é declarada por ele (convenção 25): o aviso de URL mudada para
o Operador não existe na Ferramenta, porque o Operador não muda a URL (D2).

**Por que mover e não importar de `features/mcp-servers`:** a Ferramenta importando de dentro do MCP faria o MCP
ser dono de uma regra que é dos dois, e o próximo consumidor (canal? conector?) herdaria a dependência. Alternativa
recusada: copiar o bloco (convenção 2: segundo consumidor real é o gatilho da extração; a #340 decidiu, D5).

**Leitores cruzados que mudam de caminho:** `EdgeSpaceListAgreementTests` lê `urlChanged.ts` no lugar novo (só o
caminho), e o acréscimo A3 do seletor aponta para ele.

**Prova da extração:** `McpServerForm.test.tsx`, `McpServerEditPage.test.tsx`, `McpServerCreatePage.test.tsx` e os
testes dos utilitários movidos passam sem nenhuma asserção alterada (os dos utilitários mudam só o caminho de
import). Se algum precisar de asserção nova ou mudada, a change para (regra de parada).

### D2. Papéis no formulário da Ferramenta

A permissão nova `alterarDestinoFerramenta` (só Admin) entra em `auth/roles.ts`, ao lado de
`manterCredencialAoMudarUrl`; as duas são do Admin, mas dizem coisas diferentes, e uma não lê a outra.

- **Cadastro**: só o Admin (rota `/http-tools/new` na guarda `SO_ADMIN`; "Nova ferramenta" só para ele).
- **Edição pelo Operador**:
  - URL base e URL de token `disabled`, com a descrição "Só o Admin altera a URL base: ela decide para onde vão as
    chamadas e a credencial." e "Só o Admin altera a URL de token.";
  - o cartão OAuth `disabled`, com a nota "Entrar no OAuth acrescenta um destino: só o Admin.", quando o tipo
    **salvo** não é OAuth; com o tipo salvo OAuth, o cartão fica habilitado (voltar a ele depois de passar por outro
    cartão sem salvar é manter o destino gravado, que a API aceita);
  - sair do OAuth é liberado; o aviso de troca de tipo e a credencial obrigatória são os do bloco;
  - o client id continua editável; mudá-lo exige o secret, com o aviso de rebind do bloco ("Mudou o client id. …").
- **Edição pelo Admin**: tudo editável; troca de destino mantendo a credencial, com os avisos do Admin do bloco.

O `403` com `title` que a API devolver mesmo assim (papel do id token desatualizado) aparece como aviso da ação
(`panel-roles`, "O 403 na carga e na ação").

### D3. O aviso dos segredos na troca da URL base

A página de edição consulta `GET /http-tools/{id}/operations` só quando a sessão é Admin (o Operador não vê o aviso
e não paga a chamada), e conta as operações com pelo menos um parâmetro `secret`. O aviso aparece no Destino, logo abaixo da URL base, quando a URL base digitada difere da salva por `urlChanged` (a
comparação da API) e a contagem é maior que zero. Texto do dono (aprovação da proposta, 10/12/2026): "N operações têm
valor fixo secreto e continuarão enviando o segredo ao novo destino, junto com a credencial. Se o novo destino é outro
serviço, edite essas operações antes de salvar." (no singular: "1 operação tem valor fixo secreto e continuará
enviando o segredo ao novo destino, junto com a credencial. Se o novo destino é outro serviço, edite essa operação
antes de salvar."). É informativo: não bloqueia o salvar, como a decisão da #343 (o papel gravado decide, sem escolha
explícita).

Com a consulta das operações falha ou ainda carregando e a URL base mudada, a tela não sabe a contagem e não afirma
zero (convenção 13): "Não foi possível conferir se alguma operação tem valor fixo secreto. Se tiver, ela continuará
enviando o segredo ao novo destino."

Alternativa recusada: confirmação em modal no salvar. O dono aceitou os dois lugares; junto do campo aparece antes
de o Admin decidir, e não cria um passo a mais no caminho sem segredo.

### D4. `operationCount` na resposta da Ferramenta (`apps/api`)

`HttpToolResponse` ganha `operationCount` (inteiro), contado no banco: na lista, por subconsulta correlacionada no
mesmo `SELECT` (uma consulta, não N); no detalhe e nas respostas de escrita, pela mesma contagem. Um tipo de resposta
só para as rotas de Ferramenta, como hoje.

Alternativas recusadas: uma chamada de operações por linha (o dono vetou); um tipo de resposta próprio da lista
(dois tipos com os mesmos campos menos um, e o detalhe sem a contagem que a tela também quer mostrar no quadro de
configuração); derivar do `GET /agents` (conta operações vinculadas, não cadastradas).

Testes no `apps/api` (contra o Postgres do template, `ApiFactoryFixture`): lista com uma Ferramenta sem operação e
outra com duas; detalhe depois de criar e de excluir uma operação; o `PUT` e o `deactivate` devolvendo a contagem;
a lista continua uma consulta só (contagem de comandos do EF por um interceptor de teste, se já houver um; senão,
pelo log de comandos SQL capturado no teste).

### D5. "Testar conexão" da Ferramenta

Só aparece com o tipo selecionado OAuth, no formulário e no detalhe, e só obtém o token. O modo de teste da
Ferramenta é uma função própria (`tokenTestMode`), porque a do MCP não tem o caso do Operador:

| situação | rota |
|---|---|
| cadastro (só Admin) | `POST /http-tools/token-test` com os valores do formulário |
| edição, Admin, tipo OAuth salvo e mantido, secret em branco, sem rebind | `POST /http-tools/{id}/token-test`, com a nota da configuração salva |
| edição, Admin, secret digitado | `POST /http-tools/token-test` com os valores do formulário |
| edição, Admin, rebind e secret em branco | desabilitado, nota do Admin do MCP com "URL base" |
| edição, Admin, entrada no OAuth sem secret | desabilitado, "Para testar o tipo novo, informe a credencial nova." |
| edição, Operador, tipo OAuth salvo e mantido (com ou sem secret digitado, com ou sem client id mudado) | `POST /http-tools/{id}/token-test`, com a nota do dono "O teste usa a configuração salva. Salve as alterações para testar com elas." |

Antes de `POST /http-tools/token-test`, só os obrigatórios vazios (URL base, URL de token, client id, secret) são
barrados no cliente, com as mensagens nos campos e "Corrija os campos destacados antes de testar. Nenhuma requisição
foi feita."; um `400` da API vai para os campos. O resultado é inline, com a hora e "não fica guardado", como no MCP.

**Resultado e motivos: lista e textos próprios da Ferramenta.** `HttpToolTokenTestFailureReason` (união em
`features/http-tools/types/httpTool.ts`) e o `Record` `failureExplanations` em
`features/http-tools/components/TokenTestResultAlert.tsx`. Os cinco motivos de token partem dos textos do MCP, que
já falam só do servidor de autorização, e passam a ser da Ferramenta; os dois próprios:

- `CredentialDecryptionFailed` e `Unknown`: os textos que o MCP usa para os mesmos motivos (decisão do dono na
  aprovação da proposta), declarados de novo no `Record` da Ferramenta: "Não foi possível decifrar a credencial — a
  chave de criptografia do ambiente mudou desde que ela foi salva. Salve a credencial novamente." e "Falha
  desconhecida ao conectar ao servidor MCP.".

Valor fora da união: "Não foi possível obter o token.", com o valor como rótulo técnico e a `message` como detalhe,
nunca a explicação de outro motivo. Sucesso: "Token obtido" e "O servidor de autorização emitiu um token. Nenhuma
requisição foi feita à API da Ferramenta." (verdade pela spec: o teste não abre conexão à URL base).

Por que não compartilhar com o MCP: a lista do MCP tem motivos que não existem aqui (`AccessTokenRejected`,
`HostUnreachable`), e importá-la prenderia a Ferramenta ao enum do MCP; o teste de acordo cobriria uma cópia
(convenção 25; recusado pelo dono em 06/12).

### D6. Acordo dos motivos com a API

`HttpToolFailureReasonWireAgreementTests` no `Buteco.Api.Tests`, no molde do `McpFailureReasonWireAgreementTests`:
lê os dois arquivos reais do frontend, sem os comentários de linha, e compara com o texto que
`JsonSerializer.Serialize(reason, JsonSerializerOptions.Web)` escreve para cada membro, nomeando o motivo que falta ou
sobra. Entra no `scripts/selecionar-testes.py` como acréscimo A6 (`LEITOR_MOTIVOS_TOKEN_FERRAMENTA`, as duas fontes e o
filtro), em `LEITURAS_CRUZADAS`, na tabela esperada dos testes do seletor e no `docs/development.md`.

### D7. Lista, agentes e detalhe

- **Lista** (`/http-tools`): `DetailHeader` não; o cabeçalho da lista como o das outras listas, com "Ferramentas", a
  descrição curta "APIs REST que os agentes chamam como funções." e "Nova ferramenta" (Admin). Tabela no
  `SectionedCard` com: nome (link) e descrição abaixo, em tom secundário; URL base em monoespaçada; autenticação por
  `authTypeLabels`; "Endpoints" (`operationCount`); "Agentes" (contagem derivada, "Nenhum" com zero); status (badge
  ativo/inativo). Vazia: "Nenhuma ferramenta cadastrada." (com "Nova ferramenta" para o Admin). Falha de `GET /agents`:
  a coluna "Agentes" mostra `—`, e o resto carrega.
- **Agentes** (`agentsUsingHttpTool(agents, id)` em `features/http-tools/utils/`): os agentes cujo `httpTools` tem o
  id, com a quantidade de operações vinculadas. O tipo `Agent` ganha `httpTools: AgentHttpToolBinding[]`
  (`{ id, operationIds }`), obrigatório: o campo está na `main` desde a #344.
- **Detalhe** (`/http-tools/:id`): `DetailHeader` com voltar para "Ferramentas", nome, badge e descrição; ações à
  direita, só para Admin e Operador: Editar, "Testar conexão" (só com OAuth salvo) e Desativar (contorno vermelho) ou
  Ativar (sem confirmação). Corpo: quadro de configuração (URL base, timeout, limite da resposta, "Endpoints", e as
  linhas de autenticação do MCP com os mesmos rótulos, inclusive o `resource` "Enviado"/"Não enviado" e o secret
  mascarado "•••••••• cifrado, nunca devolvido pela API") e o card "Agentes que usam esta ferramenta" (nome com link,
  "N endpoints vinculados", estado do agente; vazio: "Nenhum agente usa esta ferramenta.").
- **Modal de desativação**: título "Desativar ferramenta", o texto do dono "As N funções desta ferramenta saem de todos
  os agentes na próxima execução. O cadastro e os vínculos continuam, e dá para ativar de novo.", com N o
  `operationCount` (uma: "A função desta ferramenta sai…"; zero: "Esta ferramenta não tem funções. O cadastro e os
  vínculos continuam, e dá para ativar de novo."), os agentes afetados pelo nome
  (ou "Nenhum agente usa esta ferramenta no momento."), e os botões "Cancelar" e "Desativar".
- **Sem exclusão**: nenhum "Excluir", e nenhum texto que relacione a falta de exclusão a segurança (convenção 13;
  D4 da #340). Asserção negativa nos testes do detalhe e do modal: não há "Excluir" nem "exclu" no texto.

### D8. Formulário da Ferramenta (`HttpToolForm`)

Três seções com `SectionLabel`: **Identificação** (Nome, obrigatório; Descrição, com a ajuda "Só para quem opera o
painel: não vai para o modelo."), **Destino** (URL base, obrigatória, monoespaçada; Timeout em segundos,
`NumberInput` 1–30, padrão 15, ajuda "De 1 a 30 s. Enquanto a chamada espera, a conversa do contato fica parada.";
Limite da resposta em caracteres, 1.000–20.000, padrão 8.000, ajuda "De 1.000 a 20.000. Acima do limite, a resposta é
cortada e o modelo é avisado.") e
**Autenticação** (o bloco de D1, com `httpToolAuthTexts`). Nos textos da Ferramenta, a caixa do `resource` vem
desmarcada, com a descrição "Desligado por padrão: o parâmetro resource é exigência da especificação MCP, não de API
REST. Ligue se o servidor de autorização pedir."; a prévia do token diz "2. E envia o
token obtido em cada requisição à API da Ferramenta", "O parâmetro resource é a URL base, sem a query." e "…trocado
quando a API da Ferramenta o recusa.", com o marcador `<url base>`. Fora da faixa, o cliente só barra o vazio; o formato e a
faixa são da API, e o `400` dela vai ao campo (`defaultTimeoutSeconds`, `responseMaxCharacters`, `baseUrl`). Os
textos de ajuda das faixas são afirmação sobre outro app (convenção 13), lidos na spec `http-tool-execution` (R8 e o
corte no stream), com GATILHO no comentário.

O envio segue as regras do bloco para a autenticação; a URL base vai como `baseUrl`; os limites sempre (no `PUT`, os
valores do formulário, que vêm pré-preenchidos com os gravados).

### D9. Convenções de tela do dono, nas telas da Ferramenta

- Formulário: ações no fim, alinhadas à esquerda: "Cadastrar" (ou "Salvar"), "Cancelar", "Testar conexão"
  (contorno azul, só OAuth).
- Detalhe: ações no cabeçalho, à direita: Editar, Testar conexão, Desativar (contorno vermelho); sem card de
  desativação no corpo.
- O botão diz só a ação ("Salvar", não "Salvar ferramenta"), exceto "Nova ferramenta".
- Lista sem quadros de contagem.

Ficam registradas em `docs/conventions.md` (seção do frontend) nesta change, para a #348 e a #349 seguirem. O MCP não
muda para elas (Non-Goals).

### D10. Navegação, rotas e `panel-roles`

- Item "Ferramentas" (`Wrench` do `lucide-react`) depois de "Servidores MCP", ativo em todo `/http-tools/*`, para os
  três papéis. O requisito de "Modelos" em `frontend-app-shell` lista a ordem completa, e muda com ele.
- Rotas: `/http-tools`, `/http-tools/:id` (todos), `/http-tools/new` (`SO_ADMIN`), `/http-tools/:id/edit`
  (`ADMIN_E_OPERADOR`).
- `panel-roles`: as duas linhas da guarda; na tabela do que o Leitor não vê, `/http-tools` ("Nova ferramenta") e
  `/http-tools/:id` ("Editar", "Ativar", "Desativar", "Testar conexão"); e o que o Operador não vê nem edita
  ("Nova ferramenta"; URL base e URL de token travadas; cartão OAuth desabilitado fora do OAuth).

### Árvore de pastas

```
apps/frontend/src/
  auth/roles.ts                                   (+ alterarDestinoFerramenta)
  app/routes.tsx                                  (+ rotas /http-tools)
  components/layout/AppShell.tsx                  (+ item Ferramentas)
  components/outbound-auth/                       (nova; D1)
    OutboundAuthFields.tsx        + .test.tsx
    outboundAuthRules.ts          + .test.ts
    OAuthTokenFlowPreview.tsx     + .test.tsx     (movido de mcp-servers/components)
    authTypeLabels.ts                             (movido de mcp-servers/utils)
    urlChanged.ts                 + .test.ts      (movido; lido pelo EdgeSpaceListAgreementTests)
    oauthRebind.ts                + .test.ts      (movido)
    oauthResource.ts              + .test.ts      (movido)
    types.ts
  features/mcp-servers/
    components/McpServerForm.tsx                  (consome OutboundAuthFields)
    components/McpServerTable.tsx, McpServerConfigCard.tsx   (import novo de authTypeLabels)
    utils/mcpAuthTexts.ts                         (os textos de hoje do MCP)
    types/mcpServer.ts                            (aliases dos tipos movidos)
  features/agents/types/agent.ts                  (+ httpTools)
  features/http-tools/                            (nova)
    api/httpToolsApi.ts           + .test.ts
    api/useHttpTools.ts           + .test.ts
    types/httpTool.ts                             (HttpTool, entradas, HttpToolTokenTestFailureReason)
    utils/httpToolAuthTexts.ts
    utils/agentUsage.ts           + .test.ts
    utils/secretOperations.ts     + .test.ts      (contagem de D3)
    utils/tokenTestMode.ts        + .test.ts      (D5)
    components/HttpToolForm.tsx   + .test.tsx
    components/HttpToolTable.tsx  + .test.tsx
    components/HttpToolConfigCard.tsx + .test.tsx
    components/HttpToolAgentsCard.tsx + .test.tsx
    components/TokenTestResultAlert.tsx + .test.tsx
    pages/HttpToolListPage.tsx    + .test.tsx
    pages/HttpToolCreatePage.tsx  + .test.tsx
    pages/HttpToolDetailPage.tsx  + .test.tsx
    pages/HttpToolEditPage.tsx    + .test.tsx
apps/api/
  src/Buteco.Api/HttpTools/Responses/HttpToolResponse.cs        (+ OperationCount)
  src/Buteco.Api/HttpTools/Queries/…, Commands/…                (a contagem)
  tests/Buteco.Api.Tests/HttpToolFailureReasonWireAgreementTests.cs  (nova; D6)
  tests/Buteco.Api.Tests/… (casos da contagem)
libs/OutboundDestinations.Tests/EdgeSpaceListAgreementTests.cs  (caminho novo)
scripts/selecionar-testes.py, scripts/tests/…                   (A3 novo caminho, A6)
docs/conventions.md, docs/development.md
```

Nada em `libs/`: o compartilhamento é dentro do `apps/frontend`.

### Testes

Unitários e de componente no `apps/frontend` (Vitest, Testing Library), para cada arquivo novo da árvore, com os
cenários das specs; e no `apps/api` (xUnit contra Postgres real) para a contagem e o acordo. Os cenários por papel
pedidos pela #347: Operador com destino travado e OAuth desabilitado; Admin com o aviso dos segredos (os quatro
casos da #347: N com segredo, sem segredo, URL igual, Operador); Leitor só lê (sem nenhuma ação de escrita na lista e
no detalhe, e acesso negado em `/http-tools/new` e `/http-tools/:id/edit` sem chamada ao servidor).

### Guardas (convenção 15), a partir do G94

| guarda | defeito reintroduzido | quem reprova |
|---|---|---|
| G94 | o bloco extraído com o `resource` ligado por padrão para a Ferramenta | teste do `HttpToolForm` |
| G95 | uma frase do MCP mudada no `mcpAuthTexts` (o aviso de Url do Admin) | teste existente do `McpServerForm` |
| G96 | o cartão OAuth habilitado para o Operador numa Ferramenta Bearer | teste do `HttpToolEditPage` |
| G97 | a URL base editável para o Operador | teste do `HttpToolEditPage` |
| G98 | o aviso dos segredos sem comparar com a URL salva (aparece com a URL igual) | teste do `HttpToolEditPage` |
| G99 | o aviso dos segredos para o Operador | teste do `HttpToolEditPage` |
| G100 | a contagem de segredos contando parâmetros em vez de operações | teste de `secretOperations` |
| G101 | com as operações falhando, o aviso omitido | teste do `HttpToolEditPage` |
| G102 | o teste não salvo usado pelo Operador com o secret digitado | teste de `tokenTestMode` |
| G103 | "Testar conexão" visível sem OAuth | teste do `HttpToolForm` e do detalhe |
| G104 | motivo novo só na API (membro acrescentado ao enum) | `HttpToolFailureReasonWireAgreementTests` |
| G105 | motivo desconhecido recebendo a explicação de outro | teste do `TokenTestResultAlert` |
| G106 | `operationCount` sempre zero | teste da contagem no `apps/api` |
| G107 | "Nova ferramenta" para o Operador | teste da lista |
| G108 | a rota `/http-tools/new` na guarda de Admin e Operador | teste de rotas/guarda |
| G109 | um "Excluir" no detalhe | asserção negativa do detalhe |
| G110 | o A6 fora do seletor | testes do seletor |
| G111 | o `EdgeSpaceListAgreementTests` lendo o caminho antigo | o próprio teste (arquivo inexistente) |

Cada guarda reintroduz só o defeito nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois.
Os G1–G93 rodam de novo na árvore da change; os que miram arquivo movido por D1 são reapontados e registrados.

## Risks / Trade-offs

- [A extração muda o MCP sem ninguém ver] → os testes do MCP sem asserção alterada (regra de parada); G95 prova que
  eles pegam uma frase mudada; conferência visual do MCP na homologação (convenção 14).
- [O bloco ganha parâmetros demais e vira um segundo formulário] → o teste de conexão fica fora (D1); os textos são
  um objeto declarado por inteiro, não flags; se o bloco precisar saber o nome do consumidor, a extração está errada
  e volta ao design.
- [O id token do Operador está desatualizado e a tela libera o destino] → a API recusa com `403`; a tela mostra o
  aviso da ação (`panel-roles`).
- [O aviso dos segredos afirma uma contagem velha] → a contagem é da consulta feita ao abrir a edição; uma operação
  criada noutra aba depois disso não entra. Aceito: o aviso é informativo e a API não depende dele. Sem a consulta, o
  texto neutro (D3).
- [`operationCount` vira consulta N+1] → subconsulta no mesmo `SELECT`, com teste que conta os comandos.
- [Os textos de ajuda das faixas ficam falsos] → GATILHO no comentário apontando a spec `http-tool-execution`.
- [A nota da prévia do token afirma o comportamento do worker] → lida em `HttpToolInvoker` e `OAuthBearerHandler`,
  com GATILHO.

## Migration Plan

Sem migração de banco: `operationCount` é calculado. O frontend novo depende do campo; os dois sobem juntos
(mesmo PR, mesmo deploy). Reversão: reverter o PR.

## Open Questions

Nenhuma. Os textos foram fixados pelo dono na aprovação da proposta (10/12/2026). Dois casos que o texto aprovado não
cobre foram decididos aqui, no mesmo tom: o aviso neutro dos segredos com as operações indisponíveis (D3) e o modal
de uma Ferramenta sem nenhuma operação (D7).

## Divergências da implementação

Registradas pela convenção 9, na ordem em que apareceram.

1. **D1, os adaptadores do MCP.** O `oauthRebind.ts` e o `OAuthTokenFlowPreview.tsx` não saíram de
   `features/mcp-servers`. Eles viraram adaptadores das versões compartilhadas (`destinationRebind.ts` e
   `OAuthTokenFlowBox.tsx`, em `components/outbound-auth/`), que passam os rótulos e os textos do MCP. Assim, os
   testes deles continuam onde estavam, sem nenhuma linha mudada; a prova da extração ficou mais forte que "sem
   asserção alterada". Só os utilitários puros (`urlChanged`, `oauthResource`, `authTypeLabels`) mudaram de lugar, e
   os dois testes movidos têm o mesmo hash de blob do original.
2. **D1, as linhas do quadro de configuração.** Também foram extraídas (`OutboundAuthConfigRows`, com o `ConfigRow`):
   o quadro do detalhe da Ferramenta repetiria as mesmas linhas de autenticação do MCP. O DOM do MCP não mudou, e os
   testes do `McpServerConfigCard` passaram sem mudança.
3. **D1, a interface do bloco.** O `setFieldValue` genérico do desenho não passou no `tsc` (o `FormPathValue` do
   Mantine não estreita pelo tipo da chave). Ele virou duas funções explícitas, `onAuthTypeChange` e
   `onClientAuthMethodChange`, e o `getInputProps` devolve o `GetInputPropsReturnType` do próprio Mantine.
4. **D7, o `httpTools` do agente.** É **opcional** no tipo, e não obrigatório. Os 59 fixtures de agente de 29
   arquivos de teste anteriores à #344 não têm a chave, e torná-la obrigatória mudaria todos eles, inclusive testes do
   MCP. É o mesmo tratamento dos campos OAuth do `McpServer`: ausente e vazio são lidos igual.
5. **D4, os testes da contagem.** Ficaram numa classe própria sobre a `ApiFactoryFixture` (banco do template, como
   pede a #354), porque é ela que tem o `SqlCapture`; a `HttpToolTestFixture` do catálogo não tem. O detalhe e as
   respostas de escrita contam numa segunda consulta (`HttpToolResponse.OperationCountOf`); só a lista conta na mesma.
6. **D2, a permissão.** O `alterarDestinoFerramenta` decide também "Nova ferramenta" e o teste de token não salvo:
   são as três ações que a API reserva ao Admin pelo mesmo motivo (escolher o destino).
7. **Árvore, arquivos a mais:**
   - em `components/outbound-auth/`: `destinationRebind.ts`, `OAuthTokenFlowBox.tsx` e `OutboundAuthConfigRows.tsx`;
   - em `features/http-tools/`: `utils/deactivationText.ts` (o lint recusa função exportada num arquivo de
     componente), `pages/fieldErrors.ts`, `pages/HttpToolActionError.tsx` (o `403` com `title` no aviso da ação) e
     `test/fixtures.tsx`.
8. **D7, o rótulo de estado.** A badge da Ferramenta diz "Ativa" e "Inativa", no feminino; o MCP continua com "Ativo"
   e "Inativo".

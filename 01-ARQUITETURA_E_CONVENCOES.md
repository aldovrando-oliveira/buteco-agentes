# Buteco Agentes — Arquitetura e Convenções

> Documento de referência estável. Atualizar só quando uma decisão
> arquitetural nova mudar algo aqui descrito — não a cada change aplicada
> (isso vai no arquivo de histórico/status, separado).

## O que é

Plataforma multi-agente com protocolo A2A (Agent-to-Agent), permitindo
cadastrar agentes de IA, vinculá-los a ferramentas externas (MCP),
delegação entre agentes, e integração com canais de entrada reais
(WhatsApp via WAHA, Telegram) através de um CRM mínimo de contatos e
sessões.

Workflow de desenvolvimento: spec-driven via OpenSpec
(`/opsx:explore` → `/opsx:propose` → revisão → `/opsx:apply` →
`/opsx:sync` → `/opsx:archive`). Specs vivos em
`openspec/specs/{capability}/spec.md`.

## Os cinco apps

| App | Papel | Stack | Banco |
|---|---|---|---|
| `apps/api` | CRUD de agentes, catálogo MCP, delegação, protocolo A2A (`SendMessage`/`GetTask`), AgentCard, push notification (emissor), login do operador e emissão de token, emissor OIDC (discovery, JWKS, token) | .NET 10, ASP.NET Core Minimal API, OpenIddict 7.7.2 (servidor), CQRS via `Mediator.Abstractions`+`SourceGenerator` v3.0.2, EF Core+Npgsql, `RabbitMQ.Client` (publisher), pacote `A2A` | Postgres compartilhado com `apps/workers` (mesmas tabelas, dois `AppDbContext` mantidos sincronizados por disciplina, não por schema separado) |
| `apps/workers` | Executa tasks: chama o LLM, resolve tools MCP, executa delegação, dispara push notification | .NET 10 Worker Service, `Microsoft.Agents.AI` 1.15.0 (`ChatClientAgent`, `Compaction`), EF Core mirror, consumidor RabbitMQ | Mesmo Postgres de `apps/api` |
| `apps/frontend` | UI de gestão (agentes, MCP, delegação, canais), tela de login, sessões e histórico de conversa por canal | React 19.2+, TypeScript, Vite, Mantine v9, `react-router` v8, `@tanstack/react-query` v5, `react-markdown`+`remark-gfm`, Vitest+Testing Library | — |
| `apps/connectors` | Conectores de provedor de arquivos para bases de conhecimento: navegar, descrever pasta, listar a raiz (suportados e ignorados com motivo), entregar markdown. Google Drive por service account | .NET 10 Minimal API, REST ao Google sem biblioteca do provedor | — |
| `apps/inbox` | Catálogo de canais de entrada, CRM (Contact/Session), histórico de mensagens, orquestrador de debounce, adapters de canal (WAHA, Telegram) | .NET 10 Minimal API, CQRS próprio (Mediator), EF Core | Postgres **próprio** (`buteco_inbox`), isolado — sem tabela em comum com `apps/api`/`apps/workers` |

Isolamento estrito entre apps: nenhum `ProjectReference` cruzado.
Referências entre domínios de apps diferentes são sempre validadas via
HTTP (ex. `apps/inbox` valida `AgentId` chamando `GET /agents/{id}` em
`apps/api`), nunca por FK direta. Essas chamadas HTTP entre apps são
autenticadas (ver "Autenticação", abaixo).

## Modelo de domínio (estado atual)

**`Agent`** (`apps/api`): `Name`, `Instructions`, `IsActive`, `Provider`/
`Model` (nullable — agente "precisa de reconfiguração" quando nulos),
`Description` (nullable), `Skills` (jsonb, `{ Name, Description? }`),
vínculos N:N: `McpServers` (via `AgentMcpServer`, com `AllowedTools`
jsonb por vínculo), `DelegatesTo` (via `AgentDelegation`, **unidirecional**
— A→B não implica B→A), `KnowledgeBases` (via `AgentKnowledgeBase`) e as operações
de Ferramenta (via `AgentHttpToolOperation`).

**`McpServer`** (`apps/api`): `Name`, `Description`, `Url`, `AuthType`
(`None`/`BearerToken`/`CustomHeader`/`OAuthClientCredentials`), `EncryptedCredential` (AES-GCM) e
`AuthHeaderName` (em claro, só no `CustomHeader`: o nome do header em que a
credencial vai crua, sem `Authorization`). A credencial que vai num header
(`BearerToken` e `CustomHeader`) só aceita caractere de `0x20` a `0x7E`, sem espaço nas
pontas, na escrita (#167); a salva antes da regra é reconferida no uso, nos dois apps,
pelo conjunto de caracteres, e a que reprova não sai: o servidor fica de fora com o motivo
`SavedCredentialInvalid` e o evento `McpServerSavedCredentialRejected`, sem o valor
(`mcp-credencial-valor-validado`). A credencial está vinculada ao tipo e à
URL para os quais foi informada: trocar entre `BearerToken` e `CustomHeader` exige
credencial nova (`mcp-autenticacao-header-customizado`, #160), e, com o tipo
mantido, qualquer mudança da `Url` também exige, comparada como texto, só sem os
espaços das pontas (`mcp-edicao-servidor-url`, #316), **salvo para o Admin pelo papel
gravado** (relido do banco na requisição, não o claim do token), que troca a `Url`
mantendo a credencial, com uma linha `Information` no log do `apps/api` (quem e as
origens anterior e nova, sem caminho nem query). Token sem usuário e usuário inativo
seguem a regra geral (`mcp-url-credencial-por-papel`, #324). O tipo
`OAuthClientCredentials` (`mcp-autenticacao-oauth-client-credentials`, #161) guarda a
configuração em seis colunas anuláveis, nulas nos outros tipos (`OAuthTokenUrl`,
`OAuthClientId`, `OAuthScope`, `OAuthClientAuthMethod`, `OAuthAudience`,
`OAuthSendResource`), em claro e devolvidas pela API, e o `client_secret` em
`EncryptedCredential`, como os outros tipos. Na edição, a mesma regra por papel vale
para os três campos de destino (a `Url`, a URL de token e o client id): o Admin pelo
papel gravado mantém o secret, com o evento `McpServerOAuthTargetChangedSecretKept`
no log; os demais recebem 400. O token nunca é gravado: o `apps/api` pede um novo a
cada conexão, e o `apps/workers` o guarda só em memória, por servidor.

**Onde moram as regras da autenticação de saída** (`autenticacao-de-saida-compartilhada`,
#341): fora do domínio MCP, para as Ferramentas (#340) usarem as mesmas, numa pasta
`OutboundAuth/` em cada app, que não importa nada do MCP. No `apps/api`: os tipos
(`OutboundAuthType`, `OAuthClientAuthMethod`, `OAuthClientCredentialsSettings`,
`OutboundAuthConfiguration`, com `TargetId` no lugar do id do servidor), as regras de
entrada (`OutboundAuthHeaderRules`, `OAuthClientCredentialsRules`), a validação
(`OutboundAuthValidation`, com o padrão do envio do `resource` como parâmetro: `true` no
MCP), a decisão de limpar a credencial (`OutboundCredentialBinding`), a política do Admin
(`UrlChangeCredentialPolicyResolver`) e a montagem dos headers (`OutboundAuthHeaders`). A
entidade `McpServer`, os endpoints e o tester ficam no MCP e chamam a pasta. Desde a
`catalogo-de-ferramentas` (#342), o **cliente de token** do `apps/api` também está lá
(`OAuthTokenClient`), com motivos neutros (`OAuthTokenFailureReason`) que cada cadastro
traduz por nome para o seu enum de fio, e um `OAuthTokenCaller` que diz por qual
`HttpClient` o pedido sai e com que frase a mensagem de falha termina: o MCP continua
com `McpOAuthToken` e "Nenhuma requisição foi feita ao servidor MCP."; a Ferramenta usa
`HttpToolOAuthToken`, sem fecho. O prefixo `Mcp-` no nome do header é reservado só no MCP
(`ValidateHeaderName(name, reserveMcpPrefix)`); o resto da lista reservada, `Host`
inclusive, vale para os dois. No `apps/workers`: um cache de token singleton (`OAuthTokenCache`) e o
handler de Bearer (`OAuthBearerHandler`) que recebem um alvo (`OAuthTarget`: chave com
catálogo e id, configuração do pedido e impressão da configuração gravada); o MCP monta o
seu em `McpOAuthTargets`, com o catálogo `"McpServer"`. O nome do `HttpClient` do pedido de
token continua `McpOAuthToken`, porque entra na categoria de log.

**`HttpTool`** (`apps/api`, a "Ferramenta" da tela; `catalogo-de-ferramentas`, #342, fatia 1
da #340): uma API REST cadastrada para virar funções dos agentes. `Name`, `Description` (só
para o operador; nunca vai ao modelo), `BaseUrl`, a autenticação com as mesmas colunas e
regras do `McpServer` (as quatro opções, credencial em `EncryptedCredential`, presa à URL base
e, no OAuth, à URL de token e ao client id), `DefaultTimeoutSeconds` (1 a 30, padrão 15: a
chamada segura o `ConversationContextLock` da conversa), `ResponseMaxCharacters` (1.000 a
20.000, padrão 8.000) e `IsActive`. Tabela `http_tools`. Três diferenças do MCP: o `resource`
do OAuth vem **desligado** por padrão; o prefixo `Mcp-` é aceito no header; e **o destino é
decisão do Admin** pelo papel gravado: cadastrar, trocar a URL base, entrar no OAuth ou trocar
a URL de token, e testar o token de uma configuração não salva. O Operador recebe `403` e nada
é gravado; sair do OAuth ele pode (V2 da #340, advisory `GHSA-3j3v-pm5v-5jqv`). A credencial é
cifrada com chave **própria**, `HttpTools:CredentialEncryptionKey`, conferida no boot (presente,
32 bytes, distinta das outras chaves). Só se desativa ("Exclusão: catálogo × conteúdo"). O
teste de token (`POST /http-tools/{id}/token-test`) obtém o token pelo client
`HttpToolOAuthToken`, sem nenhuma conexão à URL base, e responde com os motivos de
`HttpToolTokenTestFailureReason`. A resposta traz `operationCount`, a quantidade de operações
gravadas, contada no banco e, na lista, na mesma consulta (é a coluna "Endpoints" do painel; #347).
Operações, vínculo, execução e telas: #343 a #349.

**Execução das Ferramentas** (`apps/workers`; `execucao-de-ferramentas`, #345, fatia 4 da #340): o worker
lê as três tabelas por espelhos somente-leitura (enum desconhecido lido como ausente; a cópia do
`FunctionName` do vínculo só como propriedade-sombra: a execução usa o nome da **operação**) e decifra
a credencial e os valores secretos com a mesma `HttpTools:CredentialEncryptionKey`, conferida também
no boot do worker. Cada operação vinculada de Ferramenta **ativa** vira uma `AIFunction` cujo nome,
descrição e schema são, campo a campo, os de `HttpToolFunctionProjection` (o que a prévia mostra). O
que não se adivinha lendo o código:

- **A linha salva é reconferida antes de entrar no conjunto**, sem rede: o que reprova tira a
  Ferramenta inteira ou só a função, com `Warning` de evento fixo (`HttpToolSavedConfigurationRejected`,
  `HttpToolSavedCredentialRejected`, `HttpToolOperationRejected`, faixa 5200) e só id, nome da função e
  motivo. Um parâmetro de header que passou a ter o nome do header da autenticação tira a função (a
  recusa na edição da Ferramenta é a #365).
- **A montagem da requisição, a conferência dos argumentos e a resposta → texto são da
  `libs/HttpToolContract`**, que o "Testar" (#346) usa igual: cada valor de path vira **um** segmento
  escapado (`..`, `.` e vazio são argumento inválido), a URL montada é reconferida
  contra a base, e o texto ao modelo é `HTTP <status>` + o corpo só em 2xx/4xx JSON UTF-8; o resto é
  texto fixo, sem corpo. O argumento inválido volta ao modelo como resultado da função, sem repetir
  valor nem nome não declarado.
- **Um prazo só por chamada** (1 a 30 s) cobre token, conexão, resposta e leitura do corpo, e é o que
  libera o `ConversationContextLock`. O limite é por chamada, não por execução (pior caso: 40 rodadas
  do `FunctionInvokingChatClient` × as chamadas de cada rodada × 30 s).
- **Segredos ecoados pela API saem do texto** (`[segredo omitido]`, a forma literal e a escapada em
  JSON; não pega base64, URL-encoding nem trecho parcial). A chamada é registrada pelo nome da
  função e pela Ferramenta (`HttpToolInvoked`), **nunca pelo id da operação**: é a condição da
  exclusão real da operação.

**"Testar" da operação** (`apps/api`; `testar-operacao`, #346, fatia 5 da #340): `POST /http-tools/{id}/operations/test`
(rascunho de operação nova) e `POST /http-tools/{id}/operations/{operationId}/test` (rascunho sobre a salva, que mantém o
segredo gravado), de Admin e Operador. Chama a API de verdade e devolve a requisição enviada (credencial, token e
segredos mascarados), a resposta da API (com o limite no stream e a omissão de segredo; binário não é mostrado) e o
texto exato que voltaria ao modelo. O que não se adivinha lendo o código:

- **O destino é sempre o da Ferramenta salva.** O pedido só aceita `operation`, `arguments` e `confirmSideEffects`;
  qualquer outro campo, na raiz ou dentro do rascunho, é `400` para todos os papéis. Por isso o Operador testa: ele não
  escolhe o host (V2). O corpo de um 5xx mostrado ao operador é do mesmo host aprovado, e o texto ao modelo continua o
  fixo.
- **A leitura da resposta tem três passos na lib** (decidir, ler a janela, compor): a execução não lê o que não entrega,
  o teste lê sempre com o mesmo teto, e os dois compõem o texto ao modelo pela mesma função. O acordo
  (`HttpToolTestExecutionAgreementTests`) compara os dois caminhos contra o mesmo servidor, um caso por linha do V1.
- **`POST`, `PUT` e `PATCH` exigem `confirmSideEffects`**; o argumento inválido é `200` com o desfecho e os campos,
  sem nenhuma requisição; o token OAuth é novo a cada teste (o `apps/api` não tem cache de token); e o teste não entra
  em histórico de agente, só numa linha de log (`HttpToolOperationTested`) com quem testou e sem o id da operação.

**Telas do catálogo de Ferramentas** (`apps/frontend`; `telas-catalogo-de-ferramentas`, #347, fatia 6 da #340):
lista, cadastro, detalhe, edição, ativação e desativação em `features/http-tools/`, com o menu "Ferramentas". O que não
se adivinha lendo o código:

- **O bloco de autenticação é um só para o MCP e a Ferramenta**, em `components/outbound-auth/` (cartões, campos,
  avisos de troca de tipo e de destino, prévias, as regras que decidem o que a tela mostra e envia, e as linhas do
  quadro de configuração). As frases que mudam de um para o outro vêm de um objeto de textos declarado por inteiro em
  cada feature (`mcpAuthTexts`, `httpToolAuthTexts`); o teste de conexão fica fora do bloco, porque as regras dele são
  diferentes nos dois. O `oauthRebind` e o `OAuthTokenFlowPreview` do MCP continuam, como adaptadores dos
  compartilhados com os textos do MCP.
- **A tela reflete o destino do Admin, sem decidir por ele**: para o Operador, a URL base e a URL de token ficam
  travadas, o cartão OAuth fica desabilitado fora do OAuth, e o teste de token usa sempre a configuração salva (o não
  salvo é `403` para ele). A recusa continua da API, e o `403` com `title` aparece no aviso da ação.
- **O aviso dos segredos** aparece para o Admin que troca a URL base quando alguma operação tem valor fixo secreto,
  contando as operações pela lista de `GET /http-tools/{id}/operations`; sem a lista, um aviso neutro, que não afirma
  zero.
- **Os motivos do teste de token** são uma lista própria da tela, sem ler a do MCP, amarrada ao enum da API pelo
  `HttpToolFailureReasonWireAgreementTests` (acréscimo A6 do seletor).

**As telas da operação** (`apps/frontend`; `telas-da-operacao`, #348, fatia 7 da #340): a tabela "Endpoints" no
detalhe da Ferramenta (para os três papéis; o Leitor só lê), e, para Admin e Operador, o editor de endpoint em
`/http-tools/{id}/operations/new` e `.../{operationId}/edit`, com "O que o agente vê", "Testar" e "Excluir" no
cabeçalho. O princípio é **a tela não recalcula o que a API faz**: a prévia, o teste e as validações são da API, sobre
o rascunho do editor; a tela barra só o vazio do path, do nome e da descrição, e o erro que vale é o `400` da API, no
campo (`parameters[i].<campo>` na célula da linha; o prefixo `operation.` do teste sai antes). O que não se adivinha
lendo o código:

- **A ordem das chaves é contrato**: o body da operação e a `function` da prévia são lidos por um parser próprio
  (`utils/orderedJson.ts`), porque o `JSON.parse` põe na frente as chaves numéricas; o body sai da mesma árvore.
- **O segredo gravado nunca chega à tela**: o campo fica vazio com "Gravado · digite para trocar", e salvar sem tocar
  manda o parâmetro secreto **sem** a chave `fixedValue`, que o `PUT` da #343 lê como "manter". A API aceita também
  `""` como "manter"; só a tela impede o vazio. Desmarcar "Secreto", passar a Modelo ou remover a linha descarta o
  segredo, com o aviso "Descartar valor secreto?" antes do `PUT`. O `HttpToolOperationSecretKeptWireAgreementTests`
  envia o corpo real da tela (o fixture `test/operationPutSecretKept.json`) e prova pela rota de teste que o segredo
  continua valendo (acréscimo A8 do seletor).
- **A tela não mostra se a execução está recusando uma função**: a API não expõe os motivos da reconferência da
  #345, que ficam no log do worker. A prévia diz de que a função depende para chegar ao agente; as regras que dependem
  do cadastro reaparecem pela validação da API ao prever, testar ou salvar.
- **"Testar" num POST, PUT ou PATCH** exige a caixa "Entendo que esta chamada cria ou altera dados de verdade",
  desmarcada a cada abertura; sem ela, nenhuma chamada sai. Os onze desfechos têm título e nota numa lista própria da
  tela, amarrada ao enum pelo `HttpToolOperationTestOutcomeWireAgreementTests` (acréscimo A7 do seletor).

**A aba Ferramentas do agente** (`apps/frontend`; `aba-ferramentas-do-agente`, #349, fatia 8 da #340): a aba tem duas
seções, "Servidores MCP" (a de antes) e "Ferramentas", que vincula operações pelo `PUT /agents/{id}/http-tools` da
#344. O `AgentToolsTab` é o dono das duas; o carregamento e o erro da seção Ferramentas são dela, e os do catálogo MCP
continuam no `AgentDetailPage`. O que não se adivinha lendo o código:

- **O vínculo é por função, e a caixa da Ferramenta é "marcar todas"**: marcada com todas as funções, desmarcada com
  nenhuma, intermediária com parte. A Ferramenta marcada sem função (a divergência do protótipo da #344) não existe na
  tela. O "M" do "N de M selecionadas" vem do `operationCount`; com a lista lida, vale a lista. As funções das
  Ferramentas já vinculadas são buscadas ao abrir a aba; as das outras, só ao expandir ou marcar.
- **Edição exclusiva entre as seções (V5)**: enquanto uma seção tem alteração não salva, a outra fica travada, com uma
  nota no topo. A barra é uma só, com os textos da seção em edição e "Salvar vínculo" nas duas (a troca para "Salvar"
  é da #376), e um `PUT` por seção.
- **A colisão entre Ferramentas é vista antes do `PUT`** (V3): entre as funções marcadas cujas listas foram lidas,
  mesmo nome em duas Ferramentas (sensível a caixa, inativa contando) mostra o aviso e o selo "Nome repetido" e
  desabilita o "Salvar vínculo". O `400` da API, se vier, é mostrado como veio. A colisão com tool MCP, de conhecimento
  ou de delegação **não** é calculada: o dedupe do `apps/workers` renomeia, e a seção mostra uma nota fixa, sem
  afirmar o nome final.
- **O contador da aba soma cadastros vinculados** (V4): servidores MCP mais Ferramentas com pelo menos uma função
  vinculada, do agente salvo.
- **Limitação conhecida (D2)**: enquanto o catálogo MCP carrega ou se ele falha, a aba inteira mostra o estado dele, e
  a seção Ferramentas some junto.

**`AgentHttpToolOperation`** (`apps/api`; `vinculo-agente-operacao`, #344, fatia 3 da #340): vínculo
N:N entre `Agent` e a operação da Ferramenta (`HttpToolOperation`, #343). `AgentId`, `OperationId` e
uma cópia do `FunctionName` da operação, que existe **só** para o índice único `(AgentId,
FunctionName)`: é ele que recusa duas Ferramentas do mesmo agente com função de mesmo nome (V3 da
#340), no `PUT /agents/{id}/http-tools` e no renomeio da operação, com a violação traduzida em `400`.
A recusa é do banco, sem bloqueio global: o `PUT` trava o agente (`FOR UPDATE`) e lê as operações em
`FOR SHARE`, e o renomeio trava a operação e atualiza a cópia na mesma transação. O que não se
adivinha lendo a tabela:

- **O vínculo é por operação, explícito.** Não existe "Ferramenta vinculada" gravada: ela é derivada
  (pelo menos uma operação vinculada). Operação criada depois numa Ferramenta já usada **não** entra
  sozinha no agente. Divergência do protótipo registrada para a #349: a Ferramenta marcada sem
  nenhuma função não é representável.
- **Ferramenta inativa continua vinculável e vinculada**, e conta na colisão (volta a valer na
  reativação); quem a ignora é a execução (#345). Operação não tem estado inativo.
- **FKs em `Cascade` nos dois lados.** A da operação é alcançada pela exclusão real dela (#343); a do
  agente continua inerte (`Agent` não tem rota de exclusão).
- **Colisão com tool MCP, conhecimento e delegação não é conferida aqui**: `__` é proibido no nome da
  função (#343), e o resto é do `ToolNameDeduplicator` da execução (#345), com as Ferramentas por
  último (D2 da #340).
- `AgentResponse.httpTools` é `[{ id, operationIds }]`, na ordem do catálogo de Ferramentas e da lista
  de operações, sem nome: nome, URL, estado e o total de operações vêm de `GET /http-tools` e
  `GET /http-tools/{id}/operations`.

**`Channel`** (`apps/inbox`): `ChannelType` (string aberta, validada em
runtime contra adapters efetivamente registrados via DI — não enum
fechado), `Name`, `EncryptedCredentials` (AES-GCM, chave própria de
`apps/inbox`, shape opaco que varia por `ChannelType`), `AgentId` (Guid
opaco, validado via HTTP contra `apps/api`), `IsActive`, `WebhookUrl`
(computada, nunca persistida).

**`Contact`/`Session`** (`apps/inbox`, CRM): `Contact` identificado por
`(ChannelId, ExternalId)` único — mesmo `ExternalId` em canais diferentes
gera `Contact`s distintos, sem unificação de identidade entre canais.
`Contact` tem dois campos de origem externa com semânticas **opostas de
propósito**: `Metadata` (congelado na criação) e `DisplayName` (nullable,
reescrito a cada mensagem de entrada, extraído do `pushName` no WAHA e do
`username`/`first_name` no Telegram). `Session` amarra várias conversas
do mesmo `Contact` ao longo do tempo; fronteira por **inatividade
automática** (timeout configurável) — sem encerramento explícito. Ao
expirar, a `Session` anterior tem `ClosedAt` preenchido
(`inbox-session-indice-unico`) e um índice único parcial
(`sessions."ContactId" WHERE "ClosedAt" IS NULL`) garante, por banco, no
máximo uma `Session` aberta por `Contact` — mesmo idioma de índice único
+ catch + detach + re-busca já usado por `Contact`/`PendingDispatch`
abaixo. O estado aberta/encerrada é **derivável** por isso, mas ainda não
é promovido como contrato de API documentado (ver histórico).

**`PendingDispatch`** (`apps/inbox`): buffer de debounce persistido por
`Session`, mensagens agrupadas antes de disparar `SendMessage` real
contra `apps/api`. Concorrência otimista via `xmin` do Postgres. É
**buffer, não histórico**: some quando o ciclo de disparo termina.

**Invariante da sessão** (#162, `inbox-serializacao-por-sessao`): no máximo
uma `Pending` (índice único parcial) e, salvo o teto, **nenhum disparo novo
com outra `Dispatching` da sessão**. O `DebounceSweepService` aplica a
condição na consulta de candidatos e na releitura antes do claim, pelo mesmo
predicado; o que chega nesse meio-tempo sai num lote só quando a linha em
`Dispatching` é encerrada. O teto (`Debounce:SessionSerializationMaxWait`,
10 min contados do `LastMessageAt` da linha em `Dispatching`) existe para a
task que nunca termina, e passado ele a linha deixa de bloquear sem ser
alterada. Quem mexer no sweep não tira nenhum dos dois pontos da condição: a
consulta evita trabalho, a releitura é a que fecha a janela.

> **Área sensível**: a coleção de mensagens do `PendingDispatch` é
> owned/JSON e já produziu perda silenciosa de mensagem sob concorrência
> real (aliasing de change tracker do EF Core após re-leitura na mesma
> instância de `DbContext`). Corrigido com detach+rebusca. A varredura
> feita em `inbox-mensagens-persistidas` classificou todas as superfícies
> owned/JSON do repo e confirmou que essa é a única com o padrão de risco
> — a distinção que importa é entre `OwnsMany().ToJson()` (snapshot
> estrutural por elemento) e `HasConversion`+`ValueComparer` (serializa o
> valor inteiro a cada `SaveChanges`, imune ao aliasing). Qualquer mudança
> que encoste nessa coleção, ou que re-leia a entidade depois de mutá-la,
> precisa de teste com concorrência de verdade — não caminho feliz.

**`Message`** (`apps/inbox`): histórico durável por `Session`, **tabela
relacional própria, deliberadamente separada do `PendingDispatch`** — não
o estende nem toca sua coleção owned/JSON, justamente para não reabrir a
área sensível acima. Guarda `Direction`, `Content`, `ContentType`
(`Text`/`Image`/`Audio`/`Document` — marcador de tipo; mídia binária não
é persistida), `OccurredAt`, e, conforme a direção:

- **entrada**: identificador externo da mensagem (índice único parcial,
  dedup de webhook reentregue) e `DispatchStatus`
  (`Pending`/`Dispatching`/`Failed`/`Completed`), espelhado dos pontos que
  mutam ou removem o `PendingDispatch` e **sobrevivendo à remoção dele** —
  é o que torna o silêncio de uma conversa legível na UI. `Failed` agrupa
  três causas distintas de "não haverá resposta" sob um valor só, decisão
  consciente;
- **saída**: `DeliveryStatus` (`Sent`/`Failed`, com motivo) — sucesso ou
  falha do **envio ao provedor**, nunca recibo de entrega ou leitura do
  destinatário final. Essa distinção é de contrato, não de UI: a interface
  renderiza um indicador só, jamais dois, porque o dado não existe.

Os quatro enums de `Message` atravessam a API como **string**
(`JsonStringEnumConverter` por enum, mesmo padrão de `OutboundAuthType`),
nunca como inteiro ordinal.

**`KnowledgeBase`** (`apps/api`): `Name`, `Description`, `IsActive`.
`Description` **não é campo decorativo** — é o texto que vira a descrição da
tool exposta ao modelo, e é por ele que o modelo decide se a base é relevante
para a pergunta; por isso é obrigatória e não vazia, ao contrário de
`McpServer.Description`. Tem `IsActive` e, desde a #108, exclusão real de base inativa —
a exceção descrita em "Exclusão: catálogo × conteúdo".

**Desde `catalogo-base-sincronizada` (#102), a base tem tipo, origem e estado da
sincronização.** `ContentMode` (`Manual`/`Synced`) é enum **fechado e imutável**,
porque tem comportamento no `apps/api`: em base `Synced` o operador recebe `409` ao
criar, editar ou excluir documento, e só o subject `service:connectors` escreve. O
provedor (`SyncProvider`) é **string aberta**, mesmo idioma de `SourceType` e
`ChannelType`: o conjunto pertence ao app que sincroniza. Provedor e id da pasta são
imutáveis; nome e URL da pasta são snapshot que só a gravação de um ciclo
**bem-sucedido** atualiza. Três coisas que não se adivinham lendo os campos:

- **Uma pasta, uma base, inclusive inativa** — índice único parcial em
  `(SyncProvider, SyncFolderId) WHERE ContentMode = 'Synced'`, sem `IsActive`, porque
  desativar impede o uso pelo agente e não a sincronização. Id comparado como veio.
  A rota de exclusão de base existe desde a #108, e desde o botão do painel (#136) a
  mensagem de pasta em uso oferece escolher outra pasta ou desativar e excluir a base
  dona.
- **Motivo é código, não frase** — `LastSyncErrorCode` e o `code` de cada item de
  `SyncIgnoredFiles` (`jsonb`, molde de `Agent.Skills`) aceitam só a forma
  `access-denied` (regex com `\z`, não `$`). O texto é do frontend, pelo raciocínio
  da D6 de `historico-documentos-base`.
- **"Falhando desde" é derivado da transição, e o banco garante a forma** — uma
  `CHECK` impõe `(SyncFailingSince IS NULL) = (LastSyncErrorCode IS NULL)`, e a falha
  nunca apaga `LastSyncCompletedAt`. `LastSyncFinishedAt` muda em todo ciclo: sem
  ele, uma segunda falha igual não mudaria nada na resposta e o polling da tela não
  teria como ver o fim do ciclo.

> **E não-vazia NÃO basta — a etapa `0d` mediu.** Com 7 bases e 83 perguntas, o
> modelo escolheu a base certa em **61%** dos casos, e o erro é irrecuperável (a
> passagem certa não fica entre os candidatos). O padrão medido: uma base de
> descrição **genérica canibaliza as vizinhas** — a que cobria "descontos,
> acordos, parcelamento, campanhas" tinha 5 perguntas e foi chamada 24 vezes,
> enquanto a maior base, com 28, foi chamada 11. Não é viés de posição: com ela
> em último lugar na lista de tools, continuou atraindo 20 dos 33 erros.
>
> **Orientação de operação, não requisito** (nenhum teste pode afirmar qualidade
> de texto de operador): descrição **específica e delimitada**, dizendo do que a
> base trata **e do que não trata**. Bases irmãs precisam que cada uma exclua o
> assunto da outra. Genérica é pior que curta — curta faz o modelo não chamar,
> genérica faz ele chamar **no lugar de outra**.
>
> **Sintoma a procurar em uso real:** uma base sendo chamada muito acima da sua
> fatia de perguntas. É a mesma assinatura do fragmento-atrator de `0c`, uma
> escala acima. O item completo, com onde isso encosta na tela, está no `02`.

**`KnowledgeDocument`** (`apps/api`): `KnowledgeBaseId`, `Title`, `SourceType`,
`ExtractedText`, `ContentLengthBytes`, `IndexingStatus`, `IndexedAt` (nullable),
`FailureReason` (nullable), `ContentRevision`. Quatro coisas que não se
adivinham lendo os campos:

- **`ContentLengthBytes` é coluna gerada pelo Postgres**
  (`GENERATED ALWAYS AS (octet_length("ExtractedText")) STORED`), nunca escrita
  pela aplicação — não existe caminho de escrita de conteúdo que a deixe
  defasada. Está em **bytes UTF-8**, a mesma unidade do teto de 1 MiB validado
  no cadastro, e mede a mesma string que a validação mede (o texto **já
  extraído**: a extração remove BOM e normaliza `CRLF`, então validar a entrada
  crua faria os dois números medirem coisas diferentes). Coluna gerada em vez de
  projeção porque `string.Length` traduz para `length()`, que conta caracteres,
  e o provider Npgsql não tem mapeamento LINQ para `octet_length`.
- **`SourceType` é string aberta**, não enum fechado: identifica o extrator a
  aplicar, resolvido via DI **keyed**, com checagem de integridade bidirecional
  no startup — mesmo idioma de `Channel.ChannelType`. Extensão de arquivo e
  `SourceType` são conceitos distintos (o cliente sugere `markdown` para
  `.md`/`.markdown`/`.txt`; texto puro é markdown válido). A extração
  **preserva a marcação**: é normalização, não conversão para texto puro, porque
  a fragmentação da etapa de indexação divide por cabeçalho.
- **`IndexingStatus` tem exatamente quatro valores** (`Pending`/`Indexing`/
  `Indexed`/`Failed`) e **não** ganha um valor para reindexação: a distinção
  entre "nunca indexado" e "há conteúdo indexado respondendo agora" é carregada
  por `IndexedAt` (nulo × preenchido), em qualquer dos quatro estados. A regra
  para a UI é uma só: informação derivada da indexação aparece sempre que
  `IndexedAt` não for nulo, e é omitida quando for — nunca zerada, que afirmaria
  que a indexação rodou e não achou nada.
- **`ContentRevision` é coluna explícita, não `xmin`**, e incrementa **apenas**
  quando `ExtractedText` muda. O consumidor de indexação muta a própria linha ao
  transicionar de estado, e um token de linha invalidaria o próprio trabalho em
  curso; esta coluna, que ele nunca escreve, permanece estável ao longo das
  transições dele.

**Desde `catalogo-base-sincronizada`, `ExternalRef` e `ExternalVersion`.**
`ExternalRef` existe **se e somente se** a base é `Synced`, e a regra cruza
tabelas, então ela não cabe numa `CHECK` sozinha. A forma escolhida: o documento
carrega `KnowledgeBaseContentMode`, cópia do tipo da base, e a FK para a base é
**composta** — `(KnowledgeBaseId, KnowledgeBaseContentMode)` →
`(Id, ContentMode)`, em `Restrict`, sobre uma chave alternativa da base. A FK amarra
a cópia ao tipo, e uma `CHECK` na própria tabela amarra a cópia à referência. A
cópia não envelhece porque o tipo é imutável — e a mesma estrutura reforça a
imutabilidade: o change tracker recusa modificar propriedade de chave alternativa.
**É contraintuitivo o bastante para alguém "simplificar" a FK de volta**; o guarda
(g2) da change mostrou o banco recusando o documento quando a recusa do handler
some. `ExternalVersion` é o marcador do provedor, opaco: quem decide se o documento
mudou continua sendo o texto e o título, e o upsert sem mudança grava só o marcador,
sem evento, sem indexação e sem tocar `UpdatedAt`.

Na etapa de catálogo, `Indexing`/`Indexed`/`Failed`, `IndexedAt` e
`FailureReason` **nascem sem nenhum escritor** — não há fila nem consumidor, e
todo documento criado ou atualizado permanece `Pending` indefinidamente. Isso é
requisito declarado, não defeito: quem os escreve é o consumidor da etapa de
indexação.

**`KnowledgeFragment`** — o pedaço indexável de um documento, com o vetor que o
encontra. `KnowledgeDocumentId`, `KnowledgeBaseId` (desnormalizado: a busca
filtra por base antes de ordenar por distância), `Ordinal`, `Text` (o texto
**emitido**, com o prefixo de caminho de cabeçalhos — é ele que foi embedado),
`Embedding` em `vector(4096)`, e três colunas de proveniência
(`EmbeddingProvider`, `EmbeddingModel`, `EmbeddingDimensions`).

As três de proveniência não são metadado decorativo: são o lado do índice na
checagem bidirecional do boot de `apps/workers` (convenção 8), e sem elas a
troca silenciosa de modelo — que corrompe o índice sem erro nenhum — deixa de
ser detectável.

**E desde `knowledge-index-diagnostics` elas têm um segundo leitor**:
`GET /knowledge-index/diagnostics` em `apps/api` devolve as combinações gravadas,
cada uma com a contagem de fragmentos. A rota é **global** — não aceita id de base
—, e a razão é a mesma que torna a checagem de boot possível: a dimensão é fixada
pelo tipo da coluna (gravar 1536 numa `vector(4096)` responde
`expected 4096 dimensions, not 1536`, medido) e só pode existir uma combinação no
índice inteiro. Ela devolve o **gravado**, nunca o declarado, e não poderia fazer
diferente: `apps/api` não tem a seção `Embedding` de configuração. Mais de uma
combinação é resposta válida dessa rota e não erro — é o estado em que
`apps/workers` está no chão e o operador abre o painel para entender por quê.

**O `SELECT DISTINCT` sobre as três colunas é mais barato do que o tamanho da
tabela sugere, e isso foi medido** (150.000 fragmentos, `pgvector/pgvector:pg18`):
a varredura lê **só o heap**, 234 MB em 30.000 páginas, porque o `attstorage` da
coluna de vetor é `EXTERNAL` e os 2,4 GB de vetor ficam em TOAST, fora do caminho
da projeção. De 0,24 s a 0,82 s, e **sem sujar o cache** — o *ring buffer* de
leitura em massa deixou 282 páginas em `shared_buffers` das 30.000 lidas, então a
rota não evicta o cache que a busca usa. Gatilho registrado para criar um índice nas
três colunas: p95 da rota acima de 500 ms ou heap acima de 500 MB; o índice custaria
1,08 MB para 150.000 linhas, porque a deduplicação do btree colapsa valores
idênticos — **o invariante que torna a varredura cara é o mesmo que torna o índice
barato**. E `LIMIT 1` não serve: leria três páginas e seria cego à corrupção de duas
combinações, que é o único estado que motiva a tela.

**A tabela nasce na migração de `apps/api`, que não escreve nela.** Quem escreve
é `apps/workers`, e o motivo é de deploy: o `migrator` do compose só empacota
bundles de `apps/api` e `apps/inbox`. É contraintuitivo o bastante para alguém
"consertar".

**Sem índice ANN**, e não por esquecimento: HNSW recusa mais de 2000 dimensões em
`vector` e mais de 4000 em `halfvec` (medido em pgvector 0.8.6), então qualquer
índice exige uma coluna **derivada e truncada**, que nasce por SQL quando fizer
falta. Gatilho: p95 da consulta acima de 200 ms. Custo de exercê-lo, também
medido: `ADD COLUMN ... GENERATED ... STORED` **reescreve a tabela sob
`ACCESS EXCLUSIVE`**, e durante o `ALTER` até leitura bloqueia.

**O gatilho tem volume medido, e ele NÃO é o mesmo 7.500 do custo de disco.** Os
dois números existiam em lugares diferentes respondendo a perguntas diferentes, e
confundi-los faz o teto de latência parecer folgado quando não é. Medido em
2026-09-12, `pgvector/pgvector:pg18`, busca exata com `ORDER BY <=> LIMIT 5` sobre
`vector(4096)`, buffers quentes:

| fragmentos **na base consultada** | latência |
|---|---|
| 272 (índice real de desenvolvimento) | ~14 ms |
| 2.000 | 111 ms |
| **~4.300** | **~200 ms — é aqui que o gatilho dispara** |
| 7.500 | 333 ms |
| 20.000 | ~950 ms |

Inclinação ~47 µs por fragmento, linear e sem joelho. Três leituras:

- **Os 7.500 fragmentos citados adiante são volume de referência DE DISCO**, para
  dimensionar armazenamento. Como volume de **latência** eles já estão acima do
  teto: dariam 333 ms. Os dois números não são comparáveis e não devem ser
  citados como se fossem o mesmo orçamento.
- **O filtro da consulta é `KnowledgeBaseId`, então o que conta é a MAIOR base,
  não o índice inteiro.** Cem bases de 500 fragmentos não acionam nada; uma base
  de 5.000 aciona. ~4.300 fragmentos são ~4,9 MB de texto naquela base, pela
  média real medida de 1.146 caracteres por fragmento.
- **O pior caso não é o regime quente.** A primeira consulta após ociosidade
  pagou 265 ms com apenas 272 fragmentos, por leitura de TOAST. Ao lado da
  segunda ida ao LLM, que custa segundos, continua sendo ruído — mas é esse o
  número a orçar, não os 14 ms.

**As quatro colunas que `KnowledgeDocument` ganhou na etapa de indexação:**

- `ContentHash` (SHA-256 do texto extraído) — um propósito só: atualização com
  conteúdo idêntico não volta a `Pending`, não enfileira e não gasta embedding.
  **Nulo significa "nunca indexado sob esta regra"**, e é o que faz a linha
  criada antes da etapa 2a ser enfileirada mesmo com conteúdo idêntico — o
  comportamento **oposto** ao da linha nova, de propósito.
- `FragmentCount` — mantido pelo consumidor, na mesma transação que grava os
  fragmentos. Exibido quando `IndexedAt` não é nulo, **omitido** quando é nulo,
  nunca zerado.
- `IndexingAttempts` e `LastAttemptAt` — tentativas sobre a **revisão corrente**,
  zeradas quando o conteúdo muda. Uma tentativa é uma **execução** do consumidor,
  não uma chamada HTTP.

**`AgentKnowledgeBase`** (`apps/api`): vínculo N:N entre `Agent` e
`KnowledgeBase` — `AgentId`, `KnowledgeBaseId`, e **nada mais**. A ausência de
coluna extra é decisão com causa, não omissão: `AgentMcpServer.AllowedTools`
existe porque as tools de um servidor MCP **não são catálogo persistido em lugar
nenhum** (são descobertas ao vivo via `tools/list`), então a seleção precisa
morar no vínculo; bases de conhecimento têm id e são catálogo persistido, e a
seleção é o próprio conjunto de ids. Consequências registradas junto, para que a
etapa de execução não as reabra:

- Sem análogo de `AllowedTools` (seleção de documentos permitidos): quem precisa
  de granularidade menor cria outra base. `k` é constante nomeada em
  `apps/workers` até haver dois consumidores reais querendo valores diferentes
  (convenção 2), e **limiar de similaridade não existe** — a etapa `0c` o
  reprovou com 20 negativas, e a busca devolve os `k` mais próximos com a
  distância explícita para o agente decidir. Não há flag "injetar sempre" — o
  acesso é sob demanda, decidido pelo modelo a partir de
  `KnowledgeBase.Description`.
**O conjunto de tools entregue ao LLM é a união de QUATRO conjuntos**: tools MCP
(por `AgentMcpServer`, filtradas por `AllowedTools`), tools de delegação (uma por
`AgentDelegation`), tools de conhecimento (uma por `AgentKnowledgeBase` cuja base está
**ativa**, desde a etapa 4) e, desde a #345, as funções das Ferramentas (uma por
operação vinculada de Ferramenta **ativa**). Os quatro dividem um espaço de nome
único, e `ToolNameDeduplicator` é o único ponto que sabe disso — a precedência na
colisão é **MCP → delegação → conhecimento → Ferramentas**, declarada pela ordem dos
parâmetros e não pela ordem de concatenação. As Ferramentas por último garantem que
vincular uma função nunca muda o nome de uma tool que já existia (R10 da #340).

**A tool de conhecimento se chama `search_<slug do nome da base>`**, e o esquema
foi escolhido por censo, não por gosto: o alternativo (`<Nome>__search`) colide
com MCP **por composição**, e o censo do banco de dev contém o padrão que torna
isso concreto — o servidor *"Informações Gerais"* sanitiza para
`Informa__es_Gerais`, onde o `__` não é o separador. Com `search_<slug>` a
colisão por composição é **impossível**, porque o slugificador nunca emite `_`;
sobra só a truncagem em 64, que é o mesmo caminho da colisão MCP × delegação.

- **Base inativa continua vinculável e editável**; o filtro por `IsActive`
  pertence à resolução (`where kb.IsActive`, idioma de `McpToolSetResolver`),
  não à remoção do vínculo. Vale igual para **agente** inativo: desativar um
  agente impede que ele execute, não que o operador configure os vínculos dele
  — mesmo raciocínio que permite criar e atualizar documento em base inativa.
- FKs em `Cascade` nos dois lados, como `AgentMcpServer` e `AgentDelegation` — e
  deliberadamente diferente do `Restrict` de `KnowledgeDocument` para a base.
  Não há conflito: enquanto existir documento, o `Restrict` bloqueia a exclusão
  da base antes de o `Cascade` do vínculo ser alcançado. A cascata do lado da base
  é alcançada desde a #108, pela exclusão de base, que apaga os documentos antes; a
  do lado do agente continua inerte (`Agent` não tem rota de exclusão).
- A lista exposta em `AgentResponse.knowledgeBases` é ordenada por nome **com
  desempate por id**. Não é preciosismo: nome de base não é único por requisito,
  e sem o desempate a ordem entre homônimas é a que o plano do Postgres
  devolver. Ver o item em aberto sobre os quatro sites que ainda não desempatam,
  em `02-HISTORICO_E_STATUS.md`.

**`KnowledgeDocument` foi a primeira entidade do repositório com exclusão real**
(`DELETE`, primeiro `MapDelete` da base); `KnowledgeBase` é a segunda, desde a #108.
Ver "Exclusão: catálogo × conteúdo", abaixo.

## Exclusão: catálogo × conteúdo

O padrão da casa era, até aqui, **soft delete por `IsActive`** com o filtro
aplicado no momento da resolução — e não havia nenhum `MapDelete` no
repositório. Esse padrão não é uma regra sobre "tudo": ele se formou para
**entidades de catálogo com vínculos apontando para elas**. Um `McpServer`
desativado continua referenciado por `AgentMcpServer`, e o histórico de
execuções que o usou precisa continuar fazendo sentido; apagá-lo quebraria
leitura de passado.

`KnowledgeDocument` é a primeira entidade que não se encaixa nisso: é
**conteúdo**, nada aponta para ele além dos seus próprios fragmentos, e o caso
de uso concreto — o operador subiu o arquivo errado, ou um com dado que não
devia estar ali — é exatamente aquele em que "continua no banco, invisível" é a
resposta errada. Some-se o custo medido: ~60 MB de vetores por 7.500
fragmentos **em 1536 dimensões** — com as 4096 dimensões do modelo que a
etapa `0b` recomendou, são ~123 MB para os mesmos 7.500 fragmentos.

> **7.500 aqui é volume de referência de DISCO, e só isso.** Não é o volume em
> que a consulta continua rápida: como latência, 7.500 fragmentos **numa mesma
> base** dão 333 ms, acima do teto de 200 ms. Ver o gatilho do índice ANN acima,
> com a tabela medida — lá o volume que importa é ~4.300 fragmentos na maior
> base.

O critério, reutilizável para qualquer entidade futura, é esse: **catálogo
referenciado → `IsActive`; conteúdo sem referência → exclusão real.** Duas
consequências práticas registradas junto:

- A FK de `KnowledgeDocument` para `KnowledgeBase` usa **`Restrict`**, não o
  `Cascade` default do EF Core. Foi inerte até a #108; a
  diferença é qual das duas falha de forma segura se alguém adicionar exclusão
  de base um dia — `Restrict` obriga a decidir o destino dos documentos em vez
  de os apagar em silêncio.
- `DELETE` numa rota que não oferece o verbo responde **405**, não 404 — a
  distinção entre "recurso inexistente" e "operação não oferecida" é
  informação, e é ela que os testes afirmam.

### A exceção: base de conhecimento tem exclusão real (#108)

**Desde `exclusao-base-conhecimento`, `KnowledgeBase` tem `DELETE`**, apesar de ter
vínculos de agente apontando para ela. O critério acima ganha uma segunda pergunta,
e é ela que separa a base das outras entidades de catálogo: **alguém lê o passado
por esta entidade? Ela retém um recurso exclusivo?**

- **Ninguém lê o passado pela base.** Métricas de indexação e de embedding não têm
  FK para ela e sobrevivem à exclusão; os insights juntam com `task_executions`,
  nunca com `knowledge_bases`; o histórico de documentos é a auditoria **da base**, e
  morre com ela (D3 de `historico-documentos-base`).
- **Ela retém a pasta.** Em base sincronizada a pasta é única entre as bases,
  inclusive inativas, e imutável. Sem exclusão, uma pasta perdida ficava presa à base
  antiga para sempre, e o fluxo de recuperação (excluir e criar outra) era impossível.

`Agent` (execuções e métricas o leem pelo id), `McpServer` (execuções) e `Channel`
(sessões e mensagens) respondem "sim" à primeira pergunta e **continuam só se
desativando**. A **`HttpTool`** (#342) também: as operações dela (#343) e, por elas, os
vínculos de agente (#344) apontam para ela, a execução (#345) a registrará, e ela não retém
recurso exclusivo (nome e URL base podem repetir). A **operação** da Ferramenta é o caso
inverso, registrado para a #343: referenciada pelo vínculo, mas retendo recurso exclusivo
(os índices únicos de nome da função e de verbo e caminho), o que pede exclusão real com os
vínculos pela cascata, desde que a execução não leia o passado pelo id dela. Desde a #344 a
cascata é alcançada: excluir a operação apaga os vínculos de agente com ela, sem recusa por haver
agente vinculado.

O que a exclusão faz, e o que não se adivinha lendo a rota:

- **Só base inativa.** Ativa responde `409` `knowledge-base-active`. A perda de
  conhecimento do agente acontece na desativação, que é reversível; a exclusão
  depois não muda o que nenhum agente vê. Os vínculos não precisam ser removidos
  antes: vão pela cascata.
- **Os documentos são apagados na aplicação, e a FK continua `Restrict`.** Uma
  transação: `FOR UPDATE` na linha da base (e a conferência de `IsActive` sob o
  bloqueio), `DELETE` dos documentos (fragmentos pela cascata), `DELETE` da base
  (eventos e vínculos pelas cascatas). O bloqueio vem antes porque a inclusão de
  documento faz `FOR KEY SHARE` na base; sem ele, um upsert entre os dois `DELETE`
  faria o `Restrict` recusar o segundo. O `Restrict` fica como rede para qualquer
  outro caminho.
- **Escrita de `/sync` que encontra a base excluída no meio responde `404`, nunca
  `500`.** A gravação que falha pela FK para a base (nomes lidos do banco, um deles
  truncado em 63 caracteres com `~`), ou que não acha mais a linha, relê a base
  antes de decidir. As rotas do operador (inclusão de documento, vínculo com agente)
  ficaram de fora por decisão: exigem o mesmo operador em duas abas, e o efeito é um
  `500` sem perda de dado.
- **O impasse com a exclusão não é alcançável, e um teste prende o porquê.** O EF
  emite o `INSERT` do evento (que trava a base) antes do comando sobre o documento,
  na mesma ordem da exclusão. A ordem dos comandos do EF não é contrato: o teste que
  a afirma é o que reabre a questão se ela inverter.

## Filas de trabalho

Duas filas, com propósitos e topologias distintas — e a distinção é decisão, não
acidente.

**`agent-tasks`** — execução de tarefa de agente. Cada instância tem **`N` slots**
(`TaskConsumer:MaxConcurrentExecutions`, default 4, não medido; change
`workers-consumo-concorrente`, #163), e o **mesmo `N`** é o prefetch e a
concorrência de despacho do canal: prefetch maior que a concorrência prenderia
entregas no processo, fora do alcance de outras instâncias. Uma delegação que
aguarda a task do alvo segura um slot, então a conta de capacidade é em slots,
`réplicas × N ≥ C × D + 1`, e não em instâncias; com `N = 1` (o rollback), numa
instância só, ela é autodeadlock estrutural e expira pelo timeout
(`AgentDelegationConcurrencyTests` prova os dois lados). Falha descarta a mensagem
(`BasicNackAsync(requeue: false)`), sem retry.

**`knowledge-indexing`** — indexação de documento. **Fila própria porque os slots
da outra são de execução de agente:** indexação de minutos ali não seria "fila
mais lenta", ocuparia slots que as conversas esperam — a mesma classe de bloqueio,
com execução de agente atrás. O consumidor dela continua com prefetch 1, e o teto
de concorrência da indexação é controlado na entrada da fila.

Três publicadores, todos em `apps/api`: criar documento, atualizar documento com
conteúdo diferente, e **reindexar** — este último a única entrada que publica sem
o conteúdo ter mudado. A reindexação abre uma **rodada nova** sobre a mesma
revisão: publica com `Attempt = 1`, e limpa `FailureReason`, `IndexingAttempts` e
`LastAttemptAt` para que o documento não leia como rodada encerrada enquanto a
mensagem espera na fila. Não toca `ContentHash` nem `ContentRevision`.

**Os publicadores não publicam: gravam um pedido** (change `indexacao-sem-job-orfao`,
#138). Cada escrita que pede indexação — as três acima e o upsert de `/sync` — grava
uma linha em `knowledge_indexing_requests` (documento e revisão) **no mesmo
`SaveChanges`** do documento, e um despacho único publica com **confirmação do
broker** e só então apaga a linha. O despacho roda no fim da escrita (limite de 5 s,
falha só logada, resposta de sempre) e numa varredura de 30 s, o primeiro
`BackgroundService` do `apps/api`; depois de uma falha, as escritas pulam o despacho
por 30 s e deixam o pedido para a varredura. `FOR UPDATE SKIP LOCKED`: o `FOR UPDATE`
impede duas instâncias de publicarem o mesmo pedido, o `SKIP LOCKED` faz a segunda
pular em vez de esperar. A entrega é pelo menos uma vez, e a duplicata da mesma
revisão é inofensiva porque o commit do consumidor substitui o conjunto inteiro de
fragmentos. Antes, com o broker fora do ar, a escrita gravava o documento e
respondia `500`, e no upsert de base sincronizada o documento ficava sem indexação
para sempre: o ciclo seguinte responde `Unchanged`, que não pede nada.

É o **primeiro consumidor do repositório com política de tentativas**, e não
havia molde a herdar. A forma: **três execuções**, espaçadas por 1 e 5 minutos,
por **duas filas de espera** (`knowledge-indexing-wait-60s` e
`-wait-300s`), cada uma com `x-message-ttl` **fixo** e dead-letter de volta para
a principal.

**TTL fixo por fila, nunca por mensagem** — e o motivo é um defeito conhecido e
silencioso: RabbitMQ só expira mensagem quando ela chega à **cabeça** da fila,
então numa fila única com TTL por mensagem uma de 300 s na frente segura uma de
60 s atrás. Duas filas de TTL fixo custam uma declaração a mais e não têm o
problema.

**Uma tentativa é uma execução**, não uma chamada HTTP ao provedor — não há retry
dentro da execução. Uma camada só, um contador só, um significado só: é o que
torna verdadeiro o texto que a tela mostra ao operador ("três tentativas, a
última às 03:14").

**O `catch` do consumidor tem duas saídas**, e isso é o que o molde de
`TaskJobConsumer` não cobre: republicar na fila de espera, ou terminar em
`Failed`. As duas contam tentativa; **só** o esgotamento do limite grava
`Failed`, e essa gravação **preserva** `IndexedAt` e os fragmentos anteriores.
Falhar ao gravar o estado de falha não devolve a mensagem para a fila — criaria
um laço que falharia pelo mesmo motivo.

## Autenticação

**Um mecanismo só: o access token do emissor OpenID Connect do `apps/api`**
(#179, "Emissor OIDC", abaixo). O painel entra pelo fluxo authorization code +
PKCE com usuários locais (#180, #217), cada serviço obtém o seu por
`client_credentials` (#234, #235), e os três apps o validam localmente: o
`apps/api` pelas chaves do próprio anel, o `apps/inbox` e o `apps/connectors` pelo
JWKS (#208). Cada app registra um esquema só, o `JwtBearer`, como padrão. O
`POST /auth/login` não existe mais.

*(Até a #182, convivia com ele um token stateless assinado com HMAC e uma chave
compartilhada pelos três apps (`Auth:TokenSigningKey`), escolhido pela forma do
token num esquema de política. Quem guardasse a chave de qualquer processo assinava
um token de `operator`: o risco aceito na #117. A #182 removeu o token, a chave e
o seletor, depois de a #235 tirar o último emissor e a #236 as fixtures que ainda
o usavam.)* A convenção "sem biblioteca JWT" foi **revogada em 24/10/2026**
(`emissor-oidc-api`, D11): emitir OIDC e validar token de terceiro é o caso em
que biblioteca mantida vence implementação própria, porque rotação, JWKS,
discovery e validação de `aud`/`iss`/`exp` são o tipo de código em que defeito
vira falha de segurança.

**Nenhuma requisição espera o `apps/api` para ser autenticada.** O token do
emissor é validado localmente pelas chaves públicas do JWKS, que o `apps/inbox`
e o `apps/connectors` obtêm do `apps/api` pelo endereço interno **fora do
caminho da requisição**: em segundo plano depois do start, renovadas a cada
hora, e de novo diante de um `kid` desconhecido, no máximo uma vez por minuto.
Com o `apps/api` fora do ar, o app sobe; o token do emissor valida com as
chaves já obtidas, e recebe `503` se nenhuma foi obtida ainda. A requisição sem
token recebe `401`, com ou sem chaves (#182). Foi o que permitiu autenticar apps
com bancos isolados sem introduzir store compartilhado.
*(Reescrito em 25/10/2026, `validacao-jwks-inbox-connectors`, D8. Dizia: "`apps/api`
e `apps/inbox` validam **localmente**, compartilhando apenas a chave de
assinatura via configuração — nenhuma chamada de rede entre os processos para
validar token." A obtenção das chaves é a única chamada; o texto também omitia
o `apps/connectors`, que valida do mesmo jeito desde a #103.)*

- **Sem operador único desde a #217.** O `POST /auth/login`, o
  `Auth:OperatorUsername` e o tempo de vida configurável do token de operador saíram. O
  `Auth:OperatorPasswordHash` ficou só para o bootstrap do primeiro Admin
  ("Usuários locais", abaixo). O token do painel é o subject `operator`, pela tabela de
  clientes (`buteco-painel` → `operator`), e o que a pessoa pode é o **papel** dela
  ("Papéis", abaixo; #184).
- **Tokens de serviço** (#235): access tokens do emissor do `apps/api`, anexados por
  um `ServiceTokenDelegatingHandler` em cada app.
  - **O `apps/inbox` e o `apps/connectors`** pedem o seu em `{Api:BaseUrl}/connect/token`,
    pelo endereço interno, com `client_credentials`, o `client_id` constante
    (`buteco-servico-inbox`, `buteco-servico-connectors`), o `ServiceClient:Secret` e
    `scope=buteco-api`. O `ServiceAccessTokenSource` de cada um, uma cópia em cada app
    sem `libs/`, guarda o token até faltar 1 min para vencer e faz um pedido só sob
    concorrência. Com o emissor fora, `503`, `invalid_client` ou timeout, a falha sai como
    `HttpRequestException`, que cada chamador já trata como "`apps/api` indisponível", e
    durante 10 s os pedidos falham sem rede.
  - **O `apps/api`** gera o seu no processo, pela API de geração do OpenIddict, com a
    mesma credencial do `/connect/token` (`ServiceAccessTokenIssuer`, estreito: só
    `buteco-servico-api`, `aud` `buteco-connectors`, 15 min, sem parâmetro).
  - **`401` do destino** descarta o token em cache, sem repetir a chamada.
  - O subject sai do `client_id`, pela tabela de clientes do destino, e as rotas de cada
    subject são **escopadas** no `apps/api` por uma tabela de subjects
  (`ServiceScopeAuthorizationHandler`): `operator` (o token do painel) só nas rotas da
  tabela de papéis com o papel dele ("Papéis", abaixo; até a #184, `operator` em tudo);
  `service:inbox` só nas duas rotas que `apps/inbox` consome;
  `service:connectors` só nas cinco de `/sync/knowledge-bases`; `application` (a
  aplicação externa, #186) só em `POST /agents/{id}/a2a` (#187), com o vínculo e as operações
  conferidos antes do SDK (abaixo); **qualquer
  outro subject recebe `403`**. Até a #102 a regra era "quem não é
  `service:inbox` passa", e um subject novo assinado com a chave tinha o
  acesso do operador. A lista de rotas de cada serviço é conferida no boot
  (convenção 8), e pegou na primeira execução a barra final do `RawText` que
  `MapGroup` gera para `MapGet("/")`. A tabela protege contra defeito de
  código; contra roubo de credencial, cada serviço tem a sua, e só o
  `apps/api` assina token (#182, que fechou a #117). O `apps/inbox` aceita só
  `operator` nas rotas autenticadas, com o papel da rota, e outro subject recebe `403`
  (#116, #184); o serviço que precisar de rota dele traz a lista por subject e a entrada
  dela na checagem de boot, no molde do `apps/api`.
- **Papéis** (#184): **Admin**, **Operador** e **Leitor**, gravados em `users.role` (`admin`,
  `operator`, `reader`; no JSON, `papel` com `admin`, `operador`, `leitor`) e levados no claim
  `role` do access token e do id token, que o authorize põe e toda renovação troca pelo gravado.
  - **A matriz por rota** é uma tabela fechada em cada app (`RoleRoutes`, por método e
    `RawText`), ao lado da tabela de subjects de serviço: Admin gere usuários, convites e a
    identidade; Admin e Operador gerem agentes, MCP, conhecimento, canais e os conectores, e
    veem o histórico de conversas; o Leitor lê agentes, MCP, conhecimento, canais e o Insights, e
    recebe `403` no histórico, nas escritas e nos conectores. As rotas de serviço
    (`POST /agents/{id}/a2a`, `/sync/knowledge-bases/*`, descrever pasta) não estão na tabela:
    o painel, com qualquer papel, recebe `403` nelas.
  - **No boot**, nos três apps (convenção 8): toda rota autenticada está na tabela de papéis ou na
    lista de um subject de serviço, toda entrada tem rota, e nenhuma entrada tem lista vazia. No
    `apps/api`, desde a #186, também nenhuma lista de subject sem papel é vazia (a exceção
    temporária de `application` saiu na #187), e a chave `application` existe. Os
    guardas da matriz têm a matriz escrita à parte da tabela de produção: lida dela, a
    expectativa mudaria junto com o defeito.
  - **Token do painel sem `role` conhecido recebe `401`**, sem corpo `problem+json`, como o
    token recusado: o painel renova e repete, e a renovação traz o papel. É o caso dos access
    tokens emitidos antes da #184. Os tokens de serviço não levam papel, e o `role` deles é
    descartado.
  - **Os prazos** estão no item "O access token já emitido", abaixo.
- **Aplicação externa** (#186; design da change `aplicacoes-externas-credencial`): um sistema de
  fora que o Admin cadastra em `/applications/*` e que obtém token por `client_credentials` no
  emissor. É um cliente do OpenIddict com `client_id` `btc_app_…`, gerado, fora do prefixo
  `buteco-`, só com o escopo `buteco-api` e sem `refresh_token`.
  - **Os segredos não ficam no OpenIddict**, que guarda um por cliente: ficam em
    `external_application_secrets`, como SHA-256 (o segredo tem 256 bits gerados pelo Buteco), vários
    por aplicação (no máximo 3 vivos), 1 ano de validade, 7 dias de sobreposição ao gerar outro. O
    `ButecoApplicationManager` estende só a conferência do segredo: a aplicação passa pelos
    segredos dela, e nunca pelo segredo de enchimento que a linha do OpenIddict leva; qualquer outro
    cliente segue o OpenIddict. Criar a aplicação e gerar segredo pedem a senha de quem chama.
  - **O token dura 5 min** (`IdentityTokenLifetimes.ApplicationAccessToken`, posto no principal), e
    é o prazo que "revogar" confessa: revogar o segredo ou desativar a aplicação recusa o próximo
    pedido de token na hora, e o token já emitido vale até o `exp`, porque a validação é pelo JWKS. A
    checagem de boot da retenção das chaves conta essa duração. Introspecção foi descartada (cada
    chamada A2A dependeria do emissor).
  - **O subject `application`** sai do claim `buteco_app`, que o emissor põe só para quem está no
    cadastro, e só para `client_id` fora da tabela fechada e do prefixo `buteco-`. A lista de rotas
    dele é só `POST /agents/{id}/a2a` (#187; até a #186 era vazia): em toda outra rota, `403`.
  - **O vínculo aplicação × agente** (#187; design da change `agentes-por-aplicacao`): o Admin libera
    agentes por aplicação em `/applications/{id}/agents`, com as operações por agente (enviar
    mensagem, consultar task, notificação push; não há cancelamento, #264). A aplicação nasce sem
    agentes. O `ApplicationA2AFilter`, um filtro de endpoint no grupo que o `MapA2A` devolve, roda
    **antes do SDK**, só para `application`: sem vínculo, agente inexistente ou aplicação desativada
    → `404` vazio, o mesmo nos três casos; método fora das operações liberadas (inclusive push sem a
    operação) → `403` vazio. Ele lê o corpo com os tipos e as opções do próprio SDK, para o que
    autoriza ser o que o SDK executa. A desativação corta a A2A na hora, mesmo com o token no prazo.
  - **O dono da task** é `a2a_tasks.application_id`, gravado só na criação pelo `PostgresTaskStore`
    do `apps/api` (pelo `TaskOwnerScope`, que o `RoutingA2ARequestHandler` põe no `SendMessage` da
    aplicação). Nulo é do Buteco: o inbox, a task filha da delegação (o `apps/workers` não conhece a
    coluna) e as tasks anteriores à #187. A aplicação só alcança as próprias tasks, pela rota do
    agente delas, e só reusa o `contextId` de uma conversa dela naquele agente; o resto responde como
    inexistente. O `service:inbox` não passa por nada disso.
  - **O último uso** é gravado na emissão do token, no segredo e na aplicação, no máximo uma vez por
    minuto; nada entra no caminho da chamada A2A.
- **Enforcement por padrão**: toda rota HTTP de `apps/api` e `apps/inbox`
  exige token; as exceções vivem numa allowlist explícita com motivo
  classificado por enum, validada no startup (ver convenção 8).
- **Frontend**: o módulo de sessão `src/auth/` (abaixo) exporta o
  `sessionFetch`, que cada `request<T>` de feature usa no lugar do `fetch`, sem
  cliente HTTP compartilhado (convenção 7, com a leitura registrada lá).
- **Rota inexistente sem token responde `401`**, e não `404`, no `apps/api`: o
  `FallbackPolicy` (`RequireAuthenticatedUser`) vale também para o pedido que não
  casa com rota, e o `401` sai com o corpo vazio e com o desafio padrão do
  `JwtBearer`, `WWW-Authenticate: Bearer`, igual ao da rota que existe. É
  intencional: quem chega sem token não descobre quais rotas existem, porque as
  duas respostas são iguais. Com token válido, a rota inexistente responde `404`.
  *(Até a #182, o `401` saía sem `WWW-Authenticate`, porque a requisição sem token
  caía no esquema HMAC.)*

- **Emissor OIDC** (#179), com OpenIddict 7.7.2, só o servidor. Endpoints
  anônimos:
  - discovery (`/.well-known/openid-configuration`) e JWKS (`/.well-known/jwks`);
  - token (`/connect/token`);
  - desde a #180, authorize (`/connect/authorize`) e encerramento de sessão
    (`/connect/logout`), em passthrough.

  Fluxos: `client_credentials`, `authorization_code` com PKCE obrigatório e
  `refresh_token`.
  - **Clientes e escopos.** O `apps/api` mantém três clientes, sincronizados com os
    escopos `buteco-api`, `buteco-inbox` e `buteco-connectors` no aquecimento e a cada
    hora:
    - o público `buteco-painel`;
    - desde a #234, os confidenciais `buteco-servico-inbox` e `buteco-servico-connectors`,
      só com `client_credentials`, o endpoint de token e o escopo `buteco-api`. O segredo de
      cada um vem de `Identity:ServiceClients:{Inbox,Connectors}:Secret`. O boot o exige em
      base64, com 32 bytes, distinto do outro e das três chaves de cifra do `apps/api`. O
      OpenIddict guarda só o hash, e a sincronização regrava o segredo quando o configurado
      deixa de validar.

    Divergência é corrigida, e um cliente `buteco-*` que o código não declara só é logado.
    **Cada cliente e cada escopo é sincronizado à parte** (savepoint, `try/catch` próprio e
    log `IdentityClientCatalogItemFailed`). Um descritor que o OpenIddict recusa não impede
    os outros no mesmo ciclo, e o ciclo termina com falha para o aquecimento repetir. O
    escopo de outro app pedido por um cliente de serviço é recusado com `invalid_request`
    (ID2051), e não `invalid_scope`, porque o escopo existe.
  - **Durações.** Access token de 15 min para todo fluxo. Refresh de 14 dias,
    rotativo e deslizante.
  - **Issuer.** É a `PublicUrl:BaseUrl`, **obrigatória desde a #180**: sem ela o
    boot falha. Os endereços do discovery saem do issuer, nunca do host da
    requisição.
  - **Contrato do access token.** Sai com `typ` `at+jwt` e com `client_id`, os
    dois postos pelo próprio OpenIddict. O `IdentityIssuerTokenTests` guarda esse
    contrato, porque os apps que validam dependem dele.
- **Chaves do emissor**: RSA (RS256) em `identity_keys`, com a parte privada
  cifrada por AES-256-GCM com `Identity:SigningKeyEncryptionKey`, distinta da
  chave do MCP. A rotação é automática a cada 90 dias, sem reiniciar: a
  próxima chave é publicada no JWKS 7 dias antes de assinar, e a anterior
  valida por mais **15 dias** (eram 24 h até a #180).
  - **Por que o refresh manda:** o OpenIddict valida o refresh, o código e o
    `id_token_hint` com as mesmas chaves do access token. Com 24 h, quem ficasse
    um dia sem usar o painel na troca de chave perderia a sessão antes dos 14 dias
    do refresh.
  - **O boot afirma** `retenção ≥ max(access, refresh) + intervalo da verificação`.
  - **Chaves já gravadas.** A janela de cada chave é gravada na linha, e a
    migration de dados `ExtendIdentityKeyRetention` estendeu as que já existiam.
  - Um advisory lock do Postgres impede duas rotações simultâneas. Até o anel carregar do banco, toda rota do `apps/api` responde
  `503`, inclusive `/health`.
- **O que o emissor grava em `openiddict_tokens` e `openiddict_authorizations`**
  (#209, estendido na #180). **Nenhum access token, de nenhum fluxo, e nenhum id
  token** gera linha. Um handler do `GenerateTokenContext`
  (`TokenEntryStorageHandler`) desliga o `CreateTokenEntry` para eles, porque
  ninguém lê essas linhas: a validação é pelo JWKS. O código de autorização e o
  refresh token continuam gravados, porque o resgate único, a rotação, o reuso e a
  revogação de sessão dependem deles. A **limpeza**
  (`IdentityTokenPruneService`) roda a cada 1 h, com o primeiro ciclo 1 h depois
  do start. Ela chama o `PruneAsync` do OpenIddict, primeiro para tokens e
  depois para autorizações, e só remove linhas mortas com mais de 14 dias. Uma
  instância por ciclo, por `pg_try_advisory_xact_lock` na chave `bigint`
  `BUTECOP1` (`IdentityTokenPrunePolicy.AdvisoryLockKey`). Essa chave é diferente
  da `BUTECOK1` da rotação, e as duas ficam fora do espaço de dois `int4` do
  `apps/workers`. O lock fica numa transação curta de outra conexão, e os lotes
  de 1.000 não viram uma transação longa. **O boot falha se a idade mínima da
  limpeza for menor que a duração do refresh token** (ou se ele não tiver prazo),
  porque a linha do refresh resgatado precisa existir enquanto ele estiver no
  prazo, para a detecção de reuso valer. Quem subir a duração do refresh sobe a
  `MinimumAge` e a retenção das chaves junto. O mesmo ciclo remove as contagens
  de login paradas (`identity_login_throttle`, abaixo).
- **Os endpoints do OpenIddict não passam pelo roteamento**, então a checagem
  de rotas anônimas não os vê. Eles têm lista esperada própria, com motivo
  (`IdentityIssuerEndpoints.Expected`), conferida no boot nos dois sentidos
  contra as URIs configuradas no servidor (convenção 8). Desde a #180, o authorize
  e o logout são **passthrough**: o OpenIddict valida o pedido e uma rota mapeada
  do app decide a resposta. Para eles a checagem exige a rota, anônima e com o
  mesmo motivo (`AuthEntryPoint`, `SessionEnd`). Para os outros, continua
  proibido coincidir com rota. O `EnableErrorPassthrough` **não** é usado, porque
  é global e mandaria à rota os erros do authorize.
- **Usuários locais** (#180), na tabela `users`:
  - **Identificação.** O id é imutável e é o `sub`. O e-mail normalizado é o
    identificador de login, com índice único. O estado é ativo ou desativado: não
    se exclui usuário.
  - **Senha.** É guardada em **Argon2id** (`NSec.Cryptography` 26.4.0 sobre a
    libsodium 1.0.22, a primeira dependência nativa do `apps/api`), com m = 19.456
    KiB, t = 2 e p = 1, numa string PHC no formato da implementação de
    referência. A senha entra em UTF-8.
  - **Bootstrap do primeiro Admin.** Sem nenhum usuário e com
    `Auth:BootstrapAdminEmail`, o bootstrap cria um usuário com o PBKDF2 de
    `Auth:OperatorPasswordHash` marcado como legado, e o primeiro login refaz o
    hash em Argon2id. O verificador PBKDF2 só vale para a linha com o marcador. Com
    usuários, o bootstrap nunca sobrescreve nada. Ele roda no aquecimento, com o
    lock `BUTECOU1`.
  - **Bloqueio por e-mail, exista ou não a conta** (`identity_login_throttle`):
    - 5 falhas seguidas bloqueiam por 5 min;
    - depois de um bloqueio vencido, uma falha bloqueia pelo dobro, até 60 min;
    - 24 h sem falha voltam ao início, pela regra do tempo e não da limpeza;
    - durante o bloqueio, `423` sem verificar a senha;
    - o desativado que acerta a senha não conta nem zera.
  - **Limite global de verificações**, sem IP, porque o `apps/api` não vê o IP
    real (#221): concorrência 4 com fila de 16, e token bucket de 10/s com rajada
    de 20. Acima disso, `429`. O limite por IP é do proxy de fora.
  - **Sem enumeração.** E-mail sem conta e senha errada respondem igual, com o
    hash fictício. O "Acesso desativado" só aparece para quem acertou a senha.
- **Verificação em 2 etapas** (#218), **obrigatória para todo usuário, de qualquer papel**, desde a #220 (mantida na #184, Q2):
  - **TOTP pelo RFC 6238, sobre o BCL**, sem pacote: HMAC-SHA1, 6 dígitos, passo de
    30 s, um passo de tolerância para cada lado. O último passo aceito fica em
    `users.two_factor_last_step`, e aceitar um código é um `UPDATE` condicional
    (`… < @passo`): o mesmo código, ou um passo anterior, não passa de novo, nem em
    duas submissões simultâneas. Os vetores do Apêndice B do RFC são o guarda;
  - **o segredo** (20 bytes) é cifrado com AES-256-GCM e
    `Identity:TwoFactorEncryptionKey`, distinta das outras chaves e conferida no boot,
    com o id do usuário como dado associado. Sai uma vez, no início do cadastro, com o
    URI `otpauth://` (issuer "Buteco Agentes", conta = e-mail); o QR é do painel. Com
    a chave trocada, o código do app responde `500` com log de erro, e os códigos de
    recuperação continuam valendo;
  - **o login em dois passos**, no mesmo cookie `buteco-sessao`: a senha certa responde
    `200 {"segundoPasso":"totp"}` com a sessão pendente, e
    `POST /auth/session/second-factor` a completa com o claim `buteco_2fa`. Quem não tem a
    verificação recebe `200 {"segundoPasso":"cadastro"}` e cadastra no próprio login
    (`POST /auth/session/enrollment/setup` e `/confirm`, presas ao cookie pendente, com
    prazo de 10 min do primeiro `setup`, regravado no cookie); o `confirm` liga a
    verificação e completa a sessão. O `POST /auth/session` não responde `204`. O
    authorize só emite código com o cookie completo de quem tem a verificação, e a
    renovação recusa (`invalid_grant`) quem não a tem. O logout no meio do cadastro
    apaga o pendente e troca o stamp;
  - **10 códigos de recuperação** de 16 caracteres de Crockford (80 bits), só em
    SHA-256, de uso único, aceitos no mesmo campo do código;
  - **força bruta:** as falhas de código contam no mesmo bloqueio por e-mail da senha,
    e a senha certa não zera a contagem enquanto falta o código;
  - **rotas:** `/account/two-factor` (situação e regeneração dos códigos com um código;
    sem cadastro nem remoção por access token desde a #220) e
    `POST /users/{id}/two-factor/reset` (o admin apaga o segredo e os códigos, troca o
    stamp e revoga as sessões; a si mesmo, não). As duas
    atendem só o usuário real do `sub` do token do emissor (`CurrentUser`); o token
    de operador cujo `sub` não é usuário recebe `403`;
  - **o comando de emergência** `two-factor-reset --email <e-mail>` (#220), no próprio
    binário do `apps/api`, lido dos argumentos antes do host web: sem rota HTTP, sem
    Kestrel e sem aplicar migrations, faz a mesma redefinição da rota do admin (o
    `TwoFactorReset`), com saídas `0`, `1`, `2`, `3`, `64` e `70` e uma linha `Warning`
    sem segredo. É o caminho de quem perdeu o celular e os códigos, inclusive o último
    Admin;
  - **o comando irmão da senha** `password-reset-link --email <e-mail>` (#257), no mesmo
    ramo de `args`: imprime o link de redefinição de 24 h pela mesma escrita da rota do
    admin (o `PasswordResetLink`), **só para Admin ativo** (`4` para os outros; `3` para o
    convidado), com a base do painel resolvida antes de abrir conexão (`78` sem ela). O
    link sai uma vez, sozinho no stdout; a linha `Warning` (`EventId` 1197) vai ao stderr,
    sem o link. Com o `two-factor-reset` antes, é o roteiro do último Admin que perdeu a
    senha e as 2 etapas, e o link vira credencial completa por 24 h
    (`docs/deployment.md`);
  - **a opção do cadastro** (`Identity:TwoFactor:EnrollmentEnabled`) existiu da #218 à
    #220, para a transição até a tela. Sem `amr` no token: ninguém o lê na M1.
- **Minha conta e Usuários** (#219), para o usuário real do token (`CurrentUser`; o token
  de operador cujo `sub` não é usuário recebe `403`). `/account/*` atende todo papel; `/users/*`,
  o convite, as redefinições e `/identity` só o Admin, pelo papel **gravado**
  (`CurrentUser.FindAdminAsync`, a mesma leitura do usuário que a rota já fazia; #184):
  - **`/account`:** os próprios dados; a troca da senha, com a atual conferida como no
    login e contada no bloqueio por e-mail (durante o bloqueio, `423` sem conferir); a
    lista das sessões vivas, com a do token marcada; encerrar uma; encerrar as outras;
  - **`/users`:** lista (por nome, desempate pelo id, sem filtro nem paginação) e detalhe
    (com a contagem de sessões vivas e a última atividade); edição de nome e e-mail, com
    `409` na colisão do e-mail normalizado, inclusive em corrida (o índice único e o
    `23505`); desativar e reativar, idempotentes; encerrar todas as sessões de outro;
  - **sessão = autorização ad hoc `valid` com um refresh `valid` e não vencido.** O
    login abandonado e a sessão parada além do refresh não aparecem, mesmo antes da
    limpeza. O último uso é a maior `creation_date` dos tokens da autorização, sem
    coluna. A sessão do token é o `oi_au_id` do access token, que o principal do
    `apps/api` guarda ao lado do `sub` e que não muda entre renovações;
  - **toda troca do `security_stamp` revoga as autorizações da pessoa, na mesma
    transação** (trocar a senha, desativar, redefinir as 2 etapas). Sem isso, a sessão
    morta pelo stamp continuaria aparecendo viva por até 14 dias. A revogação é um
    `UPDATE` próprio (`UserSessions`), o do `RevokeBySubjectAsync` do store mais
    `"Status" = 'valid'` e, no "as outras", `"Id" <> @atual`; numa atualização do
    OpenIddict, reler o store (7.7.2, `OpenIddictEntityFrameworkCoreAuthorizationStore.cs`
    l. 840–853). Encerrar sessão não troca o stamp;
  - **trocar a senha encerra todas as sessões, inclusive a atual**, e recusa o cookie
    `buteco-sessao` em voo. A política vale só para a senha nova: 12 a 128 caracteres,
    sem regra de composição (`PasswordPolicy`); a senha gravada mais curta continua
    valendo no login;
  - **editar nome e e-mail não troca o stamp nem pede senha**, porque na M1 nada é
    enviado ao endereço cadastrado. O primeiro envio de e-mail (redefinição ou convite
    por e-mail) passa a exigir a senha atual na troca do próprio e-mail (registrado na
    #181; a #181 não envia e-mail, e o gatilho não disparou). A renovação troca no principal o `name` e o `email` pelos gravados, e o id
    token seguinte já sai com eles;
  - **ninguém desativa a si mesmo**, e a desativação roda sob o
    `pg_advisory_xact_lock` `BUTECOD1`, relendo quem chama **Admin ativo** dentro dele: dois
    Admins desativando um ao outro nunca deixam a instalação sem Admin ativo. Reativar não
    devolve as sessões de antes;
  - **mudar o papel** (`PUT /users/{id}/role`, #184) roda sob o mesmo lock, com a mesma
    releitura e a **contagem dos Admins ativos dentro dele**: o último Admin não é rebaixado
    (`409`), nem por si mesmo, que é permitido havendo outro. Promover a Admin pede a senha de
    quem chama (`CallerPassword`); rebaixar, não. Não troca o stamp nem revoga sessões. As
    chaves `bigint` de lock do `apps/api` são cinco, conferidas
    distintas por teste: `BUTECOC1` (catálogo de clientes), `BUTECOD1` (desativação e mudança de papel),
    `BUTECOK1` (chaves do emissor), `BUTECOP1` (limpeza) e `BUTECOU1` (bootstrap).
- **Convite e redefinição de senha por link** (#181), sem envio de e-mail: o Admin gera o
  link, o vê uma vez e o entrega pelo canal que quiser. O convite leva o `papel`,
  obrigatório, que o aceite mantém (#184); um Admin gera a redefinição de outro Admin:
  - **o convidado é uma linha de `users`** no estado `invited`, sem senha, com quem
    convidou (`invited_by`). A unicidade do e-mail com convites pendentes é a do índice
    que já existe. Aceitar grava a senha e põe `active` na mesma linha; cancelar a apaga
    (o convidado nunca foi usuário), e o e-mail volta a valer. O login do convidado
    responde como e-mail sem conta, e **com o mesmo custo**: o `PasswordHasher` sem
    senha gravada verifica contra o hash fictício. `activate` e `deactivate` recusam o
    convidado (`409`). Estado gravado fora dos três textos lança na leitura, em vez de
    virar desativado;
  - **o link** é um token de 256 bits (base64url, 43 caracteres), guardado só como
    SHA-256, um por usuário, em colunas da própria linha (`access_link_*`): convite 72 h,
    redefinição 24 h. Gerar outro sobrescreve; usar, cancelar, desativar e trocar a
    própria senha apagam; reativar não devolve. **Uso único por um `UPDATE` só**,
    condicionado ao hash, ao propósito, ao vencimento e ao estado: dois usos do mesmo link
    nunca têm sucesso os dois;
  - **o token vai no fragmento** (`<painel>/convite#<token>`, `/redefinir-senha#<token>`),
    que o navegador não envia: o `$request` do log do nginx, o proxy de fora e os robôs
    de pré-visualização veem só o caminho. Toda rota que recebe token é `POST` com corpo.
    A base é `Identity:PanelBaseUrl` ou `PublicUrl:BaseUrl` (`PanelBaseUrl.Resolve`, a
    mesma dos endereços de retorno do painel), nunca o `Host`;
  - **criar convite, gerar novo link e gerar redefinição pedem a senha de quem chama**
    (`CallerPassword`), contada no bloqueio do e-mail de quem chama, como o `setup` das
    2 etapas: um access token roubado não vira, sozinho, um usuário novo nem a senha de
    outra pessoa. Cancelar não pede. Gerar redefinição para si → `403`;
  - **as rotas públicas** (`POST /auth/invitation[/accept]`,
    `POST /auth/password-reset[/complete]`) têm as barreiras do login (JSON e `Origin`);
    aceite e conclusão entram no limite global (Argon2), as consultas não. Link inválido,
    por qualquer motivo, recebe o mesmo `404`. **Nenhuma abre sessão**: o painel faz o
    login normal com a senha recém-criada. As duas zeram o bloqueio do e-mail. Concluir a
    redefinição troca o stamp e revoga as sessões na mesma transação, e mantém as 2 etapas.
- **Sessão do emissor e fluxo do painel** (#180):
  - `POST /auth/session` (só JSON, `Origin` conferida contra a do issuer e a de
    `Identity:PanelBaseUrl`) grava o cookie `buteco-sessao`. Ele é `HttpOnly` e
    `SameSite=Strict`, `Secure` fora de `Development`, vale 5 min e leva o id do
    usuário e o `security_stamp`;
  - o authorize em passthrough lê o cookie. Sem sessão, responde `302 /entrar?retorno=`
    com o caminho relativo montado pelo servidor; com sessão de usuário ativo e
    stamp igual, emite o código;
  - **todo token novo de usuário confere estado e stamp**: a troca do código e
    cada renovação relêem o usuário e recusam com `invalid_grant` o desativado, o
    inexistente e o de stamp diferente. Por isso, reativar não traz de volta um
    refresh de antes;
  - o logout revoga a autorização do `id_token_hint` e sempre termina: sem hint
    válido, apaga o cookie e vai a `/entrar`;
  - a sessão de verdade é a autorização do OpenIddict, com o refresh do painel.
- **O access token já emitido continua valendo até 15 min depois do logout ou da
  desativação**, nos três apps: ele não é gravado e é validado só pelo JWKS, sem
  consulta ao emissor. Isso é **aceito na M1**. A renovação seguinte é recusada.
  A revogação para as aplicações externas é da #186.
- **Os prazos da mudança de papel** (#184, Q1), pelo mesmo motivo: o **rebaixamento** vale
  **na requisição seguinte** nas rotas do `apps/api` que leem a pessoa pela `CurrentUser`
  (`/users/*`, convite, redefinições, `PUT /users/{id}/role`, `/identity`), que exigem o papel
  gravado, e **em até 15 min 30 s** (o access token mais os 30 s de tolerância) nas outras rotas
  do `apps/api` e no `apps/inbox` e no `apps/connectors`, que leem só o token. A **promoção**
  chega na renovação seguinte. Consultar o papel no banco a cada requisição foi descartado: o
  `apps/inbox` e o `apps/connectors` teriam de chamar o `apps/api` por requisição.
- **O `apps/api` aceita o próprio token** (#180), com o mesmo desenho da #208:
  - um esquema só, o `JwtBearer`, como padrão (#182);
  - `aud` `buteco-api`;
  - principal pela tabela de clientes, nunca pelo `sub`: `buteco-painel` → `operator` e,
    desde a #234, `buteco-servico-inbox` → `service:inbox` e `buteco-servico-connectors` →
    `service:connectors`, cada um só nas rotas da lista do subject dele.

  A diferença é que **as chaves vêm do anel do próprio processo**, sem HTTP. O
  boot confere que todo subject de destino da tabela existe. **`libs/` continua
  sem autenticação.** O núcleo comum é de ~40 linhas, e é exatamente o que difere
  em valor entre os apps (`aud`, tabela de clientes, tabela de subjects). Uma
  `libs/` de fronteira de segurança abriria os três apps a um mesmo defeito, e a
  #182 encolheu o código. **Gatilho para voltar à pergunta:** um quarto
  consumidor, ou uma correção que precise ser aplicada idêntica nos três.
- **Validação do token do emissor** (#208), no `apps/inbox` e no
  `apps/connectors`, com `Microsoft.AspNetCore.Authentication.JwtBearer`
  10.0.13 e `ConfigurationManager` próprio, num esquema só, o padrão (#182).
  Exige RS256, `typ` `at+jwt`, `iss` igual a `Identity:Issuer` (normalizado com barra final), a `aud` do app
  (`buteco-inbox`, `buteco-connectors`; `buteco-api` na #180) e `exp`, com
  30 s de tolerância. **As chaves vêm de `{Api:BaseUrl}/.well-known/jwks`**,
  nunca do `jwks_uri` público, e o `issuer` do discovery lido pelo endereço
  interno é conferido contra `Identity:Issuer`. **Sem `Identity:Issuer`, o app
  não sobe** (#182), e no `apps/connectors` o mesmo vale para o `Api:BaseUrl`. Antes
  das chaves, quem traz token recebe `503` com `Retry-After`, e quem não traz recebe
  o `401` com `WWW-Authenticate: Bearer`. **O subject vem do
  `client_id`**, por uma tabela fechada por app (`buteco-painel` → `operator`; no
  `apps/connectors`, desde a #234, também `buteco-servico-api` → `service:api`, só em
  descrever pasta), e nunca do `sub`: cliente fora da tabela recebe `403`. As tabelas de subjects
  de cada app não mudam. Código copiado entre os dois apps, sem `libs/`; a
  pergunta voltou na #180, com o terceiro consumidor, e a resposta continua
  "não" (ver "O `apps/api` aceita o próprio token", acima).

- **O painel e a sessão do emissor** (#217), em `apps/frontend/src/auth/`:
  - **Entrada.** `/entrar` envia e-mail e senha ao `POST /auth/session` e, no
    `204`, navega ao `/connect/authorize` com PKCE S256 e `state`, gerados e
    conferidos no SPA. O login em andamento fica no `sessionStorage` da aba
    (`buteco.login`), de uso único, por até 10 min. Um `retorno` vindo do
    `apps/api` só é seguido quando começa por `/connect/authorize?`, e com
    exatamente a string recebida; qualquer outro valor termina na tela inicial.
  - **Retorno.** `/entrar/retorno` tira o código da URL por `replace` antes de
    trocá-lo no `/connect/token`, e grava o registro da sessão.
  - **O registro.** `buteco.sessao` no `localStorage` (access, refresh e id token,
    o vencimento e o nome e o e-mail do id token), compartilhado entre as abas.
    O custo aceito, um script injetado lê os tokens, é contido pela CSP com hash
    do script do `index.html` e pelo `Referrer-Policy: no-referrer`
    (`deploy/nginx.conf`, no `server` e no `location = /index.html`).
  - **Renovação sem timer.** Antes de cada chamada, o painel renova quando o
    access token vence em menos de 60 s. Todo escritor do registro (troca do
    código, renovação, logout e fim de sessão) escreve sob o Web Lock
    `buteco.sessao.renovar`: duas abas renovando juntas fazem um pedido só, e a
    tolerância de reuso do refresh no emissor (30 s) cobre a corrida que sobrar.
    Sem contexto seguro (Web Locks, `crypto.subtle`), o `/entrar` não envia e
    avisa que o painel precisa de HTTPS.
  - **`401` e `503`.** No `401`, renova uma vez e repete. O segundo `401` do
    `apps/api` ou do `apps/inbox`, ou o `invalid_grant` na renovação, encerra a
    sessão e vai a `/entrar?motivo=sessao-expirada` com a rota atual. O
    `apps/connectors` não encerra no segundo `401`. Indisponibilidade (`503`, ou o
    emissor fora do ar ao renovar) nunca desloga, e o `QueryClient` repete
    consulta com `503` esperando o `Retry-After`.
  - **Sair** revoga a autorização pelo `/connect/logout` com o `id_token_hint`,
    depois de apagar o registro. O access token já emitido vale até 15 min
    depois, como no logout do emissor (acima).
  - **Desenvolvimento.** O `vite.config.ts` faz proxy de `/auth`, `/connect` e
    `/.well-known` para o `apps/api`, e o painel fala com o emissor pela própria
    origem, como em produção.

- **Provedores federados e login com Google** (#189; design da change `provedores-federados-google`):
  - **O Google fica atrás do emissor.** O `apps/api` é também cliente OIDC (`OpenIddict.Client` 7.7.2 com o
    `WebIntegration`), registrado **só com provedor configurado**. O painel continua falando só com o
    `/connect/authorize` do Buteco, e o token que os três apps validam não muda (`iss`, `aud`, `client_id`,
    `sub`). O `iss` do id token do Google é conferido contra o do discovery; o parâmetro `iss` da resposta
    (RFC 9207) o WebIntegration desliga para o Google enquanto ele não anunciar o suporte, e o state token
    amarra a resposta à registração que a pediu. Com um só provedor por issuer, não há mix-up a defender
    no painel (o registro da #217 sobre conferir o `iss` no painel caiu).
  - **A configuração:** `Identity:FederatedProviders`, um dicionário por chave neutra de quem instala, só
    o tipo `google` (issuer, nome, escopos e `prompt=select_account` fixos pelo tipo), o `ClientSecret` só
    por variável de ambiente, `HostedDomain` opcional como filtro. Dez inconsistências derrubam o boot
    (`docs/configuration.md`), sem banco e sem rede. Em produção, um `env_file` opcional só do `api`.
  - **O fluxo:** `POST /auth/federated/{chave}/start` (JSON e `Origin`, como o login) devolve `{ url }` e
    grava o cookie do fluxo `buteco-fluxo-externo.<nonce>`: `Lax`, só no caminho do retorno, 10 min, com
    só o valor anti-falsificação; o resto (nonce, PKCE, intenção, o `retorno` do painel) vai no state
    token, cifrado e assinado pelo anel do emissor e **de uso único** (uma linha em `openiddict_tokens`,
    sem autorização, removida pela mesma limpeza). Antes do desafio, o discovery do provedor é buscado
    com prazo de 10 s: fora do alcance, `503` com `problem+json`, e não o `400` em texto do OpenIddict;
    no retorno, o provedor fora do alcance é a recusa `falha`. O retorno, `GET /auth/federated/callback`, é endpoint
    do cliente em passthrough (também os erros), conferido no boot como o authorize. A URI que o cliente
    compara com a `redirect_uri` sai da base do painel, e não do host da requisição (o TLS termina fora e
    o `apps/api` vê HTTP), como os endereços do servidor saem do issuer.
  - **O login pelo Google também pede o código do Buteco** (Q1): o retorno grava o `buteco-sessao`
    **pendente** e manda a `/entrar?federado=…&segundoPasso=totp|cadastro[&retorno=…]`; o segundo passo e
    o cadastro são os de hoje. O retorno nunca manda ao authorize: a cadeia que começa no Google é
    cross-site, e o `Strict` só vai no pedido seguinte que parte do painel (RFC 6265bis-22, §5.7 passo
    18.3, §5.2 e §5.6.7.1).
  - **O vínculo é pelo par (`issuer`, `sub`)**, em `user_federated_identities` (`UNIQUE (issuer, subject)` e
    `UNIQUE (user_id, issuer)`), nunca pelo e-mail; o e-mail do vínculo é só exibição. Conectar é de
    `/account`, com a confirmação de quem chama; desconectar, da pessoa (sem trocar o stamp) e do Admin
    (troca o stamp e revoga as sessões, na mesma transação). A última forma de entrada (senha mais
    vínculos de provedor configurado) não sai, sob `SELECT … FOR UPDATE` na linha do usuário.
  - **As recusas não criam sessão:** `dominio-nao-permitido`, `desativado` (só com vínculo),
    `email-nao-verificado`, `convite-pendente`, `nao-conectada`, `sem-acesso` e `falha`, em
    `/entrar?recusa=…`; o e-mail confirmado vai num cookie `buteco-recusa` (`Strict`, 120 s, uso único),
    lido por `POST /auth/federated/refusal`, nunca na URL. Logs 1198 a 1201, sem e-mail nem `sub`.
  - **A confirmação de quem chama** (`CallerPassword`): quem tem senha confirma com ela; quem não tem
    (só entra pelo provedor, #274) confirma com o código do app, nunca com o de recuperação.
  - **As rotas:** `GET /auth/federated/providers` (anônima, só chave e tipo) e
    `GET /identity/federated-providers` (Admin, sem segredo). O `formasDeEntrada` de `/users` continua em
    strings e ganha `"google"`; o detalhe e `/account` ganham `contasConectadas`.
  - **A registração do state que sumiu** (a chave do provedor trocada entre o início e o retorno): o
    `ResolveClientRegistrationFromStateToken` do OpenIddict lança dentro do middleware, e o retorno
    respondia `500` (#276). O `FederatedMissingRegistrationHandler`, logo antes dele, rejeita o pedido; com
    o passthrough dos erros, a rota responde a `falha` da intenção, com as propriedades do state (login em
    `/entrar`, conectar em `/account`, aceite em `/convite`). Sem nenhum provedor, o cliente nem existe, e
    a rota responde `/entrar?recusa=falha` sem ler o state.
- **Aceite de convite pelo Google** (#274; design da change `aceite-convite-google`):
  - **O início** é `POST /auth/invitation/federated/{chave}/start` com `{ token }` (JSON, `Origin`, limite
    global), anônimo, ao lado do `/auth/invitation/accept`. Confere o convite antes de ir ao Google (o
    `404` único dos links); o state token leva a intenção `convite`, o id do convidado e o **hash** do
    link, nunca o link: com o armazenamento de tokens, o payload do state fica gravado em
    `openiddict_tokens` até a limpeza.
  - **O retorno, nesta ordem:** o domínio; o convite ainda pendente com o mesmo hash (antes do e-mail: um
    convite morto não recebe "use a conta certa"); o e-mail verificado; o e-mail normalizado igual ao do
    convite; o par sem vínculo. Depois, numa transação, o consumo pela **mesma condição** do aceite por
    senha (`InvitationConsumption`: id, hash, propósito, vencimento, estado convidado), mais o e-mail
    normalizado, **sem gravar senha**, e o `INSERT` do vínculo; zero linhas ou `23505` desfazem os dois.
    Aceito: o bloqueio do e-mail zerado, a sessão pendente, `302 /entrar?federado=…&segundoPasso=cadastro&convite=aceito`.
  - **As recusas voltam ao convite** (`/convite?recusa=…&provedor=…`): `outro-email` (com o e-mail
    confirmado no `buteco-recusa`), `email-nao-verificado`, `convite-invalido`, `em-uso`,
    `dominio-nao-permitido` e `falha`. Nenhuma grava sessão nem vínculo. Logs 1202 (recusa) e 1203
    (aceite), sem e-mail, `sub`, token nem hash.
  - **A concorrência:** os dois `UPDATE` (senha e Google) disputam a mesma linha; no `READ COMMITTED` o
    segundo reavalia a condição e volta zero linhas. Sem vínculo órfão.
  - **O token do convite na aba** (contrato da #190): `sessionStorage`, `buteco.link.convite` (a chave da
    #245), apagado no aceite e em toda recusa, nunca na URL.
  - **Sem senha:** a primeira vem do link de redefinição do Admin; o `password-reset-link` só serve Admin.
- **As telas do login e do convite pelo Google** (#190, a 190a; design da change `telas-login-google`):
  - **Os botões vêm da rota anônima** `GET /auth/federated/providers`: um botão por provedor de tipo que o
    painel conhece (hoje só `google`); outro tipo não ganha botão. A lista falhando (rede, status, formato)
    é a lista vazia: o bloco some, sem aviso. O clique faz o `POST …/start` (no `/entrar`, com o `retorno`
    já conferido pelo `followableAuthorizeReturn`; no `/convite`, com o token no corpo) e navega ao `url`
    pelo `authRuntime.assign`. O `503`, o `429` e a rede têm aviso próprio; os dois `404` do início se
    separam **só pelo `title` exato** (`START_404_TITLES`, uma constante, conferida contra o backend no
    `federatedApi.test.ts`): o do provedor fora da configuração recarrega a lista; o do link que deixou de
    valer, no convite, apaga a chave e mostra o cartão do link inválido; outro `404` é a falha genérica.
  - **A volta pela query, lida uma vez e limpa:** `federado` e `segundoPasso` abrem o código ou o cadastro
    com o aviso verde; `convite=aceito` apaga `buteco.link.convite` antes do cadastro; `recusa` e `provedor`
    dão o aviso do motivo (o desconhecido sai como a falha). Depois de lidos, a página troca o endereço
    por `replace`, sem esses parâmetros e mantendo o `retorno`.
  - **O aviso da recusa lê o e-mail uma vez:** só o `sem-acesso` (login) e o `outro-email` (convite) chamam
    `POST /auth/federated/refusal`, de uso único; a promessa fica num `ref` contra o efeito duplo do
    `StrictMode`. Sem o e-mail (o `404`, a rede, o recarregar), a variante sem ele.
  - **O convite com provedor:** o clique **regrava** `buteco.link.convite` com o token antes de navegar (a
    segunda tentativa depois de uma recusa funciona); a volta da recusa lê o token, consulta o link e apaga
    a chave; sem o token na aba, nenhum pedido sai e a página mostra o cartão do motivo. Nenhum token vai em
    URL ou log.
- **As telas das contas conectadas** (#279, a 190b; design da change `telas-contas-federadas`):
  - **A confirmação de quem chama tem modo** (`useCallerPassword`, um hook para os seis formulários e o
    conectar): o modo vem de `formasDeEntrada` de `GET /account`, e é **código** só com a resposta em mãos e
    sem `"senha"`; pendente ou em erro, é a senha. O corpo leva **um** campo, `senha` ou `codigo`, nunca os
    dois. No modo senha, o `401` "Código inválido." relê a conta, e o campo passa ao código vazio e sem erro.
  - **Minha conta, "Formas de entrada":** a senha, as contas de `contasConectadas` e os provedores da rota
    anônima sem conta. A última forma (a senha mais as contas `disponivel`) não sai: "Desconectar" fica
    desabilitado, e o `409` vai na linha. Conectar é `POST /account/federated/{chave}/connect` com a
    confirmação, e a página navega ao `url`.
  - **A volta do conectar** é `/account?conectado=…` ou `?recusa=…&provedor=…`, lida uma vez e limpa por
    `replace`, com o `state` da navegação mantido; o conectar não grava o `buteco-recusa`, e a página não chama
    a rota do aviso. A falha do conectar que ainda volta ao `/entrar` (sem provedor na volta, ou o state sem a
    intenção) é a #281, do backend.
  - **O Admin só desconecta** (`DELETE /users/{id}/federated/{chave}`), em Editar usuário, com a confirmação
    na linha; o próprio desconecta em Minha conta. A sessão de quem foi desconectado acaba na próxima
    renovação, pelo `invalid_grant` de sempre do `sessionFetch`, sem consulta nova no painel dela.
  - **Identidade, "Provedores federados":** `GET /identity/federated-providers`, só leitura; o erro dele não
    derruba o cartão do emissor.
- **O log do OpenIddict fica em `Warning`** (#277): a biblioteca grava o userinfo do provedor (`sub`, e-mail) e o
  pedido de token (com o `code_verifier`) em `Information`, e os tokens em `Trace`. O filtro está no
  `appsettings.json`, em todo ambiente; os testes capturam também as categorias `OpenIddict.*` e afirmam, fluxo
  por fluxo, que nenhuma linha leva dado pessoal nem segredo.

Rotas anônimas são decisão de segurança, não detalhe de implementação:
adicionar uma passa por revisão.

## Fuso horário do sistema (`apps/workers` e `apps/api`)

**Uma variável, `TZ`, entregue aos DOIS serviços com `:?` no compose de
produção** — e é isso que faz os dois processos concordarem sobre que dia é hoje,
por construção e não por disciplina. Cada um a usa de um jeito, e a distinção
importa:

| | como lê | para quê |
|---|---|---|
| `apps/workers` | fuso do SO, pelo runtime (`TimeProvider.System.LocalTimeZone`) | renderizar instante e dia da semana (pt-BR fixo) no bloco de contexto temporal |
| `apps/api` | o MESMO valor, via `IConfiguration` — **nunca** `TimeZoneInfo.Local` | o balde diário da agregação de métricas, em SQL com `AT TIME ZONE` |

**Os dois falham a inicialização** se o fuso resolvido não corresponder ao valor
declarado — a mesma checagem, copiada, porque os apps não se referenciam.

**Por que `apps/api` lê de `TZ` e não de uma variável própria da agregação, e por
que isso contraria uma decisão registrada.** A decisão anterior dizia *"o nome vem
de configuração explícita da agregação, nunca do `TZ` do processo de
`apps/api`"*. O motivo escrito dela era que o balde não dependesse de qual
container respondeu — e o `:?` entrega **o mesmo valor a toda réplica**, então
esse motivo fica preservado. O que a decisão anterior deixava aberto é que **nada
fazia o fuso do balde e o do worker concordarem**, e divergir desloca **27,7%** da
série em um dia inteiro, sem erro, sem log e sem sintoma (medido em 23/09/2026
sobre 260 linhas de `a2a_tasks`). Convenção 9, registrada em
`rotas-de-agregacao-sistema`.

**Antes dessa change, `apps/api` não recebia `TZ` e rodava em UTC.** A divergência
era latente porque nada ali renderizava data local; a etapa de agregação é o que
a ativou. Consequência a notar no deploy: **o serviço `api` agora não sobe sem
`TZ`**, onde antes subia.

**E o balde nunca vira índice.** A conversão de fuso sai no `GROUP BY`, sobre as
linhas já restritas pela janela — o filtro de período é um range sobre o instante
e usa índice comum. `timezone(text, timestamptz)` é `IMMUTABLE` no pg18, então um
índice de expressão **seria** possível; não usá-lo é escolha, porque congelaria o
nome do fuso no schema, que é o oposto de mantê-lo em configuração.

Fuso e idioma usados pelo worker para renderizar data/hora são decisão de
sistema, não de agente: `TZ` do SO, único para o processo inteiro,
resolvido no startup — sem opção por agente, sem chave em
`appsettings.json`. `TZ` deve usar o nome IANA canônico da tz database
(ex. `America/Sao_Paulo`), sem o prefixo POSIX `:` — o `.NET` resolve o
fuso corretamente com o prefixo, mas o remove do identificador que expõe,
o que quebraria a checagem abaixo mesmo com a configuração correta. O
processo falha a inicialização se o fuso resolvido não corresponder
exatamente ao valor declarado (checagem de integridade no startup,
convenção 8) — cobre `TZ` ausente, vazia ou inválida com o mesmo erro.
Dia da semana em texto renderizado pelo worker é sempre pt-BR, pelo mesmo
motivo — nunca herdado de `CurrentCulture` do host.

## AgentCard / protocolo A2A

Cada agente expõe `GET /agents/{id}/.well-known/agent-card.json`,
montado a cada requisição a partir do estado atual (sem cache).
`Skills` do agente mapeadas para `AgentSkill` via slug determinístico
com dedupe. Push notification (`pushNotificationConfig` no `SendMessage`)
suportado ponta a ponta — `apps/workers` dispara webhook ao concluir uma
task, fire-and-forget, sem retry.

Descoberta é pública, uso não: o `AgentCard` continua acessível sem
token, mas declara `SecuritySchemes`/`SecurityRequirements` (HTTP Bearer)
para o endpoint A2A do agente — a exigência de credencial fica declarada
de forma compatível com a spec, não implícita.

Os dois endereços do agente — endpoint de execução e card de descoberta —
saem também na resposta de `GET /agents/{id}` e da listagem, montados no
servidor por um ponto único que o próprio card consome (`agente-enderecos-a2a`).
Nunca são construídos pelo consumidor a partir de host mais identificador: a
url pública é configuração do servidor, e o host de onde a página foi servida
não é o host público atrás de proxy. Sem url pública configurada, o bloco vem
**ausente** em vez de relativo — o card de descoberta ainda emite endereço
relativo nesse caso, e corrigir isso é change própria (ver "Itens em aberto"
no arquivo 02).

A re-serialização do `AgentTask` inteiro em `PostgresTaskStore.SaveTaskAsync`
(`Serialize(task, A2AJsonUtilities.DefaultOptions)`) **não é uma rede de
segurança genérica** para qualquer valor colocado em `AgentTask.Metadata`
fora do contrato A2A: ela só reaplica naming policy/`DefaultIgnoreCondition`
sobre objetos .NET serializados a fresco, não sobre um `JsonElement` já
materializado — esse é copiado verbatim. Um codec de `Metadata` que
serializa sem `A2AJsonUtilities.DefaultOptions` só tem o defeito
mascarado pela re-serialização se o valor nunca foi materializado como
`JsonElement` antes dela (ex.: uma string escalar); se já foi (ex.: um
objeto), o formato errado chega ao disco. Achado em
`push-notification-config-codec-encoder`, comparando com o defeito
benigno de `ConversationSessionCodec` corrigido em
`crossapp-session-codec-encoder`.

## Histórico de conversa e compactação (`apps/workers`)

Conversa é o conjunto de tasks com o mesmo `contextId`. O histórico **não** é
remontado das mensagens: `AgentExecutionService` serializa a sessão do agente e
a grava em `AgentTask.Metadata["conversationSession"]` no caminho de sucesso
(`apps-workers-historico-conversa`); a execução seguinte do mesmo `contextId`
carrega a sessão da task `completed` mais recente (`LoadSessionAsync`,
`ListTasksAsync` escopado por `agentId` e ordenado por `StatusTimestamp`).
Tasks `failed`/`rejected` ficam de fora por desenho.

`ConversationSessionCodec` grava a sessão como **string JSON escapada**: o
`jsonb` normaliza ordem de propriedades e o polimorfismo de `AIContent` exige
`"$type"` primeiro (Decisão 10 daquela change; encoder corrigido em
`crossapp-session-codec-encoder`).

**Dois limites com papéis diferentes** — constantes globais em
`AgentExecutionService`, não configuráveis por agente:

- `MaxHistoryMessages = 200` (`RecentMessageChatReducer`) — **teto de
  segurança**. Truncar ativamente invalida o bookkeeping incremental do
  `CompactionProvider`, por isso fica bem acima da faixa de operação
  (`apps-workers-resumo-historico-conversa`, Decisão 9).
- `SummarizationTurnThreshold = 10` (`CompactionTriggers.TurnsExceed`) — faixa
  de operação. Conta **turnos de usuário**: dispara quando a 11ª mensagem de
  usuário entra no contexto.

A compactação roda **dentro** do turno, como requisição a mais ao provedor, e é
marcada por `CompactionCallChatClient` para entrar em `provider_calls` com
`Purpose = Compaction` (`metricas-execucao-coleta`, D8).

**A requisição de resumo nunca termina em turno de modelo**
(`compactacao-historico`, D1/D2). A estratégia do pacote termina sempre em
mensagem de assistente — o `TurnIndex` é copiado para os grupos de assistente e
a contagem de turnos só cai quando esse grupo também é excluído —, e o Gemini
recusa com `400 "Requests ending with a model turn are not supported."`
`CompactionCallChatClient` acrescenta uma mensagem final de usuário quando a
última é de assistente, sem alterar o histórico. O texto é **afirmação de
fronteira**, não segundo comando de resumir: a instrução `system` do pacote é
quem comanda, e dois comandos concorrentes pioram o resumo. Trocar o texto muda
o resumo — não é string de formatação.

**Falha de resumo não derruba o turno, e não é silenciosa.**
`SummarizationCompactionStrategy` captura a exceção, restaura os grupos e segue
(guarda: `SummarizationCallFailure_DoesNotPreventUserTurnFromCompleting`). O
`CompactionProvider` recebe o `ILoggerFactory` do host — sem ele cai em
`NullLoggerFactory`, e foi esse silêncio que deixou a compactação quebrada
contra o Gemini do primeiro deploy até o piloto, com seis falhas e zero linhas
de log. Pelo dado, o sintoma é `Purpose = Compaction` com `Failed = true` e a
entrada por turno crescendo sem parar.

**`ChatClientAgent` continua sem `services`**, de propósito: o middleware
empilhado por `WithDefaultAgentMiddleware` resolve o logger de lá, não do
`loggerFactory`, então o log de invocação de tool segue apagado — decisão de
volume de log, com gatilho registrado no `02`.

## Contexto do agente (blocos concatenados às `Instructions`)

`apps/workers` (`AgentExecutionService`) concatena às `Instructions`
cadastradas do agente um ou mais blocos de contexto, montados em memória a
cada execução — nunca persistidos em `Agent.Instructions`, nunca parte do
histórico de conversa. Dois blocos hoje: contexto temporal (instante de
processamento, instante da mensagem quando disponível, regra de
precedência para expressões de tempo relativas —
`apps-workers-contexto-temporal`, `inbox-instante-mensagem`) e contexto
de canal (tipo do canal, identificador do contato —
`inbox-contexto-canal`). Cada bloco é uma função pura em arquivo próprio
(`TemporalContextBlockBuilder`, `ChannelContextBlockBuilder`), com seu
próprio marcador delimitando "isto não é uma mensagem do usuário, não
responda a ele diretamente" — arquivos separados de propósito, sem
infraestrutura compartilhada entre eles antes de haver um terceiro bloco
(convenção 2).

**O que entra num bloco não é uma decisão só de utilidade — é uma decisão
de risco.** `inbox-contexto-canal` formulou a distinção, ao decidir manter
`Contact.DisplayName` fora do prompt: um valor **atribuído pelo
provedor/adapter do canal** (`Channel.ChannelType`, `Contact.ExternalId`)
não é a mesma categoria de dado que **texto livre digitado pelo usuário
final** (`Contact.DisplayName`). O primeiro pode entrar num bloco de
contexto sem abrir a classe de risco de injeção de prompt; o segundo abre
— e o marcador de "não é mensagem do usuário" usado pelos dois blocos
acima é uma dica textual, não uma fronteira estrutural: nunca foi testado
sob conteúdo adversarial, porque nunca carregou nenhum até agora. Vale
para qualquer dado futuro cogitado para entrar na janela de contexto do
agente, não só para os dois blocos existentes — a pergunta a fazer antes
de adicionar um valor novo é de onde ele vem, não só o que ele ajuda o
agente a fazer.

## Contrato de plugin de canal (`apps/inbox`)

Três contratos obrigatórios em conjunto por `ChannelType`, resolvidos via
DI **keyed** (`AddKeyedSingleton`): `IChannelConfigValidator` (valida
credencial antes de criptografar), `IOutboundMessageSender` (entrega
resposta do agente ao canal), `IInboundWebhookHandler` (processa webhook
recebido em `POST /webhooks/{channelId}`, rota genérica única). Um quarto
contrato **opcional**, `IChannelWebhookProvisioner` (configura o webhook
automaticamente do lado externo no cadastro — só o Telegram implementa;
WAHA fica manual). Checagem de integridade no startup
(`ValidateChannelAdapterRegistrations`) garante que os contratos
obrigatórios (e o opcional, quando presente) estejam completos por tipo,
falhando o boot se não estiverem.

O contrato **não** carrega status de entrega: `IOutboundMessageSender` que
retorna sem lançar é sucesso, exceção é falha. Foi o que permitiu
persistir status de entrega sem tocar o contrato de plugin.

Adapters reais hoje: **WAHA** (self-hosted, engine GOWS, config manual do
webhook, sem verificação de autenticidade do webhook de entrada — risco
aceito, classificado explicitamente na allowlist de rotas anônimas) e
**Telegram** (Bot API, `setWebhook` automático com `secret_token` gerado
por canal, verificação nativa do webhook de entrada).

## Contrato de conector (`apps/connectors`)

Fronteira com o `apps/inbox`: canal de conversa é dele; provedor de arquivos para
base de conhecimento é do `apps/connectors`. Por provedor, sob uma chave
(`google-drive`): `IFolderNavigator` e `IFolderContentSource` keyed, e um
`ConnectorAccount` **não keyed** que carrega a própria chave, porque o contêiner não
enumera chaves keyed em tempo de execução e a rota de provedores precisa listá-las.
`ValidateConnectorRegistrations` (forma `IServiceCollection`) derruba o boot com
registro incompleto. Falha sai como código, a listagem da raiz é completa ou falha, e
toda operação sobre uma pasta a lê antes (consulta em pasta sem acesso devolve lista
vazia). Autorização por tabela de subjects **sem operador em tudo**: `operator` em
provedores e navegação, `service:api` (#104) na descrição de pasta, o resto `403`,
conferida no boot nos dois sentidos. Change `apps-connectors-google-drive` (#103).

**Primeiro consumidor da descrição de pasta: o cadastro de base sincronizada do
`apps/api`** (change `criacao-base-sincronizada`, #104). O nome e a URL da pasta vêm
da resposta, nunca do corpo do painel. `Connectors:BaseUrl` é opcional: sem ele o
`apps/api` sobe e só esse cadastro responde `503` `connectors-not-configured`. O
código do `apps/connectors` passa como veio, com o status por natureza dele (só
`404` vira `422`); os do `apps/api` são `connectors-unavailable` (`503`) e
`connectors-error` (`502`, inclusive para `401`/`403` do outro app, que repassados
deslogariam o operador). Os limites de tempo formam uma cadeia entre três lugares:
30 s de metadado no `apps/connectors` < 35 s no `apps/api` < 60 s padrão do nginx do
painel. Pasta em uso é `409` `folder-in-use` com a base dona, e desde a #136 a
mensagem oferece escolher outra pasta ou desativar e excluir essa base.

**A recusa de conteúdo do upsert de `/sync` sai com código** (change
`codigo-recusa-conteudo-upsert`, #120). As quatro recusas de conteúdo do
`KnowledgeContentProcessor` — `too-large`, `unsupported-source-type`,
`null-character` e `empty-content` — respondem `400` em `ValidationProblemDetails`
com a extensão `code`, e o `too-large` traz `contentBytes` e `maxContentBytes` como
números. A **presença** de `code` é o que separa recusa de conteúdo (propriedade do
arquivo, vai para a lista de ignorados da #105) de recusa de forma (campo ausente no
payload, defeito do conector, sem `code`). Conteúdo `""` ou só de espaços é
conteúdo, não forma: um Google Doc vazio exporta `""`. As rotas do operador levam o
mesmo código, e o `title` e o `errors` de antes continuam no corpo.

**O ciclo de sincronização é do `apps/connectors`** (change `ciclo-de-sincronizacao`,
#105): a cada 5 minutos e no "Sincronizar agora" (`POST
/connectors/knowledge-bases/{id}/sync`, só do operador), uma base por vez, escrevendo no
`apps/api` pelas rotas de `/sync` como `service:connectors`. Exclusão só do que sumiu da
listagem inteira, com a pasta lida e depois dos upserts; falha de arquivo vira ignorado
com código, falha de base vira `Failed`, e `rate-limited` grava `Failed` e encerra a
rodada. Recusa de conteúdo determinística fica em memória com o marcador. `Api:BaseUrl`
é opcional, e o processo assume uma instância só (lock e memória em memória do
processo). O título do documento é o nome do arquivo: renomear no Drive registra
`Updated` só de título.

## Convenções estabelecidas (o "estilo da casa")

Essas regras não estão escritas em nenhum lugar do código — são o
padrão que se formou change após change. Vale checar contra elas antes
de propor algo nesta base:

1. **Sequenciamento**: catálogo/cadastro → vínculo → execução → UI,
   sempre nessa ordem, em toda linha de trabalho (MCP, delegação, canais,
   histórico de conversa). Corolário: se a etapa de UI descobrir que
   precisa de um dado que o backend não serve, isso é achado a reportar e
   sequenciar — nunca backend feito de improviso dentro da change de tela.
2. **Sem abstração prematura**: esperar 2-3 consumidores reais antes de
   extrair código compartilhado (`libs/ProviderCatalog` só nasceu com 2
   consumidores reais; `libs/OutboundDestinations`, a política de destino das
   conexões de saída, nasceu com o `apps/api` e o `apps/workers` e tem a #161 como
   próximo consumidor, #320). O mesmo vale para configuração: uma opção só
   existe quando há cenário real de alguém precisar de outro valor — TTL
   do token de operador é configurável (política de produto, varia por
   ambiente), TTL do token de serviço não é (nunca sai do processo).
   Mesmo raciocínio decide jsonb vs. tabela relacional: jsonb quando não
   há necessidade de FK/consulta relacional, tabela quando os dois lados
   do vínculo são entidades com identidade própria.
   No frontend a régua é a mesma e o gatilho é repetição **já observada**,
   nunca prevista: os três componentes visuais compartilhados do painel
   (card seccionado, rótulo de seção, cabeçalho de detalhe) saíram de cinco
   cópias idênticas, quatro estruturas iguais e três cabeçalhos repetidos —
   contados antes de extrair.
3. **Credenciais**: sempre write-only, nunca retornadas em nenhuma
   resposta, criptografadas com AES-GCM (chave por domínio/app via env
   var), padrão "deixe em branco para manter a atual" na edição. Segredo
   compartilhado entre apps (chave de assinatura de token) vai por
   configuração com o mesmo valor nos dois, nunca por chamada entre
   processos.
   No `apps/api`, os quatro cifradores (credenciais de MCP, material das chaves do
   emissor, segredo do TOTP e, desde a #342, credenciais de Ferramenta) usam o
   `AesGcmEnvelope`, extraído no terceiro consumidor pela convenção 2 (#218), cada um
   com a própria chave e as próprias mensagens, e o formato `nonce || ciphertext || tag` intacto: a cópia do
   cifrador de MCP no `apps/workers` lê o que o `apps/api` grava, e o
   `McpServerCrossAppCompatibilityTests` é o acordo. Desde a #345, o `apps/workers` tem
   também a cópia do cifrador das Ferramentas, com `HttpTools:CredentialEncryptionKey` e as
   próprias mensagens, e o `HttpToolCrossAppCompatibilityTests` é o acordo dela. O segredo do TOTP é a única
   credencial devolvida numa resposta, uma vez, no início do cadastro, porque sem
   ele não há cadastro.
4. **Degradação graciosa**: falha de dependência externa (MCP, alvo de
   delegação, entrega de webhook, envio ao canal) nunca derruba a task
   principal — é logada, não propagada. Quando a falha precisa ser visível
   para o operador, ela vira **estado persistido além do log**; a
   degradação continua graciosa, só deixa de ser invisível. Todo
   `BackgroundService` deste monorepo captura suas próprias falhas
   recuperáveis por unidade de trabalho (mesmo nível de granularidade de
   `TaskJobConsumer`/`DebounceSweepService`) — nunca depende de
   `HostOptions.BackgroundServiceExceptionBehavior` para isso:
   `Ignore` não reinicia o serviço após a primeira exceção (fica "vivo
   mas morto", pior que o crash que evita), e é política de host, não de
   dependência específica (`inbox-sweep-service-resiliencia`). O defeito
   que essa degradação graciosa evita não é exclusivo de
   `BackgroundService`: já apareceu duas vezes com a mesma forma — um
   `try/catch` correto existe, mas a chamada que mais realisticamente
   falha (consulta ao banco, decifragem de credencial) está posicionada
   fora dele, então a exceção escapa antes de chegar à proteção
   (`DebounceSweepService`, um `BackgroundService`;
   `PushNotificationEndpoints.DeliverResponseAsync`, um handler de
   endpoint HTTP comum — `inbox-push-notification-decrypt-resiliente`).
   Ao revisar qualquer `try/catch` de degradação graciosa, checar se
   **todas** as chamadas capazes de falhar antes do resultado esperado
   estão dentro dele, não só a que motivou o `catch` originalmente — não
   é uma checagem restrita a `BackgroundService`.
5. **Testes contra infraestrutura real; reuso de contêiner antes de dublê; dublê só onde a asserção não usa a
   infraestrutura.** Rodam contra Postgres e RabbitMQ reais (Testcontainers) **todos os testes cuja asserção depende
   de comportamento que só o motor tem**: concorrência otimista (`xmin`, token de concorrência) e o que se faz com o
   conflito; índice único, inclusive parcial, e a recuperação do 23505 (detach e nova busca); `CHECK`, FK (inclusive
   composta) e cascata; coluna gerada; `jsonb`, owned/JSON e conversões de tipo do Npgsql; `pgvector` e `<=>`; SQL cru
   e o SQL emitido (ordenação e desempate, `FOR UPDATE`, `SKIP LOCKED`); transação; locks consultivos e o que se lê de
   `pg_locks`; collation; migrations e espelho de schema; acordo entre apps (convenção 11); e a semântica do broker
   (ack, nack, redelivery, prefetch, consumidores concorrentes, publisher confirm). Se **um** caso da classe depende
   disso, a classe inteira fica com o motor de que essa asserção depende; infraestrutura que **nenhum** caso da classe
   usa (por exemplo, o broker que a fixture sobe e nenhum caso acessa) pode sair pela forma (a) abaixo, e a que algum
   caso usa, mesmo só como gatilho, fica.

   **Para baratear a suíte, o primeiro recurso é o reuso de contêiner, que não é dublê**: um servidor Postgres por
   assembly de teste, com **banco próprio por classe**, copiado de um template migrado, nunca dividido com outra
   classe. Vale também para as classes da lista acima, com cinco condições: (a) nenhum teste altera estado do
   servidor (roles, configuração, extensão fora do template), e todo teste que lê ou age sobre o servidor
   (`pg_locks`, `pg_stat_activity`, `pg_terminate_backend`) se restringe ao próprio banco; (b) teste de migration e
   teste de acordo entre apps que migra do zero **partem do schema vazio** (ou do passo intermediário que escolhem),
   nunca do template; (c) a classe que afirma concorrência (`xmin`, índice único parcial com detach e nova busca,
   owned/JSON com token) é provada contra o defeito (convenção 15) na change que muda a fixture dela; (d) o servidor
   compartilhado mantém a configuração do contêiner que substitui, salvo o que a change justificar com medida; (e) teste
   que afirma tempo de execução no Postgres (por exemplo `EXPLAIN ANALYZE` abaixo de um limite) não divide servidor,
   porque o cache e o I/O de outros bancos mudam o tempo. Teste que afirma só a forma do plano (nós e índices do
   `EXPLAIN`), e não tempo, pode dividir servidor.

   **Dublê só onde a asserção não usa a infraestrutura**, em três formas e só nelas: (a) a classe que não usa o broker
   deixa de subi-lo, e a que só o usa como gatilho de entrada chama a entrada pública que o consumidor chamaria (ou um
   publisher em memória atrás de uma porta **que já existe em produção**), enquanto o caminho do consumidor continua
   guardado por uma classe com broker real; (b) EF Core InMemory, **só** para entidade sem nenhum item da lista acima
   e para fluxo sem `ExecuteUpdate`, `ExecuteDelete`, SQL cru ou transação explícita, e a change que acrescentar a uma
   entidade qualquer item da lista acima move os testes InMemory dessa entidade para o motor real na mesma change; (c)
   nenhuma infraestrutura, quando a lógica é pura e estava num host por conveniência. **Porta de produção criada só
   para o teste não é forma aceita** (convenção 2): se o teste precisa dela, fica com o motor real.

   **Todo teste que troca infraestrutura real por dublê é um guarda novo pela convenção 15**: o defeito que a asserção
   protege é reintroduzido de propósito, o teste com o dublê reprova, e só então a troca fica. Teste que passa com o
   dublê e com o defeito é regressão de cobertura, e volta ao motor real. Os casos saem com os mesmos nomes, e todo
   par "com item"/"sem item" continua par.

   Fakes de dependência HTTP externa continuam como estão. Toda mudança de comportamento pede asserção explícita (nunca
   "processado corretamente" genérico), e todo caso "com item" ganha o par "sem item"/vazio testado.
6. **Nunca confiar em SDK de terceiro de memória** — decompilar
   (`ilspycmd`) ou buscar documentação real antes de codificar contra
   qualquer comportamento não verificado. Vale também para nomes de
   header, campos de payload e rotas de sistemas externos citados dentro
   de spec: requisito errado sobrevive ao archive.

   **E o alvo mais perigoso não é o SDK de terceiro — é o próprio
   repositório descrito de memória dentro de um item aberto.** Um item de
   `02-HISTORICO_E_STATUS.md` afirmava que "o catálogo de MCP e o de
   agentes ordenam por nome", e pedia decidir se a listagem de bases, que
   ordena por `CreatedAt`, era acidente a corrigir. Lido no código, os
   **quatro** catálogos de `apps/api` ordenam por `CreatedAt` e quem ordena
   por nome são as consultas de vínculo: não havia divergência, não havia
   acidente, e a decisão pedida não existia. A premissa saiu do item para
   o prompt da change seguinte e voltou como enunciado — item aberto é
   lido depois, por quem não tem o contexto de quem o escreveu, e é aí que
   ele deixa de ser anotação e vira instrução. O dano é o mesmo das outras
   formas desta convenção, e chega mais longe: decisão tomada contra uma
   realidade que não existe.

   **Conferir referência não é conferir afirmação**, e é a parte que
   engana. O mesmo item já tinha passado por uma conferência que corrigiu
   as linhas defasadas (`:34`/`:51` viraram `:36`/`:53`) — saiu dela com as
   linhas certas **e** a frase sobre os catálogos errada, agora com a
   autoridade de ter sido revisado. Linha, caminho de arquivo e nome de
   símbolo se conferem rápido e dão sensação de item verificado; a frase
   em prosa que descreve *o que o código faz* é a que decide a próxima
   change, e é a que ninguém abre o arquivo para checar.

   **A forma mais difícil de pegar: a fonte foi consultada corretamente e a
   PERGUNTA estava errada.** As formas acima são sobre não verificar, ou
   verificar a referência em vez da afirmação. Esta é outra coisa — verificação
   bem feita, medição correta, número certo, respondendo a uma pergunta que não
   era a que decidia.

   Medido em `knowledge-base-indexacao`: a verificação contou os sítios de
   `PostgreSqlBuilder` para dimensionar a troca de imagem do Postgres, e chegou a
   11 — número correto. Mas **imagem e provider são camadas diferentes**: a
   imagem decide se a extensão existe no servidor; `UseNpgsql` decide se o EF
   sabe **mapear o tipo**. Nenhuma implica a outra. Os sítios que a mudança
   realmente alcançava eram **~38**, e o erro só apareceu na primeira
   materialização, com uma mensagem que parece defeito de modelo.

   **Por que engana mais que as outras:** o resultado tem toda a aparência de
   evidência. Há um número, ele saiu de uma varredura no código, e ele está
   certo. Não há nada a "conferir de novo" — o que falta é perguntar *o que
   exatamente esta mudança alcança*, e só depois medir. O sintoma a procurar é
   uma verificação que mede **um nome** (uma string, um tipo, um arquivo) quando
   a mudança age sobre um **mecanismo**.

   **Corolário útil, medido na mesma rodada: no EF Core, mapeamento inválido
   falha de forma GLOBAL e IMEDIATA, nunca latente.** A validação é do **modelo
   inteiro**, na primeira materialização — não por entidade, quando alguém for
   consultá-la. Foi isso que derrubou 21 testes que não tocam a entidade nova, e
   é a mesma propriedade que provou que o caminho de produção não estava
   passando por acidente: sem `UseVector()` em `AddInfrastructure`, `apps/api`
   falharia em **qualquer** operação de banco, não só no dia em que alguém
   lesse fragmento. Vale guardar porque o medo de "caso silencioso esperando o
   primeiro consumidor" é natural aqui, e nesta camada ele não existe.

   **E o alvo se estende a comportamento de infraestrutura que o código
   pressupõe sem dizer.** Duas medições de `ordenacao-desempate-listas-vinculo`
   valem como precedente, e uma delas é resultado **negativo**:

   - **A collation do PostgreSQL e o comparador de `string` do .NET discordam.**
     Verificado nos dois runtimes reais (`postgres:18` com
     `datcollate=en_US.utf8`/`datlocprovider=c`; .NET 10 com ICU): para
     `suporte-alfa` × `Suporte Alfa` a ordem sai invertida, e igual nas três
     culturas testadas. Ordenar "por nome" em dois lugares com dois comparadores
     não é a mesma ordenação, e nenhum teste que desserialize a resposta enxerga
     isso — só o que compara as duas superfícies com um par medido.
   - **A crença de que `Guid.CompareTo` compara o primeiro campo com sinal, e
     portanto discordaria do `uuid` do PostgreSQL, é FALSA no .NET 10.** Medido:
     100.000 pares aleatórios e os casos de fronteira, zero discordâncias,
     conferido contra um PostgreSQL real. Registrar o resultado negativo importa
     tanto quanto o positivo — sem essa medição, o desempate por `Id` nas duas
     superfícies teria sido uma aposta, e "verificar" teria custado o mesmo que
     supor errado.

   **E o alvo inclui a própria ferramenta de processo.** Os 39 `Purpose`
   placeholder das specs vivas não foram 39 esquecimentos: o passo 4d de
   `.claude/skills/openspec-sync-specs/SKILL.md` **manda** escrever
   `Purpose ... (can be brief, mark as TBD)` e não manda procurar um `Purpose`
   na delta. Foram 39 execuções corretas de uma instrução errada. Antes de
   atribuir um padrão repetido de descuido a quem executa, ler a instrução que
   essa pessoa estava seguindo.

   Na prática: item aberto que descreve comportamento de código carrega o
   arquivo e a linha de onde a afirmação foi **lida**, ou é escrito como
   suspeita explícita ("a conferir") em vez de fato. E toda change que
   consome um item aberto reconfere as afirmações dele contra a árvore
   antes de decidir qualquer coisa — a verificação da convenção 6 vale
   para o registro interno, não só para dependência externa.

   **E o prefixo `Try` não garante que a chamada não lance.**
   `System.Buffers.Text.Base64Url.TryDecodeFromChars` devolve `false` só para
   destino pequeno demais, e **lança `FormatException`** para entrada com
   comprimento ou caractere inválido, **e também para bits finais não canônicos**
   (`"nao-e-um-cursor"`: 15 caracteres, e os 2 bits sem uso de `r` não são zero).
   Isso foi pego pelo cenário de cursor
   malformado de `historico-documentos-base` (#98), que respondia **500** em vez
   de 400 com o `Try` usado como se fosse total. Na fronteira de entrada do
   cliente, o contrato de "não lança" se verifica com o cenário negativo, não com
   o nome do método.

7. **Frontend**: página busca dados e repassa como prop; componente
   apresentacional nunca importa hook de query/mutation diretamente.
   Cada feature mantém seu próprio `request<T>`/`ApiError` fino — sem
   cliente HTTP compartilhado entre features. Preocupação transversal
   (token) entra como módulo fino que cada `request<T>` importa, não como
   cliente comum. **Leitura desde a #217:** o módulo transversal pode envolver o
   `fetch` (o `sessionFetch` anexa o token, renova, repete o `401` uma vez e
   encerra a sessão) desde que não conheça o contrato de nenhuma API: a URL
   base, o erro, a leitura do corpo e o `204` continuam em cada `request<T>`.
   Repetir o laço de renovação nas sete cópias poria a regra mais delicada em
   sete lugares. Feature se organiza por conceito de domínio, não por
   origem do dado — uma rota `/channels/{id}/algo` pode pertencer a outra
   feature que não `channels`.
8. **Checagem de integridade no startup** é o padrão para todo registro
   que possa ficar incompleto em silêncio — não documentação em prosa. Já
   aplicado a cinco casos de natureza diferente: DI keyed para pontos de
   extensão tipo-plugin (contrato de canal), classificação de rotas
   anônimas (autenticação), configuração de fuso horário do sistema
   (`apps/workers` — valor resolvido vs. valor declarado em `TZ`, não só
   presença da variável), e extratores de conteúdo por `SourceType`
   (`apps/api`). A checagem vale nos **dois sentidos** quando houver lista
   esperada e realidade mapeada: item declarado sem contraparte real é tão
   problema quanto o inverso. DI keyed continua sendo o padrão para pontos
   de extensão tipo-plugin.

   **Quinto caso, e de forma nova: a primeira checagem desta base que faz
   I/O no boot.** `ValidateEmbeddingIndexConsistency` (`apps/workers`)
   compara o provedor, o modelo e a dimensão de embedding **declarados na
   configuração** com os **gravados nos fragmentos** (`SELECT DISTINCT`
   sobre as três colunas de proveniência). Índice vazio sobe; uma
   combinação igual à declarada sobe; **qualquer outra coisa falha o
   boot** — inclusive mais de uma combinação distinta, que é corrupção por
   troca anterior não detectada e reprova ainda que uma delas seja a
   declarada.

   O motivo de falhar em vez de tolerar: vetores de modelos diferentes são
   **incomparáveis**, e a busca continuaria devolvendo resultados — errados,
   sem erro nenhum. Não há modo de tolerância nem bypass.

   **O que sustenta o custo do I/O no boot foi verificado, não suposto:**
   no compose, `apps/workers` declara `depends_on: migrator:
   service_completed_successfully`, e o `migrator` declara `postgres:
   service_healthy` — transitivamente, em produção o banco está saudável e
   migrado antes daquele processo subir. **Consequência local a declarar:**
   quem roda `dotnet run` fora do compose passa a não subir com o Postgres
   parado, onde antes subia e falhava por mensagem. `apps/workers` não faz
   nada sem banco e sem fila, então a diferença prática é o momento e a
   clareza da falha — mas é mudança que se nota antes de entender.

   **E esta forma tem um modo de reprovar que as outras não têm: a
   vacuidade.** `SELECT DISTINCT` sobre tabela vazia devolve conjunto
   vazio, e conjunto vazio sobe — então um guarda exercitado só contra
   **estado limpo** fica verde com e sem a implementação, porque nunca
   chega à comparação. É a quinta forma da convenção 15 aplicada a uma
   checagem de boot, e a saída é a mesma: todo cenário de divergência roda
   sobre **índice povoado**, e há um teste que afirma essa precondição.

   **Existem duas formas do padrão, e a escolha entre elas tem
   consequência de teste.** Três das quatro checagens rodam sobre o **host
   construído** (`IHost`/`WebApplication`, depois do `Build()`) e derrubam
   o boot de verdade. A quarta — e qualquer outra que inspecione
   **descritores de DI keyed** — precisa rodar sobre a
   `IServiceCollection`, **antes** do `Build()`, porque é ali que as
   chaves registradas são enumeráveis; sobre o host seria preciso resolver
   os serviços para descobri-las. `ValidateChannelAdapterRegistrations` já
   tinha essa forma, sem que a distinção estivesse escrita.

   O custo da forma `IServiceCollection` é que testar a checagem
   diretamente verifica **a extensão**, não o caminho de boot: mover ou
   remover a chamada do `Program.cs` deixa esses testes verdes e a
   aplicação sobe com registro divergente. Quem usar essa forma paga um
   teste a mais, que captura a `IServiceCollection` **real** pelo
   `ConfigureServices` da `WebApplicationFactory` (que roda depois de
   todos os registros do `Program.cs`) e afirma a coerência ali, sobre a
   composição de produção. É barato — sem container, sub-segundo — e é o
   único que pega o caso "chamada removida **e** registro divergente":
   verificado reintroduzindo exatamente esse defeito, com os testes da
   extensão ficando verdes e só esse reprovando.
9. **Toda vez que a implementação diverge do `design.md` aprovado**
   (um achado técnico durante a implementação muda a decisão), o
   `design.md` é corrigido pra refletir a causa real — nunca fica só
   registrado no resumo do chat.
10. **Todo risco nomeado na seção de Risks tem contraparte verificável**
    — cenário na spec e teste, ou uma justificativa explícita de por que
    não é testável. Risco listado e não coberto é o padrão de falha mais
    caro desta base, porque parece cuidado sem ser.
11. **Teste de acordo entre dois lados usa o artefato real produzido por
    um contra o outro** — nunca um artefato forjado no teste com a mesma
    configuração dos dois lados. Fixture montado pelo próprio teste passa
    igual com o comportamento certo e com o errado, e por isso não prova
    nada: já aconteceu com a chave de assinatura de token entre `apps/api`
    e `apps/inbox`, e com o formato de fio dos enums de `Message` entre
    `apps/inbox` e `apps/frontend`. Na prática: token emitido pela outra
    API de verdade, JSON bruto lido da resposta real em vez de round-trip
    pelo mesmo tipo, e — quando o ponto é provar independência — a outra
    ponta deliberadamente inalcançável durante o teste.
12. **Contrato entre apps inclui o formato de fio, não só os campos** —
    nome, tipo e forma de serialização (enum como string, nunca ordinal)
    fazem parte do requisito. Enum sem formato declarado já saiu como
    inteiro por omissão e obrigou o consumidor a decodificar por índice.
    Defeito de formato pertence a quem expõe, e se corrige lá, em change
    própria sequenciada antes — não se contorna no consumidor. Vale
    também para as opções de serialização em si (encoder de escaping,
    naming policy, tratamento de null), não só a representação de um
    campo específico: dois sites que serializam o mesmo tipo com opções
    diferentes produzem payloads estruturalmente diferentes mesmo com os
    campos certos. Já aconteceu com um codec de `apps/workers`
    serializando payload A2A sem as opções (`A2AJsonUtilities.DefaultOptions`)
    que o resto do pipeline usa, divergindo em encoding de aspas de um
    jeito que só um teste de acordo real entre `apps/api` e
    `apps/workers` pegou (`crossapp-session-codec-encoder`).
    A cláusula de naming policy voltou a morder em `agente-enderecos-a2a`,
    de forma mais sutil: a política camelCase minúscula apenas a primeira
    letra, então uma propriedade `A2A` vai para o fio como `a2A` e o
    consumidor que lê `a2a` recebe campo ausente. **Teste que desserializa a
    resposta para o mesmo tipo é cego a isso** — a chave passa pela mesma
    política na ida e na volta e sempre casa. O teste que pega inspeciona o
    texto do JSON. Sempre que um nome de propriedade tiver sigla, número ou
    maiúsculas consecutivas, fixar o nome no fio explicitamente.
13. **A UI nunca afirma mais do que o sistema sabe** — se o dado não é
    coletado, a interface não o insinua. Um único indicador de envio,
    jamais dois checks, porque entrega e leitura são recibos que o desenho
    escolhido não coleta; valor de enum desconhecido renderiza indicador
    neutro, nunca reaproveita o indicador de sucesso. A asserção que
    protege isso é a **negativa** (afirmar a ausência do segundo
    indicador), porque é ela que impede a regressão bem-intencionada de
    "deixar parecido com o WhatsApp".

    **E a pergunta que a convenção mais custa a responder não é "exibo ou não",
    é "este zero pode ser exibido".** Dois zeros do mesmo domínio, com o mesmo
    valor na tela e significados opostos, decidiram duas etapas em direções
    contrárias:

    | zero | o que é | pode exibir? |
    |---|---|---|
    | `documentCount` do resumo de indexação | contagem **medida** — a agregação percorreu os documentos daquela base e não achou nenhum; a projeção final é sobre as BASES, não sobre os grupos do `GroupBy`, exatamente para que a base vazia apareça | **sim** — `Nenhum` na tela é verdade |
    | `fragmentCount` de documento nunca indexado | **default de uma coluna que ninguém escreveu** | **não** — exibir afirmaria que a indexação rodou e não achou nada |

    A régua é **a proveniência do zero, nunca o tipo do campo**: um veio de uma
    medição que aconteceu, o outro de uma medição que não aconteceu. E há um
    terceiro caso que os dois primeiros ensinam a não confundir com nenhum deles
    — **a ausência de linha**: quando o consumidor faz duas requisições
    independentes e uma delas não trouxe aquele registro, isso não é zero nem é
    vazio, é **desconhecido**, e zerar ali afirma uma contagem que ninguém fez.
    Três estados, três textos: valor, vazio, travessão.

    **E existe um QUARTO estado, que é o mais fácil de colapsar no travessão:
    "sei que não existe".** Achado na aba de diagnóstico do índice (5c), onde os
    quatro convivem na mesma tela:

    | estado | exemplo na aba de diagnóstico | como se diz |
    |---|---|---|
    | valor | o índice tem uma combinação gravada | provedor, modelo, dimensão |
    | vazio | a base não tem documento, e a contagem mediu zero | `0 de 0` |
    | travessão | **não sei** — a consulta não respondeu, ou o registro não veio | `—`, ou o aviso de indisponibilidade |
    | **sei que não existe** | o índice **inteiro** está vazio: a rota respondeu `200` com `[]` | uma **explicação**, e nenhuma linha |

    A diferença entre os dois últimos é o que decide a tela. `—` afirma *"houve
    uma pergunta sem resposta"*; índice vazio é uma resposta que **chegou**, e
    dizê-la com travessão perde a única informação que ela carrega. Pior: a mesma
    aba tem um caminho de falha de leitura, que é o travessão de verdade — usar o
    símbolo nos dois apaga a distinção **onde ela existe**.

    O protótipo colapsava os dois, e o custo era o inverso do esperado: não
    exibia nada falso, mas gastava o vocabulário de "não sei" num fato conhecido.
    A régua continua sendo **a proveniência do dado, nunca o tipo do campo** — e
    ela agora separa quatro origens, não três: medição que deu zero, medição que
    não aconteceu, registro que não veio, e **resposta que chegou dizendo que não
    há**.

    Quem acrescentar contagem a uma tela **escreve a proveniência do zero junto
    com o campo**, e não só a regra de exibição — foi assim que a etapa das
    colunas do catálogo de bases pôde reusar a distinção em vez de reabrir a
    decisão, e é a frase que impede a etapa seguinte de "consertar" a exibição.

    **E existe uma forma da convenção que NENHUMA revisão da tela pega, porque a
    tela não mudou: a afirmação que era verdadeira quando foi escrita e que outra
    etapa tornou falsa.** As formas acima decidem *o que exibir agora*, a partir
    da proveniência do dado. Esta é sobre o **momento**: a tela continua correta
    contra o sistema que existia no dia em que foi implementada, e passa a mentir
    sem ninguém a tocar.

    Medido na 5a-4. O formulário de base tinha um bloco intitulado *"Como o agente
    vê esta base"* exibindo nome e descrição, e o detalhe uma nota dizendo que a
    descrição *"é a descrição da ferramenta que o agente vê"*. As duas eram
    verdade na 5a-1. A etapa 4 criou `KnowledgeToolDescription.Build`, que monta a
    descrição da tool com um prefixo, o texto cadastrado e um bloco fixo de como
    ler o resultado — e as duas viraram afirmação de identidade onde passou a
    haver **parte**. **A frase estava em três superfícies**, e a terceira é a que
    mostra o alcance: o `CHANGELOG` da própria etapa 4 registrou *"com a descrição
    cadastrada da base como descrição da tool"*, ou seja **nasceu falsa**, escrita
    pela change que a tornou falsa.

    **Por que engana mais que as outras formas:** não há nada de errado no código
    da tela, nenhum dado novo chegou, nenhum teste reprova — as asserções da suíte
    estavam escritas contra a metade estável da frase e passaram verdes com o
    defeito presente. É a convenção 15 aplicada a cópia, e o único modo de detecção
    que funciona é **ler o que a tela afirma contra o código que ela descreve**,
    periodicamente e sobretudo depois de uma etapa que mexa no mecanismo descrito.

    **Régua:** afirmação de tela sobre o que outro app faz carrega, no comentário,
    **o arquivo e a linha de onde foi lida, mais o gatilho** — a condição sob a
    qual ela deixa de valer. E a afirmação é **estrutural** ("o sistema envolve
    este texto em instruções fixas"), nunca a reprodução do texto do outro app, que
    seria segunda fonte de verdade e envelheceria a cada edição de prosa lá.

14. **Mudança visual só é verificada por olho humano** — a suíte roda em
    jsdom, que não enxerga cor, contraste nem layout. Uma mudança de tema
    ou de composição pode deixar a suíte inteira verde e o painel
    ilegível, e isso aconteceu: três etapas do redesenho passaram verde
    com defeitos que só a comparação com o protótipo pegou. Change que
    mexe em aparência traz conferência manual como tarefa própria, tela a
    tela, nos dois esquemas de cor — e a conferência é **iterativa**,
    porque cada correção muda o que fica visível (migrar o card revelou o
    divisor recuado, corrigir o divisor revelou a faixa desalinhada). O
    que a suíte pode cobrir é contrato: que o token vale o que a spec diz,
    que o componente recebe o que promete, que o link aponta para a rota
    certa.
15. **Um guarda só vale depois de ter falhado contra o defeito real** —
    escrever o teste, reintroduzir o defeito de propósito, ver reprovar, e
    só então manter a correção. **Quatro** guardas desta base passaram verde
    **com o defeito presente** antes de serem consertados: o que varre
    tons fixos de superfície (a expressão não cobria valor dentro de
    ternário, que era justamente a forma do caso real), o que prende a
    altura da faixa de cabeçalho, o que afirma o nome do campo no fio, e o de
    "Distinção de tools com nomes iguais entre servidores diferentes"
    (`mcp-tool-execution`), que cobria só servidores de nomes **diferentes**
    enquanto o requisito já estava violado por dois `McpServer.Name` que
    sanitizam para a mesma cadeia (`dedupe-global-nome-de-tool`).
    Guarda não verificado é pior que nenhum, porque dá impressão de
    cobertura sem ter.

    **E o erro tem uma segunda forma, que só aparece na implementação: guarda
    no lugar errado.** Um teste pode reprovar antes e depois da correção — e
    passar a impressão de estar funcionando na primeira metade — quando ele
    afirma a garantia no componente errado. Em `dedupe-global-nome-de-tool`
    três guardas reprovaram contra o defeito **e continuaram reprovando depois
    da correção**, porque afirmavam unicidade dentro de cada resolvedor,
    enquanto a correção é global no ponto que une os dois conjuntos. Ao escrever
    o guarda, checar não só que ele reprova, mas que ele reprova **no
    componente que a correção vai tocar**.
    **E a quinta forma, achada em `ordenacao-desempate-listas-vinculo`: guarda
    cujo critério é uma ordem que o banco às vezes já produz sozinho.** O guarda
    de desempate afirma "ordem crescente de `id`" — e, sem o `ThenBy`, o
    PostgreSQL **às vezes já devolve nessa ordem**, porque um index scan pela
    chave primária emite exatamente assim. *"Ordenado por `id` porque o `ThenBy`
    existe"* e *"ordenado por `id` porque o plano calhou"* são a mesma
    observação, e nenhum arranjo de teste as separa. Medido nos dois sentidos: o
    guarda novo de `mcpServers` passou com o defeito presente em **1 de 3**
    execuções da sua classe (e reprovou 5/5 rodando isolado, que é o jeito
    enganoso de "conferir"), enquanto o guarda entregue pela etapa 3 reprovou
    **4/4** na sua forma de consulta. Ou seja: a confiabilidade depende do plano,
    que varia por consulta e por povoamento da tabela, então **"reprovou quando
    eu conferi" não é propriedade durável** — e conferir o guarda isolado é
    justamente o que esconde o problema.

    A saída não é abandonar o guarda comportamental, que é a expressão do
    requisito: é **pareá-lo com uma asserção determinística sobre o artefato que
    a correção produz**. Ali o artefato é o SQL emitido — capturado do log de
    `Executed DbCommand` do EF Core durante a requisição real, nunca uma consulta
    remontada no teste (convenção 11) —, e a asserção de que o `ORDER BY` termina
    no desempate reprova em 100% das execuções. A régua geral: quando o efeito
    observável do defeito **coincide às vezes com o efeito do acerto**, o guarda
    comportamental sozinho é insuficiente por construção, e o par determinístico
    é obrigatório.

    **A mesma forma aparece em corrida, e lá o par é forçar a ordem** (`papeis-no-token`,
    #184): o guarda de "a desativação relê quem chama **Admin** dentro do lock" disparava as
    duas escritas ao mesmo tempo, e a ordem que expõe o defeito (o rebaixamento confirmando
    entre a leitura de fora e o lock da desativação) não aconteceu em 10 rodadas: **verde com o
    defeito**. O guarda que conta segura o lock numa conexão própria, espera a escrita aparecer em
    `pg_locks` como não concedida, muda o estado e solta o lock: a única ordem possível é a do
    defeito, e ele reprova sempre.

    **E a sexta forma, achada na mesma change: guarda circular, cuja expectativa sai do artefato
    que o defeito muda.** O guarda da matriz de papéis percorria a tabela de produção e afirmava,
    para cada entrada, o que ela mesma dizia. O defeito "papel a mais numa entrada" mudava a
    tabela e a expectativa juntas, e os dois guardas passaram **verdes com o defeito**. A saída é
    a expectativa escrita **à parte**, a partir da spec (a matriz no próprio teste), mais um caso
    que afirma a tabela de produção igual a ela. A régua: se o guarda e o código leem a mesma
    fonte, o guarda não testa a fonte.

    **Trocar a infraestrutura de um teste também faz dele um guarda novo** (convenção 5,
    `suites-dotnet-mais-leves`, #352). Vale para o teste que troca Postgres ou RabbitMQ real por
    dublê e para a classe de concorrência cuja fixture muda (servidor compartilhado, fixture sem
    broker, outro pool). Os dois passam por esta convenção antes de a troca ficar: o defeito que a
    asserção protege é reintroduzido e a classe reprova com a infraestrutura nova. Verde com o
    defeito devolve a classe à infraestrutura anterior. Se o mesmo defeito também passa na
    infraestrutura anterior (discriminação no worktree da baseline), o guarda já era fraco: vira
    item em aberto no `02` e a classe não volta por isso (`api-postgres-compartilhado`, #354: a
    corrida das varreduras da `KnowledgeDocumentCatalogTests`).

16. **Papel visual que troca de ponta da escala precisa de variável
    declarada por esquema** — `gray[n]` é claro nos dois esquemas e
    `dark[n]` é escuro nos dois, então um tom fixo usado como fundo de
    superfície funciona num tema e quebra no outro. O mesmo defeito
    apareceu três vezes no redesenho: fundo da página, faixa de cabeçalho
    de card e de tabela, e linha selecionada no histórico de sessões. A
    causa é conceitual — no tema claro a superfície sutil é *mais clara*
    que o card, no escuro é *mais escura* —, e a saída é uma variável
    declarada nos dois esquemas pelo resolver, ou um token da biblioteca
    que já troque sozinho. Fechado por guarda estático (ver 15).

    **E o inverso também vale, medido em `frontend-knowledge-base-documentos`: a
    variável nova só nasce quando não há token que já troque.** A faixa de falha
    por linha troca de ponta da escala entre os esquemas — gatilho desta
    convenção — e **não** ganhou variável, porque `Alert` do Mantine tem variante
    default `light` e resolve por `theme.variantColorResolver`, que é ciente do
    esquema (conferido no pacote instalado, não suposto). O precedente da casa
    para esse papel já existia em `AgentKnowledgeTab.tsx:176`. Inventar
    `--buteco-danger-band` ali seria variável sem consumidor exclusivo
    (convenção 2) e um segundo lugar onde a cor de perigo pode divergir.

17. **Contrariar o protótipo é resultado legítimo, e vira registro** —
    handoff de design feito sem acesso ao código diverge da realidade, e a
    divergência se resolve com decisão explícita, não com implementação
    silenciosa nem com fidelidade cega. No redesenho isso aconteceu cinco
    vezes: campo que a API não devolve, progresso que ninguém mede,
    contagem que exigiria segunda requisição, identidade de operador que o
    login não fornece, e um tom de rótulo que reprova no contraste mínimo
    que a própria identidade visual exige. Regra que o sistema já
    escreveu vence protótipo; a recusa vai para o `design.md` com o
    número que a sustenta.

18. **Estimar tamanho de change por diffstat de commit anterior engana de
    duas formas conhecidas**, e as duas foram medidas. Primeira: o headline de
    um commit inclui os artefatos OpenSpec — `b5df504` tem 30 arquivos / 1593
    linhas, mas 8 arquivos / 787 linhas são `openspec/`, então o código real
    foram 21 / 592. Comparar trabalho de código contra esse número subestima
    por construção. Segunda: cobertura de teste varia por uma ordem de
    grandeza entre changes (`b5df504` tem 1 arquivo de teste;
    `knowledge-base-catalogo-documentos` tem 11, com 42% de todo o trabalho
    manual), e diffstat não distingue.

    **E projetar só depois que a verificação fecha.** Uma projeção por componente
    feita antes do fim da verificação erra para baixo por construção, porque os
    componentes que a verificação ainda vai descobrir não estão nela para serem
    contados. Medido em `dedupe-global-nome-de-tool`: a projeção subiu ~15% entre
    a primeira redação do `design.md` e a revisão, sem nenhuma mudança de escopo
    — três itens (uma subclasse de wrapper do SDK, um cenário de comparação de
    caixa, um cenário de histórico persistido) só existiram depois de decompilar
    o SDK e consultar o banco. O número **não** é um fator a somar em projeções
    futuras; a lição é o momento de contar. Projeção feita durante a verificação
    é rascunho, não estimativa.

    **Projetar produção por "linhas de lógica" subestima por construção em change
    cujo entregável inclui registro de decisão ou de mecanismo — nessas, o
    comentário é o produto.** Promovida na terceira ocorrência, e a terceira é de
    **sinal contrário**: é a que mostra que a regra funciona quando aplicada,
    como a quinta evidência da convenção 22.

    | # | change | lógica : comentário, em produção | o que a proporção era |
    |---|---|---|---|
    | 1 | `dedupe-global-nome-de-tool` | `ToolOrigin`/`RenamedAIFunction` | documentação de decisão |
    | 2 | `lock-de-contexto-falha-terminal` | **48 : 111** (2,3:1), em `apps/workers/src/Buteco.Workers/Agents/` | três registros de mecanismo |
    | 3 | `delegacao-ciclo-no-cadastro` | **92 : 121** (1,3:1), em `apps/api/src/Buteco.Api/AgentDelegations/` | um registro de mecanismo, e a proporção foi **projetada em 1,4:1 antes de escrever o código** |
    | 4 | `consumo-por-agente-falhas` | **14 : 62** (1 : 4,4), em `apps/frontend/src/features/insights/components/AgentConsumptionCard.tsx` | quatro blocos corrigidos com a causa, e a proporção **não foi projetada** — ver abaixo |
    | 5 | `declared-gap-variante-morta` | **8 : 40** (1 : 5,0), em `apps/frontend/src/features/insights/components/DeclaredGap.tsx` | a primeira change de **REMOÇÃO** da série, e a proporção foi **projetada em 6:1 antes de escrever o código**, com falsificação declarada |
    | 6 | `insights-periodo-entre-telas` | **50 : 161** (1 : 3,22), em cinco arquivos de `apps/frontend/src/features/` | **cinco** registros de mecanismo, e a proporção foi **projetada em 3,5:1 com falsificação declarada em 2,0:1** — o melhor acerto de mistura da série (erro de −8%) |

    **A 6 é a primeira em que a MISTURA foi projetada e acertou, e a primeira em que o
    desvio de volume MUDOU DE LADO — da 4 e da 5 ele estava no teste; aqui está na
    produção, com +95%.** As duas causas são por leitura, e as duas corrigem um custo
    unitário que esta convenção vinha citando sem escopo (convenção 22):

    - **registro de mecanismo que é ARGUMENTO custa o dobro do que é AFIRMAÇÃO, e a
      unidade de projeção não é o registro — é a RAZÃO CITADA.** A projeção usou ~17
      linhas por registro e entregou `insightsWindow.ts` com **57 linhas de comentário
      para 5 de lógica — 11,4 : 1**, porque a decisão que ele carrega não é uma frase:
      são **três razões numeradas**, uma delas citando o requisito vivo que ela não pode
      contradizer, mais uma **recusa** que precisa carregar o caso que a motivou para não
      ser reaberta. **Custo medido: ~26 linhas por razão citada** — exatamente o número
      que a 5a-4 já havia medido para uma recusa de três razões, agora confirmado de
      forma independente e em outra change. Contar registros é grosso demais;
    - **a mistura do TESTE não é a da produção, e aplicar uma só superestima o
      comentário.** Projetado 1,5:1 (o número da 5), medido **0,77:1** — menos da
      metade, e o volume de teste errou **−11%** por isso. A causa é a própria régua da
      5 vista por outro ângulo: *guarda com arranjo próprio custa o dobro* — e **o
      arranjo é lógica SEM comentário**. Um invólucro controlado, um
      `createMemoryRouter` e um cálculo de largura de janela são encanamento, não
      registro. A 5 mediu 1,53:1 em guardas cuja razão de existir **era** uma classe de
      defeito; numa change de fiação metade das linhas é montagem. **Régua: projetar a
      mistura do teste SEPARADA por tipo de guarda — ~1,5:1 para guarda de classe de
      defeito, ~0,5:1 para guarda com arranjo.**

    **E a 6 acrescenta uma terceira coisa, sobre a CONTAGEM DE CASOS, que alarga a régua
    da 5.** A 5 havia descoberto que *nem toda negativa tem cenário de spec*. Aqui a
    contagem errou +12,5% (16 projetados, **18** entregues) por **três** desvios que se
    somam e que não são o mesmo:

    - **−1: cenário de spec que virou REFORÇO, não caso novo** — a afirmação já tinha
      dono num guarda existente, e duplicá-la seria dois casos dizendo a mesma coisa.
      **Cenário de delta não implica `it()` novo;**
    - **+1: cláusula `AND` que é negativa virou `it()` próprio**, pela régua de que cada
      negativa é um caso;
    - **+2: guardas do MECANISMO, sem cenário de spec nenhum** — os que afirmam que um
      componente recebe a escolha em vez de a possuir. Não é comportamento de tela, é a
      decisão de arquitetura. **A régua da 5 era sobre negativa; esta é mais larga: nem
      todo guarda tem cenário de spec, negativa ou não.**

    **A 5 responde a pergunta que a régua deixava em aberto: numa change de REMOÇÃO a
    régua INVERTE?** Não — **ela se agrava**, por dois efeitos que somam e que são
    previsíveis por leitura:

    - **o numerador cresce**: numa correção, o texto novo descreve um mecanismo que
      continua no arquivo logo abaixo, então ele pode apontar e ser curto. Numa
      remoção o mecanismo **não está mais lá**, e o texto precisa carregá-lo inteiro —
      senão a próxima pessoa o reintroduz sem saber que já houve um;
    - **o denominador encolhe**: a change tira lógica em vez de acrescentar. Medido:
      **8 linhas de lógica adicionadas contra 54 removidas**, e o arquivo fechou
      **menor** (116 → 110) com **mais comentário** do que tinha.

    **A hipótese foi declarada FALSIFICÁVEL antes de medir** — *"abaixo de 4,4:1 a
    régua está errada"* —, e passou em 5,0:1. **O número projetado errou 20% para
    cima (6:1), e isso não enfraquece a hipótese**: ela era sobre a direção e o piso,
    e os dois acertaram. Essa separação é o que a 4 não fez, ao ler um erro de volume
    como erro de régua.

    **E o que a 5 acrescenta de novo, que nenhuma das quatro tinha: a régua vale para
    o TESTE também, e a projeção dela só a aplicou à produção.** Das 114 linhas
    adicionadas em teste, **69 são comentário** (1,53:1) — num guarda cuja razão de
    existir é uma classe de defeito, o teste carrega o registro tanto quanto o
    componente. O volume de teste errou **+43%**, e é onde está quase todo o erro de
    linhas da change (+41% no total). Segunda causa, também por leitura: **guarda com
    arranjo próprio custa o dobro do guarda de asserção** — uma varredura de fonte e
    um `Record` exaustivo são 17 e 23 linhas de lógica, não um `expect`. **Régua:
    projetar comentário dos dois lados, e separar "caso de asserção" de "caso com
    arranjo" no custo unitário.**

    **A 4 é a primeira ocorrência de SINAL CONTRÁRIO AO DA 3: a regra existia e
    não foi aplicada.** A projeção escreveu "~170 linhas de código" e declarou
    esperar erro MENOR que o da medição anterior, atribuindo aquele erro a duplo
    de teste — um fator que de fato não existia aqui, já que o componente é de
    apresentação pura. Entregou **260**, erro de **+53%**, quase o mesmo da
    anterior. **A causa era esta regra**, que estava escrita neste item desde a
    terceira ocorrência e não foi consultada: metade do delta total é comentário,
    e na produção são **quatro linhas de comentário para cada uma de lógica** — a
    proporção mais extrema das quatro, porque a change corrige quatro blocos de
    registro que ela própria tornou falsos.

    **O que isso acrescenta à regra:** a contagem que a projeta não é só "quantos
    registros de mecanismo a change ENTREGA" — é também **quantos registros
    existentes a change TORNA FALSOS**, porque corrigir um bloco com a causa
    (convenção 9) custa mais linhas do que escrevê-lo pela primeira vez: o texto
    novo carrega o antigo, mais o motivo da mudança. Em change que corrige defeito
    documentado, essa é a parcela dominante, e é previsível por leitura — basta
    contar os blocos que afirmam o comportamento que vai mudar.

    Na 3 a regra foi aplicada preventivamente e **a dimensão de comentário veio
    certa** — 1,32:1 entregue contra 1,4:1 projetado. O volume total ainda errou
    para cima (~136 projetadas contra 213 entregues), mas **por outro motivo**, e
    é esse contraste que dá a regra:

    - **a mistura comentário:lógica é projetável**, desde que se pergunte quantos
      registros de mecanismo a change entrega — a 2 entregava três, a 3 entrega
      um, e as proporções seguem essa contagem;
    - **a contagem de componentes não é**, e foi ela que errou: uma função pura
      saiu do handler para poder ser testada isolada, e virou a segunda função
      pública de um tipo projetado com uma só.

    **E as duas direções de erro nomeadas de antemão no `design.md` da 3 estavam
    as duas erradas** — nenhuma das duas aconteceu, e o desvio veio de um terceiro
    lugar que não estava na lista. Nomear direções de erro não substitui contar
    componentes; é a contagem que carrega a projeção.

    **E as duas dimensões erram por motivos diferentes — registrar a direção
    sozinha não serve de nada.** A projeção por componente conta os componentes
    que a etapa parece precisar; a verificação pode tanto **acrescentar** um que
    ela não tinha (e aí a projeção errou para baixo) quanto **eliminar** um que
    ela previa, ao descobrir que o repositório já resolveu aquilo de outro jeito
    (e aí errou para cima). A causa que vale carregar é estrutural, não
    direcional: **projeção por operação CQRS conta arquivos criados, não
    modificados**, e o blast radius de um record compartilhado é todo em
    modificação. Isso vale muito além do caso que o mostrou: qualquer change que
    acrescente um campo a um response usado por N handlers tem contagem de
    arquivo dominada por modificação — em `knowledge-base-vinculo-agente`, 12
    arquivos modificados, 11 deles por uma a três linhas. O dado já estava à
    vista na decomposição acima e ninguém o usou como custo unitário: a linha
    "Modificados" é 5 arquivos / 301 linhas, e nenhum custo por operação CQRS a
    produz. **Projetar "modificados" separado, a partir do blast radius lido no
    código**, não a partir do número de operações.

    **E esse método foi medido e acertou — o que fecha a convenção pelos dois
    lados.** `knowledge-base-vinculo-agente` projetou 25 arquivos à mão e
    entregou **25**, o primeiro acerto de contagem de arquivo da série, depois
    de duas medições que erraram. Uma convenção construída só de casos em que se
    errou diz o que evitar, não o que fazer; esta agora diz as duas coisas:

    - **o que errava** — projetar por operação CQRS, que conta arquivos
      *criados* e é cega aos *modificados*;
    - **o que acertou** — contar criados e modificados **separadamente**, com o
      blast radius verificado no código **antes** de projetar. Na medição, os 8
      sites de construção de `AgentResponse` saíram com 1 a 3 linhas cada
      (3,3,3,3,3,3,2,1), exatamente o perfil previsto.

    **Refinamento do custo unitário, com a causa e não só o número**: o custo de
    ~19-21 linhas por cenário de teste **subestima cenário que precisa de
    arranjo próprio**. Os três mais caros daquela change — desempate com ordem
    de inserção invertida, listagem com três agentes e vínculos cruzados, e dois
    `PUT` vizinhos com catálogo MCP montado — custaram 25-40 linhas cada. É
    ajuste de custo unitário, não erro de método: a projeção de linhas ficou
    7,5% acima do topo da faixa, e a diferença estava inteira nos testes.

    **E a razão de headline chegou a 3,1x** (39 arquivos / 2922 linhas de
    commit contra 25 / 935 à mão) — a mais extrema já medida aqui. A causa é
    específica e vale saber: o `.Designer.cs` de uma migração carrega o
    snapshot **inteiro** do modelo, não só a tabela nova, então 6 arquivos
    gerados somaram 860 linhas contra 150-200 projetadas. É por isso que
    contagem de headline não serve para nada nesta base, e o diffstat
    decomposto é a única medição útil.

    E a régua que mais corrige a intuição: **contagem de arquivo é dirigida
    pelo número de operações CQRS, não por complexidade.** Numa change medida,
    24 arquivos de comando/handler/result somaram 450 linhas — média de 19
    linhas por arquivo. Uma etapa com muitas operações simples produz muitos
    arquivos minúsculos; uma com poucas operações e lógica pesada produz
    poucos arquivos longos. Projetar as duas com o mesmo fator é o erro.
    Estimar por componente (custo por operação CQRS, por cenário de teste, por
    grupo de endpoints), só sobre código, e citar a âncora **decomposta**, não
    o headline dela.

    **Quarta medição (`frontend-knowledge-base-catalogo`), e ela obriga a separar
    três causas que somadas mentem.** Entregue 52 arquivos / 3078 linhas contra 23
    projetados. Ler isso como "a projeção errou 2x" produziria um fator de
    correção inventado na quinta medição — o erro exato que esta convenção existe
    para não repetir. Decomposto:

    - **Os 21 criados projetados bateram exatos** (21 / 2364 contra 21 / ~2310;
      linhas +2,3%). **Segundo acerto seguido** do método de contar criados e
      modificados separadamente a partir do blast radius lido no código, depois
      dos 25 contra 25 de `knowledge-base-vinculo-agente`. Essa metade está
      confirmada.
    - **21 arquivos modificados a mais, e a causa é reutilizável**: o blast radius
      de um **campo obrigatório acrescentado a um tipo de domínio compartilhado no
      frontend** é a contagem de **fixtures de teste**, não a de componentes.
      Acrescentar `knowledgeBases` ao tipo `Agent` não obrigou a mudar componente
      nenhum e obrigou a tocar 21 arquivos de teste, com **uma linha cada**
      (`knowledgeBases: []`). Quem projetar isso lendo o código de produção erra
      por fator de 20. É a mesma forma do caso já registrado acima do lado do
      backend (12 modificados, 11 deles por uma a três linhas, ao acrescentar
      campo a um response usado por N handlers) — a régua vale nos dois apps.
      **O `tsc` enumera de graça**: tornar o campo obrigatório e ler a lista de
      erros custa menos que qualquer leitura manual.
    - **Escopo acrescentado durante a implementação**, que a projeção não podia
      conter: duas decisões tomadas na conferência manual (card de agentes e
      coluna de uso derivada) valeram +4 criados e +21 modificados. Não é erro de
      projeção; é escopo que não existia quando ela foi feita. **Medição de
      método só compara o escopo que estava projetado.**

    **Quinta medição (`frontend-knowledge-base-resumo-indexacao`), e ela acrescenta
    uma TERCEIRA dimensão de blast radius que a projeção não sabia varrer.** 11
    projetados, **12** entregues — criados exatos (2×2), modificados 10 contra 9.
    O arquivo a mais é `src/app/router.test.tsx`, de **outra feature**, e nenhuma
    leitura do código de produção o apontaria: ele entrou porque mocka
    `knowledgeBasesApi` **parcialmente**, e a função nova precisava entrar no
    override — sem isso a chamada escapava para a rede e derrubava outro teste.

    É a mesma forma das duas já registradas — fixtures de teste ao tornar um campo
    obrigatório; os N handlers que constroem um response compartilhado —, e as
    três dizem a mesma coisa: **o blast radius não está onde se está olhando, e
    cada dimensão dele tem um comando que a enumera de graça.**

    | o que se acrescenta | quem é arrastado | como enumerar |
    |---|---|---|
    | campo obrigatório a um tipo compartilhado | fixtures de teste | `tsc` |
    | campo a um response construído em N lugares | os N handlers | compilação |
    | **função exportada a um módulo de API** | **todo arquivo que o mocke, inclusive em outra feature** | `grep -rl "vi.mock(.*<modulo>"` |

    E um refinamento menor da régua de modificados: **todo arquivo modificado
    arrasta o teste dele.** A projeção de modificados desta change (2 arquivos)
    contou os de produção e foi cega aos testes deles; os três testes modificados
    somaram 60 das 99 linhas do escopo original. Projetar modificados em pares.

    **Quarta causa, e ela não é sobre contagem de arquivo: a unidade de projeção
    precisa casar com a de entrega.** Numa tela cujo valor está no que ela se
    **recusa** a afirmar, cada negativa é um `it()` próprio, nunca uma cláusula
    dentro de um teste positivo — senão a negativa some na primeira refatoração
    que "limpar" o teste. Quem projetar uma tela dessas conta **as negativas**
    antes de projetar linhas.

    **E a 5a-4, primeira a usar essa contagem para PROJETAR em vez de explicar,
    achou o degrau seguinte: a unidade tem de casar com a da SPEC, não só com a de
    entrega.** Projetadas 6 negativas, entregues **8**, com o total de testes
    acertando exato (861 contra ~861 projetados, sobre baseline de 850). A causa
    não foi escopo novo nem negativa imprevista — **as oito estavam nos cenários do
    delta de spec**. A projeção contou negativas *por afirmação recusada*; a spec
    as escreveu *por estado observável*, e duas afirmações têm dois estados cada:
    "o contador não emite veredito de qualidade" vira **abaixo do piso** e **acima
    do piso**; "o preview não se declara o texto completo" vira **o rótulo** e
    **não reproduzir o texto fixo**. Contar afirmações subestima; contar estados
    acerta. **Régua: projetar negativas lendo os cenários da delta, não a lista de
    coisas que a tela se recusa a dizer.**

    **E o que a projeção de modificados não sabe prever, medido na mesma change:**
    ela previu 4 asserções existentes a editar e **nenhuma** foi necessária — as
    quatro estavam escritas contra a metade estável de cada frase, e a change
    editava a outra metade. A única edição que apareceu veio da **conferência
    manual**, não de leitura de código: a tela na frente revelou uma contradição
    entre duas linhas vizinhas que nenhuma varredura apontaria. Blast radius se
    varre; consequência de cópia, não.

    **E a causa estrutural do desvio de LINHAS da 5a-4, que é reusável: numa change
    cujo entregável é a RECUSA, o artefato é a razão registrada — e razão
    registrada mora em comentário, não em código.** Dos +93 de produção, **+80 são
    comentário e +13 são código**; um dos dois arquivos entregou *menos* código do
    que tinha. A projeção leu "duas telas de cópia" e contou JSX. **Régua: quando o
    entregável é uma recusa ou uma decisão registrada, projetar as linhas de
    comentário como item próprio, com custo por razão citada.** Custo unitário
    medido: ~26 linhas para uma recusa de três razões com arquivo e linha.

19. **"Pré-existente" e "ambiental" são conclusões que exigem a baseline, e a
    baseline não fecha sozinha.** Três vezes nesta base uma falha de teste foi
    classificada como pré-existente ou ambiental e a classificação estava errada,
    cada vez por um motivo diferente:

    - `TimeoutException` do `InboxOrchestratorRoundTrip` lido como "latência do
      `podman`", porque o tempo (~21s) parecia próximo do limite. O número não era
      evidência de nada: era o próprio timeout de 20s do teste cortando a espera.
    - `ObjectDisposedException` de `apps/inbox` lida como corrida de disposal do
      `WebApplicationFactory` entre classes. O mecanismo real era outro
      (`InboxFactoryFixture` construindo o host antes de migrar).
    - Em `dedupe-global-nome-de-tool`, `TaskJobConsumerTests` reprovando em bloco
      lido como "limite pré-existente de contenção de containers". **Desmentido
      por baseline**: `git worktree` limpo em `6956d79` passa 132/132 em paralelo.
      A 13ª classe de host era da própria change.

    Daí a regra: **antes de classificar uma falha como pré-existente ou ambiental,
    rodar a suíte contra a baseline num `git worktree` limpo** — é barato, não
    mexe na árvore de trabalho, e é a única coisa que separa "já estava assim" de
    "eu quebrei".

    **E a metade que a baseline não resolve:** uma baseline que *também* falha
    remove a hipótese de regressão, e **só** ela. Não promove o sintoma a
    "ambiental" nem dispensa achar a causa. Foi exatamente esse o erro da segunda
    leitura do `TimeoutException` (`inbox-instante-mensagem`): o bisect em
    worktree comparou base e HEAD, viu falha idêntica, e registrou "causa
    ambiental confirmada por evidência direta" — e a causa real só apareceu na
    terceira leitura. Baseline verde acusa regressão; baseline vermelha não
    absolve ninguém.

    **E uma terceira coisa, que `knowledge-base-indexacao` aprendeu do jeito
    caro: baseline e fechamento GUARDAM A SAÍDA COMPLETA, em arquivo, fora do
    diretório de sessão.** Não filtrada, não resumida.

    Ali a suíte de fechamento reprovou 1 de 212, e a saída tinha passado por um
    `grep` que só capturava a linha de resumo — o **nome do teste se perdeu**.
    Sem o nome não há como separar "contenção" de "teste intermitente meu", e a
    dúvida ficou registrada como residual em vez de resolvida. Rodar de novo não
    recupera: o evento não se repetiu.

    Duas armadilhas concretas, as duas já encontradas nesta base:

    - **`| grep ... | head -N` fecha o cano e mata o produtor por `SIGPIPE`.** A
      rodada parece ter terminado e não produz nem sucesso nem falha.
    - **Filtrar antes de saber se há saída** deixa o caso de erro sem rastro
      justamente quando ele é o que interessa.

    O custo de guardar é um arquivo de ~1 MB. O custo de não guardar é uma
    pergunta que não tem mais resposta. **Isto pertence ao `tasks.md` da change,
    na tarefa de fechamento, e não à disciplina de quem roda** — escrito como
    tarefa, deixa de depender de alguém lembrar.

    **E a rodada da suíte do `apps/api` registra com quantas threads rodou, e se
    valeu** (`testes-api-paralelismo`, #302). O paralelismo dessa suíte é limitado
    num arquivo do projeto, com um valor calibrado e **provisório**. A decisão só se
    confirma ou se reverte pela série, e a série só existe se cada rodada for
    registrada. Por isso, toda baseline e todo fechamento que rodar a suíte do
    `apps/api` registra, **por rodada**: as threads **efetivas** (lidas do registro
    da execução, o `.trx`, e não do arquivo de configuração), o veredito da regra
    assimétrica (aprovada, reprovada válida ou inconclusiva), a duração e o
    `CPU_Speed_Limit` **mínimo e mediano** da rodada. A mínima decide a validade de uma
    reprovação; a mediana é a que acompanha a duração, e o gatilho de duração só conta
    com ela em 55 ou mais (#307). A entrada da change no `02` traz a linha "`apps/api`: N rodadas, M
    inconclusivas, K threads". O gatilho de recalibração, com os limites, está num
    lugar só: o item "O paralelismo da suíte do `apps/api` (6 coleções, #302) é
    calibração provisória", nos itens em aberto do `02`. **Como** ver as threads
    efetivas está no `docs/development.md`, em "Rodar os testes". Isto é tarefa de
    baseline e de fechamento no `tasks.md`, pela regra do parágrafo acima, e não
    lembrança de quem roda.

    **E as rodadas do meio rodam o que o diff seleciona, e dizem o que foi isso**
    (`selecao-de-testes-por-diff`, #307). Entre a baseline e o fechamento, a escolha
    do que rodar era decidida à mão a cada change, no cabeçalho do script de suíte, e
    dependia de alguém lembrar que o `nginx.conf` do frontend é conferido por testes
    .NET de três apps. Ela passa a sair do `scripts/selecionar-testes.py`, que
    **só planeja**: o executor continua sendo quem tem o lock e a regra assimétrica.
    Por isso, a tarefa de cada rodada intermediária no `tasks.md` **cita o plano** (a
    saída de `--passos`, guardada junto da saída da rodada) e o SHA da base que ele
    imprime. **A baseline e o fechamento continuam completos:** a seleção não toca os
    dois. O que ela não rodou, o fechamento roda antes do archive, e a suíte de cada app
    afetado continua obrigatória antes do PR (CONTRIBUTING §1). Uma rodada
    intermediária verde **não** é evidência de que a change está pronta, só de que o que
    o diff alcança passou. As regras, o motivo de cada artefato lido por outra pilha e
    os limites (o `vitest related` segue imports, e contrato copiado à mão não aparece)
    estão no `docs/development.md`, em "Rodar os testes".

    **E a QUARTA coisa, que é a direção inversa e já aconteceu duas vezes na linha
    de `metricas-de-operacao`: a máquina carregada produz falhas que PARECEM
    defeito.** Não é "pré-existente lido como regressão" — é **ambiente lido como
    código**, e o sintoma é convincente porque vem com nome de teste e tudo.

    | # | change | o que apareceu | o que era |
    |---|---|---|---|
    | 1 | `insights-sistema-motivo-da-recusa` (#75) | duas medições inválidas seguidas; a terceira **abortada de propósito** | VM carregada. O número fechou na quarta execução |
    | 2 | `declared-gap-variante-morta` (#83) | **11 arquivos reprovados / 14 casos**, duração de **2379 s**, total de 1359 contra 1411 | VM do Podman a **343%** de CPU, `load average` **33-37** em 12 núcleos |

    **A ocorrência 2 foi remedida na mesma árvore e no mesmo commit duas horas
    depois, com `load average` de 11,4 e a VM ociosa: 1411 / 118, zero falhas, em
    112 s.** Mesmo código, **21× de diferença de duração**, e **nenhum** dos 14
    "defeitos" existia.

    **O sintoma que separa ambiente de defeito, e ele é textual:** `Unhandled Error`
    de pool — `[vitest-pool]: Failed to start forks worker`, `Timeout waiting for
    worker to respond` — em vez de asserção reprovando. **Quando os workers não
    sobem, os casos daqueles arquivos nem são contados**, então o total também
    mente, e para baixo.

    **Na prática:** `uptime` e `ps aux | sort -nrk 3 | head` **antes** de rodar, não
    depois; `podman ps` e `load average` escritos **na mesma frase** do número
    (convenção 22); e **abortar** acima de ~1× o número de núcleos. Medição inválida
    citada depois vale menos que medição ausente — é a convenção 22 pelo avesso.

    **E isto é o caso concreto da regra de guardar a saída inteira**, logo acima: a
    primeira tentativa da ocorrência 2 passou por `| tail -25` e **perdeu a lista
    dos 11 arquivos**. O que sobrou foi o rodapé, que é justamente a parte que não
    distingue ambiente de defeito.

    **E a variável ambiental mais provável desta base é a própria ferramenta da
    conferência de protótipo, que disputa a máquina com a suíte.** Medido em
    `frontend-knowledge-base-resumo-indexacao`, no mesmo commit e na mesma
    árvore limpa:

    | | `load` na largada | resultado |
    |---|---|---|
    | com o Chrome headless da conferência vivo | **23,95** | **6 reprovações** em 4 arquivos, todas `Test timed out in 15000ms` |
    | com ele encerrado, esperando a carga cair | **3,57** | **722/722** |

    Uma variável mudou, e só uma. A leitura fácil — "timeout de 15 s, deve ser
    flake" — teria fechado como "ambiental" um resultado que some ao encerrar um
    processo.

    **E uma quarta leitura errada, na mesma change, na direção oposta — vale mais
    que as três acima.** Uma reprovação isolada de `router.test.tsx` com `load`
    29,63 foi classificada como contenção pelo mesmo raciocínio, e **não era**:
    era regressão da própria change. O que desmentiu foi o passo (1) da
    discriminação já escrita abaixo — **rodar o arquivo isolado** —, que reprovou
    ~1 em 3 com a máquina descarregada, enquanto a baseline dava 6/6.

    **"A suíte inteira passou depois" é evidência fraca para absolver um teste
    intermitente**, porque a intermitência é exatamente o que uma execução verde
    não distingue. Carga alta explica reprovação; não explica **por que este
    arquivo**. Quando a reprovação é de **um** teste, o arquivo isolado repetido
    decide — e é barato.

    A consequência é de **método, não de disciplina**: a conferência da convenção
    14 é iterativa e mantém o navegador aberto entre rodadas, e a tentação é
    rodar a suíte no meio. **Encerrar o navegador e esperar a carga cair antes de
    CADA execução da suíte**, não só da primeira, e escrever isso como passo nas
    tarefas de baseline e de fechamento. Encerrar por **porta**
    (`lsof -ti :9222 | xargs kill`), não por padrão de linha de comando: na mesma
    change, `pkill -f "<caminho>/server.mjs"` não casou com nada, porque o
    processo tinha sido lançado de dentro do diretório e a linha de comando era
    só `node server.mjs` — o processo velho continuou vivo e a medição seguinte
    saiu falsa.

20. **A UI de acompanhamento de processo assíncrono usa polling CONDICIONAL, com
    a condição em função pura** — `refetchInterval` do TanStack Query aceita
    `(query) => number | false | undefined`, e a primeira consulta do painel a
    usar isso é a listagem de documentos de uma base: devolve o intervalo
    enquanto houver item não-terminal e `false` quando todos chegam a um estado
    terminal. `useSessionMessagesQuery` já fazia polling antes, mas com intervalo
    **constante** — a condição lá é "a tela está aberta", não "os dados ainda
    mudam", e as duas coisas são diferentes.

    A condição mora numa **função pura exportada**, não numa expressão embutida
    no hook, por dois motivos medidos: é testável sem timer, e a mesma pergunta é
    feita por outra parte da tela (a faixa de resumo de itens não-terminais).

    **O guarda é pareado** (convenção 15, quinta forma): uma asserção
    determinística que resolve a opção real contra a query real do cache, e uma
    comportamental com timers falsos. A determinística sozinha não prova que a
    requisição se repete; a comportamental sozinha depende de agendamento.

    **Armadilha que custou uma leitura errada ao escrever isso:** o react-query
    usa `notifyOnChangeProps: 'tracked'` por padrão, e o objeto devolvido é um
    **proxy que registra quais props foram LIDAS**. O componente de `renderHook`
    não lê nada — quem lê é o teste, por `result.current`. Se a primeira espera
    tocar só `isSuccess`, `data` nunca entra no conjunto rastreado e uma mudança
    posterior só em `data` **não provoca re-render**: `result.current.data` fica
    preso no primeiro valor e o `waitFor` seguinte estoura o prazo, com a
    requisição tendo acontecido e devolvido o dado novo.

    A primeira reprodução isolada disso mudou **duas** variáveis de uma vez —
    acrescentou o `refetchInterval` em forma de função *e* deixou de tocar
    `.data` — e creditou o efeito ao `refetchInterval`, quase custando abandonar
    o recurso da biblioteca por um artefato do teste. **Isolamento só vale
    mudando uma variável**, e é a forma da convenção 6 que mais engana: medição
    correta respondendo à pergunta errada.

21. **Comando de varredura que falha em silêncio produz a mesma saída que
    ausência real.** Acréscimo à convenção 6, e cometido *dentro* da change que
    passou a conferência inteira nomeando essa família:
    `grep --include=*.cs` sem aspas vira glob do `zsh`, que devolve
    *"no matches found"* e **nenhuma linha**. A saída vazia foi lida como "a
    entidade não existe em `apps/api`", e a afirmação foi para o `design.md` como
    evidência de uma exclusão de escopo. A conclusão não mudou — nenhuma rota
    projeta aquela entidade, e a etapa dependente continua bloqueada —, mas a
    evidência estava errada e foi corrigida no próprio `design.md` (convenção 9).

    Na prática: varredura que devolve zero resultados só vale como evidência de
    ausência depois de conferir que **o comando rodou**. Um `echo $?`, um caso de
    controle que deveria casar, ou repetir a busca por outro caminho.

22. **Referência medida vale sobre o estado em que foi medida — então ela nasce
    com o estado escrito ao lado e com gatilho de recalibração.** Promovida na
    **quarta** ocorrência, como o item aberto previa, e o que decidiu a promoção
    não foi a contagem: foi a **mesma referência ter quebrado duas vezes, do
    mesmo jeito**, porque ninguém tinha pendurado um gatilho nela.

    O mecanismo: um número medido é citado depois com a autoridade de medição,
    sobre um sistema que já não é o que foi medido. Ninguém mente e ninguém
    erra a conta — o número continua correto sobre o estado antigo.

    As quatro:

    | # | referência | medida sobre | citada sobre | resultado |
    |---|---|---|---|---|
    | 1 | limiar de carga da suíte (load < 5,0) | `WorkerHostCollection` com **7** classes | **11** classes | reprovou 1/212 com a carga **dentro** do limiar |
    | 2 | bar de recall de `0c` (R@1 ≥ 70%) | os 75% de `0b`, num benchmark **saturado** de 44 fragmentos | corpus **discriminante** de 110 | o bar reprovou a própria rodada que ele deveria calibrar |
    | 3 | 7.500 fragmentos | **bytes em disco** | **microssegundos de busca** | o volume de referência de armazenamento já estava acima do teto de latência, e ninguém tinha notado |
    | 4 | limiar de carga da suíte, **de novo** | 7 classes (nunca recalibrado) | **12** classes | segunda quebra da mesma referência |

    **A ocorrência 3 é a variante que vale nomear junto:** ali o sistema **não**
    mudou — mudou a **pergunta** feita ao número. Dois números sobre a mesma
    grandeza aparente (fragmentos) respondendo a perguntas diferentes convivem
    sem se contradizer até alguém citar um no lugar do outro. O sintoma é
    idêntico, e por isso a regra é uma só.

    **Na prática, ao escrever qualquer número medido:**

    - **Escrever o estado ao lado do número**, na mesma frase. Não "load < 5,0",
      e sim "load < 5,0, medido com 7 classes de host". Não "7.500 fragmentos", e
      sim "7.500 fragmentos como volume de disco".
    - **Escrever o gatilho de recalibração**, e ele aponta para uma condição
      observável: "recalibrar quando entrar classe nova na coleção", não
      "recalibrar quando fizer sentido".
    - **Recalibrar é tarefa da change que muda o estado**, não descoberta da
      change seguinte. Quem acrescenta a 12ª classe de host recalibra o limiar.

    **A quinta evidência é de sinal contrário, e é ela que mostra que a regra
    funciona quando aplicada:** o bar de `0d` **recusou** ancorar em número de
    `0b` ou de `0c` — precisamente por causa da ocorrência 2, que já estava
    registrada — e derivou os cortes do mecanismo do próprio desenho (um erro de
    roteamento é irrecuperável; a alternativa tem roteamento perfeito por
    construção). O bar reprovou a hipótese testada, que é o que um bar deve poder
    fazer, e **nenhuma parte dele precisou ser defendida depois**. É o primeiro
    caso desta base em que a regra foi aplicada preventivamente, e ela foi
    aplicada porque a ocorrência 2 estava escrita.

    Parente da convenção 18 (*projeção feita antes de a verificação fechar é
    rascunho*) e da 19 (*"pré-existente" exige a baseline*): as três são sobre
    número citado com mais autoridade do que ele tem.

    **A forma curta, para poder ser citada numa linha de revisão: _régua citada
    sem escopo não é régua._** Ela entrou porque o custo de não a ter já estava
    contado no `02`: a régua de custo de dependência em `AgentExecutionService`
    circulou como **12**, **13**, **15** e **16** — quatro valores, em quatro
    documentos, cada um somando um conjunto diferente e **nenhum com o escopo
    colado**. Nenhum estava errado; nenhum dizia sobre o quê. A versão com escopo
    é **13 sítios de instanciação** (12 em `apps/workers/tests/` mais 1 em
    `tests/InboxOrchestratorRoundTrip.Tests/`) e **13 definições de `BuildHost`
    em `apps/workers/tests/`** — conjuntos distintos que coincidem por acaso, que
    é justamente o tipo de coincidência que faz um número migrar de pergunta sem
    ninguém notar.

    **A sexta ocorrência é de um tipo novo, e ela quebra uma suposição que as
    cinco anteriores compartilhavam: a de que a referência estava CERTA quando foi
    escrita e envelheceu depois.** A régua de contenção de `apps/api` foi
    registrada como **31 classes de contêiner** em 23/09/2026. Remedida em
    25/09/2026 pelo mesmo critério: **40**. E remedida **no próprio commit do
    registro** (`2d4bc3c`): **40 também**.

    Não envelheceu — **nasceu errada**, por 9 classes, quase certamente por ter
    sido contada sem uma subpasta (`Knowledge/`, 11 classes). A consequência é a
    que interessa: o gatilho pendurado nela — *consultar ao acrescentar a 32ª
    classe* — **já estava vencido no dia em que foi escrito**, e ninguém foi
    consultado, porque o número dizia 31.

    **O que isto acrescenta à prática:** escrever o estado ao lado do número não
    basta se o número não for **reproduzível**. Junto do valor vai **o critério de
    contagem**, com detalhe suficiente para alguém recontar — *"classes com fixture
    de contêiner mais classes que constroem o seu próprio, excluída `Support/`,
    contadas em todas as subpastas"* —, e a primeira recalibração **reconta no
    commit original** antes de concluir que houve crescimento. Distinguir "cresceu"
    de "foi contado errado" muda a leitura: no primeiro caso o gatilho está no
    futuro, no segundo ele já passou.

    **A sétima ocorrência é da mesma família da sexta — número que nasce errado — e
    acrescenta COMO detectá-la, que a sexta não dizia.** A varredura de uniões de
    `declared-gap-variante-morta` rodou com um critério estreito (casar só o nome em
    `[A-Za-z]*` e a abertura da união na mesma linha) e devolveu **19** aliases do
    frontend. O critério largo, que casa todo `type X =`, devolveu **30** — e o que
    faltava era um alias que o estreito não via.

    **Nenhuma leitura do primeiro resultado tinha como acusar o buraco:** 19 itens
    plausíveis, todos reais, e a lista não diz o que não está nela. **O que acusou
    foi rodar os dois critérios e comparar.**

    **Na prática, para toda varredura cujo número vai ser citado:** enumerar o
    universo **antes** de filtrar, e conferir o critério contra um mais largo. O
    custo é um segundo `grep`; o custo de não fazer é um número que parece medido e
    é uma amostra. Vale também para varredura de escopo de change: na mesma change,
    a busca pelo **nome do componente** devolveu 4 arquivos e a busca pelo
    **atributo que ele emite** acrescentou 2 — *varredura por nome perde quem toca só
    a marca*, que é a mesma forma da régua da #84/#86 (*varredura por número de issue
    acha o que fala do assunto, não o que o executa*).

    **A oitava ocorrência fecha a régua pelo outro lado, e é a direção que a sétima
    não previa: o critério largo erra para CIMA.** A sétima diz que o estreito
    esconde buraco, e a saída que ela prescreve — rodar os dois e comparar — levava
    a tratar o resultado largo como o universo verdadeiro. Medido em
    `insights-periodo-entre-telas`: `grep -rln "InsightsPeriod" src/` devolveu
    **10** arquivos, e **dois são falso positivo** — `insightsApi.ts:69` e
    `insightsApi.test.ts:32` casam porque citam **`InsightsPeriod.MissingBoundMessage`**,
    o nome de um tipo do `apps/api`, **dentro de um comentário**. Os consumidores
    reais do tipo TypeScript são **8**.

    **Por que isto não é a sétima com outro sinal:** lá o que faltava era um item que
    o critério não via, e o remédio era alargar. Aqui alargar **acrescenta item que
    não existe**, e nenhuma comparação entre critérios o remove — os dois critérios
    concordam, e os dois estão errados sobre aqueles dois arquivos. **O que remove é
    abrir as linhas.**

    **Régua, e ela substitui "usar o critério largo":** rodar os dois critérios,
    comparar, e **citar o número do critério CONFERIDO item a item** — nunca o do
    estreito (que esconde) nem o do largo (que inclui menção, homônimo e comentário).
    A comparação entre os dois diz **o que cada um errou**; ela não produz, sozinha, o
    número certo. Em varredura cujo resultado vai para spec ou para projeção, o
    `-l` dá a lista e o `-n` dá a prova, e é o `-n` que se lê.

    **A nona ocorrência erra a UNIDADE, não a contagem.** A régua de contenção de
    `apps/api` (41 em `1cae600`, recontada pelo critério da sexta ocorrência e
    batendo) conta **classes**, e foi escrita com a leitura *"contêineres em
    paralelo e **um** por classe"*. Para as 5 classes de migração que constroem o
    próprio contêiner, isso é falso: o `IAsyncLifetime` está na **classe de teste**,
    o xUnit cria uma instância por **teste**, e o contêiner sobe por caso. Medido em
    `historico-documentos-base` (#98) com `podman events` na janela da execução:
    `RejectionMetricsMigrationTests` sozinha, **7 casos, 7 contêineres**
    `pgvector/pgvector:pg18`, 27 s. Movida para uma collection com banco por teste,
    ela e a classe nova somaram **10 casos, 1 contêiner, 5 s**. As outras 4 classes
    estão na **#110**.

    **O que isto acrescenta:** a régua pode estar certa na contagem e errada no que
    o número representa. Uma contagem de classes vale como proxy de contêineres só
    enquanto cada classe sobe exatamente um, e isso depende de **onde** o ciclo de
    vida está (fixture de classe, de collection, ou a própria classe). E o critério
    já não fecha com a collection: contado ao pé da letra dá **42** classes, mas as
    fontes de contêiner continuam **41**, porque uma fixture serve duas classes. Ao
    recontar, **contar a collection uma vez** e dizer as duas grandezas.

23. **Toda change nasce de uma issue, e toda change e todo PR referenciam a
    que os originou.** Demanda nova **cria issue antes** de virar change — a
    issue é onde o problema é descrito antes de alguém decidir a forma da
    solução, e é o único registro que sobrevive ao archive da change.

    O mecanismo que ela protege: os artefatos de uma change são apagados do
    radar quando ela é arquivada. Um achado que existe só no `design.md` —
    uma lacuna declarada na tela, um defeito encontrado de passagem, um
    gatilho pendurado — some junto, e reaparece meses depois como descoberta
    nova. A change `insights-pagina-do-sistema` fechou com **cinco** lacunas
    entre o protótipo aprovado e o que a rota serve; sem issue, as cinco
    teriam durado exatamente até o archive.

    **Na prática:**

    - `proposal.md` abre com `**Issue:** #NN`, antes do `## Why`;
    - o corpo do PR referencia a mesma issue;
    - achado descoberto **dentro** de uma change vira issue **na hora**, não
      no fechamento — a régua é a mesma da convenção 1 (achado de UI é
      sequenciado, não corrigido de improviso), e a issue é o instrumento do
      sequenciamento;
    - issue com gatilho leva o rótulo `aguardando gatilho`, e o gatilho é
      condição observável, não "quando fizer sentido" (convenção 22).

    **A forma curta: _o que não tem issue não existe depois do archive._**

    **Exceção da 23: achado de segurança explorável não vira issue pública.** O
    repositório é público, e uma issue com o mecanismo é um roteiro de exploração
    enquanto a correção não chega, que é exatamente o que o `SECURITY.md` pede a quem
    reporta de fora que não faça. O achado vira **rascunho de advisory privado**
    (GitHub Security Advisory), com o mesmo conteúdo que a issue teria, aprovado pelo
    dono antes da criação. O registro que sobrevive ao archive é o advisory. O
    `design.md` e o `02` citam só o identificador e o componente, nunca o passo a
    passo. O título também é conteúdo: a issue pública nasce com título neutro,
    porque renomear deixa o título antigo na linha do tempo. A régua de
    "explorável": alguém com o acesso que o sistema concede (ou sem nenhum) obtém o
    que o sistema promete não dar (segredo, acesso, rota). Defeito de robustez sem
    esse ganho para quem ataca continua issue pública.

    **A correção nasce de uma issue pública neutra**, que diz que o achado existe e
    está registrado em canal privado, sem o mecanismo nem a reprodução. A change abre
    com essa issue e o PR a fecha. O diff da correção torna o problema inferível, por
    isso o advisory é publicado depois da correção implantada, com a versão corrigida.
    Medido na #161: três achados foram abertos como issue pública antes desta regra
    existir, e um deles trazia o passo a passo no corpo e o mecanismo no título.

    **Archive antes do PR, inclusive em change de tela** (decisão do dono,
    14/11/2026). Toda change é fechada (archive) antes de abrir o PR. A
    validação visual (convenção 14) e a conferência real acontecem na
    homologação, depois do merge, e não seguram nem o archive nem o PR. Se a
    homologação pedir alteração, ela vira **change nova**, ligada à entrega
    por uma issue, pela regra acima; a change arquivada nunca é reaberta.

24. **A issue tem ciclo de vida, e ele é o que a 23 não diz.** A 23 fixou que
    toda change nasce de uma issue; ela para na criação. Esta diz quem move a
    issue depois, com que gatilho, e — a parte que não estava escrita em lugar
    nenhum — **em que ponto do fluxo o push e o PR são permitidos**.

    **A forma curta: _o PR chega sobre o contrato, não sobre o rascunho._**

    **As cinco colunas**

    Os nomes vão como o campo `Status` do board os grava, **com a caixa que ele
    usa** — `In progress` e `In review`, minúsculas na segunda palavra. A grafia
    `In Progress`/`In Review` circulou em três documentos desta base e não
    existe no board; é o tipo de divergência que nunca causa defeito e sempre
    causa a dúvida de se é a mesma coluna.

    | coluna | o que está lá | quem move, e quando |
    |---|---|---|
    | `Backlog` | toda issue na fila, **não priorizada** e não em andamento | workflow, na criação da issue |
    | `Ready` | issues de uma **funcionalidade em implementação**, ordenadas | o dono, ao priorizar |
    | `In progress` | issue com **change aberta** | pessoa, **ao abrir a change** — não no primeiro commit |
    | `In review` | change **arquivada**, push feito e **PR aberto** | pessoa, ao abrir o PR, depois do archive |
    | `Done` | issue fechada pelo merge do PR | workflow, quando a issue fecha |

    **O gatilho de `In progress` é a change, não o código.** Issue com change
    aberta e parada em `Ready` faz alguém pegar trabalho que já tem dono.

    **Archive antes de push — a regra, e o motivo que a impede de virar ritual**

    **Nenhum push e nenhum PR com a change ativa.** A change precisa estar
    **arquivada** — `/opsx:archive` feito, specs sincronizadas — para o push
    acontecer e o PR ser aberto. **Salvo exceção explícita do dono**, dita no
    momento e registrada no `02` quando acontecer.

    **O motivo:** change ativa é proposta que ainda pode mudar. PR aberto sobre
    ela convida revisão de um estado que não é o final, e o archive é o que move
    as decisões dos artefatos da change para as specs vivas. **Revisar antes do
    archive é revisar o rascunho do contrato.**

    **Por isso `In review` tem três condições, não uma** — change arquivada,
    push feito, PR aberto. Com só a terceira, a issue apareceria em revisão com
    a change ainda mutável, que é exatamente o estado que a regra evita.

    **E isto substitui o padrão de dois PRs**, que é o que a casa fez cinco
    vezes: os PRs #37, #39, #41, #42 e #70 são todos `chore/archive-*` abertos
    **depois** do PR de código. Com o archive antes do push, esse segundo PR
    **deixa de existir** — código e specs sincronizadas entram no mesmo PR. Está
    escrito porque cinco ocorrências viram hábito, e hábito não pede permissão.

    **`Closes #<issue>` no corpo do PR**

    Todo PR carrega `Closes #<issue>`, e a issue fecha junto com o merge. Três
    precisões que a regra precisa carregar, porque sem elas ela é lida errado
    nos dois sentidos:

    - **`Closes` fecha no merge, não na aprovação.** Aprovar não fecha nada e
      não move cartão nenhum.
    - **A issue que originou a change entra como `Closes`; achado entra pelo
      que aconteceu com ele no PR.**
      - Achado descoberto dentro da change que virou issue própria e **ficou na
        fila**, sem ser corrigido neste PR, entra como `Refs #N`, **nunca** como
        `Closes`. Ele é fila, não escopo deste PR; fechá-lo junto apagaria da fila
        um trabalho que não foi feito, que é o oposto do que a 23 existe para
        garantir.
      - Achado descoberto dentro da change e **corrigido por inteiro no mesmo PR**
        entra como `Closes #N`. Fechá-lo não apaga trabalho da fila, porque o
        trabalho foi feito. O caso que originou este ajuste é a **#127**: a
        `criacao-base-sincronizada` (#104) já editava o bloco do
        `docs/conventions.md` em que faltava o `apps/connectors`, e corrigiu a
        lacuna inteira ali.
    - **Uma palavra-chave por issue, em linha própria.** `Closes #104, #127` fecha
      só a primeira; cada issue fechada leva o próprio `Closes`, numa linha só
      dela:

      ```
      Closes #104
      Closes #127
      ```

    **O que é automático, e o que não é**

    A configuração dos workflows do Projects **não é exposta pela API** — só o
    nome e se está habilitado. Então cada linha desta tabela vale pelo **efeito
    medido**, não pelo que o workflow declara fazer. Afirmar mais do que se mediu
    é a convenção 13 aplicada à própria documentação.

    | | o quê | como se sabe |
    |---|---|---|
    | **automático** | a issue fecha no merge, pelo `Closes` do corpo do PR | #65 e #68 |
    | **automático** | o cartão vai para `Done` quando a issue fecha | #71: merge às 16:47:53Z, issue fechada às 16:47:54Z, cartão em `Done` **sem ninguém tocar** |
    | **manual** | `Backlog` → `Ready` → `In progress` → `In review` | o workflow `Pull request linked to issue` está **habilitado** e **não** moveu o cartão na abertura do #71 |

    **Não mover à mão o que já se move**: o cartão chega a `Done` sozinho.

    **A segunda linha era inferência até 24/09/2026 e deixou de ser.** A
    observação na #65 era indireta — ninguém sabia se o cartão tinha sido movido
    à mão. A do #71 é controlada: o cartão não foi tocado, e foi para `Done`.
    **E a terceira linha ganhou evidência pelo mesmo caminho**, que é o único
    disponível quando a configuração é opaca: um workflow habilitado que **não**
    produz efeito prova tanto quanto um que produz.

    **A fila ordenada mora no `02`, e o board é vista**

    **A ordem de execução está em `02-HISTORICO_E_STATUS.md`.** O board informa
    **em que coluna** cada issue está, **não em que posição**.

    Não é preferência: é o que sobrou depois de duas medições, ambas de
    24/09/2026, ambas com gatilho pendurado (convenção 22).

    - **A ordem manual não aparece em view nenhuma.** `Current iteration` e
      `Next iteration` filtram por `Iteration`, vazia nos 20 itens indexados;
      `Prioritized backlog` não filtra mas ordena por `Priority ASC`, e
      `Priority` está vazia em todos. A ordenação gravada não aparece na view
      sem filtro, e a view sem filtro ordena por um campo que ninguém preenche.
      **Gatilho: alguém preencher `Priority` ou `Iteration` em qualquer item.**
    - **O índice de itens do board está travado em 20** (`#45`–`#64`), medido
      por CLI **e** por GraphQL. As issues #65–#68 **são** itens não-arquivados
      do projeto — `issue.projectItems` devolve o `Status` certo de cada uma —,
      e `project.items` continua em `totalCount: 20`. O lado de escrita
      funciona; o de leitura do projeto não. **Gatilho: `project.items` devolver
      mais de 20.**

    **`Priority` e `Iteration` ficam vazios por decisão**, não por esquecimento:
    preenchê-los conserta a view e não conserta o índice, e três valores de
    prioridade não ordenam uma fila de vinte itens.

    **Enquanto o índice não destravar, o board não é fonte confiável da fila** —
    e a documentação diz isso em vez de descrever um board que funciona.

    **A bloqueante mora na mesma coluna, acima da bloqueada**

    E a relação vai registrada como **`blocked-by` nativo do GitHub**, que se
    declara numa ponta e o GitHub mantém a inversa — não como prosa no corpo da
    issue, que ninguém cruza.

    O caso que expôs isso: a **#52** ficou em `Ready` marcada como bloqueada
    enquanto a **#65**, que a bloqueava, estava em `Backlog`. Quem pegasse a
    primeira da fila travaria no primeiro dia, e o desbloqueio não aparecia em
    lugar nenhum sem abrir a issue.

    **O nome da branch carrega o número da issue**

    **`<tipo>/<numero>-<nome>`** — `docs/68-fluxo-de-trabalho-no-board`,
    `fix/65-serie-diaria-dia-medido-vazio`. Vale daqui em diante; as 20 branches
    anteriores são `<tipo>/<nome>` e **nenhuma é renomeada**.

    É a mesma razão da 23, aplicada ao único artefato do ciclo que ainda não
    carregava o número: fecha o circuito issue → branch → PR → archive sem
    depender de alguém lembrar de citar.

    **Tarefa que só roda depois do merge**

    O ciclo acima termina em `Done`, e há tarefa que **só existe depois dele**:
    conferir que o `Closes` fechou a issue, medir o efeito de uma automação, ver
    o comportamento com o código já em `main`. Ela não cabe na change, porque a
    change já está arquivada e commitada quando chega a hora de executá-la.

    **A regra tem duas saídas, e o que decide é o que a tarefa produz:**

    - **Só marcar ou medir** → **PR de cauda**: um PR pequeno que atualiza o
      `tasks.md` do archive com o resultado inline. Sem change OpenSpec, sem
      issue — não há artefato a arquivar, e a regra do archive antes do push
      governa a change, não uma marcação no registro dela.
    - **O resultado muda convenção ou spec** → **issue própria**, e daí o ciclo
      normal recomeça. A medição deixou de ser registro e virou decisão.

    **O precedente, e ele é desta própria convenção:** a tarefa 8.5 da change
    `fluxo-de-trabalho-no-board` só podia rodar depois do merge do **#71**. O
    **#73** foi o PR de cauda que marcou as quatro tarefas do grupo 8 no archive;
    a **#72** existiu porque a mesma medição promoveu uma linha da tabela de
    automação acima, de inferência a fato. As duas saídas, no mesmo caso.

    **Por que não "sempre issue":** abrir issue para marcar quatro caixas
    transforma registro mecânico em cerimônia, e a convenção 23 existe para que a
    issue signifique alguma coisa. **Por que não "nunca issue":** sem ela, a
    promoção de um balde da tabela teria vivido só no `tasks.md` de uma change
    arquivada — que é exatamente o que a 23 diz que some depois do archive.

    **O que esta convenção NÃO decide**

    Registrado como não decidido, que é resultado — não omissão:

    - **Change abandonada, ou que não vira PR.** A issue vai para `In progress`
      ao abrir a change; se a change for descartada, a issue volta para `Ready`,
      volta para `Backlog`, ou fica? **Não há caso real nesta base** — nenhuma
      das changes arquivadas foi abandonada —, e decidir sem caso seria inventar
      regra. Vira issue quando a primeira acontecer.
    - **Se `Ready` tem limite de itens.** O GraphQL de Projects v2 não expõe
      limite de coluna: `ProjectV2View` não tem o campo e
      `ProjectV2ViewConfiguration` só traz `visibleFields`. É conferência de UI,
      não feita. Se houver limite e a fila o estourar, o que sai é decisão de
      fila, do dono.

25. **Declaração viva sem consumidor: o compilador não acusa, e as três formas de
    sobrevivência são opostas entre si.** Promovida na terceira ocorrência, e o que
    decidiu a promoção não foi a contagem — foi as três sobreviverem por **mecanismos
    contrários**, o que faz nenhuma régua sobre cobertura pegar qualquer uma delas.

    O mecanismo comum: uma declaração — uma variante de componente, um membro de
    união, uma lista de valores — perde o consumidor numa etapa anterior e **não
    custa nada a ninguém**, então fica. Ninguém erra, nada reprova, e o código
    continua lá afirmando que alguém o usa.

    | # | o que ficou órfão | por que ficou | teste? | o que a oposição mostra |
    |---|---|---|---|---|
    | **#83** | a variante `block` do `DeclaredGap` | a #52 removeu os três rodapés que a usavam | **sim**, e verde | o guarda **mantém o código morto vivo e esconde que ele está morto** — a cobertura vira camuflagem |
    | **#89** | o membro `'rejection-reason'` de `CaveatPlacement` | a #51 removeu o único `caveat` que o usava | **não** | sem teste **não há nem o sintoma** de um caso que ninguém consegue explicar |
    | **#94** | nada: `theme.test.ts` redeclara `HEAT_STEPS` em vez de importar | nunca importou | o teste cobre a **cópia** | a divergência **não produz sintoma nenhum** — não há nada morto para alguém achar |

    **Ter teste, não ter teste e testar uma cópia produzem o mesmo resultado.** É por
    isso que "aumentar a cobertura" não é resposta: na #83 a cobertura **era** o
    problema.

    **O que o compilador faz nos três casos: nada.** Um `variant` default compila e
    renderiza; uma união com um membro a mais nunca quebra quem não o menciona; uma
    cópia é um literal válido, independente do original.

    **As duas ferramentas que funcionam, e qual serve para quê — medidas em
    `declared-gap-variante-morta`:**

    - **declaração textual → varredura sobre a FONTE.** A forma já existia na casa
      (`components/data/surfaceTokens.test.ts`, que varre tom fixo de superfície): ler
      o arquivo, filtrar as linhas infratoras, comparar com `[]`. A falha **nomeia a
      linha**, que é o que a distingue de um `expect(false)`. Precisa descartar
      comentário — o arquivo tem de poder **contar** que houve uma moldura, e contar
      não é desenhar;
    - **declaração de tipo → exaustividade que o `tsc` sabe checar.** Um
      `Record<Union, …>` no teste reprova a compilação quando um membro novo entra, e
      obriga quem o acrescentou a classificá-lo. **Não** derivar a união de um `const`
      array (`typeof X[number]`), que é a saída intuitiva: ela custa o comentário por
      membro, e nesta base o registro é o produto.

    **E a lista paralela NÃO é exaustividade**, que é o erro a não repetir: `HeatStep`
    já tem `HEAT_STEPS: readonly HeatStep[]` — a forma que parecia resolver —, e um
    membro novo na união **compila com o array intacto**. Varrível, sim;
    auto-verificável, não. Só o `Record` amarra os dois lados.

    **A saída mais barata, quando ela existe, é remover a declaração.** Na #83 as três
    formas na mesa eram remover a variante, inverter o default, ou deixar como estava.
    **Remover é a única que move a classe para dentro do compilador**: sem a prop,
    passá-la deixa de compilar, e nenhum sítio futuro precisa lembrar de recusá-la.
    Inverter o default desarmaria a armadilha e deixaria a declaração viva —
    inofensiva e igualmente invisível. Medido: logo depois da remoção, o `tsc` apontou
    sozinho o único sítio restante no repositório, sem varredura nenhuma.

    **Na prática, ao remover o último consumidor de qualquer coisa:** perguntar se a
    declaração ainda tem quem a use, **na mesma change**. A #83 e a #89 nasceram as
    duas de uma remoção anterior (#52 e #51) que não fez essa pergunta, e as duas
    levaram meses para aparecer.

    **E a varredura que procura a classe precisa enumerar o universo ANTES de
    filtrar.** A primeira passagem de `declared-gap-variante-morta` casou só uniões de
    literal e devolveu **19** aliases; a larga, que casa todo `type X =`, devolveu
    **30** — e o que faltava era um alias que o critério estreito não via. **Só a
    comparação entre os dois critérios acusou o buraco**; a leitura do primeiro
    resultado não tinha como. Parente da convenção 22 na sexta ocorrência: o número
    não envelheceu, nasceu errado.

26. **Fechamento de versão: os arquivos dizem a versão antes de a tag existir.**
    Decisão do dono de 19/11/2026, no fechamento da v1.0.0 (02, "v1.0.0 — a
    primeira versão"). O PR de release da 1.0.0 foi reprovado na primeira revisão
    porque levava só o `CHANGELOG`; a tag teria nascido num commit em que o
    `package.json` dizia `0.0.0`.

    **A regra da versão única: o produto é um entregável só e tem UMA versão, a mesma
    em todos os componentes** — o `apps/api`, o `apps/inbox`, o `apps/connectors`, o
    `apps/workers`, o `apps/frontend` e os demais projetos (a `libs/ProviderCatalog`, a `libs/OutboundDestinations`,
    a `libs/HttpToolContract`, os testes, o bundle do migrator). **Nenhum componente tem versão própria.** A
    única exceção é o AgentCard da A2A, que é a versão do agente para o protocolo, e
    não a de um componente. As imagens de deploy da #293, quando vierem, levam a
    mesma versão na tag.

    - **SemVer, a partir da 1.0.0.** **Patch** para correção; **minor** para
      funcionalidade compatível (a M4 será uma minor); **major** para quebra de
      contrato com quem integra: a API A2A, os tokens e as rotas públicas.
    - **O PR de release muda três coisas juntas, no mesmo commit:**
      - o `CHANGELOG.md`: o `[Unreleased]` vira `[X.Y.Z] - AAAA-MM-DD`, um
        `[Unreleased]` vazio entra acima e os links de comparação do rodapé ganham a
        versão nova;
      - o `apps/frontend/package.json`, com o `package-lock.json` (`npm version
        X.Y.Z --no-git-tag-version`; o diff do lock é só a versão, nas duas linhas);
      - a `<Version>` do `Directory.Build.props` da raiz, que vale para todos os
        projetos .NET (os apps, a `libs/ProviderCatalog`, a `libs/OutboundDestinations`, a `libs/HttpToolContract`, os testes, e o bundle do
        migrator, que compila o api e o inbox). **Nenhum `.csproj` define
        `<Version>`, `<AssemblyVersion>` ou `<FileVersion>` próprio.**

      O `ProductVersionCoherenceTests` (suíte do `apps/api`, ao lado dos testes do
      nginx, que também leem arquivos do repositório) guarda a versão única. Ele
      reprova:
      - se o `apps/frontend/package.json` e o props divergirem, nomeando os dois
        valores;
      - se algum `.csproj` do repositório definir `Version`, `VersionPrefix`,
        `VersionSuffix`, `AssemblyVersion`, `FileVersion` ou `InformationalVersion`,
        com qualquer valor, mesmo igual ao do produto, nomeando o arquivo e a
        propriedade;
      - se algum `package.json` do repositório tiver outra `version`, ou nenhuma,
        nomeando o arquivo. Hoje só existe o do frontend, e um novo segue a mesma
        versão.

      A varredura pula `node_modules`, `bin`, `obj` e as pastas ocultas (`.git`, e
      `.claude`, onde moram as worktrees, que são cópias do repositório em outra
      branch). Ele não confere o `CHANGELOG`.
    - **A tag só nasce depois do merge desse PR, no commit do merge**, em que os
      arquivos já dizem a versão nova: `git tag -a vX.Y.Z -m "vX.Y.Z"`. **Nunca uma
      tag para depois alterar os arquivos.**
    - **A release no GitHub sai dessa tag**, com notas resumidas e o link para o
      `CHANGELOG` na própria tag (`.../blob/vX.Y.Z/CHANGELOG.md`).
    - **As notas da release descrevem o que a versão contém, para quem usa.** Na
      primeira versão, o produto inteiro; nas seguintes, o que mudou em relação à
      anterior, agrupado por área (agentes, canais, bases de conhecimento,
      acesso…). **Sem número de issue nem de PR**: o rastro fica no `CHANGELOG`.
      As notas da 1.0.0 saíram primeiro só com a autenticação (as entregas M1, M2
      e M3, com as issues) e foram refeitas em 19/11/2026 para descrever o produto
      inteiro, que é o que a primeira versão contém.
    - **O AgentCard da A2A tem versão própria** (`AgentCardEndpoints.cs`), que é a
      do agente para o protocolo, e **não acompanha a do produto**. É a exceção da
      regra da versão única, e a única.

    **Uma armadilha do .NET:** sem `<Version>` nenhuma, o SDK já dá `1.0.0.0` aos
    assemblies. Então uma DLL que diz `1.0.0.0` não prova que o props está valendo.
    O que prova é o `dotnet msbuild <csproj> -getProperty:Version
    -getProperty:DirectoryBuildPropsPath`, ou mudar a `<Version>` e ver a DLL
    acompanhar (feito na 1.0.0: `1.0.1` no props deu `1.0.1.0` no `Buteco.Api.dll`).

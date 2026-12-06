## Context

A #167 mediu que a credencial `BearerToken` de um servidor MCP, gravada sem validação de
valor, sai crua em `Authorization: Bearer <credencial>`: o SDK copia os
`AdditionalHeaders` com `TryAddWithoutValidation`, e o `SocketsHttpHandler` escreve CR/LF
como está, abrindo uma linha de header própria. O `CustomHeader` recusa esse valor desde a
#160 (`McpAuthHeaderRules.ValidateTokenValue`, spec `mcp-server-catalog`, "Validação do
valor do token do header customizado").

O dono decidiu em 06/12/2026 corrigir isso numa change própria, antes da #341. A #341
extrai as regras de credencial para reuso pelas Ferramentas (#340) **sem mudar
comportamento**, então a correção tem que estar no lugar antes dela.

### Verificações (convenção 6)

Cada uma foi lida na árvore em `49d3d66` (main). A implementação reconfere todas antes de
codificar (tarefa 1.1).

- **V1. O OAuth já está coberto, e o enunciado o incluía por engano.**
  - O secret passa por `McpOAuthRules.ValidateSecret` (`McpOAuthRules.cs:69`): `0x20`–`0x7E`
    e sem espaço nas pontas, com cenário na spec viva ("Secret com quebra de linha é
    rejeitado sem ecoar o valor").
  - O secret também não vai num header cru: segue codificado no Basic ou no corpo do
    formulário do pedido de token.
  - O `access_token` emitido é conferido nos dois apps, em `0x21`–`0x7E`
    (`apps/api/.../OAuth/McpOAuthTokenClient.cs:177`,
    `apps/workers/.../Mcp/OAuth/McpOAuthTokenClient.cs:153`; spec
    `mcp-oauth-client-credentials`).
  - **A lacuna de escrita é só o `BearerToken`.**
- **V2. Nenhum caminho de linha salva reconfere o valor da credencial.**
  - No `apps/api`, `McpConnectionTester.TestAsync` e `ListToolsAsync` (`:32`, `:66`)
    reconferem só o *nome* do header (`RejectedCustomHeaderMessage`, `:163`). Esse é o
    ponto único por onde passam o re-teste, a descoberta de tools e o vínculo de agente:
    o 502 do vínculo põe a mensagem no `detail`
    (`AgentMcpBindingEndpoints.cs:69`).
  - No `apps/workers`, `McpToolSetResolver` reconfere só o nome (`:87`) e decifra a
    credencial dentro do `try` (`:145`).
  - Uma credencial gravada antes desta change, ou por SQL direto, continua saindo crua.
- **V3. Onde o Bearer vira header.**
  - `apps/api`: `McpConnectionTester.BuildTransport`, `:198`.
  - `apps/workers`: `McpTransportFactory.BuildTransport`, `:112`.
  - Os dois montam `$"Bearer {credential}"` em `AdditionalHeaders`.
  - O `TryAddWithoutValidation` do SDK está registrado por decompilação no comentário de
    `McpAuthHeaderRules.IsAcceptedAsRequestHeader` (V2 da #160). A tarefa 1.1 reconfere
    o `CopyAdditionalHeaders` do `ModelContextProtocol.Core` 2.0.0 resolvido.
- **V4. Onde a validação de escrita para.** Em
  `McpServerEndpoints.ValidateAuthentication`, `if (authType !=
  McpServerAuthType.CustomHeader) return;` (`:293`): o `BearerToken` sai antes de
  `ValidateTokenValue`. A mesma função atende o cadastro, a atualização e o teste não
  salvo, então corrigir ali cobre as três rotas.
- **V5. O frontend já mostra o erro no campo.** `fieldErrorsFrom`
  (`McpServerCreatePage.tsx:12`, `McpServerEditPage.tsx:15`) mapeia qualquer chave de
  `errors` do 400 para o campo. O caminho está preso por teste só para o `CustomHeader`
  (`McpServerEditPage.test.tsx:291`), e o campo da credencial do Bearer usa a mesma chave
  `credential`.

## Goals / Non-Goals

**Goals:**
- Credencial `BearerToken` inválida recusada com 400 nas três rotas de escrita, pela regra
  e com as mensagens do `CustomHeader`.
- Nenhuma credencial `BearerToken` ou `CustomHeader` com caractere fora de `0x20`–`0x7E`
  sai numa requisição, qualquer que seja a data em que foi gravada.
- O valor da credencial não aparece em resposta nem em log, em nenhum dos caminhos novos.

**Non-Goals:**
- O tipo `OAuthClientCredentials` (V1).
- Extrair as regras para reuso (#341).
- Migrar ou limpar linhas salvas: a credencial está cifrada, e não dá para consultá-la por
  SQL.
- Mudar a tela.
- Qualquer passo de versão.

## Decisions

### D1. Escrita: a mesma regra do `CustomHeader`, inteira, para o `BearerToken`

`ValidateAuthentication` passa a chamar `McpAuthHeaderRules.ValidateTokenValue` também
para o `BearerToken`, com a credencial não vazia. A regra recusa caractere fora de
`0x20`–`0x7E` e espaço nas pontas, com as duas mensagens que já existem. Credencial em
branco continua significando "manter a atual" na atualização, e continua sem validação.

**Por que incluir o espaço nas pontas**, que não injeta header:
- é uma regra só para credencial que vai em header, já escrita, testada e com as
  mensagens que a tela já mostra;
- no Bearer, espaço na ponta é quase sempre erro de colar;
- uma regra pela metade deixaria dois comportamentos para a #341 extrair.

**Decidido pelo dono em 06/12/2026: a regra inteira, uma regra só.** A alternativa,
recusar só o conjunto de caracteres, quebraria menos clientes ao custo de duas regras.

**A recusa não perde nenhum token válido.** O valor de `Authorization` é
`auth-scheme [ 1*SP ( token68 / #auth-param ) ]`, e
`token68 = 1*( ALPHA / DIGIT / "-" / "." / "_" / "~" / "+" / "/" ) *"="` (RFC 9110,
§11.4 e §11.2, conferido no texto da RFC em 06/12/2026). Um token68 não tem espaço nem
caractere fora de `0x21`–`0x7E`, então nenhum deles cai na regra: nem no conjunto, nem nas
pontas. A regra continua **mais larga** que o token68, porque aceita `!`, `#` e espaço no
meio, por exemplo. Isso é deliberado: a mesma regra do `CustomHeader`, cujo valor não é
token68, e a recusa existe para fechar a injeção, não para validar a gramática do token.

### D2. Linha salva: reconferir no uso, só o conjunto de caracteres, nos dois apps

A escrita nova não alcança a linha antiga. Sem a reconferência, o defeito da #167 continua
em produção para qualquer servidor salvo antes do deploy.

Na linha salva **só o conjunto de caracteres** é reconferido, nunca o espaço nas pontas.
Espaço na ponta não injeta nada, e recusá-lo derrubaria no dia do deploy um servidor que
funciona hoje.

**Alternativas recusadas:**
- **Uma varredura de migração:** a credencial está cifrada com a chave do app, então
  precisaria de um job no app, e ainda assim só adiantaria o que a reconferência no uso
  já faz.
- **Não reconferir (o escopo literal da #167):** a correção só valeria para quem
  cadastrasse de novo.

A regra de caractere é isolada em `McpAuthHeaderRules`, e `ValidateTokenValue` passa a
usá-la, para não haver duas definições do conjunto no `apps/api`. No `apps/workers` ela é
replicada, pelo mesmo idioma do `IsAcceptedAsRequestHeader` replicado
(`McpToolSetResolver.cs:243`), por causa do isolamento entre apps. A extração é assunto da
#341.

### D3. `apps/api`: no `McpConnectionTester`, motivo próprio `SavedCredentialInvalid`

A checagem entra ao lado de `RejectedCustomHeaderMessage`, antes de montar o transporte,
em `TestAsync` e `ListToolsAsync`. São o ponto único dos três caminhos de linha salva
(V2). Ela vale para `BearerToken` e `CustomHeader` com a credencial decifrada não nula.

- **Motivo novo `SavedCredentialInvalid`** em `McpConnectionTestFailureReason` (decisão
  do dono, 06/12/2026), no espírito do `CredentialDecryptionFailed`: causa local, distinta
  de `CredentialRejected`, que é a recusa reportada pelo servidor. O sistema sabe o que
  houve, e o operador tem uma ação certa (informar a credencial de novo).
  - `Unknown` afirmaria menos do que o sistema sabe (convenção 13) e deixaria o grupo 11
    da homologação dependendo de o operador adivinhar o que fazer.
  - O precedente do nome de header (V10 da #160) usou `Unknown` para não abrir contrato
    novo com o frontend. Aqui o contrato novo é assumido, com o frontend na mesma change
    (D5) e um teste de acordo que não existia (D12).
  - O nome de header recusado continua `Unknown`: fora do escopo.
- **Mensagem fixa**, sem o valor: *"A credencial salva para este servidor tem um caractere
  que não pode ser enviado numa requisição. Edite o servidor e informe a credencial de
  novo. Nenhuma requisição foi feita."* É ela que chega ao operador, sempre com o motivo
  `SavedCredentialInvalid` no re-teste e na descoberta de tools, e pelo `detail` do 502 do
  vínculo de agente (D11).
- **Um evento de log por recusa** (D10): `McpServerSavedCredentialRejected`, `Warning`,
  pelo idioma `[LoggerMessage]` com `EventId`/`EventName` que o `apps/api` já usa
  (`UpdateMcpServerCommandHandler.cs`, eventos 3240 e 3241; o próximo livre na faixa é
  3242). Campos: id do servidor, tipo de autenticação e o motivo
  (`SavedCredentialInvalid`, o mesmo nome do enum). Nunca o valor nem o nome do servidor: o nome é texto livre do
  operador e não precisa ir para o log para a homologação achar a linha.
- O teste não salvo também passa por ali, mas chega com a entrada já validada (D1), então
  a checagem não muda nada para ele.

### D4. `apps/workers`: no `McpToolSetResolver`, logo depois de decifrar

A checagem fica dentro do `try`, logo depois do `Decrypt` (`:145`) e antes de
`BuildTransport`.

- Credencial inválida → o evento `McpServerSavedCredentialRejected` (D10), `Warning`,
  com **só o servidor e o motivo**: id do servidor, tipo de autenticação e
  `SavedCredentialInvalid`, **sem o valor e sem exceção**. O `apps/workers` não tem o enum
  da API: o motivo vai como o mesmo texto, para a busca da homologação ser uma só. Depois, `continue`. O servidor sai do
  conjunto e a resolução segue para os demais, e a execução do agente segue com o que
  sobrou (convenção 4).
  - **O `[LoggerMessage]` deste evento é o primeiro uso desse idioma no `apps/workers`**
    (hoje o app só usa `LogWarning` direto). O motivo: o `EventName` fixo é a chave que a
    homologação procura nos logs dos dois apps (D10), e o texto livre de uma mensagem não
    é contrato.
  - O nome do evento é o mesmo nos dois apps, para uma busca só. O `EventId` é de cada
    app, sem colisão com os já usados.
- Ela **não lança**: um `throw` cairia no `catch`, que classificaria a exceção, e é
  exatamente o desvio que a convenção 4 descreve.
- Fica depois do `Decrypt` porque antes não há valor a conferir. A falha do próprio
  `Decrypt` continua no `catch`, como hoje.
- Vale só para `BearerToken` e `CustomHeader`. O OAuth monta outro transporte, e o secret
  não vai em header (V1).

### D5. `apps/frontend`: o motivo novo no resultado do teste, e o teste do 400

- **O motivo novo:**
  - `SavedCredentialInvalid` entra na união `McpConnectionTestFailureReason`
    (`types/mcpServer.ts`) e no `Record` exaustivo `failureExplanations`
    (`ConnectionTestResultAlert.tsx`).
  - A orientação é *"A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo."* (texto do dono, 06/12/2026). O motivo aparece como rótulo
    técnico e a `message` da API como detalhe secundário, como nos demais.
  - Vale no "Testar conexão" do detalhe (re-teste). O teste do formulário nunca devolve
    esse motivo, porque a entrada já foi validada (D1).
  - A descoberta de tools (catálogo do detalhe e linha do servidor na aba do agente) e o
    erro do vínculo continuam mostrando a `message`/`detail` da API, que é o texto fixo
    com a ação. Isso segue o requisito "Orientação dos motivos de destino, redirect e
    resposta inesperada", e essas telas não mudam.
- **Sem protótipo novo:** é uma frase num componente existente, na mesma forma das 14
  que já estão lá, com o texto dado pelo dono. A conferência visual fica para a
  homologação (convenção 14; `tasks.md`, 11.4).
- **O 400 do Bearer:** não muda produção (V5). Um teste novo em `McpServerEditPage.test.tsx`
  prende o caminho até o campo, ao lado do caso do `CustomHeader`.

### D6. Specs

- `mcp-server-catalog`:
  - **RENAMED** "Validação do valor do token do header customizado" para "Validação do
    valor da credencial enviada em header";
  - **MODIFIED** o mesmo requisito, com o Bearer e os cenários novos;
  - **MODIFIED** "Envio da credencial conforme o tipo de autenticação nas conexões de
    apps/api", com o parágrafo da linha salva.
- `mcp-tool-execution`: **MODIFIED** "Autenticação da conexão MCP na execução", com a
  exclusão do servidor.
- `mcp-server-catalog-ui`: **ADDED** "Orientação do motivo de credencial salva inválida"
  e "Lista de motivos do frontend igual à da API" (D5, D12).

### D7. Relação com a #341 e a #340

A #341 extrai as regras **como ficam depois desta change**: o `ValidateTokenValue` valendo
para os dois tipos de header e a regra de caractere isolada. As Ferramentas herdam a regra
corrigida. Depois do merge, a #341 é avisada com o commit (pós-merge, fora do PR).

### D8. Deploy e contrato

- Sem migração, sem configuração nova, deploy em qualquer ordem: cada app protege o
  próprio caminho. Um frontend mais velho que a API mostra o texto neutro para o motivo
  novo, nunca a orientação de outro motivo (`ConnectionTestResultAlert.tsx`,
  `NEUTRAL_FAILURE`).
- **BREAKING** no contrato: um cliente da API que grava Bearer com caractere de controle,
  não ASCII ou espaço nas pontas passa de 201/200 para 400. Isso vai no `CHANGELOG.md`,
  em `[Unreleased]`.

### D10. Como a homologação sabe se existe credencial salva que reprova

A credencial está cifrada com a chave do app, então **nenhuma consulta SQL responde**.
Também não existe métrica de servidor excluído: as métricas de execução
(`ExecutionMetrics`) só registram a fase de falha da **task**
(`ExecutionMetricsValues.FailurePhase.ToolResolution`), e um servidor excluído não falha a
task (convenção 4).

O que existe hoje e cobre parte da resposta:
- **o re-teste por servidor**: `POST /mcp-servers/{id}/test` ("Testar conexão" no
  detalhe) passa por `McpConnectionTester.TestAsync`, onde a reconferência entra (D3).
  Para um servidor salvo, ele responde deterministicamente se a credencial reprova, sem
  depender de um agente executar;
- **o padrão de aviso por servidor excluído no `apps/workers`**
  (`McpToolSetResolver.cs:72`, `:89`, `:103`, `:118`): um `LogWarning` por servidor, com
  id e nome. Ele só aparece quando um agente vinculado executa, então sozinho não responde
  "existe alguma?".

O que esta change acrescenta:
1. **O evento `McpServerSavedCredentialRejected`** nos dois apps (D3, D4), uma linha por
   recusa, sem o valor: a busca pelo nome do evento nos logs do `api` e do `workers`
   lista os servidores reprovados que foram usados.
2. **O item de conferência na homologação** (`tasks.md`, grupo 11, em
   `rascunhos/HOMOLOGACAO-167.md`):
   - listar os servidores `BearerToken` e `CustomHeader` (`GET /mcp-servers`, campo
     `authType`);
   - rodar o "Testar conexão" de cada um e registrar quais devolvem a mensagem fixa;
   - buscar `McpServerSavedCredentialRejected` nos logs dos dois apps desde o deploy;
   - conferir que o "Testar conexão" de um servidor reprovado mostra o motivo
     `SavedCredentialInvalid` com a orientação do D5, que diz ao operador o que fazer.
   - Servidor reprovado: o operador edita e informa a credencial de novo.

**Recusado:** uma varredura no boot que decifre todas as credenciais e avise. A
convenção 8 é para derrubar o boot, e aqui não se deve derrubar nada. Um aviso só de boot
seria um idioma novo para um caso que o re-teste da homologação já responde.

Limitação registrada: os logs de produção ainda saem sem horário (#243). A busca pelo
nome do evento funciona assim mesmo; "desde o deploy" depende do corte da coleta de logs.

### D11. O 502 do vínculo não ganha campo novo

Hoje o 502 de `PUT /agents/{id}/mcp-servers` (`AgentMcpBindingEndpoints.cs:66-70`) traz o
motivo só como texto: `title` com o id do servidor e `detail` com a `message`. O
`McpServerHandshakeFailure` carrega o `Reason`, mas ele não vai para a resposta.

**Continua assim.** O motivo novo chega ao operador pelo `detail`, que é a mensagem fixa
com a ação, e a aba do agente o mostra (`AgentToolsTab.tsx:121-124`).

Uma extensão `failureReason` foi proposta e **retirada por decisão do dono
(06/12/2026)**:
- nenhuma tela a leria, então ela nasceria sem consumidor, com um guarda mantendo-a viva
  (convenção 25, caso #83);
- sem ela o 502 mantém um formato só, o de hoje.

**O campo nasce na change que tiver uma tela que o leia.**

### D12. Teste de acordo do enum entre `apps/api` e `apps/frontend` (convenção 12)

O enum atravessa o fio do `apps/api` para o `apps/frontend` como string
(`JsonStringEnumConverter<McpConnectionTestFailureReason>`). O `apps/workers` não o usa.

**Não existe hoje teste de acordo entre as duas listas.** A união do frontend é uma
cópia à mão, com um comentário que aponta as linhas do arquivo da API
(`mcpServer.ts:69`). Um motivo acrescentado só na API cai no texto neutro da tela, e
nenhum teste percebe.

Esta change cria o teste no `apps/api`, no idioma do `EdgeSpaceListAgreementTests` de
`libs/OutboundDestinations.Tests`, que lê o arquivo real do frontend:
- serializa cada membro do enum com as opções JSON da API e lê o **texto** produzido;
- extrai a união de `types/mcpServer.ts` e as chaves de `failureExplanations` de
  `ConnectionTestResultAlert.tsx`;
- afirma que os três conjuntos são iguais.

Ele vale para todos os membros, os existentes inclusive, e por isso é reconferido contra
a árvore antes de entrar (tarefa 1.1).

### D9. A #167 já é pública

A issue foi aberta antes da exceção de segurança da convenção 23 e traz a reprodução. Esta
change não acrescenta detalhe: o PR descreve a regra, não o passo a passo.

## Estrutura de pastas proposta

```
apps/api/
  src/Buteco.Api/McpServers/
    Endpoints/McpServerEndpoints.cs                       (D1: Bearer passa pela regra)
    Validation/McpAuthHeaderRules.cs                      (D2: regra de caractere isolada)
    Connectivity/McpConnectionTester.cs                   (D3: reconferência da linha salva)
  tests/Buteco.Api.Tests/                                 (testes de MCP ficam na raiz)
    McpAuthHeaderValidationTests.cs                       (casos do Bearer e unitário da regra isolada)
    McpServerSavedCredentialRecheckTests.cs               (novo: re-teste, tools, vínculo;
                                                           arranjo de McpServerCustomHeaderConnectionTests)
    McpFailureReasonWireAgreementTests.cs                 (novo: acordo do enum com o frontend, D12)
    McpSavedCredentialRawSocketTests.cs                   (novo: a injeção contra um socket real, G2)
  src/Buteco.Api/McpServers/Connectivity/McpConnectionTestFailureReason.cs  (D3: motivo novo)
apps/workers/
  src/Buteco.Workers/Mcp/McpToolSetResolver.cs            (D4)
  tests/Buteco.Workers.Tests/Mcp/McpToolSetResolverTests.cs  (casos novos)
  tests/Buteco.Workers.Tests/Mcp/McpToolExecutionEndToEndTests.cs  (a execução termina sem o servidor)
apps/frontend/
  src/features/mcp-servers/types/mcpServer.ts                (D5: motivo na união)
  src/features/mcp-servers/components/ConnectionTestResultAlert.tsx  (D5: orientação)
  src/features/mcp-servers/components/ConnectionTestResultAlert.test.tsx
  src/features/mcp-servers/pages/McpServerDetailPage.test.tsx  (re-teste com o motivo)
  src/features/mcp-servers/pages/McpServerEditPage.test.tsx  (D5: 400 do Bearer)
openspec/changes/mcp-credencial-valor-validado/           (esta change)
CHANGELOG.md, 01-ARQUITETURA_E_CONVENCOES.md, 02-HISTORICO_E_STATUS.md
```

Nada vai para `libs/`: a regra replicada são poucas linhas, e a extração é da #341.

O arquivo de teste novo é proposta. Os testes de MCP do `apps/api` ficam na raiz do
projeto de teste (`McpAuthHeaderValidationTests.cs`, `McpServerCustomHeaderConnectionTests.cs`),
e os do `apps/workers` em `Mcp/` (`McpToolSetResolverTests.cs`).

## Risks / Trade-offs

- **[Cliente da API que hoje grava Bearer com espaço nas pontas passa a receber 400]** →
  decisão D1, registrada como BREAKING no `CHANGELOG.md`. Contraparte: cenário "Credencial
  Bearer com espaço nas pontas é rejeitada", e o par "Credencial Bearer válida continua
  aceita", que impede a regra de recusar demais.
- **[Servidor em produção com credencial salva inválida some do agente no deploy]** → é o
  efeito pretendido, porque hoje ele injeta header. Não dá para medir antes: a credencial
  está cifrada. Contraparte: o aviso no log do `apps/workers` e a mensagem fixa no
  re-teste, que diz o que fazer. Cenários "Servidor com credencial salva inválida sai do
  conjunto sem requisição" e "Credencial Bearer salva com quebra de linha não sai na
  requisição".
- **[A reconferência posta fora do lugar certo]**: checagem depois de montar o transporte,
  ou que lance e caia no `catch` (convenção 4). Contraparte: os cenários afirmam que
  **nenhuma requisição chega** ao servidor falso, o que só passa com a checagem antes do
  transporte; e os guardas G4 e G5.
- **[O valor vazar na resposta ou no log pelos caminhos novos]**. Contraparte: sentinela na
  credencial, e asserção sobre o texto bruto da resposta e sobre todas as linhas de log
  capturadas (cenários de linha salva; G6).
- **[A homologação não ter como saber se existe credencial salva que reprova]** (D10). A
  credencial está cifrada, e nenhuma consulta responde. Contraparte: o evento
  `McpServerSavedCredentialRejected` nos dois apps, com cenários que afirmam o evento com
  id, tipo e motivo e sem a sentinela; e o item de conferência na homologação
  (grupo 11 do `tasks.md`).
- **[A linha salva com espaço na ponta deixar de conectar]** (D2). Contraparte: cenário
  "Credencial Bearer salva com espaço na ponta não é recusada"; guarda G3.
- **[Teste de escrita verde sem provar a injeção]** (convenção 11). O cenário de linha
  salva usa um servidor falso que registra os **headers brutos recebidos**. Com a correção
  revertida, a demonstração do G2 precisa mostrar a linha `X-Injetado` chegando. Só assim
  o teste prova o defeito, e não uma suposição sobre ele.

## Demonstração de que cada guarda reprova (convenção 15)

| guarda | defeito reintroduzido | onde precisa reprovar |
|---|---|---|
| G1 escrita Bearer | `ValidateAuthentication` volta a sair antes da regra para o Bearer | os cenários de escrita do Bearer recebem 201/200 |
| G2 linha salva no `apps/api` | sem a checagem no `McpConnectionTester` | o servidor falso recebe a requisição com a linha `X-Injetado` |
| G3 espaço não reconferido | a reconferência usa `ValidateTokenValue` inteiro | o Bearer salvo com `abc ` é recusado |
| G4 linha salva no `apps/workers` | sem a checagem no resolvedor | o servidor falso recebe requisição e as tools entram no conjunto |
| G5 não lança | a checagem do `apps/workers` lança em vez de `continue` | o log traz a exceção, ou o teste "nenhuma linha contém a credencial" reprova |
| G6 sem valor no log | o aviso do `apps/workers` com o valor | a sentinela aparece numa linha capturada |
| G8 evento sem valor no `apps/api` | o evento do `McpConnectionTester` com o valor | a sentinela aparece na linha capturada do `apps/api` |
| G9 acordo do enum | o motivo novo só na API, sem a união e o `Record` do frontend | `McpFailureReasonWireAgreementTests` |
| G10 motivo próprio | a reconferência devolvendo `Unknown` | os cenários de linha salva no `apps/api` |
| G11 orientação na tela | sem a entrada do motivo no `Record` (cai no texto neutro) | `ConnectionTestResultAlert.test` do motivo novo |
| G7 campo no frontend | `fieldErrorsFrom` deixando de mapear `credential` | o teste novo do Bearer reprova |

## Migration Plan

1. `apps/api`, `apps/workers` e `apps/frontend` na mesma change. Sem migração.
2. Deploy em qualquer ordem (D8).
3. Pós-merge, fora do PR: avisar a #341 com o commit do merge (D7).

Reverter é reverter o commit: nenhum dado muda de forma.

## Divergências da implementação (convenção 9)

1. **O id do servidor chega ao tester pelo `McpAuthConfiguration`.** O D3 põe o evento
   `McpServerSavedCredentialRejected` no `McpConnectionTester`, que não conhecia o id.
   - O record ganhou `Guid? McpServerId = null`, preenchido pelo `FromSaved` e nulo no
     teste não salvo.
   - A alternativa, logar nos três handlers, espalharia o evento por três lugares e
     desfaria o "ponto único" do D3.
   - O tester ganhou um `ILogger<McpConnectionTester>` no construtor, e o
     `McpConnectionTesterDnsTests` passa um `NullLogger`.
2. **`EventId` 5100 no `apps/workers`.** O app não tinha nenhum `[LoggerMessage]`, então não
   havia faixa. Ficou 5100, longe dos 3240–3242 do `apps/api`. O nome do evento é o mesmo
   nos dois apps (D4).
3. **O teste de acordo tira os comentários de linha antes de casar.** A primeira versão
   casava a união até o primeiro `;`, e o `;` do comentário `#167; change`, posto junto do
   motivo novo, escondeu dez membros. A falha apontava o defeito do teste, não do frontend.
   Agora `WithoutLineComments` remove as linhas `//` antes das duas extrações.
4. **A prova contra o socket real ficou num arquivo próprio**
   (`McpSavedCredentialRawSocketTests.cs`), e não no `McpServerSavedCredentialRecheckTests`.
   O fixture deste troca o handler primário por um falso em memória, que não mostra a
   injeção (`tasks.md`, 4.5).
5. **O `scripts/selecionar-testes.py` ganhou o acréscimo A4.** O guarda G4 dos testes do
   script exige uma regra para todo teste que lê arquivo de outro app, e o
   `McpFailureReasonWireAgreementTests` lê dois arquivos do frontend. Uma mudança em
   `types/mcpServer.ts` ou em `components/ConnectionTestResultAlert.tsx` de `mcp-servers`
   passa a rodar o teste filtrado, como a A3 faz com o `urlChanged.ts`. A tabela de
   `docs/development.md` ganhou a linha.

## Open Questions

Nenhuma. A única (D1, espaço nas pontas no Bearer) foi decidida pelo dono em 06/12/2026:
regra inteira.

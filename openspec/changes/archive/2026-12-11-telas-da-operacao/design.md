## Context

Fatia 7 da #340. O `apps/api` já tem, na `main` (`a53465b`), tudo o que as telas da operação consomem:

| rota | papéis | o que a tela usa |
|---|---|---|
| `GET /http-tools/{id}/operations` e `/{operationId}` | A O L | a operação; o secreto volta com `secret: true` e `fixedValue: null`; limites nulos = "vale o da Ferramenta"; `body` como gravado (coluna `json`, ordem preservada) |
| `POST /http-tools/{id}/operations`, `PUT /{operationId}`, `DELETE /{operationId}` | A O | erros em `method`, `path`, `functionName`, `functionDescription`, `timeoutSeconds`, `responseMaxCharacters`, `parameters[i].<campo>`, `body`; `409` com `title` ("Esta Ferramenta já tem uma função com este nome." / "…o mesmo verbo e o mesmo path."); `400` em `functionName` do renomeio que colide, com os agentes e a Ferramenta de cada colisão |
| `POST /http-tools/{id}/operations/preview` | A O | o rascunho, com a validação do cadastro e o secreto sem valor aceito; `function` (saída da lib) e `request` (verbo, URL juntada, fixos com `********`, limites efetivos) |
| `GET /http-tools/{id}/operations/{operationId}/preview` | A O L | a prévia da salva (não usada nesta change; ver D9) |
| `POST /http-tools/{id}/operations/test` e `/{operationId}/test` | A O | `{operation, arguments, confirmSideEffects}`, nada mais; `400` em `operation.*`, em `confirmSideEffects` e em campo desconhecido; `200` com `outcome`, `request`, `response`, `modelText`, `problems`, `message` |
| `GET /agents` | A O L | `httpTools: [{id, operationIds}]` (opcional no tipo do frontend, #347) |

A #347 deixou em `features/http-tools/` o cliente (`httpToolsApi.ts`, com a cópia própria do `request<T>` e do
`ApiError`), os hooks, o `HttpToolDetailPage` sem espaço para os endpoints, o `secretOperations.ts`, o
`TokenTestResultAlert` (molde do resultado e do acordo) e o `HttpToolOperationSummary` (só `id` e
`parameters[].secret`). As convenções de tela do dono estão em `docs/conventions.md` ("Ações, botões e listas das
telas de cadastro").

**O princípio do dono:** a tela não recalcula o que a API faz. A prévia, o teste e as validações são da API; a tela
antecipa só o trivial, e o erro que vale é o da API, no campo certo (R7).

## Goals / Non-Goals

**Goals:**
- tabela de endpoints no detalhe, editor (criar, editar), exclusão, modais "O que o agente vê" e "Testar", pelo
  protótipo aprovado e pelas convenções de tela da #347;
- o segredo gravado nunca exibido; a ordem do body preservada da tela até a prévia;
- o renomeio que colide mostrando os agentes; os erros da API no campo;
- o acordo dos desfechos do teste com a API (A7);
- o segredo gravado mantido ao salvar sem tocar no campo, provado na API pelo fixture que a tela envia (A8).

**Non-Goals:**
- "Importar de OpenAPI" (fase 2), nem como botão desabilitado;
- a aba Ferramentas do agente (#349);
- qualquer mudança de comportamento no `apps/api`, no `apps/workers` ou em `libs/`;
- mostrar, por operação, se a execução a está recusando (D8).

## Decisions

### D1. O editor é página, não modal

Rotas `/http-tools/:id/operations/new` e `/http-tools/:id/operations/:operationId/edit`, na guarda de Admin e
Operador (`ADMIN_E_OPERADOR`), como as rotas de escrita das operações no `apps/api`. O protótipo tem cabeçalho com
ações à direita e formulário com ações no fim, que é o desenho de página da #347; um formulário com cinco seções, uma
tabela editável e uma árvore não cabe num modal sem rolagem dupla. A volta é o detalhe da Ferramenta, nas duas
(`frontend-visual-patterns`: a edição volta ao registro; o endpoint é parte da Ferramenta).

*Alternativa:* modal sobre o detalhe. Recusada pelo tamanho e porque os modais "O que o agente vê" e "Testar" abrem
do editor (modal sobre modal).

### D2. "Excluir" mora no cabeçalho da edição

A exclusão é ação de detalhe do endpoint, e o editor é o único lugar com o endpoint aberto: vai no cabeçalho, à
direita, depois de "O que o agente vê" e "Testar", com contorno vermelho e modal, como "Desativar" no detalhe da
Ferramenta. Assim a tabela não tem coluna de ações, e o cenário da #347 "nenhum botão, link ou texto do detalhe
contém Excluir" continua verdadeiro sem exceção. Depois do `204`, a tela volta ao detalhe da Ferramenta.

*Alternativa:* ícone de lixeira na linha. Recusada: botão sem texto contraria "o botão diz a ação" e quebraria a
asserção negativa do detalhe.

### D3. JSON com a ordem das chaves preservada

O `JSON.parse` do navegador **reordena as chaves que parecem índice de array** (`"10"`, `"2"` vão para a frente, em
ordem numérica). O nome de propriedade do body segue `^[A-Za-z0-9_.-]{1,64}$`, então `"10"` é válido, e a ordem é a
que o modelo vê (#343, coluna `json`). Com `response.json()`, a tela mostraria e reenviaria a ordem errada sem
ninguém ver.

Por isso, nas três leituras em que a ordem importa (o `body` da operação, o `function` da prévia e o `body` da
requisição enviada no teste, quando for JSON), o cliente das operações lê a resposta como texto e a converte por um
parser próprio, pequeno e testado (`utils/orderedJson.ts`), para uma árvore com as propriedades em lista
(`{ kind: 'object', entries: [[chave, valor], …] }`). A escrita do body e do rascunho é serializada da mesma árvore,
sem passar por objeto JS. O resto da resposta (os campos fixos do contrato) pode vir do mesmo parse, convertido.

*Alternativas:* `Map` via reviver (o reviver recebe o objeto já reordenado); dependência de parser (dependência nova
para ~100 linhas, que a regra da casa pede para justificar); ignorar nomes numéricos (é exatamente o defeito que a
#343 trocou o `jsonb` pelo `json` para evitar).

### D4. A árvore do body é o modelo, e o JSON Schema é a saída

O estado do editor é uma lista de campos com filhos (`BodyField { id, name, kind, required, description, enum[],
minimum, maxLength, children[] }`, `kind` em `string | integer | number | boolean | enum | object | array-object |
array-string`). A conversão árvore → JSON Schema e JSON Schema → árvore são funções puras (`utils/bodySchema.ts`):
`enum` vira `{"type":"string","enum":[…]}`, `array-object` vira `{"type":"array","items":{"type":"object",…}}`,
`required` sai na ordem dos campos. Um schema que a tela não sabe representar (gravado por outro cliente, fora do
subconjunto da tela) **não é reescrito em silêncio**: a seção mostra "Este body tem uma forma que o editor não
representa. Edite pela API." e o editor envia o body como foi lido. É o mesmo subconjunto da API, então isso só
acontece se a API mudar antes da tela.

A tela não confere as regras do subconjunto (níveis, 100 propriedades, nome): é a API, com o `400` em `body` mostrado
no alto da seção.

### D5. Parâmetros e o segredo gravado

Confirmado no `PUT` da #343 (`UpdateHttpToolOperationCommandHandler`, `HttpToolOperationParameters.KeptEncryptedValue`,
`HttpToolOperationRules`): um parâmetro `Fixed` com `secret: true` e `fixedValue` nulo **ou vazio** (`IsNullOrEmpty`)
mantém o valor cifrado do parâmetro gravado com o mesmo `location` e o mesmo `name`, se ele também era fixo e
secreto; sem esse par, `400` em `parameters[i].fixedValue` ("Informe o valor secreto.") e nada é gravado. Com valor, a
API cifra o novo. Não existe "secreto sem valor": descartar é mandar a linha como `Model`, como fixo não secreto com
valor em claro, ou não mandá-la; o `ToEntity` dessas formas não carrega o cifrado antigo. O gravado nunca é decifrado
na edição nem devolvido (`fixedValue: null`). Ou seja, a API já expressa "manter", e o `apps/api` não muda. Como a API
aceita também `""` como "manter", só a tela pode impedir o vazio: o G114 reprova no teste da tela, não na API.

Linha da tabela: `ParameterRow { key, name, location, type, source, required, description, fixedValue, secret,
saved }`, em que `saved` é `{ name, location }` da linha lida da API com `secret: true` (nulo nas outras e nas novas).
A linha **mantém** quando `saved` existe, `source` é `Fixed`, `secret` é verdadeiro, o campo está vazio e `name` e
`location` são os gravados; **descarta** quando `saved` existe e a linha foi removida, virou `Model` ou teve
"Secreto" desmarcado. Remarcar antes de salvar volta a manter. A serialização:

| linha | enviado |
|---|---|
| Modelo | `name, location, type, source: Model, required, description` |
| Fixo não secreto | `name, location, type, source: Fixed, fixedValue` |
| Fixo secreto, mantém (campo vazio, mesmo nome e lugar) | `…, source: Fixed, secret: true`, **sem a chave** `fixedValue` |
| Fixo secreto com valor digitado | `…, secret: true, fixedValue` |
| Fixo secreto gravado com nome ou lugar trocados e campo vazio | como "mantém"; a API responde `400` no `fixedValue` e a célula mostra |

Um secreto nunca sai com `fixedValue: ""`: o campo vazio, inclusive depois de digitar e apagar, é "sem a chave". O
campo é `type="password"`, sem botão de mostrar, com a nota "Gravado · digite para trocar" enquanto a linha mantém.

**Aviso de descarte.** Ao salvar, a página calcula as linhas que descartam (pela `key` estável da linha, não pela
posição) e, se houver alguma, abre o `DiscardSecretModal` antes do `PUT`: "Descartar valor secreto?", a lista
`nome (onde)`, "O valor gravado será apagado ao salvar e não volta.", e os botões "Voltar" (fecha, nada sai) e
"Descartar e salvar" (perigo, envia). A tela não valida mais nada localmente: se o `PUT` voltar `400` (por exemplo,
desmarcou "Secreto" e deixou o valor em claro vazio), nada foi descartado e o erro vai para a célula.

**Acordo do segredo mantido (A8).** O teste do editor "edita só a descrição e salva" compara o corpo do `PUT`, chave a
chave, com o fixture `apps/frontend/src/features/http-tools/test/operationPutSecretKept.json`. O
`HttpToolOperationSecretKeptWireAgreementTests` do `apps/api` lê esse mesmo arquivo: cria a operação com `api_key`
secreto (valor sentinela), faz o `PUT` com o fixture, confere `200` e a leitura com `secret: true` e
`fixedValue: null`, e roda `POST /http-tools/{id}/operations/{operationId}/test` com o mesmo corpo contra o
`RawHttpServer`, conferindo que o pedido que chegou leva a sentinela, e que ela não aparece em nenhuma resposta da API.
É o "continua valendo" provado pela rota de teste, sem ler o valor por API. Entra no seletor como **A8**, com
`LEITURAS_CRUZADAS`: o fixture, o handler da edição e o `HttpToolOperationParameters`.

Os erros `parameters[i].<campo>` vão à célula pela posição `i`, que é a posição na lista enviada (a tabela envia na
ordem em que mostra).

### D6. Erros: um mapeamento só

`utils/operationErrors.ts` converte o `ValidationProblemDetails` num mapa de campo do editor, com o prefixo
`operation.` removido (o teste), e devolve à parte as chaves sem campo, para o aviso do formulário. O `409` vai ao
aviso do formulário com o `title`, **sem** casar o texto do título com um campo: casar seria um segundo contrato de
texto entre os apps, e o `title` já nomeia o campo. O `400` do renomeio que colide chega em `functionName` e cai no
campo pelo mapeamento comum, com a mensagem da API (os agentes e as Ferramentas). O cliente barra só o vazio do path,
do nome e da descrição.

### D7. Prévia e teste sempre pelo rascunho

"O que o agente vê" usa sempre `POST …/operations/preview`, também na edição: é o rascunho que o operador quer ver
antes de salvar, e a rota aceita o secreto sem valor (mostra `********`). "Testar" pede a prévia primeiro e monta o
formulário de argumentos de `function.parameters` (o que o modelo veria), em vez de derivar da árvore do editor: é a
regra "a tela não recalcula". Os campos do formulário seguem a ordem da função; `array-string` é uma lista de textos;
`array-object` tem "+ item"; o resto vira um campo por tipo. A troca para "JSON" leva o que está no formulário, e a
volta para "Formulário" só acontece com JSON válido.

O teste na edição usa `/{operationId}/test`, para o segredo não redigitado valer o gravado (#346). A caixa de efeito
colateral é estado do modal, desmarcada a cada abertura; sem ela marcada num POST, PUT ou PATCH, "Executar" fica
desabilitado e a função de envio nem é chamada.

### D8. Os motivos que tiram uma função da execução

A #345 tira do conjunto, na execução, a função cuja linha salva reprova a reconferência (`FunctionNameInvalid`,
`MethodInvalid`, `PathInvalid`, `ParametersUnreadable`, `BodySchemaUnreadable`, `ReservedHeader`,
`SavedFixedValueInvalid`, `SecretUndecryptable`, `LimitsInvalid`), com o motivo só no log do worker. **A API não
expõe isso**, e nenhuma rota diz se uma operação está sendo recusada agora.

**Decisão:** a tela não mostra estado de execução por operação, nem afirma que uma função "está" no agente. O que ela
mostra:
- na prévia, a nota de que a função chega ao agente só com o vínculo, a Ferramenta ativa e o cadastro salvo aceito
  pela conferência da execução, e que a recusa fica no log do worker;
- a validação da API faz o resto: os motivos que dependem do cadastro (nome, verbo, path, header reservado, inclusive
  o `ReservedHeader` por troca posterior do header da autenticação, valor fixo inválido, limites) são as mesmas regras
  do cadastro, e reaparecem no campo ao prever, testar ou salvar o rascunho;
- o `SecretUndecryptable` e o `SavedFixedValueInvalid` não têm caminho até a tela (a prévia não decifra, e o
  `SavedConfigurationInvalid` do teste é da Ferramenta, não da operação): a tela não diz nada sobre eles além da nota
  da prévia, e quem os vê é o log do worker.

*Alternativas:* recalcular no cliente o `ReservedHeader` (o caso mais provável) comparando os headers com o
`authHeaderName` da Ferramenta — é a regra da API copiada para a tela, contra o princípio; ou pedir à API uma rota de
"saúde" da operação — mudança de API, fora do escopo; vira issue se a homologação mostrar que faz falta.

### D9. O Leitor vê a tabela, e só

A tabela é do detalhe, que abre para os três. O Leitor não tem editor (a guarda), e por isso não tem "O que o agente
vê" nem "Testar". A rota de prévia da salva (A O L) permitiria um modal de leitura para o Leitor; o protótipo não o
tem, e fica para quando alguém pedir.

### D10. Resultado do teste e acordo dos desfechos (A7)

`HttpToolOperationTestOutcome` vira uma união em `types/httpToolOperation.ts`, e o `Record<…, {title, note}>` mora em
`components/OperationTestResult.tsx`, no molde do `TokenTestResultAlert`: a lista própria, o texto neutro para o
desconhecido, nunca a nota de outro. O `HttpToolOperationTestOutcomeWireAgreementTests` do `apps/api` lê os dois
arquivos reais e compara com a serialização do enum (convenções 11 e 12), no molde do
`HttpToolFailureReasonWireAgreementTests`. Entra no seletor como **A7**, com `LEITURAS_CRUZADAS` e a tabela esperada
dos testes do seletor.

Os títulos e as notas dos onze desfechos estão na spec e são proposta para o dono aprovar. Duas frases foram escritas
com cuidado para não afirmar além do que a API garante: `DestinationBlocked` diz "nenhuma requisição saiu", e
`AuthenticationFailed` cobre os dois casos do `HttpToolOperationTester` (divergência achada na 1.1: a proposta dizia
só "antes da chamada"): a falha ao obter o token OAuth, sem `request`, e o 401 ou 403 da API quando há token OAuth,
com `request` e `response`. Com Bearer ou header customizado, o 401 é um 4xx entregue (`Delivered`).

### D11. Tabela de endpoints

`HttpToolOperationsCard`, abaixo do quadro de configuração e do card de agentes, com `SectionedCard`
(`frontend-visual-patterns`). Os agentes por operação vêm de `GET /agents`, já carregado pelo detalhe (`agentUsage`
ganha `agentsUsingOperation`). O tipo `HttpToolOperationSummary` da #347 é substituído pelo `HttpToolOperation`
completo; `secretOperations.ts` passa a ler o tipo novo sem mudar a regra, e o `HttpToolEditPage` continua com a
mesma consulta (mesma `queryKey`, agora compartilhada com o detalhe, invalidada nas escritas de operação).

### D12. Textos

Todos os textos novos estão na spec. Os que vêm do protótipo ou da issue: "Novo endpoint", "O que o agente vê",
"Testar", "Gravado · digite para trocar", "diga do que trata e do que não trata", "Incluir na descrição: pedir
confirmação ao contato antes de chamar" / "o modelo pode ignorar; não é uma trava", "Entendo que esta chamada cria
ou altera dados de verdade", "Requisição enviada", "Resposta da API", "O que volta para o modelo", "Fica na
ferramenta", "Confirmar com o contato". Os demais foram escritos aqui, no tom da #347, e entram na aprovação da
proposta.

### Árvore de pastas

```
apps/frontend/src/
  app/routes.tsx                                  (+ operations/new, operations/:operationId/edit)
  app/RequirePapel.test.tsx, forbiddenPages.test.tsx   (+ as rotas novas)
  features/http-tools/
    types/httpTool.ts                             (− HttpToolOperationSummary)
    types/httpToolOperation.ts                    (nova: operação, parâmetro, entrada, prévia, pedido e resultado
                                                   do teste, HttpToolOperationTestOutcome)
    api/httpToolsApi.ts           + .test.ts      (+ request de texto para o JSON ordenado)
    api/httpToolOperationsApi.ts  + .test.ts      (listar, obter, criar, editar, excluir, prévia, teste)
    api/useHttpToolOperations.ts  + .test.ts
    utils/orderedJson.ts          + .test.ts      (D3)
    utils/bodySchema.ts           + .test.ts      (D4)
    utils/operationParameters.ts  + .test.ts      (D5)
    utils/operationErrors.ts      + .test.ts      (D6)
    utils/pathVariables.ts        + .test.ts      (as etiquetas das variáveis do path)
    utils/previewSummary.ts       + .test.ts      (o resumo da prévia)
    utils/agentUsage.ts           + .test.ts      (+ agentsUsingOperation)
    utils/secretOperations.ts     + .test.ts      (tipo novo, mesma regra)
    components/HttpToolOperationsCard.tsx + .test.tsx   (D11)
    components/OperationForm.tsx  + .test.tsx     (as cinco seções, as ações)
    components/ParametersTable.tsx + .test.tsx
    components/BodyTreeEditor.tsx + .test.tsx
    components/AgentViewModal.tsx + .test.tsx     ("O que o agente vê")
    components/OperationTestModal.tsx + .test.tsx ("Testar": argumentos, caixa, envio)
    components/ArgumentsForm.tsx  + .test.tsx
    components/OperationTestResult.tsx + .test.tsx   (D10, o Record dos desfechos)
    components/DeleteOperationModal.tsx + .test.tsx
    components/DiscardSecretModal.tsx + .test.tsx   (D5, aviso de descarte)
    pages/HttpToolDetailPage.tsx  + .test.tsx     (+ o card de endpoints)
    pages/HttpToolOperationCreatePage.tsx + .test.tsx
    pages/HttpToolOperationEditPage.tsx   + .test.tsx
    test/fixtures.tsx                             (+ operações)
    test/operationPutSecretKept.json              (D5, lido pelo A8)
apps/api/tests/Buteco.Api.Tests/HttpTools/HttpToolOperationTestOutcomeWireAgreementTests.cs   (nova; D10)
apps/api/tests/Buteco.Api.Tests/HttpTools/HttpToolOperationSecretKeptWireAgreementTests.cs   (nova; D5, A8)
scripts/selecionar-testes.py, scripts/tests/…     (A7, A8)
docs/conventions.md, docs/development.md, docs/inventario-testes.md
```

Nada em `libs/`: as funções puras da tela são do `apps/frontend`, e a lib do contrato não é lida pela tela (é a API
que a chama).

### Testes

Unitários (Vitest) para cada utilitário, com os casos da spec e os de borda: o parser ordenado (chaves numéricas,
escapes, unicode, números, aninhamento, entrada inválida); árvore ↔ schema ida e volta, com a ordem; a serialização
dos parâmetros pelas linhas de D5 (manter, trocar, digitar e apagar, descartar); o mapeamento de erros (prefixo, `parameters[i]`, chave sem campo, `409`).
De componente (Testing Library, com o `vi.mock` dos módulos de API como nos testes da #347; o cliente é testado
sobre o `sessionFetch` simulado, que é onde o G112 reprova) para o card, o formulário, os modais e as páginas,
com os cenários pedidos pela #348:

- rascunho na prévia igual ao que a API devolve (o corpo do pedido é o rascunho; o JSON mostrado é a resposta);
- POST sem a caixa não chama a rota de teste (contador de chamadas do handler em zero);
- segredo nunca exibido depois de gravado (editor, prévia e teste, com uma sentinela no fixture que não pode
  aparecer em lugar nenhum do DOM);
- ordem do body preservada da tela até a prévia (com uma chave numérica);
- renomear com colisão mostra os agentes;
- segredo gravado: editar só a descrição mantém (corpo igual ao fixture do A8), digitar e apagar mantém, trocar envia
  o valor, descartar (desmarcar, Modelo, remover) abre o aviso, "Voltar" não envia, remarcar não avisa.

No `apps/api`, só os testes de acordo (D10 e o A8 de D5); nenhum código de produção. Nenhum teste de `apps/workers`: nada muda lá.

### Guardas (convenção 15), a partir do G112

| guarda | defeito reintroduzido | quem reprova |
|---|---|---|
| G112 | o cliente das operações lendo a resposta com `response.json()` (chave numérica reordenada) | teste de `httpToolOperationsApi` e da edição |
| G113 | a árvore → schema em ordem alfabética | teste de `bodySchema` e do cenário da prévia |
| G114 | o secreto gravado enviado com `fixedValue: ""` em vez de sem o campo | teste de `operationParameters` e do editor |
| G115 | o valor fixo secreto mostrado na tabela | teste do `HttpToolOperationsCard` |
| G116 | "Executar" habilitado num POST sem a caixa | teste do `OperationTestModal` |
| G117 | `confirmSideEffects` sempre `true` | teste do `OperationTestModal` |
| G118 | a prévia montada no cliente (sem chamar a rota) | teste do `AgentViewModal` |
| G119 | o `400` de `functionName` mostrado só como notificação genérica | teste da edição (colisão) |
| G120 | o prefixo `operation.` não removido nos erros do teste | teste de `operationErrors` |
| G121 | o body enviado num GET | teste do `OperationForm` |
| G122 | remover um `object` sem remover os filhos | teste do `BodyTreeEditor` |
| G123 | desfecho novo só na API (membro acrescentado ao enum) | `HttpToolOperationTestOutcomeWireAgreementTests` |
| G124 | desfecho desconhecido recebendo a nota de outro | teste do `OperationTestResult` |
| G125 | o A7 fora do seletor | testes do seletor |
| G126 | "Novo endpoint" para o Leitor | teste do detalhe |
| G127 | as rotas do editor abertas para o Leitor | teste de rotas/guarda |
| G128 | um "Excluir" na tabela do detalhe | asserção negativa do detalhe |
| G129 | o `DELETE` enviado sem o modal | teste do `DeleteOperationModal` |
| G130 | descartar o segredo gravado sem o aviso (Modelo ou "Secreto" desmarcado salva direto) | teste da edição |
| G131 | o segredo digitado e apagado deixa de manter (digitar tira a marca do gravado; ver divergência 6) | teste da edição |
| G132 | o fixture do A8 com `fixedValue` no secreto | `HttpToolOperationSecretKeptWireAgreementTests` |
| G133 | o A8 fora do seletor | testes do seletor |

Cada guarda reintroduz só o defeito nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois.
Os G1–G111 rodam de novo na árvore da change; os que miram arquivo mudado aqui (o `HttpToolOperationSummary`, o
`HttpToolDetailPage`) são reapontados e registrados.

## Risks / Trade-offs

- [O parser próprio tem um defeito que a API não tem] → testes de ida e volta contra `JSON.parse` em tudo que não
  seja chave numérica, e contra textos reais da API (fixtures copiadas das respostas do teste de ouro da lib).
- [A árvore do editor não representa um body gravado] → D4: não reescreve; mostra a nota e envia como leu.
- [O operador acha que a função está no agente porque a prévia funcionou] → a nota da prévia (D8) e nenhum indicador
  de "ativo" por operação.
- [O aviso do POST vira um clique automático] → a caixa desmarcada a cada abertura, e o texto diz o verbo.
- [Os títulos dos desfechos afirmam o que a API não garante] → reconferidos contra o `HttpToolOperationTester` em
  1.1; diferença corrige a spec antes de codificar.
- [O `409` no aviso do formulário, e não no campo] → aceito (D6): o `title` nomeia o campo, e casar o texto seria um
  contrato a mais.
- [Muitos arquivos de componente] → cada um com teste; a árvore e a tabela de parâmetros são os maiores, e são
  separados do formulário para os testes não montarem a página inteira.

## Migration Plan

Sem migração, sem mudança de API. O frontend novo usa só rotas que já estão na `main`. Sobe junto com a #347 (decisão
do dono). Reversão: reverter o PR.

## Open Questions

Nenhuma de produto além da aprovação dos textos novos (D12) e da tabela dos desfechos. As decisões que o pedido
deixou ao design estão em D1 (página), D2 (onde mora "Excluir"), D8 (os motivos da execução) e D9 (o Leitor).

## Divergências da implementação (convenção 9)

1. **O estado do editor mora numa peça de página, `pages/OperationEditor.tsx`**, e não no `OperationForm`. A convenção do
   frontend proíbe componente apresentacional com hook de query ou mutation, e o rascunho é de três consumidores (o
   salvar, "O que o agente vê" e "Testar", com o cabeçalho fora do formulário). As duas páginas só carregam a Ferramenta
   e a operação e montam o editor. O `OperationTestModal` recebe a chamada do teste por prop (`onExecute`). Vieram
   também `utils/operationDraft.ts` (o rascunho e o corpo enviado), `utils/argumentsState.ts` (os argumentos do teste,
   fora do componente pela regra do Fast Refresh) e o fixture `test/operationPutSecretKept.json`.
2. **O texto de `AuthenticationFailed` mudou na 1.1.** O `HttpToolOperationTester` o devolve em dois casos: a falha ao
   obter o token OAuth, sem `request`, e o 401 ou 403 da API quando há token OAuth, com `request` e `response`. A nota
   passou a "O token OAuth não foi obtido, e nada foi enviado à API, ou a API recusou o token (401 ou 403). O modelo
   recebe só um texto fixo." Com Bearer ou header customizado, o 401 é um 4xx entregue (`Delivered`).
3. **A prévia não diz nada da credencial** (conferido na 1.1): "Fica na ferramenta" mostra o tipo de autenticação da
   própria Ferramenta, já carregada pela página, e "Autenticação: Nenhuma" sem autenticação.
4. **A API aceita `""` como "manter"** num secreto da edição (`IsNullOrEmpty` em `HttpToolOperationRules`), além da
   chave ausente. Por isso a regra "nunca mandar vazio" é só da tela, e os guardas que a protegem (G114, G131) reprovam
   pelo teste da tela; o A8 prova a outra metade, que a chave ausente mantém. Quem chama a API direto e manda `""`
   querendo apagar vê o segredo antigo continuar valendo: aberta a #374 para o `PUT` recusar o vazio com `400`.
5. **Os acréscimos A7 e A8 estão documentados onde o A6 está**, no `01-ARQUITETURA_E_CONVENCOES.md` e no
   `docs/inventario-testes.md`; o `docs/development.md` não lista os acréscimos do seletor, e não mudou.
6. **O G131** foi definido pelo defeito que a implementação pode ter: como o campo vazio é sempre "sem a chave", o
   digitado e apagado só deixa de manter se digitar tirar a marca do gravado (`saved: null`), o que faria o salvar
   descartar o segredo. É esse o defeito reintroduzido; o teste "digitado e apagado volta a manter" reprova.
7. **O teste do cadastro renderiza o Mantine com `env="test"`** (parâmetro opcional `mantineEnv` do `renderAt` da
   feature). Sem ele, o `hideDetached` do Popover esconde a lista do `Select` no jsdom, onde toda caixa mede zero. Os
   outros testes da feature, os da #347 inclusive, continuam sem o parâmetro.
8. **O `Textarea` sem `autosize`**: o autosize do Mantine quebra no jsdom (`addEventListener` de indefinido), e o resto
   do painel não o usa.
9. **A rodada dos G1–G111 na árvore do início foi partida em três**: a primeira, logo depois da baseline, foi
   interrompida com SIGINT durante o G22 para liberar o lock da iteração (o `finally` restaurou o arquivo; a árvore do
   início ficou limpa); os G23–G111 rodaram no encadeamento dos guardas, e o G22 sozinho no fim.
10. **Os testes de página da change colam o texto em vez de digitar** (`typeIn`: clique e `paste`). Digitando, cada tecla
   renderizava o editor inteiro, e o arquivo do cadastro somou 206 s no primeiro fechamento, com a CPU limitada a 27–41,
   onde dois casos dele passaram do teto de 15 s (com casos da #347 e do MCP que a change não toca). Nenhuma asserção
   mudou; os guardas que dependem desses testes (G113, G114, G116–G119, G121, G129–G131) rodaram de novo e reprovaram.

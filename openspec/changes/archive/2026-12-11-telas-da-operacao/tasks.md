Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Há tela: a validação visual é homologação
pós-merge (convenção 14), e ajuste visual depois do merge vira change nova por issue.

**Toda rodada de build, de teste e de migração passa por roteiro que toma o lock das suítes**
(`~/.cache/buteco-agents/suites.lock`, `zsystem flock` sem `-t`, espera a vez), **inclusive o build "só para
compilar"** e o `tsc`/`lint`/Vitest do frontend. Nunca `dotnet build`, `dotnet test`, `npm test` nem `npx vitest`
direto. Os roteiros desta change são cópias dos da #347 com o caminho do worktree e a pasta de saída trocados
(`~/.cache/buteco-agents/telas-da-operacao/`): `suite-348.sh`, `extras-348.sh`, `build-348.sh`, `lock-348.sh`,
`baseline-348.sh`, `trabalho-348.sh`, `fechamento-348.sh`, `fe-348.sh` e `guardas-348.py`.

**Limpeza da VM do Podman (regra do dono de 11/12/2026, só para a linha das Ferramentas: #347, #348 e #349; não
vale para o resto do repositório):**
- Todo e qualquer contêiner da VM pode ser excluído, inclusive os de outras sessões e os do compose.
- Quando a memória da VM estiver baixa, ou houver contêineres órfãos atrapalhando uma rodada, limpar com
  `podman rm -af` com o lock das suítes tomado, para não derrubar uma rodada no meio.
- Se o modo automático recusar o comando, pedir ao dono, que roda.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo, e `npm ci` no `apps/frontend` do worktree;
- uma suíte de cada vez, nunca build junto; carga e relógio da VM conferidos antes (a suíte do frontend reprova por
  timeout de worker com a VM carregada); regra assimétrica de validade da rodada; reprovação por caso que a change
  mudou é "reprovada pelo X, corrigida";
- no zsh, caminhos explícitos para o Vitest (uma variável com vários caminhos vira um argumento só).

Regras de parada desta change:
- precisar de qualquer mudança de código de produção no `apps/api`, no `apps/workers` ou em `libs/` (só o teste de
  acordo D10 entra no `apps/api`): **parar e avisar o dono**;
- a API não se comportar como a tabela do Context do `design.md` (rotas, papéis, formato dos erros, secreto sem
  valor na prévia e no teste da edição, ordem do body, desfechos): parada, corrige o design antes;
- a tela precisar recalcular uma regra da API para funcionar (validação de path, de nome, de body, a projeção, a
  junção da URL): parada, volta ao design;
- um teste existente da #347 (`features/http-tools`) precisar de asserção alterada além do que o requisito
  modificado de `http-tool-catalog-ui` e de `panel-roles` pede: parada.

## 1. Antes de codificar

- [x] 1.1 [apps/api, apps/workers, apps/frontend] Reconferir na árvore do início (`a53465b`) a tabela do Context do
  `design.md`: as rotas e os papéis em `RoleRoutes`; o `400` de cada campo e o prefixo `operation.` do teste; os dois
  títulos de `409`; a mensagem do renomeio que colide; o secreto sem valor aceito na prévia do rascunho e no teste
  sobre a operação salva; o body na ordem gravada no `GET` e no `function` da prévia; os onze membros de
  `HttpToolOperationTestOutcome` e, no `HttpToolOperationTester`, quando cada um sai, se `request` e `response` vêm
  nulos e o que `AuthenticationFailed` cobre (as notas da tabela da spec); o `httpTools` do agente. Diferença corrige
  o design e a spec antes.
- [x] 1.2 [scripts] Criar os roteiros da change em `~/.cache/buteco-agents/bin/` a partir dos da #347, com o
  worktree `telas-da-operacao` e a saída em `~/.cache/buteco-agents/telas-da-operacao/`; conferir que todos tomam o
  lock antes de chamar o `dotnet` ou o `npm`.
- [x] 1.3 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Baseline (convenção 19)
  num worktree limpo `baseline-348` em `a53465b`, uma suíte de cada vez pelo lock: as oito suítes, as três libs, o
  `tsc -b`, o `lint` e o Vitest inteiro do frontend, `check-docs.py`, os testes de `scripts/` e
  `openspec validate --specs --strict`. Saídas e `.trx` em `~/.cache/buteco-agents/telas-da-operacao/baseline/`.
- [x] 1.4 [scripts] Copiar `guardas-347.py` para `guardas-348.py` e rodar os G1–G111 na árvore do início: todos
  reprovam por teste que falha (nenhum por erro de build) e voltam com o sha256 original; build limpo depois. Saída em
  `~/.cache/buteco-agents/telas-da-operacao/guardas-inicio/`.

## 2. Tipos, cliente e utilitários (D3–D6)

- [x] 2.1 [apps/frontend] `utils/orderedJson.ts` (parse para árvore com as propriedades em lista, e serialização), com
  testes: chaves numéricas, escapes, unicode, números, aninhamento, entrada inválida, ida e volta contra `JSON.parse`
  em tudo que não seja chave numérica.
- [x] 2.2 [apps/frontend] `types/httpToolOperation.ts` (operação, parâmetro, entrada, prévia, pedido e resultado do
  teste, a união `HttpToolOperationTestOutcome`); tirar o `HttpToolOperationSummary` de `types/httpTool.ts` e passar
  `secretOperations.ts` e o `HttpToolEditPage` ao tipo novo, sem mudar a regra nem os testes de asserção.
- [x] 2.3 [apps/frontend] `api/httpToolOperationsApi.ts` (listar, obter, criar, editar, excluir, prévia do rascunho,
  teste do rascunho novo e sobre a salva), lendo como texto e pelo parser ordenado onde a ordem importa (D3), e
  `api/useHttpToolOperations.ts` (a mesma `queryKey` da lista que a edição da Ferramenta já usa, invalidada nas
  escritas), com testes (o contrato do `sessionFetch`, a ordem de uma chave numérica, os corpos enviados).
- [x] 2.4 [apps/frontend] `utils/bodySchema.ts` (árvore ↔ JSON Schema do subconjunto, ordem e `required`; o schema
  que a árvore não representa fica intacto), com testes.
- [x] 2.5 [apps/frontend] `utils/operationParameters.ts` (as linhas da tabela de D5: manter sem a chave `fixedValue`, trocar, digitar e apagar = manter, descartar; e o cálculo das linhas que descartam pela `key`) e `utils/pathVariables.ts`
  (as etiquetas), com testes.
- [x] 2.6 [apps/frontend] `utils/operationErrors.ts` (campos, `parameters[i]`, prefixo `operation.`, chaves sem
  campo, `409` pelo `title`) e `utils/previewSummary.ts`, com testes.
- [x] 2.7 [apps/frontend] `utils/agentUsage.ts` ganha `agentsUsingOperation`, com testes.

## 3. Tabela de endpoints e detalhe (D11, D9)

- [x] 3.1 [apps/frontend] `HttpToolOperationsCard` (colunas, segredo como `••••`, "Confirmar com o contato",
  agentes, "Novo endpoint" e o link só para Admin e Operador, vazio, falha, sem OpenAPI), com testes.
- [x] 3.2 [apps/frontend] `HttpToolDetailPage` com o card, com testes (os três papéis; a asserção negativa de
  "Excluir"/"exclu" continua; o resto do detalhe com as operações em falha).

## 4. Editor de endpoint (D1, D4, D5, D6)

- [x] 4.1 [apps/frontend] `ParametersTable` (linhas, path sempre obrigatório, Modelo/Fixo, Secreto, "Gravado · digite
  para trocar" em `type="password"`, erros por célula), com testes.
- [x] 4.2 [apps/frontend] `BodyTreeEditor` (tipos, restrições, "+ campo dentro", remoção em cascata, a nota do schema
  não representável, o erro de `body` no alto), com testes.
- [x] 4.3 [apps/frontend] `OperationForm` (as cinco seções na ordem, as etiquetas do path, a ajuda do nome e da
  descrição, o V6, os limites com o padrão da Ferramenta, o body só em POST/PUT/PATCH, as ações no fim e o aviso
  "Corrija os campos destacados."), com testes.
- [x] 4.4 [apps/frontend] `HttpToolOperationCreatePage` e `HttpToolOperationEditPage` (cabeçalho com volta para a
  Ferramenta e as ações à direita, envio, erros da API no campo, `409`, o renomeio que colide com os agentes, `403`,
  Ferramenta inativa editável), com testes.
- [x] 4.5 [apps/frontend] Segredo gravado na edição (D5): `DiscardSecretModal` ("Descartar valor secreto?", a lista
  `nome (onde)`, "Voltar" e "Descartar e salvar") aberto antes do `PUT` quando uma linha gravada descarta; testes do
  requisito "Segredo gravado na edição" (editar só a descrição mantém, com o corpo do `PUT` igual ao fixture
  `test/operationPutSecretKept.json`; digitar e apagar mantém; trocar envia o valor; desmarcar, Modelo e remover
  abrem o aviso; "Voltar" não envia; remarcar não avisa; sentinela do segredo ausente do DOM).
- [x] 4.6 [apps/frontend] `DeleteOperationModal` e a exclusão na edição (agentes afetados, falha de `/agents`, só o
  modal envia o `DELETE`, volta ao detalhe), com testes.
- [x] 4.7 [apps/frontend] Rotas em `app/routes.tsx` na guarda de Admin e Operador, com os testes de
  `RequirePapel.test.tsx` e `forbiddenPages.test.tsx` (os cenários de `panel-roles` da change).

## 5. Modais (D7, D8, D10)

- [x] 5.1 [apps/frontend] `AgentViewModal` ("O que o agente vê": o pedido é o rascunho, o JSON é o da resposta na
  ordem dela, o resumo, "Fica na ferramenta" com o secreto mascarado e a credencial pelo tipo, a nota de D8, o `400`
  aos campos sem abrir), com testes, inclusive o cenário da ordem do body com chave numérica.
- [x] 5.2 [apps/frontend] `ArgumentsForm` (montado de `function.parameters`, aninhado, listas, os `problems` no campo)
  e a troca Formulário/JSON, com testes.
- [x] 5.3 [apps/frontend] `OperationTestModal` (prévia antes, rota do rascunho novo ou da salva, a caixa desmarcada a
  cada abertura, "Executar" desabilitado sem ela num POST/PUT/PATCH e sem chamada, só os três campos no pedido, o
  `400` em `operation.*` aos campos do editor), com testes.
- [x] 5.4 [apps/frontend] `OperationTestResult` (o `Record` dos onze desfechos, o neutro, a faixa, as três partes,
  binário, cortado, tamanho parcial, `modelText` nulo, `message`, "não fica guardado", limpo ao mudar os argumentos),
  com testes.
- [x] 5.5 [apps/frontend] Rodada do `tsc -b`, do `lint` e do Vitest de `features/http-tools`, `features/agents` e
  `app/` pelo lock (`fe-348.sh`).

## 6. Os acordos com a API (D10 e D5)

- [x] 6.1 [apps/api] `HttpToolOperationTestOutcomeWireAgreementTests`, lendo `types/httpToolOperation.ts` e
  `components/OperationTestResult.tsx`, no molde do `HttpToolFailureReasonWireAgreementTests`. Rodada filtrada pelo
  `trabalho-348.sh`.
- [x] 6.2 [scripts, docs] Acréscimo A7 no `scripts/selecionar-testes.py` e em `LEITURAS_CRUZADAS`; testes do seletor
  (a tabela esperada); `docs/development.md`. Conferir pelo próprio seletor que mudar um dos dois arquivos ou o enum
  seleciona o filtro do acordo.
- [x] 6.3 [apps/api] `HttpToolOperationSecretKeptWireAgreementTests` (D5, A8): lê o fixture real
  `apps/frontend/src/features/http-tools/test/operationPutSecretKept.json`, cria a operação com `api_key` secreto
  sentinela, faz o `PUT` com o fixture, confere `200`, `secret: true` e `fixedValue: null` na leitura, e testa a
  operação salva pela rota de teste contra o `RawHttpServer`: o pedido leva a sentinela, e nenhuma resposta da API a
  contém. Sem código de produção no `apps/api`; se o teste mostrar que a API não mantém, parar e avisar o dono.
  Rodada filtrada pelo `trabalho-348.sh`.
- [x] 6.4 [scripts, docs] Acréscimo A8 no `scripts/selecionar-testes.py` e em `LEITURAS_CRUZADAS` (o fixture, o
  `UpdateHttpToolOperationCommand.cs` e o `HttpToolOperationParameters.cs`); testes do seletor; `docs/development.md`.
  Conferir pelo próprio seletor que mudar só o fixture seleciona o filtro do acordo.

## 7. Guardas e fechamento

- [x] 7.1 [apps/frontend, apps/api, scripts] Guardas G112–G133 do `design.md` no `guardas-348.py`, cada um
  reintroduzindo só o defeito nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois de cada
  restauração. Todos reprovam por teste que falha e passam restaurados.
- [x] 7.2 [apps/api, apps/workers, apps/frontend, libs] Os G1–G111 rodam de novo na árvore da change e continuam
  reprovando, com build limpo depois. Os que miram arquivo mudado aqui são reapontados e registrados.
- [x] 7.3 [scripts] Plano do `scripts/selecionar-testes.py` sobre o diff; registrar o que ele pede. O fechamento roda
  as suítes completas, uma de cada vez, independentemente do plano.
- [x] 7.4 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Fechamento no formato da
  baseline, uma suíte de cada vez pelo lock (`fechamento-348.sh`); comparação por nome de caso (`compare-trx.py` no
  .NET, o relatório JSON no Vitest): nenhum caso da baseline ausente ou com outro resultado, e os novos todos da
  change.

## 8. Documentação, archive e PR

- [x] 8.1 [docs] Divergências da implementação no `design.md` (convenção 9).
- [x] 8.2 [docs] `docs/conventions.md`: o JSON ordenado (D3) como regra para toda leitura em que a ordem das chaves
  é contrato; "Excluir" no cabeçalho da edição quando o registro não tem detalhe próprio (D2).
- [x] 8.3 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: as telas da operação, o princípio "a tela não recalcula a API", e
  o que a tela não mostra da reconferência da execução (D8).
- [x] 8.4 [docs] `docs/inventario-testes.md`: a classe nova do `apps/api`, com a contagem.
- [x] 8.5 [docs] Entrada `telas-da-operacao` no `02-HISTORICO_E_STATUS.md` (baseline, fechamento, guardas com os
  números, as decisões D2, D3, D8 e D10) e no `CHANGELOG.md` (Added), antes do archive.
- [x] 8.6 [docs] Rascunhos dos comentários de pós-merge em `openspec/changes/telas-da-operacao/rascunhos/`, para
  publicar só depois do merge:
  - #349: o `HttpToolOperation` completo no frontend, o `agentsUsingOperation` e o parser ordenado;
  - #340: as telas da operação no ar, e a Ferramenta completa no painel com a #347;
  - lista de homologação da #348: criar, editar e excluir um endpoint; ver a função exata; testar um GET e um POST
    com o aceite; o segredo nunca exibido; Operador e Leitor; os dois temas.
- [x] 8.7 [docs] Archive com sync das specs (`http-tool-operation-ui` nasce; `http-tool-catalog-ui` e `panel-roles`
  mudam; o propósito de `http-tool-catalog-ui` deixa de dizer que as operações são da #348), antes do push e do PR
  (convenção 24).
- [ ] 8.8 [git] Commit, push e PR com `Closes #348` **só com a autorização explícita do dono**; com o PR aberto, a
  #348 vai para In review.

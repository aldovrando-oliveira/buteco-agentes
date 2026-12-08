Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Não há tela: não há
portão de protótipo (o protótipo foi lido só para o subconjunto do body, D7).

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo;
- uma suíte de cada vez, nunca build junto; carga e relógio da VM conferidos antes; regra
  assimétrica de validade da rodada.

Regras de parada desta change:
- um teste existente da credencial (MCP ou Ferramenta) precisar mudar alguma asserção por causa da
  extração em `OutboundAuthHeaderRules` (D5) ou da regra do segredo em `OutboundCredentialBinding` e
  no handler da Ferramenta (D6): **parar e avisar o dono**;
- migração do `apps/api` tocando outra tabela que não `http_tool_operations`: parada;
- a lib `libs/HttpToolContract` precisar de algo além da projeção (junção de URL, argumentos,
  resposta): parada, porque é escopo da #345;
- qualquer texto novo apresentar a ausência do `DELETE` ou a confirmação como garantia: corrigir
  antes de seguir.

## 1. Antes de codificar

- [x] 1.1 [docs] Registrar a resposta do dono ao Open Question 1 da proposta (a troca da URL base
  limpa ou não os valores fixos secretos).
  **Respondido em 07/12/2026:** o segredo segue a regra da credencial, inclusive a exceção do Admin
  da #324; a regra mora em `OutboundCredentialBinding`, e o `UpdateHttpToolCommandHandler` entra no
  escopo. Como só o Admin troca a URL base, os segredos são mantidos com o evento 3302; o estado
  "segredo pendente" não nasce (sem produtor, convenção 25), com gatilho registrado no D6. No mesmo
  dia: `.` e `..` recusados só como segmento inteiro, e a junção sem `//`, com casos de teste (D3).
  Design, spec e tarefas atualizados antes do código.
- [x] 1.2 [apps/api] Reconferir na árvore do início o Context e as verificações V2 e V3 do
  `design.md`: a lista reservada e as mensagens de `OutboundAuthHeaderRules`, o formato do
  `ToolNameSanitizer`, o `McpUrlRules.IsAccepted` com query e fragmento, o molde do `409` de
  `ExternalApplicationFields`, e que nenhuma tabela registra chamada de tool por FK. Diferença
  corrige o design antes.
  **Feito em 07/12/2026**, na árvore `587c785`, durante a proposta: a lista reservada e as mensagens de
  `OutboundAuthHeaderRules`, o `ToolNameSanitizer` (`[A-Za-z0-9_-]`, primeiro caractere letra ou `_`, 64), o
  `McpUrlRules.IsAccepted` (aceita query e fragmento), o `409` de `ExternalApplicationFields` e nenhuma tabela
  registrando chamada de tool por FK. Sem diferença contra o design.
- [x] 1.3 [apps/api, libs, tests] Baseline (convenção 19) em worktree limpo de `main` (`587c785`),
  uma suíte de cada vez: `apps/api`, `libs/OutboundDestinations.Tests`,
  `tests/CrossAppTaskStoreCompatibility.Tests`, `tests/InboxOrchestratorRoundTrip.Tests`,
  `tests/ApiConnectorsRoundTrip.Tests`, `check-docs.py` e os testes de `scripts/`. Saídas e `.trx`
  em `~/.cache/buteco-agents/operacoes-de-ferramenta/baseline/`.
  **Feito em 07/12/2026** (`~/.cache/buteco-agents/bin/baseline-343.sh`, na fila do lock, com outra sessão rodando antes):
  `apps/api` 2312 aprovados e 1 ignorado de 2313 (APROVADA, CPU mínima 62); `rt-crossapp` 10/10, `rt-inbox` 16/16 e
  `rt-connectors` 12/12 (APROVADAS, CPU 100); `libs/OutboundDestinations.Tests` e `libs/ProviderCatalog.Tests` exit 0;
  `check-docs.py` OK; `scripts/tests` 12/12.
- [x] 1.4 [scripts] Copiar `~/.cache/buteco-agents/bin/guardas-342.py` para `guardas-343.py` e
  rodá-lo na árvore do início: os G1–G20 reprovam contra o defeito reintroduzido antes de qualquer
  código desta change.
  **Feito em 07/12/2026** na `baseline-343` (`587c785`): os vinte reprovaram por teste que falha (nenhum por erro de
  build), e os vinte voltaram com o sha256 original. Saída em `~/.cache/buteco-agents/operacoes-de-ferramenta/guardas-inicio/`.

## 2. Lib `libs/HttpToolContract` (projeção)

- [x] 2.1 [libs] Criar `libs/HttpToolContract/Buteco.HttpToolContract.csproj` (só BCL) e
  `libs/HttpToolContract.Tests`, no molde de `libs/OutboundDestinations`.
- [x] 2.2 [libs] `HttpToolOperationShape` (entrada, **sem** campo de valor fixo) e
  `HttpToolFunctionDefinition` (saída).
- [x] 2.3 [libs] Casos de ouro em `libs/HttpToolContract.Tests/Golden/` (D8): só parâmetros do
  modelo; fixos excluídos; path, query e header no topo; body com objeto dentro de array;
  confirmação na descrição; sem body; sem parâmetro do modelo. Escritos antes da projeção, e
  reprovando sem ela.
  **Feito**, com uma inversão de ordem: a projeção foi escrita antes dos casos de ouro. A prova de que os casos
  reprovam sem ela são os guardas G29 e G30 (projeção com os fixos, projeção sem a confirmação).
- [x] 2.4 [libs] `HttpToolFunctionProjection.Project`: ordem cadastrada, `required` sempre
  presente com `body` quando há body, `additionalProperties: false` em todo `object`, sem
  `$schema`, frase fixa da confirmação; comentário com a nota do modo strict da OpenAI (D7).
- [x] 2.5 [libs] Teste de que nenhum nome de parâmetro fixo aparece em `parameters`.

## 3. Entidade, migração e regras (`apps/api`)

- [x] 3.1 [apps/api] `HttpToolOperation` e `HttpToolOperationParameter` (D1, D5), com
  `encryptedFixedValue` só no secreto e `fixedValue` só no não secreto.
- [x] 3.2 [apps/api] Mapeamento no `AppDbContext` (`http_tool_operations`, `jsonb` no molde de
  `Agent.Skills` com `ValueComparer`, FK `Restrict`, os dois índices únicos) e a migração
  `AddHttpToolOperations`, conferindo que ela só cria `http_tool_operations`. Teste de modelo
  afirmando `Restrict`.
  **Feito**: a migração `20261207044609_AddHttpToolOperations` só cria `http_tool_operations`; o snapshot só ganhou
  linhas da tabela nova. O body ficou em `json` (divergência no design).
- [x] 3.3 [apps/api] `OutboundAuthHeaderRules`: expor `ValidateHeaderNameFormat` e
  `IsReservedHeaderName`, com `ValidateHeaderName` chamando os dois, sem mudar mensagem nem
  resultado. Rodar os testes existentes da credencial antes de seguir (regra de parada).
  **Feito**: `CredentialHeaderRule_IsUnchanged` e a suíte existente da credencial passam sem asserção mudada.
- [x] 3.4 [apps/api] `HttpToolPathRules` (D3) e `HttpToolOperationUrl` (junção), com os testes do
  R1: os adversariais recusados e o host montado igual sobre todos os casos aceitos, hosts `.test`
  ou `.invalid`.
- [x] 3.5 [apps/api] `HttpToolOperationRules`: verbo (mensagem sem "segurança"), nome da função
  (D4), descrição, limites com as faixas de `HttpToolRules`, parâmetros (D5: nome, unicidade,
  `{x}` × path, path obrigatório, headers reservados com um caso por header do R3 e o customizado,
  valor fixo por lugar e tipo, mensagem sem o valor).
- [x] 3.6 [apps/api] `HttpToolBodySchemaRules` (D7): o subconjunto, os limites de 5 níveis e 100
  propriedades, e a mensagem com o caminho do nó; casos aceitos (o body do editor) e recusados
  (`pattern`, array de número, `enum` vazio, `required` com nome inexistente, `minimum` em string,
  body em `GET`).

## 4. Rotas, valor secreto e prévia (`apps/api`)

- [x] 4.0 [apps/api] `OutboundCredentialBinding.KeepsFixedSecrets` (D6), com teste de unidade dos
  dois ramos; `UpdateHttpToolCommandHandler` chamando-a com `CallerIsAdmin`, mantendo os segredos e
  registrando o evento 3302 (só com segredo gravado; sem caminho, query, nome nem valor), e lançando
  sem gravar no ramo "não manter". Rodar os testes existentes da Ferramenta e do MCP antes de seguir:
  nenhuma asserção muda.

- [x] 4.1 [apps/api] Comandos e consultas: criar, listar (ordem por `CreatedAt` e `Id`),
  detalhar, editar (manter o secreto pelo par lugar e nome, D6) e excluir; `404` para operação de
  outra Ferramenta; `409` pelo nome do índice.
- [x] 4.2 [apps/api] Cifra do valor secreto com `IHttpToolCredentialCipher`; resposta com
  `secret: true` e `fixedValue: null`.
- [x] 4.3 [apps/api] `HttpToolOperationEndpoints`, as duas prévias (D9) usando a lib e a junção, e
  `MapHttpToolOperationEndpoints` no `Program.cs`; `ProjectReference` da lib no `Buteco.Api.csproj`;
  a lib no `apps/api/Dockerfile` e no `deploy/migrate/Dockerfile`.
- [x] 4.4 [apps/api] `RoleRoutes` com as linhas do D2; `RoleMatrixTests` com as linhas na matriz
  escrita à parte; `FederatedClientWithoutProviderTests` com as rotas novas.
- [x] 4.5 [apps/api] Testes de integração (`HttpTools/HttpToolOperationTests.*.cs`, contêiner
  compartilhado no molde do `HttpToolTestFixture`) cobrindo cada cenário de
  `http-tool-operation-catalog` e o cenário novo de `route-roles`, inclusive a prévia comparada
  com a lib chamada direto e a descrição da Ferramenta ausente.
  **Feito**: rodada filtrada (`HttpTools`, `RoleMatrixTests`, `FederatedClientWithoutProviderTests`, migração e
  declaração de rotas) com 636/636. A primeira rodada reprovou por dois motivos do próprio teste, corrigidos: a
  `RoleMatrixTests` não sabia preencher `{operationId:guid}`, e um caso usava o valor `um`, contido em "Number".
  Essa primeira rodada correu em paralelo com uma suíte de outra sessão, contra a regra; as seguintes, só pelo lock.
- [x] 4.6 [apps/api] Sentinela `sentinela-343` (D11): cadastro, edição com e sem manter, as duas
  prévias, os `400` de validação e a troca da URL base pelo Admin com o segredo gravado; nenhuma resposta, linha de log capturada ou mensagem com a
  marca, em claro ou cifrada.

## 5. Guardas e fechamento

- [x] 5.1 [apps/api, libs] Guardas G21–G34 do D11 no `guardas-343.py`, cada um reintroduzindo só
  o defeito nomeado, restaurado de cópia com sha256; todos reprovam contra o defeito e passam
  restaurados.
  **Feito em 07/12/2026** (`guardas-343.py`, árvore da change): G21 a G34 reprovaram, todos por teste que falha, e
  voltaram com o sha256 original. G21 7 de 373; G22 5; G23 9; G24 3; G25 3; G26 2; G27 2; G28 1; G29 3 de 10 (lib);
  G30 1 de 10 (lib); G31 4; G32 176, entre eles o `OperationForeignKey_IsRestrict` (os outros caem porque o modelo
  diverge do snapshot, `PendingModelChangesWarning`); G33 2; G34 3.
- [x] 5.2 [apps/api] Os G1–G20 do `guardas-342.py`, com os caminhos desta change, continuam
  reprovando contra o defeito reintroduzido.
  **Feito**: na árvore da change, os G1 a G20 reprovaram de novo por teste que falha, com os mesmos números da
  árvore do início nos guardas do `apps/workers` e do frontend, e sha256 conferido.
- [x] 5.3 [apps/api, libs] Varredura dos arquivos novos e mudados por `seguran|segur|garant|trava`
  em mensagens, comentários e spec: nenhum texto apresenta a ausência do `DELETE`, a confirmação ou
  as restrições do schema como garantia.
  **Feito**: as ocorrências nos arquivos da change são as próprias negações (o comentário do `DELETE`, os requisitos
  da spec, os comentários da projeção e do body); as do `AppDbContext` e do `Program.cs` são linhas antigas de outros
  domínios.
- [x] 5.4 [scripts] Plano do `scripts/selecionar-testes.py` sobre o diff; confirmar que inclui
  `libs/HttpToolContract.Tests` e as suítes do D11.
  **Feito**: o plano pede **tudo** (15 passos), porque o seletor não reconhece `libs/HttpToolContract` nem o
  `deploy/migrate/Dockerfile`, e caminho desconhecido vira "tudo". A baseline foi completada na mesma árvore
  (`587c785`) com `apps/workers`, `apps/inbox`, `apps/connectors`, `apps/frontend`, `tsc -b` e `lint`, e o fechamento
  roda o plano inteiro.
- [x] 5.5 [apps/api, libs, tests] Fechamento no formato da baseline, uma suíte de cada vez, mais
  `libs/HttpToolContract.Tests`; comparação pelo `compare-trx.py`; reprovação por caso que a change
  mudou é registrada como "reprovada pelo X, corrigida", não inconclusiva.
  **Feito em 07/12/2026**: todas as suítes do plano, uma de cada vez, pelo lock. `apps/api` 2524 e 1 ignorado de
  2525 (212 novos, todos da change; nenhum da baseline ausente, `compare-trx.py`); `apps/workers` 493/493, `apps/inbox`
  362/362, `apps/connectors` 339+1 ignorado, os três `tests/` e as duas libs existentes iguais à baseline;
  `HttpToolContract` 10/10; frontend 3125/3125, `tsc`, `lint` e `check-docs` sem erro. Testes de `scripts/`: reprovados
  pelo caso que a change mudou (o `TUDO` sem a lib nova, 11 de 12), corrigidos, 12/12. A baseline do `apps/workers`
  precisou de três rodadas (binário do G6 deixado pelo roteiro de guardas; Postgres encerrado de fora); a terceira,
  493/493.

## 6. Documentação, archive e PR

- [x] 6.1 [docs] Divergências da implementação no `design.md` (convenção 9).
  **Feito**: a seção "Divergências da implementação" do design.
- [x] 6.2 [docs] Entrada `operacoes-de-ferramenta` no `02-HISTORICO_E_STATUS.md` e no
  `CHANGELOG.md` (sem BREAKING: nenhuma variável nova), antes do archive.
  **Feito**: entrada `operacoes-de-ferramenta` no `02` e linha no `CHANGELOG` (Added, sem BREAKING).
- [x] 6.3 [docs] Rascunhos dos comentários de pós-merge em
  `openspec/changes/operacoes-de-ferramenta/rascunhos/`, para publicar só depois do merge:
  - #345, com o D12: a lib referenciada; a junção movida para a lib; a conferência dos
    argumentos contra o schema; o registro pelo nome da função; o header customizado trocado
    depois; o modo strict; o teste de acordo entre apps; e o gatilho do estado "segredo pendente"
    (D6), com o requisito que nasce junto (função fora do conjunto de tools, log sem valor, no
    idioma do `SavedCredentialInvalid` da #167);
  - #340, com a regra do segredo na troca de destino e o gatilho do estado pendente;
  - #344, com a cascata dos vínculos para a operação;
  - #348, com as rotas, a máscara, a herança dos limites e a ajuda do V6 ("o modelo pode ignorar;
    não é uma trava").
- [x] 6.4 [docs] Archive com sync das specs (`http-tool-operation-catalog` nasce, `route-roles`
  muda), antes do push e do PR (convenção 24).

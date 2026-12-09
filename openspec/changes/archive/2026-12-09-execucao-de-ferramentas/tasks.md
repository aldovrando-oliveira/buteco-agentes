Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Não há tela: não há portão de
protótipo.

**Toda rodada de build e de teste passa por roteiro que toma o lock das suítes**
(`~/.cache/buteco-agents/suites.lock`, `zsystem flock` sem `-t`, espera a vez), **inclusive o build "só para
compilar"** e o `has-pending-model-changes`. Nunca `dotnet build`, `dotnet test` nem `npm test` direto. Os
roteiros desta change são cópias dos da #344 com o caminho do worktree e a pasta de saída trocados
(`~/.cache/buteco-agents/execucao-de-ferramentas/`): `suite-345.sh`, `build-345.sh`, `baseline-345.sh`,
`trabalho-345.sh`, `fechamento-345.sh` e `guardas-345.py`.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo;
- uma suíte de cada vez, nunca build junto; carga e relógio da VM conferidos antes; regra assimétrica de
  validade da rodada; reprovação por caso que a change mudou é "reprovada pelo X, corrigida".

Regras de parada desta change:
- um teste existente de MCP (inclusive os OAuth), conhecimento, delegação ou do `AgentToolNamespaceTests`
  precisar mudar asserção: **parar e avisar o dono**. Ganhar um argumento no `Deduplicate` (a lista de
  Ferramentas) não é mudar asserção;
- um teste existente do `apps/api` da junção da URL, dos headers de parâmetro ou da prévia precisar mudar
  asserção (D6): parada. Mover o teste da junção para a lib com as mesmas asserções não é mudar;
- precisar de migração no `apps/api`, de coluna nova ou de mudança em tabela do `apps/api`: parada (a
  migração **espelho** do worker, que só monta o banco dos testes, não é migração do banco: D1, achado da 1.1);
- precisar de dado persistido por chamada que referencie o id da operação: parada (D14);
- a conferência dos argumentos precisar de palavra-chave de schema fora do subconjunto da #343: parada.

## 1. Antes de codificar

- [x] 1.1 [apps/workers, apps/api, libs] Reconferir na árvore do início (`a272713`) a tabela do Context do
  `design.md` e o que ele manda conferir: a versão resolvida do `Microsoft.Extensions.AI.Abstractions` e o
  `JsonSchema` sobrescrevível; o texto genérico de falha do `FunctionInvokingChatClient`; se o worker tem
  teste de modelo × snapshot que os mapeamentos novos afetem; se a suíte do worker já usa contêiner
  Postgres compartilhado; o `OAuthTokenClient` com o nome de client fixo; o `GuardedConnect.CreateHandler`
  sem proxy e sem redirect; o validador de header de parâmetro do `apps/api` e os testes que o prendem; os
  testes da `HttpToolOperationUrl`; e se existe teste que confere o `environment:` do `docker-compose.prod.yml`
  (para o cenário novo de `server-deployment`). Diferença corrige o design antes.
- [x] 1.2 [scripts] Criar os roteiros da change em `~/.cache/buteco-agents/bin/` a partir dos da #344, com
  o worktree `execucao-de-ferramentas` e a saída em `~/.cache/buteco-agents/execucao-de-ferramentas/`,
  mais o `build-345.sh` (build pelo lock, para o "só compilar"); conferir que todos tomam o lock antes de
  chamar o `dotnet`.
- [x] 1.3 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Baseline
  (convenção 19) num worktree limpo `baseline-345` em `a272713`, uma suíte de cada vez pelo lock, no formato
  do fechamento da #344: `apps/api`, `apps/workers`, `apps/inbox`, `apps/connectors`, os três `tests/`, as
  três libs, `apps/frontend` (testes, `tsc -b`, `lint`), `check-docs.py`, os testes de `scripts/` e
  `openspec validate --specs --strict`. Saídas e `.trx` em
  `~/.cache/buteco-agents/execucao-de-ferramentas/baseline/`.
- [x] 1.4 [scripts] Copiar `guardas-344.py` para `guardas-345.py` e rodar os G1–G48 na árvore do início:
  todos reprovam por teste que falha (nenhum por erro de build) e voltam com o sha256 original. Depois
  dos guardas, tocar os arquivos-alvo ou buildar sem incremental antes de medir. Saída em
  `~/.cache/buteco-agents/execucao-de-ferramentas/guardas-inicio/`.

## 2. Contrato compartilhado (`libs/HttpToolContract`)

- [x] 2.1 [libs, apps/api] Mover `HttpToolOperationUrl` para a lib, e os testes dela para
  `libs/HttpToolContract.Tests` com as mesmas asserções; a prévia do `apps/api` passa a chamar a da lib e a
  cópia sai (D6). Build pelo lock.
- [x] 2.2 [libs, apps/api] `HttpToolHeaderRules`: a lista reservada dos parâmetros de header e
  `IsHeaderSafeValue`; o validador da operação no `apps/api` passa a consultá-la. Teste de acordo entre o
  cadastro e a lib (cenário "O cadastro e a execução reservam os mesmos nomes"); os testes existentes de
  header de parâmetro passam sem asserção alterada.
- [x] 2.3 [libs] `HttpToolInvocationShape` e `HttpToolPathRules` (segmento-ponto, conferência pós-montagem
  do R1).
- [x] 2.4 [libs] `HttpToolArgumentValidator` e os textos do D8, com testes de cada regra, do caminho no body
  aninhado e em array, do limite de 10 linhas e da ausência de eco (valor e nome não declarado).
- [x] 2.5 [libs] `HttpToolRequestBuilder` (D6a): path por segmento com `EscapeDataString`, `Uri` sem
  canonicalização, query depois da da base, headers com `0x20`–`0x7E`, reservados recusados, `Accept`,
  body JSON, opcionais ausentes. Testes de unidade com a lista do R1 e as URLs exatas.
- [x] 2.6 [libs] `HttpToolResponseReader` e `HttpToolModelText` (D10, D11, D12): decisão por status e tipo
  antes de ler, `Decoder` UTF-8 estrito, janela `limite + L + 1`, omissão de segredo (texto puro e forma
  escapada em JSON), aviso de corte, um teste por linha da tabela do D11 com o texto exato, e stream
  infinito em memória.

## 3. Leitura no worker (`apps/workers`)

- [x] 3.1 [apps/workers] Referência à lib no `Buteco.Workers.csproj`, no `Workers.sln` e no `Dockerfile`
  (as duas linhas `COPY`, como no `apps/api`). Build pelo lock.
- [x] 3.2 [apps/workers] Entidades e mapeamentos no `AppDbContext` (D1), com o conversor de enum
  desconhecido; a cópia do `FunctionName` do vínculo como propriedade-sombra; a migração espelho
  `AddHttpToolsMirror` gerada pelo EF pelo roteiro com lock (achado da 1.1).
- [x] 3.3 [apps/workers] Cifra, opções e a checagem de boot (D2), com os quatro cenários de boot; a chave de
  desenvolvimento no `appsettings.Development.json`, igual à do `apps/api`.
- [x] 3.4 [deploy, docs] `HttpTools__CredentialEncryptionKey: ${HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY:?...}` no
  serviço `workers` do `docker-compose.prod.yml`; `docs/configuration.md` (as duas tabelas e a linha da
  variável, que hoje diz "só `apps/api` por enquanto") e `docs/deployment.md`. Conferir com
  `docker compose ... config`, com a variável e sem ela (cenário de `server-deployment`).
- [x] 3.5 [tests] `HttpToolCrossAppCompatibilityTests` (D13), com as linhas gravadas pelas peças reais do
  `apps/api` e lidas pelas do worker, inclusive a definição da função contra a prévia real.

## 4. Resolução (`apps/workers`)

- [x] 4.1 [apps/workers] `HttpToolSetResolver` (D3): a consulta, a Ferramenta inativa filtrada, a ordem
  pelos ids, a reconferência do D5 com os eventos e motivos, sem rede.
- [x] 4.2 [apps/workers] `HttpToolFunction` (D4): `Name`, `Description` e `JsonSchema` da projeção; teste da
  definição contra `HttpToolFunctionProjection.Project(...).ToJson()` chave a chave.
- [x] 4.3 [apps/workers] Quarto conjunto no `ToolNameDeduplicator` e `ToolOrigin.HttpTool` (D9); quarto
  resolvedor no `AgentExecutionService`. Casos novos no `AgentToolNamespaceTests`: colisão com cada
  conjunto, aviso com a origem, estabilidade, e o R10 antes/depois.
- [x] 4.4 [apps/workers] Testes de resolução contra Postgres real: cada motivo do D5 (Ferramenta e função)
  com a linha gravada por SQL direto, os eventos e a ausência de valor no log, e o agente sem vínculo.

## 5. Invocação (`apps/workers`)

- [x] 5.1 [apps/workers] `HttpToolHttpClients`: `"HttpToolExecution"` e `"HttpToolOAuthToken"`, os dois
  com `GuardedConnect` e `ConnectTimeout` de 5 s, `Timeout` infinito; teste do registro de DI de produção.
- [x] 5.2 [apps/workers] `OAuthTarget.TokenHttpClientName`, o `OAuthTokenClient` lendo o nome do alvo, os
  alvos MCP com `"McpOAuthToken"` e `HttpToolOAuthTargets` com `"HttpToolOAuthToken"` (D7). Os testes OAuth
  do MCP passam sem asserção alterada.
- [x] 5.3 [apps/workers] `HttpToolInvoker` (D7): conferência, montagem, prazo único, autenticação dos quatro
  tipos, envio, leitura pela lib, classificação da falha (destino, autenticação, rede, prazo) e o log do
  D14 por `[LoggerMessage]` na faixa 5200.
- [x] 5.4 [apps/workers] Testes de invocação com servidor falso de linha bruta (D16): R1 (lista completa e
  `..`/`.`), R2 (modelo e fixo), R3 (header trocado depois), autenticação (os quatro tipos, dois OAuth em
  paralelo, falha do token), destino bloqueado, redirect, conexão que não completa o TLS.
- [x] 5.5 [apps/workers] Testes de resposta (V1, R4, R8): um por linha do D11 com o texto exato no
  resultado entregue ao modelo e na sessão salva; corpo infinito; binário; corpo que pinga; servidor que
  nunca responde medindo a liberação do lock pela segunda mensagem (D10); o papel de resultado de função e
  as instruções da execução seguinte (R5).
- [x] 5.6 [apps/workers] Segredo (D12): servidor que ecoa, sentinelas na credencial e no valor fixo
  secreto de query, ausentes do log, do texto e da sessão; e o log da chamada sem o id da operação (D14).
- [x] 5.7 [apps/workers] Ponta a ponta pela fila, consumidor e `AgentExecutionService`, com `IChatClient`
  falso que chama a função e servidor falso que responde `200` JSON: task `completed` com o resultado.
- [x] 5.8 [apps/workers, libs, tests] Rodada de trabalho filtrada pelo `trabalho-345.sh` (nunca
  `dotnet test` direto).

## 6. Guardas e fechamento

- [x] 6.1 [apps/workers, libs] Guardas G49–G74 do `design.md` no `guardas-345.py`, cada um reintroduzindo
  só o defeito nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois de cada
  restauração. Todos reprovam por teste que falha (nenhum por erro de build) e passam restaurados. O G51
  que não reprovar tira a opção da `Uri`, com o motivo registrado.
- [x] 6.2 [apps/api, apps/workers, apps/frontend, libs] Os G1–G48 rodam de novo na árvore da change e
  continuam reprovando contra o defeito reintroduzido, com build limpo depois de cada restauração e o
  sha256 conferido. Os que miram `HttpToolOperationUrl` no `apps/api` passam a mirar a da lib (registrar).
- [x] 6.3 [scripts] Plano do `scripts/selecionar-testes.py` sobre o diff; registrar o que ele pede. O
  fechamento roda as suítes completas, uma de cada vez, independentemente do plano.
- [x] 6.4 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Fechamento no
  formato da baseline, uma suíte de cada vez pelo lock (`fechamento-345.sh`); comparação por nome de caso
  pelo `compare-trx.py`: nenhum caso da baseline ausente ou com outro resultado (os da junção movidos para
  a lib contados como movidos, por nome), e os novos todos da change.

## 7. Documentação, archive e PR

- [x] 7.1 [docs] Divergências da implementação no `design.md` (convenção 9).
- [x] 7.2 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: no modelo de domínio, a execução das Ferramentas no
  worker; a convenção 3 com a cifra das Ferramentas também no `apps/workers`; o quarto conjunto no dedupe.
- [x] 7.3 [docs] Entrada `execucao-de-ferramentas` no `02-HISTORICO_E_STATUS.md` (baseline, fechamento,
  guardas com os números, decisões do D5, D8, D11, D12 e R5) e no `CHANGELOG.md` (Added; a variável nova no
  worker como nota de implantação), antes do archive.
- [x] 7.4 [docs] Rascunhos dos comentários de pós-merge em `openspec/changes/execucao-de-ferramentas/rascunhos/`,
  para publicar só depois do merge:
  - #346: o construtor, o validador, o leitor e os textos da lib que o "Testar" usa; o que fica fora da lib
    (autenticação, prazo e cliente HTTP, que o `apps/api` monta) e os textos do D11 que a tela vai mostrar;
  - #348: os motivos do D5 que tiram uma função da execução sem mexer no cadastro (o operador pode querer
    ver), e o caso do header da autenticação trocado depois;
  - #349: a função renomeada pelo dedupe (o nome na prévia pode não ser o que o agente vê);
  - #340: a divisão do V1 em produção, a omissão de segredo e a decisão do R5;
  - lista de homologação da #345: R6 com uma função de cada tipo nos três provedores, e as buscas de log
    pelos eventos da faixa 5200.
- [x] 7.5 [docs] Archive com sync das specs (`http-tool-execution` nasce; `agent-tool-namespace`,
  `workers-outbound-connect-timeout`, `http-tool-operation-catalog` e `server-deployment` mudam), antes do
  push e do PR (convenção 24). Push e PR só com autorização explícita do dono.

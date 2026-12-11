Cada tarefa indica o app em que roda. Nenhum passo de versão nesta change. Não há tela: não há portão de
protótipo (o modal é da #348).

**Toda rodada de build e de teste passa por roteiro que toma o lock das suítes**
(`~/.cache/buteco-agents/suites.lock`, `zsystem flock` sem `-t`, espera a vez), **inclusive o build "só para
compilar"**. Nunca `dotnet build`, `dotnet test` nem `npm test` direto. Os roteiros desta change são cópias dos da #345
com o caminho do worktree e a pasta de saída trocados (`~/.cache/buteco-agents/testar-operacao/`): `suite-346.sh`,
`extras-346.sh`, `build-346.sh`, `lock-346.sh`, `baseline-346.sh`, `trabalho-346.sh`, `fechamento-346.sh` e
`guardas-346.py`.

Ambiente local, lido da memória da casa e a reconferir antes de medir:
- Testcontainers precisa do Podman (`DOCKER_HOST` e `TESTCONTAINERS_RYUK_DISABLED=true`);
- o `apps/api` precisa de `TZ=America/Sao_Paulo`;
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1` no restore de worktree novo, e `npm ci` no `apps/frontend` do worktree;
- uma suíte de cada vez, nunca build junto; carga e relógio da VM conferidos antes; regra assimétrica de validade da
  rodada; reprovação por caso que a change mudou é "reprovada pelo X, corrigida";
- a reprovação em ~1 ms com "proxy already running" é do Podman (#368): a rodada se repete e fica registrada.

Regras de parada desta change:
- um teste existente da lib, do worker ou do `apps/api` precisar mudar asserção por causa da divisão da leitura da
  resposta em três passos (D3): **parar e avisar o dono**;
- precisar de campo de destino no pedido de teste, ou de qualquer caminho em que o teste mude a URL base ou a URL de
  token: parada;
- precisar de cache de token no `apps/api`: parada (D8);
- precisar de migração, de coluna nova ou de dado persistido pelo teste: parada (D10);
- o acordo do R7 (D11) mostrar um texto ao modelo diferente entre o teste e a execução que não se resolva pela lib:
  parada.

## 1. Antes de codificar

- [x] 1.1 [apps/api, libs, apps/workers] Reconferir na árvore do início (`07e2792`) a tabela do Context do
  `design.md`: o contrato `HttpToolOperationRequest` sem campo de destino; o `KeptEncryptedValue` da edição; o
  `OAuthTokenClient` do `apps/api` sem cache e o caller `HttpToolTokenTester.Caller`; o registro do client
  `HttpToolOAuthToken`; a leitura atual do `HttpToolResponseReader` e os testes dela; o `RawHttpServer` e os projetos
  que o usariam; se o JSON do `apps/api` aceita `JsonUnmappedMemberHandling` por tipo; a faixa de EventIds das
  Ferramentas no `apps/api` (3300+) e se o 3310 está livre; como o `apps/api` lê o usuário que chama (claim `sub`).
  Diferença corrige o design antes.
- [x] 1.2 [scripts] Criar os roteiros da change em `~/.cache/buteco-agents/bin/` a partir dos da #345, com o worktree
  `testar-operacao` e a saída em `~/.cache/buteco-agents/testar-operacao/`; conferir que todos tomam o lock antes de
  chamar o `dotnet` ou o `npm`.
- [x] 1.3 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Baseline (convenção 19)
  num worktree limpo `baseline-346` em `07e2792`, uma suíte de cada vez pelo lock: as oito suítes, as três libs, o
  `tsc -b` e o `lint` do frontend, `check-docs.py`, os testes de `scripts/` e `openspec validate --specs --strict`.
  Saídas e `.trx` em `~/.cache/buteco-agents/testar-operacao/baseline/`.
  Feita: as oito suítes, as três libs e os extras sem erro, exceto 1 caso do `apps/inbox` (`IssuerKeysRefreshServiceTests`, de tempo, com CPU 100; código intocado, passou no fechamento).
- [x] 1.4 [scripts] Copiar `guardas-345.py` para `guardas-346.py` e rodar os G1–G75 na árvore do início: todos
  reprovam por teste que falha (nenhum por erro de build) e voltam com o sha256 original; build limpo depois. Saída em
  `~/.cache/buteco-agents/testar-operacao/guardas-inicio/`.
  Feita: G1–G75 reprovaram por teste na árvore do início, com sha256 restaurado; o G55 e o G56 rodaram pelo `guardas-345.py`, com os trechos originais (o `guardas-346.py` já os reaponta para a leitura nova).

## 2. A lib (`libs/HttpToolContract`)

- [x] 2.1 [libs] Dividir a leitura da resposta em `Decide`, `ReadWindowAsync` e `Compose` (D3), com `ReadAsync` sobre
  os três, sem ler o que não entrega. Os testes existentes do `HttpToolResponseReaderTests` passam sem asserção
  alterada; casos novos para cada passo, inclusive a leitura de um 5xx e de um não-JSON (que a execução não faz) e a
  marca de binário e de corte.
- [x] 2.2 [tests, apps/workers] Mover o `RawHttpServer` para `tests/Shared` e ligá-lo por `Compile Include` no
  `Buteco.Workers.Tests`, no `Buteco.Api.Tests` e no `CrossAppTaskStoreCompatibility.Tests`; os testes do worker que o
  usam passam sem mudança. Rodada filtrada do worker pelo `trabalho-346.sh`.
- [x] 2.3 [scripts, docs] Estender a regra 9 do `scripts/selecionar-testes.py` ao `RawHttpServer.cs` (D3): os
  vinculados viram uma lista; o G5 dos testes do seletor cobre os dois arquivos; linha na tabela esperada e no
  `docs/development.md`. Conferir pelo próprio seletor que mudar o `RawHttpServer.cs` seleciona as suítes completas dos
  três projetos que o vinculam, e nenhuma outra.

## 3. O teste no `apps/api`

- [x] 3.1 [apps/api] O pedido (`HttpToolOperationTestRequest`, com `JsonUnmappedMemberHandling.Disallow`), a
  resposta (D12) e o enum `HttpToolOperationTestOutcome`, com o teste de serialização dos onze nomes (U).
- [x] 3.2 [apps/api] O client `HttpToolOperationTest` (D9) numa função de registro própria, com o teste do registro
  (guarda, sem proxy, sem redirect, `ConnectTimeout` 5 s, `Timeout` infinito).
- [x] 3.3 [apps/api] O `HttpToolOperationTester` (D1–D8): a confirmação antes de tudo, a validação do rascunho, os
  segredos (o valor gravado no rascunho sobre a operação salva), a conferência dos argumentos, a montagem, a
  autenticação dos quatro tipos (OAuth pelo `OAuthTokenClient`, sem cache), o prazo único, o envio, a leitura pela lib,
  a requisição mascarada e a classificação da falha nos textos fixos.
- [x] 3.4 [apps/api] As duas rotas, as linhas da `RoleRoutes` e o log `HttpToolOperationTested` (3310) com o usuário.
- [x] 3.5 [apps/api] Testes contra o servidor falso de linha bruta (`ApiFactoryFixture`, banco do template, como a
  #354 pede): GET e POST com as três partes; destino no pedido recusado (Operador e Admin); rascunho inválido; POST sem
  e com a confirmação; argumento inválido sem conexão; segredo mantido no rascunho de uma operação salva; os quatro
  tipos de autenticação; dois testes OAuth seguidos pedindo dois tokens; falha do token; destino recusado; redirect;
  corpo infinito `200` e `500` com limite 1.000 (tempo e corte); binário; binário sem fim; 5xx com corpo; corpo lento; servidor que ecoa com as sentinelas; o log sem o id da operação
  e sem task gravada; a matriz de papéis.
- [x] 3.6 [tests] `HttpToolTestExecutionAgreementTests` (D11): o teste do `apps/api` e a execução do worker, a mesma
  operação e o mesmo servidor, um caso por linha do V1, comparando a linha bruta, os headers e o texto ao modelo.
- [x] 3.7 [apps/api, libs, tests] Rodada de trabalho filtrada pelo `trabalho-346.sh` (nunca `dotnet test` direto).

## 4. Guardas e fechamento

- [x] 4.1 [apps/api, libs, scripts] Guardas G76–G93 do `design.md` no `guardas-346.py`, cada um reintroduzindo só o defeito
  nomeado, restaurado de cópia com sha256 e `os.utime`, com build limpo depois de cada restauração. Todos reprovam por
  teste que falha e passam restaurados.
  Feita: os 18 reprovaram por teste que falha e voltaram com o sha256 original; build limpo depois. O G88 passou na primeira rodada porque o log do guarda usava uma categoria fora de `Buteco.Api.*`, que a captura não vê; com a categoria `Buteco.Api.*`, reprovou (1/27).
- [x] 4.2 [apps/api, apps/workers, apps/frontend, libs] Os G1–G75 rodam de novo na árvore da change e continuam
  reprovando, com build limpo depois. Os que miram arquivo que esta change move ou muda (a leitura da resposta, o
  `RawHttpServer`) são reapontados e registrados.
  Feita: G1–G75 reprovaram na árvore da change, 74 de 74 (o G51 saiu na #345); build limpo depois. O G55 e o G56 reapontados para a leitura em três passos.
- [x] 4.3 [scripts] Plano do `scripts/selecionar-testes.py` sobre o diff; registrar o que ele pede. O fechamento roda
  as suítes completas, uma de cada vez, independentemente do plano.
  Feita: o plano pede tudo, porque `libs/HttpToolContract` não é caminho reconhecido pelo seletor (lacuna anterior à change); a seleção do `RawHttpServer.cs` pela regra 9 está nos testes do seletor.
- [x] 4.4 [apps/api, apps/workers, apps/inbox, apps/connectors, apps/frontend, libs, tests] Fechamento no formato da
  baseline, uma suíte de cada vez pelo lock (`fechamento-346.sh`); comparação por nome de caso pelo `compare-trx.py`:
  nenhum caso da baseline ausente ou com outro resultado (os do worker que usam o `RawHttpServer` com o mesmo nome),
  e os novos todos da change.
  Feita: nenhum caso da baseline ausente ou com outro resultado; novos: 33 no `apps/api`, 12 no `CrossAppTaskStoreCompatibility`, 16 na lib, todos da change. O `rt-inbox` reprovou duas vezes com o RabbitMQ morto pela VM (137; 52 contêineres do Testcontainers acumulados, removidos) e passou 16/16 na terceira, com CPU 100.

## 5. Documentação, archive e PR

- [x] 5.1 [docs] Divergências da implementação no `design.md` (convenção 9).
- [x] 5.2 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: o "Testar" da operação no modelo de domínio das Ferramentas (o
  destino salvo, a mesma lib, a leitura em três passos, sem cache de token, fora do histórico).
- [x] 5.3 [docs] `docs/inventario-testes.md`: as classes novas (convenção da #354), com as contagens.
- [x] 5.4 [docs] Entrada `testar-operacao` no `02-HISTORICO_E_STATUS.md` (baseline, fechamento, guardas com os números,
  as decisões D1, D2, D7 e D8) e no `CHANGELOG.md` (Added), antes do archive.
- [x] 5.5 [docs] Rascunhos dos comentários de pós-merge em `openspec/changes/testar-operacao/rascunhos/`, para publicar
  só depois do merge:
  - #348: as rotas, o pedido e a resposta (D12), o desfecho que a tela precisa mapear (o acordo da lista nasce lá), a
    caixa da confirmação e o que mostrar quando o corpo é binário ou quando o texto ao modelo é fixo;
  - #340: o "Testar" no ar, com o destino sempre o salvo e o argumento do D2 sobre o corpo de 5xx;
  - lista de homologação da #346: um GET e um POST com aceite contra uma API real de teste, e o texto ao modelo igual
    ao de uma execução do mesmo caso.
- [x] 5.6 [docs] Archive com sync das specs (`http-tool-operation-test` nasce; `route-roles` muda), antes do push e do
  PR. Push e PR só com autorização explícita do dono.

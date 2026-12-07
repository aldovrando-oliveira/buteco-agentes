**Esta change só muda texto** (`01`, `02`, `docs/development.md` e a spec nova). Nenhum arquivo de `apps/`, `libs/` ou
`tests/` muda aqui; o código muda nas fatias F1, F2, F5, F3 e F4, nessa ordem, cada uma em change própria, com issue
própria e o modelo da seção 3. **Nada de commit** até o dono pedir.

**Objetivo** (revisado depois da medição): reuso de contêiner primeiro; dublê só onde a infraestrutura não é usada pela
asserção (proposal, Why; design, "O que a medição mudou").

**Parada** (convenção 9): parar e voltar ao dono se a redação da D1 precisar mudar de sentido (o que exige motor real,
as condições do reuso para classes A, as formas de dublê, a proibição da porta). Seguir e registrar se só a forma do
texto mudar.

## 0. Baseline, inventário e POC (feitos na proposta)

- [x] 0.1 (scripts locais) `~/.cache/buteco-agents/bin/suite-leves.sh` (cópia do `suite-167.sh`, com build separado,
  `--no-build`, `podman events` e contagem de contêineres), `leves-tempo.py` (corpo × custo fixo), `leves-rodadas.sh`
  (série alternada) e `leves-diag.sh` (conexões e CPU do servidor compartilhado).
  **Feito.**
- [x] 0.2 (repo) Worktree da baseline, `.claude/worktrees/baseline-suites-leves`, destacado em `49d3d66`, árvore limpa.
  **Feito**; removido depois que a série entrou no design (tarefa 0.8).
- [x] 0.3 (apps/api, apps/workers, apps/inbox, tests/) A baseline das seis suítes, uma por vez, saída completa em
  `~/.cache/buteco-agents/suites-leves-baseline/`.
  **Feito:** as seis APROVADAS, 3017 casos, 912 s, 298 contêineres (tabela no design; o 304 de antes era erro de soma).
- [x] 0.4 (apps/api, apps/workers, apps/inbox) Custo fixo isolado por classe, duas rodadas, em
  `~/.cache/buteco-agents/suites-leves-fixo/`.
  **Feito:** api 8,5–9,2 s, workers 10,0–12,4 s, inbox 4,9–5,7 s; o Postgres pronto em 2,5–2,8 s nos três.
- [x] 0.5 (todos) Inventário por categoria, hoje em `docs/inventario-testes.md`, revisado com destino por fatia, `[vazio]` (28),
  `[conc]` (18) e o eixo do RabbitMQ do workers.
  **Feito:** 248 classes, A 96, B 129, C 1, D 22.
- [x] 0.6 (apps/api, apps/workers) POC descartável do reuso, no worktree `.claude/worktrees/poc-pg-compartilhado`, nunca
  commitada, mantida só como referência até a F2 começar; saídas em `~/.cache/buteco-agents/suites-leves-poc/`.
  **Feito** (tabela no design).
- [x] 0.7 (apps/api) Série baseline × POC alternada, 6 threads, mesmo regime, em
  `~/.cache/buteco-agents/suites-leves-rodadas/`, e uma rodada de diagnóstico da POC (conexões e CPU do servidor).
  **Feito:** três rodadas de cada lado, alternadas, todas APROVADAS com 6 threads: baseline 520,5 / 420,4 / 410,0 s, POC 328,7 / 326,5 / 333,7 s. As faixas não se sobrepõem e a CPU não explica a diferença: série conclusiva, −91,7 s na mediana. Diagnóstico: pico de 263 conexões em 145 bancos, CPU do contêiner com mediana de 19% (tabelas no design).
- [x] 0.8 (repo) Worktree `baseline-suites-leves` removido depois de a série estar no design; nenhum contêiner sobrando.
  **Feito.**

## 1. O texto (docs)

- [x] 1.1 (repo) A issue da change, com o texto de `rascunhos/issue.md` aprovado pelo dono; o número no topo do
  `proposal.md` (convenção 23).
  **Feito:** #352.
- [x] 1.2 (docs) `01-ARQUITETURA_E_CONVENCOES.md`, convenção 5: o texto da D1 do design, no lugar do item inteiro.
  **Feito.** Só a forma da abertura mudou em relação à D1: "Continua exigindo … todo teste" virou "Rodam contra …
  todos os testes", porque no `01` o texto fica sozinho; a D1 foi ajustada junto. O sentido não mudou.
- [x] 1.3 (docs) `01`, convenção 15: uma frase que aponta para a convenção 5 (teste que troca infraestrutura real por
  dublê, e classe de concorrência cuja fixture muda, são guarda novo).
  **Feito.**
- [x] 1.4 (docs) `docs/development.md`, "Rodar os testes": a régua da convenção 5 para quem escreve teste novo (reuso
  primeiro, banco próprio por classe, exceções ao template, o que exige motor real, as três formas de dublê, a porta
  proibida) e o caminho do inventário.
  **Feito** na revisão do apply, por decisão do dono: a subseção "Teste novo: infraestrutura real, reuso de contêiner
  e dublê", antes de "Rodadas intermediárias", com o caminho do inventário depois do archive.
- [x] 1.5 (docs) `02-HISTORICO_E_STATUS.md`: a entrada da change (o novo objetivo e por que mudou, a baseline com o
  estado, a série baseline × POC com a linha "`apps/api`: N rodadas, M inconclusivas, 6 threads", a decomposição da D4
  com [M] e [E] separados, a recusa da D8, a decisão de não criar portas) e os itens em aberto da D11.
  **Feito:** a entrada no fim do `02` e três itens em aberto antes de "Próximo passo".
- [x] 1.6 (repo) Issues, com o texto aprovado pelo dono: uma por fatia (F1, F2, F5, F3, F4), e uma
  para o achado "classes de host do workers fora da `WorkerHostCollection`" (convenção 23: achado vira issue). Os
  rascunhos ficam em `rascunhos/`.
  **Fatias feitas:** F1 #353, F2 #354, F5 #355, F3 #356, F4 #357, cada uma citando a #352, os critérios da seção 3 (e da
  4, para F2, F5 e F3) e a baseline própria na `main` do dia. Achado da `WorkerHostCollection`: #358 (não bloqueia nenhuma fatia; decisão logo depois da F5).
- [x] 1.7 (docs) `python3 scripts/check-docs.py` sem erro.

## 2. Fechamento

  **Feito:** "Integridade da documentação: OK".
- [x] 2.1 (repo) `openspec validate suites-dotnet-mais-leves --strict` sem erro.
- [x] 2.2 (repo) `git diff --stat` só com `01`, `02`, `docs/development.md` e `openspec/`. Nenhum arquivo de `apps/`,
  `libs/` ou `tests/`.
  **Feito:** `01`, `02`, `docs/development.md`, `docs/inventario-testes.md` (movido da change, design D14),
  `docs/README.md` e `openspec/`.
- [x] 2.3 (repo) `python3 scripts/selecionar-testes.py --passos`: o plano só com os dois de sempre (`check-docs.py` e os
  testes do script), porque só há docs e `openspec/`. Saída guardada junto da change.
  **Feito:** os dois de sempre, em `selecao-de-testes.txt`; os 12 testes dos scripts aprovados.
- [x] 2.4 (repo) Archive com sync (`test-infrastructure` nova), antes do PR. O worktree `poc-pg-compartilhado` sai quando
  a F2 começar (é a referência dela), com a POC registrada no design e nunca commitada.
  **Feito em 06/12/2026:** `openspec/specs/test-infrastructure/spec.md` criada pelo sync (9 requisitos, 26 cenários),
  e a change movida para `openspec/changes/archive/2026-12-06-suites-dotnet-mais-leves/`. O worktree `poc-pg-compartilhado`
  continua, como referência da F2 (#354).

## 3. Modelo obrigatório do `tasks.md` de cada fatia (não é tarefa desta change)

Toda fatia copia estes passos para o próprio `tasks.md`, com a lista de classes do design (D7) e do inventário:

- **Baseline** num `git worktree` destacado na `main` do dia, pelo `suite-leves.sh` (lock, CPU 100 e load < 8 na
  largada, `--no-build`): a suíte completa de cada app tocado e dos `tests/` que dependem dele, **saída completa em
  arquivo fora do diretório de sessão, sem `grep`/`head` no cano**; duração, casos, contêineres (`podman events`), CPU
  mínima e mediana, veredito assimétrico; no `apps/api`, as threads lidas do `.trx` (6, sem mudar o limite da #302).
  Lista de nomes por classe.
- **Conferência da frente das Ferramentas** (D10): branches abertas da #340–#349 no dia; nenhuma classe `[MCP]` migrada;
  para as `[MCP]` que derivam de uma fixture que a fatia muda, a escolha registrada (fixture antiga ou esperar).
- **Por classe migrada para dublê (F1, F4), o guarda da D5:** o defeito nomeado (a asserção decisiva do inventário),
  reintroduzido como mudança mínima e listado no log; reprova com o dublê; revertido pela cópia com `sha256` conferido,
  passa. Verde com o defeito → a classe volta ao motor real e vai para "O que o apply mudou".
- **Para as classes de gatilho e a C da F1, o guarda do caminho do consumidor:** um defeito na entrega do
  `TaskJobConsumer` ao `AgentExecutionService`, e a `TaskJobConsumerTests` reprova.
- **Para toda classe `[conc]` cuja fixture a fatia muda (F1, F2, F3, F5):** o mesmo guarda da D5 com a fixture nova (a
  tabela da D5 diz o defeito de cada uma).
- **Para o reuso (F2, F3, F5):**
  - a varredura do estado do servidor (roles, `ALTER SYSTEM`, `ALTER DATABASE`, `CREATE EXTENSION`, `pg_locks`,
    `pg_stat_activity`, `pg_terminate_backend`, `set_config`, parâmetros `-c` da fixture) nos projetos de teste e no
    código que eles sobem, na baseline e no fechamento, saída guardada; todo achado filtrado pelo banco ou fora do
    servidor compartilhado;
  - a revalidação, pela convenção 15, de cada guarda que lê o servidor, com o filtro pelo próprio banco, e os cenários
    do lock de outro banco e da mesma chave em dois bancos;
  - as exceções `[vazio]` do inventário recebendo banco vazio, e o teste da fixture que afirma o banco de migration
    sem `__EFMigrationsHistory`; a lista das classes que recebem banco vazio comparada à do inventário no fechamento;
  - o pico de conexões do servidor compartilhado amostrado numa rodada à parte, e `max_connections` no padrão da imagem
    quando o pico couber com folga (metade), ou o valor escolhido registrado com o pico ao lado;
  - a duração das classes de prazo (`DelegationTimeout_*`, as de `Command Timeout` curto) comparada com a baseline.
- **Par e nomes:** a lista de casos por nome da baseline igual à do fechamento; cada par "com item"/"sem item" do
  inventário presente com os dois lados.
- **Fechamento:** a suíte completa de cada app tocado e dos `tests/` dependentes, **em rodadas alternadas com a
  baseline** (no mínimo três de cada no `apps/api`), saída completa em arquivo; a tabela baseline × fechamento por
  rodada (duração, contêineres, CPU mínima e mediana, veredito, threads no api); a comparação com o ganho projetado na
  D4, com o desvio explicado. Rodada com reprovação e CPU abaixo de 100 é inconclusiva e se repete; série cuja diferença
  o regime de CPU explica é registrada como inconclusiva.
- **Interseção nova** com a frente das Ferramentas achada durante a fatia é registrada no `design.md` dela e na issue.

## 4. Critérios de aceite da F2 (não são tarefas desta change; a F2 os copia para o `tasks.md` dela)

A F2 só fecha com os quatro. F5 e F3 herdam os três primeiros, porque usam o mesmo arquivo de `tests/Shared/` (design,
D13).

- **Pool e banco desfeitos por classe:** no fim de cada classe, o pool da connection string dela é fechado
  (`NpgsqlConnection.ClearPool`) e o banco é apagado (`DROP DATABASE … WITH (FORCE)`). Um teste da própria fixture
  afirma que, terminada a classe, o banco dela não existe mais no servidor e nenhuma conexão aponta para ele
  (cenário "Banco e pool desfeitos no fim da classe" da spec).
- **Pico de conexões medido de novo, `max_connections` fixado por ele:**
  - numa rodada à parte com o amostrador (`leves-diag.sh`), o pico de conexões de cliente e de bancos abertos ao mesmo
    tempo;
  - `max_connections` no **padrão da imagem (100)** se o pico couber em 50; senão, o menor valor que deixe o pico em no
    máximo metade, escrito no `design.md` da F2 com o pico e a folga ao lado;
  - **1000 (o valor da POC) não é aceito como final sem essa medida.**
- **`IdentityTokenPruneQueryPlanTests` em contêiner próprio** (design, D6.6): sai da `MigrationPostgresCollection` quando
  a coleção for ao servidor compartilhado e ganha fixture só dela, com banco vazio. Conferência: rodada com
  `BUTECO_MEDICAO=1` da classe sozinha, aprovada, saída guardada. A decisão já está no inventário. Provar a estabilidade
  no servidor compartilhado, no lugar disso, só com rodadas repetidas sob a suíte inteira, registradas, e o inventário
  atualizado.
- **A série alternada de fechamento** (seção 3) com `max_connections` no valor final, não no da POC.
- **O seletor conhece o arquivo vinculado:**
  - `scripts/selecionar-testes.py` mapeia o arquivo novo de `tests/Shared/` para toda suíte que o vincula por
    `<Compile Include … Link>`: api e workers (F2, F5) e, na F3, inbox e os `tests/` que passarem a usá-lo. O modelo é o
    `LEITOR_NGINX_DOTNET`.
  - Um teste do próprio seletor, em `scripts/tests/test_selecionar_testes.py`, prova o mapeamento: mudar só esse arquivo
    seleciona cada suíte que o vincula, e nenhuma outra.
  - Cada fatia que acrescenta um vínculo acrescenta a suíte ao teste.
- **O arquivo vinculado não conhece app nenhum:**
  - nenhum tipo de app (`DbContext`, migrações, opções, `using` de namespace de app);
  - cada app injeta por parâmetro a migração do template (um delegado que recebe a connection string do banco-template)
    e a imagem.
  - **Critério:** o mesmo arquivo compila, sem alteração, nos projetos de teste do api e do workers (e do inbox na F3).
    O `git diff` da fatia que acrescenta o segundo vínculo não toca o arquivo, ou, se tocar, a mudança é recompilada
    nos dois.


# test-infrastructure Specification

## Purpose

O que as suítes .NET com contêiner (`apps/api`, `apps/workers`, `apps/inbox` e `tests/`) rodam contra Postgres e RabbitMQ reais, como o reuso de servidor preserva o isolamento entre classes, o que aceita dublê e o que uma troca de infraestrutura de teste precisa provar. É a forma verificável da convenção 5 do `01-ARQUITETURA_E_CONVENCOES.md`; o inventário por classe fica em `docs/inventario-testes.md`. Definida pela change `suites-dotnet-mais-leves` (#352).
## Requirements
### Requirement: Asserção que depende do motor roda contra o motor real
Todo teste das suítes .NET de `apps/api`, `apps/workers`, `apps/inbox` e `tests/` cuja asserção depende de comportamento do Postgres ou do RabbitMQ (a lista da convenção 5 do `01-ARQUITETURA_E_CONVENCOES.md`: concorrência otimista, índice único e a recuperação do 23505, `CHECK`, FK e cascata, coluna gerada, `jsonb` e conversões do Npgsql, `pgvector`, SQL cru e SQL emitido, transação, locks consultivos, collation, migrations e espelho de schema, acordo entre apps, semântica do broker) SHALL rodar contra Postgres e RabbitMQ reais. Uma classe com ao menos um caso assim SHALL manter, para a classe inteira, o motor de que essa asserção depende e toda infraestrutura que algum caso da classe usa, mesmo só como gatilho. Infraestrutura que nenhum caso da classe usa MAY sair, pela forma "deixar de subir o broker que nenhuma asserção usa". Fora isso, a única mudança de infraestrutura admitida para ela é o reuso de servidor do requisito "Reuso de servidor com banco próprio por classe".

#### Scenario: Classe A não recebe dublê
- **WHEN** uma change troca a infraestrutura de uma classe de teste por dublê, por publisher em memória ou pela chamada direta da entrada do serviço
- **THEN** a classe não está na categoria A do inventário dos testes (`docs/inventario-testes.md`)

#### Scenario: Um caso A segura a classe
- **WHEN** uma classe tem um único caso cuja asserção depende do motor e os demais não
- **THEN** a classe continua com o motor real enquanto esse caso estiver nela

#### Scenario: Classe A deixa de subir o broker que nenhum caso usa
- **WHEN** uma classe A cuja asserção depende do Postgres sobe um RabbitMQ que nenhum caso dela acessa
- **THEN** a classe pode rodar numa fixture só de Postgres, e continua com o Postgres real

#### Scenario: Classe A mantém o broker que usa como gatilho
- **WHEN** uma classe A usa o RabbitMQ só como gatilho de entrada
- **THEN** a classe continua subindo o RabbitMQ real e não passa a chamar a entrada do serviço direto

### Requirement: Reuso de servidor com banco próprio por classe
Quando várias classes de teste compartilham um servidor Postgres, cada classe SHALL receber um banco próprio, criado para ela e nunca dividido com outra classe, copiado de um template migrado pelo mesmo assembly no início do processo. No fim de cada classe, o host dela SHALL ser descartado antes do banco, e o banco dela SHALL ser apagado com `DROP DATABASE … WITH (FORCE)`, que encerra as sessões que ainda apontem para ele: o descarte do host e o `NpgsqlConnection.ClearPool` não fecham as conexões do pool que o EF monta com o `UseVector()`. A garantia contra conexão acumulada SHALL ser o pico medido de conexões de cliente, refeito quando a fixture mudar. O servidor compartilhado SHALL manter a configuração do contêiner que substitui, salvo valor justificado por medida registrada na change que o adotar; `max_connections` SHALL ficar no padrão da imagem quando o pico medido de conexões couber na metade dele.

#### Scenario: Duas classes não dividem banco
- **WHEN** duas classes de teste rodam no mesmo processo com o servidor compartilhado
- **THEN** cada uma lê e grava num banco cujo nome nenhuma outra classe recebeu

#### Scenario: Host descartado e banco apagado com FORCE no fim da classe
- **WHEN** uma classe de teste que usou o servidor compartilhado termina, e o pool que o EF monta com o `UseVector()` ainda guarda conexões abertas para o banco dela depois do descarte do host e do `ClearPool`
- **THEN** o `DROP DATABASE … WITH (FORCE)` encerra essas sessões, o banco dela não existe mais no servidor e nenhuma conexão de cliente aponta para ele

#### Scenario: O servidor compartilhado mantém a configuração
- **WHEN** a fixture do servidor compartilhado sobe o contêiner com um parâmetro de servidor diferente do padrão da imagem (por exemplo `max_connections`)
- **THEN** a change que adotou o reuso registra, ao lado do valor, o pico medido com os bancos apagados por classe e a folga escolhida

#### Scenario: max_connections volta ao padrão quando o pico cabe
- **WHEN** o pico de conexões de cliente medido numa rodada da suíte inteira, com os bancos apagados por classe, é no máximo 50
- **THEN** o servidor compartilhado sobe com o `max_connections` padrão da imagem (100)

#### Scenario: Valor da POC não fica sem medida
- **WHEN** a fixture sobe o servidor com `max_connections=1000`
- **THEN** a change registra um pico medido que exige esse valor com a folga declarada, ou o valor é trocado pelo menor que a medida justifica

### Requirement: Teste que afirma tempo de execução no Postgres não divide servidor
Todo teste cuja asserção depende do tempo de execução de um comando no Postgres (por exemplo `EXPLAIN ANALYZE` abaixo de um limite) SHALL rodar num servidor só dele, salvo se a change que o levar a um servidor compartilhado registrar rodadas repetidas da suíte inteira em que o tempo ficou estável, e o inventário registrar a decisão. Teste que afirma só a forma do plano (nós, relações e índices do `EXPLAIN`), e não tempo, não está sujeito a este requisito.

#### Scenario: O teste de forma do plano do prune roda no servidor compartilhado
- **WHEN** a suíte do `apps/api` roda com o servidor compartilhado, sem nenhuma variável de ambiente
- **THEN** a `IdentityTokenPruneQueryPlanTests` roda no banco próprio copiado do template, e nenhuma asserção dela depende de tempo de execução

### Requirement: Teste não altera nem lê o servidor fora do próprio banco
Num servidor compartilhado, nenhum teste SHALL alterar estado do servidor (roles, configuração do servidor, extensão fora do template, `template1`), e todo teste que lê ou age sobre estado do servidor (`pg_locks`, `pg_stat_activity`, `pg_terminate_backend`) SHALL restringir a leitura ou a ação ao próprio banco.

#### Scenario: Lock de outra classe não satisfaz o guarda
- **WHEN** outra classe, em outro banco do mesmo servidor, segura um lock consultivo que espera
- **THEN** o guarda que espera um lock não concedido no próprio banco continua esperando, e não segue por causa do lock da outra classe

#### Scenario: A mesma chave de lock em dois bancos não se bloqueia
- **WHEN** um banco do servidor segura o `pg_advisory_xact_lock` da chave do anel de chaves e um host sobe com outro banco do mesmo servidor
- **THEN** o anel do segundo host carrega sem esperar o lock do primeiro banco

#### Scenario: O término de conexão não alcança outra classe
- **WHEN** um teste encerra a conexão que segura um lock consultivo
- **THEN** só são encerradas conexões do banco desse teste

#### Scenario: Estado do servidor não é alterado por teste
- **WHEN** a change que adota o reuso varre os projetos de teste e o código que eles sobem, na baseline e no fechamento, por alteração ou leitura de estado do servidor
- **THEN** cada ocorrência está restrita ao próprio banco ou a classe dela não usa o servidor compartilhado, e a saída da varredura fica guardada com a change

### Requirement: Migrations e acordo entre apps partem do schema vazio
Toda classe que afirma a cadeia de migrations a partir do zero, o estado anterior a uma migração, ou o acordo entre apps com as migrations reais (as marcadas `[vazio]` no inventário dos testes, `docs/inventario-testes.md`, e as que vierem depois com o mesmo motivo) SHALL receber banco vazio, nunca o template, mesmo quando usar o servidor compartilhado. O template SHALL ser alcançável só pelo caminho da fixture que migra no início.

#### Scenario: Banco de migration parte vazio
- **WHEN** um teste de migration pede o banco à fixture de migration no servidor compartilhado
- **THEN** o banco entregue não tem a tabela `__EFMigrationsHistory` nem nenhuma tabela do schema

#### Scenario: Classe que precisa do banco sem migrar reprova com o template
- **WHEN** a `IdentityKeyRingGateTests` recebe um banco já migrado
- **THEN** o caso que afirma o 503 antes da migração reprova

### Requirement: Dublê só nas formas aceitas
Um teste que deixa de usar o Postgres ou o RabbitMQ real SHALL usar uma destas formas, e só elas: deixar de subir o broker que nenhuma asserção usa; chamar a entrada pública que o consumidor chamaria, ou um publisher em memória atrás de uma porta que já existe em produção, quando o broker é só gatilho ou transporte; EF Core InMemory, só para entidade sem nenhum item da lista da convenção 5 e para fluxo sem `ExecuteUpdate`, `ExecuteDelete`, SQL cru ou transação explícita; ou nenhuma infraestrutura, quando a lógica é pura. Nenhuma interface ou porta SHALL ser criada no código de produção com o teste como único consumidor.

#### Scenario: Entidade com item A não vai para o InMemory
- **WHEN** a entidade alcançada pelo fluxo do teste tem índice único, `CHECK`, FK, coluna gerada, token de concorrência ou `jsonb`, ou o fluxo usa `ExecuteUpdate`, `ExecuteDelete`, SQL cru ou transação
- **THEN** o teste não usa EF Core InMemory

#### Scenario: Transporte trocado só com o caminho do consumidor guardado
- **WHEN** uma classe deixa de publicar no RabbitMQ real e passa a chamar a entrada do serviço ou um publisher em memória
- **THEN** existe uma classe com broker real que exercita o caminho do consumidor ao serviço, e um defeito reintroduzido nesse caminho a faz reprovar

#### Scenario: Sem porta nova para teste
- **WHEN** um teste só migraria para dublê com uma interface nova no código de produção
- **THEN** o teste continua com o motor real

### Requirement: Troca de infraestrutura prova que o teste ainda pega o defeito
Toda classe que troca o motor real por dublê SHALL ser validada como guarda novo (convenção 15) antes de a troca ficar: o defeito que a asserção decisiva protege é reintroduzido como mudança mínima, a classe com o dublê reprova, e revertido o defeito ela passa. Toda classe A de concorrência (marcada `[conc]` no inventário) cuja fixture muda (servidor compartilhado, fixture sem broker, outro pool) SHALL passar pelo mesmo protocolo com a fixture nova. Uma classe que passa com o defeito SHALL voltar à infraestrutura anterior. A exceção é o guarda que já era fraco: se o mesmo defeito, reintroduzido na infraestrutura anterior (discriminação no worktree da baseline, no mesmo protocolo), também passa, a classe SHALL ficar na infraestrutura nova e o guarda fraco SHALL ser registrado como item em aberto no `02-HISTORICO_E_STATUS.md`.

#### Scenario: Com o defeito, reprova
- **WHEN** o defeito protegido pela asserção decisiva da classe é reintroduzido e a classe roda com o dublê
- **THEN** ao menos um caso da classe reprova

#### Scenario: Concorrência provada na troca de fixture
- **WHEN** uma classe marcada `[conc]` passa a rodar no servidor compartilhado ou numa fixture sem broker, e o defeito de concorrência que ela protege é reintroduzido
- **THEN** ao menos um caso da classe reprova com a fixture nova

#### Scenario: Verde com o defeito volta à infraestrutura anterior
- **WHEN** a classe com a infraestrutura nova passa com o defeito reintroduzido
- **THEN** a troca é desfeita e a classe roda como antes

#### Scenario: Verde com o defeito também na infraestrutura anterior não volta
- **WHEN** um caso da classe passa com o defeito reintroduzido na infraestrutura nova, e a discriminação no worktree da baseline, com a infraestrutura anterior e o mesmo defeito, também passa (por exemplo a `KnowledgeDocumentCatalogTests.TwoConcurrentSweeps_PublishEachRequestExactlyOnce` sem o `FOR UPDATE SKIP LOCKED` da varredura, verde 3/3 no servidor compartilhado e 3/3 no contêiner próprio, com o par determinístico reprovando 3/3 nos dois)
- **THEN** a classe fica na infraestrutura nova, e o guarda fraco vira item em aberto no `02-HISTORICO_E_STATUS.md`

### Requirement: A migração não perde caso nem par
Uma classe migrada para dublê ou para fixture compartilhada SHALL manter os mesmos casos, com os mesmos nomes, e todo par "com item"/"sem item" (ou vazio) SHALL continuar com os dois lados.

#### Scenario: Mesmos nomes antes e depois
- **WHEN** a lista de casos da classe na baseline da fatia é comparada, por nome, com a do fechamento
- **THEN** as duas listas são iguais

#### Scenario: O par continua par
- **WHEN** um caso "com item" da classe tem o par "sem item" na baseline
- **THEN** os dois casos existem e passam no fechamento

### Requirement: Fechamento da fatia mede contra a baseline
Toda change que trocar infraestrutura de teste SHALL registrar, na baseline e no fechamento de cada suíte afetada, a saída completa em arquivo, a duração, o número de casos aprovados, reprovados e ignorados, o número de contêineres iniciados por imagem e a CPU mínima e mediana pela medida da máquina em que roda (o `CPU_Speed_Limit` no macOS; numa máquina sem ele, a medida que a change declarar, com a fonte), e, para o `apps/api`, as threads efetivas lidas do `.trx` e o veredito da regra assimétrica; baseline e fechamento SHALL rodar em rodadas alternadas no mesmo regime e na mesma máquina, e uma série que o regime de CPU não deixe separar SHALL ser registrada como inconclusiva. A definição de rodada comparável SHALL ser registrada no design da change antes da primeira rodada da série, com dois critérios que valem do início ao fim da rodada: o de CPU, com o limiar, e o de contêineres, só os da própria suíte iniciados na janela; junto dela SHALL ficar o mínimo de rodadas comparáveis por lado e a regra para mudança na `main` durante a série. A fatia SHALL fechar com as próprias suítes sem nenhum caso reprovado e sem nenhum ignorado.

#### Scenario: A duração é comparada no mesmo registro
- **WHEN** a fatia fecha
- **THEN** o registro traz, por suíte e por rodada, a duração e os contêineres da baseline e do fechamento lado a lado, com a CPU de cada rodada

#### Scenario: Série sem separação é inconclusiva
- **WHEN** as durações da baseline e do fechamento se sobrepõem e a CPU das rodadas difere a ponto de explicar a diferença
- **THEN** o registro diz que a série é inconclusiva, em vez de atribuir o ganho à fatia

#### Scenario: Rodada fora do critério não entra na faixa
- **WHEN** uma rodada da série fica abaixo do limiar de CPU registrado antes da série, ou a janela dela tem contêiner iniciado que não é da própria suíte
- **THEN** a rodada fica registrada com o motivo, fora da faixa comparável, e a série continua alternando até o mínimo de rodadas comparáveis por lado

#### Scenario: Critério não muda depois do resultado
- **WHEN** a série do fechamento já começou
- **THEN** o limiar de CPU, a regra de contêineres e o mínimo de rodadas são os registrados antes dela, e nenhuma rodada é acrescentada ou retirada para desfazer uma sobreposição

#### Scenario: A fatia não fecha com ignorado nem com reprovado
- **WHEN** uma suíte da fatia tem, no fechamento, um caso reprovado ou um caso ignorado
- **THEN** a fatia não fecha, e a baseline da mesma suíte registra os reprovados e os ignorados que já existiam

### Requirement: Entrada direta no lugar do broker preserva a mensagem do fio
Um teste do `apps/workers` que troca o RabbitMQ usado só como gatilho ou transporte pela entrada pública do serviço (`AgentExecutionService.ExecuteAsync`) ou por um publisher em memória atrás do `ITaskJobPublisher` SHALL entregar ao serviço o `TaskJobMessage` depois da mesma serialização e desserialização JSON que o `RabbitMqTaskJobPublisher` e o `TaskJobConsumer` fazem, com as mesmas opções. O publisher em memória SHALL ser criado por caso, SHALL aguardar no fim do caso toda execução que despachou, e no modo de retenção SHALL guardar o job sem executá-lo.

#### Scenario: Campo da mensagem que só existe no fio continua exercitado
- **WHEN** a `PushNotificationEndToEndTests` entra pela chamada direta com um `PushNotificationConfig` na mensagem
- **THEN** o serviço recebe a configuração desserializada do JSON, e com o `PushNotificationConfig` do `TaskJobMessage` do workers marcado `[JsonIgnore]` (defeito temporário que só a ida e volta JSON revela) a classe reprova

#### Scenario: Execução despachada não sobrevive ao caso
- **WHEN** um caso da `AgentDelegationExecutionTests` termina com um job despachado pelo publisher em memória ainda em execução
- **THEN** o caso aguarda essa execução antes de descartar os hosts, e nenhum caso seguinte vê estado dela

#### Scenario: Target retido nunca é executado
- **WHEN** um caso de uma instância só usa o publisher em memória no modo de retenção
- **THEN** a task do Target fica em `submitted` com o job guardado, e o Source termina pelo prazo da delegação, como com um slot ocupado no broker

### Requirement: Fixture do servidor compartilhado em arquivo vinculado, sem tipo de app e conhecida pelo seletor
O código do servidor Postgres compartilhado pelas suítes .NET SHALL morar num único arquivo de `tests/Shared/`, incluído em cada projeto de teste que o usa por `<Compile Include … Link>`, sem referência a nenhum tipo, namespace ou opção de app; a imagem e a migração do template SHALL chegar por parâmetro do app. O banco do template SHALL ser alcançável só pelo pedido de banco do template, e o banco vazio SHALL partir do `template1`. O `scripts/selecionar-testes.py` SHALL selecionar, para uma mudança só nesse arquivo, a suíte completa de cada projeto que o vincula e nenhuma outra suíte .NET, e um teste do próprio seletor SHALL provar isso para cada projeto que o vincula.

#### Scenario: O arquivo compila sem tipo de app
- **WHEN** o arquivo do servidor compartilhado é vinculado ao projeto de teste de um app
- **THEN** ele compila sem alteração, e nenhuma linha dele cita `DbContext`, migration, opção ou namespace de app

#### Scenario: Mudança só no arquivo seleciona quem o vincula
- **WHEN** o diff de uma change toca só o arquivo do servidor compartilhado
- **THEN** o plano do seletor roda a suíte completa de cada projeto de teste que o vincula, e não roda a de projeto que vincula só outro arquivo de `tests/Shared/`

#### Scenario: Arquivo do servidor ausente faz o plano falhar
- **WHEN** o arquivo do servidor compartilhado não existe no caminho que o seletor conhece
- **THEN** o seletor falha nomeando o arquivo, em vez de seguir sem o passo

### Requirement: Servidor compartilhado órfão é removido no início do processo seguinte
O servidor Postgres compartilhado SHALL subir com rótulos que identificam o processo dono: o PID, o instante de início do processo e a máquina. Antes de subir o próprio servidor, o processo de teste SHALL remover os contêineres com o rótulo do servidor compartilhado cujo dono, na mesma máquina, não é mais um processo vivo com aquele PID e com o instante de início dentro de uma tolerância declarada na change (±1 s, porque duas leituras do instante do mesmo processo podem diferir). Contêiner com dono vivo, de outra máquina, ou sem os rótulos do dono SHALL ficar, e o processo SHALL registrar no log de teste quantos achou e quantos removeu. A correção SHALL valer qualquer que seja o jeito como o processo anterior terminou, sem depender do descarte no fim do processo.

#### Scenario: O servidor de um processo que terminou é removido
- **WHEN** existe um contêiner com o rótulo do servidor compartilhado cujo PID dono, nesta máquina, não é de nenhum processo vivo
- **THEN** o processo de teste seguinte o remove antes de subir o próprio servidor

#### Scenario: O servidor de um processo vivo fica
- **WHEN** duas suítes rodam ao mesmo tempo na mesma máquina, cada uma com o próprio servidor compartilhado
- **THEN** a limpeza de uma não remove o servidor da outra, e as duas terminam com os próprios bancos

#### Scenario: Outra leitura do instante do mesmo processo não o torna órfão
- **WHEN** o rótulo do dono traz o PID de um processo vivo e um instante de início que difere do lido agora por menos que a tolerância
- **THEN** o servidor fica

#### Scenario: PID reaproveitado não protege o órfão
- **WHEN** o PID dono de um servidor órfão pertence agora a outro processo, com instante de início fora da tolerância
- **THEN** o servidor é removido como órfão

#### Scenario: Contêiner sem dono registrado não é removido
- **WHEN** existe um contêiner com o rótulo do servidor compartilhado e sem os rótulos do dono
- **THEN** a limpeza não o remove, e o conta no log

### Requirement: A suíte padrão não tem caso ignorado
Nenhum caso de teste do repositório SHALL ser ignorado na suíte padrão, nem por `Skip` condicional a variável de ambiente, credencial ou categoria. Medição de tempo e conferência contra serviço externo real SHALL ficar fora da suíte, como roteiro em `docs/`, com as variáveis de que precisam e o formato da saída, sem conteúdo de arquivo nem chave. A prova de que uma suíte não tem ignorado SHALL ser a contagem de ignorados do resultado da rodada (`.trx`, JUnit ou `unittest`), e não só o levantamento por texto.

#### Scenario: Levantamento por texto vazio
- **WHEN** o `scripts/medicao/ignorados.sh` roda sobre a árvore
- **THEN** não acha nenhuma linha e sai com código 0

#### Scenario: Rodada com ignorado reprova
- **WHEN** as suítes `apps/api`, `apps/connectors` e `scripts/` rodam pelo `scripts/medicao/suite.sh --ignorado-reprova`
- **THEN** cada passo sai com código 0, com zero reprovados e zero ignorados na linha `contagem:`

### Requirement: Forma do plano das consultas do prune afirmada sempre
A suíte do `apps/api` SHALL afirmar, sem variável de ambiente, a forma do plano das quatro consultas que o prune e a revogação de tokens emitem pelos managers do OpenIddict: o lote do `PruneAsync` de tokens, o do de autorizações, a revogação por autorização e a revogação por subject. Para cada uma, o plano SHALL conter os índices esperados, e SHALL NOT conter `Seq Scan` em `openiddict_tokens` ou `openiddict_authorizations` fora dos dois nós aceitos e nomeados no teste: o lado de fora do `Hash Semi Join` do lote do prune de tokens, em `openiddict_tokens`, e a varredura de `openiddict_authorizations` no lote do prune de autorizações. A quantidade de linhas SHALL ser a menor em que, com `ANALYZE`, a forma das quatro consultas é a mesma medida com 150.000 tokens.

#### Scenario: Índice ausente reprova
- **WHEN** a migração deixa de criar o `IX_openiddict_tokens_AuthorizationId` ou o `IX_openiddict_tokens_ApplicationId_Status_Subject_Type`
- **THEN** o caso do plano reprova, nomeando a consulta e o nó que mudou

#### Scenario: Seq Scan novo reprova
- **WHEN** uma das revogações passa a varrer `openiddict_tokens` ou `openiddict_authorizations` por `Seq Scan`
- **THEN** o caso do plano reprova

#### Scenario: Seq Scan aceito não reprova
- **WHEN** o lote do prune de tokens varre `openiddict_tokens` no lado de fora do `Hash Semi Join`, ou o do prune de autorizações varre `openiddict_authorizations`
- **THEN** o caso do plano aprova, porque esses dois nós são os aceitos e nomeados

### Requirement: Lógica pura não sobe host nem banco próprio
Uma classe de teste cuja asserção decisiva depende só de lógica pura (constante, conversor do modelo do EF, opções compostas pelo registro real, header ou rota do pipeline, lista de rotas contra o `nginx.conf`) SHALL rodar sem host e sem banco quando a lógica é alcançável sem mudar o código de produção, compondo o registro real do serviço ou o modelo do `DbContext` sem conexão. Quando a lógica só é alcançável pelo host montado, a classe SHALL usar o host compartilhado de composição do app (no `apps/api`, a `ApiHostCompositionCollection`) em vez de um host e um banco próprios, desde que nenhum caso dela afirme estado de banco. Infraestrutura que nenhum caso da classe usa, como um broker, SHALL sair também da classe que não é A. Quando a lógica só é alcançável pelo host real, mas nenhum caminho da asserção toca o banco, a classe SHALL poder subir o host com um endereço de banco que recusa conexão, em vez de um banco; esse endereço não é dublê, porque nenhum dado passa por ele. Quando um caso de lógica pura divide a classe com um caso que usa banco, a classe SHALL deixar de ter o ciclo de vida do banco, e o caso que usa banco SHALL criar e descartar o próprio, em vez de o caso de lógica pura mudar de classe. Nenhuma dessas mudanças SHALL mudar código de produção, e os casos SHALL manter os nomes da baseline.

#### Scenario: Constantes compostas sem host
- **WHEN** a classe afirma valores das opções do servidor OpenIddict que o registro real do emissor define
- **THEN** ela compõe essas opções pelo registro real, sem o configurer do anel de chaves, e não sobe host, contêiner nem banco

#### Scenario: Conversor lido do modelo
- **WHEN** a classe afirma a leitura de uma coluna por um conversor do EF
- **THEN** ela usa o conversor da propriedade no modelo do `DbContext`, montado sem conexão, e não sobe banco

#### Scenario: Composição do host no host compartilhado
- **WHEN** a asserção só é alcançável pelo host montado e nenhum caso da classe afirma estado de banco
- **THEN** a classe roda na coleção do host compartilhado de composição, sem host nem banco próprios

#### Scenario: Classe que grava estado afirmado não entra no host compartilhado
- **WHEN** um caso da classe afirma o que leu do banco depois de gravar
- **THEN** a classe mantém host e banco próprios, e só perde a infraestrutura que nenhum caso usa

#### Scenario: Broker que nenhum caso usa sai
- **WHEN** a fixture da classe sobe um RabbitMQ que nenhum caso acessa
- **THEN** a classe passa a uma fixture sem o broker, com o mesmo Postgres

#### Scenario: Extraída prova o guarda
- **WHEN** a classe sai do host próprio, do banco ou da fixture com broker, e o defeito que a asserção decisiva protege é reintroduzido no código de produção, ou no código da fixture quando é a própria fixture que a classe protege
- **THEN** ao menos um caso nomeado da classe reprova nas três rodadas com o defeito, com CPU 100 do início ao fim, e aprova nas três com o defeito revertido; se aprovar com o defeito, a classe volta à fixture anterior

#### Scenario: Host real com banco que recusa conexão
- **WHEN** a asserção só é alcançável pelo host real e nenhum caminho dela toca o banco, como uma rota anônima sem check de banco ou um log de boot escrito antes de os serviços de fundo começarem
- **THEN** a classe sobe o host com um endereço de banco que recusa conexão, sem fixture de banco, e um caminho que passasse a ler o banco faria o caso reprovar

#### Scenario: Caso de lógica pura não muda de classe
- **WHEN** um caso de lógica pura está numa classe cujo ciclo de vida cria banco para todos os casos, e outro caso da mesma classe usa o banco
- **THEN** a classe deixa de ter o ciclo de vida do banco, o caso que usa banco cria e descarta o próprio, e os dois casos mantêm o nome

### Requirement: Guarda fraco sai com o defeito provado
Um caso registrado como guarda que passa com o defeito que deveria pegar (item em aberto no `02-HISTORICO_E_STATUS.md`) SHALL ter uma de três saídas, com a escolha e o motivo no design da change e no `02`. A primeira é tornar o caso discriminante sem mudar código de produção: forçar o interleaving que a corrida precisaria, por um ponto de espera do próprio teste com prazo, ou trocar a conexão do caso para uma em que o efeito do defeito fique visível. A segunda é escrever um caso novo que reprove com o defeito, quando nenhum caso existente pode vê-lo. A terceira é remover o caso, aceita só quando outro caso nomeado já reprova com o mesmo defeito, provado pelo `scripts/medicao/guarda.py`. Todo caso alterado ou novo SHALL reprovar com o defeito em 3 de 3 rodadas válidas e aprovar revertido em 3 de 3, com CPU 100 do início ao fim e sem `--blame-hang-timeout`. Um caso alterado SHALL manter o nome da baseline. Uma troca de nome SHALL ter o motivo registrado, e o `compare-trx.py` contra a baseline SHALL mostrar exatamente a troca.

#### Scenario: Corrida que não acontecia passa a acontecer
- **WHEN** um caso de duas instâncias passa com o lock removido porque a segunda instância só consulta depois do commit da primeira
- **THEN** o caso segura a primeira dentro da transação, por um ponto de espera do próprio teste com prazo, até a segunda terminar, e reprova com o lock removido em 3 de 3 rodadas

#### Scenario: Efeito escondido pelo pool fica visível
- **WHEN** o reset de sessão do pool desfaz o efeito do defeito antes da asserção
- **THEN** o caso usa uma conexão exclusiva sem o reset, e a asserção vê o efeito do defeito

#### Scenario: Defeito que nenhum caso enxerga
- **WHEN** o defeito só muda um efeito que nenhum caso afirma, e não há outro caso nomeado que o pegue
- **THEN** entra um caso novo que afirma esse efeito, e o `compare-trx.py` mostra só a adição dele

#### Scenario: Remoção sem outro guarda é recusada
- **WHEN** a saída proposta é remover o caso, e nenhum outro caso nomeado reprova com o mesmo defeito pelo `guarda.py`
- **THEN** o caso não é removido

### Requirement: Espera sobre caminho de produção tem prazo
Um caso de teste que espera uma chamada a código de produção que pode entrar em laço com um defeito (uma retentativa ou recursão sobre uma exceção do banco) SHALL esperar com prazo. O token passado à chamada é cancelado no prazo, e o estouro vira uma falha do próprio caso que nomeia a chamada. O defeito SHALL fazer o caso reprovar dentro da rodada, sem `--blame-hang-timeout` e sem que um tempo limite externo mate o processo de teste. O prazo não SHALL ser aumentado sem causa medida.

#### Scenario: Laço vira falha nomeada
- **WHEN** o índice único parcial de `pending_dispatches` perde o filtro, e a recepção da segunda mensagem entra na recursão do 23505
- **THEN** a espera estoura no prazo, o caso reprova com uma falha que nomeia a recepção, e a suíte segue para o próximo caso

#### Scenario: Prazo não muda o caso verde
- **WHEN** o código de produção está correto
- **THEN** cada recepção termina muito antes do prazo, e o caso aprova como na baseline

### Requirement: Captura do SQL emitido conta só a ação medida
A captura de comandos SQL de um teste do `apps/api` (`EmittedSqlCapture.CaptureAsync`) SHALL contar só os comandos da
ação medida:
- **os emitidos no fluxo da própria ação**, inclusive a chamada direta a um serviço;
- **os emitidos dentro de uma requisição HTTP** feita durante a ação.

Um comando que um serviço em segundo plano do mesmo host executa enquanto a janela está aberta, como o aquecimento do
emissor ou uma varredura, SHALL ficar de fora. Isso vale sem depender de tempo nem de a CPU estar livre.

O guarda é um caso que força um comando de fundo dentro da janela. Ele SHALL reprovar com a captura do host inteiro e
aprovar com a correção, em 3 de 3 rodadas cada, provado pelo `scripts/medicao/guarda.py` com CPU 100.

#### Scenario: Comando de fundo dentro da janela fica de fora
- **WHEN** o catálogo de clientes do emissor sincroniza num fluxo sem contexto de execução do teste e sem requisição HTTP,
  dentro da janela de uma captura que mede o `GET /knowledge-bases/indexing-summary`
- **THEN** a captura devolve só os 2 comandos da requisição, e nenhum comando do catálogo

#### Scenario: Chamada direta no fluxo da ação continua contada
- **WHEN** a ação capturada chama um serviço direto, sem requisição HTTP, como a varredura de pedidos de indexação ou a
  limpeza de tokens
- **THEN** os comandos da chamada aparecem na captura

#### Scenario: Captura do host inteiro é pega pelo guarda
- **WHEN** a captura volta a contar todo comando do host com a janela aberta
- **THEN** o caso de guarda reprova em 3 de 3 rodadas

### Requirement: Asserção de relógio real tem folga medida
Toda asserção sobre tempo decorrido em relógio real e todo prazo de espera de um teste .NET SHALL ter folga medida.
Isso cobre o prazo escrito no caso e também a espera de fixture.

- **A folga:** o limite SHALL ter folga de pelo menos 5× sobre o maior tempo medido do trecho, com a CPU mais baixa
  observada nas saídas guardadas.
- **Medida só com CPU 100:** um trecho medido só com CPU 100 SHALL ficar registrado assim, e não SHALL ser declarado
  com folga para uma rodada com qualquer CPU.
- **Quando o intervalo soma um prazo do sistema sob teste:** a folga SHALL ser contada sobre o excesso acima desse
  prazo.
- **A medida:** o trecho medido SHALL imprimir a própria duração numa linha `[prazo]`.
- **O defeito que a asserção protege:** SHALL continuar reprovando o caso dentro do limite, provado pelo
  `scripts/medicao/guarda.py` com 3 de 3 rodadas.
- **Mudar um limite:** só com a medida registrada, e nunca só para o caso passar.

#### Scenario: Teto com folga medida acima do piso
- **WHEN** o início do login federado espera um provedor que não responde, com o prazo explícito de 10 s, e a CPU está
  estrangulada
- **THEN** o caso aprova, porque o teto tem margem de pelo menos 5× o maior excesso medido sobre os 10 s

#### Scenario: Sem o prazo explícito, o caso reprova dentro do teto
- **WHEN** o prazo explícito do início é removido, e o `HttpClient` cai no padrão de 100 s
- **THEN** o caso reprova pelo teto, em 3 de 3 rodadas

#### Scenario: Relógio falso avança só depois do timer registrado
- **WHEN** a volta da chamada ao gerenciador de chaves demora em tempo real, e o serviço registra o timer seguinte
  depois disso
- **THEN** o teste espera o timer antes de avançar o relógio falso, e o caso aprova sem afrouxar a asserção de que
  nenhuma chamada sai antes da hora

#### Scenario: Medida só com CPU 100 não é declarada segura
- **WHEN** o maior tempo de um trecho só foi medido com `CPU_Speed_Limit` 100
- **THEN** o levantamento o registra como "medida só com CPU 100; folga com CPU baixa desconhecida", e não como seguro
  para a F4d

### Requirement: Caso do frontend cabe no prazo com folga medida
Os prazos da suíte do `apps/frontend` SHALL sair de medida com a pior CPU observada. São três: o `testTimeout`, o
`hookTimeout` e o `asyncUtilTimeout`.

- **O `testTimeout`:** SHALL ter pelo menos 5× o maior caso medido nas rodadas da suíte inteira, com a CPU mínima de
  cada rodada registrada.
- **O `hookTimeout`:** SHALL ser fixado no `vite.config.ts`, e não herdado do padrão do Vitest.
- **O `asyncUtilTimeout`:** SHALL ter pelo menos 5× a maior espera única medida, e SHALL ficar menor que o
  `testTimeout`.
- **A origem:** cada valor SHALL ter a origem registrada junto dele: o máximo medido, a CPU e a folga.
- **O caso lento:** SHALL ser encurtado pela causa medida antes de o prazo aumentar. A correção não SHALL mudar o que
  o caso afirma nem o nome dele, e não SHALL tocar o código de produção.
- **O defeito que o caso acelerado protege:** SHALL continuar reprovando o caso, provado pelo
  `scripts/medicao/guarda.py` com 3 de 3 rodadas.

#### Scenario: Caso que trava reprova pelo prazo, com o nome
- **WHEN** um caso espera uma promessa que nunca se resolve
- **THEN** ele reprova com `Test timed out in <testTimeout>ms` e com o nome dele na saída, e os outros casos da suíte
  aprovam

#### Scenario: Espera que nunca acha reprova antes do prazo do caso
- **WHEN** um `findBy` procura um elemento que nunca aparece
- **THEN** o caso reprova com `Unable to find`, numa duração menor que o `testTimeout`

#### Scenario: Digitação trocada por colagem ainda pega o envio errado
- **WHEN** um caso passa a colar o texto de um campo em vez de digitá-lo, e o envio do formulário perde esse campo
- **THEN** o caso reprova

#### Scenario: Novas tentativas sem espera, com o mesmo comportamento afirmado
- **WHEN** o caso da #226 roda com as três tentativas do React Query e sem espera entre elas
- **THEN** o aviso de listagem indisponível só aparece depois das tentativas, como antes, e o caso não precisa de
  prazo próprio

### Requirement: Toda rodada do frontend lista os casos mais lentos
Toda rodada da suíte do `apps/frontend` SHALL terminar com um relatório que lista os 10 casos mais lentos, com a
duração, o arquivo e o nome. O relatório SHALL listar também todo caso acima de 1/5 do `testTimeout`, numa linha de
`AVISO`. O limite SHALL ser lido da configuração resolvida. O aviso não SHALL reprovar a rodada.

#### Scenario: Caso acima de 1/5 do prazo
- **WHEN** um caso leva mais de 1/5 do `testTimeout`
- **THEN** o relatório o lista numa linha de `AVISO`, e o código de saída da rodada não muda por isso

#### Scenario: Nenhum caso acima do limite
- **WHEN** todo caso fica abaixo de 1/5 do `testTimeout`
- **THEN** o relatório lista só os 10 mais lentos, sem linha de `AVISO`

### Requirement: Falha forçada atinge só a operação que o caso nomeia
Uma falha forçada num teste .NET por interceptor ou dublê SHALL ser armada de modo que só a operação nomeada pelo caso
possa consumi-la. Nenhum outro caminho do mesmo host, como uma releitura, uma gravação ou outro serviço de fundo, SHALL
poder consumi-la antes. Isso vale sem depender de tempo nem de a CPU estar livre.

- **Armada antes do arranjo.** Quando a operação nomeada roda num ciclo de fundo, a falha SHALL ser armada antes de o
  dado que a dispara existir, para que nenhum ciclo anterior ao armar o tenha processado.
- **Reconhecida pelo comando.** A falha SHALL reconhecer a operação por algo que só ela tem, e não por um fragmento que
  outros comandos também contêm.
- **Modo de falha ruidoso.** Se a operação mudar de forma e o reconhecimento deixar de casar, o caso SHALL reprovar com
  o nome dele, e nunca aprovar sem ter forçado a falha.
- **A recuperação provada.** Um caso que afirma a recuperação depois da falha SHALL observar só efeitos posteriores a
  ela.

#### Scenario: A varredura já processando o candidato não consome a falha
- **WHEN** a varredura do debounce já achou o candidato e está na reivindicação quando o caso da consulta de candidatos
  arma a falha
- **THEN** a falha não é lançada na reivindicação nem na releitura, e a primeira consulta de candidatos depois do armar
  é a que falha

#### Scenario: A consulta mudou de forma
- **WHEN** a consulta de candidatos deixa de ter o que o reconhecimento procura
- **THEN** nenhuma falha é lançada, e o caso reprova pelo prazo, com o nome dele

#### Scenario: O guarda da consulta de candidatos
- **WHEN** a varredura perde o `catch` da consulta de candidatos
- **THEN** o caso reprova em 3 de 3 rodadas pelo `scripts/medicao/guarda.py`, e revertido aprova em 3 de 3

### Requirement: Nenhuma classe do apps/api sobe Postgres próprio
Toda classe de teste do `apps/api` que usa Postgres SHALL usar o servidor compartilhado do processo: banco do template quando a fixture migra no início, banco vazio quando a classe afirma migração ou o estado anterior a ela. Nenhuma fixture do `apps/api` SHALL subir um contêiner Postgres próprio, e nenhuma SHALL ter opção para isso. Uma fixture que troca o contêiner próprio pelo servidor compartilhado SHALL mudar só o banco, mantendo a configuração do host e os servidores falsos de HTTP que já tinha.

#### Scenario: Uma rodada do api sobe um Postgres só
- **WHEN** a suíte do `apps/api` roda inteira pelo `scripts/medicao/suite.sh`
- **THEN** os `podman events` da rodada registram um único contêiner Postgres, o do servidor compartilhado

#### Scenario: Classe de migração parte do banco vazio no servidor compartilhado
- **WHEN** uma classe de teste de migração do `apps/api` pede o banco
- **THEN** recebe um banco vazio do servidor compartilhado pela `SharedMigrationCollection`, sem a tabela `__EFMigrationsHistory`

#### Scenario: A fixture troca só o banco
- **WHEN** uma fixture com servidor falso de MCP, de token ou DNS falso passa do contêiner próprio ao banco do template
- **THEN** a configuração do host e os servidores falsos continuam os mesmos, e os casos das classes dela mantêm os nomes da baseline

#### Scenario: Nenhum construtor de contêiner Postgres no projeto de teste do api
- **WHEN** os arquivos do `apps/api/tests/` são varridos por `PostgreSqlBuilder`
- **THEN** nenhum arquivo do projeto o usa, e o único contêiner Postgres que a suíte sobe vem do arquivo do servidor compartilhado de `tests/Shared/`

### Requirement: Registro de produção composto sem host pela mesma função
Uma classe de teste que sai do host e afirma o registro de produção de um serviço ou de um cliente HTTP nomeado (handler primário, opções, guarda de destino) SHALL compor esse registro chamando a mesma função que o `Program.cs` chama, nunca uma cópia dele. Quando o registro está inline no `Program.cs`, ele MAY ir para uma função estática que o `Program.cs` chama no mesmo ponto e na mesma ordem, desde que só mude de lugar: as mesmas opções, os mesmos handlers, o mesmo nome e a mesma ordem. Essa função não é porta: não cria interface, tipo abstrato nem implementação alternativa, e o teste só troca o que o registro já recebia de fora (por exemplo o `DestinationResolver`).

#### Scenario: A classe sem host vê o registro do Program.cs
- **WHEN** uma classe sem host afirma o handler primário do cliente nomeado do `McpConnectionTester`
- **THEN** ela compõe o `ServiceCollection` pela `McpConnectionTesterHttpClient.Add`, a mesma chamada do `Program.cs`, e um defeito reintroduzido nessa função a faz reprovar

#### Scenario: A extração só muda o código de lugar
- **WHEN** um registro inline do `Program.cs` vai para uma função
- **THEN** o `Program.cs` chama a função no ponto em que o registro estava, e o diff mostra as mesmas linhas, com as mesmas opções, handlers e nome, dentro da função

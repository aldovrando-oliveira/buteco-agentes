## MODIFIED Requirements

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

## ADDED Requirements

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

## ADDED Requirements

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

#### Scenario: Classe deixada fora do reuso não alcança o servidor compartilhado
- **WHEN** uma classe usa a fixture de contêiner próprio que a change mantém para as classes fora da fatia
- **THEN** o banco dela fica num contêiner que só essa fixture sobe, e nenhum banco é criado para ela no servidor compartilhado

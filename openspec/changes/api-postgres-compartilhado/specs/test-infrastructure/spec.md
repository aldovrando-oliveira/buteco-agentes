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

## MODIFIED Requirements

### Requirement: Reuso de servidor com banco próprio por classe
Quando várias classes de teste compartilham um servidor Postgres, cada classe SHALL receber um banco próprio, criado para ela e nunca dividido com outra classe, copiado de um template migrado pelo mesmo assembly no início do processo. No fim de cada classe, o host dela SHALL ser descartado antes do banco, e o banco dela SHALL ser apagado com `DROP DATABASE … WITH (FORCE)`, que encerra as sessões que ainda apontem para ele: o descarte do host e o `NpgsqlConnection.ClearPool` não fecham as conexões do pool que o EF monta com o `UseVector()`. A garantia contra conexão acumulada SHALL ser o pico medido de conexões de cliente, refeito quando a fixture mudar. O servidor compartilhado SHALL manter a configuração do contêiner que substitui, salvo valor justificado por medida registrada na change que o adotar; `max_connections` SHALL ficar no padrão da imagem quando o pico medido de conexões couber na metade dele.

#### Scenario: Duas classes não dividem banco
- **WHEN** duas classes de teste rodam no mesmo processo com o servidor compartilhado
- **THEN** cada uma lê e grava num banco cujo nome nenhuma outra classe recebeu

#### Scenario: Banco e pool desfeitos no fim da classe
- **WHEN** uma classe de teste que usou o servidor compartilhado termina, e o pool que o EF monta com o `UseVector()` ainda guarda conexões abertas para o banco dela depois do descarte do host e do `ClearPool`
- **THEN** o `DROP DATABASE … WITH (FORCE)` encerra essas sessões, o banco dela não existe mais no servidor e nenhuma conexão de cliente aponta para ele

#### Scenario: O servidor compartilhado mantém a configuração
- **WHEN** a fixture do servidor compartilhado sobe o contêiner com um parâmetro de servidor diferente do padrão da imagem (por exemplo `max_connections`)
- **THEN** a change que adotou o reuso registra, ao lado do valor, o pico medido com os bancos e pools desfeitos por classe e a folga escolhida

#### Scenario: max_connections volta ao padrão quando o pico cabe
- **WHEN** o pico de conexões de cliente medido numa rodada da suíte inteira, com os bancos e pools desfeitos por classe, é no máximo 50
- **THEN** o servidor compartilhado sobe com o `max_connections` padrão da imagem (100)

#### Scenario: Valor da POC não fica sem medida
- **WHEN** a fixture sobe o servidor com `max_connections=1000`
- **THEN** a change registra um pico medido que exige esse valor com a folga declarada, ou o valor é trocado pelo menor que a medida justifica

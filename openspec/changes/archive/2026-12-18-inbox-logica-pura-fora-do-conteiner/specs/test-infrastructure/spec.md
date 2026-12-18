## MODIFIED Requirements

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

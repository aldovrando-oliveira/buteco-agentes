## ADDED Requirements

### Requirement: Conexão com a API de uma Ferramenta desiste em prazo limitado

`apps/workers` SHALL limitar a 5 segundos o tempo para estabelecer cada conexão (TCP e TLS) com a API de
uma Ferramenta durante a chamada de uma função, e com o endpoint de token OAuth dela. Esse prazo SHALL
caber dentro do prazo da chamada (`http-tool-execution`), que continua sendo o teto: uma conexão que não se
estabelece termina a chamada com o texto fixo de falha de rede ou de timeout ao modelo, e a task continua.

#### Scenario: API cuja conexão não se estabelece
- **WHEN** um agente chama uma função cuja Ferramenta tem timeout de 30 segundos, e o endereço da API
  aceita o TCP mas nunca completa o TLS
- **THEN** a chamada desiste ao fim do prazo de conexão, bem antes dos 30 segundos, e o modelo recebe o
  texto fixo de falha de rede

#### Scenario: O prazo vale para os registros usados em produção
- **WHEN** os `HttpClient` da chamada e do token das Ferramentas são obtidos do registro de DI que o
  processo de `apps/workers` usa no startup
- **THEN** os dois aplicam o prazo de conexão de 5 segundos, passam pela guarda de destino, não usam proxy
  e não seguem redirect

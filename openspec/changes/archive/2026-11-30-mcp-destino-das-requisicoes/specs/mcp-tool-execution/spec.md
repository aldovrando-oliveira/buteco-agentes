## ADDED Requirements

### Requirement: Destino e redirect nas conexões MCP do apps/workers
O `apps/workers` SHALL aplicar às conexões a servidores MCP, na resolução de
tools e nas chamadas de tool da sessão, a mesma guarda de destino do `apps/api`
(as mesmas faixas, a mesma normalização, a recusa inteira de uma resolução com
endereço recusado, as mesmas opções `Mcp:Destinations:AllowLoopback`, com padrão
`false` e `true` no ambiente `Development`, e `Mcp:Destinations:AllowPrivateNetwork`,
com padrão `true`), SHALL NOT usar o proxy do ambiente e SHALL NOT seguir
redirect. Um servidor recusado pela guarda ou que
responda com status de 300 a 399 SHALL ficar de fora do conjunto de tools da execução, como um servidor
inacessível, e a resolução SHALL continuar para os demais.

#### Scenario: Servidor com destino bloqueado fica de fora
- **WHEN** um agente tem dois servidores MCP vinculados e a URL de um resolve para
  `169.254.169.254`
- **THEN** a execução recebe só as tools do outro, e nenhuma conexão é aberta ao
  endereço bloqueado

#### Scenario: Servidor que responde redirect fica de fora
- **WHEN** um servidor vinculado responde 307 com `Location` para outro host
- **THEN** ele fica de fora do conjunto, e o outro host não recebe nenhuma
  requisição

#### Scenario: Loopback recusado por padrão no apps/workers
- **WHEN** a URL de um servidor vinculado é `http://127.0.0.1:8080/mcp`, fora do
  ambiente `Development` e sem configurar `Mcp:Destinations:AllowLoopback`
- **THEN** o servidor fica de fora do conjunto, sem conexão aberta

#### Scenario: Rede privada restringida no apps/workers
- **WHEN** `Mcp:Destinations:AllowPrivateNetwork` é `false` no `apps/workers` e a
  URL de um servidor vinculado resolve para `192.168.1.10`
- **THEN** o servidor fica de fora do conjunto, sem conexão aberta

### Requirement: Log da falha de conexão MCP sem conteúdo da resposta
O `apps/workers` SHALL, quando a conexão a um servidor MCP ou o `tools/list`
falharem na resolução de tools, logar o servidor, o motivo (o mesmo vocabulário do
resultado de teste do `apps/api`), o tipo da exceção, o status HTTP quando houver e
a categoria de rede, e SHALL NOT logar a mensagem da exceção, o corpo da resposta
nem a mensagem de erro do protocolo enviada pelo servidor.

#### Scenario: Corpo de erro não vai ao log
- **WHEN** um servidor vinculado responde 500 com um corpo-sentinela na conexão
- **THEN** o log do aviso traz o servidor, `UnexpectedResponse` e o status 500, e
  não contém a sentinela

#### Scenario: Falha de tools/list não vai ao log com o corpo
- **WHEN** a conexão completa e o `tools/list` falha com um erro JSON-RPC cuja
  mensagem é uma sentinela
- **THEN** o log do aviso não contém a sentinela

#### Scenario: Diagnóstico de rede continua no log
- **WHEN** o host de um servidor vinculado não existe
- **THEN** o log do aviso traz `HostUnreachable` e a categoria de nome não
  encontrado

### Requirement: Falha de chamada de tool MCP chega ao modelo sem conteúdo da resposta
O `apps/workers` SHALL entregar ao modelo, quando uma chamada de tool MCP lançar
durante a execução (resposta HTTP de erro, erro JSON-RPC do servidor ou falha de
rede), só o texto genérico de falha da função, e SHALL NOT pôr no histórico entregue
ao modelo nem na sessão persistida o corpo da resposta, a mensagem de erro do
protocolo enviada pelo servidor ou a mensagem da exceção. O resultado de uma tool
que o servidor devolve com sucesso no protocolo, inclusive com `isError: true`,
continua sendo entregue ao modelo como resultado da tool.

#### Scenario: Resposta HTTP de erro do tools/call não chega ao modelo
- **WHEN** um agente chama uma tool MCP e o servidor responde ao `tools/call` com
  HTTP 500 e um corpo-sentinela
- **THEN** o resultado da função entregue ao modelo não contém a sentinela, e a
  sessão persistida também não

#### Scenario: Erro JSON-RPC do tools/call não chega ao modelo
- **WHEN** o servidor responde ao `tools/call` com um erro JSON-RPC cuja mensagem é
  uma sentinela
- **THEN** o resultado da função entregue ao modelo não contém a sentinela

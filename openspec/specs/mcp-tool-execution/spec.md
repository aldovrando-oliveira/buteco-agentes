# mcp-tool-execution Specification

## Purpose

TBD - defined by change apps-workers-execucao-mcp. Update Purpose after archive.
## Requirements
### Requirement: Descoberta e filtragem de tools MCP por execução

Ao processar uma task, `apps/workers` SHALL, para cada `McpServer` vinculado
ao agente com `IsActive: true`, conectar ao servidor e obter a lista de
tools atualmente oferecida (`tools/list`), e oferecer ao LLM somente a
interseção entre essa lista e o `AllowedTools` persistido para aquele
vínculo. Nenhum catálogo de tools SHALL ser cacheado ou persistido em
`apps/workers` entre execuções — a descoberta é feita ao vivo a cada task.

#### Scenario: Tool permitida e oferecida pelo servidor entra no conjunto
- **WHEN** um agente tem um `McpServer` vinculado e ativo, com uma tool no
  `AllowedTools` que o servidor efetivamente oferece em `tools/list`
- **THEN** essa tool está disponível para o LLM chamar durante o
  processamento da task

#### Scenario: Tool não incluída em AllowedTools não entra no conjunto
- **WHEN** um `McpServer` vinculado oferece uma tool via `tools/list` que não
  está presente no `AllowedTools` daquele vínculo
- **THEN** essa tool não está disponível para o LLM chamar durante o
  processamento da task

#### Scenario: Tool em AllowedTools que o servidor não oferece mais é excluída sem erro
- **WHEN** o `AllowedTools` de um vínculo inclui o nome de uma tool que o
  `tools/list` do servidor correspondente não retorna mais (drift desde o
  momento em que o vínculo foi configurado)
- **THEN** o processamento da task continua normalmente, sem erro, e essa
  tool simplesmente não está disponível para o LLM chamar

#### Scenario: AllowedTools vazio resulta em nenhuma tool daquele servidor
- **WHEN** um `McpServer` está vinculado a um agente com `AllowedTools: []`
- **THEN** nenhuma tool daquele servidor é disponibilizada ao LLM durante o
  processamento da task, sem erro

#### Scenario: McpServer inativo é excluído do conjunto sem tentativa de conexão
- **WHEN** um agente tem um `McpServer` vinculado com `IsActive: false`
- **THEN** nenhuma tool daquele servidor é disponibilizada ao LLM, e
  `apps/workers` não tenta conectar a esse servidor durante o processamento
  da task

#### Scenario: Agente sem nenhum McpServer vinculado processa a task normalmente
- **WHEN** um agente sem nenhum `McpServer` vinculado processa uma task
- **THEN** a task é processada normalmente, sem nenhuma tool MCP oferecida ao
  LLM, e sem nenhuma tentativa de conexão MCP

### Requirement: Round-trip real de chamada de tool MCP

`apps/workers` SHALL rotear, quando o LLM decidir chamar uma tool MCP
disponível durante o processamento de uma task, a chamada para o servidor
MCP real correspondente, aguardar o resultado, e devolvê-lo ao LLM para que
a conversa continue até a task atingir o estado `completed`. O resultado
final da task SHALL refletir o resultado da chamada de tool quando a
resposta do LLM depender dela.

#### Scenario: Chamada de tool bem-sucedida afeta o resultado final da task
- **WHEN** o LLM decide chamar uma tool MCP disponível durante o
  processamento de uma task, e o servidor MCP correspondente responde com
  sucesso
- **THEN** o resultado da chamada é devolvido ao LLM, a conversa continua, e
  a task atinge o estado `completed` com uma resposta que reflete o
  resultado da tool

#### Scenario: Mesma tool pode ser chamada mais de uma vez no mesmo turno
- **WHEN** o LLM decide chamar a mesma tool MCP mais de uma vez durante o
  processamento da mesma task
- **THEN** cada chamada é roteada para o servidor MCP real e respondida
  individualmente, sem que `apps/workers` precise reabrir uma conexão nova a
  cada chamada

### Requirement: Distinção de tools com nomes iguais entre servidores diferentes

`apps/workers` SHALL disponibilizar, de forma distinguível, tools com o
mesmo nome oferecidas por `McpServer`s diferentes vinculados ao mesmo
agente (quando ambas sobrevivem ao filtro de `AllowedTools`), sem que uma
sobrescreva ou oculte a outra no conjunto oferecido ao LLM.

A garantia SHALL valer também quando são os **nomes dos servidores** que
colidem — seja porque sanitizam para a mesma cadeia (dois `McpServer.Name` que
diferem apenas em caracteres fora de `[a-zA-Z0-9_-]`), seja porque compartilham
o mesmo prefixo depois da truncagem no limite de 64 caracteres. O prefixo
`{servidor}__{tool}` SHALL NOT ser o único mecanismo que sustenta esta
distinção.

#### Scenario: Duas tools de mesmo nome em servidores diferentes coexistem no conjunto
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos, cada um
  oferecendo (e permitindo via `AllowedTools`) uma tool de nome idêntico
- **THEN** o conjunto de tools oferecido ao LLM contém as duas tools, cada
  uma identificável e chamável de forma independente, roteando para o
  servidor MCP correto quando chamada

#### Scenario: Dois McpServer cujos nomes sanitizam para a mesma cadeia
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos chamados
  `"Zendesk MCP"` e `"Zendesk.MCP"`, ambos oferecendo (e permitindo via
  `AllowedTools`) uma tool chamada `search`
- **THEN** o conjunto de tools oferecido ao LLM contém as duas tools com nomes
  distintos, cada uma roteando para o seu servidor MCP

#### Scenario: Dois McpServer cujos nomes só diferem depois do caractere 64
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos cujos nomes
  compartilham os primeiros 64 caracteres e diferem depois disso, ambos
  oferecendo a mesma tool
- **THEN** o conjunto de tools oferecido ao LLM contém as duas tools com nomes
  distintos, cada uma com no máximo 64 caracteres, cada uma roteando para o
  seu servidor MCP

### Requirement: Degradação por servidor MCP inacessível durante a resolução de tools

`apps/workers` SHALL excluir, quando a conexão com um `McpServer` vinculado
e ativo falhar durante a resolução do conjunto de tools de uma execução
(host inalcançável, timeout, handshake falho, credencial persistida que
não pode ser decifrada com a chave de criptografia atualmente configurada, ou,
no tipo `OAuthClientCredentials`, destino da URL de token recusado pela guarda,
falha ao obter o access token no endpoint de token ou token recusado pelo
servidor MCP),
esse servidor do conjunto de tools daquela execução, e continuar o
processamento da task normalmente com as tools dos demais servidores
vinculados — a task SHALL NOT falhar por causa desse servidor específico.

A mesma exclusão por servidor SHALL valer, **sem nenhuma tentativa de
conexão** àquele servidor, quando a linha persistida não puder ser usada
para montar a autenticação:

- o `AuthType` gravado não é um tipo que esta versão de `apps/workers`
  conhece (por exemplo, gravado por um `apps/api` mais novo durante um
  deploy fora de ordem ou depois de um rollback só de `apps/workers`). A
  leitura das demais linhas SHALL continuar funcionando;
- o tipo é `CustomHeader` e o nome do header persistido está ausente ou é um
  nome que o .NET recusa como header de requisição;
- o tipo é `OAuthClientCredentials` e a `OAuthTokenUrl` persistida não é URI
  absoluta `https` sem userinfo e sem fragmento, o `OAuthClientId` está ausente,
  ou o `OAuthClientAuthMethod` não é um método conhecido. Nesse caso, nenhum
  pedido SHALL ser feito ao endpoint de token.

Em nenhum desses casos o valor da credencial, decifrado ou cifrado, SHALL
aparecer no log, nem o access token obtido. O log da exclusão de um servidor
`OAuthClientCredentials` SHALL citar o id e o nome do servidor, o motivo e o host
da URL de token, e SHALL NOT citar o endereço resolvido nem a `error_description`.
Com o destino da URL de token recusado, o motivo SHALL ser `TokenEndpointBlocked`,
e não `DestinationBlocked`.

#### Scenario: Um McpServer inalcançável não derruba a task
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos, e um deles
  está inalcançável (host não responde) no momento da execução da task
- **THEN** a task é processada normalmente até `completed`, oferecendo ao
  LLM apenas as tools do servidor que respondeu, sem nenhum erro visível
  relacionado ao servidor inacessível no resultado da task

#### Scenario: Todos os McpServers vinculados falham e a task ainda assim processa
- **WHEN** todos os `McpServer`s vinculados e ativos de um agente estão
  inacessíveis no momento da execução da task
- **THEN** a task é processada normalmente até `completed`, sem nenhuma tool
  MCP disponível ao LLM, e sem falhar a task por causa disso

#### Scenario: Falha ao decifrar a credencial persistida de um McpServer degrada apenas aquele servidor
- **WHEN** a credencial persistida de um `McpServer` vinculado não pode ser
  decifrada com a chave de criptografia atualmente configurada em
  `apps/workers`
- **THEN** esse servidor é excluído do conjunto de tools daquela execução, e
  a task continua normalmente com as tools dos demais servidores vinculados

#### Scenario: AuthType desconhecido degrada apenas aquele servidor
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos, e a coluna
  `AuthType` de um deles contém um valor que esta versão de `apps/workers`
  não conhece
- **THEN** a resolução de tools não lança exceção, esse servidor é excluído
  do conjunto sem nenhuma requisição HTTP a ele, as tools do outro servidor
  continuam disponíveis, e a task é processada até `completed`

#### Scenario: Nome de header recusado no banco degrada o servidor sem gravar o segredo no log
- **WHEN** um `McpServer` vinculado e ativo tem `AuthType` `CustomHeader`,
  um nome de header persistido que o .NET recusa como header de requisição
  (por exemplo, `Content-Type`) e uma credencial que decifra para um valor
  conhecido
- **THEN** esse servidor é excluído do conjunto sem nenhuma requisição HTTP
  a ele, e nenhuma linha de log produzida durante a resolução contém o valor
  decifrado da credencial

#### Scenario: Falha ao obter o token degrada apenas aquele servidor
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos, e o endpoint de
  token de um deles, `OAuthClientCredentials`, responde `invalid_client`
- **THEN** a resolução de tools não lança exceção, esse servidor é excluído do
  conjunto sem nenhuma requisição à URL dele, as tools do outro continuam
  disponíveis, a task é processada até `completed`, e há um `Warning` com o id
  do servidor e o motivo, sem o secret

#### Scenario: URL de token bloqueada degrada com o motivo próprio
- **WHEN** um agente tem dois `McpServer`s vinculados e ativos, e a URL de token de
  um deles, `OAuthClientCredentials`, resolve para `169.254.169.254`
- **THEN** esse servidor fica de fora do conjunto sem nenhuma conexão ao endereço
  e sem nenhuma requisição à URL dele, as tools do outro continuam disponíveis, e
  o `Warning` traz o id do servidor e `TokenEndpointBlocked`, e não contém
  `169.254.169.254` nem `DestinationBlocked`

#### Scenario: Endpoint de token sem resposta degrada no prazo
- **WHEN** o endpoint de token de um servidor vinculado aceita a conexão e nunca
  responde
- **THEN** esse servidor sai do conjunto depois de 5 segundos de pedido de token,
  e a task continua com os demais

#### Scenario: Configuração OAuth inválida no banco degrada sem pedir token
- **WHEN** um servidor vinculado tem, gravado por SQL direto, `AuthType`
  `OAuthClientCredentials` e `OAuthTokenUrl` `http://auth.example.com/token`
- **THEN** esse servidor é excluído do conjunto sem nenhum pedido ao endpoint de
  token e sem nenhuma requisição à URL do servidor MCP

### Requirement: Ordem determinística da resolução de tools MCP

`apps/workers` SHALL ordenar de forma explícita e estável a consulta que lista
os vínculos `AgentMcpServer` de um agente durante a resolução, para que a ordem
em que os servidores entram no conjunto — e, por consequência, qual tool mantém o nome
pretendido numa colisão — não dependa do plano de execução escolhido pelo banco.

#### Scenario: Servidores entram no conjunto na mesma ordem em execuções repetidas
- **WHEN** o mesmo agente, com o mesmo conjunto de `McpServer`s vinculados e
  ativos, tem suas tools resolvidas em execuções repetidas
- **THEN** as tools aparecem no conjunto resolvido na mesma ordem em todas as
  execuções

### Requirement: Autenticação da conexão MCP na execução

`apps/workers` SHALL enviar a credencial conforme o `AuthType` persistido em
toda requisição HTTP que faz a um `McpServer` durante uma execução (sonda
`server/discover`, `initialize`, notificações, `tools/list`, `tools/call` e o
encerramento de sessão): em `BearerToken`, no header
`Authorization` com o valor `Bearer <credencial>`; em `CustomHeader`, no
header cujo nome é o `AuthHeaderName` persistido, com a credencial como
valor, sem nenhum prefixo e sem enviar `Authorization`; em
`OAuthClientCredentials`, no header `Authorization` com o valor `Bearer <access
token>`, com o token do cache por servidor conferido **a cada requisição**, e
renovado quando vence durante a execução (capability
`mcp-oauth-client-credentials`); em `None`, sem nenhum dos dois.

No tipo `OAuthClientCredentials`, o token de um servidor SHALL NOT ser enviado a
outro, e o `client_secret` SHALL NOT ser enviado ao servidor MCP.

Nos tipos `BearerToken` e `CustomHeader`, `apps/workers` SHALL excluir do conjunto
de tools da execução, antes de montar o transporte e sem nenhuma requisição ao
servidor, um `McpServer` cuja credencial decifrada tenha algum caractere fora de
`0x20`–`0x7E`. A exclusão SHALL deixar no log uma linha do evento
`McpServerSavedCredentialRejected`, nível `Warning`, com só o servidor e o motivo
(id do servidor, tipo de autenticação e `SavedCredentialInvalid`), e SHALL NOT pôr no log o
valor da credencial nem a exceção. A resolução SHALL continuar para os demais
servidores vinculados, e a execução do agente SHALL seguir com o conjunto que sobrou,
sem falhar a task por isso (degradação graciosa). Espaço nas pontas SHALL NOT ser
reconferido.

#### Scenario: Execução com header customizado chama a tool com o token no header configurado
- **WHEN** um agente tem vinculado um `McpServer` com `AuthType`
  `CustomHeader`, `AuthHeaderName` `X-API-TOKEN` e credencial `abc`, cujo
  servidor só aceita requisições com `X-API-TOKEN: abc`, e o LLM decide
  chamar uma tool desse servidor
- **THEN** a tool é chamada de verdade, o resultado dela chega à resposta
  final da task, e nenhuma requisição recebida pelo servidor tem header
  `Authorization`

#### Scenario: Execução com BearerToken continua enviando Authorization Bearer
- **WHEN** um agente tem vinculado um `McpServer` com `AuthType`
  `BearerToken` e credencial `abc`, cujo servidor só aceita
  `Authorization: Bearer abc`
- **THEN** a resolução inclui as tools desse servidor no conjunto da
  execução

#### Scenario: Linha gravada pelo apps/api é lida e usada pelo apps/workers
- **WHEN** `apps/api` grava, pelo próprio contexto e com a própria cifra, um
  `McpServer` com `AuthType` `CustomHeader`, `AuthHeaderName` `X-API-TOKEN`
  e uma credencial, e `apps/workers` resolve as tools de um agente vinculado
  a ele, com a mesma chave de criptografia
- **THEN** `apps/workers` lê o `AuthType` como `CustomHeader`, e o servidor
  recebe o header `X-API-TOKEN` com a credencial original

#### Scenario: Todo tipo gravado pelo apps/api é conhecido pelo apps/workers
- **WHEN** `apps/api` grava, pelo próprio contexto, um `McpServer` para cada
  valor do seu tipo de autenticação, inclusive `OAuthClientCredentials` com os
  campos OAuth, e `apps/workers` lê cada linha pelo próprio contexto
- **THEN** cada linha é lida com o `AuthType` de mesmo nome que foi gravado,
  nenhuma é tratada como tipo desconhecido, e a linha OAuth é lida com o
  `OAuthClientAuthMethod` de mesmo nome e os demais campos OAuth iguais aos
  gravados

#### Scenario: Execução com OAuth chama a tool com o token obtido
- **WHEN** um agente tem vinculado um `McpServer` `OAuthClientCredentials`, cujo
  endpoint de token emite o token `abc` e cujo servidor só aceita
  `Authorization: Bearer abc`, e o LLM decide chamar uma tool desse servidor
- **THEN** a tool é chamada de verdade, o resultado dela chega à resposta final
  da task, e nenhuma requisição recebida pelo servidor MCP contém o
  `client_secret`

#### Scenario: Cada servidor recebe o próprio token
- **WHEN** um agente tem vinculados dois `McpServer`s `OAuthClientCredentials`,
  com endpoints de token que emitem `token-a` e `token-b`, e as requisições aos
  dois acontecem em paralelo
- **THEN** o servidor A recebe só `Bearer token-a`, e o servidor B só
  `Bearer token-b`

#### Scenario: Linha OAuth gravada pelo apps/api é lida e usada pelo apps/workers
- **WHEN** `apps/api` grava, pelo próprio contexto e com a própria cifra, um
  `McpServer` `OAuthClientCredentials` com `OAuthTokenUrl`, `OAuthClientId`
  `buteco`, `OAuthScope` `mcp:read`, `ClientSecretBasic` e um secret, e
  `apps/workers` resolve as tools de um agente vinculado a ele, com a mesma chave
  de criptografia
- **THEN** o endpoint de token falso recebe o `client_id` `buteco` e o secret
  original pelo Basic decodificado, o `scope` `mcp:read` e o `resource` da URL do
  servidor, e o servidor MCP falso recebe o token que o endpoint emitiu

#### Scenario: Servidor com credencial salva inválida sai do conjunto e a execução termina
- **WHEN** um agente tem vinculados dois `McpServer`s, um `BearerToken` cuja
  credencial salva por SQL direto decifra para a sentinela
  `sentinela-167\r\nX-Injetado: 1` e um `None` saudável, e uma task é executada
  pelo caminho de produção (fila, consumidor e `AgentExecutionService`)
- **THEN** as tools do servidor saudável entram no conjunto entregue ao modelo e as
  do primeiro não, nenhuma requisição chega ao primeiro servidor falso, a task
  termina em estado terminal de sucesso, o log tem uma linha do evento
  `McpServerSavedCredentialRejected` com o id do primeiro servidor, o tipo
  `BearerToken` e o motivo `SavedCredentialInvalid`, e nenhuma linha de log capturada
  contém `sentinela-167`

#### Scenario: CustomHeader com credencial salva inválida sai do conjunto
- **WHEN** um agente tem vinculado um `McpServer` `CustomHeader` cuja credencial
  salva decifra para um valor com `\u0000`, e uma task é executada
- **THEN** o servidor fica de fora do conjunto, nenhuma requisição chega a ele,
  e a task termina sem falhar por isso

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


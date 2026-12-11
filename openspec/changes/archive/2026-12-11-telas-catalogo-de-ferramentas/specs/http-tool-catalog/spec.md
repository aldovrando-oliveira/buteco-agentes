## MODIFIED Requirements

### Requirement: Listagem e consulta de Ferramentas

`GET /http-tools/` SHALL devolver todas as Ferramentas, ativas e inativas, ordenadas por `createdAt`
com desempate crescente por `id`. `GET /http-tools/{id}` SHALL devolver a Ferramenta, ou `404` quando
o id não existe. As duas SHALL abrir para Admin, Operador e Leitor.

A resposta SHALL ter `id`, `name`, `description`, `baseUrl`, `authType`, `authHeaderName`,
`oauthTokenUrl`, `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`, `oauthAudience`,
`oauthSendResource`, `defaultTimeoutSeconds`, `responseMaxCharacters`, `operationCount`, `isActive`,
`createdAt` e `updatedAt`. Os campos de um tipo SHALL ser nulos nos outros tipos. A resposta SHALL NOT
ter a credencial nem o client secret, em claro ou cifrados, nem campo que os contenha.

`operationCount` SHALL ser a quantidade de operações gravadas da Ferramenta no momento da resposta,
em toda resposta que devolve uma Ferramenta (lista, detalhe, cadastro, edição, ativação e
desativação). Na lista, a contagem SHALL sair da mesma consulta que lê as Ferramentas, sem uma consulta
por Ferramenta. É a fonte da coluna "Endpoints" da lista do painel (#347).

#### Scenario: Leitor lê a lista
- **WHEN** um Leitor chama `GET /http-tools/` com duas Ferramentas cadastradas, uma delas inativa
- **THEN** a API responde `200` com as duas

#### Scenario: Empate de criação desempata por id
- **WHEN** duas Ferramentas têm o mesmo `createdAt` e foram inseridas em ordem oposta à ordem
  crescente dos seus `id`
- **THEN** `GET /http-tools/` as devolve em ordem crescente de `id`

#### Scenario: Ferramenta inexistente
- **WHEN** um cliente chama `GET /http-tools/{id}` com um id que não existe
- **THEN** a API responde `404`

#### Scenario: Quantidade de operações na lista
- **WHEN** um Leitor chama `GET /http-tools/` com uma Ferramenta sem operação e outra com duas
- **THEN** a primeira vem com `operationCount` 0 e a segunda com 2

#### Scenario: A contagem acompanha a exclusão da operação
- **WHEN** uma das duas operações de uma Ferramenta é excluída e um Operador chama
  `GET /http-tools/{id}`
- **THEN** a resposta traz `operationCount` 1

#### Scenario: As respostas de escrita trazem a contagem
- **WHEN** um Operador edita o nome de uma Ferramenta com três operações, e depois a desativa
- **THEN** as duas respostas trazem `operationCount` 3

#### Scenario: A lista conta numa consulta só
- **WHEN** `GET /http-tools/` é chamado com cinco Ferramentas cadastradas, cada uma com operações
- **THEN** a API lê `http_tools` e `http_tool_operations` numa única consulta SQL para montar a lista

### Requirement: Motivos do teste de token no fio

`failureReason` do teste de token SHALL trafegar como string com o nome do membro, de um enum próprio
da Ferramenta com exatamente estes membros: `TokenEndpointBlocked`, `TokenEndpointUnavailable`,
`OAuthClientRejected`, `TokenRequestRejected`, `TokenResponseInvalid`, com o significado que eles têm
no servidor MCP; `CredentialDecryptionFailed`, quando o secret gravado não decifra; e `Unknown`,
quando a configuração OAuth gravada está incompleta. O conjunto de nomes escritos SHALL ser exatamente
esse. Os motivos do servidor MCP SHALL continuar os mesmos, com as mesmas mensagens.

O `apps/frontend` SHALL manter a lista de motivos da tela da Ferramenta (a união
`HttpToolTokenTestFailureReason` e as chaves do `Record` de orientações do resultado do teste de
token) igual ao conjunto de nomes que o `apps/api` serializa para esse enum. Um teste do `apps/api`
SHALL ler os dois arquivos reais do frontend e comparar com o texto JSON produzido pela serialização de
cada membro com as opções da API, sem desserializar para o mesmo tipo, e sem ler a lista de motivos do
servidor MCP.

#### Scenario: Os nomes no fio
- **WHEN** cada membro do enum de motivos da Ferramenta é serializado como a resposta HTTP o
  serializa
- **THEN** os textos escritos são exatamente `TokenEndpointBlocked`, `TokenEndpointUnavailable`,
  `OAuthClientRejected`, `TokenRequestRejected`, `TokenResponseInvalid`,
  `CredentialDecryptionFailed` e `Unknown`

#### Scenario: Motivo como string na resposta real
- **WHEN** um Operador testa o token de uma Ferramenta cujo endpoint de token responde 400 com
  `invalid_scope`
- **THEN** o JSON bruto da resposta traz `"failureReason":"TokenRequestRejected"`

#### Scenario: Os motivos do MCP não mudam
- **WHEN** um cliente envia `POST /mcp-servers/{id}/test` para um servidor OAuth cujo endpoint de
  token responde 401 com `invalid_client`
- **THEN** a API responde com `failureReason` `OAuthClientRejected`, e a mensagem termina com
  "Nenhuma requisição foi feita ao servidor MCP."

#### Scenario: Motivo acrescentado só na API reprova o acordo
- **WHEN** um membro novo é acrescentado ao enum de motivos da Ferramenta e não à união nem ao
  `Record` da tela da Ferramenta
- **THEN** o teste de acordo reprova, nomeando o motivo ausente

#### Scenario: As três listas iguais passam
- **WHEN** a união da tela, as chaves do `Record` e os nomes serializados pela API têm os mesmos sete
  membros
- **THEN** o teste de acordo passa

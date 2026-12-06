## ADDED Requirements

### Requirement: Orientação do motivo de credencial salva inválida
A interface SHALL exibir, no resultado do re-teste no detalhe do servidor
(`ConnectionTestResultAlert`), para o motivo `SavedCredentialInvalid`, a orientação
"A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo.", com o motivo como rótulo técnico e a `message` da API como detalhe
secundário, no mesmo lugar e na mesma forma das orientações dos motivos existentes. A
orientação SHALL NOT ser a de `CredentialRejected` nem a de
`CredentialDecryptionFailed`, e SHALL NOT conter o valor da credencial. O catálogo de
tools do detalhe, a linha do servidor na aba de tools do agente e o erro do vínculo de
tools SHALL continuar mostrando a `message` (ou o `detail`) da API, que é o texto fixo
do motivo.

#### Scenario: Re-teste com credencial salva inválida orienta a informar de novo
- **WHEN** o re-teste no detalhe de um servidor devolve falha com o motivo
  `SavedCredentialInvalid`
- **THEN** a interface mostra a orientação "A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo.", o rótulo
  `SavedCredentialInvalid` e a mensagem da API como detalhe

#### Scenario: A orientação não é a da credencial recusada pelo servidor
- **WHEN** o resultado tem o motivo `SavedCredentialInvalid`
- **THEN** o texto exibido não contém a orientação de `CredentialRejected` ("Credencial
  rejeitada") nem a de `CredentialDecryptionFailed`

#### Scenario: Catálogo de tools mostra o texto fixo da API
- **WHEN** a descoberta de tools no detalhe devolve `SavedCredentialInvalid` com a
  mensagem fixa da API
- **THEN** o catálogo mostra essa mensagem no alerta de falha

### Requirement: Lista de motivos do frontend igual à da API
O `apps/frontend` SHALL manter a lista de motivos de falha do teste de conexão (a união
`McpConnectionTestFailureReason` e as chaves do `Record` de orientações) igual
ao conjunto de nomes que o `apps/api` serializa para `McpConnectionTestFailureReason`.
Um teste do `apps/api` SHALL ler os dois arquivos reais do frontend e comparar com o
texto JSON produzido pela serialização de cada membro com as opções da API, sem
desserializar para o mesmo tipo.

#### Scenario: Motivo acrescentado só na API reprova o acordo
- **WHEN** um membro novo é acrescentado ao enum da API e não à união ou ao `Record`
  do frontend
- **THEN** o teste de acordo reprova, nomeando o motivo ausente

#### Scenario: As três listas iguais passam
- **WHEN** a união do frontend, as chaves do `Record` e os nomes serializados pela API
  têm os mesmos membros, inclusive `SavedCredentialInvalid`
- **THEN** o teste de acordo passa

## ADDED Requirements

### Requirement: Rótulo do motivo de recusa por modelo não habilitado
O sistema SHALL traduzir o motivo de recusa `ModelNotEnabled` (`RejectionMetricsValues.Reason`, `apps/api`) para o rótulo "Modelo não habilitado para o provedor", no cartão de motivos que já existe e sem mudar o desenho dele. O vocabulário traduzido SHALL ter os cinco valores de `RejectionMetricsValues.Reason.All`, na mesma ordem: `AgentNotFound`, `AgentInactive`, `ProviderOrModelMissing`, `ProviderNotConfigured` e `ModelNotEnabled`. O rótulo SHALL NOT ser compartilhado com outro motivo.

#### Scenario: ModelNotEnabled com rótulo de operador
- **WHEN** a resposta traz contagem de recusa com o motivo `ModelNotEnabled`
- **THEN** a linha mostra "Modelo não habilitado para o provedor" com a contagem, e não o texto `ModelNotEnabled`

#### Scenario: NEGATIVO — ModelNotEnabled não é apresentado como desconhecido
- **WHEN** a resposta traz o motivo `ModelNotEnabled`
- **THEN** a linha não é apresentada de forma neutra, como valor desconhecido, e o rótulo não é o de `ProviderNotConfigured`

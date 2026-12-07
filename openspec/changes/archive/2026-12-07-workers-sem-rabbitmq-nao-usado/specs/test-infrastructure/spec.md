## ADDED Requirements

### Requirement: Entrada direta no lugar do broker preserva a mensagem do fio
Um teste do `apps/workers` que troca o RabbitMQ usado só como gatilho ou transporte pela entrada pública do serviço (`AgentExecutionService.ExecuteAsync`) ou por um publisher em memória atrás do `ITaskJobPublisher` SHALL entregar ao serviço o `TaskJobMessage` depois da mesma serialização e desserialização JSON que o `RabbitMqTaskJobPublisher` e o `TaskJobConsumer` fazem, com as mesmas opções. O publisher em memória SHALL ser criado por caso, SHALL aguardar no fim do caso toda execução que despachou, e no modo de retenção SHALL guardar o job sem executá-lo.

#### Scenario: Campo da mensagem que só existe no fio continua exercitado
- **WHEN** a `PushNotificationEndToEndTests` entra pela chamada direta com um `PushNotificationConfig` na mensagem
- **THEN** o serviço recebe a configuração desserializada do JSON, e com o `PushNotificationConfig` do `TaskJobMessage` do workers marcado `[JsonIgnore]` (defeito temporário que só a ida e volta JSON revela) a classe reprova

#### Scenario: Execução despachada não sobrevive ao caso
- **WHEN** um caso da `AgentDelegationExecutionTests` termina com um job despachado pelo publisher em memória ainda em execução
- **THEN** o caso aguarda essa execução antes de descartar os hosts, e nenhum caso seguinte vê estado dela

#### Scenario: Target retido nunca é executado
- **WHEN** um caso de uma instância só usa o publisher em memória no modo de retenção
- **THEN** a task do Target fica em `submitted` com o job guardado, e o Source termina pelo prazo da delegação, como com um slot ocupado no broker

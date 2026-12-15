## ADDED Requirements

### Requirement: Servidor compartilhado órfão é removido no início do processo seguinte
O servidor Postgres compartilhado SHALL subir com rótulos que identificam o processo dono: o PID, o instante de início do processo e a máquina. Antes de subir o próprio servidor, o processo de teste SHALL remover os contêineres com o rótulo do servidor compartilhado cujo dono, na mesma máquina, não é mais um processo vivo com aquele PID e com o instante de início dentro de uma tolerância declarada na change (±1 s, porque duas leituras do instante do mesmo processo podem diferir). Contêiner com dono vivo, de outra máquina, ou sem os rótulos do dono SHALL ficar, e o processo SHALL registrar no log de teste quantos achou e quantos removeu. A correção SHALL valer qualquer que seja o jeito como o processo anterior terminou, sem depender do descarte no fim do processo.

#### Scenario: O servidor de um processo que terminou é removido
- **WHEN** existe um contêiner com o rótulo do servidor compartilhado cujo PID dono, nesta máquina, não é de nenhum processo vivo
- **THEN** o processo de teste seguinte o remove antes de subir o próprio servidor

#### Scenario: O servidor de um processo vivo fica
- **WHEN** duas suítes rodam ao mesmo tempo na mesma máquina, cada uma com o próprio servidor compartilhado
- **THEN** a limpeza de uma não remove o servidor da outra, e as duas terminam com os próprios bancos

#### Scenario: Outra leitura do instante do mesmo processo não o torna órfão
- **WHEN** o rótulo do dono traz o PID de um processo vivo e um instante de início que difere do lido agora por menos que a tolerância
- **THEN** o servidor fica

#### Scenario: PID reaproveitado não protege o órfão
- **WHEN** o PID dono de um servidor órfão pertence agora a outro processo, com instante de início fora da tolerância
- **THEN** o servidor é removido como órfão

#### Scenario: Contêiner sem dono registrado não é removido
- **WHEN** existe um contêiner com o rótulo do servidor compartilhado e sem os rótulos do dono
- **THEN** a limpeza não o remove, e o conta no log

## MODIFIED Requirements

### Requirement: Fechamento da fatia mede contra a baseline
Toda change que trocar infraestrutura de teste SHALL registrar, na baseline e no fechamento de cada suíte afetada, a saída completa em arquivo, a duração, o número de casos aprovados, reprovados e ignorados, o número de contêineres iniciados por imagem e a CPU mínima e mediana pela medida da máquina em que roda (o `CPU_Speed_Limit` no macOS; numa máquina sem ele, a medida que a change declarar, com a fonte), e, para o `apps/api`, as threads efetivas lidas do `.trx` e o veredito da regra assimétrica; baseline e fechamento SHALL rodar em rodadas alternadas no mesmo regime e na mesma máquina, e uma série que o regime de CPU não deixe separar SHALL ser registrada como inconclusiva. A definição de rodada comparável SHALL ser registrada no design da change antes da primeira rodada da série, com dois critérios que valem do início ao fim da rodada: o de CPU, com o limiar, e o de contêineres, só os da própria suíte iniciados na janela; junto dela SHALL ficar o mínimo de rodadas comparáveis por lado e a regra para mudança na `main` durante a série. A fatia SHALL fechar com as próprias suítes sem nenhum caso reprovado e sem nenhum ignorado.

#### Scenario: A duração é comparada no mesmo registro
- **WHEN** a fatia fecha
- **THEN** o registro traz, por suíte e por rodada, a duração e os contêineres da baseline e do fechamento lado a lado, com a CPU de cada rodada

#### Scenario: Série sem separação é inconclusiva
- **WHEN** as durações da baseline e do fechamento se sobrepõem e a CPU das rodadas difere a ponto de explicar a diferença
- **THEN** o registro diz que a série é inconclusiva, em vez de atribuir o ganho à fatia

#### Scenario: Rodada fora do critério não entra na faixa
- **WHEN** uma rodada da série fica abaixo do limiar de CPU registrado antes da série, ou a janela dela tem contêiner iniciado que não é da própria suíte
- **THEN** a rodada fica registrada com o motivo, fora da faixa comparável, e a série continua alternando até o mínimo de rodadas comparáveis por lado

#### Scenario: Critério não muda depois do resultado
- **WHEN** a série do fechamento já começou
- **THEN** o limiar de CPU, a regra de contêineres e o mínimo de rodadas são os registrados antes dela, e nenhuma rodada é acrescentada ou retirada para desfazer uma sobreposição

#### Scenario: A fatia não fecha com ignorado nem com reprovado
- **WHEN** uma suíte da fatia tem, no fechamento, um caso reprovado ou um caso ignorado
- **THEN** a fatia não fecha, e a baseline da mesma suíte registra os reprovados e os ignorados que já existiam

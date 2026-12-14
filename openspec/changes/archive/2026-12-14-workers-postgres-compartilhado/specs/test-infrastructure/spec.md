## MODIFIED Requirements

### Requirement: Fechamento da fatia mede contra a baseline
Toda change que trocar infraestrutura de teste SHALL registrar, na baseline e no fechamento de cada suíte afetada, a saída completa em arquivo, a duração, o número de casos, o número de contêineres iniciados por imagem e a CPU mínima e mediana pela medida da máquina em que roda (o `CPU_Speed_Limit` no macOS; numa máquina sem ele, a medida que a change declarar, com a fonte), e, para o `apps/api`, as threads efetivas lidas do `.trx` e o veredito da regra assimétrica; baseline e fechamento SHALL rodar em rodadas alternadas no mesmo regime e na mesma máquina, e uma série que o regime de CPU não deixe separar SHALL ser registrada como inconclusiva. A definição de rodada comparável SHALL ser registrada no design da change antes da primeira rodada da série, com dois critérios que valem do início ao fim da rodada: o de CPU, com o limiar, e o de contêineres, só os da própria suíte iniciados na janela; junto dela SHALL ficar o mínimo de rodadas comparáveis por lado e a regra para mudança na `main` durante a série.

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

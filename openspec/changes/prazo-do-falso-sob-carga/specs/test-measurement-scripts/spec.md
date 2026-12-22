## ADDED Requirements

### Requirement: O teste dos roteiros não depende de o processo falso partir dentro de um prazo curto
Os testes de `scripts/tests/` que exercitam os roteiros de `scripts/medicao/` com processos falsos SHALL tirar do caminho de todo prazo curto o que não é do roteiro: os executáveis falsos (o `podman` e o `pmset`) SHALL ser escritos uma vez por processo de teste e executados uma vez antes do primeiro cenário, e nenhum cenário SHALL escrever o próprio executável falso que um prazo curto alcança. Todo prazo curto que depende de um processo falso começar SHALL ter folga de pelo menos 5× o máximo medido com a pior carga registrada, com a medida citada ao lado do valor. Quando um caso afirma que nenhum processo ficou vivo depois de um prazo estourado, SHALL afirmar antes que o processo cujo encerramento ele confere chegou a partir. Nenhum desses arranjos SHALL mudar o comportamento dos roteiros.

#### Scenario: O falso não é recém-escrito quando o prazo começa
- **WHEN** um cenário do `EmParalelo` chama o `vm.py` com o `podman machine ssh` falso que trava e o prazo de 3 s
- **THEN** o arquivo do `podman` falso já foi executado antes do disparo, e o tempo até o falso e o filho dele gravarem o PID fica abaixo de 1/5 do prazo na medida com a pior carga

#### Scenario: A asserção de órfão olha a suíte que partiu
- **WHEN** a suíte falsa de um cenário dorme além do limite e o `vm.py suite` a encerra
- **THEN** o caso exige o PID da suíte falsa antes de exigir que nenhum processo ficou vivo, e reprova com "a suíte falsa não chegou a partir" quando ela não gravou o PID

#### Scenario: O limite da suíte que dorme vem da medida
- **WHEN** um caso usa um limite curto para a suíte falsa que nunca termina
- **THEN** o limite é pelo menos 5× o máximo medido, com a pior carga, do disparo da suíte até ela gravar o PID

#### Scenario: O encerramento do grupo continua provado
- **WHEN** o `vm.py suite` deixa de encerrar o grupo no estouro do limite
- **THEN** o caso da suíte que não termina reprova, porque a suíte que partiu continua viva

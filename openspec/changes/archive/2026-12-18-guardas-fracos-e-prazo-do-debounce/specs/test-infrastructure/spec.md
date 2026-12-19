## ADDED Requirements

### Requirement: Guarda fraco sai com o defeito provado
Um caso registrado como guarda que passa com o defeito que deveria pegar (item em aberto no `02-HISTORICO_E_STATUS.md`) SHALL ter uma de três saídas, com a escolha e o motivo no design da change e no `02`. A primeira é tornar o caso discriminante sem mudar código de produção: forçar o interleaving que a corrida precisaria, por um ponto de espera do próprio teste com prazo, ou trocar a conexão do caso para uma em que o efeito do defeito fique visível. A segunda é escrever um caso novo que reprove com o defeito, quando nenhum caso existente pode vê-lo. A terceira é remover o caso, aceita só quando outro caso nomeado já reprova com o mesmo defeito, provado pelo `scripts/medicao/guarda.py`. Todo caso alterado ou novo SHALL reprovar com o defeito em 3 de 3 rodadas válidas e aprovar revertido em 3 de 3, com CPU 100 do início ao fim e sem `--blame-hang-timeout`. Um caso alterado SHALL manter o nome da baseline. Uma troca de nome SHALL ter o motivo registrado, e o `compare-trx.py` contra a baseline SHALL mostrar exatamente a troca.

#### Scenario: Corrida que não acontecia passa a acontecer
- **WHEN** um caso de duas instâncias passa com o lock removido porque a segunda instância só consulta depois do commit da primeira
- **THEN** o caso segura a primeira dentro da transação, por um ponto de espera do próprio teste com prazo, até a segunda terminar, e reprova com o lock removido em 3 de 3 rodadas

#### Scenario: Efeito escondido pelo pool fica visível
- **WHEN** o reset de sessão do pool desfaz o efeito do defeito antes da asserção
- **THEN** o caso usa uma conexão exclusiva sem o reset, e a asserção vê o efeito do defeito

#### Scenario: Defeito que nenhum caso enxerga
- **WHEN** o defeito só muda um efeito que nenhum caso afirma, e não há outro caso nomeado que o pegue
- **THEN** entra um caso novo que afirma esse efeito, e o `compare-trx.py` mostra só a adição dele

#### Scenario: Remoção sem outro guarda é recusada
- **WHEN** a saída proposta é remover o caso, e nenhum outro caso nomeado reprova com o mesmo defeito pelo `guarda.py`
- **THEN** o caso não é removido

### Requirement: Espera sobre caminho de produção tem prazo
Um caso de teste que espera uma chamada a código de produção que pode entrar em laço com um defeito (uma retentativa ou recursão sobre uma exceção do banco) SHALL esperar com prazo. O token passado à chamada é cancelado no prazo, e o estouro vira uma falha do próprio caso que nomeia a chamada. O defeito SHALL fazer o caso reprovar dentro da rodada, sem `--blame-hang-timeout` e sem que um tempo limite externo mate o processo de teste. O prazo não SHALL ser aumentado sem causa medida.

#### Scenario: Laço vira falha nomeada
- **WHEN** o índice único parcial de `pending_dispatches` perde o filtro, e a recepção da segunda mensagem entra na recursão do 23505
- **THEN** a espera estoura no prazo, o caso reprova com uma falha que nomeia a recepção, e a suíte segue para o próximo caso

#### Scenario: Prazo não muda o caso verde
- **WHEN** o código de produção está correto
- **THEN** cada recepção termina muito antes do prazo, e o caso aprova como na baseline

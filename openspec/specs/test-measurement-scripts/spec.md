# test-measurement-scripts Specification

## Purpose

Os roteiros de medição de suítes versionados em `scripts/medicao/`: a rodada e o passo com lock, espera por CPU e load e o veredito da regra assimétrica, com contagem, ignorados e um código de saída por veredito; a série alternada entre change e baseline; o guarda da convenção 15 com a tabela de defeitos em JSON; a comparação de rodadas por nome; e o levantamento de ignorados. O uso está no `scripts/medicao/README.md` e no `docs/development.md`. Definida pela change `roteiros-de-medicao` (#383, F4-0 da #357). O prazo de toda chamada à VM (código 11) e o limite de cada suíte (código 12) vêm da change `tempo-limite-chamadas-vm` (#393).
## Requirements
### Requirement: Os roteiros de medição ficam no repositório, sem caminho pessoal
Os roteiros com que uma change mede suítes, prova guardas pela convenção 15 e compara rodadas SHALL estar versionados em
`scripts/medicao/`. Nenhum deles SHALL conter caminho absoluto fixo, nome de usuário ou diretório pessoal. Worktree,
saída e suítes SHALL vir de argumento. O lock entre suítes e a saída padrão SHALL ficar em
`${XDG_CACHE_HOME:-$HOME/.cache}/buteco-agents/`. O que muda em `scripts/medicao/` SHALL cair na regra de `scripts/**`
do seletor, sem acrescentar passo aos dois de todo plano.

#### Scenario: Nenhum caminho pessoal
- **WHEN** o conteúdo de `scripts/medicao/` é procurado por `/Users/`, `/home/` e pelo nome do diretório pessoal de quem escreveu os roteiros
- **THEN** a busca volta vazia

#### Scenario: O mesmo lock dos roteiros antigos
- **WHEN** um roteiro do repositório e um do cache rodam ao mesmo tempo na mesma máquina, sem `XDG_CACHE_HOME` definida
- **THEN** o segundo a pedir o lock espera ou desiste com o código 75, e as duas suítes não rodam juntas

#### Scenario: O seletor não acrescenta passo
- **WHEN** o plano do seletor é pedido para um diff que só muda `scripts/medicao/suite.sh`
- **THEN** o plano tem só o `check-docs` e o `scripts-testes`

### Requirement: Uma rodada alcança todas as suítes do repositório
O `suite.sh` SHALL aceitar como passo cada uma das 12 suítes do repositório: as dez .NET (`api`, `workers`, `inbox`,
`connectors`, as três de `libs/` e as três de `tests/`), `frontend` e `scripts`. Para cada passo de teste, SHALL guardar
a saída integral e um arquivo de estado com o commit, a árvore, a duração, o código de saída, as contagens de aprovados,
reprovados e ignorados, a CPU mínima e mediana e o veredito. As suítes .NET também gravam o `.trx` e os contêineres
iniciados por imagem.

#### Scenario: Suíte sem passo conhecido
- **WHEN** o `suite.sh` recebe um passo que não está no mapa
- **THEN** sai com erro antes de rodar qualquer coisa, nomeando o passo

#### Scenario: Ignorado aparece na contagem
- **WHEN** uma suíte termina verde com um caso ignorado
- **THEN** o estado registra o ignorado na contagem, separado dos aprovados

### Requirement: Suíte sem caso executado nunca é aprovada
O veredito SHALL ser `VAZIA` quando a contagem da suíte (no `.trx`, no JUnit ou no resumo do `unittest`) não tem
nenhum caso executado, isto é, aprovados mais reprovados igual a 0, com qualquer código de saída e qualquer CPU. Isso
inclui total 0 e o caso em que todo caso foi ignorado. `VAZIA` SHALL nunca contar como `APROVADA`: o guarda SHALL não
contar uma rodada vazia como verde nem como "pegou", e a série SHALL não contar uma rodada vazia como comparável e
SHALL parar nela. Arquivo de resultado ausente ou ilegível SHALL ser tratado como total 0.

#### Scenario: Total 0 com saída 0
- **WHEN** a suíte sai com 0 e o arquivo de resultado tem 0 casos
- **THEN** o veredito é `VAZIA`, e não `APROVADA`

#### Scenario: Todo caso ignorado
- **WHEN** a suíte sai com 0 e todos os casos do arquivo de resultado são ignorados
- **THEN** o veredito é `VAZIA`

#### Scenario: Guarda com rodada vazia
- **WHEN** uma rodada do guarda, com o defeito ou revertido, tem 0 casos executados
- **THEN** a rodada não conta como "pegou" nem como verde, e o guarda a registra como vazia

#### Scenario: Série com rodada vazia
- **WHEN** uma rodada da série tem 0 casos executados
- **THEN** a rodada não é comparável e a série para, com o motivo no log

### Requirement: O veredito da rodada segue a regra assimétrica e registra a CPU
O veredito de cada passo SHALL ser `APROVADA` quando o código de saída é 0, com qualquer CPU. Com código diferente de 0,
SHALL ser `REPROVADA (válida)` quando a CPU mínima da janela é 100, e `INCONCLUSIVA` quando fica abaixo de 100. A CPU de
toda amostra SHALL ficar em arquivo. Numa máquina sem a medida de CPU, a CPU SHALL ser registrada como `n/d`, e a
reprovação SHALL ser `INCONCLUSIVA`. Quem decide o que uma reprovação inconclusiva significa é a regra da change que usa o
roteiro, não o roteiro. Na F4d, por exemplo, toda reprovação conta.

O veredito SHALL trazer a contagem de ignorados quando ela for maior que 0, por exemplo `APROVADA (1 ignorado)` ou
`REPROVADA (válida; 2 ignorados)`. O `suite.sh` e o `rodada.sh` SHALL aceitar uma opção (`--ignorado-reprova`) em que
uma suíte com ignorado maior que 0 tem veredito `REPROVADA (válida; N ignorados)` e o passo sai com código diferente
de 0, mesmo com a saída da ferramenta 0 e com qualquer CPU. Sem a opção, o ignorado só aparece no veredito.

Cada veredito SHALL ter o próprio código de saída: 0 `APROVADA`, 6 `REPROVADA (válida)`, 7 reprovada pelo
`--ignorado-reprova` sem caso reprovado, 8 `INCONCLUSIVA` e 9 `VAZIA`; um build que falha SHALL sair com 10, e uma chamada
à VM que não responde, com 11, e uma suíte morta pelo limite, com 12. O `suite.sh` e o `rodada.sh` SHALL sair com o código
mais grave dos passos, na precedência 6, 7, 12, 9, 10, 11, 8, a mesma no `contagem.py pior`, no README, na `docs/development.md` e nos comentários dos roteiros. Dentro do mesmo passo, a reprovação
SHALL vencer o ignorado: com caso reprovado, o veredito SHALL seguir a regra assimétrica (6 com CPU 100, 8 sem ela)
mesmo com `--ignorado-reprova`, e o rótulo SHALL continuar mostrando os ignorados.

#### Scenario: Reprovação com CPU 100 do início ao fim
- **WHEN** o código de saída é diferente de 0 e toda amostra da janela tem CPU 100
- **THEN** o veredito é `REPROVADA (válida)`

#### Scenario: Reprovação com CPU estrangulada
- **WHEN** o código de saída é diferente de 0 e uma amostra da janela tem CPU abaixo de 100
- **THEN** o veredito é `INCONCLUSIVA`, e não `APROVADA` nem `REPROVADA (válida)`

#### Scenario: Máquina sem a medida de CPU
- **WHEN** o `suite.sh` roda onde não há `pmset` e a suíte reprova
- **THEN** a CPU fica `n/d` e o veredito é `INCONCLUSIVA`

#### Scenario: Aprovada com ignorado
- **WHEN** a suíte sai com 0, com um caso ignorado, sem a opção `--ignorado-reprova`
- **THEN** o veredito é `APROVADA (1 ignorado)`

#### Scenario: Ignorado com a opção da F4d
- **WHEN** a suíte sai com 0, com um caso ignorado, com a opção `--ignorado-reprova`
- **THEN** o veredito é `REPROVADA (válida; 1 ignorado)` e o passo sai com 7

#### Scenario: Suíte que reprovou e ignorado não se confundem
- **WHEN** um passo reprova com CPU 100 e outro só tem ignorado com a opção `--ignorado-reprova`
- **THEN** o primeiro sai com 6 e o segundo com 7, e a rodada com os dois sai com 6

#### Scenario: Ignorado e reprovado no mesmo passo
- **WHEN** um passo tem um caso ignorado e um caso reprovado, com CPU 100 do início ao fim, com a opção `--ignorado-reprova`
- **THEN** o veredito é `REPROVADA (válida; 1 ignorado)` e o passo sai com 6, não com 7
- **AND** com uma amostra abaixo de 100, o veredito é `INCONCLUSIVA (1 ignorado)` e o passo sai com 8

#### Scenario: VM que não responde na precedência
- **WHEN** o `contagem.py pior` recebe 11 junto com 8, com 10 ou com 6
- **THEN** devolve 11 com o 8, 10 com o 10 e 6 com o 6

#### Scenario: Limite estourado na precedência
- **WHEN** o `contagem.py pior` recebe 12 junto com 9, com 11 ou com 7
- **THEN** devolve 12 com o 9 e com o 11, e 7 com o 7

### Requirement: O guarda aplica só o defeito nomeado e devolve o arquivo idêntico
O `guarda.py` SHALL ler o defeito de um arquivo de tabela passado como argumento, e não do próprio código. Antes de
aplicar, SHALL conferir que cada linha da faixa contém o trecho registrado, e SHALL abortar sem mudar nada se uma não
contiver. SHALL guardar uma cópia do arquivo com o sha256, aplicar só a faixa e registrar o diff. Depois de até 3
rodadas válidas com o defeito, SHALL restaurar o arquivo pela cópia, conferir que o sha256 é o original e tocar o mtime,
mesmo quando uma rodada falha ou é interrompida.

Uma rodada com o defeito SHALL contar como "pegou" só quando **todos** os casos listados em `casos` da tabela têm ao
menos um resultado reprovado. Reprovação de outro caso, fora da lista, SHALL ficar registrada, mas não conta. Uma rodada
revertida SHALL contar como verde só quando a suíte sai com 0, tem caso executado, e todos os resultados dos casos
listados são aprovados. Um caso listado que não aparece no arquivo de resultado de uma rodada SHALL ser erro do guarda,
registrado com o nome do caso, e a rodada SHALL não contar como "pegou" nem como verde.

#### Scenario: Reprova outro caso, não o nomeado
- **WHEN** com o defeito, a rodada reprova um caso que não está em `casos`, e os casos de `casos` passam
- **THEN** a rodada não conta como "pegou", e o resultado do guarda registra 0 rodadas que pegaram

#### Scenario: Caso nomeado ausente
- **WHEN** um caso de `casos` não aparece no arquivo de resultado de uma rodada revertida verde
- **THEN** o guarda registra o erro com o nome do caso, e a rodada não conta como verde

#### Scenario: Trecho não confere
- **WHEN** uma linha da faixa do defeito não contém o trecho registrado na tabela
- **THEN** o guarda aborta antes de escrever no arquivo, e o arquivo continua com o sha256 de antes

#### Scenario: Restauração conferida
- **WHEN** o guarda termina, com sucesso, com falha da suíte ou interrompido depois de aplicar o defeito
- **THEN** o arquivo tem o sha256 de antes do defeito, e o mtime é posterior ao da aplicação

### Requirement: A comparação entre rodadas é por nome, como multiconjunto
O `compare-trx.py` e o `nomes-trx.py` SHALL comparar resultados pelo nome do caso, argumentos de `Theory` incluídos,
como multiconjunto. GUID gerado no próprio teste, inteiro ou truncado pelo xUnit, SHALL virar `<guid>` antes da
comparação. A troca SHALL ser contada.

#### Scenario: GUID diferente entre rodadas
- **WHEN** o mesmo caso aparece nas duas rodadas com GUIDs diferentes no nome
- **THEN** a comparação não aponta caso sem par

#### Scenario: Caso que sumiu
- **WHEN** um caso da baseline não aparece no fechamento
- **THEN** a comparação o lista como sem par, com o resultado da baseline

### Requirement: O levantamento de ignorados cobre as três famílias e falha quando acha
O `ignorados.sh` SHALL procurar, nos arquivos versionados:
- nos projetos de teste .NET: `Skip`, `SkippableFact`, `SkippableTheory`, `Skip.If` e `Assert.Skip`;
- em `apps/frontend`: `.skip`, `.todo`, `.only`, `.skipIf`, `.runIf`, o `.skip()` de contexto do vitest (por exemplo
  `ctx.skip()`), `xit` e `xdescribe`, além de exclusões de arquivo no `vite.config.ts`;
- em `scripts/`: `skip`, `skipTest` e `xfail`.

SHALL sair com 0 e sem listagem quando nada é achado, e com código diferente de 0, listando arquivo e linha, quando
algo é achado. O levantamento é um indício por texto: a prova de que uma suíte não tem ignorado SHALL ser a contagem de
ignorados no `.trx`, no JUnit ou no resumo do `unittest` da rodada, e o `README.md` SHALL dizer isso.

#### Scenario: Um Skip de exemplo
- **WHEN** um arquivo de teste .NET numa árvore temporária tem um `[Fact(Skip = "...")]`
- **THEN** o levantamento sai com código diferente de 0 e lista esse arquivo e essa linha

#### Scenario: runIf e skip de contexto no frontend
- **WHEN** um teste do `apps/frontend` numa árvore temporária usa `it.runIf(...)`, e outro chama `ctx.skip()`
- **THEN** o levantamento lista as duas linhas e sai com código diferente de 0

#### Scenario: Árvore sem ignorado
- **WHEN** a árvore não tem nenhum dos padrões
- **THEN** o levantamento sai com 0 e sem listagem

### Requirement: A série para quando a main muda no binário
O `serie.py` SHALL, antes de cada rodada, buscar a `origin/main` e registrar o diff dela contra o commit de partida da
série. SHALL parar quando o diff tocar caminhos que mudam o binário das suítes (`apps/`, `libs/`, `tests/`,
`Directory.*.props` e `global.json`), e registrar o motivo. O critério de rodada comparável (CPU mínima e contêineres
esperados por lado) e o mínimo de rodadas comparáveis por lado SHALL vir de argumento, e SHALL ser gravados no log da
série antes da primeira rodada.

#### Scenario: Main muda só em documentação
- **WHEN** a `origin/main` avança durante a série com um commit que só muda `docs/`
- **THEN** a série continua, e o log registra o diff

#### Scenario: Main muda no binário
- **WHEN** a `origin/main` avança durante a série com um commit que muda `apps/api/`
- **THEN** a série para antes da rodada seguinte, com o motivo no log

### Requirement: Toda chamada à VM tem prazo, e a VM que não responde sai com 11
Toda chamada dos roteiros de `scripts/medicao/` à VM do Podman SHALL passar por um auxiliar único,
`scripts/medicao/vm.py`: o `podman machine ssh`, o `podman ps`, o `podman ps -a` e o encerramento do `podman events`, com prazo de
`MEDICAO_PRAZO_VM` segundos (30 por padrão) por chamada, e de `MEDICAO_PRAZO_EVENTS` segundos (10 por padrão) entre o
`kill` do `podman events` e o `kill -9`. O auxiliar SHALL funcionar sem o `timeout` do coreutils. Ao estourar o prazo,
SHALL encerrar o grupo de processos da chamada inteiro, sem deixar processo órfão. Uma chamada que estoura o prazo ou
sai com código diferente de 0 SHALL sair com 11, "VM não respondeu", e o motivo SHALL nomear a chamada e a causa:
`prazo`, com o prazo, ou `erro`, com o código. O `podman events` que só termina com `kill -9` SHALL também sair com 11,
porque a contagem de contêineres pode estar incompleta. `MEDICAO_PRAZO_EVENTS` SHALL ser documentado como uso de teste. Uma chamada que não toca a VM, como o `podman machine inspect`, SHALL ficar sem prazo só com o motivo registrado
no design da change que a deixou de fora.

Um passo com uma chamada em 11 SHALL nunca sair `APROVADA`. Antes da suíte, a suíte SHALL não rodar. Depois dela, o
código do passo SHALL ser o mais grave entre o do veredito e o 11: 6, 7, 9, 10 e 12 prevalecem, e só 0 e 8 viram 11. O arquivo de estado e o `runner.log` SHALL registrar
"VM não respondeu" com a chamada. O `suite.sh` e o `rodada.sh` SHALL não seguir para o passo seguinte. O `podman ps -a`
da conferência de outro dono que falha ou não responde SHALL sair com 11 e SHALL nunca ser lido como VM vazia.

O `serie.py` SHALL parar na primeira rodada com 11, registrar `PARADA <rodada>: VM não respondeu (<chamada>)` e sair
com 11, sem contar a rodada como comparável. O `guarda.py` SHALL restaurar o arquivo do defeito como em qualquer
interrupção, registrar o motivo, não rodar a fase seguinte e sair com 11, e não com 1.

#### Scenario: ssh que não volta
- **WHEN** o `podman machine ssh` do acerto do relógio não responde dentro do prazo
- **THEN** o `suite.sh` sai com 11 logo depois do prazo, sem rodar a suíte, e o estado termina em `VM NÃO RESPONDEU`
- **AND** nem o `podman` nem o filho dele seguem vivos depois da saída

#### Scenario: podman events que não encerra
- **WHEN** o `podman events` ignora o `kill` no fim do passo
- **THEN** recebe `kill -9` depois do prazo de encerramento, o passo sai com 11, e não com 0, e o estado registra o motivo

#### Scenario: Conferência de outro dono que falha
- **WHEN** o `podman ps -a` da conferência de outro dono sai com erro ou não responde
- **THEN** o `rodada.sh` sai com 11 e não larga o passo como se a VM estivesse vazia

#### Scenario: Retrato depois parado com a suíte verde
- **WHEN** a suíte termina aprovada e o `free -m` do retrato depois não responde
- **THEN** o passo sai com 11, não com 0, e o `runner.log` registra a chamada

#### Scenario: Série e guarda com a VM parada
- **WHEN** o `rodada.sh` sai com 11 numa rodada da série ou do guarda
- **THEN** o `serie.py` e o `guarda.py` saem com 11 com o motivo no log, e o guarda deixa o arquivo restaurado com o
  sha256 original

#### Scenario: O teste do executor que não responde nunca trava
- **WHEN** o prazo é removido do auxiliar e o teste roda com um `podman` falso que dorme além do prazo
- **THEN** o teste reprova pelo prazo do próprio teste, sem travar a suíte `scripts`

#### Scenario: Reprovação válida com a VM parada depois
- **WHEN** a suíte reprova com CPU 100 e o retrato depois não responde
- **THEN** o passo sai com 6, e o estado e o `runner.log` registram também o 11

### Requirement: Cada suíte tem um limite largo, e a suíte morta por ele sai com 12
O `suite.sh` SHALL rodar o teste de cada passo (o `dotnet test`, o `npm test` ou o `unittest`, não o build) com o limite
da suíte, lido de `scripts/medicao/limites-suite.txt`. O arquivo SHALL ter uma linha por suíte do `suite.sh`, com o
limite em segundos, o máximo medido nas saídas guardadas e a origem do número. O limite SHALL ser 5 vezes o máximo
medido, arredondado para cima em minutos, com piso de 10 min. Uma suíte sem linha no arquivo SHALL ser passo inválido,
recusado antes do lock. Ao estourar o limite, o grupo de processos da suíte SHALL ser encerrado, e o passo SHALL sair com
12 e veredito `LIMITE ESTOURADO`, com o limite e a CPU, e nunca `APROVADA`, `VAZIA` ou `INCONCLUSIVA`. O `suite.sh` e o
`rodada.sh` SHALL não seguir para o passo seguinte, e o `serie.py` e o `guarda.py` SHALL parar com 12 e o motivo.

#### Scenario: Suíte que não termina
- **WHEN** a suíte de um passo não termina dentro do limite
- **THEN** o passo sai com 12 logo depois do limite, o estado termina em `LIMITE ESTOURADO` e nenhum processo da suíte segue vivo

#### Scenario: Rodada com a suíte morta
- **WHEN** o primeiro de dois passos do `rodada.sh` sai com 12
- **THEN** o segundo não larga, e a rodada sai com 12

#### Scenario: Toda suíte tem limite com origem
- **WHEN** o `limites-suite.txt` é comparado com as suítes do `suite.sh`
- **THEN** toda suíte tem linha, e cada limite é o máximo registrado vezes 5, arredondado para cima em minutos, com piso de 10 min

#### Scenario: O teste da suíte que não termina nunca trava
- **WHEN** o limite é removido do auxiliar e o teste roda com uma suíte que não termina
- **THEN** o teste reprova pelo prazo do próprio teste, sem travar a suíte `scripts`

### Requirement: O guarda sai com o código da tabela quando a rodada não larga
O `guarda.py` SHALL sair com 3 quando a VM tem contêiner de outro dono, com 11 quando a VM não respondeu e com 12 quando
a suíte estourou o limite, sempre depois de restaurar o arquivo do defeito e de registrar o motivo no log. SHALL sair com
1 só quando o defeito não foi provado, e o README SHALL listar os mesmos códigos.

#### Scenario: Contêiner de outro dono no guarda
- **WHEN** o `rodada.sh` do guarda sai com 3
- **THEN** o `guarda.py` sai com 3, não com 1, com o motivo no log e o arquivo restaurado com o sha256 original

### Requirement: O passo frontend guarda o relatório dos lentos
O passo `frontend` do `suite.sh` SHALL rodar a suíte com o reporter dos casos mais lentos, quando ele existe no
worktree. Ele SHALL gravar o bloco do relatório em `frontend-lentos.txt` e SHALL escrever no estado uma linha
`lentos:` com o maior caso e o número de casos acima de 1/5 do `testTimeout`. Num worktree sem o reporter, o passo
SHALL rodar como antes, e a linha SHALL dizer que o reporter não existe ali.

#### Scenario: Worktree com o reporter
- **WHEN** o passo `frontend` roda num worktree que tem `apps/frontend/src/test/slowestCasesReporter.ts`
- **THEN** a saída tem o `frontend-lentos.txt`, e o estado tem a linha `lentos:` com o maior caso

#### Scenario: Baseline anterior ao reporter
- **WHEN** o passo `frontend` roda num worktree sem o reporter
- **THEN** a suíte roda com os reporters de antes, o veredito não muda, e a linha diz `lentos: sem o reporter neste
  worktree`

### Requirement: O guarda roda no frontend
O `suite.sh` SHALL aceitar o passo `filt-frontend`, que roda o Vitest só nos arquivos de teste do `FILTRO`. O
`guarda.py` SHALL rodar um defeito com a suíte `frontend` sem build, lendo o JUnit. Um caso da tabela SHALL casar com o
começo do último segmento do nome do JUnit (`<arquivo> > <describe> > <caso>`).

#### Scenario: Guarda do frontend
- **WHEN** a tabela do guarda tem um defeito com a suíte `frontend` e o arquivo de teste no `filtro`
- **THEN** cada rodada roda só aquele arquivo, nenhum build é chamado, e o veredito sai dos casos nomeados no JUnit

#### Scenario: Build do frontend
- **WHEN** o `suite.sh` recebe o passo `build-frontend`
- **THEN** sai com 2, nomeando o passo

### Requirement: A comparação por nome lê também o JUnit do Vitest
O `compare-trx.py` SHALL comparar dois `.trx` ou dois JUnit do Vitest, como multiconjunto de nome e resultado. No
JUnit, o nome SHALL ser `<arquivo> > <caso>`, e o resultado SHALL vir no vocabulário do `.trx` (Passed, Failed e
NotExecuted). Dois arquivos de formatos diferentes SHALL sair com 2.

#### Scenario: Caso sumido de outro arquivo do JUnit
- **WHEN** um caso do segundo arquivo de teste do JUnit da baseline não está no JUnit do fechamento
- **THEN** a comparação o lista como sem par, com o nome do arquivo e o resultado

#### Scenario: Formatos misturados
- **WHEN** a baseline é um `.trx` e o fechamento é um JUnit
- **THEN** a comparação sai com 2, dizendo que os formatos são diferentes


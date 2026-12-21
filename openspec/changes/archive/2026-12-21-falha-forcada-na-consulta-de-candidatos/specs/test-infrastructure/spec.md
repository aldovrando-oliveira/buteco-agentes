## ADDED Requirements

### Requirement: Falha forçada atinge só a operação que o caso nomeia
Uma falha forçada num teste .NET por interceptor ou dublê SHALL ser armada de modo que só a operação nomeada pelo caso
possa consumi-la. Nenhum outro caminho do mesmo host, como uma releitura, uma gravação ou outro serviço de fundo, SHALL
poder consumi-la antes. Isso vale sem depender de tempo nem de a CPU estar livre.

- **Armada antes do arranjo.** Quando a operação nomeada roda num ciclo de fundo, a falha SHALL ser armada antes de o
  dado que a dispara existir, para que nenhum ciclo anterior ao armar o tenha processado.
- **Reconhecida pelo comando.** A falha SHALL reconhecer a operação por algo que só ela tem, e não por um fragmento que
  outros comandos também contêm.
- **Modo de falha ruidoso.** Se a operação mudar de forma e o reconhecimento deixar de casar, o caso SHALL reprovar com
  o nome dele, e nunca aprovar sem ter forçado a falha.
- **A recuperação provada.** Um caso que afirma a recuperação depois da falha SHALL observar só efeitos posteriores a
  ela.

#### Scenario: A varredura já processando o candidato não consome a falha
- **WHEN** a varredura do debounce já achou o candidato e está na reivindicação quando o caso da consulta de candidatos
  arma a falha
- **THEN** a falha não é lançada na reivindicação nem na releitura, e a primeira consulta de candidatos depois do armar
  é a que falha

#### Scenario: A consulta mudou de forma
- **WHEN** a consulta de candidatos deixa de ter o que o reconhecimento procura
- **THEN** nenhuma falha é lançada, e o caso reprova pelo prazo, com o nome dele

#### Scenario: O guarda da consulta de candidatos
- **WHEN** a varredura perde o `catch` da consulta de candidatos
- **THEN** o caso reprova em 3 de 3 rodadas pelo `scripts/medicao/guarda.py`, e revertido aprova em 3 de 3

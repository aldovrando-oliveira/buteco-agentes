## ADDED Requirements

### Requirement: Captura do SQL emitido conta só a ação medida
A captura de comandos SQL de um teste do `apps/api` (`EmittedSqlCapture.CaptureAsync`) SHALL contar só os comandos da
ação medida:
- **os emitidos no fluxo da própria ação**, inclusive a chamada direta a um serviço;
- **os emitidos dentro de uma requisição HTTP** feita durante a ação.

Um comando que um serviço em segundo plano do mesmo host executa enquanto a janela está aberta, como o aquecimento do
emissor ou uma varredura, SHALL ficar de fora. Isso vale sem depender de tempo nem de a CPU estar livre.

O guarda é um caso que força um comando de fundo dentro da janela. Ele SHALL reprovar com a captura do host inteiro e
aprovar com a correção, em 3 de 3 rodadas cada, provado pelo `scripts/medicao/guarda.py` com CPU 100.

#### Scenario: Comando de fundo dentro da janela fica de fora
- **WHEN** o catálogo de clientes do emissor sincroniza num fluxo sem contexto de execução do teste e sem requisição HTTP,
  dentro da janela de uma captura que mede o `GET /knowledge-bases/indexing-summary`
- **THEN** a captura devolve só os 2 comandos da requisição, e nenhum comando do catálogo

#### Scenario: Chamada direta no fluxo da ação continua contada
- **WHEN** a ação capturada chama um serviço direto, sem requisição HTTP, como a varredura de pedidos de indexação ou a
  limpeza de tokens
- **THEN** os comandos da chamada aparecem na captura

#### Scenario: Captura do host inteiro é pega pelo guarda
- **WHEN** a captura volta a contar todo comando do host com a janela aberta
- **THEN** o caso de guarda reprova em 3 de 3 rodadas

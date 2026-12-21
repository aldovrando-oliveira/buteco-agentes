## 1. Reprodução (feita na proposta)

- [x] 1.1 Instrumentação temporária, fora do commit (`rascunhos/instrumentacao-repro61.diff`)
- [x] 1.2 Controle sem atraso 3×, com atraso de 400 ms 3× e com o fragmento da reivindicação 3×, com CPU 100: a
      reivindicação consome a falha com `DebounceSweepService`/`DbUpdateException` e reproduz a assinatura da r1 (1/3
      natural, 3/3 forçado)
- [x] 1.3 Instrumentação revertida, os dois arquivos iguais ao `HEAD`

## 2. Correção, só no teste

- [ ] 2.1 `ThrowOnceOnCommandTextInterceptor`: armar com predicado sobre o comando (D2)
- [ ] 2.2 Teste de unidade do predicado: a releitura e a reivindicação não lançam; a consulta de candidatos lança uma vez
- [ ] 2.3 O caso arma antes do `ReceiveAsync`, com o comentário atualizado (D3)
- [ ] 2.4 Os dois `PollUntil` medidos pela linha `[prazo]` com a forma nova; folga ≥ 5× registrada, ou parar (D4)

## 3. Provas

- [ ] 3.1 g-1 pelo `guarda.py`: sem o `catch` da consulta de candidatos, 3/3 reprovando; revertido, 3/3 verde
- [ ] 3.2 A instrumentação da D1 sobre a forma nova: 3/3 consumidos na consulta de candidatos

## 4. Suítes e documentação

- [ ] 4.1 `check-docs`, `scripts/`, `apps/inbox` e `InboxOrchestratorRoundTrip` pelo `suite.sh --ignorado-reprova`, com
      código 0, e nomes pelo `compare-trx.py` contra a baseline em `88c763f`
- [ ] 4.2 `02` e `CHANGELOG` antes do archive; o comentário na #61 com a causa
- [ ] 4.3 Archive com sync; PR com `Closes #61`

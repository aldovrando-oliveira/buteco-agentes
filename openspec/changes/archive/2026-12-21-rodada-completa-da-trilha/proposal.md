**Issue:** #389

## Why

É o critério de fim da trilha da #352 (decisão do dono, 14/12/2026): todos os testes do repositório passam, sem erro e
sem ignorado. A F4d é a rodada completa que prova isso, sobre a `main` com a F4-0 a F4c4 mescladas, e fecha a #357 e a
#381.

## What Changes

- **Nenhuma mudança de código, de teste ou de roteiro.** A change só registra a rodada: o design, antes de largar, e o
  resultado no `02-HISTORICO_E_STATUS.md`, em "Critério de fim da trilha".
- **A rodada:** as 12 suítes, uma de cada vez, pelo `scripts/medicao/rodada.sh --ignorado-reprova`, num worktree
  destacado e limpo no commit da rodada, com a saída integral guardada em `~/.cache/buteco-agents/rodada-completa/`.
- **A regra de falha** é a registrada no `02` em 15/12/2026, antes da rodada. Se algo reprovar, a correção vai para uma
  change própria, na issue da intermitente, e uma rodada completa nova corre sobre a `main` corrigida.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

Nenhuma.

## Impact

- Só documentação: o `02` e esta change. Nenhum app, lib, teste ou roteiro muda.

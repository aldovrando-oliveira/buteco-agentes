## 1. Antes de largar

- [x] 1.1 PR #403 mesclado: worktrees da F4c4 removidos, branch local e remota apagadas (contidas na `main`)
- [x] 1.2 `main` atualizada; commit da rodada `88c763f`; branch `test/389-rodada-completa` e worktree destacado limpo
- [x] 1.3 VM sem contêiner e sem compose, memória livre e `main` parada, registrados (`pre/ambiente.txt`)
- [x] 1.4 `ignorados.sh` no commit da rodada: código 0, vazio
- [x] 1.5 Design com as 12 suítes, a ordem, o `limites-suite.txt` em vigor e a regra de falha, antes de largar

## 2. A rodada

- [x] 2.1 As 12 suítes pelo condutor, uma por vez, com `--ignorado-reprova`, sem editar o worktree (r1: parou no `inbox`, código 6; r2 em `41d2b1e`, até o fim: as 12 com código 0, zero ignorados)

## 3. Depois

- [x] 3.1 Tabela por suíte (r1, o diagnóstico das suítes 4 a 12 e a r2)
- [x] 3.2 Comparação de nomes contra a baseline mais recente de cada suíte (`compare-trx.py`)
- [x] 3.3 Relatório dos lentos do frontend
- [x] 3.4 Com tudo em 0 e zero ignorado: registro no `02`, em "Critério de fim da trilha"; reprovação: parar e levar ao dono

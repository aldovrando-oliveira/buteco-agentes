#!/bin/zsh
# Uma rodada de passos do suite.sh com o registro da VM (change roteiros-de-medicao, #383; vem do 356-rodada.sh da F3).
# Antes e depois de cada passo de teste: `podman ps -a` e `free -m` da VM. Com a VM ocupada por contêiner de outro dono,
# a rodada não larga (exit 3); o servidor Postgres compartilhado órfão (rótulo buteco.tests.shared-postgres), que a
# limpeza dos próprios testes remove, só fica registrado. Espera o lock (exit 75 do suite.sh) em vez de desistir.
#
# uso: rodada.sh [--ignorado-reprova] <worktree> <saida> <passo>...
# Sai com 3 se a VM não estava livre; se não, com o código mais grave dos passos (o `pior` do contagem.py: 6, 7, 12, 9,
# 10, 11, 8) ou 0. A tabela dos códigos está no contagem.py e no README.
# Toda chamada à VM passa pelo vm.py, com prazo (change tempo-limite-chamadas-vm, #393). Uma que estoura o prazo ou sai
# com erro dá 11, com a linha no runner.log: no retrato antes ou na conferência de outro dono, o passo não larga (e um
# `podman ps -a` que falha nunca é lido como VM vazia); no retrato depois, o código do passo é o pior entre o dele e o
# 11. Com 11 ou 12 (suíte morta pelo limite), a rodada não segue para o passo seguinte.
set -u
R=${0:A:h}/suite.sh
CONTAGEM=${0:A:h}/contagem.py
VM=(python3 -B ${0:A:h}/vm.py)
IGN=()
if [[ ${1:-} == --ignorado-reprova ]]; then IGN=(--ignorado-reprova); shift; fi
if (( $# < 3 )); then echo "uso: rodada.sh [--ignorado-reprova] <worktree> <saida> <passo>..." >&2; exit 2; fi
WT=$1; O=$2; shift 2; mkdir -p $O
MOT=$O/vm-motivo.txt
TEM_PODMAN=0; (( $+commands[podman] )) && TEM_PODMAN=1
vm() {  # o retrato; sai com 11 na primeira chamada que estoura o prazo ou falha
  echo "== $1 $(date '+%F %T')"
  if (( TEM_PODMAN )); then
    echo "podman ps -a:"; $VM --motivo $MOT chamar "podman ps -a (retrato $1)" -- podman ps -a --format '{{.Names}} {{.Image}} {{.Status}} {{.Labels}}' || return 11
    echo "free -m (VM):"; $VM --motivo $MOT chamar "podman machine ssh free -m (retrato $1)" -- podman machine ssh free -m || return 11
  else
    echo "podman ausente: VM não registrada"
  fi
}
nao_respondeu() { echo "$(date +%T) $1 $(tail -1 $MOT)" >> $O/runner.log; }
run() { while :; do "$@"; rc=$?; (( rc == 75 )) || return $rc; echo "$(date +%T) lock ocupado, esperando" >> $O/runner.log; sleep 60; done; }
CODIGOS=()
for s in "$@"; do
  if [[ $s == build-* ]]; then
    run $R $IGN $WT $O $s; rc=$?; CODIGOS+=($rc)
    echo "$(date +%T) $s: $(tail -1 $O/$s-estado.txt 2>/dev/null)" >> $O/runner.log; continue
  fi
  if ! vm antes > $O/$s-vm-antes.txt; then
    nao_respondeu "$s NÃO LARGOU:"; CODIGOS+=(11); break
  fi
  if (( TEM_PODMAN )); then
    if ! lista=$($VM --motivo $MOT chamar "podman ps -a (outro dono)" -- podman ps -a --format '{{.Names}} {{.Labels}}' 2>/dev/null); then
      nao_respondeu "$s NÃO LARGOU:"; CODIGOS+=(11); break
    fi
    outros=$(print -r -- "$lista" | grep -v 'buteco.tests.shared-postgres' | grep -c .)
    if (( outros > 0 )); then
      echo "$(date +%T) $s NÃO LARGOU: VM com contêiner de outro dono (ver $s-vm-antes.txt)" >> $O/runner.log; exit 3
    fi
  fi
  run $R $IGN $WT $O $s; rc=$?
  PARA=0; (( rc == 11 || rc == 12 )) && PARA=1
  if ! vm depois > $O/$s-vm-depois.txt; then
    nao_respondeu "$s retrato depois:"; rc=$(python3 -B $CONTAGEM pior $rc 11); PARA=1
  fi
  CODIGOS+=($rc)
  echo "$(date +%T) $s fim: $(tail -1 $O/$s-estado.txt 2>/dev/null)" >> $O/runner.log
  (( PARA )) && break
done
exit $(python3 -B $CONTAGEM pior 0 $CODIGOS)

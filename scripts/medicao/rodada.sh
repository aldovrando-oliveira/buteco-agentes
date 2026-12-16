#!/bin/zsh
# Uma rodada de passos do suite.sh com o registro da VM (change roteiros-de-medicao, #383; vem do 356-rodada.sh da F3).
# Antes e depois de cada passo de teste: `podman ps -a` e `free -m` da VM. Com a VM ocupada por contêiner de outro dono,
# a rodada não larga (exit 3); o servidor Postgres compartilhado órfão (rótulo buteco.tests.shared-postgres), que a
# limpeza dos próprios testes remove, só fica registrado. Espera o lock (exit 75 do suite.sh) em vez de desistir.
#
# uso: rodada.sh [--ignorado-reprova] <worktree> <saida> <passo>...
# Sai com 3 se a VM não estava livre; se não, com o código mais grave dos passos (o `pior` do contagem.py: 6, 7, 9, 10, 8)
# ou 0. A tabela dos códigos está no contagem.py e no README.
set -u
R=${0:A:h}/suite.sh
CONTAGEM=${0:A:h}/contagem.py
IGN=()
if [[ ${1:-} == --ignorado-reprova ]]; then IGN=(--ignorado-reprova); shift; fi
if (( $# < 3 )); then echo "uso: rodada.sh [--ignorado-reprova] <worktree> <saida> <passo>..." >&2; exit 2; fi
WT=$1; O=$2; shift 2; mkdir -p $O
TEM_PODMAN=0; (( $+commands[podman] )) && TEM_PODMAN=1
vm() {
  echo "== $1 $(date '+%F %T')"
  if (( TEM_PODMAN )); then
    echo "podman ps -a:"; podman ps -a --format '{{.Names}} {{.Image}} {{.Status}} {{.Labels}}'
    echo "free -m (VM):"; podman machine ssh free -m
  else
    echo "podman ausente: VM não registrada"
  fi
}
run() { while :; do "$@"; rc=$?; (( rc == 75 )) || return $rc; echo "$(date +%T) lock ocupado, esperando" >> $O/runner.log; sleep 60; done; }
CODIGOS=()
for s in "$@"; do
  if [[ $s == build-* ]]; then
    run $R $IGN $WT $O $s; rc=$?; CODIGOS+=($rc)
    echo "$(date +%T) $s: $(tail -1 $O/$s-estado.txt 2>/dev/null)" >> $O/runner.log; continue
  fi
  vm antes > $O/$s-vm-antes.txt
  if (( TEM_PODMAN )); then
    outros=$(podman ps -a --format '{{.Names}} {{.Labels}}' | grep -v 'buteco.tests.shared-postgres' | grep -c .)
    if (( outros > 0 )); then
      echo "$(date +%T) $s NÃO LARGOU: VM com contêiner de outro dono (ver $s-vm-antes.txt)" >> $O/runner.log; exit 3
    fi
  fi
  run $R $IGN $WT $O $s; rc=$?; CODIGOS+=($rc)
  vm depois > $O/$s-vm-depois.txt
  echo "$(date +%T) $s fim: $(tail -1 $O/$s-estado.txt 2>/dev/null)" >> $O/runner.log
done
exit $(python3 -B $CONTAGEM pior 0 $CODIGOS)

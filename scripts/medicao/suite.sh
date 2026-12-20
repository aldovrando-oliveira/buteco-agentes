#!/bin/zsh
# Um passo de uma das 12 suítes do repositório, com lock, espera por CPU e load, amostragem de CPU, `podman events` e o
# veredito da regra assimétrica (change roteiros-de-medicao, #383, design D2 a D4). Vem do suite-leves.sh das F1 a F3
# da #352, que ficou no cache: mesmo lock, mesma espera, mesmas linhas no estado, mais a linha `contagem:`.
#
# uso: suite.sh [--ignorado-reprova] <worktree> <saida> <passo>...
#      suite.sh veredito <exit> <arquivo-cpu> <tipo> <arquivo-resultado> [--ignorado-reprova]
#   passo: build-<s> | <s> | filt-<s>   (build- só nas .NET; filt- nas .NET, com o filtro de $FILTRO e args de $XARGS,
#          e no frontend, com os arquivos de teste de $FILTRO)
#   s: api workers inbox connectors libs-provider-catalog libs-outbound-destinations libs-http-tool-contract
#      rt-crossapp rt-inbox rt-connectors frontend scripts
#
# Cada passo tem o código do veredito (0 APROVADA, 6 REPROVADA válida, 7 reprovada pelo --ignorado-reprova,
# 8 INCONCLUSIVA, 9 VAZIA, 10 build falhou, 11 VM não respondeu, 12 LIMITE ESTOURADO; tabela no contagem.py e no
# README). No mesmo passo, a reprovação vence o ignorado: com caso reprovado, sai com 6 (CPU 100) ou 8, nunca com 7. O
# suite.sh sai com o mais grave dos passos (precedência 6, 7, 12, 9, 10, 11, 8), com 75 com o lock ocupado e com 2 com
# argumento inválido.
# Toda chamada à VM passa pelo vm.py, com prazo (MEDICAO_PRAZO_VM, 30 s; change tempo-limite-chamadas-vm, #393). Uma que
# estoura o prazo ou sai com erro dá 11: antes da suíte, a suíte não roda; depois dela, 6, 7, 9, 10 e 12 prevalecem e só
# 0 e 8 viram 11. O teste de cada passo roda pelo `vm.py suite` com o limite da suíte em limites-suite.txt
# (MEDICAO_LIMITE_SUITE sobrescreve, só para teste); estourado, o passo sai com 12. Com 11 ou 12, não segue.
# MEDICAO_ESPERA_EVENTS (3 s por padrão) é a espera antes de encerrar o `podman events`, para os últimos eventos
# chegarem; sobrescrever é só para teste. O lock é ${XDG_CACHE_HOME:-$HOME/.cache}/buteco-agents/suites.lock, o mesmo dos roteiros antigos.
# Fora do Mac (sem pmset), a CPU é "n/d", a espera por CPU é pulada e reprovação é INCONCLUSIVA.
set -u
zmodload zsh/system zsh/datetime
AQUI=${0:A:h}
CONTAGEM=$AQUI/contagem.py
VM=(python3 -B $AQUI/vm.py)
LIMITES=$AQUI/limites-suite.txt
limite() { awk -v s=$1 '!/^#/ && $1 == s {print $2; exit}' $LIMITES; }

if [[ ${1:-} == veredito ]]; then
  shift
  exec python3 -B $CONTAGEM veredito "$@"
fi

IGN=()
if [[ ${1:-} == --ignorado-reprova ]]; then IGN=(--ignorado-reprova); shift; fi
if (( $# < 3 )); then
  echo "uso: suite.sh [--ignorado-reprova] <worktree> <saida> <passo>... | suite.sh veredito ..." >&2; exit 2
fi

typeset -A P
P=(api apps/api/tests/Buteco.Api.Tests/Buteco.Api.Tests.csproj
   workers apps/workers/tests/Buteco.Workers.Tests/Buteco.Workers.Tests.csproj
   inbox apps/inbox/tests/Buteco.Inbox.Tests/Buteco.Inbox.Tests.csproj
   connectors apps/connectors/tests/Buteco.Connectors.Tests/Buteco.Connectors.Tests.csproj
   libs-provider-catalog libs/ProviderCatalog.Tests/Buteco.ProviderCatalog.Tests.csproj
   libs-outbound-destinations libs/OutboundDestinations.Tests/Buteco.OutboundDestinations.Tests.csproj
   libs-http-tool-contract libs/HttpToolContract.Tests/Buteco.HttpToolContract.Tests.csproj
   rt-crossapp tests/CrossAppTaskStoreCompatibility.Tests/CrossAppTaskStoreCompatibility.Tests.csproj
   rt-inbox tests/InboxOrchestratorRoundTrip.Tests/InboxOrchestratorRoundTrip.Tests.csproj
   rt-connectors tests/ApiConnectorsRoundTrip.Tests/ApiConnectorsRoundTrip.Tests.csproj)
OUTROS=(frontend scripts)

WT=$1; OUT=$2; shift 2
# Todo passo é conferido antes do lock: um passo desconhecido não toca VM, lock nem saída.
for s in "$@"; do
  p=${${s#build-}#filt-}
  if [[ $s == build-* || ( $s == filt-* && $p != frontend ) ]]; then
    (( ${+P[$p]} )) || { echo "passo desconhecido: $s (build- só nas suítes .NET; filt- nas .NET e no frontend)" >&2; exit 2; }
  else
    (( ${+P[$p]} )) || (( ${OUTROS[(Ie)$p]} )) || { echo "passo desconhecido: $s" >&2; exit 2; }
  fi
  if [[ $s != build-* && -z $(limite $p) ]]; then
    echo "a suíte $p não tem limite em $LIMITES" >&2; exit 2
  fi
  if [[ $p == frontend && ! -d $WT/apps/frontend/node_modules ]]; then
    echo "o passo frontend exige o npm ci feito antes em $WT/apps/frontend" >&2; exit 2
  fi
done

M=${XDG_CACHE_HOME:-$HOME/.cache}/buteco-agents
mkdir -p $M
SUITE_LOCK=$M/suites.lock
[[ -e $SUITE_LOCK ]] || : >> $SUITE_LOCK
if ! zsystem flock -t 0 -f SUITE_LOCK_FD $SUITE_LOCK 2>/dev/null; then
  echo "recusado: outra suíte ou guarda está rodando (lock $SUITE_LOCK)" >&2; exit 75
fi

TEM_PODMAN=0; (( $+commands[podman] )) && TEM_PODMAN=1
if (( TEM_PODMAN )); then
  export DOCKER_HOST="unix://$(podman machine inspect --format '{{.ConnectionInfo.PodmanSocket.Path}}' 2>/dev/null)"
else
  export DOCKER_HOST=${DOCKER_HOST:-}
fi
export TESTCONTAINERS_RYUK_DISABLED=true DOTNET_SYSTEM_NET_DISABLEIPV6=1 TZ=America/Sao_Paulo
mkdir -p $OUT
COMMIT=$(git -C $WT rev-parse --short HEAD)

cpu() { if (( $+commands[pmset] )); then pmset -g therm | awk '/CPU_Speed_Limit/{print $3}'; else echo n/d; fi; }
therm() { if (( $+commands[pmset] )); then pmset -g therm | grep CPU_Speed_Limit; else echo "CPU_Speed_Limit n/d (sem pmset)"; fi; }
load() {  # load de 1 e de 5 minutos
  if [[ -r /proc/loadavg ]]; then awk '{print $1, $2}' /proc/loadavg; else sysctl -n vm.loadavg | awk '{print $2, $3}'; fi
}
agora() { printf '%.1f' $EPOCHREALTIME; }
# "VM NÃO RESPONDEU (<causa>, <chamada>)", da última linha do vm.py no $MOT: "VM não respondeu: <chamada> (<causa>: …)".
rotulo_vm() { local l=$(tail -1 $MOT); echo "VM NÃO RESPONDEU (${${l##*\(}%%:*}, ${${l#VM não respondeu: }% \(*})"; }
AMOSTRA=${AMOSTRA:-5}
LOAD_MAX=${LOAD_MAX:-8}
CODIGOS=()

for s in "$@"; do
  E=$OUT/$s-estado.txt
  p=${${s#build-}#filt-}
  if [[ $s == build-* ]]; then
    T0=$EPOCHSECONDS
    { echo "build $p commit $COMMIT inicio $(date '+%F %T %z')"; } > $E
    dotnet build $WT/${P[$p]} -nologo -v:m > $OUT/$s.log 2>&1; rc=$?
    echo "exit $rc dur $(( EPOCHSECONDS - T0 ))s" >> $E
    (( rc == 0 )) && CODIGOS+=(0) || CODIGOS+=(10)
    continue
  fi
  while :; do
    l=(${=$(load)}); c=$(cpu)
    (( ${l[1]%.*} < LOAD_MAX )) && (( ${l[2]%.*} < LOAD_MAX )) && [[ $c == (n/d|100) ]] && break
    sleep 20
  done
  MOT=$OUT/$s-vm.txt; : > $MOT
  { echo "suite $s commit $COMMIT (árvore $(git -C $WT status --short | wc -l | tr -d ' ') arquivos alterados) inicio $(date '+%F %T %z')"
    echo "DOCKER_HOST=$DOCKER_HOST TESTCONTAINERS_RYUK_DISABLED=$TESTCONTAINERS_RYUK_DISABLED TZ=$TZ DOTNET_SYSTEM_NET_DISABLEIPV6=$DOTNET_SYSTEM_NET_DISABLEIPV6"
    [[ $s == filt-* ]] && echo "filtro: ${FILTRO:-}  args: ${XARGS:-}"
    uptime; therm
  } > $E
  if (( TEM_PODMAN )); then
    VMOK=0
    if $VM --motivo $MOT chamar "acerto do relógio da VM" -- podman machine ssh "sudo date -u -s @$EPOCHSECONDS" >/dev/null 2>&1; then
      MAC=$(date -u +%T)
      if VMH=$($VM --motivo $MOT chamar "podman machine ssh date" -- podman machine ssh date -u +%T 2>/dev/null); then
        PSV=$($VM --motivo $MOT chamar "podman ps" -- podman ps --format '{{.Names}}' 2>/dev/null) && VMOK=1
      fi
    fi
    if (( ! VMOK )); then  # a suíte não roda: o estado termina com o motivo, e o suite.sh não segue
      { tail -1 $MOT; echo "$(rotulo_vm)"; } >> $E
      CODIGOS+=(11); break
    fi
    { echo "mac $MAC vm $VMH"; echo "podman ps:"; [[ -n $PSV ]] && print -r -- "$PSV"; } >> $E
  fi
  A=$OUT/$s-cpu.txt; : > $A
  ( while :; do echo "$(date +%T) $(cpu) $(load | awk '{print $1}')" >> $A; sleep $AMOSTRA; done ) &
  SAMPLER=$!
  EV=$OUT/$s-events.txt; : > $EV
  EVP=
  if (( TEM_PODMAN )); then
    podman events --filter type=container --format '{{.TimeNano}} {{.Status}} {{.Name}} {{.Image}}' > $EV 2>&1 &
    EVP=$!
  fi
  case $p in
    frontend) TIPO=junit; RES=$OUT/$s.junit.xml ;;
    scripts) TIPO=unittest; RES=$OUT/$s.log ;;
    *) TIPO=trx; RES=$OUT/$s.trx ;;
  esac
  rm -f $RES  # um resultado de rodada anterior não pode contar por esta
  LIM=${MEDICAO_LIMITE_SUITE:-$(limite $p)}
  SUITE=($VM --motivo $MOT suite $LIM $s --)
  T0=$(agora)
  case $p in
    frontend)
      # O reporter dos lentos (#226, change frontend-casos-lentos) só existe a partir dela: um worktree de baseline mais
      # antigo roda com os reporters de antes. MEDICAO_FRONTEND_ARGS acrescenta argumentos ao Vitest, para medida
      # (por exemplo --maxWorkers=6, design D9 da mesma change).
      # O filt-frontend roda só os arquivos de teste do FILTRO (caminhos relativos a apps/frontend, separados por
      # espaço): é o passo do guarda.py no frontend (change frontend-casos-lentos, D5).
      LENTOS=(); [[ -f $WT/apps/frontend/src/test/slowestCasesReporter.ts ]] && LENTOS=(--reporter=./src/test/slowestCasesReporter.ts)
      ARQS=(); [[ $s == filt-* ]] && ARQS=(${=FILTRO:-})
      ( cd $WT/apps/frontend && $SUITE npm test -- --reporter=default --reporter=junit $LENTOS --outputFile.junit=$RES ${=MEDICAO_FRONTEND_ARGS:-} $ARQS ) > $OUT/$s.log 2>&1 ;;
    scripts)
      ( cd $WT && $SUITE python3 -B -m unittest discover -s scripts/tests -v ) > $OUT/$s.log 2>&1 ;;
    *)
      if [[ $s == filt-* ]]; then
        $SUITE dotnet test $WT/${P[$p]} --no-build --filter "${FILTRO:-}" --logger "trx;LogFileName=$RES" ${=XARGS:-} > $OUT/$s.log 2>&1
      else
        $SUITE dotnet test $WT/${P[$p]} --no-build --logger "trx;LogFileName=$RES" > $OUT/$s.log 2>&1
      fi ;;
  esac
  rc=$?
  T1=$(agora)
  ESTOUROU=0; (( rc == 12 )) && grep -q '^LIMITE ESTOURADO' $MOT && ESTOUROU=1
  kill $SAMPLER 2>/dev/null; wait $SAMPLER 2>/dev/null
  ERC=0
  if [[ -n $EVP ]]; then
    sleep ${MEDICAO_ESPERA_EVENTS:-3}
    $VM --motivo $MOT encerrar "encerramento do podman events" $EVP 2>/dev/null; ERC=$?
    wait $EVP 2>/dev/null
  fi
  echo "$(date +%T) $(cpu)" >> $A
  MIN=$(awk '$2 ~ /^[0-9]+$/ {if (n==0||$2<m) m=$2; n++} $2 !~ /^[0-9]+$/ {nd=1} END{if (nd||n==0) print "n/d"; else print m}' $A)
  N=$(wc -l < $A | tr -d ' ')
  MED=$(awk '$2 ~ /^[0-9]+$/ {print $2}' $A | sort -n | awk '{v[NR]=$1} END{if(NR==0){print "n/d"} else if(NR%2){print v[(NR+1)/2]} else {print (v[NR/2]+v[NR/2+1])/2}}')
  NSTART=$(awk '$2=="start" && $3 !~ /^buteco-agents_/' $EV | wc -l | tr -d ' ')
  NIMG=$(awk '$2=="start" && $3 !~ /^buteco-agents_/{n=split($4,a,"/"); print a[n]}' $EV | sort | uniq -c | tr '\n' ';')
  C=(${=$(python3 -B $CONTAGEM contar $TIPO $RES)})
  V=$(python3 -B $CONTAGEM veredito $rc $A $TIPO $RES $IGN); VC=$?
  (( ESTOUROU )) && { V="LIMITE ESTOURADO ($LIM s; CPU mín. $MIN, mediana $MED)"; VC=12; }
  CP=$VC
  if (( ERC )); then
    CP=$(python3 -B $CONTAGEM pior $VC 11)
    (( CP == 11 )) && V="$(rotulo_vm); a suíte deu exit $rc, ${C[2]}/${C[1]} aprovados"
  fi
  CODIGOS+=($CP)
  { echo "exit $rc dur $(printf '%.1f' $(( T1 - T0 )))s"; echo "fim $(date '+%F %T %z')"; uptime; therm
    grep -E "Aprovado!|Com falha!|Passed!|Failed!|^ +Tests +[0-9]|^Ran [0-9]+ tests?|^(OK|FAILED)( \(|$)" $OUT/$s.log
    echo "contêineres iniciados (podman events, fora o compose): $NSTART  por imagem: $NIMG"
    echo "CPU_Speed_Limit mínimo durante a rodada: $MIN ($N amostras a cada ${AMOSTRA}s, em $s-cpu.txt)"; echo "CPU_Speed_Limit mediano: $MED"
    if [[ $TIPO == trx ]]; then
      THR=$(grep -o 'parallel test collections = [^,]*' $RES 2>/dev/null | head -1)
      echo "threads efetivas (.trx): ${THR:-não registrado}"
    fi
    if [[ $p == frontend ]]; then
      [[ -n ${MEDICAO_FRONTEND_ARGS:-} ]] && echo "argumentos do Vitest (MEDICAO_FRONTEND_ARGS): $MEDICAO_FRONTEND_ARGS"
      grep '^\[lentos\]' $OUT/$s.log > $OUT/$s-lentos.txt
      if [[ -s $OUT/$s-lentos.txt ]]; then
        echo "lentos: ${$(grep '^\[lentos\] resumo: ' $OUT/$s-lentos.txt | tail -1)#\[lentos\] resumo: } (em $s-lentos.txt)"
      elif (( ${#LENTOS} )); then
        echo "lentos: o reporter não imprimiu o relatório"
      else
        echo "lentos: sem o reporter neste worktree"
      fi
      [[ -s $OUT/$s-lentos.txt ]] || rm -f $OUT/$s-lentos.txt
    fi
    echo "contagem: total ${C[1]} aprovados ${C[2]} reprovados ${C[3]} ignorados ${C[4]} ($TIPO, ${RES:t})"
    (( ESTOUROU )) && grep '^LIMITE ESTOURADO' $MOT | tail -1
    (( ERC )) && tail -1 $MOT
    echo "$V"; } >> $E
  (( CP == 11 || CP == 12 )) && break
done
echo done > $OUT/DONE-${(j:-:)@}
exit $(python3 -B $CONTAGEM pior 0 $CODIGOS)

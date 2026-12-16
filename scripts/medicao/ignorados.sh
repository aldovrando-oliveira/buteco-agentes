#!/bin/zsh
# Levantamento de ignorados da #381 (change roteiros-de-medicao, #383, design D7), nos arquivos versionados de uma
# árvore git. É um indício por texto: a prova de que uma suíte não tem ignorado é a contagem de ignorados do .trx, do
# JUnit ou do unittest da rodada (a linha `contagem:` do estado do suite.sh e o veredito).
#
# uso: ignorados.sh [<raiz>]   (padrão: a raiz do repositório do diretório atual)
# Saída: família<TAB>arquivo:linha<TAB>texto, uma linha por achado. Sai com 1 quando acha, 0 quando não, 2 com erro.
set -u
RAIZ=${1:-$(git rev-parse --show-toplevel 2>/dev/null)}
[[ -n $RAIZ ]] && git -C $RAIZ rev-parse --git-dir >/dev/null 2>&1 || { echo "não é uma árvore git: ${RAIZ:-.}" >&2; exit 2; }

DOTNET='\bSkip\s*=|\bSkippable(Fact|Theory)\b|\bSkip\.If\(|\bAssert\.Skip\('
FRONTEND='\b(it|test|describe|bench)\.(skip|todo|only|skipIf|runIf)\b|\bx(it|describe)\(|\b(ctx|context|t)\.skip\('
VITE='\bexclude\s*:'
PYTHON='unittest\.skip|\bskipTest\(|\bxfail\b|\bexpectedFailure\b'

ACHOU=0
procura() {  # <família> <padrão> <pathspec>...
  local fam=$1 pad=$2; shift 2
  local saida rc
  saida=$(git -C $RAIZ grep -n -I -P -e "$pad" -- "$@"); rc=$?
  (( rc > 1 )) && { echo "git grep falhou (código $rc) na família $fam" >&2; exit 2; }  # 1 = nada achado
  [[ -z $saida ]] && return
  ACHOU=1
  print -r -- "$saida" | while IFS= read -r l; do
    local arq=${l%%:*} resto=${l#*:}
    local lin=${resto%%:*} txt=${resto#*:}
    print -r -- "$fam	$arq:$lin	${txt#"${txt%%[![:space:]]*}"}"
  done
}
procura dotnet "$DOTNET" ':(glob)apps/*/tests/**/*.cs' ':(glob)libs/*.Tests/**/*.cs' ':(glob)tests/**/*.cs'
procura frontend "$FRONTEND" ':(glob)apps/frontend/src/**/*.ts' ':(glob)apps/frontend/src/**/*.tsx'
procura frontend "$VITE" 'apps/frontend/vite.config.ts'
procura python "$PYTHON" ':(glob)scripts/tests/**/*.py'
exit $ACHOU

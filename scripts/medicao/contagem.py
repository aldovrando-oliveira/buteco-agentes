#!/usr/bin/env python3
"""Contagem, resultados por caso e veredito de uma rodada (change roteiros-de-medicao, #383, design D3 e D4).

Três formatos de resultado:
  trx       o .trx do `dotnet test --logger trx`;
  junit     o JUnit do vitest (`--reporter=junit`);
  unittest  a saída integral de `python3 -m unittest -v`.

uso:
  contagem.py contar <tipo> <arquivo>       -> "total aprovados reprovados ignorados"
  contagem.py resultados <tipo> <arquivo>   -> uma linha por caso: "resultado<TAB>nome" (Passed, Failed, NotExecuted)
  contagem.py veredito <exit> <arquivo-cpu> <tipo> <arquivo> [--ignorado-reprova]
                                            -> o veredito; sai com o código dele (tabela abaixo)
  contagem.py pior <código>...              -> o código mais grave da lista (a precedência abaixo)

Códigos de saída do veredito, um por resultado, para a F4d separar a suíte que reprovou do ignorado que reprovou:
  0  APROVADA
  6  REPROVADA (válida): reprovação com CPU 100 do início ao fim
  7  REPROVADA pelo --ignorado-reprova: ignorado > 0 e nenhuma reprovação. Com caso reprovado também, a reprovação
     vence: 6 com CPU 100, 8 sem ela, e o rótulo continua mostrando os ignorados
  8  INCONCLUSIVA
  9  VAZIA: nenhum caso executado
  10 build falhou (só no suite.sh)
  11 VM não respondeu: uma chamada à VM estourou o prazo ou saiu com erro (vm.py; suite.sh, rodada.sh, serie.py, guarda.py)
  12 LIMITE ESTOURADO: a suíte foi morta pelo limite de scripts/medicao/limites-suite.txt (vm.py suite; idem)
Precedência no `pior` (o suite.sh e o rodada.sh saem com ela): 6, 7, 12, 9, 10, 11, 8; um código fora da tabela vem antes
de todos. No mesmo passo vale a mesma ordem: 6, 7, 9, 10 e 12 prevalecem sobre o 11, e só 0 e 8 viram 11.

Arquivo ausente ou ilegível conta como total 0, e o veredito é VAZIA: uma suíte que não deixou resultado nunca aprova.
Só a biblioteca padrão.
"""

from __future__ import annotations

import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from typing import NamedTuple

NS_TRX = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
TIPOS = ("trx", "junit", "unittest")
SAIDAS = {"APROVADA": 0, "REPROVADA": 6, "IGNORADO": 7, "INCONCLUSIVA": 8, "VAZIA": 9, "BUILD": 10, "VM": 11,
          "LIMITE": 12}


class Contagem(NamedTuple):
    total: int
    aprovados: int
    reprovados: int
    ignorados: int

    @property
    def executados(self) -> int:
        return self.aprovados + self.reprovados


VAZIO = Contagem(0, 0, 0, 0)

# unittest -v: "nome (modulo.Classe.nome) ... ok", às vezes com a docstring na linha seguinte, antes do " ... ".
_UT_CASO = re.compile(r"^(\w+) \(([\w.]+)\)")
_UT_FIM = re.compile(r" \.\.\. (ok|FAIL|ERROR|skipped.*|expected failure|unexpected success)$")
_UT_RAN = re.compile(r"^Ran (\d+) tests? in ", re.M)
_UT_RESUMO = re.compile(r"^(OK|FAILED)(?: \((.*)\))?\s*$", re.M)


def _ler(arquivo: Path) -> str | None:
    try:
        return Path(arquivo).read_text(encoding="utf-8", errors="replace")
    except OSError:
        return None


def resultados(tipo: str, arquivo: Path) -> list[tuple[str, str]]:
    """(resultado, nome) de cada caso; resultado normalizado para Passed, Failed ou NotExecuted."""
    texto = _ler(arquivo)
    if texto is None:
        return []
    if tipo == "trx":
        try:
            raiz = ET.fromstring(texto)
        except ET.ParseError:
            return []
        saida = []
        for r in raiz.iterfind(".//t:UnitTestResult", NS_TRX):
            o = r.get("outcome") or ""
            o = "Passed" if o == "Passed" else "NotExecuted" if o in ("NotExecuted", "Inconclusive") else "Failed"
            saida.append((o, r.get("testName") or ""))
        return saida
    if tipo == "junit":
        try:
            raiz = ET.fromstring(texto)
        except ET.ParseError:
            return []
        saida = []
        for c in raiz.iter("testcase"):
            if c.find("skipped") is not None:
                o = "NotExecuted"
            elif c.find("failure") is not None or c.find("error") is not None:
                o = "Failed"
            else:
                o = "Passed"
            saida.append((o, f"{c.get('classname', '')} > {c.get('name', '')}"))
        return saida
    if tipo == "unittest":
        saida, pendente = [], None
        for linha in texto.splitlines():
            m = _UT_CASO.match(linha)
            if m:
                pendente = m.group(2)
            fim = _UT_FIM.search(linha)
            if fim and pendente:
                r = fim.group(1)
                o = ("Passed" if r == "ok" else
                     "NotExecuted" if r.startswith("skipped") or r == "expected failure" else "Failed")
                saida.append((o, pendente))
                pendente = None
        return saida
    raise ValueError(f"tipo desconhecido: {tipo} (use {', '.join(TIPOS)})")


def contar(tipo: str, arquivo: Path) -> Contagem:
    texto = _ler(arquivo)
    if texto is None:
        return VAZIO
    if tipo == "trx":
        try:
            c = ET.fromstring(texto).find(".//t:Counters", NS_TRX)
        except ET.ParseError:
            return VAZIO
        if c is None:
            return VAZIO
        n = lambda k: int(c.get(k) or 0)  # noqa: E731
        rep = n("failed") + n("error") + n("timeout") + n("aborted")
        # O xUnit grava o ignorado como total - executed e deixa notExecuted em 0 (visto no apply, connectors).
        ign = max(n("notExecuted"), n("total") - n("executed"))
        return Contagem(n("total"), n("passed"), rep, ign)
    if tipo == "junit":
        rs = resultados("junit", arquivo)
        return Contagem(len(rs), sum(o == "Passed" for o, _ in rs), sum(o == "Failed" for o, _ in rs),
                        sum(o == "NotExecuted" for o, _ in rs))
    if tipo == "unittest":
        ran = _UT_RAN.findall(texto)
        resumo = _UT_RESUMO.findall(texto)
        if not ran or not resumo:
            return VAZIO
        total = int(ran[-1])
        campos = dict(re.findall(r"(\w+)=(\d+)", resumo[-1][1] or ""))
        ign = int(campos.get("skipped", 0)) + int(campos.get("expected_failures", 0))
        rep = int(campos.get("failures", 0)) + int(campos.get("errors", 0)) + int(campos.get("unexpected_successes", 0))
        rep = min(rep, total - ign)
        return Contagem(total, total - ign - rep, rep, ign)
    raise ValueError(f"tipo desconhecido: {tipo} (use {', '.join(TIPOS)})")


def ler_cpu(arquivo: Path) -> list[str]:
    """A CPU de cada amostra (segunda coluna do <passo>-cpu.txt: "HH:MM:SS <cpu> <load>"); "n/d" sem a medida."""
    texto = _ler(arquivo) or ""
    return [ls.split()[1] if len(ls.split()) > 1 else "n/d" for ls in texto.splitlines() if ls.strip()]


def veredito(exit_code: int, cpus: list[str], c: Contagem, ignorado_reprova: bool = False) -> str:
    """A regra da D4, na ordem: VAZIA; reprovação com CPU 100; reprovação sem CPU 100 (inconclusiva); ignorado com a
    opção; aprovada. A reprovação vence o ignorado dentro do passo, como entre passos."""
    qualif: list[str] = []
    if c.executados == 0:
        base = "VAZIA"
    elif exit_code != 0 and cpus and all(v.isdigit() for v in cpus) and min(int(v) for v in cpus) >= 100:
        base, qualif = "REPROVADA", ["válida"]
    elif exit_code != 0:
        base = "INCONCLUSIVA"
    elif ignorado_reprova and c.ignorados > 0:
        base, qualif = "REPROVADA", ["válida"]
    else:
        base = "APROVADA"
    if c.ignorados > 0:
        qualif.append(f"{c.ignorados} ignorado" + ("s" if c.ignorados > 1 else ""))
    return base + (f" ({'; '.join(qualif)})" if qualif else "")


def aprovada(rotulo: str) -> bool:
    return rotulo.split(" (")[0] == "APROVADA"


PRECEDENCIA = (6, 7, 12, 9, 10, 11, 8)


def saida(rotulo: str, exit_code: int) -> int:
    """O código de saída do veredito: o do rótulo, e 7 quando a reprovação veio do --ignorado-reprova, que é a única
    `REPROVADA` com exit 0 (a reprovação da ferramenta vence o ignorado e sai com 6)."""
    base = rotulo.split(" (")[0]
    if base == "REPROVADA" and exit_code == 0:
        return SAIDAS["IGNORADO"]
    return SAIDAS[base]


def pior(codigos: list[int]) -> int:
    """O código mais grave: fora da tabela primeiro (o maior), depois a PRECEDENCIA; 0 se todos são 0."""
    ruins = [x for x in codigos if x != 0]
    if not ruins:
        return 0
    fora = [x for x in ruins if x not in PRECEDENCIA]
    if fora:
        return max(fora)
    return min(ruins, key=PRECEDENCIA.index)


def main(argv: list[str]) -> int:
    if len(argv) >= 3 and argv[0] in ("contar", "resultados"):
        tipo, arquivo = argv[1], Path(argv[2])
        if argv[0] == "contar":
            print(" ".join(str(v) for v in contar(tipo, arquivo)))
        else:
            for o, nome in resultados(tipo, arquivo):
                print(f"{o}\t{nome}")
        return 0
    if len(argv) >= 5 and argv[0] == "veredito":
        c, ign = contar(argv[3], Path(argv[4])), "--ignorado-reprova" in argv[5:]
        rotulo = veredito(int(argv[1]), ler_cpu(Path(argv[2])), c, ign)
        print(rotulo)
        return saida(rotulo, int(argv[1]))
    if len(argv) >= 2 and argv[0] == "pior" and all(re.fullmatch(r"\d+", x) for x in argv[1:]):
        print(pior([int(x) for x in argv[1:]]))
        return 0
    print(__doc__, file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

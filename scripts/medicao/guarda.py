#!/usr/bin/env python3
"""Guarda pela convenção 15 com a tabela de defeitos fora do código (change roteiros-de-medicao, #383, design D5).
Vem do 356-guarda.py da F3, que ficou no cache.

uso: guarda.py <tabela.json> <id> <worktree> <saida> [--discriminacao]

A tabela é um objeto JSON, um defeito por chave:
  {"<id>": {"suite": "inbox", "filtro": "FullyQualifiedName~.XTests.", "arquivo": "apps/...cs", "linha": 121,
            "trechos": ["texto que cada linha da faixa tem de conter", ...],
            "novo": ["linhas literais que substituem a faixa", ...],
            "casos": ["NomeDoCaso", ...],
            "cpu_min": 100, "executor": "rodada"}}
  - "novo" vazio remove a faixa; "cpu_min" e "executor" são opcionais (100 e "rodada").
  - executor "rodada": o rodada.sh vizinho, ou o que MEDICAO_RODADA apontar, com a interface do rodada.sh
    (<worktree> <saida> <passo>, FILTRO no ambiente); build-<suite> antes de cada fase e filt-<suite> por rodada.
    Com a suíte "frontend", não há build, o "filtro" é a lista de arquivos de teste (relativos a apps/frontend) e o
    resultado é o JUnit (change frontend-casos-lentos, D5). No JUnit, o nome é "<arquivo> > <describe> > <caso>", e o
    caso da tabela é o começo do último segmento.
  - executor "unittest": `python3 -m unittest discover -s scripts/tests -v -k <filtro>` no worktree; o "filtro" é uma
    lista de padrões do -k (ou um texto com eles separados por espaço). A rodada é sempre válida (sem CPU).

Ordem:
  1. confere cada linha da faixa contra o trecho registrado; se uma não confere, aborta sem escrever (saída 2);
  2. cópia do arquivo, com sha256; aplica a faixa e grava o defeito.diff;
  3. até 3 rodadas válidas com o defeito (no máximo 10 tentativas);
  4. no finally, mesmo com falha ou interrupção: restaura pela cópia, aplica os.utime e confere o sha256;
  5. até 3 rodadas válidas revertidas; a linha RESULTADO.

Casos nomeados (decisão: TODOS): com o defeito, a rodada "pegou" só se cada caso de "casos" tem ao menos um resultado
Failed; reprovação de outro caso fica registrada e não conta. Revertida, a rodada é verde só com exit 0, caso executado
e todo resultado dos casos nomeados Passed. Caso nomeado ausente do resultado é ERRO do guarda, e a rodada não conta.
Rodada VAZIA (nenhum caso executado) não conta como "pegou" nem como verde.

Sai com 0 quando provado (3 de 3 válidas pegaram, 3 de 3 válidas revertidas verdes, sem erro), 1 quando não, 2 quando
a tabela ou os trechos não conferem. Sem veredito, sai com o código da rodada que não largou ou parou: 3 (a VM tem
contêiner de outro dono), 11 (a VM não respondeu) ou 12 (a suíte estourou o limite) (change tempo-limite-chamadas-vm,
#393). Nos três, o arquivo é restaurado antes, o motivo vai para o log com PARADA, e a fase seguinte não roda.
"""

from __future__ import annotations

import hashlib
import importlib.util
import json
import os
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

AQUI = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location("medicao_contagem", AQUI / "contagem.py")
contagem = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(contagem)

GUID = re.compile(r'[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f-]{1,14}(?=["·])')
VALIDAS, TENTATIVAS = 3, 10


class TabelaInvalida(Exception):
    pass


def log(out: Path, msg: str) -> None:
    linha = f"{time.strftime('%F %T')} {msg}"
    print(linha, flush=True)
    with open(out / "guarda.log", "a", encoding="utf-8") as f:
        f.write(linha + "\n")


def sha(p: Path) -> str:
    return hashlib.sha256(p.read_bytes()).hexdigest()


def carregar(tabela: Path, gid: str) -> dict:
    todos = json.loads(Path(tabela).read_text(encoding="utf-8"))
    if gid not in todos:
        raise TabelaInvalida(f"{gid} não está na tabela {tabela}")
    d = dict(todos[gid])
    faltam = [k for k in ("suite", "filtro", "arquivo", "linha", "trechos", "novo", "casos") if k not in d]
    if faltam:
        raise TabelaInvalida(f"{gid}: faltam {faltam}")
    if not d["casos"]:
        raise TabelaInvalida(f"{gid}: 'casos' vazio; o guarda precisa dos casos que provam o defeito")
    d.setdefault("cpu_min", 100)
    d.setdefault("executor", "rodada")
    if d["executor"] not in ("rodada", "unittest"):
        raise TabelaInvalida(f"{gid}: executor desconhecido {d['executor']!r}")
    return d


def conferir_trechos(linhas: list[str], inicio: int, trechos: list[str]) -> list[str]:
    erros = []
    for k, trecho in enumerate(trechos):
        n = inicio + k
        linha = linhas[n - 1] if 0 < n <= len(linhas) else None
        if linha is None:
            erros.append(f"linha {n} não existe")
        elif not (trecho in linha and (trecho or not linha.strip())):
            erros.append(f"linha {n} não contém {trecho!r}: {linha.rstrip()!r}")
    return erros


def casa(nome: str, caso: str) -> bool:
    if " > " in nome:  # JUnit do Vitest, "<arquivo> > <describe> > <caso>": o caso começa com o trecho registrado
        return nome.rsplit(" > ", 1)[1].startswith(caso)
    nome = GUID.sub("<guid>", nome)
    if "(" in caso:
        return nome == caso
    base = nome.split("(")[0]
    return base == caso or base.endswith("." + caso)


def avaliar(resultados: list[tuple[str, str]], casos: list[str]) -> dict:
    por_caso = {c: [o for o, n in resultados if casa(n, c)] for c in casos}
    nomeados = {n for o, n in resultados if any(casa(n, c) for c in casos)}
    outros = sorted({n for o, n in resultados if o == "Failed" and n not in nomeados})
    return {"por_caso": por_caso, "ausentes": [c for c, os_ in por_caso.items() if not os_], "outros": outros}


def pegou(r: dict) -> bool:
    return not r["vazia"] and not r["ausentes"] and all("Failed" in os_ for os_ in r["por_caso"].values())


def verde(r: dict) -> bool:
    return (r["exit"] == 0 and not r["vazia"] and not r["ausentes"]
            and all(set(os_) == {"Passed"} for os_ in r["por_caso"].values()))


class Parada(Exception):
    """A rodada não largou ou parou sem veredito: o guarda sai com o código dela (3, 11 ou 12)."""

    def __init__(self, codigo: int, motivo: str):
        super().__init__(motivo)
        self.codigo, self.motivo = codigo, motivo


PARADAS = {11: ("VM não respondeu", re.compile(r"VM n(ão|ÃO) RESPONDEU", re.I)),
           12: ("suíte estourou o limite", re.compile(r"LIMITE ESTOURADO"))}


def motivo_da_parada(out: Path, rc: int) -> str:
    try:
        linhas = [ln for ln in (out / "runner.log").read_text(encoding="utf-8").splitlines() if PARADAS[rc][1].search(ln)]
    except OSError:
        linhas = []
    return linhas[-1].split(" ", 1)[1] if linhas and " " in linhas[-1] else "sem linha no runner.log"


def executor_rodada() -> str:
    return os.environ.get("MEDICAO_RODADA") or str(AQUI / "rodada.sh")


def passo(wt: Path, out: Path, nome: str, filtro: str | None = None) -> None:
    env = dict(os.environ, AMOSTRA=os.environ.get("AMOSTRA", "2"))
    if filtro:
        env["FILTRO"] = filtro
    rc = subprocess.run([executor_rodada(), str(wt), str(out), nome], env=env).returncode
    if rc == 3:
        raise Parada(3, f"a VM tem contêiner de outro dono: a rodada não largou ({out})")
    if rc in PARADAS:
        raise Parada(rc, f"{PARADAS[rc][0]} ({motivo_da_parada(out, rc)}) em {out}")


def rodada(wt: Path, out: Path, d: dict) -> dict:
    out.mkdir(parents=True, exist_ok=True)
    if d["executor"] == "unittest":
        pads = d["filtro"].split() if isinstance(d["filtro"], str) else list(d["filtro"])
        cmd = [sys.executable, "-B", "-m", "unittest", "discover", "-s", "scripts/tests", "-v"]
        for p in pads:
            cmd += ["-k", p]
        res = out / "unittest.log"
        with open(res, "w", encoding="utf-8") as f:
            rc = subprocess.run(cmd, cwd=wt, stdout=f, stderr=subprocess.STDOUT).returncode
        tipo, cpu_min, valida = "unittest", None, True
    else:
        s = d["suite"]
        passo(wt, out, f"filt-{s}", d["filtro"])
        estado = (out / f"filt-{s}-estado.txt").read_text(encoding="utf-8")
        rc = int(re.search(r"^exit (\d+)", estado, re.M).group(1))
        m = re.search(r"mínimo durante a rodada: (\d+)", estado)
        cpu_min = int(m.group(1)) if m else None
        valida = cpu_min is not None and cpu_min >= d["cpu_min"]
        tipo, res = ("junit", out / f"filt-{s}.junit.xml") if s == "frontend" else ("trx", out / f"filt-{s}.trx")
    c = contagem.contar(tipo, res)
    r = {"exit": rc, "cpu_min": cpu_min, "valida": valida, "contagem": c, "vazia": c.executados == 0}
    r.update(avaliar(contagem.resultados(tipo, res), d["casos"]))
    return r


def fase(wt: Path, out: Path, d: dict, nome: str) -> list[dict]:
    if d["executor"] == "rodada" and d["suite"] != "frontend":  # o frontend não tem build: o Vitest transpila
        passo(wt, out / f"build-{nome}", f"build-{d['suite']}")
        e = out / f"build-{nome}" / f"build-{d['suite']}-estado.txt"
        log(out, f"build {nome}: " + (e.read_text(encoding="utf-8").strip().splitlines()[-1] if e.exists() else "sem estado"))
    validas, k = [], 0
    while len(validas) < VALIDAS and k < TENTATIVAS:
        k += 1
        r = rodada(wt, out / f"{nome}-r{k}", d)
        status = "VÁLIDA" if r["valida"] else f"DESCARTADA (CPU mín. {r['cpu_min']})"
        c = r["contagem"]
        log(out, f"{nome}-r{k}: {status}; exit {r['exit']}; {c.reprovados} reprovados e {c.ignorados} ignorados de "
                 f"{c.total}{' (VAZIA)' if r['vazia'] else ''}; casos {r['por_caso']}"
                 + (f"; outros reprovados: {r['outros']}" if r["outros"] else ""))
        for caso in r["ausentes"]:
            log(out, f"ERRO: caso nomeado ausente: {caso} ({nome}-r{k})")
        if r["valida"]:
            validas.append(r)
    return validas


def restaurar(p: Path, copia: Path, original: str, out: Path, rel: str) -> None:
    shutil.copyfile(copia, p)
    os.utime(p)
    if sha(p) != original:
        raise SystemExit(f"{rel}: sha256 diferente depois de restaurado")
    log(out, f"restaurado {rel}, sha256 conferido ({original})")


def main(argv: list[str]) -> int:
    args = [a for a in argv if not a.startswith("--")]
    if len(args) != 4:
        print(__doc__, file=sys.stderr)
        return 2
    tabela, gid, wt, saida = Path(args[0]), args[1], Path(args[2]).resolve(), Path(args[3])
    try:
        d = carregar(tabela, gid)
    except (TabelaInvalida, json.JSONDecodeError) as e:
        print(f"tabela inválida: {e}", file=sys.stderr)
        return 2
    out = saida / gid / ("antiga" if "--discriminacao" in argv else "")
    (out / "copias").mkdir(parents=True, exist_ok=True)
    commit = subprocess.run(["git", "-C", str(wt), "rev-parse", "--short", "HEAD"], capture_output=True, text=True).stdout.strip()
    log(out, f"defeito {gid}, suíte {d['suite']}, executor {d['executor']}, filtro {d['filtro']}, casos {d['casos']}, "
             f"worktree {wt} ({commit})")

    rel = d["arquivo"]
    p = wt / rel
    linhas = p.read_text(encoding="utf-8").splitlines(keepends=True)
    inicio, trechos = int(d["linha"]), list(d["trechos"])
    erros = conferir_trechos(linhas, inicio, trechos)
    if erros:
        for e in erros:
            log(out, f"ABORTADO, nada foi escrito: {rel}: {e}")
        return 2
    copia = out / "copias" / Path(rel).name
    shutil.copyfile(p, copia)
    original = sha(p)
    log(out, f"cópia {rel} sha256 {original}")
    antes = subprocess.run(["git", "-C", str(wt), "diff", "--", rel], capture_output=True, text=True).stdout
    novo = [ln + "\n" for ln in d["novo"]]
    p.write_text("".join(linhas[:inicio - 1] + novo + linhas[inicio - 1 + len(trechos):]), encoding="utf-8")
    os.utime(p)
    diff = subprocess.run(["diff", "-u", str(copia), str(p)], capture_output=True, text=True).stdout
    (out / "defeito.diff").write_text(diff, encoding="utf-8")
    log(out, f"defeito aplicado em {rel}:{inicio}-{inicio + len(trechos) - 1}; diff em defeito.diff "
             f"({len(diff.splitlines())} linhas)")

    try:
        try:
            com = fase(wt, out, d, "defeito")
        finally:
            restaurar(p, copia, original, out, rel)
        depois = subprocess.run(["git", "-C", str(wt), "diff", "--", rel], capture_output=True, text=True).stdout
        log(out, f"diff do arquivo contra o HEAD igual ao de antes do defeito: {'sim' if depois == antes else 'NÃO'}")
        sem = fase(wt, out, d, "revertido")
    except Parada as e:
        log(out, f"PARADA {gid}: {e.motivo}; sem veredito, saída {e.codigo}")
        return e.codigo

    rep = sum(pegou(r) for r in com)
    ver = sum(verde(r) for r in sem)
    erros = sum(len(r["ausentes"]) for r in com + sem)
    provado = len(com) == VALIDAS and rep == VALIDAS and len(sem) == VALIDAS and ver == VALIDAS and not erros and depois == antes
    log(out, f"RESULTADO {gid}: com o defeito, {rep}/{len(com)} válidas com todos os casos nomeados reprovando; "
             f"revertido, {ver}/{len(sem)} válidas verdes; {erros} erro(s) de caso ausente; "
             f"{'PROVADO' if provado else 'NÃO PROVADO'}")
    return 0 if provado else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

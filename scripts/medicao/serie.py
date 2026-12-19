#!/usr/bin/env python3
"""Série alternada entre change e baseline, ou só a baseline (change roteiros-de-medicao, #383, design D6). Vem do
356-serie.sh, do 356-baseline.sh e do 355-fechamento.py, que ficaram no cache.

uso: serie.py --baseline <wt> --base <commit> --suites <s,...> --saida <dir> --cpu-min <n> --minimo <n>
              [--change <wt>] [--so-baseline] [--conteineres <lado>=<imagem>:<n>]... [--max <n>]

  - Alternância (c1 b1) (b2 c2) (c3 b3); depois, só o lado que ainda não tem --minimo rodadas comparáveis, até --max
    rodadas por lado (padrão 12). Com --so-baseline, só b1, b2, ...
  - Cada rodada roda as suítes em sequência, no mesmo lado, pelo rodada.sh vizinho (builds .NET uma vez por lado antes).
  - Rodada comparável: em toda suíte, CPU mínima >= --cpu-min, exit 0, caso executado, VM vazia na largada e os
    contêineres por imagem iguais aos esperados do lado (--conteineres; sem ele, os da primeira rodada do lado).
  - O critério vai para o serie.log antes da primeira rodada. Mudar argumento é recomeçar a série.

Antes de cada rodada: git fetch e git diff --name-only <base> origin/main, gravado; a série para (saída 4) se o diff toca
o binário das suítes (apps/, libs/, tests/, Directory.*.props, global.json), ou se o worktree do lado saiu do commit de
partida ou está sujo. Para com 5 numa reprovação válida (CPU 100) ou numa rodada VAZIA, e com 3 se a VM tinha
contêiner de outro dono. Para com 11 quando a VM não respondeu e com 12 quando uma suíte estourou o limite (change
tempo-limite-chamadas-vm, #393), com a linha do runner.log da rodada no motivo; a rodada não conta.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
import time
from pathlib import Path

AQUI = Path(__file__).resolve().parent
BINARIO = re.compile(r"^(apps/|libs/|tests/|Directory\..*\.props$|global\.json$)")
DOTNET = {"api", "workers", "inbox", "connectors", "libs-provider-catalog", "libs-outbound-destinations",
          "libs-http-tool-contract", "rt-crossapp", "rt-inbox", "rt-connectors"}


def caminhos_do_binario(arquivos: list[str]) -> list[str]:
    """Os caminhos do diff da main que mudam o binário das suítes: qualquer um para a série."""
    return [a for a in arquivos if BINARIO.match(a)]


def ordem(k: int, so_baseline: bool) -> str:
    return "b" if so_baseline else ("cb" if k % 2 else "bc")


def ler_estado(texto: str) -> dict:
    def g(rx, conv=str, padrao=None):
        m = re.search(rx, texto, re.M)
        return conv(m.group(1)) if m else padrao
    imgs = {}
    for n, img in re.findall(r"(\d+) (\S+?);", g(r"por imagem: (.*)$", padrao="") or ""):
        imgs[img] = int(n)
    cont = re.search(r"^contagem: total (\d+) aprovados (\d+) reprovados (\d+) ignorados (\d+)", texto, re.M)
    cpu = g(r"mínimo durante a rodada: (\S+)")
    return {"exit": g(r"^exit (\d+)", int), "dur": g(r"^exit \d+ dur ([\d.]+)s", float),
            "cpu_min": int(cpu) if cpu and cpu.isdigit() else None, "imgs": imgs,
            "executados": int(cont.group(2)) + int(cont.group(3)) if cont else 0,
            "ignorados": int(cont.group(4)) if cont else 0,
            "veredito": texto.strip().splitlines()[-1] if texto.strip() else ""}


def decidir(estados: dict[str, dict], vm_vazia: bool, cpu_min: int, esperado: dict[str, int] | None) -> dict:
    """Comparável ou não, com os motivos; e se a série para (reprovação válida ou rodada VAZIA)."""
    motivos, parar = [], None
    imgs: dict[str, int] = {}
    for s, e in estados.items():
        for k, v in e["imgs"].items():
            imgs[k] = imgs.get(k, 0) + v
        if e["executados"] == 0 or e["veredito"].startswith("VAZIA"):
            motivos.append(f"{s}: VAZIA, nenhum caso executado")
            parar = parar or f"rodada VAZIA em {s}"
        if e["cpu_min"] is None or e["cpu_min"] < cpu_min:
            motivos.append(f"{s}: CPU mín. {e['cpu_min'] if e['cpu_min'] is not None else 'n/d'} < {cpu_min}")
        if e["exit"] != 0:
            motivos.append(f"{s}: exit {e['exit']} ({e['veredito']})")
            if e["veredito"].startswith("REPROVADA (válida"):
                parar = parar or f"reprovação válida em {s}"
    if not vm_vazia:
        motivos.append("podman ps -a não vazio na largada")
    if esperado is not None and imgs != esperado:
        motivos.append(f"contêineres {imgs} diferem dos esperados {esperado}")
    return {"comparavel": not motivos, "motivos": motivos, "parar": parar, "imgs": imgs}


PARADAS = {11: ("VM não respondeu", re.compile(r"VM n(ão|ÃO) RESPONDEU", re.I)),
           12: ("suíte estourou o limite", re.compile(r"LIMITE ESTOURADO"))}


def motivo_da_parada(runner: Path, rc: int) -> str:
    """A última linha do runner.log da rodada com o motivo do 11 ou do 12, sem a hora."""
    rx = PARADAS[rc][1]
    try:
        linhas = [ln for ln in runner.read_text(encoding="utf-8").splitlines() if rx.search(ln)]
    except OSError:
        linhas = []
    return linhas[-1].split(" ", 1)[1] if linhas and " " in linhas[-1] else "sem linha no runner.log"


def vm_vazia(arquivo: Path) -> bool:
    if not arquivo.exists():
        return False
    t = arquivo.read_text()
    if "podman ps -a:" not in t:
        return True  # sem podman: nada a conferir
    return not t.split("podman ps -a:")[1].split("free -m")[0].strip()


def conteineres(valores: list[str]) -> dict[str, dict[str, int]]:
    esp: dict[str, dict[str, int]] = {}
    for v in valores:
        lado, resto = v.split("=", 1)
        img, n = resto.rsplit(":", 1)
        esp.setdefault(lado, {})[img] = int(n)
    return esp


def sh(*a: str) -> tuple[int, str]:
    p = subprocess.run(list(a), capture_output=True, text=True)
    return p.returncode, p.stdout


def main(argv: list[str]) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--change")
    ap.add_argument("--baseline", required=True)
    ap.add_argument("--base", required=True)
    ap.add_argument("--suites", required=True)
    ap.add_argument("--saida", required=True)
    ap.add_argument("--cpu-min", type=int, required=True)
    ap.add_argument("--minimo", type=int, required=True)
    ap.add_argument("--conteineres", "--contêineres", action="append", default=[])
    ap.add_argument("--so-baseline", action="store_true")
    ap.add_argument("--max", type=int, default=12)
    a = ap.parse_args(argv)
    if not a.so_baseline and not a.change:
        ap.error("--change é obrigatório sem --so-baseline")
    wt = {"b": Path(a.baseline).resolve()}
    if not a.so_baseline:
        wt["c"] = Path(a.change).resolve()
    suites = a.suites.split(",")
    out = Path(a.saida)
    out.mkdir(parents=True, exist_ok=True)
    rodada_sh = str(AQUI / "rodada.sh")
    esperado = conteineres(a.conteineres)
    partida = {l: sh("git", "-C", str(w), "rev-parse", "--short", "HEAD")[1].strip() for l, w in wt.items()}

    def log(msg: str) -> None:
        linha = f"{time.strftime('%F %T')} {msg}"
        print(linha, flush=True)
        with open(out / "serie.log", "a", encoding="utf-8") as f:
            f.write(linha + "\n")

    criterio = {"base": a.base, "partida": partida, "worktrees": {k: str(v) for k, v in wt.items()},
                "suites": suites, "cpu_min": a.cpu_min, "minimo": a.minimo, "max": a.max,
                "conteineres": esperado or "os da primeira rodada de cada lado", "so_baseline": a.so_baseline,
                "parada_pela_main": BINARIO.pattern}
    log("critério (gravado antes da primeira rodada): " + json.dumps(criterio, ensure_ascii=False))

    for lado, w in wt.items():
        for s in suites:
            if s in DOTNET:
                subprocess.run([rodada_sh, str(w), str(out / f"build-{lado}"), f"build-{s}"])
                e = out / f"build-{lado}" / f"build-{s}-estado.txt"
                log(f"build {lado} {s}: " + (e.read_text().strip().splitlines()[-1] if e.exists() else "sem estado"))

    comp = {l: 0 for l in wt}
    n = {l: 0 for l in wt}
    fixo = dict(esperado)
    k = 0
    while any(c < a.minimo for c in comp.values()) and max(n.values()) < a.max:
        k += 1
        for lado in ordem(k, a.so_baseline):
            if k > 3 and comp[lado] >= a.minimo:
                continue
            n[lado] += 1
            nome = f"{lado}{n[lado]}"
            d = out / nome
            d.mkdir(parents=True, exist_ok=True)
            sh("git", "-C", str(wt["b"]), "fetch", "-q", "origin")
            main_ = sh("git", "-C", str(wt["b"]), "rev-parse", "--short", "origin/main")[1].strip()
            diff = sh("git", "-C", str(wt["b"]), "diff", "--name-only", a.base, "origin/main")[1].split()
            head = sh("git", "-C", str(wt[lado]), "rev-parse", "--short", "HEAD")[1].strip()
            sujo = sh("git", "-C", str(wt[lado]), "status", "--short")[1]
            (d / "main.txt").write_text(f"origin/main {main_}\nworktree {head}\nstatus:\n{sujo}\n"
                                        f"diff {a.base}..origin/main:\n" + "\n".join(diff) + "\n")
            if diff:
                log(f"{nome}: a main mudou desde {a.base}: {' '.join(diff)}")
            else:
                log(f"{nome}: main = {a.base}")
            bin_ = caminhos_do_binario(diff)
            if bin_:
                log(f"PARADA {nome}: mudança no binário na main ({' '.join(bin_)})")
                return 4
            if head != partida[lado] or sujo.strip():
                log(f"PARADA {nome}: worktree {lado} em {head} (partida {partida[lado]}), sujo={bool(sujo.strip())}")
                return 4
            rc = subprocess.run([rodada_sh, str(wt[lado]), str(d), *suites]).returncode
            if rc == 3:
                log(f"PARADA {nome}: a VM tinha contêiner de outro dono")
                return 3
            if rc in PARADAS:
                log(f"PARADA {nome}: {PARADAS[rc][0]} ({motivo_da_parada(d / 'runner.log', rc)})")
                return rc
            estados = {s: ler_estado((d / f"{s}-estado.txt").read_text() if (d / f"{s}-estado.txt").exists() else "")
                       for s in suites}
            vazia = all(vm_vazia(d / f"{s}-vm-antes.txt") for s in suites)
            r = decidir(estados, vazia, a.cpu_min, fixo.get(lado))
            fixo.setdefault(lado, r["imgs"])
            comp[lado] += r["comparavel"]
            with open(out / "rodadas.jsonl", "a", encoding="utf-8") as f:
                f.write(json.dumps({"rodada": nome, "lado": lado, "estados": estados, **r}, ensure_ascii=False) + "\n")
            for s, e in estados.items():
                log(f"{nome} {s}: {e['dur']} s, exit {e['exit']}, {e['executados']} executados, {e['ignorados']} "
                    f"ignorados, CPU mín. {e['cpu_min']}, {e['imgs']}, {e['veredito']}")
            log(f"{nome}: comparável={'sim' if r['comparavel'] else 'NÃO (' + '; '.join(r['motivos']) + ')'}")
            if r["parar"]:
                log(f"PARADA {nome}: {r['parar']}")
                return 5
    log(f"FIM: comparáveis {comp} de {n}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

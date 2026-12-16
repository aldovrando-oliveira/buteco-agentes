#!/usr/bin/env python3
"""Tabela markdown por rodada e suíte a partir dos <passo>-estado.txt, <passo>-vm-*.txt e resultados de um diretório de
baseline ou série (change roteiros-de-medicao, #383; vem do 356-tabela.py da F3, que ficou no cache).

uso: tabela.py <diretório>   (cada subdiretório que não começa com "build" é uma rodada)

A contagem vem da linha `contagem:` do estado (suite.sh); num estado antigo, sem ela, do .trx.
"""
import pathlib
import re
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def contagem(r: pathlib.Path, s: str, t: str) -> str:
    m = re.search(r"^contagem: total (\d+) aprovados (\d+) reprovados (\d+) ignorados (\d+)", t, re.M)
    if m:
        return f"{m.group(1)} ({m.group(2)} ok, {m.group(3)} falha, {m.group(4)} ignorado)"
    trx = r / f"{s}.trx"
    if not trx.exists():
        return "?"
    c = ET.parse(trx).getroot().find(".//t:Counters", NS)
    return f"{c.get('total')} ({c.get('passed')} ok, {c.get('failed')} falha, {c.get('notExecuted')} ignorado)"


def main(base: pathlib.Path) -> None:
    for r in sorted(p for p in base.iterdir() if p.is_dir() and not p.name.startswith("build")):
        for e in sorted(r.glob("*-estado.txt")):
            s = e.name[:-len("-estado.txt")]
            t = e.read_text()
            dur = re.search(r"exit \d+ dur ([\d.]+)s", t)
            cmin = re.search(r"mínimo durante a rodada: (\S+)", t)
            cmed = re.search(r"mediano: (\S+)", t)
            img = re.search(r"por imagem: (.*)", t)
            load = re.search(r"load averages?: ([\d.,]+)", t)
            ver = t.strip().splitlines()[-1]
            vm = {}
            for k in ("antes", "depois"):
                f = r / f"{s}-vm-{k}.txt"
                if f.exists() and "podman ps -a:" in f.read_text():
                    v = f.read_text()
                    m = re.search(r"Mem:\s+\d+\s+\d+\s+\d+\s+\d+\s+\d+\s+(\d+)", v)
                    n = len([ln for ln in v.split("podman ps -a:")[1].split("free -m")[0].strip().splitlines() if ln.strip()])
                    vm[k] = f"{n} ct, {m.group(1) if m else '?'} MB"
            print(f"| {r.name} | {s} | {dur.group(1) if dur else '?'} s | {contagem(r, s, t)} | "
                  f"{img.group(1).strip(' ;') if img else '?'} | {cmin.group(1) if cmin else '?'} / "
                  f"{cmed.group(1) if cmed else '?'} | {load.group(1) if load else '?'} | "
                  f"{vm.get('antes', '?')} → {vm.get('depois', '?')} | {ver} |")


if __name__ == "__main__":
    main(pathlib.Path(sys.argv[1]))

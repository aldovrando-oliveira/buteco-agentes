#!/usr/bin/env python3
"""Prazo em toda chamada à VM do Podman e limite largo por suíte (change tempo-limite-chamadas-vm, #393, design D2).

uso:
  vm.py [--motivo <arquivo>] chamar <rótulo> -- <comando>...
      Roda o comando num grupo de processos próprio, com prazo de MEDICAO_PRAZO_VM segundos (30 por padrão). A saída do
      comando passa adiante. Sai com 0 se o comando sai com 0. Se o prazo estoura, encerra o grupo inteiro (TERM, 2 s,
      KILL): o `podman machine ssh` tem o `ssh` como filho, e nenhum dos dois fica órfão. Prazo estourado ou comando
      com código diferente de 0 saem com 11, com a linha "VM não respondeu: <rótulo> (prazo: …)" ou "(erro: …)".
  vm.py [--motivo <arquivo>] encerrar <rótulo> <pid>
      TERM no pid; se ele não terminar em MEDICAO_PRAZO_EVENTS segundos (10 por padrão; configurável só para o teste),
      KILL e saída 11, porque a contagem de contêineres do `podman events` pode estar incompleta. Sai com 0 se terminou.
  vm.py [--motivo <arquivo>] suite <limite> <rótulo> -- <comando>...
      O teste de uma suíte com o limite dela em segundos (D9). Ao estourar, TERM no grupo, 30 s, KILL no grupo, e
      saída 12 com a linha "LIMITE ESTOURADO: <rótulo> (<limite> s)". Sem estouro, sai com o código do comando.

A linha de motivo vai para o stderr e, com --motivo, também para o fim do arquivo. Prazo ou limite inválido (não
numérico ou <= 0) sai com 2 sem rodar nada. Sem o `timeout` do coreutils, que o macOS não tem. Só a biblioteca padrão.
"""

from __future__ import annotations

import os
import signal
import subprocess
import sys
import time

VM_NAO_RESPONDEU = 11
LIMITE_ESTOURADO = 12
GRACA_CHAMADA = 2
GRACA_SUITE = 30


class Invalido(Exception):
    pass


def prazo(nome: str, padrao: float) -> float:
    bruto = os.environ.get(nome, "")
    return segundos(bruto, nome) if bruto else padrao


def segundos(bruto: str, nome: str) -> float:
    try:
        v = float(bruto)
    except ValueError:
        raise Invalido(f"{nome} inválido: {bruto!r}")
    if v <= 0:
        raise Invalido(f"{nome} inválido: {bruto!r}")
    return v


def fmt(v: float) -> str:
    return f"{v:g}"


def registrar(motivo: str | None, linha: str) -> None:
    print(linha, file=sys.stderr, flush=True)
    if motivo:
        with open(motivo, "a", encoding="utf-8") as f:
            f.write(linha + "\n")


def matar_grupo(pgid: int, sinal: int) -> None:
    try:
        os.killpg(pgid, sinal)
    except (ProcessLookupError, PermissionError):
        pass


def grupo_vivo(pgid: int) -> bool:
    try:
        os.killpg(pgid, 0)
        return True
    except (ProcessLookupError, PermissionError):
        return False


def encerrar_grupo(p: subprocess.Popen, graca: float) -> None:
    """TERM no grupo, até `graca` segundos, KILL no grupo. Espera o líder para não deixar zumbi."""
    matar_grupo(p.pid, signal.SIGTERM)
    fim = time.monotonic() + graca
    while time.monotonic() < fim:
        if p.poll() is not None and not grupo_vivo(p.pid):
            return
        time.sleep(0.05)
    matar_grupo(p.pid, signal.SIGKILL)
    p.wait()


def rodar(cmd: list[str], limite: float, graca: float) -> int | None:
    """O código do comando, ou None quando o limite estourou (o grupo já encerrado)."""
    p = subprocess.Popen(cmd, stdin=subprocess.DEVNULL, start_new_session=True)
    try:
        rc = p.wait(timeout=limite)
    except subprocess.TimeoutExpired:
        encerrar_grupo(p, graca)
        return None
    if rc != 0:
        matar_grupo(p.pid, signal.SIGKILL)  # um filho que ficou no grupo depois do erro não fica órfão
    return rc


def chamar(motivo: str | None, rotulo: str, cmd: list[str]) -> int:
    limite = prazo("MEDICAO_PRAZO_VM", 30)
    rc = rodar(cmd, limite, GRACA_CHAMADA)
    if rc is None:
        registrar(motivo, f"VM não respondeu: {rotulo} (prazo: {fmt(limite)} s estourado)")
        return VM_NAO_RESPONDEU
    if rc != 0:
        registrar(motivo, f"VM não respondeu: {rotulo} (erro: saiu com {rc})")
        return VM_NAO_RESPONDEU
    return 0


def vivo(pid: int) -> bool:
    """Vivo e não zumbi: o pid é filho do roteiro, não deste processo, e fica zumbi até o `wait` dele."""
    r = subprocess.run(["ps", "-o", "stat=", "-p", str(pid)], capture_output=True, text=True)
    estado = r.stdout.strip()
    return bool(estado) and not estado.startswith("Z")


def encerrar(motivo: str | None, rotulo: str, pid: int) -> int:
    graca = prazo("MEDICAO_PRAZO_EVENTS", 10)
    try:
        os.kill(pid, signal.SIGTERM)
    except ProcessLookupError:
        return 0
    fim = time.monotonic() + graca
    while time.monotonic() < fim:
        if not vivo(pid):
            return 0
        time.sleep(0.1)
    try:
        os.kill(pid, signal.SIGKILL)
    except ProcessLookupError:
        return 0
    registrar(motivo, f"VM não respondeu: {rotulo} (prazo: não encerrou em {fmt(graca)} s com TERM; encerrado com KILL)")
    return VM_NAO_RESPONDEU


def suite(motivo: str | None, limite: float, rotulo: str, cmd: list[str]) -> int:
    rc = rodar(cmd, limite, GRACA_SUITE)
    if rc is None:
        registrar(motivo, f"LIMITE ESTOURADO: {rotulo} ({fmt(limite)} s)")
        return LIMITE_ESTOURADO
    return rc


def main(argv: list[str]) -> int:
    motivo = None
    if argv[:1] == ["--motivo"] and len(argv) >= 2:
        motivo, argv = argv[1], argv[2:]
    try:
        if len(argv) >= 4 and argv[0] == "chamar" and argv[2] == "--":
            return chamar(motivo, argv[1], argv[3:])
        if len(argv) == 3 and argv[0] == "encerrar" and argv[2].isdigit():
            return encerrar(motivo, argv[1], int(argv[2]))
        if len(argv) >= 5 and argv[0] == "suite" and argv[3] == "--":
            return suite(motivo, segundos(argv[1], "limite"), argv[2], argv[4:])
    except Invalido as e:
        print(e, file=sys.stderr)
        return 2
    print(__doc__, file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

"""Testes dos roteiros de scripts/medicao/ (change roteiros-de-medicao, #383, design D8).

Sem contêiner, sem build e sem rede: .trx, JUnit, saídas do unittest, estados e árvores git de exemplo, e um executor
falso no lugar do rodada.sh. Cada teste que chama um roteiro define XDG_CACHE_HOME num diretório temporário, para nunca
disputar o lock real, inclusive quando esta suíte roda pelo próprio suite.sh.

Os exemplos de caso ignorado são montados por concatenação, para este arquivo não aparecer no levantamento da #381.
"""

from __future__ import annotations

import atexit
import fcntl
import hashlib
import importlib.util
import math
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import textwrap
import time
import unittest
from pathlib import Path
from xml.sax.saxutils import quoteattr

RAIZ = Path(__file__).resolve().parents[2]
MED = RAIZ / "scripts" / "medicao"


def _modulo(nome: str):
    spec = importlib.util.spec_from_file_location(f"medicao_{nome}", MED / f"{nome}.py")
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


contagem = _modulo("contagem")
serie = _modulo("serie")
guarda = _modulo("guarda")

NS = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"


def trx(resultados: list[tuple[str, str]]) -> str:
    """Um .trx mínimo: (nome, resultado) por caso, e os Counters."""
    rs = "".join(f'<UnitTestResult testName={quoteattr(n)} outcome="{o}" />' for n, o in resultados)
    c = {o: sum(1 for _, x in resultados if x == o) for o in ("Passed", "Failed", "NotExecuted")}
    return (f'<?xml version="1.0" encoding="utf-8"?><TestRun xmlns="{NS}"><Results>{rs}</Results>'
            f'<ResultSummary outcome="x"><Counters total="{len(resultados)}" executed="{c["Passed"] + c["Failed"]}" '
            f'passed="{c["Passed"]}" failed="{c["Failed"]}" error="0" timeout="0" aborted="0" '
            f'notExecuted="{c["NotExecuted"]}" /></ResultSummary></TestRun>')


UNITTEST_COM_IGNORADO = textwrap.dedent("""\
    test_a (mod.Classe.test_a) ... ok
    test_b (mod.Classe.test_b)
    Uma docstring. ... ok
    test_c (mod.Classe.test_c) ... skipped 'motivo'

    ----------------------------------------------------------------------
    Ran 3 tests in 0.010s

    OK (skipped=1)
    """)

JUNIT_COM_IGNORADO = textwrap.dedent("""\
    <?xml version="1.0" encoding="UTF-8" ?>
    <testsuites name="vitest tests" tests="3" failures="1" errors="0">
      <testsuite name="a.test.tsx" tests="3">
        <testcase classname="a.test.tsx" name="passa"></testcase>
        <testcase classname="a.test.tsx" name="falha"><failure message="x"/></testcase>
        <testcase classname="a.test.tsx" name="pulado"><skipped/></testcase>
      </testsuite>
    </testsuites>
    """)


class Temp(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.tmp = Path(self._tmp.name)
        self.env = dict(os.environ, XDG_CACHE_HOME=str(self.tmp / "cache"))

    def tearDown(self):
        self._tmp.cleanup()


class SemCaminhoPessoal(unittest.TestCase):
    def test_sem_caminho_pessoal(self):
        casa = str(Path.home())
        for p in sorted(MED.iterdir()):
            if p.is_file():
                t = p.read_text(encoding="utf-8")
                for proibido in ("/Users/", "/home/", casa):
                    with self.subTest(arquivo=p.name, proibido=proibido):
                        self.assertNotIn(proibido, t)


class Executaveis(unittest.TestCase):
    def test_roteiros_executaveis(self):
        for p in sorted(MED.glob("*")):
            if p.suffix in (".sh", ".py"):
                with self.subTest(roteiro=p.name):
                    self.assertTrue(os.access(p, os.X_OK), f"{p.name} sem permissão de execução")


class Suite(Temp):
    def test_passo_desconhecido(self):
        out = self.tmp / "saida"
        p = subprocess.run([str(MED / "suite.sh"), str(RAIZ), str(out), "xyz"], env=self.env,
                           capture_output=True, text=True)
        self.assertEqual(p.returncode, 2)
        self.assertIn("passo desconhecido: xyz", p.stderr)
        self.assertFalse(out.exists())
        self.assertFalse((self.tmp / "cache").exists(), "o lock não pode ser criado para passo desconhecido")

    def test_lock_ocupado_sai_75(self):
        lock = self.tmp / "cache" / "buteco-agents" / "suites.lock"
        lock.parent.mkdir(parents=True)
        with open(lock, "a") as f:
            fcntl.lockf(f, fcntl.LOCK_EX | fcntl.LOCK_NB)
            p = subprocess.run([str(MED / "suite.sh"), str(RAIZ), str(self.tmp / "saida"), "scripts"],
                               env=self.env, capture_output=True, text=True)
        self.assertEqual(p.returncode, 75, p.stderr)
        self.assertFalse((self.tmp / "saida").exists())

    def test_suite_veredito_cli(self):
        cpu = self.tmp / "cpu.txt"
        cpu.write_text("10:00:00 100 1.0\n10:00:05 100 1.1\n")
        log = self.tmp / "scripts.log"
        log.write_text(UNITTEST_COM_IGNORADO)
        cmd = [str(MED / "suite.sh"), "veredito", "0", str(cpu), "unittest", str(log)]
        p = subprocess.run(cmd, env=self.env, capture_output=True, text=True)
        self.assertEqual((p.returncode, p.stdout.strip()), (0, "APROVADA (1 ignorado)"))
        p = subprocess.run(cmd + ["--ignorado-reprova"], env=self.env, capture_output=True, text=True)
        self.assertEqual((p.returncode, p.stdout.strip()), (7, "REPROVADA (válida; 1 ignorado)"))

    def test_suite_codigo_por_veredito_cli(self):
        """Cada veredito sai com o seu código pela CLI; a reprovação (6) e o ignorado (7) não se confundem."""
        cem, setenta = self.tmp / "cem.txt", self.tmp / "setenta.txt"
        cem.write_text("10:00:00 100 1.0\n10:00:05 100 1.1\n")
        setenta.write_text("10:00:00 100 1.0\n10:00:05 70 1.1\n")
        falha, ign, vazio = self.tmp / "falha.trx", self.tmp / "ign.trx", self.tmp / "vazio.trx"
        falha.write_text(trx([("A.um", "Passed"), ("A.dois", "Failed")]))
        ign.write_text(trx([("A.um", "Passed"), ("A.dois", "NotExecuted")]))
        ambos = self.tmp / "ambos.trx"
        ambos.write_text(trx([("A.um", "Passed"), ("A.dois", "Failed"), ("A.tres", "NotExecuted")]))
        vazio.write_text(trx([]))
        casos = [
            (["0", cem, ign], 0, "APROVADA (1 ignorado)"),
            (["1", cem, falha], 6, "REPROVADA (válida)"),
            (["0", cem, ign, "--ignorado-reprova"], 7, "REPROVADA (válida; 1 ignorado)"),
            (["1", cem, ambos, "--ignorado-reprova"], 6, "REPROVADA (válida; 1 ignorado)"),
            (["1", setenta, ambos, "--ignorado-reprova"], 8, "INCONCLUSIVA (1 ignorado)"),
            (["1", setenta, falha], 8, "INCONCLUSIVA"),
            (["0", cem, vazio], 9, "VAZIA"),
        ]
        for args, codigo, rotulo in casos:
            a = [str(x) for x in args]
            cmd = [str(MED / "suite.sh"), "veredito", a[0], a[1], "trx", a[2], *a[3:]]
            with self.subTest(rotulo=rotulo):
                p = subprocess.run(cmd, env=self.env, capture_output=True, text=True)
                self.assertEqual((p.returncode, p.stdout.strip()), (codigo, rotulo))


class Contagem(Temp):
    def test_contagem_trx(self):
        f = self.tmp / "a.trx"
        f.write_text(trx([("A.um", "Passed"), ("A.dois", "Failed"), ("A.tres", "NotExecuted")]))
        self.assertEqual(tuple(contagem.contar("trx", f)), (3, 1, 1, 1))
        self.assertEqual(contagem.resultados("trx", f)[1], ("Failed", "A.dois"))

    def test_contagem_trx_ignorado_do_xunit(self):
        """Counters como o xUnit grava: o ignorado fica em total - executed, com notExecuted 0 (o connectors real)."""
        f = self.tmp / "x.trx"
        f.write_text(f'<TestRun xmlns="{NS}"><ResultSummary outcome="Completed"><Counters total="340" executed="339" '
                     'passed="339" failed="0" error="0" timeout="0" aborted="0" notExecuted="0" /></ResultSummary></TestRun>')
        self.assertEqual(tuple(contagem.contar("trx", f)), (340, 339, 0, 1))

    def test_contagem_junit(self):
        f = self.tmp / "a.xml"
        f.write_text(JUNIT_COM_IGNORADO)
        self.assertEqual(tuple(contagem.contar("junit", f)), (3, 1, 1, 1))

    def test_contagem_unittest(self):
        f = self.tmp / "a.log"
        f.write_text(UNITTEST_COM_IGNORADO)
        self.assertEqual(tuple(contagem.contar("unittest", f)), (3, 2, 0, 1))
        self.assertEqual([o for o, _ in contagem.resultados("unittest", f)], ["Passed", "Passed", "NotExecuted"])
        self.assertEqual(contagem.resultados("unittest", f)[1][1], "mod.Classe.test_b")

    def test_contagem_arquivo_ausente_e_zero(self):
        for tipo in contagem.TIPOS:
            with self.subTest(tipo=tipo):
                self.assertEqual(tuple(contagem.contar(tipo, self.tmp / "nao-existe")), (0, 0, 0, 0))


class Veredito(unittest.TestCase):
    UM = contagem.Contagem(10, 10, 0, 0)
    FALHA = contagem.Contagem(10, 9, 1, 0)

    def test_veredito_aprovada(self):
        self.assertEqual(contagem.veredito(0, ["80", "100"], self.UM), "APROVADA")

    def test_veredito_reprovada_valida(self):
        self.assertEqual(contagem.veredito(1, ["100", "100"], self.FALHA), "REPROVADA (válida)")

    def test_veredito_inconclusiva(self):
        self.assertEqual(contagem.veredito(1, ["100", "70"], self.FALHA), "INCONCLUSIVA")

    def test_veredito_sem_cpu(self):
        self.assertEqual(contagem.veredito(1, ["n/d", "n/d"], self.FALHA), "INCONCLUSIVA")
        self.assertEqual(contagem.veredito(1, [], self.FALHA), "INCONCLUSIVA")

    def test_veredito_vazia(self):
        self.assertEqual(contagem.veredito(0, ["100"], contagem.Contagem(0, 0, 0, 0)), "VAZIA")
        self.assertEqual(contagem.veredito(0, ["100"], contagem.Contagem(3, 0, 0, 3)), "VAZIA (3 ignorados)")
        self.assertFalse(contagem.aprovada("VAZIA"))

    def test_veredito_ignorado_no_rotulo(self):
        self.assertEqual(contagem.veredito(0, ["100"], contagem.Contagem(10, 9, 0, 1)), "APROVADA (1 ignorado)")
        self.assertEqual(contagem.veredito(1, ["100"], contagem.Contagem(10, 7, 1, 2)), "REPROVADA (válida; 2 ignorados)")

    def test_saida_ignorado_separada_da_reprovacao(self):
        """O --ignorado-reprova sai com 7; a suíte que reprovou, com 6, com ou sem ignorado no rótulo."""
        c = contagem.Contagem(10, 9, 0, 1)
        r = contagem.veredito(0, ["70"], c, ignorado_reprova=True)
        self.assertEqual(contagem.saida(r, 0), 7)
        f = contagem.Contagem(10, 8, 1, 1)
        r = contagem.veredito(1, ["100"], f)
        self.assertEqual((r, contagem.saida(r, 1)), ("REPROVADA (válida; 1 ignorado)", 6))

    def test_reprovacao_vence_ignorado(self):
        """Com --ignorado-reprova, ignorado e caso reprovado no mesmo passo: a reprovação decide (6 ou 8), não o 7."""
        f = contagem.Contagem(10, 8, 1, 1)
        r = contagem.veredito(1, ["100", "100"], f, ignorado_reprova=True)
        self.assertEqual((r, contagem.saida(r, 1)), ("REPROVADA (válida; 1 ignorado)", 6))
        r = contagem.veredito(1, ["100", "70"], f, ignorado_reprova=True)
        self.assertEqual((r, contagem.saida(r, 1)), ("INCONCLUSIVA (1 ignorado)", 8))
        r = contagem.veredito(1, ["n/d"], f, ignorado_reprova=True)
        self.assertEqual((r, contagem.saida(r, 1)), ("INCONCLUSIVA (1 ignorado)", 8))

    def test_saida_codigos_distintos(self):
        codigos = {contagem.saida(r, 1) for r in ("APROVADA", "REPROVADA (válida)", "INCONCLUSIVA", "VAZIA")}
        codigos.add(contagem.SAIDAS["IGNORADO"])
        codigos.add(contagem.SAIDAS["BUILD"])
        self.assertEqual(codigos, {0, 6, 7, 8, 9, 10})

    def test_pior_precedencia(self):
        self.assertEqual(contagem.pior([]), 0)
        self.assertEqual(contagem.pior([0, 0]), 0)
        self.assertEqual(contagem.pior([8, 10, 9, 7, 6, 0]), 6)
        self.assertEqual(contagem.pior([8, 10, 9, 7]), 7)
        self.assertEqual(contagem.pior([8, 10, 9]), 9)
        self.assertEqual(contagem.pior([8, 10]), 10)
        self.assertEqual(contagem.pior([0, 8]), 8)
        self.assertEqual(contagem.pior([6, 126]), 126)

    def test_pior_com_vm_e_limite(self):
        # 6, 7, 12, 9, 10, 11, 8 (change tempo-limite-chamadas-vm, #393): no passo, só 0 e 8 viram 11.
        self.assertEqual(contagem.PRECEDENCIA, (6, 7, 12, 9, 10, 11, 8))
        for codigos, esperado in (([11, 8], 11), ([0, 11], 11), ([10, 11], 10), ([9, 11], 9), ([6, 11], 6),
                                  ([7, 11], 7), ([12, 9], 12), ([12, 11], 12), ([7, 12], 7), ([6, 12], 6)):
            with self.subTest(codigos=codigos):
                self.assertEqual(contagem.pior(codigos), esperado)

    def test_veredito_ignorado_reprova(self):
        c = contagem.Contagem(10, 9, 0, 1)
        self.assertEqual(contagem.veredito(0, ["70"], c, ignorado_reprova=True), "REPROVADA (válida; 1 ignorado)")
        self.assertEqual(contagem.veredito(0, ["70"], self.UM, ignorado_reprova=True), "APROVADA")


EXECUTOR_FALSO = r'''#!/usr/bin/env python3
"""Executor falso com a interface do rodada.sh: <worktree> <saida> <passo>. O cenário vem de CENARIO."""
import os, signal, sys, time
from pathlib import Path
wt, out, passo = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3]
out.mkdir(parents=True, exist_ok=True)
if passo.startswith("build-"):
    (out / f"{passo}-estado.txt").write_text("build\nexit 0 dur 1s\n")
    with open(wt.parent / "builds", "a") as f:
        f.write(passo + "\n")
    sys.exit(0)
defeito = "DEFEITO" in (wt / "alvo.txt").read_text()
cen = os.environ["CENARIO"]
if cen == "interromper" and defeito:
    os.kill(os.getppid(), signal.SIGINT)
    time.sleep(5)
    sys.exit(1)
if cen.startswith("sai") and defeito:  # a rodada não largou ou parou: sai3, sai11, sai12
    codigo = int(cen[3:])
    linha = {11: "NÃO LARGOU: VM não respondeu: podman ps -a (retrato antes) (prazo: 30 s estourado)",
             12: "fim: LIMITE ESTOURADO (900 s; CPU mín. 100, mediana 100)"}.get(codigo, "NÃO LARGOU: outro dono")
    with open(out / "runner.log", "a") as f:
        f.write(f"10:00:00 {passo} {linha}\n")
    sys.exit(codigo)
nomeado, outro = "Ns.Classe.CasoNomeado", "Ns.Classe.Outro"
if cen == "normal":
    rs = [(nomeado, "Failed" if defeito else "Passed"), (outro, "Passed")]
elif cen == "outro":
    rs = [(nomeado, "Passed"), (outro, "Failed" if defeito else "Passed")]
elif cen == "ausente":
    rs = [(outro, "Failed" if defeito else "Passed")]
else:  # vazia
    rs = []
if passo == "filt-frontend":  # o JUnit do Vitest, com o nome "<arquivo> > <caso>"
    casos = "".join(f'<testcase classname="src/a.test.tsx" name="{n.split(".")[-1]}">'
                    + ("<failure/>" if o == "Failed" else "") + "</testcase>" for n, o in rs)
    (out / f"{passo}.junit.xml").write_text(f"<testsuites><testsuite>{casos}</testsuite></testsuites>")
    rc = 1 if any(o == "Failed" for _, o in rs) else 0
    (out / f"{passo}-estado.txt").write_text(f"suite {passo}\nexit {rc} dur 1.0s\n"
        "CPU_Speed_Limit mínimo durante a rodada: 100 (2 amostras a cada 2s)\nAPROVADA\n")
    sys.exit(0)
NS = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"
r = "".join(f'<UnitTestResult testName="{n}" outcome="{o}" />' for n, o in rs)
p = sum(o == "Passed" for _, o in rs); f = sum(o == "Failed" for _, o in rs)
(out / f"{passo}.trx").write_text(f'<TestRun xmlns="{NS}"><Results>{r}</Results><ResultSummary><Counters '
    f'total="{len(rs)}" passed="{p}" failed="{f}" notExecuted="0" /></ResultSummary></TestRun>')
rc = 1 if f else 0
(out / f"{passo}-estado.txt").write_text(f"suite {passo}\nexit {rc} dur 1.0s\n"
    "CPU_Speed_Limit mínimo durante a rodada: 100 (2 amostras a cada 2s)\nAPROVADA\n")
sys.exit(0)
'''


class Guarda(Temp):
    ALVO = "linha 1\nCORRETO\nlinha 3\n"

    def setUp(self):
        super().setUp()
        self.wt = self.tmp / "wt"
        self.wt.mkdir()
        (self.wt / "alvo.txt").write_text(self.ALVO)
        subprocess.run(["git", "init", "-q", str(self.wt)], check=True)
        subprocess.run(["git", "-C", str(self.wt), "add", "alvo.txt"], check=True)
        exe = self.tmp / "executor.py"
        exe.write_text(EXECUTOR_FALSO)
        exe.chmod(0o755)
        self.env["MEDICAO_RODADA"] = str(exe)
        self.saida = self.tmp / "saida"
        self.antigo = time.time() - 1000
        os.utime(self.wt / "alvo.txt", (self.antigo, self.antigo))
        self.sha = hashlib.sha256(self.ALVO.encode()).hexdigest()

    def guarda(self, cenario: str, linha: int = 2, suite: str = "inbox") -> subprocess.CompletedProcess:
        tabela = self.tmp / "tabela.json"
        tabela.write_text('{"d1": {"suite": "' + suite + '", "filtro": "FullyQualifiedName~.Classe.", "arquivo": "alvo.txt", '
                          f'"linha": {linha}, "trechos": ["CORRETO"], "novo": ["DEFEITO"], "casos": ["CasoNomeado"]}}}}')
        env = dict(self.env, CENARIO=cenario)
        return subprocess.run([sys.executable, "-B", str(MED / "guarda.py"), str(tabela), "d1", str(self.wt),
                               str(self.saida)], env=env, capture_output=True, text=True, timeout=120)

    def log(self) -> str:
        return (self.saida / "d1" / "guarda.log").read_text()

    def assertRestaurado(self):
        alvo = self.wt / "alvo.txt"
        self.assertEqual(hashlib.sha256(alvo.read_bytes()).hexdigest(), self.sha)
        self.assertGreater(alvo.stat().st_mtime, self.antigo + 500, "o mtime tem de ser tocado na restauração")

    def test_guarda_provado(self):
        p = self.guarda("normal")
        self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
        self.assertIn("3/3 válidas com todos os casos nomeados reprovando", self.log())
        self.assertIn("PROVADO", self.log())
        self.assertRestaurado()

    def test_guarda_frontend_sem_build_e_pelo_junit(self):
        p = self.guarda("normal", suite="frontend")
        self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
        self.assertIn("PROVADO", self.log())
        self.assertFalse((self.tmp / "builds").exists(), "o frontend não tem build")
        self.assertRestaurado()

    def test_guarda_dotnet_continua_com_build(self):
        self.assertEqual(self.guarda("normal").returncode, 0)
        self.assertEqual((self.tmp / "builds").read_text().split(), ["build-inbox", "build-inbox"])

    def test_casa_nome_do_junit_pelo_comeco_do_caso(self):
        nome = "src/a.test.tsx > Form — OAuth > escopo em branco não vai no corpo (G5)"
        self.assertTrue(guarda.casa(nome, "escopo em branco não vai no corpo (G5)"))
        self.assertTrue(guarda.casa(nome, "escopo em branco"))
        self.assertFalse(guarda.casa(nome, "Form — OAuth"), "o describe não é o caso")
        self.assertFalse(guarda.casa(nome, "em branco"), "o trecho tem de ser o começo do caso")

    def test_guarda_trecho_nao_confere(self):
        p = self.guarda("normal", linha=1)
        self.assertEqual(p.returncode, 2, p.stdout + p.stderr)
        self.assertIn("ABORTADO, nada foi escrito", self.log())
        alvo = self.wt / "alvo.txt"
        self.assertEqual(alvo.read_text(), self.ALVO)
        self.assertEqual(alvo.stat().st_mtime, self.antigo)
        self.assertFalse((self.saida / "d1" / "defeito-r1").exists(), "nenhuma rodada pode ter rodado")

    def test_guarda_restaura_com_falha_da_suite(self):
        self.guarda("normal")  # com o defeito, a suíte reprova em toda rodada
        self.assertRestaurado()

    def test_guarda_restaura_interrompido(self):
        p = self.guarda("interromper")
        self.assertNotEqual(p.returncode, 0)
        self.assertIn("restaurado alvo.txt, sha256 conferido", self.log())
        self.assertRestaurado()

    def test_guarda_outro_caso_nao_conta(self):
        p = self.guarda("outro")
        self.assertEqual(p.returncode, 1, p.stdout + p.stderr)
        self.assertIn("0/3 válidas com todos os casos nomeados reprovando", self.log())
        self.assertIn("outros reprovados: ['Ns.Classe.Outro']", self.log())
        self.assertRestaurado()

    def test_guarda_caso_ausente(self):
        p = self.guarda("ausente")
        self.assertEqual(p.returncode, 1, p.stdout + p.stderr)
        self.assertIn("ERRO: caso nomeado ausente: CasoNomeado (revertido-r1)", self.log())
        self.assertIn("revertido, 0/3 válidas verdes", self.log())

    def test_guarda_vazia(self):
        p = self.guarda("vazia")
        self.assertEqual(p.returncode, 1, p.stdout + p.stderr)
        self.assertIn("(VAZIA)", self.log())
        self.assertIn("0/3 válidas com todos", self.log())
        self.assertIn("revertido, 0/3 válidas verdes", self.log())


    def assertParou(self, p, codigo: int, texto: str):
        self.assertEqual(p.returncode, codigo, p.stdout + p.stderr)
        self.assertIn(f"PARADA d1: {texto}", self.log())
        self.assertIn(f"sem veredito, saída {codigo}", self.log())
        self.assertRestaurado()
        self.assertFalse((self.saida / "d1" / "revertido-r1").exists(), "a fase revertida não pode rodar")
        self.assertNotIn("RESULTADO", self.log())

    def test_guarda_outro_dono_sai_3(self):
        self.assertParou(self.guarda("sai3"), 3, "a VM tem contêiner de outro dono")

    def test_guarda_vm_nao_respondeu_sai_11(self):
        self.assertParou(self.guarda("sai11"), 11, "VM não respondeu (filt-inbox NÃO LARGOU: VM não respondeu: "
                                                   "podman ps -a (retrato antes) (prazo: 30 s estourado))")

    def test_guarda_limite_sai_12(self):
        self.assertParou(self.guarda("sai12"), 12, "suíte estourou o limite (filt-inbox fim: LIMITE ESTOURADO")


class Compare(Temp):
    def comparar(self, a, b) -> str:
        (self.tmp / "a.trx").write_text(trx(a))
        (self.tmp / "b.trx").write_text(trx(b))
        return subprocess.run([sys.executable, "-B", str(MED / "compare-trx.py"), str(self.tmp / "a.trx"),
                               str(self.tmp / "b.trx")], capture_output=True, text=True, check=True).stdout

    def test_compare_guid(self):
        g1, g2 = "0f8fad5b-d9cb-469f-a165-70867728950e", "7c9e6679-7425-40de-944b-e07fc1f90ae7"
        out = self.comparar([(f'A.caso(id: "{g1}")', "Passed")], [(f'A.caso(id: "{g2}")', "Passed")])
        self.assertIn("sem par (nome, resultado) no fechamento: 0", out)

    def test_compare_sumiu(self):
        out = self.comparar([("A.um", "Passed"), ("A.dois", "Passed")], [("A.um", "Passed")])
        self.assertIn("sem par (nome, resultado) no fechamento: 1", out)
        self.assertIn("- A.dois [Passed] x1", out)


def junit(arquivos: dict[str, list[tuple[str, str]]]) -> str:
    """Um JUnit mínimo do Vitest: um testsuite por arquivo, com (caso, resultado) por testcase."""
    marca = {"Passed": "", "Failed": "<failure/>", "NotExecuted": "<skipped/>"}
    suites = "".join(f'<testsuite name={quoteattr(a)}>' + "".join(
        f'<testcase classname={quoteattr(a)} name={quoteattr(n)}>{marca[o]}</testcase>' for n, o in casos)
        + "</testsuite>" for a, casos in arquivos.items())
    return f'<?xml version="1.0" encoding="UTF-8" ?><testsuites name="vitest tests">{suites}</testsuites>'


class CompareJunit(Temp):
    """O compare-trx.py sobre o JUnit do Vitest (change frontend-casos-lentos)."""

    def comparar(self, a: str, b: str, check: bool = True) -> subprocess.CompletedProcess:
        pa, pb = self.tmp / "a.xml", self.tmp / "b.xml"
        pa.write_text(a)
        pb.write_text(b)
        return subprocess.run([sys.executable, "-B", str(MED / "compare-trx.py"), str(pa), str(pb)],
                              capture_output=True, text=True, check=check)

    def test_caso_sumido_do_segundo_arquivo_aparece_sem_par(self):
        antes = junit({"src/a.test.tsx": [("A > um", "Passed")], "src/b.test.tsx": [("B > dois", "Passed")]})
        depois = junit({"src/a.test.tsx": [("A > um", "Passed")], "src/b.test.tsx": []})
        out = self.comparar(antes, depois).stdout
        self.assertIn("baseline: 2 resultados", out)
        self.assertIn("sem par (nome, resultado) no fechamento: 1", out)
        self.assertIn("- src/b.test.tsx > B > dois [Passed] x1", out)

    def test_resultado_do_junit_no_vocabulario_do_trx(self):
        antes = junit({"src/a.test.tsx": [("um", "Failed"), ("dois", "NotExecuted"), ("tres", "Passed")]})
        depois = junit({"src/a.test.tsx": [("um", "Passed"), ("dois", "NotExecuted"), ("tres", "Passed")]})
        out = self.comparar(antes, depois).stdout
        self.assertIn("baseline: 3 resultados {'Failed': 1, 'NotExecuted': 1, 'Passed': 1}", out)
        self.assertIn("- src/a.test.tsx > um [Failed] x1", out)
        self.assertIn("novos: 1 {'Passed': 1}", out)

    def test_nomes_iguais_sem_diferenca(self):
        j = junit({"src/a.test.tsx": [("um", "Passed")], "src/b.test.tsx": [("um", "Passed")]})
        out = self.comparar(j, j).stdout
        self.assertIn("sem par (nome, resultado) no fechamento: 0", out)
        self.assertIn("novos: 0", out)

    def test_formatos_misturados_saem_com_2(self):
        p = self.comparar(trx([("A.um", "Passed")]), junit({"src/a.test.tsx": [("um", "Passed")]}), check=False)
        self.assertEqual(p.returncode, 2)
        self.assertIn("formatos diferentes", p.stderr)


class Ignorados(Temp):
    def arvore(self, arquivos: dict[str, str]) -> subprocess.CompletedProcess:
        r = self.tmp / "repo"
        subprocess.run(["git", "init", "-q", str(r)], check=True)
        for nome, texto in arquivos.items():
            (r / nome).parent.mkdir(parents=True, exist_ok=True)
            (r / nome).write_text(texto)
        subprocess.run(["git", "-C", str(r), "add", "-A"], check=True)
        return subprocess.run([str(MED / "ignorados.sh"), str(r)], capture_output=True, text=True)

    def test_ignorados_dotnet(self):
        p = self.arvore({"apps/x/tests/X.Tests/A.cs": "class A {\n    [Fact(Sk" + "ip = \"medição\")]\n    void B() {}\n}\n"})
        self.assertEqual(p.returncode, 1, p.stderr)
        self.assertIn("dotnet\tapps/x/tests/X.Tests/A.cs:2\t", p.stdout)

    def test_ignorados_linq_nao_conta(self):
        p = self.arvore({"tests/Y.Tests/B.cs": "var x = lista.Sk" + "ip(2).Take(1);\n"})
        self.assertEqual((p.returncode, p.stdout), (0, ""), p.stderr)

    def test_ignorados_frontend_runif_e_contexto(self):
        p = self.arvore({"apps/frontend/src/a.test.tsx":
                         "import { it } from 'vitest';\n"
                         "it.run" + "If(cond)('roda às vezes', () => {});\n"
                         "it('dentro', (ctx) => {\n  ctx.sk" + "ip();\n});\n"
                         "it.sk" + "ip('pulado', () => {});\n"})
        self.assertEqual(p.returncode, 1, p.stderr)
        for linha in (2, 4, 6):
            self.assertIn(f"frontend\tapps/frontend/src/a.test.tsx:{linha}\t", p.stdout)

    def test_ignorados_python(self):
        p = self.arvore({"scripts/tests/test_x.py": "import unittest\n@unittest.sk" + "ip('x')\nclass T: pass\n"})
        self.assertEqual(p.returncode, 1, p.stderr)
        self.assertIn("python\tscripts/tests/test_x.py:2\t", p.stdout)

    def test_ignorados_arvore_limpa(self):
        p = self.arvore({"apps/x/tests/X.Tests/A.cs": "[Fact]\nvoid B() {}\n", "apps/frontend/src/a.test.tsx": "it('a', () => {});\n"})
        self.assertEqual((p.returncode, p.stdout), (0, ""), p.stderr)


ESTADO = textwrap.dedent("""\
    suite inbox commit abc
    exit {exit} dur 12.5s
    contêineres iniciados (podman events, fora o compose): 1  por imagem:       1 postgres:18;
    CPU_Speed_Limit mínimo durante a rodada: {cpu} (5 amostras a cada 2s, em inbox-cpu.txt)
    contagem: total {total} aprovados {total} reprovados 0 ignorados 0 (trx, inbox.trx)
    {veredito}
    """)


class Serie(unittest.TestCase):
    def test_serie_para_no_binario(self):
        diff = ["docs/a.md", "apps/api/src/X.cs", "Directory.Build.props", "global.json", "libs/A/B.cs", "tests/C/D.cs"]
        self.assertEqual(serie.caminhos_do_binario(diff), diff[1:])

    def test_serie_segue_em_docs(self):
        self.assertEqual(serie.caminhos_do_binario(["docs/a.md", "openspec/x/spec.md", "02-HISTORICO_E_STATUS.md",
                                                    "scripts/medicao/suite.sh"]), [])

    def test_serie_comparavel(self):
        e = serie.ler_estado(ESTADO.format(exit=0, cpu=100, total=400, veredito="APROVADA"))
        self.assertEqual(e["imgs"], {"postgres:18": 1})
        r = serie.decidir({"inbox": e}, True, 100, {"postgres:18": 1})
        self.assertTrue(r["comparavel"], r["motivos"])
        r = serie.decidir({"inbox": serie.ler_estado(ESTADO.format(exit=0, cpu=70, total=400, veredito="APROVADA"))},
                          True, 100, {"postgres:18": 1})
        self.assertFalse(r["comparavel"])
        self.assertIsNone(r["parar"])
        r = serie.decidir({"inbox": e}, True, 100, {"postgres:18": 2})
        self.assertFalse(r["comparavel"])

    def test_serie_vazia_para(self):
        e = serie.ler_estado(ESTADO.format(exit=0, cpu=100, total=0, veredito="VAZIA"))
        r = serie.decidir({"inbox": e}, True, 100, None)
        self.assertFalse(r["comparavel"])
        self.assertEqual(r["parar"], "rodada VAZIA em inbox")

    def test_serie_reprovacao_valida_para(self):
        e = serie.ler_estado(ESTADO.format(exit=1, cpu=100, total=400, veredito="REPROVADA (válida)"))
        self.assertEqual(serie.decidir({"inbox": e}, True, 100, None)["parar"], "reprovação válida em inbox")

    def test_serie_alternancia(self):
        self.assertEqual([serie.ordem(k, False) for k in (1, 2, 3)], ["cb", "bc", "cb"])
        self.assertEqual(serie.ordem(2, True), "b")


# ---- Executor que não responde e suíte que não termina (change tempo-limite-chamadas-vm, #393, design D6) ----

PODMAN_FALSO = r'''#!/bin/sh
# podman falso, em sh para partir rápido: grava o PID de cada processo que cria em $FALSO_DIR/pids. Regras em
# FALSO_TRAVA e FALSO_FALHA, "chave[:n],...": a chamada n (ou toda, sem n) daquela chave dorme 300 s ou sai com 125.
# Chaves: ssh-relogio, ssh-date, ssh-free, ps-a, ps, events (no events, travar é ignorar o TERM).
d=$FALSO_DIR
case "$1 $2" in
  "machine inspect") echo "$d/falso.sock"; exit 0 ;;
  "machine ssh") shift 2
    case "$*" in *"sudo date"*) k=ssh-relogio ;; date*) k=ssh-date ;; *) k=ssh-free ;; esac ;;
  "ps "*) case " $* " in *" -a "*) k=ps-a ;; *) k=ps ;; esac ;;
  "events "*) k=events ;;
  *) exit 0 ;;
esac
n=$(( $(cat "$d/n-$k" 2>/dev/null || echo 0) + 1 )); echo $n > "$d/n-$k"
casa() { for r in $(echo "$1" | tr , ' '); do case "$r" in "$k"|"$k:$n") return 0 ;; esac; done; return 1; }
if [ "$k" = events ] && casa "$FALSO_TRAVA"; then trap '' TERM; fi  # antes do PID: PID gravado = TERM ignorado
echo $$ >> "$d/pids"
if casa "$FALSO_FALHA"; then echo "Error: falso $k" >&2; exit 125; fi
[ "$k" = events ] && exec sleep 300
if casa "$FALSO_TRAVA"; then
  case $k in
    ssh-*) sleep 300 & echo $! >> "$d/pids"; wait; exit 0 ;;  # o ssh de verdade é filho do podman machine ssh
    *) exec sleep 300 ;;
  esac
fi
case $k in ssh-free) echo "Mem: 5909 972 2276" ;; ssh-date) date -u +%T ;; esac
exit 0
'''

PMSET_FALSO = '#!/bin/sh\nprintf "\\tCPU_Speed_Limit \\t= 100\\n"\n'

CASO_FALSO = '''import os, time, unittest
class Falso(unittest.TestCase):
    def test_falso(self):
        with open(os.path.join(os.environ["FALSO_DIR"], "pids"), "a") as f:
            f.write(f"{os.getpid()}\\n")
        with open(os.path.join(os.environ["FALSO_DIR"], "suite"), "a") as f:  # "a suíte partiu" (#406, D4.2)
            f.write(f"{os.getpid()}\\n")
        if os.environ.get("FALSO_SUITE_DORME"):
            time.sleep(300)
        self.assertFalse(os.environ.get("FALSO_SUITE_FALHA"), "falha pedida")
'''

PRAZO_DO_TESTE = 20  # o caso nunca espera mais que isto; o passo mais longo leva ~2 s com CPU 100

# Prazos dos casos (a #393 mediu com o podman falso, 30 vezes cada, CPU 100, 19/12/2026, sozinho e sob a carga dos
# cenários em paralelo; a #406 mediu de novo o que depende de um processo falso partir, com os falsos da falsos()):
# - curto onde o falso nunca termina e nada precisa partir antes (determinístico): o podman events que ignora o TERM;
# - com folga >= 5x o máximo medido onde algo do falso precisa acontecer antes do prazo.
PRAZO_NUNCA_TERMINA = "0.5"
# A suíte falsa que dorme precisa partir e gravar o PID antes do limite, para o caso conferir que ela não ficou viva
# (#406, D4.2). Do vm.py suite até o PID: 0,285 s no máximo sem carga (30 disparos, 22/12/2026); o sh -c, 0,138 s.
PRAZO_SUITE_QUE_DORME = "1.5"
# Nos cenários em paralelo, a carga dos outros pesa: as folgas são maiores, e cabem na janela (~8 s) que eles já levam.
# O filho do ssh travado existe em até 0,161 s sem carga com os falsos da falsos() (#406); antes, escritos por
# cenário, chegou a 2,960 s com carga, e foi a causa da #406.
PRAZO_SSH_PARALELO = "3"
ESPERA_EVENTS_PARALELO = "2"  # o podman events falso ignora o TERM em até 55 ms sozinho e 29 ms sob carga: 36x
# Uma chamada que responde levou até 2,9 s sob carga (486 ms sozinha): onde algo precisa responder, ficam os prazos de
# produção (30 e 10 s), nunca esperados.


_FALSOS: Path | None = None


def falsos() -> Path:
    """O podman e o pmset falsos do processo de teste, escritos uma vez e executados uma vez antes do primeiro
    cenário (change prazo-do-falso-sob-carga, #406, D4.1). No Mac, a primeira execução de um executável recém-escrito
    passa por uma verificação do sistema: 237 a 319 ms isolada, e até ~3 s com os nove cenários do EmParalelo
    escrevendo os seus ao mesmo tempo, com carga. O prazo do vm.py conta do Popen do falso, e essa espera não pode cair
    dentro de um prazo curto. O falso lê tudo do ambiente (FALSO_DIR, FALSO_TRAVA, FALSO_FALHA): um só arquivo serve a
    todos os cenários."""
    global _FALSOS
    if _FALSOS is None:
        d = Path(tempfile.mkdtemp(prefix="falsos-"))
        atexit.register(shutil.rmtree, d, True)
        for nome, texto in (("podman", PODMAN_FALSO), ("pmset", PMSET_FALSO)):
            (d / nome).write_text(texto)
            (d / nome).chmod(0o755)
        env = dict(os.environ, FALSO_DIR=str(d))  # o machine inspect só ecoa: não mexe em contador nem em pids
        subprocess.run([str(d / "podman"), "machine", "inspect"], env=env, capture_output=True, check=True)
        subprocess.run([str(d / "pmset"), "-g", "therm"], env=env, capture_output=True, check=True)
        _FALSOS = d
    return _FALSOS


def vivo(pid: int) -> bool:
    try:
        os.kill(pid, 0)
    except ProcessLookupError:
        return False
    except PermissionError:
        return True
    st = subprocess.run(["ps", "-o", "stat=", "-p", str(pid)], capture_output=True, text=True).stdout.strip()
    return bool(st) and not st.startswith("Z")


class Cenario:
    """O ambiente de um caso: um podman e um pmset falsos no PATH, um worktree com um caso trivial, o lock num
    XDG_CACHE_HOME próprio e prazo próprio na espera do roteiro: o caso nunca trava, nem com o prazo removido do vm.py
    (guardas g1, g3 e g9 da D7). Sem chamada que trava, o prazo da VM e o do events ficam nos padrões (30 e 10 s), que
    nunca são esperados."""

    def __init__(self, raiz: Path):
        self.falso, bin_, self.wt, self.saida = raiz / "falso", raiz / "bin", raiz / "wt", raiz / "saida"
        for d in (self.falso, bin_):
            d.mkdir(parents=True)  # o bin próprio fica para falsos de um caso só (o npm do PassoFrontend)
        (self.wt / "scripts" / "tests").mkdir(parents=True)
        (self.wt / "scripts" / "tests" / "test_falso.py").write_text(CASO_FALSO)
        subprocess.run(["git", "init", "-q", str(self.wt)], check=True)
        self.env = {k: v for k, v in os.environ.items()
                    if not k.startswith("FALSO_") and k not in ("MEDICAO_LIMITE_SUITE", "MEDICAO_PRAZO_VM",
                                                                "MEDICAO_PRAZO_EVENTS")}
        # o sleep do amostrador, morto, segura o stdout do roteiro até acabar: 0,2 s em vez de 5
        self.env.update(PATH=os.pathsep.join([str(bin_), str(falsos()), os.environ["PATH"]]),
                        FALSO_DIR=str(self.falso), XDG_CACHE_HOME=str(raiz / "cache"), LOAD_MAX="1000",
                        AMOSTRA="0.2", MEDICAO_ESPERA_EVENTS="0")
        self.p = self.res = None
        self.travou = ""

    def lancar(self, roteiro: str, *args: str, **env: str) -> None:
        self.cmd = [str(MED / roteiro), *args]
        self.p = subprocess.Popen(self.cmd, env=dict(self.env, **env), stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                  text=True, start_new_session=True)

    def esperar(self, ate: float) -> None:
        try:
            out, err = self.p.communicate(timeout=max(0.1, ate - time.monotonic()))
        except subprocess.TimeoutExpired:
            try:
                os.killpg(self.p.pid, signal.SIGKILL)
            except (ProcessLookupError, PermissionError):  # o grupo já sem processo vivo (o líder saiu)
                pass
            self.limpar()  # o falso, numa sessão própria do vm.py, segura o stdout do roteiro até morrer
            out, err = self.p.communicate()
            self.travou = f"travou: {Path(self.cmd[0]).name} não terminou em {PRAZO_DO_TESTE} s"
        self.res = subprocess.CompletedProcess(self.cmd, self.p.returncode, out, err)

    def pids(self) -> list[int]:
        f = self.falso / "pids"
        return [int(x) for x in f.read_text().split()] if f.exists() else []

    def suite(self) -> list[int]:
        """Os PIDs que a suíte falsa gravou ao partir (#406, D4.2)."""
        f = self.falso / "suite"
        return [int(x) for x in f.read_text().split()] if f.exists() else []

    def vivos(self) -> list[int]:
        fim = time.monotonic() + 3
        while time.monotonic() < fim and any(vivo(p) for p in self.pids()):
            time.sleep(0.05)
        return [p for p in self.pids() if vivo(p)]

    def limpar(self) -> None:
        for p in self.pids():
            try:
                os.kill(p, signal.SIGKILL)
            except (ProcessLookupError, PermissionError):
                pass

    def estado(self, passo: str = "scripts") -> list[str]:
        return (self.saida / f"{passo}-estado.txt").read_text().strip().splitlines()

    def runner(self) -> str:
        return (self.saida / "runner.log").read_text()


class Falsos(Temp):
    """Um Cenario por caso, rodado sozinho: para os casos cujo resultado depende de um prazo curto com folga medida."""

    def setUp(self):
        super().setUp()
        self.c = Cenario(self.tmp)
        self.env, self.wt, self.saida, self.falso = self.c.env, self.c.wt, self.c.saida, self.c.falso

    def tearDown(self):
        self.c.limpar()
        super().tearDown()

    def pids(self) -> list[int]:
        return self.c.pids()

    def roda(self, roteiro: str, *args: str, **env: str) -> subprocess.CompletedProcess:
        self.c.lancar(roteiro, *args, **env)
        self.c.esperar(time.monotonic() + PRAZO_DO_TESTE)
        if self.c.travou:
            self.fail(self.c.travou)
        return self.c.res

    def assertSemOrfao(self):
        self.assertEqual(self.c.vivos(), [], "processo do podman falso ou da suíte ficou vivo")

    def estado(self, passo: str = "scripts") -> list[str]:
        return self.c.estado(passo)

    def runner(self) -> str:
        return self.c.runner()


class VmPy(Falsos):
    """O encerramento do podman events no próprio vm.py, esperando o falso ignorar o TERM (sem espera medida), e o
    prazo inválido. O ssh travado e a suíte que não termina, também direto no vm.py, rodam com os cenários em
    paralelo."""

    def test_encerrar_events_que_ignora_o_term(self):
        ev = subprocess.Popen(["podman", "events"], env=dict(self.env, FALSO_TRAVA="events"))
        try:
            fim = time.monotonic() + PRAZO_DO_TESTE  # PID gravado = TERM já ignorado: sem espera medida
            while not self.pids() and time.monotonic() < fim:
                time.sleep(0.01)
            self.assertTrue(self.pids(), "o podman events falso não partiu")
            p = self.roda("vm.py", "encerrar", "encerramento do podman events", str(ev.pid),
                          MEDICAO_PRAZO_EVENTS=PRAZO_NUNCA_TERMINA)
            self.assertEqual(p.returncode, 11, p.stderr)
            self.assertIn("VM não respondeu: encerramento do podman events (prazo: não encerrou em 0.5 s com TERM; "
                          "encerrado com KILL)", p.stderr)
            self.assertEqual(ev.wait(timeout=PRAZO_DO_TESTE), -signal.SIGKILL)
        finally:
            if ev.poll() is None:
                ev.kill()
                ev.wait()

    def test_prazo_invalido(self):
        alvo = self.tmp / "rodou"
        p = self.roda("vm.py", "chamar", "x", "--", "touch", str(alvo), MEDICAO_PRAZO_VM="abc")
        self.assertEqual(p.returncode, 2)
        self.assertFalse(alvo.exists())


class EmParalelo(unittest.TestCase):
    """Os casos de ponta a ponta, rodados juntos no setUpClass: chamadas que respondem com os prazos de produção,
    falhas por erro (o mesmo caminho do 11 por prazo nos roteiros), o limite de uma suíte que nunca termina e os dois
    prazos com folga para a carga (PRAZO_SSH_PARALELO, ESPERA_EVENTS_PARALELO). Um cenário que trava reprova só o
    próprio caso, com "travou", e o guarda acha o caso pelo nome."""

    CENARIOS = {
        "caminho_normal": ("suite.sh", ["scripts"], {}),
        "ssh_com_erro": ("suite.sh", ["scripts"], {"FALSO_FALHA": "ssh-date"}),
        "outro_dono_com_erro": ("rodada.sh", ["scripts"], {"FALSO_FALHA": "ps-a:2"}),
        "retrato_depois": ("rodada.sh", ["scripts", "scripts"], {"FALSO_FALHA": "ssh-free:2"}),
        "reprovacao_valida": ("rodada.sh", ["scripts"], {"FALSO_FALHA": "ssh-free:2", "FALSO_SUITE_FALHA": "1"}),
        "limite": ("rodada.sh", ["scripts", "scripts"], {"FALSO_SUITE_DORME": "1",
                                                         "MEDICAO_LIMITE_SUITE": PRAZO_SUITE_QUE_DORME}),
        "events": ("suite.sh", ["scripts"], {"FALSO_TRAVA": "events", "MEDICAO_PRAZO_EVENTS": PRAZO_NUNCA_TERMINA,
                                             "MEDICAO_ESPERA_EVENTS": ESPERA_EVENTS_PARALELO}),
        # o vm.py direto, sem o worktree e a saída na frente
        "ssh_travado": ("vm.py", ["chamar", "acerto do relógio da VM", "--", "podman", "machine", "ssh",
                                  "sudo date -u -s @1"], {"FALSO_TRAVA": "ssh-relogio",
                                                          "MEDICAO_PRAZO_VM": PRAZO_SSH_PARALELO}),
        "suite_dorme": ("vm.py", ["suite", PRAZO_SUITE_QUE_DORME, "scripts", "--", "sh", "-c",
                                  'echo $$ >> "$FALSO_DIR/pids"; echo $$ >> "$FALSO_DIR/suite"; exec sleep 300'], {}),
    }

    @classmethod
    def setUpClass(cls):
        cls._tmp = tempfile.TemporaryDirectory()
        cls.cen = {n: Cenario(Path(cls._tmp.name) / n) for n in cls.CENARIOS}
        for n, (roteiro, passos, env) in cls.CENARIOS.items():
            c = cls.cen[n]
            frente = [] if roteiro == "vm.py" else [str(c.wt), str(c.saida)]
            c.lancar(roteiro, *frente, *passos, **env)
        fim = time.monotonic() + PRAZO_DO_TESTE
        for c in cls.cen.values():
            try:
                c.esperar(fim)
            except Exception as e:  # nunca no setUpClass: o erro reprova só o caso do cenário, que o guarda acha
                c.travou = f"erro no cenário: {e!r}"

    @classmethod
    def tearDownClass(cls):
        for c in cls.cen.values():
            c.limpar()
        cls._tmp.cleanup()

    def c(self, nome: str) -> Cenario:
        c = self.cen[nome]
        if c.travou:
            self.fail(c.travou)
        return c

    def test_caminho_normal(self):
        c = self.c("caminho_normal")
        self.assertEqual(c.res.returncode, 0, c.res.stderr)
        e = c.estado()
        self.assertEqual(e[-1], "APROVADA")
        self.assertTrue(any(ln.startswith("mac ") for ln in e))
        self.assertEqual((c.saida / "scripts-vm.txt").read_text(), "")
        self.assertEqual(c.vivos(), [])

    def test_ssh_com_erro(self):
        c = self.c("ssh_com_erro")
        self.assertEqual(c.res.returncode, 11, c.res.stderr)
        e = c.estado()
        self.assertEqual(e[-1], "VM NÃO RESPONDEU (erro, podman machine ssh date)")
        self.assertIn("VM não respondeu: podman machine ssh date (erro: saiu com 125)", e)
        self.assertNotIn("APROVADA", "\n".join(e))
        self.assertFalse((c.saida / "scripts.log").exists(), "a suíte não pode rodar com a VM parada")

    def test_outro_dono_com_erro_nao_e_vm_vazia(self):
        c = self.c("outro_dono_com_erro")
        self.assertEqual(c.res.returncode, 11, c.res.stderr)
        self.assertIn("NÃO LARGOU: VM não respondeu: podman ps -a (outro dono) (erro: saiu com 125)", c.runner())
        self.assertFalse((c.saida / "scripts-estado.txt").exists(), "um ps -a que falha não é VM vazia")

    def test_retrato_depois_com_a_suite_verde(self):
        c = self.c("retrato_depois")
        self.assertEqual(c.res.returncode, 11, c.res.stderr)
        r = c.runner()
        self.assertIn("scripts retrato depois: VM não respondeu: podman machine ssh free -m (retrato depois) "
                      "(erro: saiu com 125)", r)
        self.assertEqual(r.count("scripts fim:"), 1, "a rodada não pode seguir para o passo seguinte")

    def test_reprovacao_valida_prevalece_sobre_o_11(self):
        c = self.c("reprovacao_valida")
        self.assertEqual(c.res.returncode, 6, c.res.stderr)
        self.assertIn("retrato depois: VM não respondeu", c.runner())
        self.assertEqual(c.estado()[-1], "REPROVADA (válida)")

    def test_rodada_nao_segue_depois_do_limite(self):
        c = self.c("limite")
        self.assertEqual(c.res.returncode, 12, c.res.stderr)
        e = c.estado()
        self.assertTrue(e[-1].startswith(f"LIMITE ESTOURADO ({PRAZO_SUITE_QUE_DORME} s; CPU mín. 100, mediana 100"),
                        e[-1])
        self.assertIn(f"LIMITE ESTOURADO: scripts ({PRAZO_SUITE_QUE_DORME} s)", e)
        self.assertNotIn("APROVADA", "\n".join(e))
        self.assertEqual(c.runner().count("scripts fim: LIMITE ESTOURADO"), 1)
        self.assertEqual(c.runner().count("scripts fim:"), 1, "a rodada não pode seguir para o passo seguinte")
        self.assertTrue(c.suite(), "a suíte falsa não chegou a partir")  # o vivos() abaixo olha a suíte (#406)
        self.assertEqual(c.vivos(), [])


    def test_chamar_ssh_que_nao_responde(self):
        c = self.c("ssh_travado")
        self.assertEqual(c.res.returncode, 11, c.res.stderr)
        self.assertIn("VM não respondeu: acerto do relógio da VM (prazo: 3 s estourado)", c.res.stderr)
        self.assertGreaterEqual(len(c.pids()), 2, "o podman falso e o filho dele")
        self.assertEqual(c.vivos(), [], "o podman falso ou o filho dele ficou vivo")

    def test_suite_que_nao_termina(self):
        c = self.c("suite_dorme")
        self.assertEqual(c.res.returncode, 12, c.res.stderr)
        self.assertIn(f"LIMITE ESTOURADO: scripts ({PRAZO_SUITE_QUE_DORME} s)", c.res.stderr)
        self.assertTrue(c.suite(), "a suíte falsa não chegou a partir")  # o vivos() abaixo olha a suíte (#406)
        self.assertEqual(c.vivos(), [])

    def test_podman_events_ignora_o_term(self):
        c = self.c("events")
        self.assertEqual(c.res.returncode, 11, c.res.stderr)
        e = c.estado()
        self.assertIn("VM não respondeu: encerramento do podman events (prazo: não encerrou em 0.5 s com TERM; "
                      "encerrado com KILL)", e)
        self.assertEqual(e[-1], "VM NÃO RESPONDEU (prazo, encerramento do podman events); a suíte deu exit 0, "
                                "1/1 aprovados")
        self.assertEqual(c.vivos(), [])


class LimiteDaSuite(Falsos):
    def test_suite_sem_limite_e_recusada(self):
        med = self.tmp / "med"
        med.mkdir()
        for nome in ("suite.sh", "contagem.py", "vm.py"):
            shutil.copy2(MED / nome, med / nome)
        linhas = (MED / "limites-suite.txt").read_text().splitlines()
        (med / "limites-suite.txt").write_text("\n".join(ln for ln in linhas if not ln.startswith("scripts ")) + "\n")
        p = subprocess.run([str(med / "suite.sh"), str(self.wt), str(self.saida), "scripts"], env=self.env,
                           capture_output=True, text=True, timeout=PRAZO_DO_TESTE)
        self.assertEqual(p.returncode, 2, p.stderr)
        self.assertIn("a suíte scripts não tem limite", p.stderr)
        self.assertFalse(self.saida.exists())

    def test_limites_cobrem_todas_as_suites_com_origem(self):
        texto = (MED / "suite.sh").read_text()
        mapa = re.search(r"^P=\((.*?)\)$", texto, re.M | re.S).group(1)
        suites = re.findall(r"^\s*(?:P=\()?([\w-]+) \S+\.csproj", mapa, re.M)
        suites += re.search(r"^OUTROS=\((.*)\)$", texto, re.M).group(1).split()
        self.assertEqual(len(suites), 12, suites)
        linhas = {ln.split()[0]: ln.split(None, 4) for ln in (MED / "limites-suite.txt").read_text().splitlines()
                  if ln.strip() and not ln.startswith("#")}
        self.assertEqual(sorted(linhas), sorted(suites))
        for s, (_, limite, maximo, n, origem) in linhas.items():
            with self.subTest(suite=s):
                self.assertEqual(int(limite), max(600, 60 * math.ceil(5 * float(maximo) / 60)))
                self.assertRegex(origem, r"-estado\.txt \(\d{4}-\d\d-\d\d, CPU \S+/\S+\)$")
                self.assertGreater(int(n), 0)


NPM_FALSO = r"""#!/usr/bin/env python3
import sys
args = sys.argv[1:]
junit = next(a.split("=", 1)[1] for a in args if a.startswith("--outputFile.junit="))
open(junit, "w").write('<testsuites><testsuite name="a" tests="1"><testcase classname="src/a.test.tsx" name="caso" '
                       'time="1.5"/></testsuite></testsuites>')
print(" Test Files  1 passed (1)")
if any("slowestCasesReporter" in a for a in args):
    print("[lentos] Casos mais lentos da rodada (1 de 1; aviso acima de 1/5 do testTimeout, 3,00 s)")
    print("[lentos]      1,50 s  src/a.test.tsx › caso")
    print("[lentos] resumo: maior 1,50 s (src/a.test.tsx › caso); 0 acima de 1/5 do testTimeout (3,00 s)")
print("ARGS " + " ".join(args))
"""


class PassoFrontend(Falsos):
    """O relatório dos lentos no passo frontend (change frontend-casos-lentos, D4), com um npm falso."""

    def setUp(self):
        super().setUp()
        npm = self.tmp / "bin" / "npm"
        npm.write_text(NPM_FALSO)
        npm.chmod(0o755)
        (self.wt / "apps" / "frontend" / "node_modules").mkdir(parents=True)

    def test_com_o_reporter_grava_o_relatorio_e_a_linha_do_estado(self):
        teste = self.wt / "apps" / "frontend" / "src" / "test"
        teste.mkdir(parents=True)
        (teste / "slowestCasesReporter.ts").write_text("export default class {}\n")
        p = self.roda("suite.sh", str(self.wt), str(self.saida), "frontend", MEDICAO_FRONTEND_ARGS="--maxWorkers=6")
        self.assertEqual(p.returncode, 0, p.stderr)
        log = (self.saida / "frontend.log").read_text()
        self.assertIn("--reporter=./src/test/slowestCasesReporter.ts", log)
        self.assertIn("--maxWorkers=6", log)
        self.assertEqual(len((self.saida / "frontend-lentos.txt").read_text().splitlines()), 3)
        estado = self.estado("frontend")
        self.assertIn("argumentos do Vitest (MEDICAO_FRONTEND_ARGS): --maxWorkers=6", estado)
        self.assertIn("lentos: maior 1,50 s (src/a.test.tsx › caso); 0 acima de 1/5 do testTimeout (3,00 s) "
                      "(em frontend-lentos.txt)", estado)
        self.assertEqual(estado[-1], "APROVADA")

    def test_filt_frontend_roda_so_os_arquivos_do_filtro(self):
        p = self.roda("suite.sh", str(self.wt), str(self.saida), "filt-frontend",
                      FILTRO="src/a.test.tsx src/b.test.tsx")
        self.assertEqual(p.returncode, 0, p.stderr)
        self.assertRegex((self.saida / "filt-frontend.log").read_text(), r"ARGS .* src/a\.test\.tsx src/b\.test\.tsx$")
        self.assertIn("filtro: src/a.test.tsx src/b.test.tsx  args: ", self.estado("filt-frontend"))

    def test_build_frontend_continua_recusado(self):
        p = self.roda("suite.sh", str(self.wt), str(self.saida), "build-frontend")
        self.assertEqual(p.returncode, 2)
        self.assertIn("passo desconhecido: build-frontend", p.stderr)

    def test_sem_o_reporter_roda_como_antes(self):
        p = self.roda("suite.sh", str(self.wt), str(self.saida), "frontend")
        self.assertEqual(p.returncode, 0, p.stderr)
        self.assertNotIn("slowestCasesReporter", (self.saida / "frontend.log").read_text())
        self.assertFalse((self.saida / "frontend-lentos.txt").exists())
        estado = self.estado("frontend")
        self.assertIn("lentos: sem o reporter neste worktree", estado)
        self.assertEqual(estado[-1], "APROVADA")


RODADA_FALSA = r'''#!/usr/bin/env python3
import os, sys
from pathlib import Path
out = Path(sys.argv[2]); out.mkdir(parents=True, exist_ok=True)
codigo = int(os.environ["FALSO_CODIGO"])
linha = {11: "scripts NÃO LARGOU: VM não respondeu: podman ps -a (retrato antes) (prazo: 30 s estourado)",
         12: "scripts fim: LIMITE ESTOURADO (600 s; CPU mín. 100, mediana 100)"}[codigo]
(out / "runner.log").write_text(f"10:00:00 {linha}\n")
sys.exit(codigo)
'''


class SerieParada(Temp):
    """O serie.py copiado ao lado de um rodada.sh falso: ele usa sempre o rodada.sh vizinho."""

    def serie(self, codigo: int) -> tuple[subprocess.CompletedProcess, str]:
        med = self.tmp / "med"
        med.mkdir()
        shutil.copy2(MED / "serie.py", med / "serie.py")
        (med / "rodada.sh").write_text(RODADA_FALSA)
        (med / "rodada.sh").chmod(0o755)
        wt = self.tmp / "wt"
        wt.mkdir()
        (wt / "a.txt").write_text("a\n")
        for c in (["init", "-q"], ["add", "a.txt"], ["-c", "user.name=t", "-c", "user.email=t@t.invalid", "commit",
                                                      "-q", "-m", "a"]):
            subprocess.run(["git", "-C", str(wt), *c], check=True)
        saida = self.tmp / "saida"
        p = subprocess.run([sys.executable, "-B", str(med / "serie.py"), "--baseline", str(wt), "--base", "HEAD",
                            "--suites", "scripts", "--saida", str(saida), "--cpu-min", "100", "--minimo", "1",
                            "--so-baseline"], env=dict(self.env, FALSO_CODIGO=str(codigo)), capture_output=True,
                           text=True, timeout=PRAZO_DO_TESTE)
        return p, (saida / "serie.log").read_text()

    def test_serie_para_com_11(self):
        p, log = self.serie(11)
        self.assertEqual(p.returncode, 11, p.stderr)
        self.assertIn("PARADA b1: VM não respondeu (scripts NÃO LARGOU: VM não respondeu: podman ps -a (retrato "
                      "antes) (prazo: 30 s estourado))", log)
        self.assertFalse((self.tmp / "saida" / "rodadas.jsonl").exists(), "a rodada não conta")

    def test_serie_para_com_12(self):
        p, log = self.serie(12)
        self.assertEqual(p.returncode, 12, p.stderr)
        self.assertIn("PARADA b1: suíte estourou o limite (scripts fim: LIMITE ESTOURADO", log)


if __name__ == "__main__":
    unittest.main()

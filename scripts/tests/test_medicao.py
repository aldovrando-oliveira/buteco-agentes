"""Testes dos roteiros de scripts/medicao/ (change roteiros-de-medicao, #383, design D8).

Sem contêiner, sem build e sem rede: .trx, JUnit, saídas do unittest, estados e árvores git de exemplo, e um executor
falso no lugar do rodada.sh. Cada teste que chama um roteiro define XDG_CACHE_HOME num diretório temporário, para nunca
disputar o lock real, inclusive quando esta suíte roda pelo próprio suite.sh.

Os exemplos de caso ignorado são montados por concatenação, para este arquivo não aparecer no levantamento da #381.
"""

from __future__ import annotations

import fcntl
import hashlib
import importlib.util
import os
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
    sys.exit(0)
defeito = "DEFEITO" in (wt / "alvo.txt").read_text()
cen = os.environ["CENARIO"]
if cen == "interromper" and defeito:
    os.kill(os.getppid(), signal.SIGINT)
    time.sleep(5)
    sys.exit(1)
nomeado, outro = "Ns.Classe.CasoNomeado", "Ns.Classe.Outro"
if cen == "normal":
    rs = [(nomeado, "Failed" if defeito else "Passed"), (outro, "Passed")]
elif cen == "outro":
    rs = [(nomeado, "Passed"), (outro, "Failed" if defeito else "Passed")]
elif cen == "ausente":
    rs = [(outro, "Failed" if defeito else "Passed")]
else:  # vazia
    rs = []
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

    def guarda(self, cenario: str, linha: int = 2) -> subprocess.CompletedProcess:
        tabela = self.tmp / "tabela.json"
        tabela.write_text('{"d1": {"suite": "inbox", "filtro": "FullyQualifiedName~.Classe.", "arquivo": "alvo.txt", '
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


if __name__ == "__main__":
    unittest.main()

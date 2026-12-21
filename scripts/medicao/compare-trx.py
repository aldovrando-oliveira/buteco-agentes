#!/usr/bin/env python3
# Versionado na change roteiros-de-medicao (#383), vindo do compare-trx.py do cache, sem mudança de comportamento.
# uso: compare-trx.py <baseline> <fechamento>   (dois .trx, ou dois JUnit do Vitest)
# Compara por nome de teste (testName do UnitTestResult, que inclui os argumentos de Theory),
# como multiconjunto: o xUnit trunca argumento longo com "···", e dois casos podem ter o mesmo
# nome. GUID gerado no próprio teste (inteiro ou truncado) vira <guid>, e a troca é contada.
# O JUnit do Vitest (change frontend-casos-lentos, #399) é lido com o nome "<arquivo> > <caso>", como no contagem.py,
# e o resultado no vocabulário do .trx: Passed, Failed (failure ou error) e NotExecuted (skipped). O formato sai da raiz
# do XML; os dois arquivos têm de ser do mesmo formato (saída 2, se não forem).
import re, sys, xml.etree.ElementTree as ET
from collections import Counter
NS = {'t': 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
GUID = re.compile(r'[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f-]{1,14}(?=["·])')
def formato(root):
    return 'junit' if root.tag in ('testsuites', 'testsuite') else 'trx'
def junit(root):
    saida = []
    for c in root.iter('testcase'):
        o = ('NotExecuted' if c.find('skipped') is not None
             else 'Failed' if c.find('failure') is not None or c.find('error') is not None else 'Passed')
        saida.append((f"{c.get('classname', '')} > {c.get('name', '')}", o))
    return saida
def load(path):
    root = ET.parse(path).getroot()
    if formato(root) == 'junit':
        raw = junit(root)
    else:
        raw = [(r.get('testName'), r.get('outcome')) for r in root.iterfind('.//t:UnitTestResult', NS)]
    norm = Counter((GUID.sub('<guid>', n), o) for n, o in raw)
    return formato(root), raw, norm, sum(1 for n, _ in raw if GUID.search(n))
(bfmt, braw, b, bg), (ffmt, fraw, f, fg) = load(sys.argv[1]), load(sys.argv[2])
if bfmt != ffmt:
    print(f"formatos diferentes: a baseline é {bfmt} e o fechamento é {ffmt}", file=sys.stderr)
    sys.exit(2)
print(f"baseline: {len(braw)} resultados {dict(Counter(o for _, o in braw))}; {bg} com GUID normalizado")
print(f"fechamento: {len(fraw)} resultados {dict(Counter(o for _, o in fraw))}; {fg} com GUID normalizado")
gone = b - f
print(f"de antes sem par (nome, resultado) no fechamento: {sum(gone.values())}")
for (n, o), c in sorted(gone.items()): print(f"  - {n} [{o}] x{c}")
new = f - b
print(f"novos: {sum(new.values())} {dict(Counter(o for (n, o), c in new.items() for _ in range(c)))}")
for (n, o), c in sorted(new.items()):
    if o != 'Passed': print(f"  ! novo não aprovado: {n} [{o}]")

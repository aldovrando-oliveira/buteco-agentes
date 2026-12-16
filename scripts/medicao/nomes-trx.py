#!/usr/bin/env python3
# Versionado na change roteiros-de-medicao (#383), vindo do nomes-trx.py do cache, sem mudança de comportamento.
# uso: nomes-trx.py <dir-da-rodada>  -> grava <dir>/nomes.txt (suíte \t resultado \t nome), uma linha por resultado.
# GUID gerado no próprio teste (inteiro ou truncado pelo xUnit com "···") vira <guid> (#214), para casar entre rodadas.
import re, sys, pathlib, xml.etree.ElementTree as ET
NS = {'t': 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
GUID = re.compile(r'[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f-]{1,14}(?=["·])')
d = pathlib.Path(sys.argv[1]); rows = []; ng = 0
for trx in sorted(d.glob('*.trx')):
    for r in ET.parse(trx).getroot().iterfind('.//t:UnitTestResult', NS):
        n = r.get('testName'); ng += bool(GUID.search(n))
        rows.append(f"{trx.stem}\t{r.get('outcome')}\t{GUID.sub('<guid>', n)}")
rows.sort(); (d / 'nomes.txt').write_text('\n'.join(rows) + '\n')
print(f"{len(rows)} resultados em {d/'nomes.txt'}; {ng} com GUID normalizado")

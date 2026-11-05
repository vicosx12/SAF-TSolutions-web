"""Exports desktop VAT reference tables (dbf/safttva, dbf/TipTva) from Surse_pentru_AI/SAF-TSolutions.zip
to JSON embedded in SAFTValidator.Application. Run from the repository root."""
import json, os, sys, tempfile, zipfile
sys.path.insert(0, os.path.dirname(__file__))
from dbf_reader import read

src = 'Surse_pentru_AI/SAF-TSolutions.zip'
out = 'src/SAFTValidator.Application/Declarations/Reference'
with tempfile.TemporaryDirectory() as tmp, zipfile.ZipFile(src) as z:
    for n in ['dbf/safttva.DBF', 'dbf/safttva.FPT', 'dbf/TipTva.DBF', 'dbf/TipTva.FPT']:
        z.extract(n, tmp)
    saft = read(f'{tmp}/dbf/safttva.DBF', f'{tmp}/dbf/safttva.FPT')
    tip = read(f'{tmp}/dbf/TipTva.DBF', f'{tmp}/dbf/TipTva.FPT')
saft_rows = [{'TaxCode': r['TAXCODE'], 'TTva': r['TTVA'], 'TIncasare': r['TINCASARE'], 'TInversa': r['TINVERSA'], 'Servicii': r['SERVICII'], 'PTva': r['PTVA'],
              'Denumire': r['DENUMIRE']} for r in saft]
tip_rows = [{'XId': r['XID'], 'XIdP': r['XIDP'], 'Grupa': r['GRUPA'], 'Denumire': r['DENUMIRE'],
             'HasFormula': bool(r['FORMULA'].strip()), 'DeLa': r['DELA'], 'PanaLa': r['PANALA']} for r in tip]
for name, rows in [('safttva.json', saft_rows), ('tiptva.json', tip_rows)]:
    with open(f'{out}/{name}', 'w', encoding='utf-8') as f:
        json.dump(rows, f, ensure_ascii=False, indent=0)
print(len(saft_rows), len(tip_rows))

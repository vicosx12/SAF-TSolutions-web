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
saft_rows = [{'TaxCode': r['TAXCODE'], 'TTva': r['TTVA'], 'TIncasare': r['TINCASARE'], 'TInversa': r['TINVERSA'], 'Servicii': r['SERVICII'], 'TvaNeEx': r['TVANEEX'], 'Denumire2': r['DENUMIRE2'][:240], 'PTva': r['PTVA'],
              'Denumire': r['DENUMIRE']} for r in saft]
tip_rows = [{'XId': r['XID'], 'XIdP': r['XIDP'], 'Grupa': r['GRUPA'], 'Denumire': r['DENUMIRE'],
             'HasFormula': bool(r['FORMULA'].strip()), 'DeLa': r['DELA'], 'PanaLa': r['PANALA']} for r in tip]
for name, rows in [('safttva.json', saft_rows), ('tiptva.json', tip_rows)]:
    with open(f'{out}/{name}', 'w', encoding='utf-8') as f:
        json.dump(rows, f, ensure_ascii=False, indent=0)
print(len(saft_rows), len(tip_rows))

# Chart of accounts used by saft_import_calcule.prg (AccountType, AccountDescription, eSintetic/eAnalitic).
with tempfile.TemporaryDirectory() as tmp, zipfile.ZipFile(src) as z:
    z.extract('dbf/PlanCont.DBF', tmp)
    plan = read(f'{tmp}/dbf/PlanCont.DBF')
plan_rows = [{'Cont': r['CONT'].strip(), 'Csa': int(r['CSA']), 'Apb': int(r['APB']), 'Implicit': r['IMPLICIT'],
              'Scua': r['SCUA'], 'Denumire': r['DENUMIRE'].strip()} for r in plan]
with open(f'{out}/plancont.json', 'w', encoding='utf-8') as f:
    json.dump(plan_rows, f, ensure_ascii=False, indent=0)
print(len(plan_rows))

# SaftTT / SaftWHT: TaxTable descriptions (saft_import_calcule.prg 552-555). Description is C(240) on the desktop.
with tempfile.TemporaryDirectory() as tmp, zipfile.ZipFile(src) as z:
    for n in ['dbf/safttt.DBF', 'dbf/safttt.FPT', 'dbf/saftwht.DBF', 'dbf/saftwht.FPT']:
        z.extract(n, tmp)
    tt = read(f'{tmp}/dbf/safttt.DBF', f'{tmp}/dbf/safttt.FPT')
    wht = read(f'{tmp}/dbf/saftwht.DBF', f'{tmp}/dbf/saftwht.FPT')
with open(f'{out}/safttt.json', 'w', encoding='utf-8') as f:
    json.dump([{'TaxType': r['TAXTYPE'].strip(), 'Denumire2': r['DENUMIRE2'][:240], 'Denumire': r['DENUMIRE'].strip()} for r in tt], f, ensure_ascii=False, indent=0)
with open(f'{out}/saftwht.json', 'w', encoding='utf-8') as f:
    json.dump([{'TaxCode': r['TAXCODE'].strip(), 'Denumire2': r['DENUMIRE2'][:240], 'Procent': r['PROCENT'], 'Denumire': r['DENUMIRE'].strip()} for r in wht], f, ensure_ascii=False, indent=0)
print(len(tt), len(wht))

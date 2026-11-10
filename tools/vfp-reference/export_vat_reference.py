"""Exports desktop reference tables (safttva, TipTva, PlanCont, SaftTT, SaftWHT) to JSON embedded in SAFTValidator.Application.
Run from the repository root. Default source: Surse_pentru_AI/SAF-TSolutions.zip (dbf/ from 2023).
To use the current tables of a desktop installation: python3 tools/vfp-reference/export_vat_reference.py C:/SAF-TSolutions/dbf"""
import glob, json, os, shutil, sys, tempfile, zipfile
sys.path.insert(0, os.path.dirname(__file__))
from dbf_reader import read

src = 'Surse_pentru_AI/SAF-TSolutions.zip'
dbf_dir = sys.argv[1] if len(sys.argv) > 1 else None
out = 'src/SAFTValidator.Application/Declarations/Reference'


def extract(names, tmp):
    # Files keep the dbf/<name> layout used by the readers below; names are matched case-insensitively.
    os.makedirs(f'{tmp}/dbf', exist_ok=True)
    if dbf_dir:
        files = {os.path.basename(f).lower(): f for f in glob.glob(os.path.join(dbf_dir, '*'))}
        for n in names:
            # Tables without memo fields ship without an FPT.
            if n.lower().endswith('.fpt') and os.path.basename(n).lower() not in files: continue
            shutil.copy(files[os.path.basename(n).lower()], f'{tmp}/{n}')
    else:
        with zipfile.ZipFile(src) as z:
            for n in names:
                z.extract(n, tmp)
with tempfile.TemporaryDirectory() as tmp:
    extract(['dbf/safttva.DBF', 'dbf/safttva.FPT', 'dbf/TipTva.DBF', 'dbf/TipTva.FPT'], tmp)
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
with tempfile.TemporaryDirectory() as tmp:
    extract(['dbf/PlanCont.DBF'], tmp)
    plan = read(f'{tmp}/dbf/PlanCont.DBF')
plan_rows = [{'Cont': r['CONT'].strip(), 'Csa': int(r['CSA']), 'Apb': int(r['APB']), 'Implicit': r['IMPLICIT'],
              'Scua': r['SCUA'], 'Denumire': r['DENUMIRE'].strip()} for r in plan]
with open(f'{out}/plancont.json', 'w', encoding='utf-8') as f:
    json.dump(plan_rows, f, ensure_ascii=False, indent=0)
print(len(plan_rows))

# SaftTT / SaftWHT: TaxTable descriptions (saft_import_calcule.prg 552-555). Description is C(240) on the desktop.
with tempfile.TemporaryDirectory() as tmp:
    extract(['dbf/safttt.DBF', 'dbf/safttt.FPT', 'dbf/saftwht.DBF', 'dbf/saftwht.FPT'], tmp)
    tt = read(f'{tmp}/dbf/safttt.DBF', f'{tmp}/dbf/safttt.FPT' if os.path.exists(f'{tmp}/dbf/safttt.FPT') else None)
    wht = read(f'{tmp}/dbf/saftwht.DBF', f'{tmp}/dbf/saftwht.FPT')
with open(f'{out}/safttt.json', 'w', encoding='utf-8') as f:
    json.dump([{'TaxType': r['TAXTYPE'].strip(), 'Denumire2': (r['DENUMIRE2'] or r['DENUMIRE'])[:240], 'Denumire': r['DENUMIRE'].strip()} for r in tt], f, ensure_ascii=False, indent=0)
with open(f'{out}/saftwht.json', 'w', encoding='utf-8') as f:
    json.dump([{'TaxCode': r['TAXCODE'].strip(), 'Denumire2': r['DENUMIRE2'][:240], 'Procent': r['PROCENT'], 'Denumire': r['DENUMIRE'].strip(), 'TaxType': r['TAXTYPE'].strip()} for r in wht], f, ensure_ascii=False, indent=0)
print(len(tt), len(wht))

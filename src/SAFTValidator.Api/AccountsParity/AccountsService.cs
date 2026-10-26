using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using FirebirdSql.Data.FirebirdClient;
namespace SAFTValidator.Api.AccountsParity;

public sealed class AccountsService(IConfiguration config)
{
    public async Task<AccountsResult> ReadAsync(Guid runId, AccountsFilter filter, CancellationToken ct)
    {
        if (filter.Classes is not (0 or 7 or 8)) throw new ArgumentException("Clase: 0, 7 sau 8.");
        if (filter.OnlyExtras) throw new InvalidOperationException("NumaiPlusuri indisponibil pana la portarea NCD/NCC.");
        string cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION") ?? config.GetConnectionString("Default")
            ?? config.GetConnectionString("Firebird") ?? throw new InvalidOperationException("Lipseste conexiunea Firebird.");
        await using var c=new FbConnection(cs); await c.OpenAsync(ct);
        await using var tx=await c.BeginTransactionAsync(IsolationLevel.Snapshot,ct);
        string filename,sha,status;
        await using(var cmd=new FbCommand("SELECT FILE_NAME,FILE_SHA256,STATUS FROM D406_IMPORT WHERE RUN_ID=@run",c,(FbTransaction)tx)) {
            cmd.Parameters.Add("@run",FbDbType.Char,36).Value=runId.ToString("D");
            await using var reader=await cmd.ExecuteReaderAsync(ct);
            if(!await reader.ReadAsync(ct)) throw new KeyNotFoundException("Import inexistent.");
            filename=reader.GetString(0).Trim();sha=reader.GetString(1).Trim();status=reader.GetString(2).Trim();
        }
        if(!string.Equals(status,"Completed",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Importul nu este Completed; nu se afiseaza rezultate partiale.");
        // The source XML supplies relations not yet represented consistently by all raw schema revisions.
        string root=config["D406:AccountsXmlRoot"] ?? Environment.GetEnvironmentVariable("D406_ACCOUNTS_XML_ROOT")
            ?? throw new InvalidOperationException("Configureaza D406_ACCOUNTS_XML_ROOT cu directorul XML original.");
        string name=filename.Replace('\\','/').Split('/').Last();
        if(name is "" or "." or "..") throw new InvalidOperationException("Nume XML invalid.");
        string path=Path.Combine(root,name);
        byte[] bytes=await File.ReadAllBytesAsync(path,ct);
        if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(sha,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("SHA256 XML diferit de import. Calculul este blocat.");
        using var stream=new MemoryStream(bytes);
        using var xmlReader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null });
        var doc=XDocument.Load(xmlReader);var ns=doc.Root!.Name.Namespace;
        string Text(XElement e,string n)=>e.Element(ns+n)?.Value.Trim(' ') ?? "";
        decimal Number(XElement e,string n)=>e.Element(ns+n) is { } v ? decimal.Parse(v.Value,CultureInfo.InvariantCulture) : 0m;
        var master=doc.Root.Element(ns+"MasterFiles");
        var rows=(master?.Element(ns+"GeneralLedgerAccounts")?.Elements(ns+"Account") ?? [])
            .Select((a,i)=> {
                var r=new AccountView { Key="raw:"+(i+1).ToString(CultureInfo.InvariantCulture),NID=DesktopAccountRules.DomSiblingNid(a),AccountID=Text(a,"AccountID"),
                    StandardID=Text(a,"StandardAccountID"),AccountDescription=Text(a,"AccountDescription"),
                    AccountType=Text(a,"AccountType"),AccountCreationDate=Text(a,"AccountCreationDate") };
                r.Amounts["SID"]=Number(a,"OpeningDebitBalance");r.Amounts["SIC"]=Number(a,"OpeningCreditBalance");
                r.Amounts["SFD"]=Number(a,"ClosingDebitBalance");r.Amounts["SFC"]=Number(a,"ClosingCreditBalance");return r;
            }).ToList();
        int rawCount=rows.Count;
        // Compare multisets, not distinct AccountID: duplicates are legitimate raw records.
        string Signature(string id,string standard,string description,string type,decimal sid,decimal sic,decimal sfd,decimal sfc)
            => System.Text.Json.JsonSerializer.Serialize(new[]{id,standard,description,type,sid.ToString("0.00",CultureInfo.InvariantCulture),sic.ToString("0.00",CultureInfo.InvariantCulture),sfd.ToString("0.00",CultureInfo.InvariantCulture),sfc.ToString("0.00",CultureInfo.InvariantCulture)});
        var expected=rows.Select(r=>Signature(r.AccountID,r.StandardID,r.AccountDescription,r.AccountType,
            r.Amounts["SID"]!.Value,r.Amounts["SIC"]!.Value,r.Amounts["SFD"]!.Value,r.Amounts["SFC"]!.Value)).Order(StringComparer.Ordinal).ToArray();
        var actual=new List<string>();
        await using(var cmd=new FbCommand("SELECT ACCOUNT_ID,STANDARD_ACCOUNT_ID,DESCRIPTION,ACCOUNT_TYPE,OPENING_DEBIT,OPENING_CREDIT,CLOSING_DEBIT,CLOSING_CREDIT FROM D406_ACCOUNT WHERE RUN_ID=@run",c,(FbTransaction)tx)) {
            cmd.Parameters.Add("@run",FbDbType.Char,36).Value=runId.ToString("D");
            await using var reader=await cmd.ExecuteReaderAsync(ct);
            while(await reader.ReadAsync(ct)) {
                string S(int i)=>reader.IsDBNull(i)?"":reader.GetString(i).Trim(' ');
                actual.Add(Signature(S(0),S(1),S(2),S(3),reader.GetDecimal(4),reader.GetDecimal(5),reader.GetDecimal(6),reader.GetDecimal(7)));
            }
        }
        if(!expected.SequenceEqual(actual.Order(StringComparer.Ordinal)))
            throw new InvalidOperationException("Conturile raw nu corespund XML-ului: inclusiv duplicate, solduri, tip si descriere.");
        await tx.CommitAsync(ct);
        var movement=new Dictionary<string,decimal[]>(StringComparer.Ordinal);
        decimal[] M(string id) {if(!movement.TryGetValue(id,out var m)) movement[id]=m=new decimal[6];return m;}
        foreach(var line in doc.Root.Element(ns+"GeneralLedgerEntries")?.Descendants(ns+"TransactionLine") ?? []) {
            ct.ThrowIfCancellationRequested();var m=M(Text(line,"AccountID"));
            // Desktop prelucrare overwrites debit with credit if both elements exist.
            if(line.Element(ns+"CreditAmount") is { } cr) m[1]+=Number(cr,"Amount");
            else if(line.Element(ns+"DebitAmount") is { } dr) m[0]+=Number(dr,"Amount");
        }
        var sources=doc.Root.Element(ns+"SourceDocuments");
        foreach(var side in new[]{"PurchaseInvoices","SalesInvoices"})
        foreach(var invoice in sources?.Element(ns+side)?.Elements(ns+"Invoice") ?? []) {
            var m=M(Text(invoice,"AccountID"));
            foreach(var line in invoice.Elements(ns+"InvoiceLine")) {
                decimal amount=line.Element(ns+"InvoiceLineAmount") is { } la ? Number(la,"Amount") : 0m;
                decimal tax=line.Elements(ns+"TaxInformation").Sum(t=>t.Elements(ns+"TaxAmount").Sum(taxAmount=>Number(taxAmount,"Amount")));
                string dc=Text(line,"DebitCreditIndicator");if(dc=="C")m[2]+=amount+tax;if(dc=="D")m[3]+=amount+tax;
            }
        }
        foreach(var payment in sources?.Element(ns+"Payments")?.Elements(ns+"Payment") ?? [])
        foreach(var line in payment.Elements(ns+"PaymentLine")) {
            var m=M(Text(line,"AccountID"));decimal amount=line.Element(ns+"PaymentLineAmount") is { } a ? Number(a,"Amount") : 0m;
            string dc=Text(line,"DebitCreditIndicator");if(dc=="C")m[4]+=amount;if(dc=="D")m[5]+=amount;
        }
        var known=rows.Select(r=>r.AccountID).ToHashSet(StringComparer.Ordinal);
        foreach(var id in movement.Keys.Where(id=>!known.Contains(id))) rows.Add(new AccountView {
            Key="missing:"+id,AccountID=id,LipsaCont=true,Origin="derived:MissingAccount",NID=0,AccountCreationDate="" });
        var all=AccountsCalculator.Calculate(rows,movement.Select(x=>new AccountMovement(x.Key,x.Value[0],x.Value[1],x.Value[2],x.Value[3],x.Value[4],x.Value[5])).ToArray(),filter.TotalSynthetic);
        var explanationContext=DesktopAccountRules.PartialContext(doc, all);
        foreach(var row in all) DesktopAccountRules.ApplyExplanation(row, explanationContext);
        var visible=all.Where(r=>AccountsCalculator.Matches(r,filter)).ToArray();
        var footer=AccountsCalculator.Sum(visible.Where(r=>!filter.TotalSynthetic || r.eSintetic));
        var summary=AccountsCalculator.Sum(all.Where(r=>(!filter.TotalSynthetic || r.eSintetic) &&
            (filter.Classes==0 || (filter.Classes==7 ? StringComparer.Ordinal.Compare(r.AccountID,"8")<0 : StringComparer.Ordinal.Compare(r.AccountID,"8")>=0))));
        // Unknown columns stay unknown even for an empty result.
        footer["NCD"]=null;footer["NCC"]=null;summary["NCD"]=null;summary["NCC"]=null;
        return new(runId,sha,PlanContData.SourceSha256,filter,rawCount,visible,footer,summary,
            all.Count(r=>r.Explicatie.Length>0),false,[
                "NCD/NCC: sursa de populare neconfirmata; NumaiPlusuri blocat.",
                "Explicatie: reguli ordonate implementate; contextul partenerilor este partial, iar #Dubluri cu cursor VFP implicit ramane necertificat.",
                "NID reconstruit pentru profilul parser DOM VFP (pozitia elementului intre frati); profilul SAX necesita comparatie runtime.",
                "Colatie/index SEEK si REPLACE secvential: necesita comparatie runtime VFP.",
                "Rulajele sunt calculate din XML-ul original verificat SHA256, nu din tabelele raw de linii.",
                "Acceptanta 1:1 nu este semnata; nu exista export runtime desktop in acest pachet." ]);
    }
}

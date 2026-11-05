using SAFTValidator.Domain.D406;
namespace SAFTValidator.Application.D406;
public sealed record D406ImportProgress(Guid RunId,string Status,string Stage,long ProcessedRecords,D406ImportCounts? Counts,string? Error,DateTime UpdatedAtUtc);
public interface ID406ProgressStore { D406ImportProgress Start(Guid runId); bool TryStart(Guid runId, out D406ImportProgress progress); void Report(Guid runId,string stage,long processed,D406ImportCounts? counts=null); void Complete(Guid runId,D406ImportCounts counts); void Fail(Guid runId,string error); bool TryGet(Guid runId,out D406ImportProgress progress); }
public sealed class InMemoryD406ProgressStore:ID406ProgressStore
{
 readonly System.Collections.Concurrent.ConcurrentDictionary<Guid,D406ImportProgress> items=new();
 public D406ImportProgress Start(Guid id)=>items[id]=new(id,"Running","Accepted",0,null,null,DateTime.UtcNow);
 public bool TryStart(Guid id,out D406ImportProgress progress){var value=new D406ImportProgress(id,"Running","Accepted",0,null,null,DateTime.UtcNow);var added=items.TryAdd(id,value);progress=added?value:items[id];return added;}
 public void Report(Guid id,string stage,long processed,D406ImportCounts? counts=null)=>items.AddOrUpdate(id,_=>new(id,"Running",stage,processed,counts,null,DateTime.UtcNow),(_,x)=>x with{Stage=stage,ProcessedRecords=processed,Counts=counts,UpdatedAtUtc=DateTime.UtcNow});
 public void Complete(Guid id,D406ImportCounts counts)=>items[id]=new(id,"Completed","Completed",Total(counts),counts,null,DateTime.UtcNow);
 public void Fail(Guid id,string error)=>items[id]=new(id,"Failed","Failed",items.TryGetValue(id,out var x)?x.ProcessedRecords:0,items.TryGetValue(id,out x)?x.Counts:null,error,DateTime.UtcNow);
 public bool TryGet(Guid id,out D406ImportProgress progress)=>items.TryGetValue(id,out progress!);
 static long Total(D406ImportCounts x)=>x.Accounts+x.Customers+x.Suppliers+x.TaxCodes+x.Uoms+x.Products+x.Transactions+x.TransactionLines+x.SalesInvoices+x.PurchaseInvoices+x.InvoiceLines+x.Payments+x.PaymentLines;
}

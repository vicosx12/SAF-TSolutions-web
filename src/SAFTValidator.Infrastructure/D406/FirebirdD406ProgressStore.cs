using FirebirdSql.Data.FirebirdClient;
using SAFTValidator.Application.D406;
using SAFTValidator.Domain.D406;
namespace SAFTValidator.Infrastructure.D406;

public sealed class FirebirdD406ProgressStore(string connectionString) : ID406ProgressStore
{
    public D406ImportProgress Start(Guid runId)
    {
        var value = new D406ImportProgress(runId,"Running","Accepted",0,null,null,DateTime.UtcNow);
        Update(value);
        return value;
    }
    public void Report(Guid runId,string stage,long processed,D406ImportCounts? counts=null) =>
        Update(new(runId,"Running",stage,processed,counts,null,DateTime.UtcNow));
    public void Complete(Guid runId,D406ImportCounts counts) =>
        Update(new(runId,"Completed","Completed",Total(counts),counts,null,DateTime.UtcNow));
    public void Fail(Guid runId,string error)
    {
        TryGet(runId,out var current);
        Update(new(runId,"Failed","Failed",current?.ProcessedRecords??0,current?.Counts,error,DateTime.UtcNow));
    }
    public bool TryGet(Guid runId,out D406ImportProgress progress)
    {
        using var connection=new FbConnection(connectionString);connection.Open();
        using var command=new FbCommand(SelectSql+" WHERE RUN_ID=@run",connection);
        command.Parameters.AddWithValue("@run",runId);
        using var reader=command.ExecuteReader();
        if(!reader.Read()){progress=null!;return false;}
        progress=Read(runId,reader);return true;
    }
    private void Update(D406ImportProgress value)
    {
        using var connection=new FbConnection(connectionString);connection.Open();
        using var command=new FbCommand(@"UPDATE D406_IMPORT SET STATUS=@status,STAGE=@stage,PROCESSED_RECORDS=@processed,
ACCOUNTS_COUNT=@accounts,CUSTOMERS_COUNT=@customers,SUPPLIERS_COUNT=@suppliers,TAX_CODES_COUNT=@taxCodes,
UOMS_COUNT=@uoms,PRODUCTS_COUNT=@products,TRANSACTIONS_COUNT=@transactions,TRANSACTION_LINES_COUNT=@transactionLines,
SALES_INVOICES_COUNT=@salesInvoices,PURCHASE_INVOICES_COUNT=@purchaseInvoices,INVOICE_LINES_COUNT=@invoiceLines,
PAYMENTS_COUNT=@payments,PAYMENT_LINES_COUNT=@paymentLines,ERROR_TEXT=@error,
COMPLETED_AT=CASE WHEN @terminal=1 THEN CURRENT_TIMESTAMP ELSE NULL END WHERE RUN_ID=@run",connection);
        var x=value.Counts;
        command.Parameters.AddWithValue("@status",value.Status);command.Parameters.AddWithValue("@stage",value.Stage);
        command.Parameters.AddWithValue("@processed",value.ProcessedRecords);command.Parameters.AddWithValue("@accounts",x?.Accounts??0);
        command.Parameters.AddWithValue("@customers",x?.Customers??0);command.Parameters.AddWithValue("@suppliers",x?.Suppliers??0);
        command.Parameters.AddWithValue("@taxCodes",x?.TaxCodes??0);command.Parameters.AddWithValue("@uoms",x?.Uoms??0);
        command.Parameters.AddWithValue("@products",x?.Products??0);command.Parameters.AddWithValue("@transactions",x?.Transactions??0);
        command.Parameters.AddWithValue("@transactionLines",x?.TransactionLines??0);command.Parameters.AddWithValue("@salesInvoices",x?.SalesInvoices??0);
        command.Parameters.AddWithValue("@purchaseInvoices",x?.PurchaseInvoices??0);command.Parameters.AddWithValue("@invoiceLines",x?.InvoiceLines??0);
        command.Parameters.AddWithValue("@payments",x?.Payments??0);command.Parameters.AddWithValue("@paymentLines",x?.PaymentLines??0);
        command.Parameters.AddWithValue("@error",(object?)value.Error??DBNull.Value);
        command.Parameters.AddWithValue("@terminal",value.Status is "Completed" or "Failed"?1:0);command.Parameters.AddWithValue("@run",value.RunId);
        if(command.ExecuteNonQuery()!=1)throw new InvalidOperationException($"D406 progress row not found: {value.RunId}");
    }
    private const string SelectSql=@"SELECT STATUS,STAGE,PROCESSED_RECORDS,ACCOUNTS_COUNT,CUSTOMERS_COUNT,SUPPLIERS_COUNT,
TAX_CODES_COUNT,UOMS_COUNT,PRODUCTS_COUNT,TRANSACTIONS_COUNT,TRANSACTION_LINES_COUNT,SALES_INVOICES_COUNT,
PURCHASE_INVOICES_COUNT,INVOICE_LINES_COUNT,PAYMENTS_COUNT,PAYMENT_LINES_COUNT,ERROR_TEXT,COALESCE(COMPLETED_AT,STARTED_AT) FROM D406_IMPORT";
    private static D406ImportProgress Read(Guid runId,FbDataReader r) => new(runId,r.GetString(0).Trim(),r.GetString(1).Trim(),r.GetInt64(2),
        new(r.GetInt32(3),r.GetInt32(4),r.GetInt32(5),r.GetInt32(6),r.GetInt32(7),r.GetInt32(8),r.GetInt32(9),r.GetInt32(10),r.GetInt32(11),r.GetInt32(12),r.GetInt32(13),r.GetInt32(14),r.GetInt32(15)),
        r.IsDBNull(16)?null:r.GetString(16),r.GetDateTime(17));
    private static long Total(D406ImportCounts x)=>x.Accounts+x.Customers+x.Suppliers+x.TaxCodes+x.Uoms+x.Products+x.Transactions+x.TransactionLines+x.SalesInvoices+x.PurchaseInvoices+x.InvoiceLines+x.Payments+x.PaymentLines;
}
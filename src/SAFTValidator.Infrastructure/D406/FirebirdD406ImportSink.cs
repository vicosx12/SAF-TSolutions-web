using System.Data;using FirebirdSql.Data.FirebirdClient;using SAFTValidator.Application.D406;using SAFTValidator.Domain.D406;
namespace SAFTValidator.Infrastructure.D406;
public sealed class FirebirdD406ImportSink(string connectionString,ID406ProgressStore progress,int batchSize=500):ID406ImportSink,IAsyncDisposable
{
 FbConnection? connection;FbTransaction? transaction;Guid activeRun;long processed;readonly List<(string Sql,object?[] Values)> pending=[];
 static readonly string[] Names=["@p0","@p1","@p2","@p3","@p4","@p5","@p6","@p7","@p8","@p9","@p10","@p11","@p12","@p13","@p14","@p15","@p16","@p17","@p18"];
 public async ValueTask BeginAsync(Guid runId,D406Header h,CancellationToken ct){activeRun=runId;connection=new FbConnection(connectionString);await connection.OpenAsync(ct);await D406SchemaInstaller.EnsureMasterRecordTableAsync(connection,ct);await D406SchemaInstaller.EnsureGleColumnsAsync(connection,ct);transaction=await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);await Exec("INSERT INTO D406_HEADER (RUN_ID,AUDIT_VERSION,COUNTRY,REGION,CREATED_DATE,SOFTWARE_ID,SOFTWARE_VERSION,REGISTRATION_NO,CURRENCY_CODE,PERIOD_START,PERIOD_START_YEAR,PERIOD_END,PERIOD_END_YEAR,SEGMENT_INDEX,TOTAL_SEGMENTS,TAX_ACCOUNTING_BASIS) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15)",ct,runId,h.AuditFileVersion,h.Country,h.Region,h.CreatedDate,h.SoftwareId,h.SoftwareVersion,h.RegistrationNumber,h.Currency,h.PeriodStart,h.PeriodStartYear,h.PeriodEnd,h.PeriodEndYear,h.SegmentIndex,h.TotalSegments,h.TaxAccountingBasis);progress.Report(runId,"Header",0);}
 public ValueTask WriteAccountAsync(Guid r,D406Account x,CancellationToken ct)=>Add("INSERT INTO D406_ACCOUNT (ID,RUN_ID,SOURCE_ORDINAL,ACCOUNT_ID,DESCRIPTION,STANDARD_ACCOUNT_ID,ACCOUNT_TYPE,OPENING_DEBIT,OPENING_CREDIT,CLOSING_DEBIT,CLOSING_CREDIT) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.AccountId,x.Description,x.StandardAccountId,x.AccountType,x.OpeningDebit,x.OpeningCredit,x.ClosingDebit,x.ClosingCredit);
 public ValueTask WritePartyAsync(Guid r,D406Party x,CancellationToken ct)=>Add("INSERT INTO D406_PARTY (ID,RUN_ID,SOURCE_ORDINAL,PARTY_KIND,PARTY_ID,ACCOUNT_ID,REGISTRATION_NO,NAME,OPENING_DEBIT,OPENING_CREDIT,CLOSING_DEBIT,CLOSING_CREDIT) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.Kind,x.PartyId,x.AccountId,x.RegistrationNumber,x.Name,x.OpeningDebit,x.OpeningCredit,x.ClosingDebit,x.ClosingCredit);
 public ValueTask WriteTaxCodeAsync(Guid r,D406TaxCode x,CancellationToken ct)=>Add("INSERT INTO D406_TAX_CODE (ID,RUN_ID,SOURCE_ORDINAL,TAX_TYPE,TAX_CODE,DESCRIPTION,PERCENTAGE,COUNTRY,STANDARD_TAX_CODE) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.TaxType,x.TaxCode,x.Description,x.Percentage,x.Country,x.StandardTaxCode);
 public ValueTask WriteUomAsync(Guid r,D406Uom x,CancellationToken ct)=>Add("INSERT INTO D406_UOM (ID,RUN_ID,SOURCE_ORDINAL,UOM_CODE,DESCRIPTION) VALUES (@p0,@p1,@p2,@p3,@p4)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.UnitOfMeasure,x.Description);
 public ValueTask WriteProductAsync(Guid r,D406Product x,CancellationToken ct)=>Add("INSERT INTO D406_PRODUCT (ID,RUN_ID,SOURCE_ORDINAL,PRODUCT_CODE,DESCRIPTION,COMMODITY_CODE,UOM_BASE,UOM_STANDARD,CONVERSION_FACTOR) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.ProductCode,x.Description,x.CommodityCode,x.UomBase,x.UomStandard,x.ConversionFactor);
 public ValueTask WriteTransactionAsync(Guid r,D406Transaction x,CancellationToken ct)=>Add("INSERT INTO D406_GL_TRANSACTION (ID,RUN_ID,SOURCE_ORDINAL,TRANSACTION_ID,PERIOD_NO,PERIOD_YEAR,TRANSACTION_DATE,DESCRIPTION,SYSTEM_ENTRY_DATE,GL_POSTING_DATE,CUSTOMER_ID,SUPPLIER_ID,JOURNAL_ID) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.TransactionId,x.Period,x.PeriodYear,x.TransactionDate,x.Description,x.SystemEntryDate,x.GlPostingDate,x.CustomerId,x.SupplierId,x.JournalId);
 public ValueTask WriteTransactionLineAsync(Guid r,D406TransactionLine x,CancellationToken ct)=>Add("INSERT INTO D406_GL_LINE (ID,RUN_ID,SOURCE_ORDINAL,TRANSACTION_SOURCE_ORDINAL,TRANSACTION_ID,RECORD_ID,ACCOUNT_ID,CUSTOMER_ID,SUPPLIER_ID,DESCRIPTION,DEBIT_AMOUNT,CREDIT_AMOUNT,CURRENCY_CODE,CURRENCY_AMOUNT,TAX_TYPE,TAX_CODE,TAX_BASE,TAX_AMOUNT,EXCHANGE_RATE) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,@p17,@p18)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.TransactionSourceOrdinal,x.TransactionId,x.RecordId,x.AccountId,x.CustomerId,x.SupplierId,x.Description,x.DebitAmount,x.CreditAmount,x.CurrencyCode,x.CurrencyAmount,x.TaxType,x.TaxCode,x.TaxBase,x.TaxAmount,x.ExchangeRate);
 public ValueTask WriteTransactionTaxInformationAsync(Guid r,D406TransactionTaxInformation x,CancellationToken ct)=>Add("INSERT INTO D406_GL_TAX_INFORMATION (ID,RUN_ID,SOURCE_ORDINAL,GL_LINE_SOURCE_ORDINAL,TAX_INFORMATION_ORDINAL,TAX_TYPE,TAX_CODE,TAX_PERCENTAGE,TAX_BASE,TAX_BASE_DESCRIPTION,TAX_AMOUNT,TAX_CURRENCY_CODE,TAX_CURRENCY_AMOUNT,TAX_EXCHANGE_RATE,TAX_EXEMPTION_REASON,TAX_DECLARATION_PERIOD) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.TransactionLineSourceOrdinal,x.Ordinal,x.TaxType,x.TaxCode,x.TaxPercentage,x.TaxBase,x.TaxBaseDescription,x.TaxAmount,x.TaxCurrencyCode,x.TaxCurrencyAmount,x.TaxExchangeRate,x.TaxExemptionReason,x.TaxDeclarationPeriod);
 public ValueTask WriteInvoiceAsync(Guid r,D406Invoice x,CancellationToken ct)=>Add("INSERT INTO D406_INVOICE (ID,RUN_ID,SOURCE_ORDINAL,SIDE,INVOICE_NO,PARTY_ID,ACCOUNT_ID,INVOICE_DATE,INVOICE_TYPE,SELF_BILLING) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.Side,x.InvoiceNo,x.PartyId,x.AccountId,x.InvoiceDate,x.InvoiceType,x.SelfBillingIndicator?1:0);
 public ValueTask WriteInvoiceLineAsync(Guid r,D406InvoiceLine x,CancellationToken ct)=>Add("INSERT INTO D406_INVOICE_LINE (ID,RUN_ID,SOURCE_ORDINAL,INVOICE_SOURCE_ORDINAL,SIDE,INVOICE_NO,LINE_NO,ACCOUNT_ID,PRODUCT_CODE,QUANTITY,UNIT_PRICE,TAX_POINT_DATE,DESCRIPTION,LINE_AMOUNT,DEBIT_CREDIT_IND,TAX_TYPE,TAX_CODE,TAX_PERCENTAGE,TAX_BASE,TAX_AMOUNT) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,@p17,@p18,@p19)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.InvoiceSourceOrdinal,x.Side,x.InvoiceNo,x.LineNumber,x.AccountId,x.ProductCode,x.Quantity,x.UnitPrice,x.TaxPointDate,x.Description,x.LineAmount,x.DebitCreditIndicator,x.TaxType,x.TaxCode,x.TaxPercentage,x.TaxBase,x.TaxAmount);
 public ValueTask WritePaymentAsync(Guid r,D406Payment x,CancellationToken ct)=>Add("INSERT INTO D406_PAYMENT (ID,RUN_ID,SOURCE_ORDINAL,PAYMENT_REF_NO,TRANSACTION_DATE,PAYMENT_METHOD,DESCRIPTION) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.PaymentRefNo,x.TransactionDate,x.PaymentMethod,x.Description);
 public ValueTask WritePaymentLineAsync(Guid r,D406PaymentLine x,CancellationToken ct)=>Add("INSERT INTO D406_PAYMENT_LINE (ID,RUN_ID,SOURCE_ORDINAL,PAYMENT_SOURCE_ORDINAL,PAYMENT_REF_NO,LINE_NO,ACCOUNT_ID,CUSTOMER_ID,SUPPLIER_ID,DEBIT_CREDIT_IND,AMOUNT,TAX_TYPE,TAX_CODE,TAX_AMOUNT) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.PaymentSourceOrdinal,x.PaymentRefNo,x.LineNumber,x.AccountId,x.CustomerId,x.SupplierId,x.DebitCreditIndicator,x.Amount,x.TaxType,x.TaxCode,x.TaxAmount);
 public ValueTask WriteMasterRecordAsync(Guid r,D406MasterRecord x,CancellationToken ct)=>Add("INSERT INTO D406_MASTER_RECORD (ID,RUN_ID,SOURCE_ORDINAL,KIND,FIELDS) VALUES (@p0,@p1,@p2,@p3,@p4)",ct,Guid.NewGuid(),r,x.SourceOrdinal,x.Kind,System.Text.Json.JsonSerializer.Serialize(x.Fields.Select(f=>new[]{f.Key,f.Value})));
 async ValueTask Add(string sql,CancellationToken ct,params object?[] values){pending.Add((sql,values));processed++;if(pending.Count>=batchSize)await Flush(ct);}
 async Task Flush(CancellationToken ct){foreach(var row in pending)await Exec(row.Sql,ct,row.Values);pending.Clear();progress.Report(activeRun,"Persisting",processed);}
 async Task Exec(
    string sql,
    CancellationToken ct,
    params object?[] values)
{
    if (connection is null || transaction is null)
    {
        throw new InvalidOperationException(
            "Import transaction is not active.");
    }

    await using var cmd =
        new FbCommand(
            sql,
            connection,
            transaction);

    for (var i = 0; i < values.Length; i++)
    {
        cmd.Parameters.AddWithValue(
            ("@p" + i),
            Db(values[i]));
    }

    try
    {
        await cmd.ExecuteNonQueryAsync(ct);
    }
    catch (Exception ex)
    {
        var table =
            sql.StartsWith(
                "INSERT INTO ",
                StringComparison.OrdinalIgnoreCase)
            ? sql["INSERT INTO ".Length..]
                .Split(
                    new[] { ' ', '(' },
                    StringSplitOptions.RemoveEmptyEntries)[0]
            : "UNKNOWN";

        var diagnostics =
            string.Join(
                "; ",
                values.Select(
                    (value, index) =>
                    {
                        var text =
                            value?.ToString() ?? "<null>";

                        var type =
                            value?.GetType().Name ??
                            "null";

                        return
                            $"{("@p" + index)}=" +
                            $"{type}[{text.Length}]" +
                            $" '{Short(text)}'";
                    }));

        throw new InvalidOperationException(
            $"D406 persistence failed. " +
            $"Table={table}; " +
            $"Processed={processed}; " +
            $"Parameters={diagnostics}",
            ex);
    }
}

static string Short(string value)
{
    const int maximumLength = 160;

    return value.Length <= maximumLength
        ? value
        : value[..maximumLength] + "...";
}
 static object Db(object? value)=>value switch{null=>DBNull.Value,DateOnly d=>d.ToDateTime(TimeOnly.MinValue),_=>value};
 public async ValueTask CompleteAsync(Guid runId,D406ImportCounts counts,CancellationToken ct){await Flush(ct);if(transaction is null)throw new InvalidOperationException("Import transaction is not active.");await transaction.CommitAsync(ct);}
 public async ValueTask FailAsync(Guid runId,string error,CancellationToken ct){pending.Clear();if(transaction is not null)await transaction.RollbackAsync(ct);progress.Fail(runId,error);}
 public async ValueTask DisposeAsync(){if(transaction is not null)await transaction.DisposeAsync();if(connection is not null)await connection.DisposeAsync();}
}















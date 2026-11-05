using SAFTValidator.Domain.D406;
namespace SAFTValidator.Application.D406;
public interface ID406ImportSink
{
 ValueTask BeginAsync(Guid runId,D406Header header,CancellationToken ct);
 ValueTask WriteAccountAsync(Guid runId,D406Account row,CancellationToken ct);
 ValueTask WritePartyAsync(Guid runId,D406Party row,CancellationToken ct);
 ValueTask WriteTaxCodeAsync(Guid runId,D406TaxCode row,CancellationToken ct);
 ValueTask WriteUomAsync(Guid runId,D406Uom row,CancellationToken ct);
 ValueTask WriteProductAsync(Guid runId,D406Product row,CancellationToken ct);
 ValueTask WriteTransactionAsync(Guid runId,D406Transaction row,CancellationToken ct);
 ValueTask WriteTransactionLineAsync(Guid runId,D406TransactionLine row,CancellationToken ct);
 ValueTask WriteTransactionTaxInformationAsync(Guid runId,D406TransactionTaxInformation row,CancellationToken ct);
 ValueTask WriteInvoiceAsync(Guid runId,D406Invoice row,CancellationToken ct);
 ValueTask WriteInvoiceLineAsync(Guid runId,D406InvoiceLine row,CancellationToken ct);
 ValueTask WritePaymentAsync(Guid runId,D406Payment row,CancellationToken ct);
 ValueTask WritePaymentLineAsync(Guid runId,D406PaymentLine row,CancellationToken ct);
 ValueTask WriteMasterRecordAsync(Guid runId,D406MasterRecord row,CancellationToken ct)=>ValueTask.CompletedTask;
 ValueTask CompleteAsync(Guid runId,D406ImportCounts counts,CancellationToken ct);
 ValueTask FailAsync(Guid runId,string error,CancellationToken ct);
}

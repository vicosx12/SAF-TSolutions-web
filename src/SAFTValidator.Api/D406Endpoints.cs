using FirebirdSql.Data.FirebirdClient;
using SAFTValidator.Application.D406;
using SAFTValidator.Infrastructure.D406;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

public static class D406Endpoints
{
    public static IEndpointRouteBuilder MapD406(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/import/d406", async (
            HttpRequest request,
            IConfiguration config,
            ID406ProgressStore progress,
            CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
                return Results.BadRequest(new { error = "multipart/form-data required" });

            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { error = "file is required" });

            if (file.Length > 500_000_000)
                return Results.BadRequest(new { error = "file exceeds 500 MB" });

            var requestedRunId = form["runId"].ToString();
            var runId = Guid.NewGuid();
            if (!string.IsNullOrWhiteSpace(requestedRunId))
            {
                if (!Guid.TryParse(requestedRunId, out runId) || runId == Guid.Empty)
                    return Results.BadRequest(new { error = "Invalid runId." });
            }
            var cs = Environment.GetEnvironmentVariable("FB_TEST_CONNECTION")
                ?? config.GetConnectionString("Default")
                ?? throw new InvalidOperationException("Firebird connection is not configured.");
            if (!progress.TryStart(runId, out _))
                return Results.Conflict(new { runId, error = "This runId has already been used." });

            try
            {
                progress.Report(runId, "Calcul SHA-256", 0);
                string sha;
                await using (var hashStream = file.OpenReadStream())
                    sha = Convert.ToHexString(await SHA256.HashDataAsync(hashStream, ct)).ToLowerInvariant();

                await CreateImportMetadataAsync(
                    cs,
                    runId,
                    Path.GetFileName(file.FileName),
                    sha,
                    file.Length,
                    ct);

                Console.Error.WriteLine(
                    $"D406 {runId}: metadata created.");

                await UpdateImportLifecycleAsync(
                    cs,
                    runId,
                    "Running",
                    "Parsing",
                    ct);

                Console.Error.WriteLine(
                    $"D406 {runId}: lifecycle Running/Parsing persisted.");

                await using var sink =
                    new FirebirdD406ImportSink(
                        cs,
                        progress,
                        500);

                var parser = new D406StreamingParser(sink, (stage, current) => progress.Report(runId, stage, Total(current), current));

                Console.Error.WriteLine(
                    $"D406 {runId}: parser starting.");

                await using var importStream = file.OpenReadStream();
                progress.Report(runId, "Parsing", 0);
                var counts = await parser.ParseAsync(runId, importStream, ct);

                var processed =
                    Total(counts);

                await UpdateImportStateAsync(
                    cs,
                    runId,
                    "Completed",
                    "Completed",
                    processed,
                    counts,
                    null,
                    ct);

                progress.Complete(runId, counts);
                return Results.Ok(new
                {
                    runId,
                    fileName =
                        Path.GetFileName(file.FileName),

                    fileSize =
                        file.Length,

                    sha256 =
                        sha,

                    status =
                        "Completed",

                    counts
                });
            }
            catch (Exception ex)
            {
                progress.Fail(runId, "Import failed");
                Console.Error.WriteLine("D406 IMPORT FAILURE");
                Console.Error.WriteLine(ex.ToString());
                await UpdateImportStateSafeAsync(
                    cs,
                    runId,
                    "Failed",
                    "Failed",
                    0,
                    null,
                    ExceptionChain(ex));

                return Results.Problem(
                    title: "Import D406 failed",
                    detail: ExceptionChain(ex),
                    statusCode: 422,
                    extensions:
                        new Dictionary<string, object?>
                        {
                            ["runId"] = runId
                        });
            }
        }).DisableAntiforgery();

        // Ruta /progress este definitÄƒ numai Ã®n D406QueryEndpoints.
        // EvitÄƒ AmbiguousMatchException cauzat de douÄƒ rute identice.
        return app;
    }

    private static async Task UpdateImportLifecycleAsync(
        string cs,
        Guid runId,
        string status,
        string stage,
        CancellationToken ct)
    {
        await using var connection =
            new FbConnection(cs);

        await connection.OpenAsync(ct);

        await using var command =
            new FbCommand(
                """
                UPDATE D406_IMPORT
                SET
                    STATUS = @status,
                    STAGE = @stage
                WHERE RUN_ID = @runId
                """,
                connection);

        command.Parameters.AddWithValue(
            "@status",
            status);

        command.Parameters.AddWithValue(
            "@stage",
            stage);

        command.Parameters.AddWithValue(
            "@runId",
            runId);

        try
        {
            var affected =
                await command.ExecuteNonQueryAsync(ct);

            if (affected != 1)
            {
                throw new InvalidOperationException(
                    $"D406 lifecycle row not found. " +
                    $"RunId={runId}; Affected={affected}.");
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"D406 lifecycle UPDATE failed. " +
                $"RunId={runId}; " +
                $"Status={status}; " +
                $"Stage={stage}.",
                ex);
        }
    }

    private static async Task CreateImportMetadataAsync(
        string cs, Guid runId, string fileName, string sha,
        long fileSize, CancellationToken ct)
    {
        await using var c = new FbConnection(cs);
        await c.OpenAsync(ct);
        await using var cmd = new FbCommand(@"
INSERT INTO D406_IMPORT
(RUN_ID, FILE_NAME, FILE_SHA256, FILE_SIZE, STATUS, STAGE,
 PROCESSED_RECORDS, STARTED_AT)
VALUES
(@runId, @fileName, @sha, @fileSize, 'Accepted', 'Accepted', 0,
 CURRENT_TIMESTAMP)", c);
        cmd.Parameters.AddWithValue("@runId", runId);
        cmd.Parameters.AddWithValue("@fileName", fileName);
        cmd.Parameters.AddWithValue("@sha", sha);
        cmd.Parameters.AddWithValue("@fileSize", fileSize);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task UpdateImportStateAsync(
        string cs, Guid runId, string status, string stage,
        long processed, SAFTValidator.Domain.D406.D406ImportCounts? x,
        string? error, CancellationToken ct)
    {
        await using var c = new FbConnection(cs);
        await c.OpenAsync(ct);
        await using var cmd = new FbCommand(@"
UPDATE D406_IMPORT SET
 STATUS=@status,
 STAGE=@stage,
 PROCESSED_RECORDS=@processed,
 ACCOUNTS_COUNT=@accounts,
 CUSTOMERS_COUNT=@customers,
 SUPPLIERS_COUNT=@suppliers,
 TAX_CODES_COUNT=@taxCodes,
 UOMS_COUNT=@uoms,
 PRODUCTS_COUNT=@products,
 TRANSACTIONS_COUNT=@transactions,
 TRANSACTION_LINES_COUNT=@transactionLines,
 SALES_INVOICES_COUNT=@salesInvoices,
 PURCHASE_INVOICES_COUNT=@purchaseInvoices,
 INVOICE_LINES_COUNT=@invoiceLines,
 PAYMENTS_COUNT=@payments,
 PAYMENT_LINES_COUNT=@paymentLines,
 ERROR_TEXT=@error,
 COMPLETED_AT=CASE WHEN @isTerminal = 1 THEN CURRENT_TIMESTAMP ELSE NULL END
WHERE RUN_ID=@runId", c);

        cmd.Parameters.AddWithValue("@status", status);
        cmd.Parameters.AddWithValue("@stage", stage);
        cmd.Parameters.AddWithValue("@processed", processed);

        cmd.Parameters.Add(
            "@isTerminal",
            FbDbType.SmallInt
        ).Value = (short)(
            status is "Completed" or "Failed" ? 1 : 0);
        cmd.Parameters.AddWithValue("@accounts", x?.Accounts ?? 0);
        cmd.Parameters.AddWithValue("@customers", x?.Customers ?? 0);
        cmd.Parameters.AddWithValue("@suppliers", x?.Suppliers ?? 0);
        cmd.Parameters.AddWithValue("@taxCodes", x?.TaxCodes ?? 0);
        cmd.Parameters.AddWithValue("@uoms", x?.Uoms ?? 0);
        cmd.Parameters.AddWithValue("@products", x?.Products ?? 0);
        cmd.Parameters.AddWithValue("@transactions", x?.Transactions ?? 0);
        cmd.Parameters.AddWithValue("@transactionLines", x?.TransactionLines ?? 0);
        cmd.Parameters.AddWithValue("@salesInvoices", x?.SalesInvoices ?? 0);
        cmd.Parameters.AddWithValue("@purchaseInvoices", x?.PurchaseInvoices ?? 0);
        cmd.Parameters.AddWithValue("@invoiceLines", x?.InvoiceLines ?? 0);
        cmd.Parameters.AddWithValue("@payments", x?.Payments ?? 0);
        cmd.Parameters.AddWithValue("@paymentLines", x?.PaymentLines ?? 0);
        cmd.Parameters.AddWithValue("@error", (object?)error ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@runId", runId);
        try
        {
            var affected = await cmd.ExecuteNonQueryAsync(ct);

            if (affected != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one import row; affected={affected}.");
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"D406 metadata UPDATE failed. " +
                $"RunId={runId}; Status={status}; Stage={stage}; " +
                $"Processed={processed}; " +
                $"StatusLength={status.Length}; " +
                $"StageLength={stage.Length}.",
                ex);
        }
    }

    private static async Task UpdateImportStateSafeAsync(
        string cs, Guid runId, string status, string stage,
        long processed, SAFTValidator.Domain.D406.D406ImportCounts? x,
        string? error)
    {
        try
        {
            await UpdateImportStateAsync(
                cs, runId, status, stage, processed, x,
                error?.Length > 4000 ? error[..4000] : error,
                CancellationToken.None);
        }
        catch
        {
            // Nu mascheazÄƒ eroarea originalÄƒ a importului.
        }
    }

    private static long Total(
        SAFTValidator.Domain.D406.D406ImportCounts x) =>
        x.Accounts + x.Customers + x.Suppliers + x.TaxCodes +
        x.Uoms + x.Products + x.Transactions + x.TransactionLines +
        x.SalesInvoices + x.PurchaseInvoices + x.InvoiceLines +
        x.Payments + x.PaymentLines;
    
    private static string ExceptionChain(
        Exception ex)
    {
        var parts =
            new List<string>();

        Exception? current = ex;

        while (current is not null)
        {
            parts.Add(
                $"[{current.GetType().Name}] " +
                current.Message);

            current =
                current.InnerException;
        }

        return string.Join(
            " --> ",
            parts);
    }

}










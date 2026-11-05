using SAFTValidator.Application.D406;
using FirebirdSql.Data.FirebirdClient;
using System;
using System.Threading;
using System.Threading.Tasks;
public static class D406QueryEndpoints
{
    public static IEndpointRouteBuilder MapD406Queries(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/import/d406/{runId:guid}/live-progress", (Guid runId, ID406ProgressStore progress) =>
            progress.TryGet(runId, out var state)
                ? Results.Ok(new { state.RunId, state.Status, state.Stage, state.ProcessedRecords, state.Counts, hasError = state.Error is not null, state.UpdatedAtUtc })
                : Results.NotFound());
        app.MapGet("/api/import/d406/{runId:guid}/progress", async (Guid runId, IConfiguration cfg, CancellationToken ct) => {
            var cs = Connection(cfg);
            await using
            var c = new FbConnection(cs);
            await c.OpenAsync(ct);
            await using
            var cmd = new FbCommand("SELECT STATUS,STAGE,PROCESSED_RECORDS,ACCOUNTS_COUNT,CUSTOMERS_COUNT,SUPPLIERS_COUNT,TAX_CODES_COUNT,UOMS_COUNT,PRODUCTS_COUNT,TRANSACTIONS_COUNT,TRANSACTION_LINES_COUNT,SALES_INVOICES_COUNT,PURCHASE_INVOICES_COUNT,INVOICE_LINES_COUNT,PAYMENTS_COUNT,PAYMENT_LINES_COUNT,ERROR_TEXT,STARTED_AT,COMPLETED_AT FROM D406_IMPORT WHERE RUN_ID=@id", c);
            cmd.Parameters.AddWithValue("@id", runId);
            await using
            var r = await cmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct)) return Results.NotFound();
            return Results.Ok(new
            {
                runId,
                status = S(r, 0),
                stage = S(r, 1),
                processedRecords = r.GetInt64(2),
                counts = new
                {
                    accounts = r.GetInt32(3),
                    customers = r.GetInt32(4),
                    suppliers = r.GetInt32(5),
                    taxCodes = r.GetInt32(6),
                    uoms = r.GetInt32(7),
                    products = r.GetInt32(8),
                    transactions = r.GetInt32(9),
                    transactionLines = r.GetInt32(10),
                    salesInvoices = r.GetInt32(11),
                    purchaseInvoices = r.GetInt32(12),
                    invoiceLines = r.GetInt32(13),
                    payments = r.GetInt32(14),
                    paymentLines = r.GetInt32(15)
                },
                error = S(r, 16),
                startedAt = r.IsDBNull(17) ? (DateTime?)null : r.GetDateTime(17),
                completedAt = r.IsDBNull(18) ? (DateTime?)null : r.GetDateTime(18)
            });
        });
        app.MapGet("/api/runs/{runId:guid}/import/counts", async (Guid runId, IConfiguration cfg, CancellationToken ct) => Results.Ok(await Counts(Connection(cfg), runId, ct)));
        app.MapGet("/api/runs/{runId:guid}/accounts", async (Guid runId, int skip, int take, string? search, IConfiguration cfg, CancellationToken ct) => {
            if (skip < 0 || take < 1 || take > 500) return Results.BadRequest();
            await using
            var c = new FbConnection(Connection(cfg));
            await c.OpenAsync(ct);
            var where = "RUN_ID=@id" + (string.IsNullOrWhiteSpace(search) ? "" : " AND (ACCOUNT_ID CONTAINING @search OR DESCRIPTION CONTAINING @search)");
            await using
            var totalCmd = new FbCommand($"SELECT COUNT(*) FROM D406_ACCOUNT WHERE {where}", c);
            totalCmd.Parameters.AddWithValue("@id", runId);
            if (!string.IsNullOrWhiteSpace(search)) totalCmd.Parameters.AddWithValue("@search", search);
            var total = Convert.ToInt32(await totalCmd.ExecuteScalarAsync(ct));
            await using
            var cmd = new FbCommand($"SELECT ACCOUNT_ID,DESCRIPTION,STANDARD_ACCOUNT_ID,ACCOUNT_TYPE,OPENING_DEBIT,OPENING_CREDIT,CLOSING_DEBIT,CLOSING_CREDIT FROM D406_ACCOUNT WHERE {where} ORDER BY ACCOUNT_ID ROWS @first TO @last", c);
            cmd.Parameters.AddWithValue("@id", runId);
            if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@search", search);
            cmd.Parameters.AddWithValue("@first", skip + 1);
            cmd.Parameters.AddWithValue("@last", skip + take);
            var rows = new List<object>();
            await using
            var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) rows.Add(new
            {
                accountId = S(r, 0),
                description = S(r, 1),
                standardAccountId = S(r, 2),
                accountType = S(r, 3),
                openingDebit = r.GetDecimal(4),
                openingCredit = r.GetDecimal(5),
                closingDebit = r.GetDecimal(6),
                closingCredit = r.GetDecimal(7)
            });
            return Results.Ok(new
            {
                rows,
                totalFilteredRows = total,
                skip,
                take,
                search
            });
        });
        return app;
    }
    static string Connection(IConfiguration c) => Environment.GetEnvironmentVariable("FB_TEST_CONNECTION") ?? c.GetConnectionString("Default") ??
      throw new InvalidOperationException("Firebird connection is not configured.");
    static string? S(FbDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    static async Task<object> Counts(string cs, Guid id, CancellationToken ct)
    {
        await using
        var c = new FbConnection(cs);
        await c.OpenAsync(ct);
        async Task<int> N(string table)
        {
            await using
            var cmd = new FbCommand($"SELECT COUNT(*) FROM {table} WHERE RUN_ID=@id", c);
            cmd.Parameters.AddWithValue("@id", id);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        return new
        {
            runId = id,
            accounts = await N("D406_ACCOUNT"),
            parties = await N("D406_PARTY"),
            taxCodes = await N("D406_TAX_CODE"),
            uoms = await N("D406_UOM"),
            products = await N("D406_PRODUCT"),
            transactions = await N("D406_GL_TRANSACTION"),
            transactionLines = await N("D406_GL_LINE"),
            invoices = await N("D406_INVOICE"),
            invoiceLines = await N("D406_INVOICE_LINE"),
            payments = await N("D406_PAYMENT"),
            paymentLines = await N("D406_PAYMENT_LINE")
        };
    }
}
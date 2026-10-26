using System.Data;
using System.Globalization;
using FirebirdSql.Data.FirebirdClient;

public static class D406WorkspaceEndpoints
{
    private sealed record Module(string Label, string Table, string Order, string? Fixed,
        string? Detail, string? Parent, string[] Columns, string[] Sums);
    private static readonly Dictionary<string, Module> Modules = new(StringComparer.Ordinal)
    {
        ["accounts"] = new("Conturi","D406_ACCOUNT","ACCOUNT_ID",null,null,null,["ACCOUNT_ID","DESCRIPTION","STANDARD_ACCOUNT_ID","ACCOUNT_TYPE","OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"],["OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"]),
        ["customers"] = new("Clienți","D406_PARTY","PARTY_ID","PARTY_KIND='Customer'",null,null,["PARTY_KIND","PARTY_ID","ACCOUNT_ID","REGISTRATION_NO","NAME","OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"],["OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"]),
        ["suppliers"] = new("Furnizori","D406_PARTY","PARTY_ID","PARTY_KIND='Supplier'",null,null,["PARTY_KIND","PARTY_ID","ACCOUNT_ID","REGISTRATION_NO","NAME","OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"],["OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"]),
        ["taxes"] = new("Taxe","D406_TAX_CODE","TAX_CODE",null,null,null,["TAX_TYPE","TAX_CODE","DESCRIPTION","PERCENTAGE","COUNTRY","STANDARD_TAX_CODE"],[]),
        ["uoms"] = new("Unități de măsură","D406_UOM","UOM_CODE",null,null,null,["UOM_CODE","DESCRIPTION"],[]),
        ["products"] = new("Produse","D406_PRODUCT","PRODUCT_CODE",null,null,null,["PRODUCT_CODE","DESCRIPTION","COMMODITY_CODE","UOM_BASE","UOM_STANDARD","CONVERSION_FACTOR"],[]),
        ["ledger"] = new("Registru contabil","(SELECT h.*,(SELECT COALESCE(SUM(l.DEBIT_AMOUNT),0) FROM D406_GL_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.TRANSACTION_ID=h.TRANSACTION_ID) AS DEBIT_AMOUNT,(SELECT COALESCE(SUM(l.CREDIT_AMOUNT),0) FROM D406_GL_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.TRANSACTION_ID=h.TRANSACTION_ID) AS CREDIT_AMOUNT,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_GL_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.TRANSACTION_ID=h.TRANSACTION_ID) AS TAX_AMOUNT FROM D406_GL_TRANSACTION h)","TRANSACTION_ID",null,"ledger-lines",null,["TRANSACTION_ID","PERIOD_NO","PERIOD_YEAR","TRANSACTION_DATE","DESCRIPTION","SYSTEM_ENTRY_DATE","GL_POSTING_DATE","CUSTOMER_ID","SUPPLIER_ID","DEBIT_AMOUNT","CREDIT_AMOUNT","TAX_AMOUNT"],["DEBIT_AMOUNT","CREDIT_AMOUNT","TAX_AMOUNT"]),
        ["sales"] = new("Facturi vânzări","(SELECT h.*,(SELECT COALESCE(SUM(l.LINE_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_NO=h.INVOICE_NO AND l.SIDE=h.SIDE) AS LINE_AMOUNT,(SELECT COALESCE(SUM(l.TAX_BASE),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_NO=h.INVOICE_NO AND l.SIDE=h.SIDE) AS TAX_BASE,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_NO=h.INVOICE_NO AND l.SIDE=h.SIDE) AS TAX_AMOUNT FROM D406_INVOICE h)","INVOICE_NO","SIDE='Sales'","sales-lines",null,["SIDE","INVOICE_NO","PARTY_ID","ACCOUNT_ID","INVOICE_DATE","INVOICE_TYPE","SELF_BILLING","LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["purchases"] = new("Facturi achiziții","(SELECT h.*,(SELECT COALESCE(SUM(l.LINE_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_NO=h.INVOICE_NO AND l.SIDE=h.SIDE) AS LINE_AMOUNT,(SELECT COALESCE(SUM(l.TAX_BASE),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_NO=h.INVOICE_NO AND l.SIDE=h.SIDE) AS TAX_BASE,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_NO=h.INVOICE_NO AND l.SIDE=h.SIDE) AS TAX_AMOUNT FROM D406_INVOICE h)","INVOICE_NO","SIDE='Purchase'","purchase-lines",null,["SIDE","INVOICE_NO","PARTY_ID","ACCOUNT_ID","INVOICE_DATE","INVOICE_TYPE","SELF_BILLING","LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["payments"] = new("Plăți","(SELECT h.*,(SELECT COALESCE(SUM(l.AMOUNT),0) FROM D406_PAYMENT_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.PAYMENT_REF_NO=h.PAYMENT_REF_NO) AS AMOUNT,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_PAYMENT_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.PAYMENT_REF_NO=h.PAYMENT_REF_NO) AS TAX_AMOUNT FROM D406_PAYMENT h)","PAYMENT_REF_NO",null,"payment-lines",null,["PAYMENT_REF_NO","TRANSACTION_DATE","PAYMENT_METHOD","DESCRIPTION","AMOUNT","TAX_AMOUNT"],["AMOUNT","TAX_AMOUNT"]),
        ["ledger-lines"] = new("Linii contabile","D406_GL_LINE","RECORD_ID",null,null,"TRANSACTION_ID",["TRANSACTION_ID","RECORD_ID","ACCOUNT_ID","CUSTOMER_ID","SUPPLIER_ID","DESCRIPTION","DEBIT_AMOUNT","CREDIT_AMOUNT","CURRENCY_CODE","CURRENCY_AMOUNT","TAX_TYPE","TAX_CODE","TAX_AMOUNT"],["DEBIT_AMOUNT","CREDIT_AMOUNT","TAX_AMOUNT"]),
        ["sales-lines"] = new("Linii vânzări","D406_INVOICE_LINE","LINE_NO","SIDE='Sales'",null,"INVOICE_NO",["SIDE","INVOICE_NO","LINE_NO","ACCOUNT_ID","PRODUCT_CODE","QUANTITY","UNIT_PRICE","TAX_POINT_DATE","DESCRIPTION","LINE_AMOUNT","DEBIT_CREDIT_IND","TAX_TYPE","TAX_CODE","TAX_PERCENTAGE","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["purchase-lines"] = new("Linii achiziții","D406_INVOICE_LINE","LINE_NO","SIDE='Purchase'",null,"INVOICE_NO",["SIDE","INVOICE_NO","LINE_NO","ACCOUNT_ID","PRODUCT_CODE","QUANTITY","UNIT_PRICE","TAX_POINT_DATE","DESCRIPTION","LINE_AMOUNT","DEBIT_CREDIT_IND","TAX_TYPE","TAX_CODE","TAX_PERCENTAGE","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["payment-lines"] = new("Linii plăți","D406_PAYMENT_LINE","LINE_NO",null,null,"PAYMENT_REF_NO",["PAYMENT_REF_NO","LINE_NO","ACCOUNT_ID","CUSTOMER_ID","SUPPLIER_ID","DEBIT_CREDIT_IND","AMOUNT","TAX_TYPE","TAX_CODE","TAX_AMOUNT"],["AMOUNT","TAX_AMOUNT"]),
    };

    public static IEndpointRouteBuilder MapD406Workspace(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/d406-workspace/modules", () => Results.Ok(
            Modules.Where(x => x.Value.Parent is null).Select(x => new {
                id = x.Key, label = x.Value.Label, detail = x.Value.Detail })));
        app.MapGet("/api/d406-workspace/{runId:guid}/{module}", QueryAsync);
        return app;
    }

    private static async Task<IResult> QueryAsync(Guid runId, string module, int? skip,
        int? take, string? search, string? parent, IConfiguration config, CancellationToken ct)
    {
        if (!Modules.TryGetValue(module, out var m)) return Results.NotFound();
        int offset = skip ?? 0, size = take ?? 50;
        if (offset < 0 || size < 1 || size > 500 || offset > int.MaxValue - size)
            return Results.BadRequest(new { error = "skip >= 0; take 1..500" });
        if (m.Parent is not null && string.IsNullOrEmpty(parent))
            return Results.BadRequest(new { error = "parent required for detail grid" });
        string cs = Environment.GetEnvironmentVariable("FB_TEST_CONNECTION")
            ?? config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Firebird connection missing");
        await using var c = new FbConnection(cs);
        await c.OpenAsync(ct);
        // A single snapshot keeps COUNT, SUM and page mutually consistent.
        await using var tx = await c.BeginTransactionAsync(IsolationLevel.Snapshot, ct);
        string filter = "RUN_ID=@run";
        if (m.Fixed is not null) filter += " AND " + m.Fixed;
        if (m.Parent is not null) filter += " AND " + m.Parent + "=@parent";
        if (!string.IsNullOrWhiteSpace(search))
            filter += " AND (" + string.Join(" OR ", m.Columns.Select(x =>
                "CAST(" + x + " AS VARCHAR(2048)) CONTAINING @search")) + ")";
        void Bind(FbCommand cmd)
        {
            cmd.Parameters.Add("@run", FbDbType.Char, 36).Value = runId.ToString("D");
            if (m.Parent is not null) cmd.Parameters.AddWithValue("@parent", parent!);
            if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@search", search);
        }
        var totals = new Dictionary<string, string>();
        string aggregate = "COUNT(*)" + string.Concat(m.Sums.Select(x => ",COALESCE(SUM(" + x + "),0)"));
        int count;
        await using (var cmd = new FbCommand("SELECT " + aggregate + " FROM " + m.Table + " WHERE " + filter, c, tx))
        {
            Bind(cmd);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            await r.ReadAsync(ct);
            count = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
            for (int i = 0; i < m.Sums.Length; i++)
                totals[m.Sums[i]] = Convert.ToDecimal(r.GetValue(i + 1), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture);
        }
        var rows = new List<Dictionary<string, object?>>();
        await using (var cmd = new FbCommand("SELECT " + string.Join(",", m.Columns) +
            " FROM " + m.Table + " WHERE " + filter + " ORDER BY " + m.Order +
            ",ID ROWS @first TO @last", c, tx))
        {
            Bind(cmd);
            cmd.Parameters.AddWithValue("@first", offset + 1);
            cmd.Parameters.AddWithValue("@last", offset + size);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var row = new Dictionary<string, object?>();
                for (int i = 0; i < r.FieldCount; i++)
                {
                    object? value = r.IsDBNull(i) ? null : r.GetValue(i);
                    row[m.Columns[i]] = value is decimal d ? d.ToString(CultureInfo.InvariantCulture) : value;
                }
                rows.Add(row);
            }
        }
        await tx.CommitAsync(ct);
        return Results.Ok(new { runId, module, columns = m.Columns, rows,
            totalFilteredRows = count, totals, totalsScope = "AllFilteredRows",
            detailModule = m.Detail, skip = offset, take = size });
    }
}

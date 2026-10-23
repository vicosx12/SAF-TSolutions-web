using System.Globalization;
using FirebirdSql.Data.FirebirdClient;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

public static class ImportedDataEndpoints
{
    private sealed record Grid(string Key, string Label, string Table, string? Parent = null, string? Filter = null);
    private static readonly Grid[] Grids =
    [
        new("header", "Antet", "D406_HEADER"),
        new("accounts", "Conturi", "D406_ACCOUNT"),
        new("parties", "Parteneri", "D406_PARTY"),
        new("customers", "Clienti", "D406_PARTY", Filter: "PARTY_KIND='Customer'"),
        new("suppliers", "Furnizori", "D406_PARTY", Filter: "PARTY_KIND='Supplier'"),
        new("tax", "Coduri taxe", "D406_TAX_CODE"),
        new("uom", "Unitati de masura", "D406_UOM"),
        new("products", "Produse", "D406_PRODUCT"),
        new("transactions", "Tranzactii contabile", "D406_GL_TRANSACTION"),
        new("gl-lines", "Linii contabile", "D406_GL_LINE", "TRANSACTION_SOURCE_ORDINAL"),
        new("invoices", "Facturi", "D406_INVOICE"),
        new("sales", "Facturi vanzare", "D406_INVOICE", Filter: "SIDE='Sales'"),
        new("purchases", "Facturi cumparare", "D406_INVOICE", Filter: "SIDE='Purchase'"),
        new("invoice-lines", "Linii facturi", "D406_INVOICE_LINE", "INVOICE_SOURCE_ORDINAL"),
        new("payments", "Plati", "D406_PAYMENT"),
        new("payment-lines", "Linii plati", "D406_PAYMENT_LINE", "PAYMENT_SOURCE_ORDINAL")
    ];
    public static IEndpointRouteBuilder MapImportedDataBrowser(this IEndpointRouteBuilder app)
    {
        // Development/test browser. In production attach the same authorization policy as the import API.
        app.MapGet("/api/imported-data/catalog", () => Results.Ok(Grids.Select(g => new { g.Key, g.Label, g.Parent })));
        app.MapGet("/api/imported-data/{runId:guid}/{key}", ReadAsync);
        return app;
    }
    private static async Task<IResult> ReadAsync(Guid runId, string key, HttpRequest request,
        IConfiguration config, CancellationToken ct)
    {
        var grid = Grids.SingleOrDefault(g => g.Key == key);
        if (grid is null) return Results.NotFound();
        int skip = 0, take = 50;
        if (request.Query.ContainsKey("skip") && !int.TryParse(request.Query["skip"].ToString(), out skip)) return Results.BadRequest(new { error = "skip invalid" });
        if (request.Query.ContainsKey("take") && !int.TryParse(request.Query["take"].ToString(), out take)) return Results.BadRequest(new { error = "take invalid" });
        if (skip < 0 || skip > 100000000 || take < 1 || take > 500) return Results.BadRequest(new { error = "skip/take invalid" });
        string search = request.Query["search"].ToString();
        if (search.Length > 200) return Results.BadRequest(new { error = "search exceeds 200 characters" });
        long? parent = null;
        if (request.Query.ContainsKey("parent"))
        {
            if (grid.Parent is null || !long.TryParse(request.Query["parent"].ToString(), out var n) || n < 1)
                return Results.BadRequest(new { error = "parent invalid" });
            parent = n;
        }
        var cs = Environment.GetEnvironmentVariable("FB_TEST_CONNECTION") ?? config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Firebird connection is not configured.");
        await using var connection = new FbConnection(cs);
        await connection.OpenAsync(ct);
        var columns = new List<string>();
        var searchable = new List<string>();
        await using (var meta = new FbCommand(@"SELECT TRIM(r.RDB$FIELD_NAME), f.RDB$FIELD_TYPE
FROM RDB$RELATION_FIELDS r JOIN RDB$FIELDS f ON f.RDB$FIELD_NAME=r.RDB$FIELD_SOURCE
WHERE r.RDB$RELATION_NAME=@table ORDER BY r.RDB$FIELD_POSITION", connection))
        {
            meta.Parameters.AddWithValue("@table", grid.Table);
            await using var reader = await meta.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var name = reader.GetString(0).Trim();
                // Names come only from metadata for a hard-coded table, never from request SQL.
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Z][A-Z0-9_]*$"))
                    throw new InvalidOperationException("Unsupported column identifier.");
                columns.Add(name);
                var type = Convert.ToInt32(reader.GetValue(1));
                if ((type == 14 || type == 37) && name != "ID" && name != "RUN_ID") searchable.Add(name);
            }
        }
        if (columns.Count == 0) return Results.Problem("Imported table not found.");
        string sort = request.Query["sort"].ToString();
        if (sort.Length == 0) sort = columns.Contains("SOURCE_ORDINAL") ? "SOURCE_ORDINAL" : columns[0];
        if (!columns.Contains(sort)) return Results.BadRequest(new { error = "sort invalid" });
        var direction = request.Query["dir"].ToString() == "desc" ? "DESC" : "ASC";
        string where = "RUN_ID=@run";
        if (grid.Filter is not null) where += " AND " + grid.Filter;
        if (parent.HasValue) where += $" AND {grid.Parent}=@parent";
        if (search.Length > 0)
        {
            if (searchable.Count == 0) return Results.BadRequest(new { error = "No searchable text columns" });
            where += " AND (" + string.Join(" OR ", searchable.Select(c => $"{c} CONTAINING @q")) + ")";
        }
        void Bind(FbCommand cmd)
        {
            cmd.Parameters.AddWithValue("@run", runId);
            if (parent.HasValue) cmd.Parameters.AddWithValue("@parent", parent.Value);
            if (search.Length > 0) cmd.Parameters.AddWithValue("@q", search);
        }
        long total;
        await using (var count = new FbCommand($"SELECT COUNT(*) FROM {grid.Table} WHERE {where}", connection))
        {
            Bind(count);
            total = Convert.ToInt64(await count.ExecuteScalarAsync(ct));
        }
        string tie = columns.Contains("SOURCE_ORDINAL") ? "SOURCE_ORDINAL" : columns[0];
        var order = sort == tie ? $"{sort} {direction}" : $"{sort} {direction}, {tie} ASC";
        var sql = $"SELECT * FROM {grid.Table} WHERE {where} ORDER BY {order} ROWS {skip + 1} TO {skip + take}";
        var rows = new List<Dictionary<string, object?>>();
        await using (var cmd = new FbCommand(sql, connection))
        {
            Bind(cmd);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var row = new Dictionary<string, object?>();
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    object? value = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    // Exact invariant text: avoid JS rounding of decimal and BIGINT raw values.
                    row[reader.GetName(i).Trim()] = value switch
                    {
                        null => null,
                        DateTime d => d.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture),
                        byte[] bytes => Convert.ToHexString(bytes),
                        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                        _ => value.ToString()
                    };
                }
                rows.Add(row);
            }
        }
        return Results.Ok(new { runId, key, columns, totalFilteredRows = total, skip, take, rows });
    }
}

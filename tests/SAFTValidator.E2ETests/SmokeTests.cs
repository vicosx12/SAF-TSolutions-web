using Microsoft.AspNetCore.Mvc.Testing;

public sealed class SmokeTests :
    IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void D406_catalog_links_invoice_and_three_level_ledger_details()
    {
        Assert.Equal("invoice-lines", SAFTValidator.Api.D406Ui.D406Catalog.Child("sales"));
        Assert.Equal("invoice-lines", SAFTValidator.Api.D406Ui.D406Catalog.Child("purchases"));
        Assert.Equal("gl-lines", SAFTValidator.Api.D406Ui.D406Catalog.Child("transactions"));
        Assert.Equal("gl-tax", SAFTValidator.Api.D406Ui.D406Catalog.Child("gl-lines"));
        var tax = SAFTValidator.Api.D406Ui.D406Catalog.Get("gl-tax");
        Assert.Equal("D406_GL_TAX_INFORMATION", tax.Table);
        Assert.Equal("GL_LINE_SOURCE_ORDINAL", tax.ParentField);
    }

    private readonly HttpClient client;

    public SmokeTests(
        WebApplicationFactory<Program> factory)
    {
        client = factory.CreateClient();
    }

    [Fact]
    public void Gl_tax_base_is_available_in_desktop_projection()
    {
        var column = Assert.Single(SAFTValidator.Api.D406Ui.DesktopColumns.All["GridGeneralLedgerEntriesLines"], x => x.DesktopName == "TaxBase");
        Assert.Equal("TAX_BASE", column.RawField);
        var cells = new Dictionary<string, object?> { ["TAX_BASE"] = 123.45m };
        var row = Assert.IsType<SAFTValidator.Api.D406Ui.GlLineRow>(SAFTValidator.Api.D406Ui.D406RowFactory.Create("D406_GL_LINE", Guid.NewGuid(), cells));
        Assert.Equal(123.45m, row.TAX_BASE);
        Assert.Equal("123.45", SAFTValidator.Api.D406Ui.CellText.Format(row.Cells[column.RawField!]));
    }

    [Fact]
    public void Gl_tax_rows_preserve_parent_identity()
    {
        var cells = new Dictionary<string, object?> { ["SOURCE_ORDINAL"] = 7L, ["GL_LINE_SOURCE_ORDINAL"] = 3L, ["TAX_BASE"] = 42m };
        var row = SAFTValidator.Api.D406Ui.D406RowFactory.Create("D406_GL_TAX_INFORMATION", Guid.NewGuid(), cells);
        Assert.Equal(7, row.SourceOrdinal);
        Assert.Equal(3, row.ParentOrdinal);
        Assert.Equal(42m, row.Cells["TAX_BASE"]);
    }

    [Fact]
    public void Desktop_page_frames_match_vfp_order()
    {
        var layout = SAFTValidator.Api.D406Ui.D406DesktopLayout.Top;
        Assert.Equal(new[] { "D406", "MasterFiles", "GeneralLedgerEntries", "SourceDocuments", "Correlations", "Settings" }, layout.Select(x => x.Caption));
        Assert.Equal(new[] { "SalesInvoices", "PurchaseInvoices", "Payments", "MovementOfGoods", "AssetTransactions" }, layout[3].Children.Select(x => x.Caption));
        Assert.Equal("GeneralLedgerAccounts", layout[1].Children[0].Caption);
        Assert.Equal(11, layout[1].Children.Count);

        var gl = SAFTValidator.Api.D406Ui.D406DesktopLayout.Active("gl-tax", null, null);
        Assert.Equal("GeneralLedgerEntries", gl.Top.Caption);
        var purchaseLines = SAFTValidator.Api.D406Ui.D406DesktopLayout.Active("invoice-lines", "purchases", null);
        Assert.Equal("PurchaseInvoices", purchaseLines.Sub!.Caption);
        var pending = SAFTValidator.Api.D406Ui.D406DesktopLayout.Active("accounts", null, "Correlations/D394");
        Assert.Equal("D394", pending.Sub!.Caption);
        Assert.False(SAFTValidator.Api.D406Ui.D406DesktopLayout.IsKnownSection("SourceDocuments/SalesInvoices"));
    }

    [Fact]
    public async Task Health_is_ok()
    {
        var ct =
            TestContext.Current.CancellationToken;

        using var response =
            await client.GetAsync(
                "/health",
                ct);

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task D406_ui_rejects_requests_without_loopback_address()
    {
        using var response = await client.GetAsync($"/d406/{Guid.NewGuid()}", TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }
    [Fact]
    public async Task D406_import_rejects_non_multipart_content()
    {
        using var content = new StringContent("<AuditFile />");
        using var response = await client.PostAsync("/api/import/d406", content, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task D406_import_rejects_missing_or_empty_file()
    {
        using var missing = new MultipartFormDataContent();
        missing.Add(new StringContent("value"), "other");
        using var missingResponse = await client.PostAsync("/api/import/d406", missing, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, missingResponse.StatusCode);

        using var empty = new MultipartFormDataContent();
        empty.Add(new ByteArrayContent([]), "file", "empty.xml");
        using var emptyResponse = await client.PostAsync("/api/import/d406", empty, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, emptyResponse.StatusCode);
    }

    [Fact]
    public async Task Seed_endpoint_is_unavailable_in_production()
    {
        using var production = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("environment", "Production"));
        using var productionClient = production.CreateClient();
        using var response = await productionClient.PostAsync("/api/dev/seed", null, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Seed_endpoint_is_mapped_in_development()
    {
        using var development = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("environment", "Development"));
        using var developmentClient = development.CreateClient();
        using var response = await developmentClient.GetAsync("/api/dev/seed", TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }
}

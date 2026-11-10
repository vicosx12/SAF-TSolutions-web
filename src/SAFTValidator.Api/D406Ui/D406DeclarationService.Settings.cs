using FirebirdSql.Data.FirebirdClient;
namespace SAFTValidator.Api.D406Ui;

public sealed record SettingsData(string FileName, string Name, DateOnly Start, DateOnly End, string Type, int SegmentIndex, int TotalSegments);

public sealed partial class D406DeclarationService
{
    /// <summary>Desktop Setari page: imported file, company, period, period type and segment data from the header.</summary>
    public async Task<SettingsData> SettingsAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var header = await HeaderAsync(c, runId, ct);
        string file = ""; int segment = 0, segments = 0;
        await using (var cmd = new FbCommand(@"SELECT i.FILE_NAME, h.SEGMENT_INDEX, h.TOTAL_SEGMENTS FROM D406_HEADER h
LEFT JOIN D406_IMPORT i ON i.RUN_ID=h.RUN_ID WHERE h.RUN_ID=@run", c))
        {
            cmd.Parameters.AddWithValue("@run", runId.ToString());
            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (await r.ReadAsync(ct)) { file = S(r, 0); segment = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1)); segments = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2)); }
        }
        var name = (await MasterRecordsAsync(c, runId, "HeaderExtra", ct)).Select(x => x.GetValueOrDefault("Name")).FirstOrDefault(n => !string.IsNullOrEmpty(n));
        if (name is null)
        {
            // Runs imported before HeaderExtra: the company usually appears among its own partners.
            var master = await MasterFilesAsync(runId, ct);
            var cui = Cui(header.Cui);
            name = master.Customers.Rows.Concat(master.Suppliers.Rows).FirstOrDefault(p => !p.Missing && Cui(p.PartyId) == cui)?.Denumire ?? "";
        }
        var months = (header.End.Year - header.Start.Year) * 12 + header.End.Month - header.Start.Month + 1;
        var type = months switch { 1 => "Lunara", 3 => "Trimestriala", 6 => "Semestriala", 12 => "Anuala", _ => $"{months} luni" };
        return new(file, name, header.Start, header.End, type, segment, segments);
    }
}

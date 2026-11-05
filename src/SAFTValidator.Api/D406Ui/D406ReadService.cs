using FirebirdSql.Data.FirebirdClient;
using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;
namespace SAFTValidator.Api.D406Ui;

// Read-only query path. Never changes the parser, sink, metadata or source values.
public sealed class D406ReadService(IConfiguration configuration)
{
    // VFP saft_import_prelucrare.prg (lines 705-720): DC = "D"/"C" and Amount come from whichever
    // DebitAmount/CreditAmount element the line has. Lines with neither or both stay unresolved.
    private static string Dc(string a) => $"CASE WHEN COALESCE({a}.CREDIT_AMOUNT,0)<>0 AND COALESCE({a}.DEBIT_AMOUNT,0)=0 THEN 'C' WHEN COALESCE({a}.DEBIT_AMOUNT,0)<>0 AND COALESCE({a}.CREDIT_AMOUNT,0)=0 THEN 'D' END";
    private static string Amount(string a) => $"CASE WHEN COALESCE({a}.CREDIT_AMOUNT,0)<>0 AND COALESCE({a}.DEBIT_AMOUNT,0)=0 THEN {a}.CREDIT_AMOUNT WHEN COALESCE({a}.DEBIT_AMOUNT,0)<>0 AND COALESCE({a}.CREDIT_AMOUNT,0)=0 THEN {a}.DEBIT_AMOUNT END";
    private static string ParentLine(string expr) =>
        $"(SELECT {expr} FROM D406_GL_LINE l WHERE l.RUN_ID=t.RUN_ID AND l.SOURCE_ORDINAL=t.GL_LINE_SOURCE_ORDINAL)";
    private static readonly IReadOnlyDictionary<string, (string Name, string Expr)[]> ComputedColumns = new Dictionary<string, (string, string)[]>
    {
        ["D406_GL_LINE"] = [("DC", Dc("t")), ("AMOUNT", Amount("t"))],
        // VFP lines 76-84: tax sub-rows inherit AccountID, DC and Amount from their GL line.
        ["D406_GL_TAX_INFORMATION"] = [("ACCOUNT_ID", ParentLine("l.ACCOUNT_ID")), ("DC", ParentLine(Dc("l"))), ("AMOUNT", ParentLine(Amount("l")))],
    };
    private static readonly IReadOnlyDictionary<string, string[]> MonetaryFields = new Dictionary<string, string[]>
    {
        ["D406_GL_LINE"] = ["AMOUNT", "DEBIT_AMOUNT", "CREDIT_AMOUNT", "TAX_BASE", "TAX_AMOUNT"],
        ["D406_GL_TAX_INFORMATION"] = ["TAX_BASE", "TAX_AMOUNT"],
        ["D406_INVOICE_LINE"] = ["LINE_AMOUNT", "TAX_BASE", "TAX_AMOUNT"],
        ["D406_PAYMENT_LINE"] = ["AMOUNT", "TAX_AMOUNT"]
    };
    public async Task<IReadOnlyDictionary<string, long>> ModuleCountsAsync(Guid runId, CancellationToken ct)
    {
        if (runId == Guid.Empty) throw new ArgumentException("Invalid RunId.", nameof(runId));
        await using var c = new FbConnection(ConnectionString);
        await c.OpenAsync(ct);
        var counts = new Dictionary<string, long>();
        foreach (var spec in D406Catalog.All)
        {
            var sql = $"SELECT COUNT(*) FROM {spec.Table} t WHERE t.RUN_ID=@run";
            if (spec.Filter is not null) sql += " AND t." + spec.Filter;
            await using var cmd = new FbCommand(sql, c);
            cmd.Parameters.AddWithValue("@run", runId);
            counts[spec.Key] = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
        }
        return counts;
    }

    private string ConnectionString => Environment.GetEnvironmentVariable("FB_TEST_CONNECTION")
        ?? configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Firebird connection is not configured.");
    public async Task<RunContext> ContextAsync(Guid runId,CancellationToken ct)
    {
        await using var c=new FbConnection(ConnectionString); await c.OpenAsync(ct);
        await using var cmd=new FbCommand(@"SELECT i.STATUS,i.STAGE,i.FILE_NAME,h.REGISTRATION_NO,h.PERIOD_START,h.PERIOD_START_YEAR
FROM D406_IMPORT i LEFT JOIN D406_HEADER h ON h.RUN_ID=i.RUN_ID WHERE i.RUN_ID=@run",c);
        cmd.Parameters.AddWithValue("@run",runId);
        await using var r=await cmd.ExecuteReaderAsync(ct);
        if(!await r.ReadAsync(ct)) throw new InvalidOperationException("RunId not found.");
        string Text(int i)=>r.IsDBNull(i)?"":Convert.ToString(r.GetValue(i))?.Trim()??"";
        int? Number(int i)=>r.IsDBNull(i)?null:Convert.ToInt32(r.GetValue(i));
        return new(runId,Text(0),Text(1),Text(2),Text(3),Number(4),Number(5));
    }
    public async Task<D406Page> ReadAsync(D406Query query,CancellationToken ct)
    {
        var spec=D406Catalog.Get(query.Tab);
        if(query.RunId==Guid.Empty || query.Skip<0 || query.Skip>100000000 || query.Take<1 || query.Take>500 || query.Search.Length>200)
            throw new ArgumentException("Invalid grid query.");
        if(query.Parent.HasValue && (spec.ParentField is null || query.Parent<1)) throw new ArgumentException("Invalid parent filter.");
        await using var c=new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var columns=new List<string>(); var textColumns=new List<string>();
        await using(var meta=new FbCommand(@"SELECT TRIM(r.RDB$FIELD_NAME),f.RDB$FIELD_TYPE
FROM RDB$RELATION_FIELDS r JOIN RDB$FIELDS f ON f.RDB$FIELD_NAME=r.RDB$FIELD_SOURCE
WHERE r.RDB$RELATION_NAME=@table ORDER BY r.RDB$FIELD_POSITION",c))
        {
            meta.Parameters.AddWithValue("@table",spec.Table);
            await using var r=await meta.ExecuteReaderAsync(ct);
            while(await r.ReadAsync(ct))
            {
                var name=r.GetString(0).Trim();
                if(!Regex.IsMatch(name,"^[A-Z][A-Z0-9_]*$"))throw new InvalidOperationException("Unsupported identifier.");
                columns.Add(name);
                var type=Convert.ToInt32(r.GetValue(1));
                if((type==14||type==37)&&name!="ID"&&name!="RUN_ID")textColumns.Add(name);
            }
        }
        if(columns.Count==0)throw new InvalidOperationException("Raw table missing: "+spec.Table);
        var tie=columns.Contains("SOURCE_ORDINAL")?"SOURCE_ORDINAL":"RUN_ID";
        var sort=string.IsNullOrEmpty(query.Sort)?tie:query.Sort;
        if(!columns.Contains(sort))throw new ArgumentException("Invalid sort column.");
        var where="t.RUN_ID=@run";
        if(spec.Filter is not null)where+=" AND t."+spec.Filter;
        if(query.Parent.HasValue)where+=$" AND t.{spec.ParentField}=@parent";
        if(query.Search.Length>0)
        {
            if(textColumns.Count==0)throw new ArgumentException("No searchable text columns.");
            where+=" AND ("+string.Join(" OR ",textColumns.Select((col,i)=>$"t.{col} CONTAINING @q{i}"))+")";
        }
        void Bind(FbCommand cmd)
        {
            cmd.Parameters.AddWithValue("@run",query.RunId);
            if(query.Parent.HasValue)cmd.Parameters.AddWithValue("@parent",query.Parent.Value);
            if(query.Search.Length>0)
                for(int i=0;i<textColumns.Count;i++)cmd.Parameters.AddWithValue("@q"+i,query.Search);
        }
        long total;
        await using(var cmd=new FbCommand($"SELECT COUNT(*) FROM {spec.Table} t WHERE {where}",c))
        { Bind(cmd);total=Convert.ToInt64(await cmd.ExecuteScalarAsync(ct)); }
        var totals=new Dictionary<string,decimal>();
        var computed=ComputedColumns.TryGetValue(spec.Table,out var extra)?extra:[];
        string Expr(string name)=>computed.FirstOrDefault(x=>x.Name==name).Expr ?? "t."+name;
        if(MonetaryFields.TryGetValue(spec.Table,out var monetaryFields))
        {
            var fields=monetaryFields.Where(f=>columns.Contains(f)||computed.Any(x=>x.Name==f)).ToArray();
            if(fields.Length>0)
            {
                await using var cmd=new FbCommand($"SELECT {string.Join(",",fields.Select(x=>$"SUM({Expr(x)})"))} FROM {spec.Table} t WHERE {where}",c);
                Bind(cmd);
                await using var r=await cmd.ExecuteReaderAsync(ct);
                if(await r.ReadAsync(ct))
                    for(var i=0;i<fields.Length;i++) totals[fields[i]]=r.IsDBNull(i)?0m:Convert.ToDecimal(r.GetValue(i));
            }
        }
        var direction=query.Desc?"DESC":"ASC";
        var order=sort==tie?$"t.{sort} {direction}":$"t.{sort} {direction},t.{tie} ASC";
        var rows=new List<D406Row>();
        await using(var cmd=new FbCommand($"SELECT t.*{string.Concat(computed.Select(x=>$",{x.Expr} AS {x.Name}"))} FROM {spec.Table} t WHERE {where} ORDER BY {order} ROWS {query.Skip+1} TO {query.Skip+query.Take}",c))
        {
            Bind(cmd); await using var r=await cmd.ExecuteReaderAsync(ct);
            while(await r.ReadAsync(ct))
            {
                var cells=new Dictionary<string,object?>();
                for(int i=0;i<r.FieldCount;i++)cells[r.GetName(i).Trim()]=r.IsDBNull(i)?null:r.GetValue(i);
                rows.Add(D406RowFactory.Create(spec.Table,query.RunId,cells));
            }
        }
        return new(columns,rows,total,totals);
    }
}

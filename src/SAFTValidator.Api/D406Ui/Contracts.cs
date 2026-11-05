using System.Globalization;
namespace SAFTValidator.Api.D406Ui;
public sealed record DesktopColumn(string DesktopName,string Caption,string Source,string? RawField,int Order,string Format);
public sealed record D406Query(Guid RunId,string Tab,int Skip=0,int Take=50,string Search="",string Sort="",bool Desc=false,long? Parent=null);
public sealed record D406Page(IReadOnlyList<string> Columns,IReadOnlyList<D406Row> Rows,long Total,IReadOnlyDictionary<string,decimal> Totals)
{
    public D406Page(IReadOnlyList<string> columns,IReadOnlyList<D406Row> rows,long total)
        : this(columns,rows,total,new Dictionary<string,decimal>()) { }
}
public sealed record RunContext(Guid RunId,string Status,string Stage,string FileName,string? RegistrationNo,int? Period,int? Year);
public static class CellText
{
    public static string Format(object? value) => value switch {
        null => "NULL",
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) : d.ToString("yyyy-MM-dd HH:mm:ss.ffff",CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
        decimal d => d.ToString(CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null,CultureInfo.InvariantCulture) ?? "",
        _ => value.ToString() ?? ""
    };
}

public sealed record DisplayColumn(string Key,string Title,string? RawField);

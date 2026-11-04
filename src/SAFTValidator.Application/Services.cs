using SAFTValidator.Domain;
namespace SAFTValidator.Application;
public sealed class DashboardService
{
 private static bool IncludedInD394Totals(D394Row row) => !(row.Tip == "N" && row.Saft);
 private static bool HasDifference(D394Row row) => Math.Abs(row.BaseDifference) > 1 || Math.Abs(row.VatDifference) > 1;
 public ValidationCard Card(Guid runId,IEnumerable<D394Row> source){var a=source.ToArray();var totals=a.Where(IncludedInD394Totals).ToArray();return new("D394",a.Length,totals.Count(HasDifference),totals.Sum(x=>x.BaseDifference),totals.Sum(x=>x.VatDifference),$"/runs/{runId:D}/d394");}
 public DrillPage<D394Row> Drill(IEnumerable<D394Row> source,bool onlyIncorrect,int skip,int take){var a=source.Where(x=>!onlyIncorrect||(IncludedInD394Totals(x)&&HasDifference(x))).OrderBy(x=>x.FunctionalKey,StringComparer.Ordinal).ToArray();var totals=a.Where(IncludedInD394Totals).ToArray();return new(a.Skip(skip).Take(take).ToArray(),a.Length,totals.Sum(x=>x.BaseDeclared),totals.Sum(x=>x.BaseCalculated),totals.Sum(x=>x.VatDeclared),totals.Sum(x=>x.VatCalculated));}
}
public sealed class NavigationStateCodec
{
 public NavigationState Parse(IReadOnlyDictionary<string,string?> q){bool.TryParse(q.GetValueOrDefault("onlyIncorrect"),out var o);int.TryParse(q.GetValueOrDefault("page"),out var p);int.TryParse(q.GetValueOrDefault("pageSize"),out var s);return new NavigationState(o,p,s==0?50:s).Normalize();}
 public string Query(NavigationState s){s=s.Normalize();return $"?onlyIncorrect={s.OnlyIncorrect.ToString().ToLowerInvariant()}&page={s.Page}&pageSize={s.PageSize}";}
}

using SAFTValidator.Domain;
namespace SAFTValidator.Application;
public sealed class DashboardService
{
 public ValidationCard Card(Guid runId,IEnumerable<D394Row> source){var a=source.ToArray();return new("D394",a.Length,a.Count(x=>Math.Abs(x.BaseDifference)>1||Math.Abs(x.VatDifference)>1),a.Sum(x=>x.BaseDifference),a.Sum(x=>x.VatDifference),$"/runs/{runId:D}/d394");}
 public DrillPage<D394Row> Drill(IEnumerable<D394Row> source,bool onlyIncorrect,int skip,int take){var a=source.Where(x=>!onlyIncorrect||Math.Abs(x.BaseDifference)>1||Math.Abs(x.VatDifference)>1).OrderBy(x=>x.FunctionalKey,StringComparer.Ordinal).ToArray();return new(a.Skip(skip).Take(take).ToArray(),a.Length,a.Sum(x=>x.BaseDeclared),a.Sum(x=>x.BaseCalculated),a.Sum(x=>x.VatDeclared),a.Sum(x=>x.VatCalculated));}
}
public sealed class NavigationStateCodec
{
 public NavigationState Parse(IReadOnlyDictionary<string,string?> q){bool.TryParse(q.GetValueOrDefault("onlyIncorrect"),out var o);int.TryParse(q.GetValueOrDefault("page"),out var p);int.TryParse(q.GetValueOrDefault("pageSize"),out var s);return new NavigationState(o,p,s==0?50:s).Normalize();}
 public string Query(NavigationState s){s=s.Normalize();return $"?onlyIncorrect={s.OnlyIncorrect.ToString().ToLowerInvariant()}&page={s.Page}&pageSize={s.PageSize}";}
}

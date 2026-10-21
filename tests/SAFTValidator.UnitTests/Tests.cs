using SAFTValidator.Application;using SAFTValidator.Domain;
public sealed class Tests
{
 [Fact] public void OnlyIncorrect_and_global_totals_are_correct(){var r=Guid.NewGuid();var rows=new[]{new D394Row{RunId=r,FunctionalKey="a",BaseDeclared=100,BaseCalculated=99,VatDeclared=19,VatCalculated=18},new D394Row{RunId=r,FunctionalKey="b",BaseDeclared=100,BaseCalculated=98.99m,VatDeclared=19,VatCalculated=19}};var p=new DashboardService().Drill(rows,true,0,1);Assert.Single(p.Rows);Assert.Equal(1,p.TotalFilteredRows);Assert.Equal(100,p.PrimaryDeclared);}
 [Fact] public void Navigation_roundtrip(){var c=new NavigationStateCodec();var s=new NavigationState(true,3,25);var q=c.Query(s);var parsed=c.Parse(q.TrimStart('?').Split('&').Select(x=>x.Split('=')).ToDictionary(x=>x[0],x=>(string?)x[1]));Assert.Equal(s,parsed);}
}

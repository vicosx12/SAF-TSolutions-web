using SAFTValidator.Application;using SAFTValidator.Domain;
public sealed class Tests
{
 [Fact] public void OnlyIncorrect_and_global_totals_are_correct(){var r=Guid.NewGuid();var rows=new[]{new D394Row{RunId=r,FunctionalKey="a",BaseDeclared=100,BaseCalculated=99,VatDeclared=19,VatCalculated=18},new D394Row{RunId=r,FunctionalKey="b",BaseDeclared=100,BaseCalculated=98.99m,VatDeclared=19,VatCalculated=19}};var p=new DashboardService().Drill(rows,true,0,1);Assert.Single(p.Rows);Assert.Equal(1,p.TotalFilteredRows);Assert.Equal(100,p.PrimaryDeclared);}
 [Fact] public void D394_excludes_saft_n_rows_from_difference_flags_and_totals()
 {
  var rows=new[]{new D394Row{FunctionalKey="A",Tip="N",Saft=true,BaseDeclared=100,VatDeclared=19},new D394Row{FunctionalKey="B",Tip="N",Saft=false,BaseDeclared=10,BaseCalculated=8,VatDeclared=2,VatCalculated=0},new D394Row{FunctionalKey="C",Tip="A",Saft=true,BaseDeclared=5,BaseCalculated=4,VatDeclared=1,VatCalculated=0}};
  var svc=new DashboardService();var card=svc.Card(Guid.NewGuid(),rows);var all=svc.Drill(rows,false,0,50);var incorrect=svc.Drill(rows,true,0,50);
  Assert.Equal(3,card.TotalRows);Assert.Equal(1,card.ProblemRows);Assert.Equal(3,card.PrimaryDifference);Assert.Equal(3,card.SecondaryDifference);
  Assert.Equal(3,all.TotalFilteredRows);Assert.Equal(15,all.PrimaryDeclared);Assert.Equal(12,all.PrimaryCalculated);Assert.Equal(3,all.SecondaryDeclared);Assert.Equal(0,all.SecondaryCalculated);
  Assert.Equal("B",Assert.Single(incorrect.Rows).FunctionalKey);
 }
 [Fact] public void Navigation_roundtrip(){var c=new NavigationStateCodec();var s=new NavigationState(true,3,25);var q=c.Query(s);var parsed=c.Parse(q.TrimStart('?').Split('&').Select(x=>x.Split('=')).ToDictionary(x=>x[0],x=>(string?)x[1]));Assert.Equal(s,parsed);}
}

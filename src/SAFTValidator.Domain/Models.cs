namespace SAFTValidator.Domain;
public sealed class ValidationRun { public Guid Id {get;set;}=Guid.NewGuid(); public string CreatedBy {get;set;}="web"; public DateTime CreatedAtUtc {get;set;}=DateTime.UtcNow; }
public sealed class D394Row { public Guid Id{get;set;}=Guid.NewGuid(); public Guid RunId{get;set;} public string FunctionalKey{get;set;}=""; public string FunctionalKeySha256{get;set;}=""; public string Tip{get;set;}=""; public decimal BaseDeclared{get;set;} public decimal BaseCalculated{get;set;} public decimal VatDeclared{get;set;} public decimal VatCalculated{get;set;} public bool Saft{get;set;} public decimal BaseDifference=>BaseDeclared-BaseCalculated; public decimal VatDifference=>VatDeclared-VatCalculated; }
public sealed record ValidationCard(string Module,int TotalRows,int ProblemRows,decimal PrimaryDifference,decimal SecondaryDifference,string DrillDownRoute);
public sealed record DrillPage<T>(IReadOnlyList<T> Rows,int TotalFilteredRows,decimal PrimaryDeclared,decimal PrimaryCalculated,decimal SecondaryDeclared,decimal SecondaryCalculated);
public sealed record NavigationState(bool OnlyIncorrect=false,int Page=0,int PageSize=50)
{
 public NavigationState Normalize()=>new(OnlyIncorrect,Math.Max(0,Page),PageSize is 25 or 50 or 100?PageSize:50);
}

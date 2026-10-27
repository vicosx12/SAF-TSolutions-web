using SAFTValidator.Api.D406Ui;
using SAFTValidator.Application.D406;
using Microsoft.EntityFrameworkCore;using SAFTValidator.Application;using SAFTValidator.Infrastructure;
var b=WebApplication.CreateBuilder(args);
b.WebHost.UseStaticWebAssets();
b.Services.AddD406MudUi();
var cs = Environment.GetEnvironmentVariable("FB_TEST_CONNECTION")
    ?? b.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Firebird connection is not configured. Set FB_TEST_CONNECTION or ConnectionStrings:Default.");
b.Services.AddDbContext<ValidatorDbContext>(o=>o.UseFirebird(cs));b.Services.AddSingleton<DashboardService>();b.Services.AddSingleton<ID406ProgressStore>(_=>new SAFTValidator.Infrastructure.D406.FirebirdD406ProgressStore(cs));

SAFTValidator.Api.AccountsParity.AccountsIntegration.AddAccountsParity(b.Services, false);
var app=b.Build();app.UseDefaultFiles();app.UseStaticFiles();
app.MapGet("/health",async(CancellationToken ct)=>{
 try {
  await using var c=new FirebirdSql.Data.FirebirdClient.FbConnection(cs);
  await c.OpenAsync(ct);
  await using var cmd=new FirebirdSql.Data.FirebirdClient.FbCommand("SELECT 1 FROM RDB$DATABASE",c);
  var value=await cmd.ExecuteScalarAsync(ct);
  return Convert.ToInt32(value)==1
   ? Results.Ok(new{status="ok",database="ok"})
   : Results.Problem("Firebird health check failed.",statusCode:503);
 } catch(Exception) {
  return Results.Problem("Firebird is unavailable.",statusCode:503);
 }
});
app.MapGet("/api/runs/{runId:guid}/dashboard",async(Guid runId,ValidatorDbContext db,DashboardService svc,CancellationToken ct)=>Results.Ok(new[]{svc.Card(runId,await db.D394Rows.AsNoTracking().Where(x=>x.RunId==runId).ToListAsync(ct))}));
app.MapGet("/api/runs/{runId:guid}/d394",async(Guid runId,bool onlyIncorrect,int skip,int take,ValidatorDbContext db,DashboardService svc,CancellationToken ct)=>skip<0||take<1||take>500?Results.BadRequest():Results.Ok(svc.Drill(await db.D394Rows.AsNoTracking().Where(x=>x.RunId==runId).ToListAsync(ct),onlyIncorrect,skip,take)));
if(app.Environment.IsDevelopment() && Environment.GetEnvironmentVariable("SAFT_DEV_SEED_ENABLED")=="true") app.MapPost("/api/dev/seed",async(ValidatorDbContext db)=>{await db.Database.EnsureCreatedAsync();var run=new SAFTValidator.Domain.ValidationRun{CreatedBy="seed"};db.Runs.Add(run);db.D394Rows.AddRange(new(){RunId=run.Id,FunctionalKey="A",Tip="A",BaseDeclared=100,BaseCalculated=90,VatDeclared=19,VatCalculated=18},new(){RunId=run.Id,FunctionalKey="B",Tip="V",BaseDeclared=50,BaseCalculated=50,VatDeclared=9,VatCalculated=9});await db.SaveChangesAsync();return Results.Ok(new{runId=run.Id});});app.MapD406();
app.MapD406Queries();
app.MapD406Modules();

app.MapImportedDataBrowser();
app.MapD406MudUi();
SAFTValidator.Api.AccountsParity.AccountsIntegration.MapAccountsParity(app);
app.MapD406Workspace();
app.Run();public partial class Program{}

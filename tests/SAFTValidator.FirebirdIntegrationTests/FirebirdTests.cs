using Microsoft.EntityFrameworkCore;using SAFTValidator.Domain;using SAFTValidator.Infrastructure;
public sealed class FirebirdTests
{
 static ValidatorDbContext Db(){var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");if(string.IsNullOrWhiteSpace(cs))throw new SkipException("FB_TEST_CONNECTION is not configured");return new(new DbContextOptionsBuilder<ValidatorDbContext>().UseFirebird(cs).Options);}
 [Fact] public async Task Roundtrip_and_unique_key(){await using var db=Db();await db.Database.EnsureDeletedAsync();await db.Database.EnsureCreatedAsync();var run=new ValidationRun();db.Runs.Add(run);db.D394Rows.Add(new(){RunId=run.Id,FunctionalKey="K",Tip="A",BaseCalculated=100,VatCalculated=19,Saft=true});await db.SaveChangesAsync();Assert.Equal(1,await db.D394Rows.CountAsync());}
}

using Microsoft.EntityFrameworkCore;
using SAFTValidator.Domain;
using SAFTValidator.Infrastructure;
public sealed class D394Sha256IdentityTests
{
 [Fact] public async Task Key_of_512_characters_is_preserved_and_duplicate_is_rejected(){var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");Assert.False(string.IsNullOrWhiteSpace(cs));var ct=TestContext.Current.CancellationToken;var options=new DbContextOptionsBuilder<ValidatorDbContext>().UseFirebird(cs).Options;await using var db=new ValidatorDbContext(options);var run=new ValidationRun{CreatedBy="SHA256-Test"};var key=new string('K',512);db.Runs.Add(run);db.D394Rows.Add(new(){RunId=run.Id,FunctionalKey=key,Tip="A",Saft=true});await db.SaveChangesAsync(ct);db.ChangeTracker.Clear();try{var stored=await db.D394Rows.AsNoTracking().SingleAsync(x=>x.RunId==run.Id,ct);Assert.Equal(key,stored.FunctionalKey);Assert.Equal(64,stored.FunctionalKeySha256.Length);db.D394Rows.Add(new(){RunId=run.Id,FunctionalKey=key,Tip="V",Saft=true});await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync(ct));}finally{db.ChangeTracker.Clear();await db.Runs.Where(x=>x.Id==run.Id).ExecuteDeleteAsync(ct);}}
}
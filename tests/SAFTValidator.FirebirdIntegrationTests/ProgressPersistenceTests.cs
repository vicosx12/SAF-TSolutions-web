using FirebirdSql.Data.FirebirdClient;
using SAFTValidator.Infrastructure.D406;
using SAFTValidator.Domain.D406;
public sealed class ProgressPersistenceTests
{
 [Fact] public void Progress_survives_store_recreation()
 {
  var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");Assert.False(string.IsNullOrWhiteSpace(cs));
  var run=Guid.NewGuid();
  using(var c=new FbConnection(cs)){c.Open();using var cmd=new FbCommand("INSERT INTO D406_IMPORT (RUN_ID,FILE_NAME,FILE_SHA256,FILE_SIZE,STATUS,STAGE,PROCESSED_RECORDS,STARTED_AT) VALUES (@run,'progress-test.xml',@sha,1,'Accepted','Accepted',0,CURRENT_TIMESTAMP)",c);cmd.Parameters.AddWithValue("@run",run);cmd.Parameters.AddWithValue("@sha",Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N"));cmd.ExecuteNonQuery();}
  try{
   new FirebirdD406ProgressStore(cs!).Report(run,"Persisting",37,new(1,2,3,4,5,6,7,8,9,10,11,12,13));
   var recreated=new FirebirdD406ProgressStore(cs!);
   Assert.True(recreated.TryGet(run,out var value));Assert.Equal("Running",value.Status);Assert.Equal("Persisting",value.Stage);Assert.Equal(37,value.ProcessedRecords);Assert.Equal(12,value.Counts!.Payments);Assert.Equal(13,value.Counts.PaymentLines);
  }finally{using var c=new FbConnection(cs);c.Open();using var cmd=new FbCommand("DELETE FROM D406_IMPORT WHERE RUN_ID=@run",c);cmd.Parameters.AddWithValue("@run",run);cmd.ExecuteNonQuery();}
 }
}
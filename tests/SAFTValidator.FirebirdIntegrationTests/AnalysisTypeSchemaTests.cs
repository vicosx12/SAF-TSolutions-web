using FirebirdSql.Data.FirebirdClient;
public sealed class AnalysisTypeSchemaTests
{
 [Fact] public async Task Analysis_type_preserves_desktop_contract_and_raw_identity()
 {
  var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");Assert.False(string.IsNullOrWhiteSpace(cs));var run=Guid.NewGuid();var ct=TestContext.Current.CancellationToken;
  await using var c=new FbConnection(cs);await c.OpenAsync(ct);
  await using(var import=new FbCommand("INSERT INTO D406_IMPORT (RUN_ID,FILE_NAME,FILE_SHA256,FILE_SIZE,STATUS,STAGE,PROCESSED_RECORDS,STARTED_AT) VALUES (@run,'analysis.xml',@sha,1,'Completed','Completed',1,CURRENT_TIMESTAMP)",c)){import.Parameters.AddWithValue("@run",run);import.Parameters.AddWithValue("@sha",new string('b',64));await import.ExecuteNonQueryAsync(ct);}
  try{
   await using(var insert=new FbCommand("INSERT INTO D406_ANALYSIS_TYPE (ID,RUN_ID,SOURCE_ORDINAL,ANALYSIS_ID,ANALYSIS_ID_DESCRIPTION,ANALYSIS_TYPE,ANALYSIS_TYPE_DESCRIPTION,NID,COST_CENTER) VALUES (@id,@run,1,'A1','Activitate 1','CC','Centru de cost','N1','C100')",c)){insert.Parameters.AddWithValue("@id",Guid.NewGuid());insert.Parameters.AddWithValue("@run",run);await insert.ExecuteNonQueryAsync(ct);}
   await using var read=new FbCommand("SELECT ANALYSIS_ID,ANALYSIS_ID_DESCRIPTION,ANALYSIS_TYPE,ANALYSIS_TYPE_DESCRIPTION,NID,COST_CENTER,SOURCE_ORDINAL FROM D406_ANALYSIS_TYPE WHERE RUN_ID=@run",c);read.Parameters.AddWithValue("@run",run);await using var r=await read.ExecuteReaderAsync(ct);Assert.True(await r.ReadAsync(ct));Assert.Equal("A1",r.GetString(0).Trim());Assert.Equal("Activitate 1",r.GetString(1).Trim());Assert.Equal("CC",r.GetString(2).Trim());Assert.Equal("Centru de cost",r.GetString(3).Trim());Assert.Equal("N1",r.GetString(4).Trim());Assert.Equal("C100",r.GetString(5).Trim());Assert.Equal(1,r.GetInt64(6));
  }finally{await using var delete=new FbCommand("DELETE FROM D406_IMPORT WHERE RUN_ID=@run",c);delete.Parameters.AddWithValue("@run",run);await delete.ExecuteNonQueryAsync(ct);}
 }
}
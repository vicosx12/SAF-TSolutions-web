using FirebirdSql.Data.FirebirdClient;
public sealed class ImportHeaderTests
{
 [Fact] public async Task Header_metadata_is_read_by_run_id()
 {
  var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");Assert.False(string.IsNullOrWhiteSpace(cs));var run=Guid.NewGuid();
  await using var c=new FbConnection(cs);await c.OpenAsync(TestContext.Current.CancellationToken);
  await using(var insert=new FbCommand("INSERT INTO D406_IMPORT (RUN_ID,FILE_NAME,FILE_SHA256,FILE_SIZE,NAMESPACE_URI,SCHEMA_LOCATION,STATUS,STAGE,PROCESSED_RECORDS,STARTED_AT) VALUES (@run,'header.xml',@sha,42,'urn:test','test.xsd','Completed','Completed',7,CURRENT_TIMESTAMP)",c)){insert.Parameters.AddWithValue("@run",run);insert.Parameters.AddWithValue("@sha",new string('a',64));await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);}
  try{await using var read=new FbCommand("SELECT FILE_NAME,FILE_SIZE,NAMESPACE_URI,SCHEMA_LOCATION,STATUS,STAGE,PROCESSED_RECORDS FROM D406_IMPORT WHERE RUN_ID=@run",c);read.Parameters.AddWithValue("@run",run);await using var r=await read.ExecuteReaderAsync(TestContext.Current.CancellationToken);Assert.True(await r.ReadAsync(TestContext.Current.CancellationToken));Assert.Equal("header.xml",r.GetString(0).Trim());Assert.Equal(42,r.GetInt64(1));Assert.Equal("urn:test",r.GetString(2).Trim());Assert.Equal(7,r.GetInt64(6));}
  finally{await using var delete=new FbCommand("DELETE FROM D406_IMPORT WHERE RUN_ID=@run",c);delete.Parameters.AddWithValue("@run",run);await delete.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);}
 }
}
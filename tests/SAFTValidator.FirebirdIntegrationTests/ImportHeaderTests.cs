using FirebirdSql.Data.FirebirdClient;
public sealed class ImportHeaderTests
{
 [Fact] public async Task Full_D406_header_is_read_by_run_id()
 {
  var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");Assert.False(string.IsNullOrWhiteSpace(cs));var run=Guid.NewGuid();var ct=TestContext.Current.CancellationToken;
  await using var c=new FbConnection(cs);await c.OpenAsync(ct);
  await using(var import=new FbCommand("INSERT INTO D406_IMPORT (RUN_ID,FILE_NAME,FILE_SHA256,FILE_SIZE,NAMESPACE_URI,SCHEMA_LOCATION,STATUS,STAGE,PROCESSED_RECORDS,STARTED_AT) VALUES (@run,'header.xml',@sha,42,'urn:test','test.xsd','Completed','Completed',7,CURRENT_TIMESTAMP)",c)){import.Parameters.AddWithValue("@run",run);import.Parameters.AddWithValue("@sha",new string('a',64));await import.ExecuteNonQueryAsync(ct);}
  await using(var header=new FbCommand("INSERT INTO D406_HEADER (RUN_ID,AUDIT_VERSION,COUNTRY,REGION,CREATED_DATE,SOFTWARE_ID,SOFTWARE_VERSION,REGISTRATION_NO,CURRENCY_CODE,PERIOD_START,PERIOD_START_YEAR,PERIOD_END,PERIOD_END_YEAR,SEGMENT_INDEX,TOTAL_SEGMENTS,TAX_ACCOUNTING_BASIS) VALUES (@run,'2.1','RO','B',DATE '2026-08-31','ICAS','9.0','6472592','RON',8,2026,8,2026,1,1,'A')",c)){header.Parameters.AddWithValue("@run",run);await header.ExecuteNonQueryAsync(ct);}
  try{
   const string sql="SELECT i.FILE_NAME,i.FILE_SIZE,i.NAMESPACE_URI,i.SCHEMA_LOCATION,i.STATUS,i.STAGE,i.PROCESSED_RECORDS,h.AUDIT_VERSION,h.COUNTRY,h.REGISTRATION_NO,h.CURRENCY_CODE,h.PERIOD_START,h.PERIOD_START_YEAR,h.SEGMENT_INDEX,h.TOTAL_SEGMENTS FROM D406_IMPORT i LEFT JOIN D406_HEADER h ON h.RUN_ID=i.RUN_ID WHERE i.RUN_ID=@run";
   await using var read=new FbCommand(sql,c);read.Parameters.AddWithValue("@run",run);await using var r=await read.ExecuteReaderAsync(ct);Assert.True(await r.ReadAsync(ct));
   Assert.Equal("header.xml",r.GetString(0).Trim());Assert.Equal(42,r.GetInt64(1));Assert.Equal("urn:test",r.GetString(2).Trim());Assert.Equal(7,r.GetInt64(6));
   Assert.Equal("2.1",r.GetString(7).Trim());Assert.Equal("RO",r.GetString(8).Trim());Assert.Equal("6472592",r.GetString(9).Trim());Assert.Equal("RON",r.GetString(10).Trim());Assert.Equal(8,r.GetInt16(11));Assert.Equal(2026,r.GetInt16(12));Assert.Equal(1,r.GetInt32(13));Assert.Equal(1,r.GetInt32(14));
  }finally{
   await using(var deleteHeader=new FbCommand("DELETE FROM D406_HEADER WHERE RUN_ID=@run",c)){deleteHeader.Parameters.AddWithValue("@run",run);await deleteHeader.ExecuteNonQueryAsync(ct);}
   await using(var deleteImport=new FbCommand("DELETE FROM D406_IMPORT WHERE RUN_ID=@run",c)){deleteImport.Parameters.AddWithValue("@run",run);await deleteImport.ExecuteNonQueryAsync(ct);}
  }
 }
}
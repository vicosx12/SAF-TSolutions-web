using FirebirdSql.Data.FirebirdClient;
using SAFTValidator.Application.D406;
using SAFTValidator.Infrastructure.D406;
public sealed class AnalysisTypeImportTests
{
 [Fact] public async Task Analysis_parser_and_sink_persist_two_source_rows()
 {
  var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");Assert.False(string.IsNullOrWhiteSpace(cs));
  var ct=TestContext.Current.CancellationToken;var run=Guid.NewGuid();
  await using var c=new FbConnection(cs);await c.OpenAsync(ct);
  await using(var cmd=new FbCommand("INSERT INTO D406_IMPORT (RUN_ID,FILE_NAME,FILE_SHA256,FILE_SIZE,STATUS,STAGE,PROCESSED_RECORDS,STARTED_AT) VALUES (@run,'p6b1.xml',@sha,1,'Running','Parsing',0,CURRENT_TIMESTAMP)",c)){
   cmd.Parameters.AddWithValue("@run",run);cmd.Parameters.AddWithValue("@sha",Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N"));await cmd.ExecuteNonQueryAsync(ct);
  }
  try{
   const string xml="""<AuditFile xmlns="mfp:anaf:dgti:d406:declaratie:v1"><Header><AuditFileVersion>2.1</AuditFileVersion><AuditFileCountry>RO</AuditFileCountry><AuditFileDateCreated>2026-08-31</AuditFileDateCreated><SoftwareID>test</SoftwareID><SoftwareVersion>1</SoftwareVersion><RegistrationNumber>1</RegistrationNumber><DefaultCurrencyCode>RON</DefaultCurrencyCode><PeriodStart>8</PeriodStart><PeriodStartYear>2026</PeriodStartYear><PeriodEnd>8</PeriodEnd><PeriodEndYear>2026</PeriodEndYear><SegmentIndex>1</SegmentIndex><TotalSegmentsInsequence>1</TotalSegmentsInsequence><TaxAccountingBasis>A</TaxAccountingBasis></Header><MasterFiles><AnalysisTypeTable><AnalysisTypeTableEntry><AnalysisID>A1</AnalysisID><AnalysisIDDescription>Activitate</AnalysisIDDescription><AnalysisType>CC</AnalysisType><AnalysisTypeDescription>Centru</AnalysisTypeDescription><NID>N1</NID><CentruCost>C100</CentruCost></AnalysisTypeTableEntry><AnalysisTypeTableEntry><AnalysisID>A1</AnalysisID><AnalysisType>CC</AnalysisType><CentruCost>C200</CentruCost></AnalysisTypeTableEntry></AnalysisTypeTable></MasterFiles></AuditFile>""";
   await using(var sink=new FirebirdD406ImportSink(cs!,new InMemoryD406ProgressStore(),1)){
    await using var input=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
    var counts=await new D406StreamingParser(sink).ParseAsync(run,input,ct);Assert.Equal(2,counts.AnalysisTypes);
   }
   await using var query=new FbCommand("SELECT SOURCE_ORDINAL,ANALYSIS_ID,COST_CENTER FROM D406_ANALYSIS_TYPE WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL",c);
   query.Parameters.AddWithValue("@run",run);await using var reader=await query.ExecuteReaderAsync(ct);
   Assert.True(await reader.ReadAsync(ct));Assert.Equal(1L,reader.GetInt64(0));Assert.Equal("A1",reader.GetString(1).Trim());Assert.Equal("C100",reader.GetString(2).Trim());
   Assert.True(await reader.ReadAsync(ct));Assert.Equal(2L,reader.GetInt64(0));Assert.Equal("C200",reader.GetString(2).Trim());Assert.False(await reader.ReadAsync(ct));
  }finally{
   await using var delete=new FbCommand("DELETE FROM D406_IMPORT WHERE RUN_ID=@run",c);delete.Parameters.AddWithValue("@run",run);await delete.ExecuteNonQueryAsync(CancellationToken.None);
  }
 }
}

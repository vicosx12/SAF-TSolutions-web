using FirebirdSql.Data.FirebirdClient;
namespace SAFTValidator.Infrastructure.D406;
public static class D406SchemaInstaller
{
 public static async Task ApplyAsync(string connectionString,string scriptPath,CancellationToken ct){await using var c=new FbConnection(connectionString);await c.OpenAsync(ct);var script=await File.ReadAllTextAsync(scriptPath,ct);foreach(var statement in script.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){if(statement.StartsWith("/*"))continue;try{await using var cmd=new FbCommand(statement,c);await cmd.ExecuteNonQueryAsync(ct);}catch(FbException ex) when(ex.Message.Contains("already exists",StringComparison.OrdinalIgnoreCase)||ex.Message.Contains("unsuccessful metadata update",StringComparison.OrdinalIgnoreCase)){}}}
 public const string MasterRecordDdl="CREATE TABLE D406_MASTER_RECORD (ID CHAR(36) NOT NULL PRIMARY KEY, RUN_ID CHAR(36) NOT NULL, SOURCE_ORDINAL BIGINT NOT NULL, KIND VARCHAR(32) NOT NULL, FIELDS BLOB SUB_TYPE TEXT CHARACTER SET UTF8 NOT NULL, CONSTRAINT UQ_D406_MASTER_RECORD UNIQUE (RUN_ID, SOURCE_ORDINAL))";
 /// <summary>Creates D406_MASTER_RECORD (database/024) outside the import transaction, since Firebird cannot use a table created in the same transaction.</summary>
 public static async Task EnsureMasterRecordTableAsync(FbConnection c,CancellationToken ct)
 {
  await using var check=new FbCommand("SELECT COUNT(*) FROM RDB$RELATIONS WHERE RDB$RELATION_NAME='D406_MASTER_RECORD'",c);
  if(Convert.ToInt32(await check.ExecuteScalarAsync(ct))>0)return;
  try{await using var create=new FbCommand(MasterRecordDdl,c);await create.ExecuteNonQueryAsync(ct);}
  catch(FbException ex) when(ex.Message.Contains("already exists",StringComparison.OrdinalIgnoreCase)){}
  await using var index=new FbCommand("CREATE INDEX IX_D406_MASTER_RECORD_KIND ON D406_MASTER_RECORD (RUN_ID, KIND)",c);
  try{await index.ExecuteNonQueryAsync(ct);}catch(FbException ex) when(ex.Message.Contains("already exists",StringComparison.OrdinalIgnoreCase)){}
 }
 /// <summary>database/025: JOURNAL_ID on transactions and EXCHANGE_RATE on GL lines, added in place for existing databases.</summary>
 public static async Task EnsureGleColumnsAsync(FbConnection c,CancellationToken ct)
 {
  await EnsureColumnAsync(c,"D406_GL_TRANSACTION","JOURNAL_ID","VARCHAR(128)",ct);
  await EnsureColumnAsync(c,"D406_GL_LINE","EXCHANGE_RATE","DECIMAL(18,6)",ct);
 }
 static async Task EnsureColumnAsync(FbConnection c,string table,string column,string type,CancellationToken ct)
 {
  await using var check=new FbCommand("SELECT COUNT(*) FROM RDB$RELATION_FIELDS WHERE RDB$RELATION_NAME=@t AND RDB$FIELD_NAME=@c",c);
  check.Parameters.AddWithValue("@t",table);check.Parameters.AddWithValue("@c",column);
  if(Convert.ToInt32(await check.ExecuteScalarAsync(ct))>0)return;
  try{await using var alter=new FbCommand($"ALTER TABLE {table} ADD {column} {type}",c);await alter.ExecuteNonQueryAsync(ct);}
  catch(FbException ex) when(ex.Message.Contains("already exists",StringComparison.OrdinalIgnoreCase)||ex.Message.Contains("unsuccessful metadata update",StringComparison.OrdinalIgnoreCase))
  {
   // "Object in use" also reports "unsuccessful metadata update": fail here with the fix instead of "Column unknown" later.
   if(Convert.ToInt32(await check.ExecuteScalarAsync(ct))==0)
    throw new InvalidOperationException($"Coloana {table}.{column} lipseste si nu a putut fi adaugata automat ({ex.Message.Trim()}). Opriti celelalte conexiuni la baza (alte aplicatii/IBExpert) sau rulati database/025_d406_gle_columns.sql, apoi reporniti aplicatia.",ex);
  }
 }
}

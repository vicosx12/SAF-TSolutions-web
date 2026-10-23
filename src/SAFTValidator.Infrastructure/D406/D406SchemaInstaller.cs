using FirebirdSql.Data.FirebirdClient;
namespace SAFTValidator.Infrastructure.D406;
public static class D406SchemaInstaller
{
 public static async Task ApplyAsync(string connectionString,string scriptPath,CancellationToken ct){await using var c=new FbConnection(connectionString);await c.OpenAsync(ct);var script=await File.ReadAllTextAsync(scriptPath,ct);foreach(var statement in script.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){if(statement.StartsWith("/*"))continue;try{await using var cmd=new FbCommand(statement,c);await cmd.ExecuteNonQueryAsync(ct);}catch(FbException ex) when(ex.Message.Contains("already exists",StringComparison.OrdinalIgnoreCase)||ex.Message.Contains("unsuccessful metadata update",StringComparison.OrdinalIgnoreCase)){}}}
}

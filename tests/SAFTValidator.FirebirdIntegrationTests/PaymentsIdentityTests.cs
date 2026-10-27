using FirebirdSql.Data.FirebirdClient;

public sealed class PaymentsIdentityTests
{
    [Fact]
    public async Task Duplicate_payment_reference_uses_source_identity_and_rolls_back()
    {
        var connectionString = Environment.GetEnvironmentVariable("FB_TEST_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var runId = Guid.NewGuid().ToString();
        var paymentA = Guid.NewGuid().ToString();
        var paymentB = Guid.NewGuid().ToString();
        var lineA = Guid.NewGuid().ToString();
        var lineB = Guid.NewGuid().ToString();

        await using var connection = new FbConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);

        try
        {
            await ExecuteAsync(connection, transaction,
                "INSERT INTO D406_PAYMENT (ID,RUN_ID,SOURCE_ORDINAL,PAYMENT_REF_NO,TRANSACTION_DATE,PAYMENT_METHOD,DESCRIPTION) VALUES (@id,@run,1,'511',CURRENT_DATE,'03','duplicate A')",
                ("@id", paymentA), ("@run", runId));
            await ExecuteAsync(connection, transaction,
                "INSERT INTO D406_PAYMENT (ID,RUN_ID,SOURCE_ORDINAL,PAYMENT_REF_NO,TRANSACTION_DATE,PAYMENT_METHOD,DESCRIPTION) VALUES (@id,@run,2,'511',CURRENT_DATE,'03','duplicate B')",
                ("@id", paymentB), ("@run", runId));
            await ExecuteAsync(connection, transaction,
                "INSERT INTO D406_PAYMENT_LINE (ID,RUN_ID,SOURCE_ORDINAL,PAYMENT_SOURCE_ORDINAL,PAYMENT_REF_NO,LINE_NO,AMOUNT) VALUES (@id,@run,1,1,'511',1,10.00)",
                ("@id", lineA), ("@run", runId));
            await ExecuteAsync(connection, transaction,
                "INSERT INTO D406_PAYMENT_LINE (ID,RUN_ID,SOURCE_ORDINAL,PAYMENT_SOURCE_ORDINAL,PAYMENT_REF_NO,LINE_NO,AMOUNT) VALUES (@id,@run,2,2,'511',1,20.00)",
                ("@id", lineB), ("@run", runId));

            Assert.Equal(2, await ScalarAsync(connection, transaction,
                "SELECT COUNT(*) FROM D406_PAYMENT WHERE RUN_ID=@run AND PAYMENT_REF_NO='511'", runId));
            Assert.Equal(2, await ScalarAsync(connection, transaction,
                "SELECT COUNT(*) FROM D406_PAYMENT_LINE WHERE RUN_ID=@run", runId));
        }
        finally
        {
            await transaction.RollbackAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, await ScalarAsync(connection, null,
            "SELECT COUNT(*) FROM D406_PAYMENT WHERE RUN_ID=@run", runId));
        Assert.Equal(0, await ScalarAsync(connection, null,
            "SELECT COUNT(*) FROM D406_PAYMENT_LINE WHERE RUN_ID=@run", runId));
    }

    private static async Task ExecuteAsync(FbConnection connection, FbTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = new FbCommand(sql, connection, transaction);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<int> ScalarAsync(FbConnection connection, FbTransaction? transaction, string sql, string runId)
    {
        await using var command = new FbCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("@run", runId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }
}
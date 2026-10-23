using Microsoft.EntityFrameworkCore;
using SAFTValidator.Domain;
using SAFTValidator.Infrastructure;

public sealed class FirebirdTests
{
    private static ValidatorDbContext CreateDatabase()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "FB_TEST_CONNECTION");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "FB_TEST_CONNECTION is not configured.");
        }

        var options =
            new DbContextOptionsBuilder<ValidatorDbContext>()
                .UseFirebird(connectionString)
                .Options;

        return new ValidatorDbContext(options);
    }

    private static async Task CleanupAsync(
        ValidatorDbContext database,
        Guid runId,
        CancellationToken ct)
    {
        database.ChangeTracker.Clear();

        await database.D394Rows
            .Where(x => x.RunId == runId)
            .ExecuteDeleteAsync(ct);

        await database.Runs
            .Where(x => x.Id == runId)
            .ExecuteDeleteAsync(ct);
    }

    [Fact]
    public async Task Runs_are_isolated_and_cleanup_is_scoped()
    {
        var ct = TestContext.Current.CancellationToken;

        await using var database = CreateDatabase();

        await database.Database.EnsureCreatedAsync(ct);

        var runA = new ValidationRun
        {
            CreatedBy = "Firebird-A"
        };

        var runB = new ValidationRun
        {
            CreatedBy = "Firebird-B"
        };

        database.Runs.AddRange(runA, runB);

        database.D394Rows.AddRange(
            new D394Row
            {
                RunId = runA.Id,
                FunctionalKey = "A-1",
                Tip = "A",
                BaseCalculated = 100,
                VatCalculated = 19,
                Saft = true
            },
            new D394Row
            {
                RunId = runB.Id,
                FunctionalKey = "B-1",
                Tip = "V",
                BaseCalculated = 200,
                VatCalculated = 38,
                Saft = true
            });

        await database.SaveChangesAsync(ct);

        database.ChangeTracker.Clear();

        try
        {
            var rowsA = await database.D394Rows
                .AsNoTracking()
                .Where(x => x.RunId == runA.Id)
                .ToListAsync(ct);

            var rowsB = await database.D394Rows
                .AsNoTracking()
                .Where(x => x.RunId == runB.Id)
                .ToListAsync(ct);

            Assert.Single(rowsA);
            Assert.Single(rowsB);

            Assert.Equal(
                "A-1",
                rowsA[0].FunctionalKey);

            Assert.Equal(
                "B-1",
                rowsB[0].FunctionalKey);

            Assert.Equal(
                100m,
                rowsA[0].BaseCalculated);

            Assert.Equal(
                200m,
                rowsB[0].BaseCalculated);
        }
        finally
        {
            await CleanupAsync(
                database,
                runA.Id,
                ct);

            await CleanupAsync(
                database,
                runB.Id,
                ct);
        }

        var remainingRows = await database.D394Rows
            .AsNoTracking()
            .CountAsync(
                x =>
                    x.RunId == runA.Id ||
                    x.RunId == runB.Id,
                ct);

        var remainingRuns = await database.Runs
            .AsNoTracking()
            .CountAsync(
                x =>
                    x.Id == runA.Id ||
                    x.Id == runB.Id,
                ct);

        Assert.Equal(0, remainingRows);
        Assert.Equal(0, remainingRuns);
    }

    [Fact]
    public async Task Transaction_rollback_leaves_no_partial_rows()
    {
        var ct = TestContext.Current.CancellationToken;

        await using var database = CreateDatabase();

        await database.Database.EnsureCreatedAsync(ct);

        var runId = Guid.NewGuid();

        try
        {
            await using var transaction =
                await database.Database
                    .BeginTransactionAsync(ct);

            database.Runs.Add(
                new ValidationRun
                {
                    Id = runId,
                    CreatedBy = "Rollback-Test"
                });

            database.D394Rows.Add(
                new D394Row
                {
                    RunId = runId,
                    FunctionalKey = "ROLLBACK-1",
                    Tip = "A",
                    BaseCalculated = 100,
                    VatCalculated = 19,
                    Saft = true
                });

            await database.SaveChangesAsync(ct);

            await transaction.RollbackAsync(ct);

            database.ChangeTracker.Clear();

            var runCount = await database.Runs
                .AsNoTracking()
                .CountAsync(
                    x => x.Id == runId,
                    ct);

            var rowCount = await database.D394Rows
                .AsNoTracking()
                .CountAsync(
                    x => x.RunId == runId,
                    ct);

            Assert.Equal(0, runCount);
            Assert.Equal(0, rowCount);
        }
        finally
        {
            await CleanupAsync(
                database,
                runId,
                ct);
        }
    }

    [Fact]
    public async Task Duplicate_functional_key_is_rejected()
    {
        var ct = TestContext.Current.CancellationToken;

        await using var database = CreateDatabase();

        await database.Database.EnsureCreatedAsync(ct);

        var run = new ValidationRun
        {
            CreatedBy = "Idempotency-Test"
        };

        database.Runs.Add(run);

        database.D394Rows.Add(
            new D394Row
            {
                RunId = run.Id,
                FunctionalKey = "SAME-KEY",
                Tip = "A",
                BaseCalculated = 100,
                VatCalculated = 19,
                Saft = true
            });

        await database.SaveChangesAsync(ct);

        database.ChangeTracker.Clear();

        try
        {
            database.D394Rows.Add(
                new D394Row
                {
                    RunId = run.Id,
                    FunctionalKey = "SAME-KEY",
                    Tip = "A",
                    BaseCalculated = 200,
                    VatCalculated = 38,
                    Saft = true
                });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => database.SaveChangesAsync(ct));

            database.ChangeTracker.Clear();

            var rows = await database.D394Rows
                .AsNoTracking()
                .Where(x =>
                    x.RunId == run.Id &&
                    x.FunctionalKey == "SAME-KEY")
                .ToListAsync(ct);

            Assert.Single(rows);

            Assert.Equal(
                100m,
                rows[0].BaseCalculated);

            Assert.Equal(
                19m,
                rows[0].VatCalculated);
        }
        finally
        {
            database.ChangeTracker.Clear();

            await CleanupAsync(
                database,
                run.Id,
                ct);
        }
    }
}

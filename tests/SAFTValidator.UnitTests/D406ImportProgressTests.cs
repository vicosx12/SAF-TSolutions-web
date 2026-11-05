using SAFTValidator.Application.D406;

public sealed class D406ImportProgressTests
{
    [Fact]
    public void TryStart_atomically_rejects_reused_run_id()
    {
        var store = new InMemoryD406ProgressStore();
        var runId = Guid.NewGuid();

        Assert.True(store.TryStart(runId, out var started));
        Assert.Equal("Running", started.Status);
        Assert.False(store.TryStart(runId, out _));
        Assert.True(store.TryGet(runId, out var current));
        Assert.Equal("Accepted", current.Stage);
    }

    [Fact]
    public void Report_exposes_actual_stage_and_processed_counts()
    {
        var store = new InMemoryD406ProgressStore();
        var runId = Guid.NewGuid();
        store.TryStart(runId, out _);
        store.Report(runId, "Account", 17);

        Assert.True(store.TryGet(runId, out var current));
        Assert.Equal("Account", current.Stage);
        Assert.Equal(17, current.ProcessedRecords);
    }
}

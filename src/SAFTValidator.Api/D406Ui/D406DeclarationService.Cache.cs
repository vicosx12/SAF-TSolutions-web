using System.Collections.Concurrent;
using SAFTValidator.Application.Declarations;
namespace SAFTValidator.Api.D406Ui;

public sealed partial class D406DeclarationService
{
    // An imported run never changes; only declaration uploads alter correlations, and they call Invalidate.
    // Results are shared across tabs and circuits so switching pages does not recompute them.
    private static readonly ConcurrentDictionary<(Guid Run, string Kind), Lazy<Task<object>>> Cache = new();
    private const int MaxCachedRuns = 8;

    private static void Invalidate(Guid runId)
    {
        foreach (var key in Cache.Keys.Where(k => k.Run == runId)) Cache.TryRemove(key, out _);
    }

    private static async Task<T> Cached<T>(Guid runId, string kind, Func<Task<T>> compute)
    {
        if (!Cache.ContainsKey((runId, kind)) && Cache.Keys.Select(k => k.Run).Distinct().Count() >= MaxCachedRuns)
            foreach (var run in Cache.Keys.Select(k => k.Run).Where(r => r != runId).Distinct().ToList()) Invalidate(run);
        // Task.Run detaches the shared computation from the Blazor circuit that started it: if that circuit closes (refresh,
        // navigation) its dispatcher stops and every other caller awaiting the cached task would hang forever.
        var entry = Cache.GetOrAdd((runId, kind), _ => new Lazy<Task<object>>(() => Task.Run(async () => (object)(await compute().ConfigureAwait(false))!)));
        try { return (T)await entry.Value; }
        catch
        {
            // Failures (e.g. missing migration) must not stick.
            Cache.TryRemove(new KeyValuePair<(Guid, string), Lazy<Task<object>>>((runId, kind), entry));
            throw;
        }
    }

    public Task<MasterFilesResult> MasterFilesAsync(Guid runId, CancellationToken ct) =>
        Cached(runId, "master", () => MasterFilesUncachedAsync(runId, CancellationToken.None));
    public Task<GleResult> GeneralLedgerEntriesAsync(Guid runId, CancellationToken ct) =>
        Cached(runId, "gle", () => GeneralLedgerEntriesUncachedAsync(runId, CancellationToken.None));
    public Task<TaxTableResult> TaxTableAsync(Guid runId, CancellationToken ct) =>
        Cached(runId, "tax", () => TaxTableUncachedAsync(runId, CancellationToken.None));
    public Task<InvoiceDeclarationsResult> InvoiceCorrelationAsync(Guid runId, CancellationToken ct) =>
        Cached(runId, "invoice", () => InvoiceCorrelationUncachedAsync(runId, CancellationToken.None));
    public Task<D300Result> D300Async(Guid runId, CancellationToken ct) =>
        Cached(runId, "d300", () => D300UncachedAsync(runId, CancellationToken.None));
    public Task<D112Result> D112Async(Guid runId, CancellationToken ct) =>
        Cached(runId, "d112", () => D112UncachedAsync(runId, CancellationToken.None));
}

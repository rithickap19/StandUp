namespace StandUp.App.Platform;

internal sealed class MemoryTrimmer : IDisposable
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);
    private readonly ITimer timer;

    internal MemoryTrimmer(TimeProvider clock) =>
        timer = clock.CreateTimer(Trim, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    internal void TrimSoon() => timer.Change(Delay, Timeout.InfiniteTimeSpan);

    internal void Cancel() => timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    public void Dispose() => timer.Dispose();

    private static void Trim(object? state)
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        NativeMethods.TrimCurrentWorkingSet();
    }
}

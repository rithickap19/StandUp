namespace StandUp.Core.Engine;

/// <summary>Provides the timer engine entry point for the application.</summary>
public sealed class TimerEngine : ITimerEngine
{
    /// <summary>Creates an engine with the supplied clock and schedule.</summary>
    public TimerEngine(TimeProvider time, EngineTiming timing)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(timing);
    }

    /// <inheritdoc />
    public TimerSnapshot Snapshot => throw PendingImplementation();

    /// <inheritdoc />
    public event EventHandler<TimerSnapshot> SnapshotChanged
    {
        add => throw PendingImplementation();
        remove => throw PendingImplementation();
    }

    /// <inheritdoc />
    public event EventHandler<BreakEventArgs> BreakStarted
    {
        add => throw PendingImplementation();
        remove => throw PendingImplementation();
    }

    /// <inheritdoc />
    public event EventHandler<BreakEventArgs> BreakEnded
    {
        add => throw PendingImplementation();
        remove => throw PendingImplementation();
    }

    /// <inheritdoc />
    public void Start() => throw PendingImplementation();

    /// <inheritdoc />
    public void Pause() => throw PendingImplementation();

    /// <inheritdoc />
    public void Resume() => throw PendingImplementation();

    /// <inheritdoc />
    public void TogglePause() => throw PendingImplementation();

    /// <inheritdoc />
    public void SkipBreak() => throw PendingImplementation();

    /// <inheritdoc />
    public void StartBreakNow() => throw PendingImplementation();

    /// <inheritdoc />
    public void Restart() => throw PendingImplementation();

    /// <inheritdoc />
    public void ApplyTiming(EngineTiming timing) => throw PendingImplementation();

    /// <inheritdoc />
    public void NotifyAway(TimeSpan awayFor) => throw PendingImplementation();

    /// <inheritdoc />
    public void NotifySystemResumed() => throw PendingImplementation();

    /// <inheritdoc />
    public void Dispose()
    {
        // The bootstrap stub owns no resources.
    }

    private static NotImplementedException PendingImplementation() =>
        new("The timer engine is tracked in issue #2.");
}

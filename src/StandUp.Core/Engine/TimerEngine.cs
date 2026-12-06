namespace StandUp.Core.Engine;

/// <summary>Runs the work and break schedule using a single one-shot timer.</summary>
public sealed class TimerEngine : ITimerEngine
{
    private static readonly TimeSpan MaximumTimerDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
    private readonly object gate = new();
    private readonly TimeProvider time;
    private readonly ITimer timer;
    private EngineTiming timing;
    private Phase phase;
    private DateTimeOffset? deadline;
    private TimeSpan pausedRemaining;
    private TimeSpan phaseLength;
    private bool started;
    private bool paused;
    private bool disposed;
    private int completedBreaks;

    /// <summary>Creates an engine with the supplied clock and schedule.</summary>
    public TimerEngine(TimeProvider time, EngineTiming timing)
    {
        ArgumentNullException.ThrowIfNull(time);
        ValidateTiming(timing);
        this.time = time;
        this.timing = timing;
        phaseLength = timing.Interval;
        timer = time.CreateTimer(OnDeadline, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <inheritdoc />
    public TimerSnapshot Snapshot
    {
        get
        {
            lock (gate)
            {
                return Capture(time.GetUtcNow());
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler<TimerSnapshot>? SnapshotChanged;

    /// <inheritdoc />
    public event EventHandler<BreakEventArgs>? BreakStarted;

    /// <inheritdoc />
    public event EventHandler<BreakEventArgs>? BreakEnded;

    /// <inheritdoc />
    public void Start() => BeginWorkCycle(onlyIfStopped: true);

    /// <inheritdoc />
    public void Pause() => ChangePause(true);

    /// <inheritdoc />
    public void Resume() => ChangePause(false);

    /// <inheritdoc />
    public void TogglePause() => ChangePause(null);

    /// <inheritdoc />
    public void SkipBreak()
    {
        TimerSnapshot snapshot;
        lock (gate)
        {
            if (disposed || !started || phase != Phase.Break)
            {
                return;
            }

            snapshot = BeginPhase(Phase.Working, time.GetUtcNow());
        }

        SnapshotChanged?.Invoke(this, snapshot);
    }

    /// <inheritdoc />
    public void AddTwoMinutesToBreak()
    {
        var extension = TimeSpan.FromMinutes(2);
        TimerSnapshot snapshot;
        lock (gate)
        {
            if (disposed || !started || phase != Phase.Break)
            {
                return;
            }

            var now = time.GetUtcNow();
            var remaining = RemainingAt(now) + extension;
            phaseLength += extension;
            if (paused)
            {
                pausedRemaining = remaining;
            }
            else
            {
                deadline = now + remaining;
                Arm(remaining);
            }

            snapshot = Capture(now);
        }

        SnapshotChanged?.Invoke(this, snapshot);
    }

    /// <inheritdoc />
    public void StartBreakNow()
    {
        TimerSnapshot snapshot;
        lock (gate)
        {
            if (disposed || !started || paused || phase != Phase.Working)
            {
                return;
            }

            snapshot = BeginPhase(Phase.Break, time.GetUtcNow());
        }

        Publish(snapshot, TimeSpan.Zero);
    }

    /// <inheritdoc />
    public void Restart() => BeginWorkCycle(onlyIfStopped: false);

    /// <inheritdoc />
    public void ApplyTiming(EngineTiming timing)
    {
        ValidateTiming(timing);
        TimerSnapshot snapshot;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            this.timing = timing;
            var now = time.GetUtcNow();
            if (paused)
            {
                phase = Phase.Working;
                phaseLength = timing.Interval;
                pausedRemaining = timing.Interval;
                snapshot = Capture(now);
            }
            else
            {
                phaseLength = timing.Interval;
                snapshot = started ? BeginPhase(Phase.Working, now) : Capture(now);
            }
        }

        SnapshotChanged?.Invoke(this, snapshot);
    }

    /// <inheritdoc />
    public void UpdateBreakLength(TimeSpan duration)
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            var next = timing with { Break = duration };
            ValidateTiming(next);
            timing = next;
        }
    }

    /// <inheritdoc />
    public void NotifyAway(TimeSpan awayFor) => Reevaluate(awayFor);

    /// <inheritdoc />
    public void NotifySystemResumed() => Reevaluate(TimeSpan.Zero);

    /// <inheritdoc />
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
        }

        timer.Dispose();
    }

    private void BeginWorkCycle(bool onlyIfStopped)
    {
        TimerSnapshot snapshot;
        lock (gate)
        {
            if (disposed || (started && onlyIfStopped))
            {
                return;
            }

            started = true;
            snapshot = BeginPhase(Phase.Working, time.GetUtcNow());
        }

        SnapshotChanged?.Invoke(this, snapshot);
    }

    private void ChangePause(bool? pause)
    {
        TimerSnapshot snapshot;
        bool expired = false;
        lock (gate)
        {
            if (disposed || !started || pause == paused)
            {
                return;
            }

            var now = time.GetUtcNow();
            if (paused && pausedRemaining == TimeSpan.Zero)
            {
                snapshot = AdvancePhase(now);
                expired = true;
            }
            else
            {
                if (paused)
                {
                    deadline = now + pausedRemaining;
                    Arm(pausedRemaining);
                }
                else
                {
                    pausedRemaining = RemainingAt(now);
                    deadline = null;
                    timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                }

                paused = !paused;
                snapshot = Capture(now);
            }
        }

        Publish(snapshot, expired ? TimeSpan.Zero : null);
    }

    private void OnDeadline(object? state) => Reevaluate(TimeSpan.Zero);

    private void Reevaluate(TimeSpan awayFor)
    {
        TimerSnapshot snapshot;
        TimeSpan? lateness = null;
        lock (gate)
        {
            if (disposed || !started)
            {
                return;
            }

            var now = time.GetUtcNow();
            if (awayFor >= timing.Break)
            {
                snapshot = BeginPhase(Phase.Working, now);
            }
            else if (deadline is not { } due)
            {
                return;
            }
            else if (now < due)
            {
                Arm(due - now);
                return;
            }
            else
            {
                lateness = now - due;
                snapshot = AdvancePhase(now);
            }
        }

        Publish(snapshot, lateness);
    }

    private TimerSnapshot AdvancePhase(DateTimeOffset now)
    {
        if (phase == Phase.Break)
        {
            completedBreaks++;
            return BeginPhase(Phase.Working, now);
        }

        return BeginPhase(Phase.Break, now);
    }

    private TimerSnapshot BeginPhase(Phase next, DateTimeOffset now)
    {
        phase = next;
        paused = false;
        phaseLength = next == Phase.Working ? timing.Interval : timing.Break;
        deadline = now + phaseLength;
        Arm(phaseLength);
        return Capture(now);
    }

    private void Arm(TimeSpan delay) =>
        timer.Change(delay < MaximumTimerDelay ? delay : MaximumTimerDelay, Timeout.InfiniteTimeSpan);

    private TimeSpan RemainingAt(DateTimeOffset now)
    {
        if (paused)
        {
            return pausedRemaining;
        }

        return deadline is { } due
            ? TimeSpan.FromTicks(Math.Max(0, (due - now).Ticks))
            : phaseLength;
    }

    private TimerSnapshot Capture(DateTimeOffset now) =>
        new(phase, paused, deadline, RemainingAt(now), phaseLength, completedBreaks);

    private void Publish(TimerSnapshot snapshot, TimeSpan? lateness)
    {
        SnapshotChanged?.Invoke(this, snapshot);
        if (lateness is { } elapsed)
        {
            var handlers = snapshot.Phase == Phase.Break ? BreakStarted : BreakEnded;
            handlers?.Invoke(this, new BreakEventArgs(elapsed));
        }
    }

    private static void ValidateTiming(EngineTiming timing)
    {
        ArgumentNullException.ThrowIfNull(timing);
        if (timing.Interval <= TimeSpan.Zero || timing.Break <= TimeSpan.Zero || timing.Break >= timing.Interval)
        {
            throw new ArgumentOutOfRangeException(nameof(timing), "The work interval must be longer than a positive break.");
        }
    }
}

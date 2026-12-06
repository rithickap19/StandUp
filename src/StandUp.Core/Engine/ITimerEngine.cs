namespace StandUp.Core.Engine;

/// <summary>Controls the work and break schedule.</summary>
public interface ITimerEngine : IDisposable
{
    /// <summary>Gets the current timer state.</summary>
    TimerSnapshot Snapshot { get; }

    /// <summary>Occurs when the timer state changes.</summary>
    event EventHandler<TimerSnapshot> SnapshotChanged;

    /// <summary>Occurs when a break starts.</summary>
    event EventHandler<BreakEventArgs> BreakStarted;

    /// <summary>Occurs when a break ends naturally.</summary>
    event EventHandler<BreakEventArgs> BreakEnded;

    /// <summary>Starts the initial work interval.</summary>
    void Start();

    /// <summary>Freezes the current countdown.</summary>
    void Pause();

    /// <summary>Continues the frozen countdown.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
        Justification = "Resume is part of the frozen C# timer contract.")]
    void Resume();

    /// <summary>Pauses or resumes the countdown.</summary>
    void TogglePause();

    /// <summary>Ends the current break and starts a full work interval.</summary>
    void SkipBreak();

    /// <summary>Adds two minutes to the current break.</summary>
    void AddTwoMinutesToBreak();

    /// <summary>Starts a break during the work phase.</summary>
    void StartBreakNow();

    /// <summary>Starts a fresh work interval and clears pause.</summary>
    void Restart();

    /// <summary>Applies the new schedule and restarts the work cycle, preserving pause.</summary>
    void ApplyTiming(EngineTiming timing);

    /// <summary>Changes the duration of future breaks without changing the active countdown.</summary>
    void UpdateBreakLength(TimeSpan duration);

    /// <summary>Applies the away rule after a lock or sleep period.</summary>
    void NotifyAway(TimeSpan awayFor);

    /// <summary>Reevaluates the timer against the current clock.</summary>
    void NotifySystemResumed();
}

namespace StandUp.Core.Engine;

/// <summary>Describes the timing of a break transition.</summary>
public sealed class BreakEventArgs(TimeSpan lateness) : EventArgs
{
    /// <summary>Gets the time elapsed between the deadline and the transition.</summary>
    public TimeSpan Lateness { get; } = lateness;
}
